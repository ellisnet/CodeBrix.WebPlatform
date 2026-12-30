using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// The addresses of a route or an area, segment by segment, as <c>robots.txt</c> patterns are
/// made from them: a fixed text, or <c>null</c> for a segment of any text.
/// </summary>
internal static class RobotsPattern
{
    /// <summary>What stands for "any text" when an address is made up to ask the route table; no route has such a segment.</summary>
    private const string AnyText = "codebrix.any-text";

    /// <summary>
    /// What an address holds as it is, beside letters and digits: as in a sitemap
    /// (<c>SitePageAddress</c>), but without <c>*</c> and <c>$</c>, which mean something in a pattern.
    /// </summary>
    private const string PlainCharacters = "-._~!&'()+,;=:@";

    /// <summary>The segments of a route or an area; a catch-all segment at the end is left out.</summary>
    internal static string[] Of(IEnumerable<FrontendRouteSegment> segments)
        => segments.Where(s => s.Kind != FrontendRouteSegmentKind.CatchAll).Select(s => s.Kind == FrontendRouteSegmentKind.Fixed ? s.Text : null).ToArray();

    /// <summary>The pattern, without a slash at the end: <c>/sources/*</c>; empty for no segment.</summary>
    internal static string Write(IEnumerable<string> segments)
    {
        var text = new StringBuilder();
        foreach (var segment in segments)
        {
            text.Append('/');
            if (segment == null)
            {
                text.Append('*');
                continue;
            }

            foreach (var b in Encoding.UTF8.GetBytes(segment))
            {
                if (char.IsAsciiLetterOrDigit((char)b) || PlainCharacters.Contains((char)b))
                {
                    text.Append((char)b);
                }
                else
                {
                    text.Append('%').Append(b.ToString("X2"));
                }
            }
        }

        return text.ToString();
    }

    /// <summary>One address of the pattern, relative to its application, to ask the route table with.</summary>
    internal static string Example(IReadOnlyList<string> segments)
        => segments.Count == 0 ? "/" : Write(segments.Select(s => s ?? AnyText));

    /// <summary>Whether an area holds a pattern: everything the pattern takes is at the area's address or below it.</summary>
    internal static bool Holds(IReadOnlyList<string> area, IReadOnlyList<string> pattern)
        => area.Count <= pattern.Count && area.Zip(pattern).All(p => p.First == null || p.First == p.Second);
}
