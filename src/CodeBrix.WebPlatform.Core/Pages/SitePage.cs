using System;

namespace CodeBrix.WebPlatform.Core.Pages;

/// <summary>
/// One page of the site, as <see cref="ISitePages.ListPages"/> returns it.
/// </summary>
/// <param name="Address">
/// The page's address from the site's root, as a browser requests it: <c>/sources/abc</c>, and
/// <c>/sales/orders/7</c> for a page of the application "sales". It starts with <c>/</c> and does
/// not hold the site's own address (<c>https://...</c>). A character an address cannot hold as it
/// is may be percent-encoded or not: <c>/words/caf%C3%A9</c> and <c>/words/café</c> are the same
/// page. A percent sign, a slash, a question mark or a hash that is part of a NAME must be encoded
/// (<c>Uri.EscapeDataString</c> does it). A query and a hash are dropped, and a slash at the end
/// means nothing.
/// </param>
/// <param name="LastChanged">
/// When the page's content last changed, or <c>null</c> (the default) when that is not known. It
/// is written into the sitemap; never give the time of the build for it, because a search engine
/// that finds dates to be wrong stops looking at them.
/// </param>
public sealed record SitePage(string Address, DateTimeOffset? LastChanged = null);
