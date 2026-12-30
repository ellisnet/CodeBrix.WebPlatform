using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CodeBrix.RustTools.Projects;
using CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;

namespace CodeBrix.WebPlatform.LibraryChecker.Checks;

/// <summary>
/// Confirms that every hand-patched crate of the platform (<see cref="PatchedCrate"/>) is, in
/// <c>Rust/vendor</c>, exactly what its crates.io archive and its numbered patches make - built here
/// again, offline, and compared byte for byte, checksum file included - and that the conditions
/// for changing it hold: a comment at every changed place, notes for every patch, and the
/// conditions of Apache-2.0 section 4. The files are also compared with the archive directly,
/// without the code that applies the patches.
/// </summary>
public static class CratePatchCheck
{
    /// <summary>The name of the check over all patched crates together.</summary>
    public const string ListName = "Patches: the platform's modified crates are listed and stated in the root notices, and no other vendored crate is modified";

    private static readonly Regex PatchNamed = new("\\b[0-9]{4}-[a-z0-9-]+\\.patch\\b", RegexOptions.CultureInvariant);

    private static readonly Regex DeclaredLicence = new("^license\\s*=\\s*\"(?<expression>[^\"]*)\"", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>
    /// Runs the check for every hand-patched crate, then the check of the list.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    public static IReadOnlyList<CheckResult> Run(RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var results = PatchedCrate.Folders(layout).Select(f => CheckCrate(layout, f)).ToList();
        results.Add(CheckList(layout));
        return results;
    }

    /// <summary>
    /// Checks one crate.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    /// <param name="recordFolder">The crate's folder in <c>Rust/vendoring</c>.</param>
    public static CheckResult CheckCrate(RepositoryLayout layout, string recordFolder)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var shownRecords = layout.Relative(recordFolder);
        var name = $"Patches: the platform's {Path.GetFileName(recordFolder)} is its crates.io archive plus the recorded patches";
        PatchedCrate crate;
        try
        {
            crate = PatchedCrate.Load(recordFolder, shownRecords);
        }
        catch (InvalidDataException exception)
        {
            return new CheckResult(name, new[] { exception.Message });
        }

        var problems = LockProblems(layout, crate).ToList();
        problems.AddRange(NotesProblems(crate, shownRecords));
        var vendored = Path.Combine(layout.PlatformVendor, crate.FolderName);
        if (!Directory.Exists(vendored))
        {
            problems.Add($"{layout.Relative(vendored)} does not exist; run `LibraryChecker patch-crates`");
            return new CheckResult(name, problems);
        }

        var notes = new List<string>();
        var scratch = Path.Combine(Path.GetTempPath(), "webplatform-librarychecker-crate-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = CratePatch.Build(crate, Path.Combine(scratch, "patched"));
            problems.AddRange(PatchCheck.CompareTrees(result.Folder, vendored, layout.Relative(vendored))
                .Select(p => p + " - run `LibraryChecker patch-crates` (never edit the crate by hand)"));

            var pristine = CratePatch.Unpack(crate, Path.Combine(scratch, "pristine"));
            problems.AddRange(ChangedFilesCarryTheNotice(crate, pristine, vendored));
            foreach (var patch in crate.Patches)
            {
                var text = File.ReadAllText(patch);
                problems.AddRange(CratePatch.UnmarkedPlaces(text, result.Folder)
                    .Select(p => $"{Path.GetFileName(patch)}: the place it changes at {p} has no comment that starts \"{CratePatch.ChangeMarker}\"; every changed place carries one"));
                problems.AddRange(CratePatch.RemovedLicenceStatements(text)
                    .Select(p => $"{Path.GetFileName(patch)} takes out a copyright or licence statement ({p}): every such notice of the crate is kept (Apache-2.0 section 4(c))"));
            }

            if (crate.Patches.Count > 0)
            {
                problems.AddRange(LicenceConditions(crate, pristine, vendored, layout));
            }

            notes.Add(crate.Patches.Count == 0
                ? $"{crate.Name} {crate.Version}: unmodified: no patches"
                : $"{crate.Name} {crate.Version}: {crate.Patches.Count} patch(es): {string.Join(", ", crate.Patches.Select(Path.GetFileName))}; {result.ModifiedFiles.Count} files changed and {result.AddedFiles.Count} added, each with the change notice; {result.RemovedFiles.Count} removed"
                    + (result.LicenceAdded ? $"; {PatchedCrate.LicenceFileName} added (the archive has no licence text)" : string.Empty));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException)
        {
            problems.Add($"the crate could not be made from {shownRecords}: {exception.Message}");
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, recursive: true);
            }
        }

        return new CheckResult(name, problems, notes);
    }

    /// <summary>
    /// The check over all patched crates together: the generated list is current; the entry of the
    /// root notices for the platform's crates names exactly the modified crates; and no crate that
    /// is not among them carries a change notice or a change comment of ours (a patched crate whose
    /// records were removed would otherwise stay modified unseen).
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    public static CheckResult CheckList(RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        IReadOnlyList<PatchedCrate> crates;
        try
        {
            crates = PatchedCrate.LoadAll(layout);
        }
        catch (InvalidDataException exception)
        {
            return new CheckResult(ListName, new[] { exception.Message });
        }

        var problems = new List<string>();
        var names = PatchedCrateList.Names(crates);
        if (!File.Exists(layout.PatchedCratesFile) || File.ReadAllText(layout.PatchedCratesFile) != PatchedCrateList.Text(crates))
        {
            problems.Add($"{layout.Relative(layout.PatchedCratesFile)} is not current; run `LibraryChecker patch-crates`");
        }

        var stated = File.Exists(layout.RootNoticesFile) ? PatchedCrateList.NamedAsModified(File.ReadAllText(layout.RootNoticesFile, Encoding.UTF8)) : Array.Empty<string>();
        var shownNotices = layout.Relative(layout.RootNoticesFile);
        problems.AddRange(names.Except(stated, StringComparer.Ordinal)
            .Select(n => $"{shownNotices} does not say that the platform's {n} is modified; add to its entry for the platform's crates a paragraph that begins \"  {n}:  MODIFIED.\" and says what is changed, the licence elected and how the conditions of its section 4 are met, as the one for {WebSysPatch.CrateName} does"));
        problems.AddRange(stated.Except(names, StringComparer.Ordinal)
            .Select(n => $"{shownNotices} says that the platform's {n} is modified, but it has no patch; take the paragraph out"));

        var modified = crates.Where(c => c.Patches.Count > 0).Select(c => c.FolderName).ToHashSet(StringComparer.Ordinal);
        problems.AddRange(MarkedCrates(layout)
            .Where(f => !modified.Contains(f) && !f.StartsWith(WebSysPatch.CrateName + "-", StringComparison.Ordinal))
            .Select(f => $"{layout.Relative(Path.Combine(layout.PlatformVendor, f))} carries a change of ours, but {layout.PlatformVendoringRelative} records no patch for it; run `LibraryChecker revendor`, or bring its records back"));
        return new CheckResult(ListName, problems, new[] { "modified: " + string.Join(", ", names) });
    }

    /// <summary>
    /// Compares the vendored crate with its archive directly: every file that differs, or that the
    /// archive does not have, begins with the change notice (the added licence text excepted), and
    /// no other file carries it.
    /// </summary>
    /// <param name="crate">The crate.</param>
    /// <param name="pristine">The unpacked archive.</param>
    /// <param name="vendored">The vendored crate.</param>
    internal static IEnumerable<string> ChangedFilesCarryTheNotice(PatchedCrate crate, string pristine, string vendored)
    {
        var (modified, added, _) = CratePatch.Differences(pristine, vendored);
        var changed = modified.Select(f => (File: f, Added: false))
            .Concat(added.Where(f => f != PatchedCrate.LicenceFileName).Select(f => (File: f, Added: true)))
            .ToList();
        foreach (var (file, isAdded) in changed)
        {
            string notice;
            string problem = null;
            try
            {
                notice = CratePatch.ChangeNotice(crate, file, isAdded);
            }
            catch (InvalidDataException exception)
            {
                notice = null;
                problem = exception.Message;
            }

            if (notice == null)
            {
                yield return problem;
            }
            else if (!WebSysPatch.TryRemoveNotice(File.ReadAllText(Path.Combine(vendored, file)), notice, out _))
            {
                yield return $"{file} differs from the crates.io archive but does not begin with the change notice: every modified file must carry it (Apache-2.0 section 4(b))";
            }
        }

        var allowed = changed.Select(c => c.File).ToHashSet(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(vendored, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(vendored, f).Replace('\\', '/'))
            .Where(f => !allowed.Contains(f))
            .OrderBy(f => f, StringComparer.Ordinal))
        {
            if (File.ReadAllText(Path.Combine(vendored, file)).Contains(NoticeMark, StringComparison.Ordinal))
            {
                yield return $"{file} is unmodified but holds a change notice; only a modified file may carry one";
            }
        }
    }

    private const string NoticeMark = "by the CodeBrix.WebPlatform project";

    /// <summary>
    /// The conditions of Apache-2.0 section 4 the gate can confirm for a crate with patches, beside
    /// the change notices (4(b)) and the kept statements (4(c)): the crate offers Apache-2.0 (the
    /// licence elected for every modified crate), its licence text travels inside the crate (4(a)),
    /// no licence file of the archive was removed (4(c)), and the archive ships no NOTICE file
    /// (4(d), whose text would have to be carried on).
    /// </summary>
    /// <param name="crate">The crate.</param>
    /// <param name="pristine">The unpacked archive.</param>
    /// <param name="vendored">The vendored crate.</param>
    /// <param name="layout">The repository's folders.</param>
    internal static IEnumerable<string> LicenceConditions(PatchedCrate crate, string pristine, string vendored, RepositoryLayout layout)
    {
        var manifest = Path.Combine(pristine, "Cargo.toml");
        var declared = File.Exists(manifest) ? DeclaredLicence.Match(File.ReadAllText(manifest)).Groups["expression"].Value : string.Empty;
        if (!declared.Split(new[] { ' ', '/', '(', ')' }, StringSplitOptions.RemoveEmptyEntries).Contains("Apache-2.0", StringComparer.Ordinal))
        {
            yield return $"{crate.Name} {crate.Version} declares \"{declared}\", which does not offer Apache-2.0: the mechanism meets the conditions of Apache-2.0 for a modified crate and of no other licence; ask the repository owner before such a crate is patched";
        }

        if (!CratePatch.CarriesApacheText(vendored))
        {
            yield return $"{layout.Relative(vendored)} has no licence file with the Apache-2.0 text, which must travel with the modified crate (section 4(a))";
        }

        foreach (var file in Directory.EnumerateFiles(pristine, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(pristine, f).Replace('\\', '/'))
            .OrderBy(f => f, StringComparer.Ordinal))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.StartsWith("NOTICE", StringComparison.OrdinalIgnoreCase))
            {
                yield return $"the crates.io archive ships {file}: Apache-2.0 section 4(d) asks that its attribution notices travel with the modified crate - carry them in the platform crates' notices header and in the root THIRD-PARTY-NOTICES.txt, then teach this check that they are carried";
            }
            else if ((fileName.StartsWith("LICEN", StringComparison.OrdinalIgnoreCase) || fileName.StartsWith("COPYING", StringComparison.OrdinalIgnoreCase) || fileName.StartsWith("COPYRIGHT", StringComparison.OrdinalIgnoreCase))
                && !File.Exists(Path.Combine(vendored, file)))
            {
                yield return $"the patches remove {file}: every licence and copyright file of the crate is kept (Apache-2.0 section 4(c))";
            }
        }
    }

    private static IEnumerable<string> LockProblems(RepositoryLayout layout, PatchedCrate crate)
    {
        var locked = CargoLockFile.Load(layout.PlatformCrateSetLock).Packages.Where(p => p.Name == crate.Name).ToList();
        if (locked.Count != 1 || locked[0].Version != crate.Version)
        {
            yield return $"the crate set's Cargo.lock names {crate.Name} {(locked.Count == 0 ? "in no version" : string.Join(", ", locked.Select(p => p.Version)))}, but {layout.Relative(crate.Folder)} holds the archive of {crate.Version}; the archive and the patches move with the crate ({PatchedCrate.UpgradeNotesFileName} there)";
        }
        else if (!string.Equals(locked[0].Checksum, crate.PackageChecksum, StringComparison.OrdinalIgnoreCase))
        {
            yield return $"the crate set's Cargo.lock records the checksum {locked[0].Checksum ?? "(none)"} for {crate.Name} {crate.Version}, but the archive's is {crate.PackageChecksum}";
        }
    }

    private static IEnumerable<string> NotesProblems(PatchedCrate crate, string shownRecords)
    {
        foreach (var required in new[] { PatchedCrate.PatchNotesFileName, PatchedCrate.UpgradeNotesFileName })
        {
            if (!File.Exists(Path.Combine(crate.Folder, required)))
            {
                yield return $"{shownRecords}/{required} is missing";
            }
        }

        var notes = Path.Combine(crate.Folder, PatchedCrate.PatchNotesFileName);
        if (!File.Exists(notes))
        {
            yield break;
        }

        var named = PatchNamed.Matches(File.ReadAllText(notes)).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        var there = crate.Patches.Select(Path.GetFileName).ToList();
        foreach (var patch in there.Where(p => !named.Contains(p)))
        {
            yield return $"{shownRecords}/{PatchedCrate.PatchNotesFileName} does not name {patch}: it says for each patch what it changes, why, what effect it has and when it can be dropped";
        }

        foreach (var patch in named.Except(there, StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
        {
            yield return $"{shownRecords}/{PatchedCrate.PatchNotesFileName} names {patch}, which is not there";
        }
    }

    /// <summary>The vendored crate folders with a file that carries a change notice or a change comment of ours.</summary>
    private static IEnumerable<string> MarkedCrates(RepositoryLayout layout)
    {
        if (!Directory.Exists(layout.PlatformVendor))
        {
            yield break;
        }

        var marks = new[] { Encoding.UTF8.GetBytes(CratePatch.ChangeMarker), Encoding.UTF8.GetBytes(NoticeMark) };
        foreach (var folder in Directory.EnumerateDirectories(layout.PlatformVendor).OrderBy(d => d, StringComparer.Ordinal))
        {
            var marked = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".rs", StringComparison.Ordinal) || f.EndsWith(".toml", StringComparison.Ordinal) || f.EndsWith(".orig", StringComparison.Ordinal) || f.EndsWith(".md", StringComparison.Ordinal))
                .Any(f =>
                {
                    var bytes = File.ReadAllBytes(f);
                    return marks.Any(m => bytes.AsSpan().IndexOf(m) >= 0);
                });
            if (marked)
            {
                yield return Path.GetFileName(folder);
            }
        }
    }
}
