using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.RustTools;
using CodeBrix.RustTools.Projects;
using CodeBrix.RustTools.Vendoring;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.LibraryChecker.Checks;
using CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;

namespace CodeBrix.WebPlatform.LibraryChecker.Maintenance;

/// <summary>
/// Re-takes the vendored snapshots with <c>cargo vendor</c>. This is the one step that needs
/// network access to crates.io; it is run by hand when a pinned version or a feature changes,
/// never as part of a build. (<c>cargo vendor</c> ignores the <c>[source]</c> replacement in the
/// .cargo folders beside the manifests, so it reads crates.io, not the folder it rewrites.)
/// </summary>
public sealed class VendorCommand
{
    private readonly RepositoryLayout _layout;
    private readonly TextWriter _output;

    /// <summary>
    /// Creates the command.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    /// <param name="output">Where progress lines go.</param>
    public VendorCommand(RepositoryLayout layout, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _layout = layout;
        _output = output ?? TextWriter.Null;
    }

    /// <summary>
    /// Re-vendors the platform's crates (the crate set in <c>Rust/platform-crates</c>) into
    /// <c>Rust/vendor</c> of the FrontendBuilder library, then makes the patched crates again:
    /// web-sys by rule, the others from their archives and patches. cargo re-resolves the crate
    /// set's Cargo.lock against crates.io when the manifest asks for something the lock file does
    /// not hold.
    /// <para>
    /// The crates with patches are given to that resolve BY PATH, patched (a
    /// <c>patch.crates-io</c> setting): crates.io's index does not know a cargo feature or a
    /// dependency a patch adds, so the resolve would fail without them. cargo then neither downloads
    /// nor vendors them; they come from their archives, and an offline resolve from the finished
    /// vendor folder puts them into the lock file as the crates.io crates they are.
    /// </para>
    /// </summary>
    /// <param name="cancellationToken">Stops cargo.</param>
    /// <exception cref="MaintenanceException">cargo failed, or a patched crate could not be made.</exception>
    public async Task VendorPlatformAsync(CancellationToken cancellationToken = default)
    {
        var scratch = NewScratch();
        try
        {
            var patched = LoadPatchedCrates().Where(c => c.Patches.Count > 0).ToList();
            var arguments = PatchArguments(patched.Select(c => (c.Name, Build(c, Path.Combine(scratch, c.Name)).Folder)));
            await VendorAsync("the platform's crates", _layout.PlatformCrateSet, _layout.PlatformVendor, null, arguments, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DeleteScratch(scratch);
        }

        PatchWebSys();
        await PatchCratesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The cargo arguments that give crates by path in the place of crates.io's.
    /// </summary>
    /// <param name="crates">Each crate's name and folder.</param>
    internal static IReadOnlyList<string> PatchArguments(IEnumerable<(string Name, string Folder)> crates)
        => crates.SelectMany(c => new[] { "--config", $"patch.crates-io.{c.Name}.path=\"{c.Folder.Replace("\\", "\\\\")}\"" }).ToList();

    /// <summary>
    /// Makes the platform's hand-patched crates again (<see cref="PatchCrates"/>) and lets cargo
    /// bring the two lock files that name them - the crate set's and the shared crate's own - in
    /// step from the vendor folder, offline: a patch may change what a crate depends on.
    /// </summary>
    /// <param name="cancellationToken">Stops cargo.</param>
    /// <exception cref="MaintenanceException">A crate could not be made, or cargo could not resolve
    /// from the vendor folder (a patch asks for a crate the platform does not carry).</exception>
    public async Task PatchCratesAsync(CancellationToken cancellationToken = default)
    {
        PatchCrates();
        var workbench = new RustWorkbench();
        foreach (var project in new[] { _layout.PlatformCrateSet, _layout.SharedCrate })
        {
            try
            {
                await workbench.OpenProject(project).GetMetadataAsync(new CargoMetadataOptions { Offline = true }, cancellationToken).ConfigureAwait(false);
            }
            catch (RustToolsException exception)
            {
                throw new MaintenanceException($"The crates were made, but cargo cannot resolve {_layout.Relative(project)} from {_layout.Relative(_layout.PlatformVendor)}: {exception.Message}", exception);
            }
        }
    }

    /// <summary>
    /// Makes every hand-patched crate of the platform again from its crates.io archive and its
    /// numbered patches in <c>Rust/vendoring/&lt;crate&gt;</c> (see <see cref="CratePatch"/>),
    /// replaces its folder in <c>Rust/vendor</c> when that differs, and writes the list of the
    /// platform's modified crates. Offline. In the repository's own cargo output it also removes
    /// cargo's record of a crate it replaced, because cargo does not compile a changed vendored
    /// crate again by itself.
    /// </summary>
    /// <returns>The names of the crates whose vendored folder was replaced.</returns>
    /// <exception cref="MaintenanceException">A record folder is not in order, the crate set names
    /// another version than the archive's, or a patch does not apply. No crate is replaced then.</exception>
    public IReadOnlyList<string> PatchCrates()
    {
        var crates = LoadPatchedCrates();
        var locked = CargoLockFile.Load(_layout.PlatformCrateSetLock).Packages;
        foreach (var crate in crates)
        {
            var versions = locked.Where(p => p.Name == crate.Name).Select(p => p.Version).ToList();
            if (versions.Count != 1 || versions[0] != crate.Version)
            {
                throw new MaintenanceException(
                    $"The crate set's Cargo.lock names {crate.Name} {(versions.Count == 0 ? "in no version" : string.Join(", ", versions))}, but the archive in {_layout.Relative(crate.Folder)} is {crate.Name} {crate.Version}. "
                    + $"The archive and the patches move with the crate: {PatchedCrate.UpgradeNotesFileName} there says how.");
            }
        }

        var replaced = new List<string>();
        var scratch = NewScratch();
        try
        {
            var built = crates.Select(c => (Crate: c, Result: Build(c, Path.Combine(scratch, c.Name)))).ToList();
            foreach (var (crate, result) in built)
            {
                var vendored = Path.Combine(_layout.PlatformVendor, crate.FolderName);
                var what = crate.Patches.Count == 0 ? "its archive, no patches" : $"its archive and {crate.Patches.Count} patch(es)";
                if (Directory.Exists(vendored) && PatchCheck.CompareTrees(result.Folder, vendored, crate.FolderName).Count == 0)
                {
                    _output.WriteLine($"{crate.Name} {crate.Version}: {what}; the vendored crate is already that.");
                    continue;
                }

                if (Directory.Exists(vendored))
                {
                    Directory.Delete(vendored, recursive: true);
                }

                CratePatch.CopyTree(result.Folder, vendored);
                replaced.Add(crate.Name);
                _output.WriteLine($"{crate.Name} {crate.Version}: {what}; {_layout.Relative(vendored)} written again.");
            }

            File.WriteAllText(_layout.PatchedCratesFile, PatchedCrateList.Text(crates));
            var forgotten = new[] { _layout.PlatformCrateSet, _layout.SharedCrate }.Sum(d => CompiledCrates.Forget(Path.Combine(d, "target"), replaced));
            if (forgotten > 0)
            {
                _output.WriteLine("  cargo compiles the replaced crates again in the repository's own crate folders.");
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new MaintenanceException($"Making the hand-patched crates failed: {exception.Message}", exception);
        }
        finally
        {
            DeleteScratch(scratch);
        }

        if (replaced.Count > 0)
        {
            _output.WriteLine("  Run `LibraryChecker notices --write` and `LibraryChecker`, and rebuild the solution.");
        }

        return replaced;
    }

    private IReadOnlyList<PatchedCrate> LoadPatchedCrates()
    {
        try
        {
            return PatchedCrate.LoadAll(_layout);
        }
        catch (InvalidDataException exception)
        {
            throw new MaintenanceException(exception.Message, exception);
        }
    }

    private static CratePatchResult Build(PatchedCrate crate, string destination)
    {
        try
        {
            return CratePatch.Build(crate, destination);
        }
        catch (InvalidDataException exception)
        {
            throw new MaintenanceException($"Making {crate.Name} {crate.Version} from its archive and patches failed: {exception.Message}", exception);
        }
    }

    private static string NewScratch() => Path.Combine(Path.GetTempPath(), "webplatform-librarychecker-crates-" + Guid.NewGuid().ToString("N"));

    private static void DeleteScratch(string scratch)
    {
        if (Directory.Exists(scratch))
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    /// <summary>
    /// Makes the platform's web-sys again BY RULE from the crates.io archive in
    /// <c>Rust/vendoring/web-sys</c> (see <see cref="WebSysPatch"/>): replaces
    /// <c>Rust/vendor/web-sys-&lt;version&gt;</c> with the patched crate and writes the release
    /// record and the released-features list beside the archive. Offline. <c>revendor</c> runs it
    /// after <c>cargo vendor</c>, which writes the crate as crates.io published it.
    /// </summary>
    /// <exception cref="MaintenanceException">The archive is missing or does not match its
    /// checksum, or the crate set names another web-sys version than the archive's.</exception>
    public void PatchWebSys()
    {
        var (archive, problem) = WebSysPatchCheck.FindArchive(_layout);
        if (archive == null)
        {
            throw new MaintenanceException(problem);
        }

        var version = Path.GetFileNameWithoutExtension(archive).Substring(WebSysPatch.CrateName.Length + 1);
        var vendored = Path.Combine(_layout.PlatformVendor, $"{WebSysPatch.CrateName}-{version}");
        var others = Directory.EnumerateDirectories(_layout.PlatformVendor, WebSysPatch.CrateName + "-*")
            .Where(d => !string.Equals(d, vendored, StringComparison.Ordinal))
            .ToList();
        if (!Directory.Exists(vendored) || others.Count > 0)
        {
            throw new MaintenanceException(
                $"The platform's crates hold {string.Join(", ", others.Append(vendored).Where(Directory.Exists).Select(Path.GetFileName).DefaultIfEmpty("no web-sys"))}, but the archive in {_layout.WebSysRecordsRelative} is {WebSysPatch.CrateName} {version}. "
                + "The platform's web-sys moves only when the repository owner decides so (Rust/vendoring/web-sys/UPGRADE-README.txt); then the new archive replaces the old one there first.");
        }

        _output.WriteLine($"Patching {WebSysPatch.CrateName} {version} from {Path.GetFileName(archive)} by rule (offline) ...");
        var scratch = Path.Combine(Path.GetTempPath(), "webplatform-librarychecker-websys-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (jsSys, wasmBindgen) = WebSysPatchCheck.BindingCrates(_layout);
            var result = WebSysPatch.Build(archive, jsSys, wasmBindgen, scratch);
            Directory.Delete(vendored, recursive: true);
            foreach (var file in Directory.EnumerateFiles(result.Folder, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(vendored, Path.GetRelativePath(result.Folder, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target);
            }

            File.WriteAllText(Path.Combine(_layout.WebSysRecords, WebSysPatch.RecordFileName), result.RecordText);
            File.WriteAllText(Path.Combine(_layout.WebSysRecords, WebSysPatch.FeaturesFileName), result.FeaturesText);
            _output.WriteLine($"  {result.Decisions.Count} lines #[cfg(web_sys_unstable_apis)]: {result.ReleasedCount} removed (released), {result.Decisions.Count - result.ReleasedCount} kept.");
            _output.WriteLine($"  Records: {_layout.WebSysRecordsRelative}/{WebSysPatch.RecordFileName} and {WebSysPatch.FeaturesFileName}. Run `LibraryChecker` and rebuild the solution.");
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException)
        {
            throw new MaintenanceException($"Patching {WebSysPatch.CrateName} failed: {exception.Message}", exception);
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, recursive: true);
            }
        }
    }

    /// <summary>
    /// Re-vendors the build tools' crates into the tool sources' <c>vendor</c> folder: the Dioxus
    /// CLI's, with the wasm-bindgen CLI's synced into the same folder.
    /// </summary>
    /// <param name="cancellationToken">Stops cargo.</param>
    /// <exception cref="MaintenanceException">cargo failed.</exception>
    public Task VendorToolsAsync(CancellationToken cancellationToken = default)
        => VendorAsync("the build tools", _layout.DioxusCli, _layout.ToolingVendor, Path.Combine(_layout.WasmBindgenCli, "Cargo.toml"), Array.Empty<string>(), cancellationToken);

    private async Task VendorAsync(string what, string projectDirectory, string vendorDirectory, string syncManifest, IReadOnlyList<string> extraArguments, CancellationToken cancellationToken)
    {
        _output.WriteLine($"Vendoring {what} (this contacts crates.io) ...");
        var workbench = new RustWorkbench();
        var options = new CargoVendorOptions { VendorDirectory = vendorDirectory, VersionedDirectories = true };
        if (syncManifest != null)
        {
            options.AdditionalManifests.Add(syncManifest);
        }

        foreach (var argument in extraArguments)
        {
            options.ExtraArguments.Add(argument);
        }

        CargoVendorResult result;
        try
        {
            result = await workbench.VendorAsync(workbench.OpenProject(projectDirectory), options, cancellationToken).ConfigureAwait(false);
        }
        catch (RustToolsException exception)
        {
            throw new MaintenanceException($"Vendoring {what} could not start: {exception.Message}", exception);
        }

        if (!result.Success)
        {
            throw new MaintenanceException($"Vendoring {what} failed: {result.ErrorMessage}");
        }

        _output.WriteLine($"  {VendorFolder.Load(result.VendorDirectory).Crates.Count} crates in {result.VendorDirectory}.");
        _output.WriteLine("  Now run `LibraryChecker`, review any new license, regenerate the notices (`LibraryChecker notices --write`)");
        _output.WriteLine("  and rebuild the solution (the FrontendBuilder package re-packs the platform's crates when they change).");
    }
}
