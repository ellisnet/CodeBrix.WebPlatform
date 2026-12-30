namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// The limits of the sitemap protocol (sitemaps.org), which the crawlers of the search engines
/// hold to.
/// </summary>
/// <param name="Addresses">The most addresses in one file, and the most files in a sitemap index.</param>
/// <param name="Bytes">The most bytes in one file, uncompressed.</param>
/// <param name="AddressLength">The length at which an address, complete with the site's own, is too long.</param>
/// <param name="Files">The most sitemap files of a site: what one sitemap index can name.</param>
internal sealed record SitemapLimits(int Addresses, long Bytes, int AddressLength, int Files)
{
    /// <summary>The protocol's limits; tests use smaller ones.</summary>
    internal static readonly SitemapLimits Protocol = new(50_000, 52_428_800, 2_048, 50_000);
}
