using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// The platform's crates: every crate a platform frontend may use without adding crates of its
/// own, as crates.io published them - except web-sys, whose additive declarations are released
/// (see <see cref="ReleasedWebSysFeatures"/>), and the crates the notices name as modified; every
/// modified file carries a notice of the change - and the third-party notices for them. The package
/// carries them as ONE archive, which it copies beside the build program as
/// <c>&lt;build program folder&gt;/frontend-crates/platform-crates.zip</c>, with
/// <c>THIRD-PARTY-NOTICES-PlatformCrates.txt</c> beside it.
/// <see cref="PlatformFrontend.MaterializeAsync"/> writes the crates into the frontend as a vendor
/// folder (see <see cref="CrateMode"/>).
/// </summary>
public static class PlatformCrates
{
    /// <summary>The folder, beside the build program, that holds the archive and the notices.</summary>
    public const string FolderName = "frontend-crates";

    /// <summary>The file name of the archive of the crates.</summary>
    public const string ArchiveFileName = "platform-crates.zip";

    /// <summary>
    /// The file name of the generated third-party notices for the platform's crates and the
    /// shared crate's own third-party code. Everything the platform compiles into an
    /// application's WebAssembly file is recorded in it; a built site should carry it.
    /// </summary>
    public const string NoticesFileName = "THIRD-PARTY-NOTICES-PlatformCrates.txt";

    /// <summary>
    /// The file, inside a materialized vendor folder, that records which archive it was written
    /// from (its SHA-256). cargo ignores files whose names start with a dot.
    /// </summary>
    public const string StampFileName = ".codebrix-platform-crates";

    /// <summary>
    /// The start of the marker line: a lock file whose leading comment lines include a line that
    /// starts with this text is kept in step by <see cref="PlatformFrontend.MaterializeAsync"/>.
    /// The rest of the sentence may be reworded in a later version; this start stays.
    /// </summary>
    public const string LockFileMarkerPrefix = "# CodeBrix.WebPlatform keeps this file in step";

    /// <summary>
    /// The marker line <see cref="PlatformFrontend.MaterializeAsync"/> writes as the THIRD line of
    /// a starting <c>Cargo.lock</c>, directly after cargo's own two header comment lines (cargo
    /// keeps a comment there when it rewrites the file). While the line is there, Materialize
    /// updates exactly the entries that name a version of a crate the vendor folder no longer
    /// holds; removing the line hands the file to the developer.
    /// </summary>
    public const string LockFileMarker = LockFileMarkerPrefix + " with the platform's crates. Remove this line to manage the file yourself.";

    private const string LockResourceName = "CodeBrix.WebPlatform.FrontendBuilder.PlatformCrates/Cargo.lock";

    private const string ReleasedWebSysFeaturesResourceName = "CodeBrix.WebPlatform.FrontendBuilder.PlatformCrates/web-sys-released-features.txt";

    private const string PatchedCratesResourceName = "CodeBrix.WebPlatform.FrontendBuilder.PlatformCrates/patched-crates.txt";

    /// <summary>
    /// The cargo features of the platform's web-sys whose binding files carry RELEASED
    /// declarations: declarations that crates.io's web-sys hides unless the build sets
    /// <c>--cfg=web_sys_unstable_apis</c>, and that the platform's copy has without it (every such
    /// declaration that only ADDS to web-sys; the ones that would replace a stable form stay
    /// hidden). The platform never sets that switch, and neither does an application. A crate
    /// uses a released declaration by switching on the feature like any other web-sys feature;
    /// a package that brings a crate bundle can report which of these features its crates name.
    /// Sorted, one name each.
    /// </summary>
    public static IReadOnlyList<string> ReleasedWebSysFeatures
        => ReleasedWebSysFeaturesText.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .ToList();

    /// <summary>
    /// The text of the list behind <see cref="ReleasedWebSysFeatures"/>, as the repository
    /// generates it: comment lines starting with <c>#</c>, then one feature name per line.
    /// </summary>
    public static string ReleasedWebSysFeaturesText
    {
        get
        {
            using var stream = typeof(PlatformCrates).GetTypeInfo().Assembly.GetManifestResourceStream(ReleasedWebSysFeaturesResourceName)
                ?? throw new InvalidOperationException($"The resource '{ReleasedWebSysFeaturesResourceName}' is missing from the assembly.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }

    /// <summary>
    /// The folder that holds the archive and the notices below an application's base folder.
    /// </summary>
    /// <param name="applicationBaseDirectory">The build program's base folder; <c>null</c> means
    /// <see cref="AppContext.BaseDirectory"/>.</param>
    public static string GetDirectory(string applicationBaseDirectory = null)
        => Path.Combine(string.IsNullOrWhiteSpace(applicationBaseDirectory) ? AppContext.BaseDirectory : applicationBaseDirectory, FolderName);

    /// <summary>The archive of the crates below an application's base folder.</summary>
    /// <param name="applicationBaseDirectory">The build program's base folder; <c>null</c> means
    /// <see cref="AppContext.BaseDirectory"/>.</param>
    public static string GetArchivePath(string applicationBaseDirectory = null) => Path.Combine(GetDirectory(applicationBaseDirectory), ArchiveFileName);

    /// <summary>The notices file below an application's base folder.</summary>
    /// <param name="applicationBaseDirectory">The build program's base folder; <c>null</c> means
    /// <see cref="AppContext.BaseDirectory"/>.</param>
    public static string GetNoticesPath(string applicationBaseDirectory = null) => Path.Combine(GetDirectory(applicationBaseDirectory), NoticesFileName);

    /// <summary>
    /// The third-party notices for everything the platform puts into an application's
    /// WebAssembly file: the platform's crates (each with its licence and licence text) and the
    /// third-party code in the shared crate. An application adds its own notices (for crates it
    /// adds, its stylesheet tool and so on) and serves the whole with its site.
    /// </summary>
    /// <param name="applicationBaseDirectory">The build program's base folder; <c>null</c> means
    /// <see cref="AppContext.BaseDirectory"/>.</param>
    /// <returns>The text (UTF-8, line feeds).</returns>
    /// <exception cref="FrontendBuildException">The notices file is not beside the build program
    /// (the package was not restored, or the program was copied without its frontend-crates
    /// folder).</exception>
    public static string ReadNotices(string applicationBaseDirectory = null)
    {
        var path = GetNoticesPath(applicationBaseDirectory);
        if (!File.Exists(path))
        {
            throw new FrontendBuildException(MissingMessage(path));
        }

        return File.ReadAllText(path, Encoding.UTF8);
    }

    /// <summary>
    /// The platform's <c>Cargo.lock</c>: the versions of the platform's crates.
    /// <see cref="PlatformFrontend.MaterializeAsync"/> writes it into a frontend that has no lock
    /// file yet, so that cargo starts from the platform's versions, with <see cref="LockFileMarker"/>
    /// added as its third line; from then on the lock file is the application's own.
    /// </summary>
    public static string LockFileText
    {
        get
        {
            using var stream = typeof(PlatformCrates).GetTypeInfo().Assembly.GetManifestResourceStream(LockResourceName)
                ?? throw new InvalidOperationException($"The resource '{LockResourceName}' is missing from the assembly.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }

    /// <summary>
    /// Makes a folder hold exactly the platform's crates and the crates the registered bundles
    /// add. Nothing is done when the folder's stamp says it was written from the same archives;
    /// otherwise everything is unpacked next to it and swapped in, and the stamp is written last.
    /// Either way the folder's own <c>.gitignore</c> (the rule <c>*</c>) is written when it is
    /// missing or differs, so that git ignores the folder; cargo's directory source skips
    /// dot-files, as it does the stamp.
    /// </summary>
    /// <param name="merge">The platform's archive and the checked bundles.</param>
    /// <param name="directory">The vendor folder; it belongs to this method.</param>
    /// <returns>True when the folder was (re)written.</returns>
    /// <exception cref="FrontendBuildException">An archive cannot be read, or the folder holds
    /// something this library did not write.</exception>
    internal static bool ExtractTo(CrateBundleMerge merge, string directory) => ExtractTo(merge, directory, out _);

    /// <summary>
    /// <see cref="ExtractTo(CrateBundleMerge, string)"/>, also naming every crate whose CONTENT
    /// changed under the same name and version (its <c>.cargo-checksum.json</c> differs from the
    /// one the folder held): cargo does not compile such a crate again by itself (see
    /// <see cref="CompiledCrates"/>).
    /// </summary>
    /// <param name="merge">The platform's archive and the checked bundles.</param>
    /// <param name="directory">The vendor folder; it belongs to this method.</param>
    /// <param name="changedCrates">The package names of the crates whose content changed.</param>
    /// <returns>True when the folder was (re)written.</returns>
    internal static bool ExtractTo(CrateBundleMerge merge, string directory, out IReadOnlyList<string> changedCrates)
    {
        changedCrates = Array.Empty<string>();
        var root = Path.GetFullPath(directory);
        var stamp = Path.Combine(root, StampFileName);
        RequireOwned(root);
        var hash = merge.Stamp;
        if (File.Exists(stamp) && string.Equals(File.ReadAllText(stamp).Trim(), hash, StringComparison.Ordinal))
        {
            BuildOutputFolder.EnsureIgnoreFile(root);
            return false;
        }

        var parent = Path.GetDirectoryName(root);
        Directory.CreateDirectory(parent);
        var staging = Path.Combine(parent, "." + Path.GetFileName(root) + "-" + Guid.NewGuid().ToString("N"));
        try
        {
            merge.ExtractInto(staging);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            DeleteQuietly(staging);
            throw new FrontendBuildException($"The crates could not be unpacked into '{root}' (from '{merge.PlatformArchive}' and the registered crate bundles): {exception.Message}", exception);
        }

        BuildOutputFolder.EnsureIgnoreFile(staging);
        File.WriteAllText(Path.Combine(staging, StampFileName), hash + "\n");
        changedCrates = ChangedCrates(root, staging);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        Directory.Move(staging, root);
        return true;
    }

    /// <summary>
    /// Makes a folder hold exactly the crates of the platform's archive (no bundles).
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="directory">The vendor folder; it belongs to this method.</param>
    /// <returns>True when the folder was (re)written.</returns>
    /// <exception cref="FrontendBuildException">The archive is missing or cannot be read, or the
    /// folder holds something this library did not write.</exception>
    internal static bool ExtractTo(string archive, string directory)
        => ExtractTo(CrateBundleMerge.Check(archive, null), directory);

    /// <summary>
    /// Removes a vendor folder this library wrote (it carries the stamp). Does nothing when the
    /// folder does not exist.
    /// </summary>
    /// <param name="directory">The vendor folder.</param>
    /// <returns>True when a folder was removed.</returns>
    /// <exception cref="FrontendBuildException">The folder holds something this library did not write.</exception>
    internal static bool Remove(string directory)
    {
        var root = Path.GetFullPath(directory);
        if (!Directory.Exists(root))
        {
            return false;
        }

        RequireOwned(root);
        Directory.Delete(root, recursive: true);
        return true;
    }

    /// <summary>
    /// The crates of a materialized vendor folder, by name, with every version it holds (read
    /// from each crate folder's Cargo.toml). Empty when the folder does not exist.
    /// </summary>
    /// <param name="directory">The vendor folder.</param>
    internal static IReadOnlyDictionary<string, HashSet<string>> ReadVendoredCrates(string directory)
    {
        var crates = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var folder in ListCrates(directory))
        {
            var manifest = Path.Combine(directory, folder, "Cargo.toml");
            if (!File.Exists(manifest))
            {
                continue;
            }

            var (name, version) = CrateBundleMerge.ReadPackage(File.ReadAllText(manifest, Encoding.UTF8));
            if (name == null || version == null)
            {
                continue;
            }

            if (!crates.TryGetValue(name, out var versions))
            {
                versions = new HashSet<string>(StringComparer.Ordinal);
                crates[name] = versions;
            }

            versions.Add(version);
        }

        return crates;
    }

    /// <summary>The crate folders (name-version) of a materialized vendor folder, sorted.</summary>
    /// <param name="directory">The vendor folder.</param>
    internal static IReadOnlyList<string> ListCrates(string directory)
        => Directory.Exists(directory)
            ? Directory.EnumerateDirectories(directory).Select(Path.GetFileName).Where(n => !n.StartsWith('.')).OrderBy(n => n, StringComparer.Ordinal).ToList()
            : Array.Empty<string>();

    /// <summary>
    /// The platform's crates whose content differs from crates.io's under the same version (web-sys,
    /// patched by rule, and the crates the repository keeps numbered patches for; the list is
    /// generated with them). A frontend may have compiled crates.io's copy of such a crate before its
    /// vendor folder held the platform's - from crates.io in the earlier
    /// <see cref="CrateMode.ApplicationAddsCrates"/>, or after the vendor folder was deleted - and
    /// cargo, which knows the two by the same name, version and source, would keep that one.
    /// </summary>
    internal static readonly IReadOnlyList<string> PatchedCrateNames = ReadPatchedCrateNames();

    private static IReadOnlyList<string> ReadPatchedCrateNames()
    {
        using var stream = typeof(PlatformCrates).GetTypeInfo().Assembly.GetManifestResourceStream(PatchedCratesResourceName)
            ?? throw new InvalidOperationException($"The resource '{PatchedCratesResourceName}' is missing from the assembly.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
    }

    /// <summary>
    /// The crates of the new folder whose content changed under the same version: a
    /// <c>.cargo-checksum.json</c> that differs from the old folder's, and a patched crate the old
    /// folder did not hold (see <see cref="PatchedCrateNames"/>).
    /// </summary>
    private static IReadOnlyList<string> ChangedCrates(string before, string after)
    {
        var changed = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var folder in ListCrates(after))
        {
            var oldChecksums = Path.Combine(before, folder, ".cargo-checksum.json");
            var newChecksums = Path.Combine(after, folder, ".cargo-checksum.json");
            if (!File.Exists(newChecksums))
            {
                continue;
            }

            var manifest = Path.Combine(after, folder, "Cargo.toml");
            var (name, _) = File.Exists(manifest) ? CrateBundleMerge.ReadPackage(File.ReadAllText(manifest, Encoding.UTF8)) : (null, null);
            if (name == null)
            {
                continue;
            }

            if (File.Exists(oldChecksums)
                ? !File.ReadAllBytes(oldChecksums).AsSpan().SequenceEqual(File.ReadAllBytes(newChecksums))
                : PatchedCrateNames.Contains(name, StringComparer.Ordinal))
            {
                changed.Add(name);
            }
        }

        return changed.ToList();
    }

    private static void RequireOwned(string root)
    {
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any(e => !BuildOutputFolder.IsIgnoreFile(e)) && !File.Exists(Path.Combine(root, StampFileName)))
        {
            throw new FrontendBuildException(
                $"The vendor folder '{root}' holds files that CodeBrix.WebPlatform.FrontendBuilder did not write (it has no {StampFileName} file). Nothing was written. The folder belongs to the platform's crates: move what is yours out of it, or remove the folder.");
        }
    }

    internal static string MissingMessage(string path)
        => $"'{path}' does not exist. The CodeBrix.WebPlatform.FrontendBuilder package copies its {FolderName} folder beside the build program when the program is built; restore and build the build program again.";

    private static void DeleteQuietly(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best effort: a staging folder starts with a dot and is never read.
        }
    }
}
