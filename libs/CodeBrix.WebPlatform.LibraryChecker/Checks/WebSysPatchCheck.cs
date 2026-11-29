using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodeBrix.RustTools.Projects;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;

namespace CodeBrix.WebPlatform.LibraryChecker.Checks;

/// <summary>
/// Confirms that the platform's web-sys (in Rust/vendor) is exactly what the release rule makes
/// from the crates.io archive kept in Rust/vendoring/web-sys - reproduced here from the archive,
/// offline - and, independently of the rule, that it differs from the archive only by removed
/// <c>#[cfg(web_sys_unstable_apis)]</c> lines, by the one change notice at the top of every file
/// that lost such a line (required there, refused anywhere else) and by its checksum file, and
/// that no such line of a twin of a <c>#[cfg(not(web_sys_unstable_apis))]</c> form (same Rust
/// name, or same JavaScript name) was removed. The generated release record and
/// released-features list must be current too. For the licence elected for web-sys
/// (Apache-2.0), it also confirms that the crate carries the licence text (section 4(a)) and
/// that the archive ships no NOTICE file (section 4(d), whose text would have to be carried on).
/// </summary>
public static class WebSysPatchCheck
{
    /// <summary>The check's name.</summary>
    public const string Name = "Patches: the platform's web-sys is its crates.io archive with exactly the released #[cfg(web_sys_unstable_apis)] lines removed and the change notice in each modified file";

    /// <summary>
    /// Runs the check.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    public static CheckResult Run(RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var problems = new List<string>();
        var notes = new List<string>();
        var (archive, archiveProblem) = FindArchive(layout);
        if (archive == null)
        {
            return new CheckResult(Name, new[] { archiveProblem });
        }

        var version = Path.GetFileNameWithoutExtension(archive).Substring(WebSysPatch.CrateName.Length + 1);
        var locked = CargoLockFile.Load(layout.PlatformCrateSetLock).Packages.Where(p => p.Name == WebSysPatch.CrateName).Select(p => p.Version).ToList();
        if (locked.Count != 1 || locked[0] != version)
        {
            problems.Add($"the crate set's Cargo.lock names {WebSysPatch.CrateName} {string.Join(", ", locked)}, but {layout.WebSysRecordsRelative} holds the archive of {version}; the platform carries ONE web-sys, the version of its archive (moving it is the repository owner's decision: Rust/vendoring/web-sys/UPGRADE-README.txt)");
            return new CheckResult(Name, problems);
        }

        var vendored = Path.Combine(layout.PlatformVendor, $"{WebSysPatch.CrateName}-{version}");
        if (!Directory.Exists(vendored))
        {
            return new CheckResult(Name, new[] { $"{layout.Relative(vendored)} does not exist; run `LibraryChecker patch-web-sys`" });
        }

        var scratch = Path.Combine(Path.GetTempPath(), "webplatform-librarychecker-websys-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (jsSys, wasmBindgen) = BindingCrates(layout);
            var result = WebSysPatch.Build(archive, jsSys, wasmBindgen, Path.Combine(scratch, "patched"));
            problems.AddRange(PatchCheck.CompareTrees(result.Folder, vendored, layout.Relative(vendored))
                .Select(p => p + " - run `LibraryChecker patch-web-sys` (never edit the crate by hand)"));
            CompareRecord(layout, WebSysPatch.RecordFileName, result.RecordText, problems);
            CompareRecord(layout, WebSysPatch.FeaturesFileName, result.FeaturesText, problems);

            var pristine = PatchCheck.ExtractCrate(archive, Path.Combine(scratch, "pristine"));
            var notice = WebSysPatch.ChangeNotice(version);
            problems.AddRange(WebSysPatch.OnlyUnstableLinesRemoved(pristine, vendored, notice, out var removed, out var noticed));
            if (removed != result.ReleasedCount)
            {
                problems.Add($"{removed} lines differ from the archive, but the rule releases {result.ReleasedCount}");
            }

            if (noticed != result.ModifiedFileCount)
            {
                problems.Add($"{noticed} files carry the change notice, but the rule modifies {result.ModifiedFileCount}");
            }

            problems.AddRange(WebSysPatch.ReplacingFormsKept(pristine, vendored, notice, out var twinLines));
            problems.AddRange(LicenceConditions(pristine, vendored, layout));

            using (var checksums = JsonDocument.Parse(File.ReadAllText(Path.Combine(vendored, ".cargo-checksum.json"))))
            {
                var package = checksums.RootElement.TryGetProperty("package", out var value) ? value.GetString() : null;
                if (!string.Equals(package, result.PackageChecksum, StringComparison.Ordinal))
                {
                    problems.Add($".cargo-checksum.json records the package checksum {package}, not the archive's crates.io checksum {result.PackageChecksum}");
                }
            }

            notes.Add($"{WebSysPatch.CrateName} {version}: {result.Decisions.Count} lines #[cfg(web_sys_unstable_apis)], {result.ReleasedCount} removed (released), {result.Decisions.Count - result.ReleasedCount} kept (never released; see {layout.WebSysRecordsRelative}/{WebSysPatch.RecordFileName}); {noticed} modified files, each with the change notice; without the rule: {twinLines} lines of twins of cfg(not(web_sys_unstable_apis)) forms checked");
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or JsonException)
        {
            problems.Add($"the patch could not be reproduced from {layout.WebSysRecordsRelative}: {exception.Message}");
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, recursive: true);
            }
        }

        return new CheckResult(Name, problems, notes);
    }

    /// <summary>
    /// The one crates.io archive of web-sys in the records folder, checked against its
    /// <c>.sha256</c> file.
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    /// <returns>The archive, or null with the reason.</returns>
    public static (string Archive, string Problem) FindArchive(RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!Directory.Exists(layout.WebSysRecords))
        {
            return (null, $"{layout.WebSysRecordsRelative} does not exist; it must hold the crates.io archive of the platform's web-sys");
        }

        var archives = Directory.EnumerateFiles(layout.WebSysRecords, WebSysPatch.CrateName + "-*.crate").ToList();
        if (archives.Count != 1)
        {
            return (null, $"{layout.WebSysRecordsRelative} must hold exactly one {WebSysPatch.CrateName}-<version>.crate; it holds {archives.Count}");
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

    /// <summary>
    /// The vendored js-sys and wasm-bindgen of the platform's crates (one version of each).
    /// </summary>
    /// <param name="layout">The repository's folders.</param>
    /// <exception cref="InvalidDataException">There is not exactly one version of each.</exception>
    public static (string JsSys, string WasmBindgen) BindingCrates(RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        string One(string name)
        {
            var folders = Directory.EnumerateDirectories(layout.PlatformVendor, name + "-*")
                .Where(d => char.IsDigit(Path.GetFileName(d)[name.Length + 1]))
                .ToList();
            return folders.Count == 1 ? folders[0] : throw new InvalidDataException($"the platform's crates hold {folders.Count} versions of {name}; the release rule reads exactly one");
        }

        return (One("js-sys"), One("wasm-bindgen"));
    }

    /// <summary>
    /// The Apache-2.0 section 4 conditions the gate can confirm for the patched crate (the licence
    /// elected for web-sys): the licence text travels inside the crate (4(a)), and the archive
    /// ships no NOTICE file (4(d)). 4(b) is the change notice (checked above); 4(c), that every
    /// notice of the archive is kept, follows from "only gate lines removed".
    /// </summary>
    /// <param name="pristine">The unpacked archive.</param>
    /// <param name="vendored">The vendored, patched crate.</param>
    /// <param name="layout">The repository's folders.</param>
    internal static IEnumerable<string> LicenceConditions(string pristine, string vendored, RepositoryLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!File.Exists(Path.Combine(vendored, ApacheLicenceFileName)))
        {
            yield return $"{layout.Relative(vendored)} has no {ApacheLicenceFileName}: the Apache-2.0 text must travel with the modified crate (section 4(a))";
        }

        foreach (var notice in Directory.EnumerateFiles(pristine, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(pristine, f).Replace('\\', '/'))
            .Where(f => Path.GetFileName(f).StartsWith("NOTICE", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal))
        {
            yield return $"the crates.io archive ships {notice}: Apache-2.0 section 4(d) asks that its attribution notices travel with the modified crate - carry them in the platform crates' notices header and in the root THIRD-PARTY-NOTICES.txt, then teach this check that they are carried";
        }
    }

    /// <summary>The file name of the Apache-2.0 text inside the web-sys crate.</summary>
    public const string ApacheLicenceFileName = "LICENSE-APACHE";

    private static void CompareRecord(RepositoryLayout layout, string fileName, string expected, List<string> problems)
    {
        var path = Path.Combine(layout.WebSysRecords, fileName);
        if (!File.Exists(path) || File.ReadAllText(path) != expected)
        {
            problems.Add($"{layout.WebSysRecordsRelative}/{fileName} is not what the rule writes; run `LibraryChecker patch-web-sys`");
        }
    }
}
