using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.RustTools;
using CodeBrix.RustTools.Projects;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.SharedCrate;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// <see cref="CrateMode.ApplicationAddsCrates"/>: the crates a frontend adds from crates.io sit
/// in the vendor folder BESIDE the provided ones (the platform's and the registered bundles'),
/// so that cargo builds from that one folder, offline, and can never take a provided crate from
/// anywhere else. Which crates to add is cargo's own answer: the frontend is resolved against
/// crates.io with every provided crate given to cargo by path (a temporary patch table, so the
/// provided versions are fixed), with every feature of the frontend on, in a TEMPORARY COPY of
/// its manifests and lock file outside the frontend (<see cref="ResolutionCopy"/>): the
/// frontend's own Cargo.lock and .cargo/config.toml are never written while the crates are
/// worked out, so a dx build running meanwhile is not disturbed, and a materialize stopped
/// half-way leaves both as they were. The crates are read from the lock file that resolution
/// wrote - the set cargo vendor then writes, which is checked to be the same. A second copy of a
/// provided crate that a frontend build can compile is a CONFLICT and is refused with an
/// explanation (<see cref="CrateConflicts"/>); one only other platforms reach is vendored (the
/// offline build needs it to resolve) and never compiled. The rest is taken with
/// <c>cargo vendor</c> and moved in. When the frontend already resolves offline from the folder,
/// nothing is fetched. A record file in the vendor folder lists, per frontend, the folders that
/// were added. Crates are known by name and version, never by where their files are.
/// </summary>
internal static class AddedCrates
{
    /// <summary>The record of the added crates, inside the vendor folder (cargo skips dot-files).</summary>
    internal const string RecordFileName = ".codebrix-added-crates";

    private const string RecordHeader = "# The crates CodeBrix.WebPlatform.FrontendBuilder added to this vendor folder from crates.io for the frontends (CrateMode.ApplicationAddsCrates): frontend, then crate folder. Build output; never edit.";

    /// <summary>The record's entries: the frontend (relative to the vendor folder) and a crate folder it needs.</summary>
    /// <param name="vendorDirectory">The vendor folder.</param>
    internal static IReadOnlyList<(string Frontend, string Folder)> ReadRecord(string vendorDirectory)
    {
        var path = Path.Combine(vendorDirectory, RecordFileName);
        if (!File.Exists(path))
        {
            return Array.Empty<(string, string)>();
        }

        return File.ReadAllLines(path, Encoding.UTF8)
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split('\t'))
            .Where(p => p.Length == 2)
            .Select(p => (p[0], p[1]))
            .ToList();
    }

    /// <summary>The provided crates (the platform's and the bundles'): every crate folder that is not an added one, name to versions.</summary>
    /// <param name="vendorDirectory">The vendor folder.</param>
    internal static IReadOnlyDictionary<string, HashSet<string>> Provided(string vendorDirectory)
    {
        var added = ReadRecord(vendorDirectory).Select(e => e.Folder).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var folder in PlatformCrates.ListCrates(vendorDirectory).Where(f => !added.Contains(f)))
        {
            var (name, version) = ReadCrate(vendorDirectory, folder);
            if (name == null)
            {
                continue;
            }

            if (!result.TryGetValue(name, out var versions))
            {
                result[name] = versions = new HashSet<string>(StringComparer.Ordinal);
            }

            versions.Add(version);
        }

        return result;
    }

    /// <summary>How a frontend is named in the record: its folder relative to the vendor folder.</summary>
    internal static string FrontendKey(string vendorDirectory, string frontendDirectory)
        => Path.GetRelativePath(vendorDirectory, frontendDirectory).Replace('\\', '/');

    /// <summary>
    /// The cargo configuration of the OFFLINE look, in the temporary copy: the build's own (the
    /// vendor folder replaces crates.io, offline), with the vendor folder and the shared crate by
    /// FULL path.
    /// </summary>
    /// <param name="sharedCrateDirectory">Where cargo finds the shared crate in the copy.</param>
    /// <param name="vendorDirectory">The vendor folder.</param>
    internal static string OfflineConfiguration(string sharedCrateDirectory, string vendorDirectory)
    {
        var text = new StringBuilder();
        text.Append(CargoConfiguration.Marker).Append('\n');
        text.Append("# TEMPORARY: the build's configuration, used while materializing looks whether the vendor folder\n");
        text.Append("# already serves the frontend (CrateMode.ApplicationAddsCrates).\n");
        text.Append("[source.crates-io]\n");
        text.Append("replace-with = \"").Append(CargoConfiguration.SourceName).Append("\"\n\n");
        text.Append("[source.").Append(CargoConfiguration.SourceName).Append("]\n");
        text.Append("directory = \"").Append(TomlPath(Path.GetFullPath(vendorDirectory))).Append("\"\n\n");
        text.Append("[net]\n");
        text.Append("offline = true\n\n");
        AppendSharedCratePatch(text, sharedCrateDirectory);
        return text.ToString();
    }

    /// <summary>
    /// The cargo configuration of the ONLINE resolution, in the temporary copy: crates.io as
    /// usual, with every provided crate and the shared crate given by FULL path, so that cargo
    /// resolves with the provided versions fixed.
    /// </summary>
    /// <param name="sharedCrateDirectory">Where cargo finds the shared crate in the copy.</param>
    /// <param name="vendorDirectory">The vendor folder (full path).</param>
    internal static string ResolutionConfiguration(string sharedCrateDirectory, string vendorDirectory)
    {
        var vendorPath = TomlPath(Path.GetFullPath(vendorDirectory));
        var added = ReadRecord(vendorDirectory).Select(e => e.Folder).ToHashSet(StringComparer.Ordinal);
        var text = new StringBuilder();
        text.Append(CargoConfiguration.Marker).Append('\n');
        text.Append("# TEMPORARY: written while materializing works out which crates the frontend adds from crates.io\n");
        text.Append("# (CrateMode.ApplicationAddsCrates), in a temporary copy of the frontend's manifests.\n");
        AppendSharedCratePatch(text, sharedCrateDirectory);
        foreach (var folder in PlatformCrates.ListCrates(vendorDirectory).Where(f => !added.Contains(f)))
        {
            var (name, version) = ReadCrate(vendorDirectory, folder);
            if (name == null)
            {
                continue;
            }

            text.Append('"').Append(name).Append('@').Append(version).Append("\" = { path = \"")
                .Append(vendorPath.TrimEnd('/') + "/" + folder)
                .Append("\", package = \"").Append(name).Append("\" }\n");
        }

        return text.ToString();
    }

    private static void AppendSharedCratePatch(StringBuilder text, string sharedCrateDirectory)
    {
        var shared = TomlPath(Path.GetFullPath(sharedCrateDirectory));
        text.Append("[patch.crates-io]\n");
        text.Append(SharedRustCrate.CrateName).Append(" = { path = \"").Append(shared).Append("\" }\n");
        text.Append(SharedRustCrate.TypesCrateName).Append(" = { path = \"").Append(shared).Append('/').Append(SharedRustCrate.TypesFolderName).Append("\" }\n");
        text.Append(SharedRustCrate.MacrosCrateName).Append(" = { path = \"").Append(shared).Append('/').Append(SharedRustCrate.MacrosFolderName).Append("\" }\n");
    }

    /// <summary>A full path as a TOML string's content: forward slashes, which cargo reads on every system, and a quote escaped.</summary>
    private static string TomlPath(string path) => path.Replace('\\', '/').Replace("\"", "\\\"", StringComparison.Ordinal);

    /// <summary>
    /// Works out the crates one frontend adds, in a TEMPORARY COPY of its manifests and lock file
    /// (<see cref="ResolutionCopy"/>): the frontend's own Cargo.lock and .cargo/config.toml are
    /// never written, so a dx build running meanwhile is not disturbed and a run stopped half-way
    /// leaves nothing changed. EVERY FEATURE of the frontend is switched on (cargo's lock file and
    /// cargo vendor cover the crates behind features too), and the crates to check and to vendor
    /// are read from the lock file the resolution wrote - the very set cargo vendor writes.
    /// First offline, against the vendor folder as it is: when that resolves, the frontend needs
    /// nothing new. Otherwise against crates.io with the provided crates fixed; the crates to add
    /// are taken with <c>cargo vendor</c> into a staging folder beside the vendor folder. Either
    /// way, a SECOND COPY of a provided crate that a frontend build can compile is a conflict and
    /// throws (<see cref="CrateConflicts"/>); one that only other platforms reach is kept. A git
    /// dependency, or one on another registry, is refused before anything is fetched.
    /// </summary>
    /// <exception cref="FrontendBuildException">A conflict (the message explains it), a git or
    /// other-registry dependency, cargo could not resolve the frontend's crates, or crates.io
    /// could not be reached.</exception>
    internal static async Task<AddedCratesOutcome> ResolveAsync(ProcessRunner runner, ApplicationPlan plan, string vendorDirectory, IReadOnlyDictionary<string, string> providerOf, CancellationToken cancellationToken)
    {
        var platformFolder = Path.GetDirectoryName(Path.GetFullPath(vendorDirectory));
        WorkFolders.RemoveLeftBehind(platformFolder, StagingPrefix);
        var added = ReadRecord(vendorDirectory).Select(e => e.Folder).ToHashSet(StringComparer.Ordinal);
        var provided = Provided(vendorDirectory);
        using var copy = await ResolutionCopy.CreateAsync(runner, plan.FrontendDirectory, plan.SharedCrateDirectory, (git, registries) => RefuseOtherSources(plan, git, registries), cancellationToken).ConfigureAwait(false);

        copy.WriteConfiguration(OfflineConfiguration(copy.SharedCrateDirectory, vendorDirectory));
        var probe = await runner.RunAsync("cargo", new[] { "metadata", "--format-version", "1", "--all-features", "--offline", "--manifest-path", copy.ManifestPath }, copy.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (probe.NotFound)
        {
            throw new FrontendBuildException("cargo was not found on PATH, and CrateMode.ApplicationAddsCrates needs it to work out the crates the frontend adds. Install Rust (CheckPrerequisitesAsync says how) and materialize again.");
        }

        if (probe.Succeeded && TryParse(probe.StandardOutput, out var offline) && copy.ReadLockFile() is { } offlineLock)
        {
            await RefuseConflictsAsync(runner, plan, vendorDirectory, offlineLock, offline, provided, providerOf, cancellationToken).ConfigureAwait(false);
            var folders = FoldersByCrate(vendorDirectory);
            var used = offlineLock.Packages
                .Where(p => p.Source != null && folders.ContainsKey((p.Name, p.Version)))
                .SelectMany(p => folders[(p.Name, p.Version)])
                .Where(added.Contains)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();
            return new AddedCratesOutcome(used, null);
        }

        var staging = WorkFolders.Reserve(platformFolder, StagingPrefix);
        runner.Say($"  working out the crates {plan.Subject} adds from crates.io ...");
        try
        {
            copy.WriteConfiguration(ResolutionConfiguration(copy.SharedCrateDirectory, vendorDirectory));
            var manifest = new[] { "--manifest-path", copy.ManifestPath };
            var lockText = copy.ReadLockText();
            if (lockText != null)
            {
                var locked = LockFileRules.ReadCratesIoPackages(lockText);
                var stale = LockFileRules.FindStale(locked, provided);
                if (stale.Count > 0)
                {
                    var arguments = LockFileRules.UpdateArguments(stale, locked).Where(a => a != "--offline").Concat(manifest).ToList();
                    var update = await runner.RunAsync("cargo", arguments, copy.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                    if (!update.Succeeded)
                    {
                        throw Unresolved(plan, update.Output);
                    }
                }
            }

            var resolve = await runner.RunAsync("cargo", new[] { "metadata", "--format-version", "1", "--all-features" }.Concat(manifest), copy.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            var lockFile = copy.ReadLockFile();
            if (!resolve.Succeeded || !TryParse(resolve.StandardOutput, out var metadata) || lockFile == null)
            {
                throw Unresolved(plan, resolve.Output);
            }

            RefuseOtherSources(plan,
                lockFile.Packages.Where(p => p.IsGit).Select(p => $"{p.Name} {p.Version} from {p.Source}").ToList(),
                lockFile.Packages.Where(p => p.IsRegistry && !IsCratesIo(p.Source)).Select(p => $"{p.Name} {p.Version} from {p.Source}").ToList());
            var others = await RefuseConflictsAsync(runner, plan, vendorDirectory, lockFile, metadata, provided, providerOf, cancellationToken).ConfigureAwait(false);
            var needed = lockFile.Packages.Where(p => p.Source != null).Select(p => (p.Name, p.Version)).Distinct().ToList();
            if (needed.Count == 0)
            {
                WorkFolders.Release(staging);
                return new AddedCratesOutcome(Array.Empty<string>(), null);
            }

            if (others.Count > 0)
            {
                runner.Say("  " + CrateConflicts.DescribeOtherPlatformsOnly(others, (await Platforms(runner, cancellationToken).ConfigureAwait(false))?.Host.Triple ?? "?"));
            }

            var vendor = await runner.RunAsync("cargo", new[] { "vendor", "--versioned-dirs", "--no-delete", "--quiet" }.Concat(manifest).Append(staging), copy.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!vendor.Succeeded)
            {
                throw Unresolved(plan, vendor.Output);
            }

            //The set cargo vendor wrote must be the set that was checked: the lock file's.
            var staged = PlatformCrates.ListCrates(staging);
            var stagedCrates = staged.Select(f => ReadCrate(staging, f)).Where(c => c.Name != null).Distinct().ToHashSet();
            if (!stagedCrates.SetEquals(needed))
            {
                throw new FrontendBuildException($"cargo vendor wrote other crates for the frontend '{plan.FrontendDirectory}' than its resolution names (CrateMode.ApplicationAddsCrates), so nothing was added. Resolution only: {Listed(needed.Except(stagedCrates))}; vendored only: {Listed(stagedCrates.Except(needed))}. Materialize again; when it repeats, report it with the frontend's Cargo.toml.");
            }

            return new AddedCratesOutcome(staged, staging);
        }
        catch
        {
            WorkFolders.Release(staging);
            throw;
        }
    }

    /// <summary>The start of a staging folder's name, beside the vendor folder (then the process id and a guid).</summary>
    internal const string StagingPrefix = ".codebrix-added-";

    private static string Listed(IEnumerable<(string Name, string Version)> crates)
    {
        var list = crates.Select(c => c.Name + " " + c.Version).OrderBy(c => c, StringComparer.Ordinal).ToList();
        return list.Count == 0 ? "none" : string.Join(", ", list);
    }

    private static bool IsCratesIo(string source)
        => string.Equals(source, CargoMetadata.CratesIoSource, StringComparison.Ordinal) || string.Equals(source, CargoMetadata.CratesIoSparseSource, StringComparison.Ordinal);

    /// <summary>The vendor folder's crate folders by the crate they hold (name and version).</summary>
    private static Dictionary<(string Name, string Version), List<string>> FoldersByCrate(string vendorDirectory)
    {
        var result = new Dictionary<(string, string), List<string>>();
        foreach (var folder in PlatformCrates.ListCrates(vendorDirectory))
        {
            var crate = ReadCrate(vendorDirectory, folder);
            if (crate.Name == null)
            {
                continue;
            }

            if (!result.TryGetValue(crate, out var list))
            {
                result[crate] = list = new List<string>();
            }

            list.Add(folder);
        }

        return result;
    }

    /// <summary>
    /// Refuses a frontend whose manifests or resolution name a git repository or a registry
    /// other than crates.io, before anything is fetched from it.
    /// </summary>
    private static void RefuseOtherSources(ApplicationPlan plan, IReadOnlyList<string> git, IReadOnlyList<string> registries)
    {
        if (git.Count == 0 && registries.Count == 0)
        {
            return;
        }

        var text = new StringBuilder();
        text.Append($"The frontend '{plan.FrontendDirectory}' names crates that come from neither crates.io nor a path crate of its own (CrateMode.ApplicationAddsCrates):");
        foreach (var item in git.Distinct(StringComparer.Ordinal))
        {
            text.Append(Environment.NewLine).Append("  - a git dependency: ").Append(item);
        }

        foreach (var item in registries.Distinct(StringComparer.Ordinal))
        {
            text.Append(Environment.NewLine).Append("  - a dependency on another registry: ").Append(item);
        }

        text.Append(Environment.NewLine).Append("CrateMode.ApplicationAddsCrates takes the crates a frontend adds from crates.io only: they are fetched into the frontend's vendor folder beside the crates the platform and its packages bring, and every build runs OFFLINE from that one folder, so that cargo can never take a crate from anywhere else. A git repository or another registry is not fetched that way, so this is refused and nothing was fetched.");
        text.Append(Environment.NewLine).Append("What to do: use a release of the crate published on crates.io; or copy the crate's source into a path crate of the application's own beside the frontend and name it by path (\"name = { path = \\\"../name\\\" }\"; its own dependencies then come from crates.io as the frontend's do).");
        throw new FrontendBuildException(text.ToString());
    }

    /// <summary>
    /// Throws for every second copy of a provided crate a frontend build can compile, with the
    /// explanation; a conflicting copy that an earlier run put into the vendor folder (when only
    /// other platforms reached it) is taken out again, so that no build uses it meanwhile.
    /// </summary>
    /// <returns>The second copies only other platforms reach.</returns>
    private static async Task<IReadOnlyList<SecondCopy>> RefuseConflictsAsync(ProcessRunner runner, ApplicationPlan plan, string vendorDirectory, CargoLockFile lockFile, CargoMetadata metadata, IReadOnlyDictionary<string, HashSet<string>> provided, IReadOnlyDictionary<string, string> providerOf, CancellationToken cancellationToken)
    {
        var candidates = CrateConflicts.Find(lockFile, metadata, provided, CrateReach.Everything(metadata));
        if (candidates.Conflicts.Count == 0)
        {
            return Array.Empty<SecondCopy>();
        }

        var platforms = await Platforms(runner, cancellationToken).ConfigureAwait(false);
        var reach = platforms == null ? CrateReach.Everything(metadata) : CrateReach.Walk(metadata, platforms.Value.Target, platforms.Value.Host);
        var (conflicts, others) = CrateConflicts.Find(lockFile, metadata, provided, reach);
        if (conflicts.Count == 0)
        {
            return others;
        }

        Withdraw(vendorDirectory, conflicts);
        var explanations = CrateConflicts.Explain(metadata, conflicts, provided, providerOf, reach.Dependents);
        var message = CrateConflicts.Message(plan.FrontendDirectory, explanations);
        if (platforms == null)
        {
            message += Environment.NewLine + "(rustc could not be asked which platforms these crates are compiled for, so every crate of the resolution was counted.)";
        }

        throw new FrontendBuildException(message);
    }

    /// <summary>Takes added crate folders of these crates out of the vendor folder and its record.</summary>
    private static void Withdraw(string vendorDirectory, IReadOnlyList<SecondCopy> crates)
    {
        var record = ReadRecord(vendorDirectory);
        var folders = FoldersByCrate(vendorDirectory);
        var withdrawn = crates
            .Where(c => folders.ContainsKey((c.Name, c.Version)))
            .SelectMany(c => folders[(c.Name, c.Version)])
            .Where(f => record.Any(e => e.Folder == f))
            .ToHashSet(StringComparer.Ordinal);
        if (withdrawn.Count == 0)
        {
            return;
        }

        foreach (var folder in withdrawn)
        {
            WorkFolders.DeleteQuietly(Path.Combine(vendorDirectory, folder));
        }

        WriteRecord(vendorDirectory, record.Where(e => !withdrawn.Contains(e.Folder)).ToList());
    }

    private static readonly SemaphoreSlim PlatformsGate = new(1, 1);

    private static (CargoTargetPlatform Target, CargoTargetPlatform Host)? _platforms;

    /// <summary>
    /// The browser's platform and the build machine's, from rustc (asked once per process);
    /// null when rustc cannot say.
    /// </summary>
    private static async Task<(CargoTargetPlatform Target, CargoTargetPlatform Host)?> Platforms(ProcessRunner runner, CancellationToken cancellationToken)
    {
        await PlatformsGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_platforms != null)
            {
                return _platforms;
            }

            var version = await runner.RunAsync("rustc", new[] { "-vV" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            var host = version.Succeeded
                ? version.StandardOutput.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("host:", StringComparison.Ordinal)).Select(l => l.Substring(5).Trim()).FirstOrDefault()
                : null;
            if (string.IsNullOrEmpty(host))
            {
                return null;
            }

            var hostCfg = await runner.RunAsync("rustc", new[] { "--print", "cfg" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            var targetCfg = await runner.RunAsync("rustc", new[] { "--print", "cfg", "--target", CargoTargetPlatform.WebAssemblyTriple }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!hostCfg.Succeeded || !targetCfg.Succeeded)
            {
                return null;
            }

            _platforms = (new CargoTargetPlatform(CargoTargetPlatform.WebAssemblyTriple, targetCfg.StandardOutput), new CargoTargetPlatform(host, hostCfg.StandardOutput));
            return _platforms;
        }
        finally
        {
            PlatformsGate.Release();
        }
    }

    /// <summary>
    /// Puts the added crates of the frontends just resolved into the vendor folder and updates
    /// the record; the entries of frontends not resolved this time are kept. Folders no frontend
    /// needs any more are removed. The staging folders are removed.
    /// </summary>
    /// <returns>True when a crate folder was added or removed.</returns>
    internal static bool Merge(string vendorDirectory, IReadOnlyList<(string Frontend, AddedCratesOutcome Outcome)> resolved)
    {
        var keys = resolved.Select(r => r.Frontend).ToHashSet(StringComparer.Ordinal);
        var old = ReadRecord(vendorDirectory);
        var entries = old.Where(e => !keys.Contains(e.Frontend))
            .Concat(resolved.SelectMany(r => r.Outcome.Folders.Select(f => (r.Frontend, Folder: f))))
            .Distinct()
            .OrderBy(e => e.Item1, StringComparer.Ordinal).ThenBy(e => e.Item2, StringComparer.Ordinal)
            .ToList();
        var needed = entries.Select(e => e.Item2).ToHashSet(StringComparer.Ordinal);
        var changed = false;
        try
        {
            foreach (var (_, outcome) in resolved)
            {
                if (outcome.StagingDirectory == null)
                {
                    continue;
                }

                foreach (var folder in outcome.Folders)
                {
                    var target = Path.Combine(vendorDirectory, folder);
                    if (!Directory.Exists(target))
                    {
                        Directory.Move(Path.Combine(outcome.StagingDirectory, folder), target);
                        changed = true;
                    }
                }
            }

            foreach (var folder in old.Select(e => e.Folder).Distinct(StringComparer.Ordinal).Where(f => !needed.Contains(f)))
            {
                var target = Path.Combine(vendorDirectory, folder);
                if (Directory.Exists(target))
                {
                    Directory.Delete(target, recursive: true);
                    changed = true;
                }
            }

            WriteRecord(vendorDirectory, entries);
        }
        finally
        {
            foreach (var (_, outcome) in resolved)
            {
                if (outcome.StagingDirectory != null)
                {
                    WorkFolders.Release(outcome.StagingDirectory);
                }
            }
        }

        return changed;
    }

    /// <summary>Removes the staging folder of an outcome that will not be merged.</summary>
    internal static void Discard(AddedCratesOutcome outcome)
    {
        if (outcome?.StagingDirectory != null)
        {
            WorkFolders.Release(outcome.StagingDirectory);
        }
    }

    /// <summary>Writes the record (removes it when it has no entry), only when its content changes.</summary>
    private static void WriteRecord(string vendorDirectory, IReadOnlyList<(string Frontend, string Folder)> entries)
    {
        var path = Path.Combine(vendorDirectory, RecordFileName);
        if (entries.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        var text = RecordHeader + "\n" + string.Concat(entries.Select(e => e.Frontend + "\t" + e.Folder + "\n"));
        if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != text)
        {
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }

    /// <summary>"name version" of the crate folders the record lists for one frontend.</summary>
    internal static IReadOnlyList<string> Describe(string vendorDirectory, IEnumerable<string> folders)
        => folders.Select(f => ReadCrate(vendorDirectory, f)).Where(c => c.Name != null).Select(c => c.Name + " " + c.Version).ToList();

    private static (string Name, string Version) ReadCrate(string vendorDirectory, string folder)
    {
        var manifest = Path.Combine(vendorDirectory, folder, "Cargo.toml");
        return File.Exists(manifest) ? CrateBundleMerge.ReadPackage(File.ReadAllText(manifest, Encoding.UTF8)) : (null, null);
    }

    private static bool TryParse(string json, out CargoMetadata metadata)
    {
        metadata = null;
        try
        {
            metadata = CargoMetadata.Parse(json);
            return metadata.HasResolve;
        }
        catch (Exception exception) when (exception is RustToolsException or FormatException or System.Text.Json.JsonException or ArgumentException)
        {
            return false;
        }
    }

    private static FrontendBuildException Unresolved(ApplicationPlan plan, string output)
        => new($"The crates of the frontend '{plan.FrontendDirectory}' could not be worked out together with the crates the platform and the registered crate bundles provide (CrateMode.ApplicationAddsCrates; this needs crates.io). cargo said:" + Environment.NewLine
            + OutputText.Tail(output, 25) + Environment.NewLine
            + "When cargo reports that it failed to select a version, one of the frontend's crates asks for a version of a crate the platform provides that the provided version does not satisfy (cargo names both above): use a release of that crate that accepts the provided version, or releases of the platform and its packages that carry the version needed. Nothing was added to the vendor folder, and the frontend's Cargo.lock was not touched (the crates are worked out in a temporary copy).");
}
