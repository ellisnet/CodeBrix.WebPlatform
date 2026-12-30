using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;

namespace CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;

/// <summary>
/// One of the platform's crates that carries hand-written, numbered patches: the folder
/// <c>Rust/vendoring/&lt;crate&gt;/</c> with the pristine crates.io archive, its checksum and the
/// patch files. WHICH crates these are is decided by the folders alone: every folder of
/// <c>Rust/vendoring</c> that holds an archive or a patch file, web-sys excepted, which is patched
/// by rule (<see cref="WebSysPatch"/>). A crate whose folder holds no patch file is exactly its
/// archive.
/// </summary>
public sealed class PatchedCrate
{
    /// <summary>The notes on a crate's patches (in its record folder).</summary>
    public const string PatchNotesFileName = "PATCH-NOTES.txt";

    /// <summary>The notes on upgrading a crate (in its record folder).</summary>
    public const string UpgradeNotesFileName = "UPGRADE-README.txt";

    /// <summary>
    /// The file name of the Apache-2.0 text: in a crate folder, and in the record folder of a crate
    /// whose crates.io archive carries no licence text.
    /// </summary>
    public const string LicenceFileName = "LICENSE-APACHE";

    private static readonly Regex PatchName = new("^(?<number>[0-9]{4})-[a-z0-9]+(?:-[a-z0-9]+)*\\.patch$", RegexOptions.CultureInvariant);

    private PatchedCrate(string name, string version, string folder, string archive, string packageChecksum, IReadOnlyList<string> patches)
    {
        Name = name;
        Version = version;
        Folder = folder;
        Archive = archive;
        PackageChecksum = packageChecksum;
        Patches = patches;
    }

    /// <summary>The crate's name.</summary>
    public string Name { get; }

    /// <summary>The version of the archive.</summary>
    public string Version { get; }

    /// <summary>The record folder.</summary>
    public string Folder { get; }

    /// <summary>The pristine crates.io archive.</summary>
    public string Archive { get; }

    /// <summary>The archive's SHA-256, which is its crates.io checksum (lowercase hexadecimal).</summary>
    public string PackageChecksum { get; }

    /// <summary>The patch files, in the order they apply; empty when the crate is its archive.</summary>
    public IReadOnlyList<string> Patches { get; }

    /// <summary>The crate's folder name in a vendor folder.</summary>
    public string FolderName => Name + "-" + Version;

    /// <summary>
    /// The record folders of the hand-patched crates, in name order.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    public static IReadOnlyList<string> Folders(RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return Directory.Exists(layout.PlatformVendoring)
            ? Directory.EnumerateDirectories(layout.PlatformVendoring)
                .Where(d => Path.GetFileName(d) != WebSysPatch.CrateName)
                .Where(d => Directory.EnumerateFiles(d, "*.crate").Any() || Directory.EnumerateFiles(d, "*.patch").Any())
                .OrderBy(d => d, StringComparer.Ordinal)
                .ToList()
            : Array.Empty<string>();
    }

    /// <summary>
    /// Reads every hand-patched crate's record folder.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    /// <exception cref="InvalidDataException">A record folder is not in order; the message says what is wrong.</exception>
    public static IReadOnlyList<PatchedCrate> LoadAll(RepositoryLayout layout)
        => Folders(layout).Select(f => Load(f, layout.Relative(f))).ToList();

    /// <summary>
    /// Reads one record folder: exactly one archive, named after the folder and matching its
    /// recorded checksum, and patch files numbered 0001, 0002, ... without a gap.
    /// </summary>
    /// <param name="folder">The record folder (its name is the crate's name).</param>
    /// <param name="shownFolder">The folder as messages name it.</param>
    /// <exception cref="InvalidDataException">The folder is not in order; the message says what is wrong.</exception>
    public static PatchedCrate Load(string folder, string shownFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        var (archive, problem) = FindArchive(folder, shownFolder, name);
        if (archive == null)
        {
            throw new InvalidDataException(problem);
        }

        var patches = Directory.EnumerateFiles(folder, "*.patch").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
        for (var i = 0; i < patches.Count; i++)
        {
            var match = PatchName.Match(Path.GetFileName(patches[i]));
            if (!match.Success || match.Groups["number"].Value != (i + 1).ToString("0000", System.Globalization.CultureInfo.InvariantCulture))
            {
                throw new InvalidDataException($"{shownFolder}/{Path.GetFileName(patches[i])}: the patch files are named NNNN-short-name.patch (lowercase words with dashes) and numbered 0001, 0002, ... without a gap; this one must start with {i + 1:0000}-");
            }
        }

        var version = Path.GetFileNameWithoutExtension(archive).Substring(name.Length + 1);
        return new PatchedCrate(name, version, folder, archive, WebSysPatch.Sha256(File.ReadAllBytes(archive)), patches);
    }

    /// <summary>
    /// The one crates.io archive of a crate in a record folder, checked against its <c>.sha256</c>
    /// file.
    /// </summary>
    /// <param name="folder">The record folder.</param>
    /// <param name="shownFolder">The folder as messages name it.</param>
    /// <param name="crateName">The crate's name.</param>
    /// <returns>The archive, or null with the reason.</returns>
    public static (string Archive, string Problem) FindArchive(string folder, string shownFolder, string crateName)
    {
        var all = Directory.EnumerateFiles(folder, "*.crate").ToList();
        var archives = all.Where(f => Path.GetFileName(f).StartsWith(crateName + "-", StringComparison.Ordinal)).ToList();
        if (archives.Count != 1 || all.Count != 1)
        {
            return (null, $"{shownFolder} must hold exactly one {crateName}-<version>.crate and no other archive; it holds {(all.Count == 0 ? "none" : string.Join(", ", all.Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal)))}");
        }

        var archive = archives[0];
        var checksumFile = archive + ".sha256";
        if (!File.Exists(checksumFile))
        {
            return (null, $"{Path.GetFileName(checksumFile)} is missing; it must record the archive's crates.io checksum");
        }

        var recorded = File.ReadAllText(checksumFile).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        var actual = WebSysPatch.Sha256(File.ReadAllBytes(archive));
        return string.Equals(recorded, actual, StringComparison.OrdinalIgnoreCase)
            ? (archive, null)
            : (null, $"{Path.GetFileName(archive)} has checksum {actual} but {Path.GetFileName(checksumFile)} records {recorded}");
    }
}
