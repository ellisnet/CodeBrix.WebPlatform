using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;

namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// The build step that leaves the built frontend folder with the right files of the whole site,
/// whatever the build was: <c>robots.txt</c>, <c>sitemap.xml</c> and the files it names.
/// <list type="number">
/// <item><see cref="Prepare"/>, before the folder is touched, works everything out and stops the
/// build for every reason there is, so that a build that fails here leaves the site as it was.</item>
/// <item><see cref="Write"/>, after the applications are in their places, writes, removes what an
/// earlier build wrote and is no longer wanted, and compresses.</item>
/// </list>
/// In a debug build every feature is off, so nothing is written and everything is removed.
/// </summary>
internal sealed class SiteFilesStep
{
    private readonly FrontendApplicationSet _applications;
    private readonly IReadOnlyList<ApplicationPlan> _plans;
    private readonly SiteFeatures _features;
    private readonly SitePageList _pages;
    private readonly string _directory;
    private readonly string _rootSite;
    private readonly SitemapLimits _limits;
    private readonly Action<string> _say;

    private readonly List<(ApplicationPlan Plan, IReadOnlyList<SitemapPart> Parts)> _sitemaps = new();
    private readonly List<(ApplicationPlan Plan, IReadOnlyList<string> Files)> _kept = new();
    private RobotsRules _robots;
    private IReadOnlyList<string> _ofEarlierBuilds = Array.Empty<string>();

    private SiteFilesStep(FrontendApplicationSet applications, IReadOnlyList<ApplicationPlan> plans, SiteFeatures features, SitePageList pages, string directory, string rootSite, SitemapLimits limits, Action<string> say)
    {
        _applications = applications;
        _plans = plans;
        _features = features;
        _pages = pages;
        _directory = directory;
        _rootSite = rootSite;
        _limits = limits;
        _say = say;
    }

    /// <summary>
    /// The files at the folder's top that a build of the root application must leave there: the
    /// sitemap files of an application whose routes this build does not know, and their copies.
    /// </summary>
    internal IReadOnlyCollection<string> KeptFiles
        => _kept.SelectMany(k => k.Files).SelectMany(f => new[] { f, f + OutputCompressor.BrotliSuffix, f + OutputCompressor.GzipSuffix }).ToHashSet(StringComparer.Ordinal);

    /// <summary>Works out what is to be written, and stops the build when that cannot be done.</summary>
    /// <param name="applications">Every registered application, with the route tables that are known.</param>
    /// <param name="plans">The same applications as they are built.</param>
    /// <param name="features">What the build does.</param>
    /// <param name="pages">The pages of the site.</param>
    /// <param name="directory">The built frontend folder, or <c>null</c> when the build has none; the checks are made all the same.</param>
    /// <param name="rootSite">The site dx built of the root application, or <c>null</c> when this build did not build it.</param>
    /// <param name="limits">The sitemap's limits.</param>
    /// <param name="say">Where the report goes, line by line.</param>
    /// <exception cref="FrontendBuildException">A file of these names is there already and not the
    /// build's; a marking cannot be written into <c>robots.txt</c>; an address is too long, or
    /// there are too many for one sitemap.</exception>
    internal static SiteFilesStep Prepare(FrontendApplicationSet applications, IReadOnlyList<ApplicationPlan> plans, SiteFeatures features, SitePageList pages, string directory, string rootSite, SitemapLimits limits, Action<string> say)
    {
        var step = new SiteFilesStep(applications, plans, features, pages, directory, rootSite, limits, say);
        try
        {
            step.LookAtWhatIsThere();
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            throw new FrontendBuildException($"The files of an earlier build in '{directory}' could not be read: {e.Message}", e);
        }

        step.PrepareRobots();
        step.PrepareSitemaps();
        return step;
    }

    /// <summary>Writes the files, removes those of an earlier build that no longer belong there, and says so.</summary>
    /// <param name="compression">The compressed copies the build makes.</param>
    /// <param name="extensions">The extensions of the files it makes them of.</param>
    /// <param name="cancellationToken">Stops the work between files.</param>
    /// <returns>What was done.</returns>
    /// <exception cref="FrontendBuildException">A file could not be written or removed.</exception>
    internal FrontendSiteFiles Write(FrontendCompression compression, IReadOnlyCollection<string> extensions, CancellationToken cancellationToken)
    {
        var written = new List<string>();
        var sitemaps = new List<FrontendSitemapFile>();
        IReadOnlyList<string> removed;
        try
        {
            foreach (var plan in _plans)
            {
                foreach (var file in _kept.Where(k => k.Plan == plan).SelectMany(k => k.Files))
                {
                    sitemaps.Add(new FrontendSitemapFile(plan.Application.Name, Full(file), null));
                }

                foreach (var (_, parts) in _sitemaps.Where(s => s.Plan == plan))
                {
                    WriteSitemaps(plan, parts, cancellationToken);
                    written.AddRange(parts.Select(p => p.FileName));
                    sitemaps.AddRange(parts.Select(p => new FrontendSitemapFile(plan.Application.Name, Full(p.FileName), p.AddressCount)));
                }
            }

            if (sitemaps.Count > 0)
            {
                using var stream = Create(SiteFileNames.SitemapIndex);
                Sitemaps().WriteIndex(stream, sitemaps.Select(s => Path.GetFileName(s.Path)));
                written.Add(SiteFileNames.SitemapIndex);
            }

            if (_robots != null)
            {
                using var stream = Create(SiteFileNames.RobotsTxt);
                stream.Write(Encoding.ASCII.GetBytes(RobotsText(sitemaps.Count > 0)));
                written.Add(SiteFileNames.RobotsTxt);
            }

            removed = _ofEarlierBuilds.Except(written).Except(KeptFiles).ToArray();
            foreach (var file in removed)
            {
                Remove(file);
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            throw new FrontendBuildException($"robots.txt and the sitemap could not be brought up to date in '{_directory}': {e.Message} Check that nothing else holds the files open, and build again.", e);
        }

        var result = new FrontendSiteFiles(
            _robots == null ? null : Full(SiteFileNames.RobotsTxt),
            _robots == null ? Array.Empty<string>() : _robots.Lines.Select(l => l.ToString()).ToArray(),
            sitemaps.Count == 0 ? null : Full(SiteFileNames.SitemapIndex),
            sitemaps,
            removed,
            OutputCompressor.Compress(_directory, written, compression, extensions, cancellationToken, removeStaleCopies: false));
        Report(result);
        return result;
    }

    /// <summary>
    /// Finds the files of earlier builds, and stops for a file of the same name that is not the
    /// build's while the feature that would write it is on.
    /// </summary>
    private void LookAtWhatIsThere()
    {
        var ownOfRoot = _rootSite == null ? Array.Empty<string>() : SiteFileNames.In(_rootSite);
        foreach (var file in ownOfRoot)
        {
            var setting = SiteFileNames.SettingFor(file, _features);
            if (setting != null)
            {
                throw new FrontendBuildException(
                    $"The site of the root application has a file '{file}' of its own, and {setting} is on, so the build writes the site's file{(setting == nameof(PlatformFrontendOptions.Sitemap) ? "s of that kind" : " of that name")} itself. "
                    + $"Remove the file from the frontend's public folder and mark the routes with #[sitemap(..)] instead, or switch {setting} off to keep your own.");
            }
        }

        if (_directory == null)
        {
            return;
        }

        var there = SiteFileNames.In(_directory);
        _ofEarlierBuilds = there.Where(f => !ownOfRoot.Contains(f, StringComparer.Ordinal) && SiteFileNames.IsMarked(Full(f))).ToArray();
        if (_rootSite != null)
        {
            //Whatever else is there goes away with the root application's old site.
            return;
        }

        foreach (var file in there.Except(_ofEarlierBuilds))
        {
            var setting = SiteFileNames.SettingFor(file, _features);
            if (setting != null)
            {
                throw new FrontendBuildException(
                    $"'{Full(file)}' was not written by the build's {setting}, which is on now. If it is in the root application's public folder, remove it there and build every application; if the build program writes it (WriteBuiltFile), remove that call and delete the file; "
                    + $"or switch {setting} off to keep your own.");
            }
        }
    }

    private void PrepareRobots()
    {
        if (!_features.RobotsTxt)
        {
            SayThatDisallowOnlyLeavesOut();
            return;
        }

        _robots = RobotsRules.Create(_applications);
        if (_robots.Problems.Count > 0)
        {
            throw new FrontendBuildException(string.Join(Environment.NewLine, _robots.Problems));
        }

        foreach (var note in _robots.Notes)
        {
            _say("Note: " + note);
        }
    }

    private void SayThatDisallowOnlyLeavesOut()
    {
        var routes = _plans.Where(_features.HasSitemap)
            .SelectMany(p => (_applications.GetRouteTable(p.Application)?.Routes ?? Array.Empty<FrontendRoute>()).Where(r => r.Robots == FrontendRobotsRule.DisallowPage).Select(r => $"'{r.Text}'{(p.IsOneOfSeveral ? " of " + p.Subject : string.Empty)}"))
            .ToList();
        if (routes.Count > 0)
        {
            const int Shown = 5;
            _say($"Note: {string.Join(", ", routes.Take(Shown))}{(routes.Count > Shown ? $" and {routes.Count - Shown} more" : string.Empty)} {(routes.Count == 1 ? "is" : "are")} marked #[sitemap(disallow)], which without robots.txt only leaves {(routes.Count == 1 ? "it" : "them")} out of the sitemap, as #[sitemap(leave_out)] does. Set {nameof(PlatformFrontendOptions.RobotsTxt)} to keep crawlers away as well.");
        }
    }

    private void PrepareSitemaps()
    {
        if (!_features.AnySitemap)
        {
            return;
        }

        var tooLong = new AddressExamples();
        var count = 0;
        foreach (var plan in _plans.Where(_features.HasSitemap))
        {
            if (!_pages.Knows(plan))
            {
                var kept = _ofEarlierBuilds.Select(f => (File: f, Part: SiteFileNames.PartOf(f, plan.Application, _applications))).Where(f => f.Part > 0).OrderBy(f => f.Part).Select(f => f.File).ToArray();
                _kept.Add((plan, kept));
                count += kept.Length;
                RequireRoomInTheIndex(count, plan);
                continue;
            }

            var parts = new List<SitemapPart>();
            foreach (var part in Sitemaps().Split(_pages.PagesToList(plan), SiteFileNames.OfApplication(plan.Application, _applications), a => tooLong.Add($"it is in {plan.Subject}", a)))
            {
                RequireRoomInTheIndex(++count, plan);
                parts.Add(part);
            }

            _sitemaps.Add((plan, parts));
        }

        if (tooLong.Count > 0)
        {
            throw new FrontendBuildException(
                $"{(tooLong.Count == 1 ? "An address is" : $"{tooLong.Count} addresses are")} too long for a sitemap: complete with {_features.BaseUrl.Origin}, an address must have fewer than {_limits.AddressLength} characters. "
                + "Give the page a shorter address, or leave it out of the sitemap: do not return it in ListPages, or mark its route #[sitemap(leave_out)]."
                + string.Concat(tooLong.Lines().Select(l => Environment.NewLine + "  " + l)));
        }
    }

    private void RequireRoomInTheIndex(int count, ApplicationPlan plan)
    {
        if (count > _limits.Files)
        {
            throw new FrontendBuildException(
                $"The site needs more than {_limits.Files} sitemap files, the most a sitemap index can name; the limit is reached in {plan.Subject}. Every file holds up to {_limits.Addresses} addresses. "
                + $"Let ListPages return fewer pages, mark routes #[sitemap(leave_out)], or switch {nameof(PlatformFrontendOptions.Sitemap)} off for an application.");
        }
    }

    private SitemapWriter Sitemaps() => new(_features.BaseUrl.Origin, _limits);

    private void WriteSitemaps(ApplicationPlan plan, IReadOnlyList<SitemapPart> parts, CancellationToken cancellationToken)
    {
        using var pages = _pages.PagesToList(plan).GetEnumerator();
        foreach (var part in parts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var stream = Create(part.FileName);
            Sitemaps().Write(stream, Take(pages, part.AddressCount));
        }
    }

    private static IEnumerable<FrontendPage> Take(IEnumerator<FrontendPage> pages, int count)
    {
        for (var i = 0; i < count && pages.MoveNext(); i++)
        {
            yield return pages.Current;
        }
    }

    private string RobotsText(bool hasSitemap)
    {
        var text = new StringBuilder("# ").Append(SiteFileNames.Mark).Append('\n');
        if (_robots.Lines.Count == 0)
        {
            text.Append("# Everything is allowed.\nUser-agent: *\nDisallow:\n");
        }
        else
        {
            text.Append("# Everything is allowed that no line below disallows. The longest line that fits an address counts; the longest are first.\nUser-agent: *\n");
            foreach (var line in _robots.Lines)
            {
                text.Append(line).Append('\n');
            }
        }

        return hasSitemap ? text.Append("\nSitemap: ").Append(_features.BaseUrl.Origin).Append('/').Append(SiteFileNames.SitemapIndex).Append('\n').ToString() : text.ToString();
    }

    private void Report(FrontendSiteFiles result)
    {
        if (result.RobotsTxtFile != null)
        {
            var unknown = _plans.Where(p => _applications.GetRouteTable(p.Application) == null).Select(p => p.Subject).ToList();
            _say($"Wrote {SiteFileNames.RobotsTxt}: {(result.RobotsTxtRules.Count == 0 ? "everything is allowed" : $"{result.RobotsTxtRules.Count} lines from the markings of the routes")}{(result.SitemapFile == null ? string.Empty : ", and the address of the sitemap")}."
                + (unknown.Count == 0 ? string.Empty : $" It has nothing of {string.Join(" and ", unknown)}, because the routes there are not known to this build."));
            WarnOfFilesOutOfReach();
        }

        if (result.SitemapFile != null)
        {
            _say($"Wrote {SiteFileNames.SitemapIndex}, which names {(result.Sitemaps.Count == 1 ? "1 file" : $"{result.Sitemaps.Count} files")}:");
            foreach (var application in result.Sitemaps.GroupBy(s => s.ApplicationName))
            {
                var (first, last) = (Path.GetFileName(application.First().Path), Path.GetFileName(application.Last().Path));
                _say($"  {first}{(first == last ? string.Empty : $" to {last}")}: " + (application.First().AddressCount == null
                    ? "left as an earlier build wrote it, because the routes of the application are not known to this build."
                    : $"{application.Sum(s => s.AddressCount)} addresses."));
            }
        }
        else if (_features.AnySitemap)
        {
            _say($"Warning: no {SiteFileNames.SitemapIndex} was written, because no application has a page to list and a sitemap must name at least one.");
        }

        if (result.RemovedFiles.Count > 0)
        {
            const int Shown = 5;
            _say($"Removed {string.Join(", ", result.RemovedFiles.Take(Shown))}{(result.RemovedFiles.Count > Shown ? $" and {result.RemovedFiles.Count - Shown} more" : string.Empty)} of an earlier build.");
        }
    }

    /// <summary>
    /// The lines never take <c>/api</c>, <c>/assets</c> or another application. What they can
    /// take is a file the developer put below an address of their own marked pages, such as
    /// <c>wwwroot/app/logo.png</c> with a signed-in area <c>/app</c>; a public page may show it.
    /// </summary>
    private void WarnOfFilesOutOfReach()
    {
        if (_robots.Lines.All(l => l.IsAllowed))
        {
            return;
        }

        var files = new AddressExamples();
        foreach (var folder in new[] { _directory, Path.Combine(Path.GetDirectoryName(_directory), "wwwroot") }.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                var relative = Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');
                if (relative.EndsWith("/index.html", StringComparison.Ordinal) || OutputCompressor.IsCopyName(relative) || PreRenderedPages.IsInFolder(relative))
                {
                    continue;
                }

                var address = RobotsPattern.Write(relative.Split('/'));
                if (!_robots.Allow(address))
                {
                    files.Add("a line for a marked area or route takes the address", address);
                }
            }
        }

        if (files.Count > 0)
        {
            _say($"Warning: {SiteFileNames.RobotsTxt} keeps crawlers from {(files.Count == 1 ? "a file" : $"{files.Count} files")}. A public page that shows one is read without it; put such files into the frontend's assets, or into a folder that is no route's:");
            foreach (var line in files.Lines())
            {
                _say("  " + line);
            }
        }
    }

    private FileStream Create(string fileName)
    {
        Remove(fileName);
        return new FileStream(Full(fileName), FileMode.Create, FileAccess.Write);
    }

    /// <summary>Removes a file with its compressed copies, the copies first: one without its file would be nobody's.</summary>
    private void Remove(string fileName)
    {
        foreach (var suffix in new[] { OutputCompressor.BrotliSuffix, OutputCompressor.GzipSuffix, string.Empty })
        {
            File.Delete(Full(fileName) + suffix);
        }
    }

    private string Full(string fileName) => Path.Combine(_directory, fileName);
}
