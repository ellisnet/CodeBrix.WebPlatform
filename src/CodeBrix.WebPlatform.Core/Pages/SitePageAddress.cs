using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.Core.Pages;

/// <summary>
/// The one way the address of a page is written, so that two addresses of the same page are the
/// same text: what a sitemap holds, and what tells whether a page is already in a list.
/// </summary>
public static class SitePageAddress
{
    /// <summary>What an address holds as it is, beside letters and digits; everything else is percent-encoded (RFC 3986, "pchar").</summary>
    private const string PlainCharacters = "-._~!$&'()*+,;=:@";

    /// <summary>
    /// Writes an address the one way: from the site's root, without query and hash, without a
    /// slash at the end (<c>/</c> stays), and percent-encoded where an address must be and
    /// nowhere else.
    /// </summary>
    /// <param name="address">An address (<see cref="SitePage.Address"/>).</param>
    /// <param name="problem">Why it cannot be the address of a page, as a clause without a full
    /// stop at the end, or <c>null</c>.</param>
    /// <returns>The address, or <c>null</c> when there is a problem.</returns>
    public static string Normalize(string address, out string problem)
    {
        problem = null;
        if (string.IsNullOrWhiteSpace(address))
        {
            problem = "it is empty";
            return null;
        }

        if (address[0] != '/')
        {
            problem = "it does not start with '/' (an address is given from the site's root, without the site's own address)";
            return null;
        }

        if (address.Any(char.IsControl) || char.IsWhiteSpace(address[^1]))
        {
            problem = "it holds a control character (a line end, a tab) or ends with a space";
            return null;
        }

        var segments = FrontendRouteText.SplitAddress(address);
        problem = segments.Contains(string.Empty) ? "it has an empty segment (two slashes that follow each other)"
            : segments.Any(s => s is "." or "..") ? "it has a '.' or '..' segment, which a browser resolves before it asks"
            : segments.Any(s => s.Any(char.IsControl)) ? "it holds a control character"
            : HasInvalidText(address, segments) ? "it holds bytes that are no text"
            : DescribeFileName(segments);
        return problem == null ? Write(segments) : null;
    }

    /// <summary>
    /// The one address of a route without a dynamic segment, relative to its application.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="problem">Why the address cannot be the address of a page, as
    /// <see cref="Normalize(string, out string)"/> says it, or <c>null</c>.</param>
    /// <returns>The address; also when there is a problem.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="route"/> is null.</exception>
    /// <exception cref="ArgumentException">The route has a dynamic segment, so that it has no address of its own.</exception>
    public static string OfRoute(FrontendRoute route, out string problem)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (route.IsDynamic)
        {
            throw new ArgumentException($"The route '{route}' has a dynamic segment, so it has no address of its own.", nameof(route));
        }

        var segments = route.Segments.Select(s => s.Text).ToArray();
        problem = DescribeFileName(segments);
        return Write(segments);
    }

    private static string DescribeFileName(IReadOnlyList<string> segments)
        => segments.Count > 0 && PreRenderedPages.IsFileName(segments[^1])
            ? "its last segment has a dot, and the backend answers such an address as a file's, never with a page"
            : null;

    private static string Write(IReadOnlyList<string> segments)
    {
        if (segments.Count == 0)
        {
            return "/";
        }

        var text = new StringBuilder();
        foreach (var segment in segments)
        {
            text.Append('/');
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

    /// <summary>
    /// Whether an address holds something that is no text: a broken character, or a
    /// percent-encoding that is not UTF-8, which the router leaves in the segment as it stands.
    /// </summary>
    private static bool HasInvalidText(string address, IReadOnlyList<string> segments)
    {
        if (address.Contains('\uFFFD') || segments.Any(s => s.EnumerateRunes().Any(r => r == Rune.ReplacementChar)))
        {
            return true;
        }

        //The segments come from these parts one for one, so a part that is still the same was not decoded.
        var end = address.AsSpan().IndexOfAny('?', '#');
        var parts = (end < 0 ? address : address.Substring(0, end)).Split('/');
        for (var i = 0; i < segments.Count; i++)
        {
            if (string.Equals(parts[i + 1], segments[i], StringComparison.Ordinal) && PreRenderedPages.HasPercentEncoding(segments[i]))
            {
                return true;
            }
        }

        return false;
    }
}
