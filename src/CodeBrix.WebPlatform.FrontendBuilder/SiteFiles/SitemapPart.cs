namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>One sitemap file that is to be written: how many of an application's pages go into it, and what it weighs.</summary>
/// <param name="FileName">The file's name.</param>
/// <param name="AddressCount">How many pages it holds, after those of the parts before it.</param>
/// <param name="Bytes">Its size.</param>
internal sealed record SitemapPart(string FileName, int AddressCount, long Bytes);
