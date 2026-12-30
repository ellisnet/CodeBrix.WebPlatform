using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.LibraryChecker.Checks;
using CodeBrix.WebPlatform.LibraryChecker.Patching;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;

namespace CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;

/// <summary>
/// Makes a hand-patched platform crate from its crates.io archive and its numbered patches: the
/// archive as <c>cargo vendor</c> writes it, the patches applied in order, and then, BY RULE and
/// only when there is a patch, what the Apache License 2.0 asks of a modified work - the change
/// notice at the top of every file that differs from the archive (section 4(b)) and, when the
/// archive carries no licence text, that text (section 4(a)) - and <c>.cargo-checksum.json</c>
/// written for the result, its <c>package</c> entry the archive's crates.io checksum, which is
/// what every Cargo.lock records. Offline; the same input always gives the same bytes.
/// </summary>
public static class CratePatch
{
    /// <summary>What every changed place in a patched source says, at the start of a comment.</summary>
    public const string ChangeMarker = "CodeBrix change:";

    private static readonly string[] Generated = { ".cargo-checksum.json", ".cargo_vcs_info.json" };

    private static readonly Regex ChangeComment = new("(?:^|\\s)(?://+!?|#+|<!--|/\\*+!?|\\*)\\s*" + Regex.Escape(ChangeMarker), RegexOptions.CultureInvariant);

    private static readonly Regex LicenceStatement = new("copyright|\\(c\\)|©|SPDX-License-Identifier|licen[cs]ed under|all rights reserved", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Builds the crate.
    /// </summary>
    /// <param name="crate">The crate's archive and patches.</param>
    /// <param name="destination">An empty or new folder; the crate is written into it as
    /// <c>&lt;name&gt;-&lt;version&gt;</c>.</param>
    /// <exception cref="InvalidDataException">The archive is not the crate's, a patch does not apply
    /// or touches a file it may not touch, or the licence text is missing; the message says which.</exception>
    public static CratePatchResult Build(PatchedCrate crate, string destination)
    {
        ArgumentNullException.ThrowIfNull(crate);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        var pristine = Unpack(crate, Path.Combine(destination, ".pristine"));
        var patched = Path.Combine(destination, crate.FolderName);
        CopyTree(pristine, patched);
        foreach (var patch in crate.Patches)
        {
            Apply(patch, patched);
        }

        var (modified, added, removed) = Differences(pristine, patched);
        foreach (var (relative, isNew) in modified.Select(f => (f, false)).Concat(added.Select(f => (f, true))))
        {
            var path = Full(patched, relative);
            File.WriteAllText(path, WebSysPatch.InsertNotice(ReadText(path, relative), ChangeNotice(crate, relative, isNew)), Utf8);
        }

        var licenceAdded = false;
        if (crate.Patches.Count > 0 && !CarriesApacheText(patched))
        {
            var text = Path.Combine(crate.Folder, PatchedCrate.LicenceFileName);
            if (!File.Exists(text) || !IsApacheText(File.ReadAllText(text)))
            {
                throw new InvalidDataException($"the crates.io archive of {crate.Name} {crate.Version} carries no Apache-2.0 text, which must travel with a modified crate (section 4(a)): put that text, unchanged, into the crate's record folder as {PatchedCrate.LicenceFileName}");
            }

            File.WriteAllBytes(Path.Combine(patched, PatchedCrate.LicenceFileName), File.ReadAllBytes(text));
            licenceAdded = true;
        }

        File.WriteAllText(Path.Combine(patched, ".cargo-checksum.json"), WebSysPatch.ChecksumJson(patched, crate.PackageChecksum));
        Directory.Delete(Path.Combine(destination, ".pristine"), recursive: true);
        return new CratePatchResult { Folder = patched, ModifiedFiles = modified, AddedFiles = added, RemovedFiles = removed, LicenceAdded = licenceAdded };
    }

    /// <summary>
    /// Unpacks a crate's archive as <c>cargo vendor</c> would write it (without git's own files).
    /// </summary>
    /// <param name="crate">The crate.</param>
    /// <param name="destination">An empty or new folder.</param>
    /// <returns>The crate folder.</returns>
    /// <exception cref="InvalidDataException">The archive holds another crate or version than its name says.</exception>
    public static string Unpack(PatchedCrate crate, string destination)
    {
        ArgumentNullException.ThrowIfNull(crate);
        var folder = PatchCheck.ExtractCrate(crate.Archive, destination);
        if (Path.GetFileName(folder) != crate.FolderName)
        {
            throw new InvalidDataException($"{Path.GetFileName(crate.Archive)} holds the folder '{Path.GetFileName(folder)}', not {crate.FolderName}");
        }

        foreach (var skipped in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(WebSysPatch.IsSkippedByCargoVendor).ToList())
        {
            File.Delete(skipped);
        }

        return folder;
    }

    /// <summary>
    /// The change notice of one file, in the comment form of its kind: the file is modified from (or
    /// added to) the crates.io release, by which project, how the changed places are marked and
    /// where every change is recorded. No person's name, no date and no version of ours, so it does
    /// not go stale. Rust's plain <c>//</c> comments change nothing the compiler or rustdoc sees.
    /// </summary>
    /// <param name="crate">The crate.</param>
    /// <param name="relative">The file, relative to the crate folder.</param>
    /// <param name="added">True for a file the archive does not have.</param>
    /// <exception cref="InvalidDataException">The file's kind has no comment form known here.</exception>
    public static string ChangeNotice(PatchedCrate crate, string relative, bool added)
    {
        ArgumentNullException.ThrowIfNull(crate);
        ArgumentException.ThrowIfNullOrWhiteSpace(relative);
        var what = added
            ? new[]
            {
                "NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the",
                $"crates.io release of {crate.Name} {crate.Version} by the CodeBrix.WebPlatform project; the release does",
                "not have it.",
            }
            : new[]
            {
                "NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is MODIFIED from the",
                $"crates.io release of {crate.Name} {crate.Version} by the CodeBrix.WebPlatform project. Each changed place",
                $"carries a comment that starts with \"{ChangeMarker}\".",
            };
        var where = new[]
        {
            "Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository",
            "(https://github.com/ellisnet/CodeBrix.WebPlatform), in",
            $"src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/{crate.Name}.",
        };
        var lines = what.Concat(where).ToList();
        var rule = new string('=', 95);
        var fileName = relative.Substring(relative.LastIndexOf('/') + 1);
        if (fileName.EndsWith(".rs", StringComparison.Ordinal))
        {
            return "// " + rule + "\n" + string.Concat(lines.Select(l => "// " + l + "\n")) + "// " + rule + "\n";
        }

        if (fileName.EndsWith(".toml", StringComparison.Ordinal) || fileName.EndsWith(".toml.orig", StringComparison.Ordinal))
        {
            return "# " + rule + "\n" + string.Concat(lines.Select(l => "# " + l + "\n")) + "# " + rule + "\n";
        }

        if (fileName.EndsWith(".md", StringComparison.Ordinal))
        {
            return "<!--\n" + string.Concat(lines.Select(l => l + "\n")) + "-->\n";
        }

        throw new InvalidDataException($"{relative}: a changed or added file must carry the change notice, and no comment form is known for this kind of file (known: .rs, .toml, .toml.orig, .md); teach CratePatch.ChangeNotice its form, if it has one");
    }

    /// <summary>
    /// The changed places of a patch that carry no comment starting <see cref="ChangeMarker"/>: not
    /// among the lines the patch adds there, nor in the unchanged lines directly around the place.
    /// </summary>
    /// <param name="patchText">The patch text.</param>
    /// <param name="patched">The patched crate folder: a place in a file that is no longer there
    /// needs no comment.</param>
    /// <returns>One line per such place: the file and the line of the patch's starting point.</returns>
    public static IReadOnlyList<string> UnmarkedPlaces(string patchText, string patched)
        => UnifiedDiff.ListPlaces(patchText)
            .Where(p => File.Exists(Full(patched, p.Path)))
            .Where(p => !p.AddedLines.Concat(p.NearbyLines).Any(l => ChangeComment.IsMatch(l)))
            .Select(p => $"{p.Path}:{p.Line}")
            .ToList();

    /// <summary>
    /// The copyright and licence statements a patch takes out without putting the same line back
    /// into the same place (Apache-2.0 section 4(c): every such notice is kept).
    /// </summary>
    /// <param name="patchText">The patch text.</param>
    /// <returns>One line per statement: the file and the text.</returns>
    public static IReadOnlyList<string> RemovedLicenceStatements(string patchText)
        => UnifiedDiff.ListPlaces(patchText)
            .SelectMany(p => p.RemovedLines
                .Where(l => LicenceStatement.IsMatch(l) && !p.AddedLines.Any(a => a.Contains(l.Trim(), StringComparison.Ordinal)))
                .Select(l => $"{p.Path}: {l.Trim()}"))
            .ToList();

    /// <summary>
    /// How a patched crate folder differs from the unpacked archive, by relative path; the checksum
    /// file, which an archive does not carry, is left out.
    /// </summary>
    /// <param name="pristine">The unpacked archive.</param>
    /// <param name="patched">The patched crate folder.</param>
    public static (IReadOnlyList<string> Modified, IReadOnlyList<string> Added, IReadOnlyList<string> Removed) Differences(string pristine, string patched)
    {
        var before = List(pristine);
        var after = List(patched);
        after.Remove(".cargo-checksum.json");
        return (
            before.Keys.Intersect(after.Keys, StringComparer.Ordinal)
                .Where(f => !File.ReadAllBytes(before[f]).AsSpan().SequenceEqual(File.ReadAllBytes(after[f])))
                .OrderBy(f => f, StringComparer.Ordinal).ToList(),
            after.Keys.Except(before.Keys, StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToList(),
            before.Keys.Except(after.Keys, StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToList());
    }

    /// <summary>True when a crate folder carries the Apache-2.0 text in a licence file at its top.</summary>
    /// <param name="folder">The crate folder.</param>
    public static bool CarriesApacheText(string folder)
        => Directory.EnumerateFiles(folder)
            .Where(f => Path.GetFileName(f).StartsWith("LICEN", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).StartsWith("COPYING", StringComparison.OrdinalIgnoreCase))
            .Any(f => IsApacheText(File.ReadAllText(f)));

    private static bool IsApacheText(string text)
        => text.Contains("Apache License", StringComparison.Ordinal)
            && text.Contains("Version 2.0, January 2004", StringComparison.Ordinal)
            && text.Contains("4. Redistribution.", StringComparison.Ordinal);

    private static void Apply(string patch, string folder)
    {
        var name = Path.GetFileName(patch);
        try
        {
            var text = File.ReadAllText(patch);
            var files = UnifiedDiff.ListFiles(text);
            if (files.Count == 0)
            {
                throw new InvalidDataException("it changes nothing");
            }

            foreach (var file in files)
            {
                if (file.Split('/').Any(p => p is "" or "." or ".."))
                {
                    throw new InvalidDataException($"'{file}' is not a path inside the crate");
                }

                if (Generated.Contains(file, StringComparer.Ordinal))
                {
                    throw new InvalidDataException($"'{file}' is generated and never patched");
                }
            }

            UnifiedDiff.Apply(folder, text);
        }
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException($"{name} does not apply: {exception.Message}", exception);
        }
    }

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static string ReadText(string path, string relative)
    {
        try
        {
            return Utf8.GetString(File.ReadAllBytes(path));
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException($"{relative} is not UTF-8 text and cannot carry the change notice", exception);
        }
    }

    private static string Full(string folder, string relative) => Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));

    private static Dictionary<string, string> List(string root)
        => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(root, f).Replace('\\', '/'), f => f, StringComparer.Ordinal);

    /// <summary>Copies a folder's files.</summary>
    /// <param name="source">The folder to copy.</param>
    /// <param name="destination">Where to; created when missing.</param>
    internal static void CopyTree(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, overwrite: true);
        }
    }
}
