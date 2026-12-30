using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;

namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// The names of the files of the whole site, all at the top of the built frontend folder, and how
/// the build knows which of them it wrote: by the name AND by <see cref="Mark"/> in the file. The
/// name alone does not tell, because with a feature off a file of that name may be the root
/// application's own or one a build program wrote, and a build of another application must leave
/// it alone.
/// </summary>
internal static class SiteFileNames
{
    /// <summary>The robots file.</summary>
    internal const string RobotsTxt = "robots.txt";

    /// <summary>The sitemap index.</summary>
    internal const string SitemapIndex = "sitemap.xml";

    /// <summary>The comment at the start of every file this build step writes.</summary>
    internal const string Mark = "Written by the frontend build of CodeBrix.WebPlatform; every build writes this file again or removes it.";

    private const string SitemapStart = "sitemap";

    private const string SitemapExtension = ".xml";

    /// <summary>
    /// The names of an application's sitemap files, without end: <c>sitemap-sales.xml</c>,
    /// <c>sitemap-sales-2.xml</c> and so on; the root application's are <c>sitemap-app.xml</c>,
    /// after the name no other application can have. A number that would give the name of another
    /// application's file (one called "sales-2") is passed over.
    /// </summary>
    internal static IEnumerable<string> OfApplication(FrontendApplication application, FrontendApplicationSet applications)
    {
        yield return Sitemap(application.Name);
        for (var part = 2; ; part++)
        {
            var name = $"{application.Name}-{part}";
            if (applications.Find(name) == null)
            {
                yield return Sitemap(name);
            }
        }
    }

    /// <summary>Which part of an application's sitemap a file is, from 1, or 0 when it is none of its files.</summary>
    internal static int PartOf(string fileName, FrontendApplication application, FrontendApplicationSet applications)
    {
        if (fileName == Sitemap(application.Name))
        {
            return 1;
        }

        var start = $"{SitemapStart}-{application.Name}-";
        return fileName.StartsWith(start, StringComparison.Ordinal) && fileName.EndsWith(SitemapExtension, StringComparison.Ordinal)
            && fileName.Length > start.Length + SitemapExtension.Length
            && int.TryParse(fileName.AsSpan(start.Length, fileName.Length - start.Length - SitemapExtension.Length), out var part)
            && part >= 2 && fileName == Sitemap($"{application.Name}-{part}") && applications.Find($"{application.Name}-{part}") == null
            ? part
            : 0;
    }

    /// <summary>
    /// The setting whose files a name belongs to while it is on (<c>robots.txt</c>, and every
    /// <c>sitemap*.xml</c>, in any letter case), or <c>null</c>.
    /// </summary>
    internal static string SettingFor(string fileName, SiteFeatures features)
        => features.RobotsTxt && IsRobots(fileName) ? nameof(PlatformFrontendOptions.RobotsTxt)
            : features.AnySitemap && IsSitemap(fileName) ? nameof(PlatformFrontendOptions.Sitemap)
            : null;

    /// <summary>The files at the top of a folder that have such a name; none when the folder is not there.</summary>
    internal static IReadOnlyList<string> In(string directory)
        => !Directory.Exists(directory)
            ? Array.Empty<string>()
            : Directory.EnumerateFiles(directory).Select(Path.GetFileName).Where(n => IsRobots(n) || IsSitemap(n)).OrderBy(n => n, StringComparer.Ordinal).ToArray();

    /// <summary>Whether a file holds <see cref="Mark"/>, so that this build step wrote it.</summary>
    internal static bool IsMarked(string path)
    {
        using var stream = File.OpenRead(path);
        var start = new byte[256];
        var count = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        return Encoding.UTF8.GetString(start, 0, count).Contains(Mark, StringComparison.Ordinal);
    }

    private static string Sitemap(string name) => $"{SitemapStart}-{name}{SitemapExtension}";

    private static bool IsRobots(string fileName) => string.Equals(fileName, RobotsTxt, StringComparison.OrdinalIgnoreCase);

    private static bool IsSitemap(string fileName)
        => fileName.StartsWith(SitemapStart, StringComparison.OrdinalIgnoreCase) && fileName.EndsWith(SitemapExtension, StringComparison.OrdinalIgnoreCase);
}
