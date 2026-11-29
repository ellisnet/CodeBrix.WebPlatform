using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.RustTools;
using CodeBrix.RustTools.Vendoring;
using CodeBrix.WebPlatform.LibraryChecker.Checks;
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
    /// <c>Rust/vendor</c> of the FrontendBuilder library. cargo re-resolves the crate set's
    /// Cargo.lock against crates.io when the manifest asks for something the lock file does not
    /// hold.
    /// </summary>
    /// <param name="cancellationToken">Stops cargo.</param>
    /// <exception cref="MaintenanceException">cargo failed.</exception>
    public async Task VendorPlatformAsync(CancellationToken cancellationToken = default)
    {
        await VendorAsync("the platform's crates", _layout.PlatformCrateSet, _layout.PlatformVendor, null, cancellationToken).ConfigureAwait(false);
        PatchWebSys();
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
        => VendorAsync("the build tools", _layout.DioxusCli, _layout.ToolingVendor, Path.Combine(_layout.WasmBindgenCli, "Cargo.toml"), cancellationToken);

    private async Task VendorAsync(string what, string projectDirectory, string vendorDirectory, string syncManifest, CancellationToken cancellationToken)
    {
        _output.WriteLine($"Vendoring {what} (this contacts crates.io) ...");
        var workbench = new RustWorkbench();
        var options = new CargoVendorOptions { VendorDirectory = vendorDirectory, VersionedDirectories = true };
        if (syncManifest != null)
        {
            options.AdditionalManifests.Add(syncManifest);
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
