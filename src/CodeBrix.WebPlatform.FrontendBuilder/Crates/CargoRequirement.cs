using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// Cargo's version requirements (<c>"1"</c>, <c>"^0.3.107"</c>, <c>"=1.0.140"</c>, <c>"~2.1"</c>,
/// <c>"&gt;=1.2, &lt;2"</c>, <c>"1.*"</c>, <c>"*"</c>), as cargo reads them: enough to tell whether a
/// version the platform provides satisfies what a crate asks for, so that a conflict can be
/// explained. Cargo itself does the resolving.
/// </summary>
internal static class CargoRequirement
{
    /// <summary>
    /// True when <paramref name="version"/> satisfies <paramref name="requirement"/>. A
    /// requirement this reader does not understand is treated as satisfied (cargo decides, and
    /// the explanation then names the crate without blaming the requirement).
    /// </summary>
    /// <param name="requirement">A cargo version requirement.</param>
    /// <param name="version">A version, <c>major.minor.patch[-pre][+build]</c>.</param>
    internal static bool Matches(string requirement, string version)
    {
        if (!TryParseVersion(version, out var v))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(requirement))
        {
            return v.Pre.Length == 0;
        }

        var comparators = requirement.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var preAllowed = false;
        foreach (var comparator in comparators)
        {
            if (!TryMatch(comparator, v, out var matches, out var namesSameTripleWithPre))
            {
                return true;
            }

            if (!matches)
            {
                return false;
            }

            preAllowed |= namesSameTripleWithPre;
        }

        return v.Pre.Length == 0 || preAllowed;
    }

    private static bool TryMatch(string comparator, Version v, out bool matches, out bool namesSameTripleWithPre)
    {
        matches = false;
        namesSameTripleWithPre = false;
        var text = comparator.Trim();
        if (text == "*")
        {
            matches = true;
            return true;
        }

        var op = "^";
        foreach (var candidate in new[] { ">=", "<=", ">", "<", "=", "~", "^" })
        {
            if (text.StartsWith(candidate, StringComparison.Ordinal))
            {
                op = candidate;
                text = text.Substring(candidate.Length).Trim();
                break;
            }
        }

        if (!TryParsePartial(text, out var major, out var minor, out var patch, out var pre))
        {
            return false;
        }

        namesSameTripleWithPre = pre.Length > 0 && major == v.Major && minor == v.Minor && patch == v.Patch;
        var low = new Version(major, minor ?? 0, patch ?? 0, pre);
        Version high;
        switch (op)
        {
            case "=":
                high = minor == null ? new Version(major + 1, 0, 0, string.Empty)
                    : patch == null ? new Version(major, minor.Value + 1, 0, string.Empty)
                    : null;
                matches = high == null ? Compare(v, low) == 0 : Compare(v, low) >= 0 && Compare(v, high) < 0;
                return true;
            case ">":
                matches = minor == null ? v.Major > major
                    : patch == null ? Compare(v, new Version(major, minor.Value + 1, 0, string.Empty)) >= 0
                    : Compare(v, low) > 0;
                return true;
            case ">=":
                matches = Compare(v, low) >= 0;
                return true;
            case "<":
                matches = Compare(v, low) < 0;
                return true;
            case "<=":
                high = minor == null ? new Version(major + 1, 0, 0, string.Empty)
                    : patch == null ? new Version(major, minor.Value + 1, 0, string.Empty)
                    : null;
                matches = high == null ? Compare(v, low) <= 0 : Compare(v, high) < 0;
                return true;
            case "~":
                high = minor == null ? new Version(major + 1, 0, 0, string.Empty) : new Version(major, minor.Value + 1, 0, string.Empty);
                matches = Compare(v, low) >= 0 && Compare(v, high) < 0;
                return true;
            default:
                if (major > 0 || minor == null)
                {
                    high = new Version(major + 1, 0, 0, string.Empty);
                }
                else if (minor.Value > 0 || patch == null)
                {
                    high = new Version(0, minor.Value + 1, 0, string.Empty);
                }
                else
                {
                    high = new Version(0, 0, patch.Value + 1, string.Empty);
                }

                matches = Compare(v, low) >= 0 && Compare(v, high) < 0;
                return true;
        }
    }

    private static bool TryParsePartial(string text, out int major, out int? minor, out int? patch, out string pre)
    {
        major = 0;
        minor = null;
        patch = null;
        pre = string.Empty;
        var build = text.IndexOf('+');
        if (build >= 0)
        {
            text = text.Substring(0, build);
        }

        var dash = text.IndexOf('-');
        if (dash >= 0)
        {
            pre = text.Substring(dash + 1);
            text = text.Substring(0, dash);
        }

        var parts = text.Split('.');
        if (parts.Length is < 1 or > 3 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major))
        {
            return false;
        }

        if (parts.Length > 1 && parts[1] is not ("*" or "x" or "X"))
        {
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var m))
            {
                return false;
            }

            minor = m;
            if (parts.Length > 2 && parts[2] is not ("*" or "x" or "X"))
            {
                if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var p))
                {
                    return false;
                }

                patch = p;
            }
        }

        return true;
    }

    private static bool TryParseVersion(string text, out Version version)
    {
        version = null;
        if (!TryParsePartial(text ?? string.Empty, out var major, out var minor, out var patch, out var pre) || minor == null || patch == null)
        {
            return false;
        }

        version = new Version(major, minor.Value, patch.Value, pre);
        return true;
    }

    private static int Compare(Version a, Version b)
    {
        var c = a.Major.CompareTo(b.Major);
        if (c == 0)
        {
            c = a.Minor.CompareTo(b.Minor);
        }

        if (c == 0)
        {
            c = a.Patch.CompareTo(b.Patch);
        }

        if (c != 0)
        {
            return c;
        }

        if (a.Pre.Length == 0 || b.Pre.Length == 0)
        {
            // A release is above every pre-release of the same version.
            return (b.Pre.Length == 0 ? 0 : 1).CompareTo(a.Pre.Length == 0 ? 0 : 1);
        }

        var left = a.Pre.Split('.');
        var right = b.Pre.Split('.');
        for (var i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            var leftNumber = int.TryParse(left[i], NumberStyles.None, CultureInfo.InvariantCulture, out var l);
            var rightNumber = int.TryParse(right[i], NumberStyles.None, CultureInfo.InvariantCulture, out var r);
            var part = leftNumber && rightNumber ? l.CompareTo(r)
                : leftNumber ? -1
                : rightNumber ? 1
                : string.CompareOrdinal(left[i], right[i]);
            if (part != 0)
            {
                return part;
            }
        }

        return left.Length.CompareTo(right.Length);
    }

    private sealed record Version(int Major, int Minor, int Patch, string Pre);

    /// <summary>The versions, sorted as cargo sorts them, oldest first (for messages).</summary>
    /// <param name="versions">Versions.</param>
    internal static IReadOnlyList<string> Sort(IEnumerable<string> versions)
        => versions.Select(v => (Text: v, Ok: TryParseVersion(v, out var parsed), Parsed: parsed))
            .OrderBy(v => v.Ok ? 0 : 1)
            .ThenBy(v => v.Parsed, Comparer<Version>.Create((a, b) => a == null || b == null ? 0 : Compare(a, b)))
            .ThenBy(v => v.Text, StringComparer.Ordinal)
            .Select(v => v.Text)
            .ToList();
}
