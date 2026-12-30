using System.Collections.Generic;

namespace CodeBrix.WebPlatform.FrontendBuilder;

/// <summary>
/// What a build did about the files that belong to the whole site and lie at the top of the built
/// frontend folder: <c>robots.txt</c> (<see cref="PlatformFrontendOptions.RobotsTxt"/>) and the
/// sitemap (<see cref="PlatformFrontendOptions.Sitemap"/>). Every release build leaves the
/// complete set, also when it builds one application only; a debug build writes none and removes
/// those of an earlier build. Found in <see cref="FrontendBuildResult.SiteFiles"/>.
/// </summary>
public sealed class FrontendSiteFiles
{
    internal FrontendSiteFiles(string robotsTxtFile, IReadOnlyList<string> robotsTxtRules, string sitemapFile, IReadOnlyList<FrontendSitemapFile> sitemaps, IReadOnlyList<string> removedFiles, FrontendCompressionResult compression)
    {
        RobotsTxtFile = robotsTxtFile;
        RobotsTxtRules = robotsTxtRules;
        SitemapFile = sitemapFile;
        Sitemaps = sitemaps;
        RemovedFiles = removedFiles;
        Compression = compression;
    }

    /// <summary>The <c>robots.txt</c> that was written, as a full path, or <c>null</c> when the setting is off.</summary>
    public string RobotsTxtFile { get; }

    /// <summary>
    /// The <c>Allow</c> and <c>Disallow</c> lines of <see cref="RobotsTxtFile"/> that the markings
    /// of the routes gave, in the file's order; empty when everything is allowed.
    /// </summary>
    public IReadOnlyList<string> RobotsTxtRules { get; }

    /// <summary>
    /// The sitemap index that was written (<c>sitemap.xml</c>), as a full path; <c>null</c> when
    /// the setting is off for every application, and when no application has a page to list, since
    /// an index must name at least one file.
    /// </summary>
    public string SitemapFile { get; }

    /// <summary>The files the index names, in its order: by application, in the order of the options.</summary>
    public IReadOnlyList<FrontendSitemapFile> Sitemaps { get; }

    /// <summary>The names of the files an earlier build wrote that no longer belong there; they were removed with their compressed copies.</summary>
    public IReadOnlyList<string> RemovedFiles { get; }

    /// <summary>The compressed copies of the files that were written, as for an application's files (<see cref="FrontendBuildResult.Compression"/>).</summary>
    public FrontendCompressionResult Compression { get; }
}
