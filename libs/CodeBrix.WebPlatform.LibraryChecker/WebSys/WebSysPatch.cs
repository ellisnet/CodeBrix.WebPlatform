using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.LibraryChecker.Checks;

namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// Makes the platform's web-sys from its crates.io archive BY RULE: every
/// <c>#[cfg(web_sys_unstable_apis)]</c> line the release rule (<see cref="WebSysReleaseRule"/>)
/// proves additive is removed, every file that loses such a line gets the one change notice at
/// its top (<see cref="ChangeNotice"/>; Apache-2.0 section 4(b)), nothing else in any file
/// changes, every other file stays byte for byte as crates.io published it, and
/// <c>.cargo-checksum.json</c> is written again for the new file contents (its <c>package</c> entry stays the crates.io
/// checksum of the archive, which is what every Cargo.lock records). Also writes the two records:
/// the release record (every line, released or kept with its reason; repository-only) and the
/// list of the cargo features whose files gained released declarations (embedded in the
/// FrontendBuilder assembly for the add-ins' gates).
/// </summary>
public static class WebSysPatch
{
    /// <summary>The name of the crate the rule is for.</summary>
    public const string CrateName = "web-sys";

    /// <summary>The release record's file name (in Rust/vendoring/web-sys).</summary>
    public const string RecordFileName = "RELEASE-RECORD.txt";

    /// <summary>The released-features list's file name (in Rust/vendoring/web-sys).</summary>
    public const string FeaturesFileName = "RELEASED-FEATURES.txt";

    /// <summary>The comment cargo writes at the start of every <c>.cargo-checksum.json</c>.</summary>
    public const string ChecksumComment = "This file only protects against accidental modifications. It is not a security mechanism and does not protect against malicious changes.";

    /// <summary>
    /// Builds the patched crate.
    /// </summary>
    /// <param name="archive">The crates.io <c>.crate</c> archive of web-sys.</param>
    /// <param name="jsSysFolder">The vendored js-sys web-sys is built with.</param>
    /// <param name="wasmBindgenFolder">The vendored wasm-bindgen web-sys is built with.</param>
    /// <param name="destination">An empty or new folder; the crate is written into it as
    /// <c>web-sys-&lt;version&gt;</c>.</param>
    /// <returns>The patched folder, the decisions and the two record texts.</returns>
    public static WebSysPatchResult Build(string archive, string jsSysFolder, string wasmBindgenFolder, string destination)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archive);
        var packageChecksum = Sha256(File.ReadAllBytes(archive));
        var pristine = PatchCheck.ExtractCrate(archive, Path.Combine(destination, ".pristine"));
        foreach (var skipped in Directory.EnumerateFiles(pristine, "*", SearchOption.AllDirectories).Where(f => IsSkippedByCargoVendor(f)).ToList())
        {
            File.Delete(skipped);
        }

        var folderName = Path.GetFileName(pristine);
        var version = folderName.StartsWith(CrateName + "-", StringComparison.Ordinal) ? folderName.Substring(CrateName.Length + 1) : throw new InvalidDataException($"The archive '{archive}' does not hold a {CrateName} crate (its folder is '{folderName}').");
        var decisions = WebSysReleaseRule.Decide(pristine, JsSysMethodTable.Load(jsSysFolder, wasmBindgenFolder));
        var patched = Path.Combine(destination, folderName);
        CopyTree(pristine, patched);
        var notice = ChangeNotice(version);
        var removed = decisions.Where(d => d.Released).GroupBy(d => d.File, StringComparer.Ordinal).ToList();
        foreach (var file in removed)
        {
            if (!file.Key.EndsWith(".rs", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"{file.Key} is not Rust source; the change notice is written as a Rust line comment, so the patch changes Rust source only.");
            }

            var path = Path.Combine(patched, file.Key.Replace('/', Path.DirectorySeparatorChar));
            var lines = ReadText(path).Split('\n');
            var drop = file.Select(d => d.Line - 1).ToHashSet();
            foreach (var index in drop)
            {
                if (lines[index].TrimEnd('\r').Trim() != RustItem.UnstableLine)
                {
                    throw new InvalidOperationException($"{file.Key}:{index + 1} is not the unstable attribute the rule decided on.");
                }
            }

            WriteText(path, InsertNotice(string.Join("\n", lines.Where((_, i) => !drop.Contains(i))), notice));
        }

        File.WriteAllText(Path.Combine(patched, ".cargo-checksum.json"), ChecksumJson(patched, packageChecksum));
        Directory.Delete(Path.Combine(destination, ".pristine"), recursive: true);
        return new WebSysPatchResult(patched, version, packageChecksum, decisions, removed.Count, notice, RecordText(version, packageChecksum, decisions, removed.Count, notice), FeaturesText(version, decisions));
    }

    /// <summary>
    /// The change notice the patch writes at the top of every file it modifies (Apache-2.0 section
    /// 4(b): modified files carry prominent notices stating that they were changed): plain
    /// <c>//</c> line comments - never <c>///</c> or <c>//!</c>, so that rustdoc's output does not
    /// change - each line ending with a line feed. It names the project that made the change, the
    /// crates.io release it was made from and where every change is recorded; it carries no
    /// person's name, no date and no version of ours, so it does not go stale.
    /// </summary>
    /// <param name="version">The web-sys version of the crates.io archive.</param>
    public static string ChangeNotice(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var rule = "// " + new string('=', 95);
        var lines = new[]
        {
            rule,
            "// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is MODIFIED from the",
            $"// crates.io release of web-sys {version} by the CodeBrix.WebPlatform project. Lines",
            "// `#[cfg(web_sys_unstable_apis)]` were removed from declarations that only add to the stable",
            "// interface, so that those declarations compile without that build setting. Apart from this",
            "// notice, nothing else in the file was changed. Every line removed, and every such line kept",
            "// with its reason, is recorded in the CodeBrix.WebPlatform repository",
            "// (https://github.com/ellisnet/CodeBrix.WebPlatform), in",
            "// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/web-sys/RELEASE-RECORD.txt.",
            rule,
        };
        return string.Concat(lines.Select(l => l + "\n"));
    }

    /// <summary>
    /// Puts the change notice at the top of a Rust source file, where it is always valid Rust and
    /// changes nothing the compiler or rustdoc sees: before everything, inner attributes
    /// (<c>#![...]</c>) and inner doc comments (<c>//!</c>) included - except after a byte order
    /// mark and after a shebang line (<c>#!</c> not followed by <c>[</c>), which must stay first.
    /// The notice's line ends follow the file's first line (CR LF or LF).
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="notice">The notice (<see cref="ChangeNotice"/>).</param>
    /// <exception cref="InvalidDataException">The file is a shebang line alone, with no line end.</exception>
    public static string InsertNotice(string text, string notice)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(notice);
        var offset = NoticeOffset(text);
        return text.Insert(offset, InLineEndsOf(text, notice));
    }

    /// <summary>
    /// Takes the change notice off a file that carries it where <see cref="InsertNotice"/> puts it.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="notice">The notice (<see cref="ChangeNotice"/>).</param>
    /// <param name="without">The text without the notice; the text itself when it carries none.</param>
    /// <returns>True when the file carries the notice at its place.</returns>
    public static bool TryRemoveNotice(string text, string notice, out string without)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(notice);
        without = text;
        int offset;
        try
        {
            offset = NoticeOffset(text);
        }
        catch (InvalidDataException)
        {
            return false;
        }

        foreach (var form in new[] { notice, notice.Replace("\n", "\r\n", StringComparison.Ordinal) })
        {
            if (text.Length - offset >= form.Length && string.CompareOrdinal(text, offset, form, 0, form.Length) == 0)
            {
                without = text.Remove(offset, form.Length);
                return true;
            }
        }

        return false;
    }

    private static int NoticeOffset(string text)
    {
        var offset = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
        if (string.CompareOrdinal(text, offset, "#!", 0, 2) == 0 && !text.AsSpan(offset + 2).TrimStart().StartsWith("[", StringComparison.Ordinal))
        {
            var end = text.IndexOf('\n', offset);
            offset = end >= 0 ? end + 1 : throw new InvalidDataException("the file is a shebang line with no line end; the change notice has no place to go");
        }

        return offset;
    }

    private static string InLineEndsOf(string text, string notice)
    {
        var end = text.IndexOf('\n', StringComparison.Ordinal);
        return end > 0 && text[end - 1] == '\r' ? notice.Replace("\n", "\r\n", StringComparison.Ordinal) : notice;
    }

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>A file's text exactly as its bytes are (UTF-8; a byte order mark stays in the text).</summary>
    private static string ReadText(string path) => Utf8.GetString(File.ReadAllBytes(path));

    private static void WriteText(string path, string text) => File.WriteAllBytes(path, Utf8.GetBytes(text));

    /// <summary>
    /// The text of a <c>.cargo-checksum.json</c> for a folder, written as <c>cargo vendor</c>
    /// writes it: the comment, every file but the checksum file itself by its relative path in
    /// ordinal order with its SHA-256, and the package checksum.
    /// </summary>
    /// <param name="folder">The crate folder.</param>
    /// <param name="packageChecksum">The archive's SHA-256 (lowercase hexadecimal).</param>
    public static string ChecksumJson(string folder, string packageChecksum)
    {
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(f => (Relative: Path.GetRelativePath(folder, f).Replace('\\', '/'), Full: f))
            .Where(f => f.Relative != ".cargo-checksum.json")
            .OrderBy(f => f.Relative, StringComparer.Ordinal);
        var text = new StringBuilder();
        text.Append("{\"$comment\":\"").Append(ChecksumComment).Append("\",\"files\":{");
        var first = true;
        foreach (var (relative, full) in files)
        {
            if (!first)
            {
                text.Append(',');
            }

            first = false;
            text.Append('"').Append(relative.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\":\"").Append(Sha256(File.ReadAllBytes(full))).Append('"');
        }

        text.Append("},\"package\":\"").Append(packageChecksum).Append("\"}");
        return text.ToString();
    }

    /// <summary>
    /// Proves, independently of how the patch was made, that a patched crate differs from the
    /// pristine one ONLY by removed <c>#[cfg(web_sys_unstable_apis)]</c> lines, by the one change
    /// notice at the top of each file that lost such a line, and by its checksum file (which the
    /// pristine archive does not carry): the same files; every file that differs is Rust source,
    /// BEGINS WITH THE NOTICE (where <see cref="InsertNotice"/> puts it) and, without it, holds the
    /// pristine lines in order with at least one and only such lines left out; every file that
    /// does not differ is free of the notice.
    /// </summary>
    /// <param name="pristine">The unpacked archive.</param>
    /// <param name="patched">The patched crate folder.</param>
    /// <param name="notice">The change notice (<see cref="ChangeNotice"/>).</param>
    /// <param name="removedLines">How many lines were removed in all.</param>
    /// <param name="noticedFiles">How many files carry the notice (the modified files).</param>
    /// <returns>Every difference that is not such a removed line or the notice; empty when there is none.</returns>
    public static IReadOnlyList<string> OnlyUnstableLinesRemoved(string pristine, string patched, string notice, out int removedLines, out int noticedFiles)
    {
        ArgumentException.ThrowIfNullOrEmpty(notice);
        var problems = new List<string>();
        removedLines = 0;
        noticedFiles = 0;
        var marker = notice.Split('\n')[1];
        var expected = List(pristine);
        foreach (var skipped in expected.Keys.Where(IsSkippedByCargoVendor).ToList())
        {
            expected.Remove(skipped);
        }

        var actual = List(patched);
        actual.Remove(".cargo-checksum.json");
        foreach (var missing in expected.Keys.Except(actual.Keys).OrderBy(p => p, StringComparer.Ordinal))
        {
            problems.Add($"{missing} is missing");
        }

        foreach (var extra in actual.Keys.Except(expected.Keys).OrderBy(p => p, StringComparer.Ordinal))
        {
            problems.Add($"{extra} is not in the crates.io archive");
        }

        foreach (var relative in expected.Keys.Intersect(actual.Keys).OrderBy(p => p, StringComparer.Ordinal))
        {
            var before = File.ReadAllBytes(expected[relative]);
            var after = File.ReadAllBytes(actual[relative]);
            var rust = relative.EndsWith(".rs", StringComparison.Ordinal);
            if (before.AsSpan().SequenceEqual(after))
            {
                if (rust && Encoding.UTF8.GetString(after).Contains(marker, StringComparison.Ordinal))
                {
                    problems.Add($"{relative} is unmodified but holds the change notice's text; only a modified file may carry the notice");
                }

                continue;
            }

            if (!rust)
            {
                problems.Add($"{relative} differs from the crates.io archive, but the patch changes Rust source only");
                continue;
            }

            string beforeText, afterText;
            try
            {
                beforeText = Utf8.GetString(before);
                afterText = Utf8.GetString(after);
            }
            catch (DecoderFallbackException)
            {
                problems.Add($"{relative} is not UTF-8 text and cannot be compared");
                continue;
            }

            if (!TryRemoveNotice(afterText, notice, out var withoutNotice))
            {
                problems.Add($"{relative} differs from the crates.io archive but does not begin with the change notice: every modified file must carry it (Apache-2.0 section 4(b))");
                continue;
            }

            var problem = RemovedLines(beforeText.Split('\n'), withoutNotice.Split('\n'), relative, out var removed);
            if (problem != null)
            {
                problems.Add(problem);
            }
            else if (removed.Count == 0)
            {
                problems.Add($"{relative} carries the change notice but lost no {RustItem.UnstableLine} line; only a modified file may carry the notice");
            }
            else
            {
                removedLines += removed.Count;
                noticedFiles++;
            }
        }

        return problems;
    }

    /// <summary>
    /// Proves, WITHOUT THE RELEASE RULE, that no replacing form was released: in every file of
    /// the pristine crate that has a <c>#[cfg(not(web_sys_unstable_apis))]</c> declaration (a
    /// stable form the switch replaces), every <c>#[cfg(web_sys_unstable_apis)]</c> line of a
    /// TWIN - a declaration with the same Rust name, or binding the same JavaScript name (its
    /// <c>js_name</c>, getter or setter name, or else its Rust name, in the same
    /// <c>js_class</c>) - is still present in the patched file. Plain text: the attribute lines
    /// above each declaration and the declaration's first line.
    /// </summary>
    /// <param name="pristine">The unpacked archive.</param>
    /// <param name="patched">The patched crate folder.</param>
    /// <param name="notice">The change notice (<see cref="ChangeNotice"/>); taken off a patched
    /// file that carries it before the comparison.</param>
    /// <param name="checkedLines">How many twin lines were checked in all.</param>
    /// <returns>Every twin line that was removed (or a file that cannot be compared); empty when there is none.</returns>
    public static IReadOnlyList<string> ReplacingFormsKept(string pristine, string patched, string notice, out int checkedLines)
    {
        ArgumentException.ThrowIfNullOrEmpty(notice);
        var problems = new List<string>();
        checkedLines = 0;
        foreach (var (relative, full) in List(pristine).Where(f => f.Key.EndsWith(".rs", StringComparison.Ordinal)).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var lines = ReadText(full).Split('\n');
            if (!lines.Any(l => l.Trim() == RustItem.StableOnlyLine))
            {
                continue;
            }

            var declarations = GatedDeclarations(lines);
            var stable = declarations.Where(d => d.StableOnly).ToList();
            var names = stable.Select(d => d.Name).ToHashSet(StringComparer.Ordinal);
            var members = stable.Select(d => d.JsMember).ToHashSet(StringComparer.Ordinal);
            var twins = declarations.Where(d => !d.StableOnly && (names.Contains(d.Name) || members.Contains(d.JsMember))).ToList();
            checkedLines += twins.Count;
            var patchedFile = Path.Combine(patched, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(patchedFile))
            {
                problems.Add($"{relative} is missing");
                continue;
            }

            TryRemoveNotice(ReadText(patchedFile), notice, out var withoutNotice);
            var problem = RemovedLines(lines, withoutNotice.Split('\n'), relative, out var removed);
            if (problem != null)
            {
                problems.Add(problem);
                continue;
            }

            foreach (var twin in twins.Where(t => removed.Contains(t.GateLine)))
            {
                problems.Add($"{relative}:{twin.GateLine + 1} was removed, but `{twin.Name}` ({twin.JsMember}) is the twin of a cfg(not(web_sys_unstable_apis)) form: a replacing form must never be released");
            }
        }

        return problems;
    }

    /// <summary>
    /// Aligns a pristine file with a patched one: the pristine lines in order, with only exact
    /// <c>#[cfg(web_sys_unstable_apis)]</c> lines left out.
    /// </summary>
    /// <returns>Null when that holds (with the pristine indexes of the lines left out), else the problem.</returns>
    private static string RemovedLines(string[] a, string[] b, string relative, out HashSet<int> removed)
    {
        removed = new HashSet<int>();
        var j = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (j < b.Length && a[i] == b[j])
            {
                j++;
            }
            else if (a[i].Trim() == RustItem.UnstableLine)
            {
                removed.Add(i);
            }
            else
            {
                return $"{relative}:{i + 1} differs from the crates.io archive by more than a removed {RustItem.UnstableLine} line";
            }
        }

        return j != b.Length ? $"{relative} has lines the crates.io archive does not have" : null;
    }

    private static readonly Regex DeclaredName = new("\\b(?:fn|type|struct|enum|const|static|mod|trait)\\s+(?:r#)?([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.CultureInvariant);

    private static readonly Regex Quoted = new("\"(?:\\\\.|[^\"\\\\])*\"", RegexOptions.CultureInvariant);

    private static readonly Regex Setting = new("\\b(js_class|js_name|getter|setter)\\s*=\\s*\"?([A-Za-z0-9_$]+)\"?", RegexOptions.CultureInvariant);

    /// <summary>The declarations that carry one of the two switch lines: which line, its Rust name and the JavaScript name it binds.</summary>
    private static List<(bool StableOnly, int GateLine, string Name, string JsMember)> GatedDeclarations(string[] lines)
    {
        var result = new List<(bool, int, string, string)>();
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line != RustItem.UnstableLine && line != RustItem.StableOnlyLine)
            {
                continue;
            }

            // The attributes up to the declaration: an attribute may run over several lines.
            var attributes = new StringBuilder();
            var k = i + 1;
            while (k < lines.Length)
            {
                var next = lines[k].TrimStart();
                if (next.StartsWith("//", StringComparison.Ordinal))
                {
                    k++;
                    continue;
                }

                if (!next.StartsWith("#[", StringComparison.Ordinal))
                {
                    break;
                }

                var depth = 0;
                do
                {
                    var bare = Quoted.Replace(lines[k], "\"\"");
                    depth += bare.Count(c => c == '[') - bare.Count(c => c == ']');
                    attributes.Append(lines[k]).Append(' ');
                    k++;
                }
                while (depth > 0 && k < lines.Length);
            }

            var name = k < lines.Length ? DeclaredName.Match(lines[k]) : Match.Empty;
            var rustName = name.Success ? name.Groups[1].Value : "<line " + (k + 1) + ">";
            string jsClass = string.Empty, jsName = null, accessorName = null;
            foreach (Match setting in Setting.Matches(attributes.ToString()))
            {
                switch (setting.Groups[1].Value)
                {
                    case "js_class": jsClass = setting.Groups[2].Value; break;
                    case "js_name": jsName = setting.Groups[2].Value; break;
                    default: accessorName ??= setting.Groups[2].Value; break;
                }
            }

            result.Add((line == RustItem.StableOnlyLine, i, rustName, jsClass + "." + (jsName ?? accessorName ?? rustName)));
        }

        return result;
    }

    /// <summary>
    /// True for a file <c>cargo vendor</c> leaves out of a vendored crate (git's own files), so
    /// that the patched crate holds what <c>cargo vendor</c> would have written.
    /// </summary>
    /// <param name="path">A file's path.</param>
    public static bool IsSkippedByCargoVendor(string path)
        => Path.GetFileName(path) is ".gitattributes" or ".gitignore" or ".cargo-ok";

    /// <summary>The SHA-256 of some bytes as lowercase hexadecimal.</summary>
    /// <param name="bytes">The bytes.</param>
    public static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static string RecordText(string version, string packageChecksum, IReadOnlyList<WebSysDecision> decisions, int modifiedFiles, string notice)
    {
        var kept = decisions.Where(d => !d.Released).ToList();
        var released = decisions.Where(d => d.Released).ToList();
        var text = new StringBuilder();
        text.Append("================================================================================\n");
        text.Append($"web-sys {version}: THE RELEASE RECORD OF THE PLATFORM'S COPY\n");
        text.Append("================================================================================\n");
        text.Append("GENERATED by `LibraryChecker patch-web-sys` from the crates.io archive beside\n");
        text.Append("this file; `LibraryChecker patches` checks that it is current. Never edit it.\n");
        text.Append("How the rule works and why: PATCH-NOTES.txt beside this file.\n\n");
        text.Append($"The archive's crates.io checksum: sha256:{packageChecksum}\n");
        text.Append($"Lines #[cfg(web_sys_unstable_apis)] in the crate:  {decisions.Count}\n");
        text.Append($"  removed (the declaration is RELEASED):          {released.Count}\n");
        text.Append($"  kept (the declaration is NEVER RELEASED):       {kept.Count}\n");
        foreach (var rule in kept.GroupBy(d => d.Rule, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            text.Append($"    {rule.Key,-12} {rule.Count()}\n");
        }

        var features = ReleasedFeatures(decisions);
        text.Append($"Cargo features whose files gained released declarations: {features.Count}\n");
        text.Append("(listed in RELEASED-FEATURES.txt)\n");
        text.Append($"Files modified (each lost at least one such line):  {modifiedFiles}\n");
        text.Append("Line numbers below are those of the crates.io file.\n\n");
        text.Append("--------------------------------------------------------------------------------\n");
        text.Append("THE CHANGE NOTICE: at the top of every modified file, and in no other file\n");
        text.Append("--------------------------------------------------------------------------------\n");
        text.Append("(Apache-2.0 section 4(b). Before the file's first line - after a byte order\n");
        text.Append("mark or a shebang line only, should a file have one - exactly as follows:)\n");
        text.Append(notice);
        text.Append('\n');
        text.Append("--------------------------------------------------------------------------------\n");
        text.Append("NEVER RELEASED: the line stays, with the reason\n");
        text.Append("--------------------------------------------------------------------------------\n");
        foreach (var decision in kept)
        {
            text.Append($"{decision.File}:{decision.Line}  [{(decision.Feature.Length == 0 ? "-" : decision.Feature)}]  {decision.Description}\n");
            text.Append($"    {decision.Rule}: {decision.Reason}\n");
        }

        text.Append('\n');
        text.Append("--------------------------------------------------------------------------------\n");
        text.Append("RELEASED: the line is removed\n");
        text.Append("--------------------------------------------------------------------------------\n");
        foreach (var decision in released)
        {
            text.Append($"{decision.File}:{decision.Line}  [{(decision.Feature.Length == 0 ? "-" : decision.Feature)}]  {decision.Description}\n");
        }

        return text.ToString();
    }

    private static string FeaturesText(string version, IReadOnlyList<WebSysDecision> decisions)
    {
        var text = new StringBuilder();
        text.Append($"# web-sys {version} as the CodeBrix.WebPlatform platform carries it: the cargo features whose\n");
        text.Append("# binding files gained RELEASED declarations (declarations crates.io's web-sys hides unless\n");
        text.Append("# --cfg=web_sys_unstable_apis is set, which the platform's copy has without it). One name per\n");
        text.Append("# line. GENERATED by `LibraryChecker patch-web-sys`; never edit.\n");
        foreach (var feature in ReleasedFeatures(decisions))
        {
            text.Append(feature).Append('\n');
        }

        return text.ToString();
    }

    private static IReadOnlyList<string> ReleasedFeatures(IEnumerable<WebSysDecision> decisions)
        => decisions.Where(d => d.Released && d.Feature.Length > 0).Select(d => d.Feature).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToList();

    private static Dictionary<string, string> List(string root)
        => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(root, f).Replace('\\', '/'), f => f, StringComparer.Ordinal);

    private static void CopyTree(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, overwrite: true);
        }
    }
}
