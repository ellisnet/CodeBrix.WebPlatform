using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// Makes cargo compile some vendored crates again. cargo treats a crate from a vendor folder (a
/// directory source) like a registry crate: it never looks at its files again once it has
/// compiled that name and version. So when a crate's CONTENT changes under the same version -
/// the platform's web-sys, whose released declarations come with a platform release, or a
/// bundle's crate that changed without a new version - a frontend's <c>target/</c> would keep
/// the old compiled crate and the new declarations would be missing. This removes cargo's record
/// of those crates in every profile and target of a frontend's <c>target/</c> folder (the
/// fingerprints of cargo's older layout, <c>&lt;profile&gt;/.fingerprint/&lt;name&gt;-&lt;hash&gt;</c>,
/// and the unit folders of its newer one, <c>&lt;profile&gt;/build/&lt;name&gt;/&lt;hash&gt;</c>), so the next
/// build compiles them again, and their dependents with them. Nothing else is touched.
/// </summary>
internal static class CompiledCrates
{
    private static readonly Regex Hash = new("^[0-9a-f]{16}$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Forgets the compiled crates of the given names in one target folder.
    /// </summary>
    /// <param name="targetDirectory">A frontend's <c>target/</c> folder (nothing happens when it does not exist).</param>
    /// <param name="crateNames">The crates' package names.</param>
    /// <returns>How many folders were removed.</returns>
    internal static int Forget(string targetDirectory, IEnumerable<string> crateNames)
    {
        var names = crateNames.ToHashSet(StringComparer.Ordinal);
        if (names.Count == 0 || !Directory.Exists(targetDirectory))
        {
            return 0;
        }

        var removed = 0;
        foreach (var profile in ProfileDirectories(targetDirectory))
        {
            var fingerprints = Path.Combine(profile, ".fingerprint");
            if (Directory.Exists(fingerprints))
            {
                foreach (var folder in Directory.EnumerateDirectories(fingerprints))
                {
                    var name = Path.GetFileName(folder);
                    var dash = name.LastIndexOf('-');
                    if (dash > 0 && Hash.IsMatch(name.Substring(dash + 1)) && names.Contains(name.Substring(0, dash)))
                    {
                        Directory.Delete(folder, recursive: true);
                        removed++;
                    }
                }
            }

            var build = Path.Combine(profile, "build");
            if (Directory.Exists(build))
            {
                foreach (var name in names)
                {
                    var unit = Path.Combine(build, name);
                    if (Directory.Exists(unit) && Directory.EnumerateDirectories(unit).Any(d => Hash.IsMatch(Path.GetFileName(d))))
                    {
                        Directory.Delete(unit, recursive: true);
                        removed++;
                    }
                }
            }
        }

        return removed;
    }

    private static IEnumerable<string> ProfileDirectories(string targetDirectory)
    {
        foreach (var first in Directory.EnumerateDirectories(targetDirectory))
        {
            if (IsProfile(first))
            {
                yield return first;
            }

            foreach (var second in Directory.EnumerateDirectories(first))
            {
                if (IsProfile(second))
                {
                    yield return second;
                }
            }
        }
    }

    private static bool IsProfile(string directory)
        => Directory.Exists(Path.Combine(directory, ".fingerprint")) || Directory.Exists(Path.Combine(directory, "build"));
}
