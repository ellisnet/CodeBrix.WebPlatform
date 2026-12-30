using System;

namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// One <c>Allow</c> or <c>Disallow</c> line of <c>robots.txt</c>. In its pattern <c>*</c> stands
/// for any text, also none, and a <c>$</c> at the end for the end of the address; a pattern
/// without that <c>$</c> takes every address that starts with it (RFC 9309).
/// </summary>
/// <param name="IsAllowed">Whether the line allows.</param>
/// <param name="Pattern">The pattern, from the site's root.</param>
internal sealed record RobotsRule(bool IsAllowed, string Pattern)
{
    /// <summary>Whether the pattern takes an address.</summary>
    /// <param name="address">The address from the site's root with its query, percent-encoded as the pattern is.</param>
    internal bool Takes(string address)
    {
        var isWhole = Pattern.EndsWith('$');
        var pattern = isWhole ? Pattern.AsSpan(0, Pattern.Length - 1) : Pattern.AsSpan();
        var (at, star, afterStar) = (0, -1, 0);
        for (var i = 0; ;)
        {
            if (i == pattern.Length && (!isWhole || at == address.Length))
            {
                return true;
            }

            if (i < pattern.Length && pattern[i] == '*')
            {
                (star, afterStar) = (i, at);
                i++;
            }
            else if (i < pattern.Length && at < address.Length && pattern[i] == address[at])
            {
                i++;
                at++;
            }
            else if (star >= 0 && afterStar < address.Length)
            {
                //The last star takes one character more.
                at = ++afterStar;
                i = star + 1;
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>The line.</summary>
    /// <returns>For example <c>Disallow: /search$</c>.</returns>
    public override string ToString() => (IsAllowed ? "Allow: " : "Disallow: ") + Pattern;
}
