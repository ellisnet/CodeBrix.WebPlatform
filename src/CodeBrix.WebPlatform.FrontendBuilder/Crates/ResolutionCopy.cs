using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.RustTools;
using CodeBrix.RustTools.Projects;
using CodeBrix.TomlParse;
using CodeBrix.TomlParse.Model;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// A TEMPORARY COPY of what cargo reads to resolve a frontend, so that working out the crates it
/// adds (<see cref="AddedCrates"/>) never writes the frontend's own <c>Cargo.lock</c> or
/// <c>.cargo/config.toml</c>: a dx build running meanwhile reads and writes both, and a run
/// stopped half-way would leave them changed. Every <c>Cargo.toml</c> cargo reads for the
/// frontend - its own, its workspace's root and members, the path crates they name by a
/// relative path, and the materialized shared crate - is copied BYTE FOR BYTE to the same place
/// relative to the others, inside a folder under the system's temporary folder, so that every
/// relative path in them means what it means at home; the source files cargo looks for to find
/// a package's targets (<c>src/lib.rs</c>, <c>src/main.rs</c>, <c>src/bin</c>, <c>build.rs</c>)
/// are empty stand-ins (resolving never reads them); the workspace's <c>Cargo.lock</c> is copied
/// beside its manifest. cargo then runs in the temporary folder, whose <c>.cargo/config.toml</c>
/// is the one written for the step, with <c>--manifest-path</c> pointing at the copy (cargo
/// reads configuration from the folder it runs in and those above it, not from the manifest's).
/// A path crate named by a FULL path is not copied: cargo reads it where it is. Folders are
/// followed by their real path (symbolic links resolved), as cargo does.
/// </summary>
internal sealed class ResolutionCopy : IDisposable
{
    /// <summary>The start of the temporary folder's name (then the process id and a guid).</summary>
    internal const string FolderPrefix = "codebrix-webplatform-resolve-";

    private static readonly string[] DependencyTables = { "dependencies", "dev-dependencies", "dev_dependencies", "build-dependencies", "build_dependencies" };

    private static readonly string[] TargetStandIns = { "src/lib.rs", "src/main.rs", "build.rs" };

    private readonly string _ancestor;

    private ResolutionCopy(string root, string ancestor)
    {
        Root = root;
        _ancestor = ancestor;
    }

    /// <summary>The temporary folder: cargo runs here, and its <c>.cargo/config.toml</c> is the step's.</summary>
    internal string Root { get; }

    /// <summary>The copy of the frontend's <c>Cargo.toml</c>.</summary>
    internal string ManifestPath { get; private set; }

    /// <summary>The copy of the workspace's <c>Cargo.lock</c> (it may not exist yet).</summary>
    internal string LockPath { get; private set; }

    /// <summary>Where cargo finds the frontend's shared crate in the copy.</summary>
    internal string SharedCrateDirectory { get; private set; }

    /// <summary>
    /// Makes the copy of a frontend.
    /// </summary>
    /// <param name="runner">Runs cargo (it lists the workspace's members).</param>
    /// <param name="frontendDirectory">The frontend folder.</param>
    /// <param name="sharedCrateDirectory">The frontend's materialized shared crate.</param>
    /// <param name="refuseOtherSources">Called with the dependencies on a git repository and on a
    /// registry other than crates.io that the manifests name ("name from where (table of
    /// manifest)"); throws to refuse them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="FrontendBuildException">cargo is missing, or cannot read the frontend's
    /// manifests.</exception>
    internal static async Task<ResolutionCopy> CreateAsync(ProcessRunner runner, string frontendDirectory, string sharedCrateDirectory, Action<IReadOnlyList<string>, IReadOnlyList<string>> refuseOtherSources, CancellationToken cancellationToken)
    {
        WorkFolders.RemoveLeftBehind(Path.GetTempPath(), FolderPrefix);
        var root = WorkFolders.Reserve(Path.GetTempPath(), FolderPrefix);
        try
        {
            Directory.CreateDirectory(root);
            var frontend = RealPath.Of(frontendDirectory);
            var shared = RealPath.Of(sharedCrateDirectory);
            //Git and other-registry dependencies are refused before cargo is asked anything (cargo
            //cannot even read a manifest naming a registry it has no configuration for).
            var git = new List<string>();
            var registries = new List<string>();
            Collect(new[] { frontend, shared }, git, registries);
            refuseOtherSources(git, registries);
            var workspace = await ReadWorkspaceAsync(runner, root, frontend, cancellationToken).ConfigureAwait(false);
            git.Clear();
            registries.Clear();
            var copied = Collect(new[] { frontend, shared, workspace.Root }.Concat(workspace.Members), git, registries);
            refuseOtherSources(git, registries);

            //Only folders on the frontend's drive can be named relatively; any other is read where it is.
            var drive = Path.GetPathRoot(frontend);
            copied = copied.Where(d => string.Equals(Path.GetPathRoot(d), drive, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)).ToList();
            var copy = new ResolutionCopy(root, CommonAncestor(copied.Append(frontend).Append(workspace.Root ?? frontend).ToList()));
            foreach (var directory in copied)
            {
                copy.CopyManifest(directory);
            }

            copy.ManifestPath = Path.Combine(copy.Mirror(frontend), CargoManifest.FileName);
            var lockDirectory = workspace.Root ?? frontend;
            copy.LockPath = Path.Combine(copy.Mirror(lockDirectory), LockFileRules.FileName);
            var lockFile = Path.Combine(lockDirectory, LockFileRules.FileName);
            if (File.Exists(lockFile))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(copy.LockPath));
                File.Copy(lockFile, copy.LockPath, overwrite: true);
            }

            copy.SharedCrateDirectory = copied.Contains(shared, PathComparer) ? copy.Mirror(shared) : shared;
            return copy;
        }
        catch
        {
            WorkFolders.Release(root);
            throw;
        }
    }

    /// <summary>
    /// The folders whose Cargo.toml cargo reads for these: they and every folder they name by a
    /// relative path, followed to the end (folders without a Cargo.toml are left out).
    /// </summary>
    private static List<string> Collect(IEnumerable<string> starts, List<string> git, List<string> registries)
    {
        var copied = new List<string>();
        var seen = new HashSet<string>(PathComparer);
        var queue = new Queue<string>();
        foreach (var start in starts.Where(s => s != null))
        {
            if (seen.Add(start))
            {
                queue.Enqueue(start);
            }
        }

        while (queue.Count > 0)
        {
            var directory = queue.Dequeue();
            var manifest = Path.Combine(directory, CargoManifest.FileName);
            if (!File.Exists(manifest))
            {
                continue;
            }

            copied.Add(directory);
            foreach (var next in References(manifest, directory, git, registries))
            {
                if (seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return copied;
    }

    /// <summary>Writes the cargo configuration of the next step (<c>.cargo/config.toml</c> of <see cref="Root"/>).</summary>
    /// <param name="text">The configuration.</param>
    internal void WriteConfiguration(string text)
    {
        Directory.CreateDirectory(Path.Combine(Root, ".cargo"));
        File.WriteAllText(Path.Combine(Root, ".cargo", "config.toml"), text, new UTF8Encoding(false));
    }

    /// <summary>The copy's lock file as cargo left it; null when there is none.</summary>
    internal CargoLockFile ReadLockFile()
    {
        try
        {
            return File.Exists(LockPath) ? CargoLockFile.Parse(File.ReadAllText(LockPath, Encoding.UTF8), LockPath) : null;
        }
        catch (RustToolsException)
        {
            return null;
        }
    }

    /// <summary>The copy's lock file text; null when there is none.</summary>
    internal string ReadLockText() => File.Exists(LockPath) ? File.ReadAllText(LockPath, Encoding.UTF8) : null;

    /// <summary>Removes the temporary folder.</summary>
    public void Dispose() => WorkFolders.Release(Root);

    private static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private string Mirror(string directory)
    {
        var relative = Path.GetRelativePath(_ancestor, directory);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            //Never write outside the temporary folder.
            throw new InvalidOperationException($"'{directory}' is not inside '{_ancestor}'.");
        }

        return relative == "." ? Path.Combine(Root, "m") : Path.Combine(Root, "m", relative);
    }

    private void CopyManifest(string directory)
    {
        var mirror = Mirror(directory);
        Directory.CreateDirectory(mirror);
        File.Copy(Path.Combine(directory, CargoManifest.FileName), Path.Combine(mirror, CargoManifest.FileName), overwrite: true);
        var standIns = TargetStandIns.Where(f => File.Exists(Path.Combine(directory, f))).ToList();
        var bins = Path.Combine(directory, "src", "bin");
        if (Directory.Exists(bins))
        {
            standIns.AddRange(Directory.EnumerateFiles(bins, "*.rs").Select(f => "src/bin/" + Path.GetFileName(f)));
            standIns.AddRange(Directory.EnumerateDirectories(bins).Where(d => File.Exists(Path.Combine(d, "main.rs"))).Select(d => "src/bin/" + Path.GetFileName(d) + "/main.rs"));
        }

        foreach (var standIn in standIns)
        {
            var path = Path.Combine(mirror, standIn.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, string.Empty);
        }
    }

    /// <summary>
    /// The folders a manifest names by a RELATIVE path (path dependencies of every kind and
    /// platform, the workspace's dependencies, [patch] and [replace] entries, the package's
    /// workspace root), as real paths; and its git and other-registry dependencies.
    /// </summary>
    private static IEnumerable<string> References(string manifest, string directory, List<string> git, List<string> registries)
    {
        TomlTable document;
        try
        {
            document = TomlSerializer.Deserialize<TomlTable>(File.ReadAllText(manifest, Encoding.UTF8), new TomlSerializerOptions { SourceName = manifest });
        }
        catch (TomlException)
        {
            //cargo reports a manifest it cannot read, with the place; nothing to follow here.
            return Array.Empty<string>();
        }

        var found = new List<string>();
        void Entry(string name, object value, string where)
        {
            if (value is not TomlTable detail)
            {
                return;
            }

            if (detail.TryGetValue("path", out var path) && path is string relative && relative.Length > 0 && !Path.IsPathRooted(relative))
            {
                found.Add(RealPath.Of(Path.Combine(directory, relative)));
            }

            if (detail.TryGetValue("git", out var url) && url is string gitUrl)
            {
                git.Add($"{name} from {gitUrl} ({where} of {manifest})");
            }

            if (detail.TryGetValue("registry", out var registry) && registry is string registryName)
            {
                registries.Add($"{name} from the registry '{registryName}' ({where} of {manifest})");
            }
            else if (detail.TryGetValue("registry-index", out var index) && index is string indexUrl)
            {
                registries.Add($"{name} from the registry at {indexUrl} ({where} of {manifest})");
            }
        }

        void Tables(TomlTable owner, string prefix)
        {
            foreach (var table in DependencyTables)
            {
                if (owner.TryGetValue(table, out var value) && value is TomlTable dependencies)
                {
                    foreach (var pair in dependencies)
                    {
                        Entry(pair.Key, pair.Value, prefix + table);
                    }
                }
            }
        }

        Tables(document, string.Empty);
        if (document.TryGetValue("target", out var targets) && targets is TomlTable platforms)
        {
            foreach (var platform in platforms)
            {
                if (platform.Value is TomlTable table)
                {
                    Tables(table, $"[target.'{platform.Key}'] ");
                }
            }
        }

        if (document.TryGetValue("workspace", out var workspaceValue) && workspaceValue is TomlTable workspace)
        {
            if (workspace.TryGetValue("dependencies", out var shared) && shared is TomlTable sharedDependencies)
            {
                foreach (var pair in sharedDependencies)
                {
                    Entry(pair.Key, pair.Value, "[workspace.dependencies]");
                }
            }
        }

        if (document.TryGetValue("patch", out var patchValue) && patchValue is TomlTable patches)
        {
            foreach (var source in patches)
            {
                if (source.Value is TomlTable entries)
                {
                    foreach (var pair in entries)
                    {
                        Entry(pair.Key, pair.Value, $"[patch.{source.Key}]");
                    }
                }
            }
        }

        if (document.TryGetValue("replace", out var replaceValue) && replaceValue is TomlTable replacements)
        {
            foreach (var pair in replacements)
            {
                Entry(pair.Key, pair.Value, "[replace]");
            }
        }

        if ((document.TryGetValue("package", out var packageValue) || document.TryGetValue("project", out packageValue))
            && packageValue is TomlTable package && package.TryGetValue("workspace", out var root) && root is string rootPath && rootPath.Length > 0 && !Path.IsPathRooted(rootPath))
        {
            found.Add(RealPath.Of(Path.Combine(directory, rootPath)));
        }

        return found;
    }

    /// <summary>The workspace the frontend belongs to: its root folder and its members' folders (cargo's own answer).</summary>
    private static async Task<(string Root, IReadOnlyList<string> Members)> ReadWorkspaceAsync(ProcessRunner runner, string temporary, string frontend, CancellationToken cancellationToken)
    {
        var run = await runner.RunAsync("cargo", new[] { "metadata", "--format-version", "1", "--no-deps", "--offline", "--manifest-path", Path.Combine(frontend, CargoManifest.FileName) }, temporary, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (run.NotFound)
        {
            throw new FrontendBuildException("cargo was not found on PATH, and CrateMode.ApplicationAddsCrates needs it to work out the crates the frontend adds. Install Rust (CheckPrerequisitesAsync says how) and materialize again.");
        }

        if (!run.Succeeded)
        {
            throw new FrontendBuildException($"cargo could not read the manifests of the frontend '{frontend}' (CrateMode.ApplicationAddsCrates works out the crates it adds from them). cargo said:" + Environment.NewLine + OutputText.Tail(run.Output, 25));
        }

        try
        {
            var metadata = CargoMetadata.Parse(run.StandardOutput);
            var members = metadata.Packages.Where(p => !string.IsNullOrEmpty(p.ManifestPath)).Select(p => RealPath.Of(Path.GetDirectoryName(p.ManifestPath))).ToList();
            var root = string.IsNullOrEmpty(metadata.WorkspaceRoot) ? frontend : RealPath.Of(metadata.WorkspaceRoot);
            return (root, members);
        }
        catch (Exception exception) when (exception is RustToolsException or FormatException or System.Text.Json.JsonException or ArgumentException)
        {
            return (frontend, Array.Empty<string>());
        }
    }

    private static string CommonAncestor(IReadOnlyList<string> directories)
    {
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        var first = directories[0];
        var root = Path.GetPathRoot(first) ?? string.Empty;
        var common = first.Substring(root.Length).Split(separators, StringSplitOptions.RemoveEmptyEntries).ToList();
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var other in directories.Skip(1))
        {
            var parts = other.Substring(root.Length).Split(separators, StringSplitOptions.RemoveEmptyEntries);
            var length = 0;
            while (length < common.Count && length < parts.Length && string.Equals(common[length], parts[length], comparison))
            {
                length++;
            }

            common.RemoveRange(length, common.Count - length);
        }

        return Path.Combine(new[] { root }.Concat(common).ToArray());
    }
}
