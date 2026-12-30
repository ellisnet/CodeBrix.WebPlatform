using System.Collections.Generic;

namespace CodeBrix.WebPlatform.FrontendBuilder;

/// <summary>
/// A page that was to be prerendered and could not be (part of
/// <see cref="FrontendPreRenderingResult"/>). It is served as without prerendering; what the
/// sitemap says of it does not change.
/// </summary>
public sealed class FrontendSkippedPage
{
    internal FrontendSkippedPage(string address, IReadOnlyList<FrontendSkipReason> reasons)
    {
        Address = address;
        Reasons = reasons;
    }

    /// <summary>The page's address from the site's root, percent-encoded.</summary>
    public string Address { get; }

    /// <summary>Everything that keeps it from being prerendered, at least one reason.</summary>
    public IReadOnlyList<FrontendSkipReason> Reasons { get; }

    /// <summary>A line fit to show: the address and the codes of the reasons.</summary>
    /// <returns>For example <c>/orders/7 (not_found)</c>.</returns>
    public override string ToString() => $"{Address} ({string.Join(", ", System.Linq.Enumerable.Select(Reasons, r => r.Code))})";
}
