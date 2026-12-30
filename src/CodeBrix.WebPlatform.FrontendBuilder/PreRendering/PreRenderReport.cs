using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// The lines a build writes about the prerendered pages of an application. Skipped pages are
/// grouped by the kind of their first reason, with a few of each kind in words, so that the
/// report stays short whatever the number of pages; <see cref="FrontendBuildResult.PreRendering"/>
/// has them all.
/// </summary>
internal static class PreRenderReport
{
    /// <summary>How many pages of one kind are shown.</summary>
    internal const int Shown = 3;

    /// <summary>The lines.</summary>
    internal static IEnumerable<string> Lines(ApplicationPlan plan, FrontendPreRenderingResult result)
    {
        var all = result.Pages.Count + result.SkippedPages.Count;
        yield return $"Prerendered {result.Pages.Count} of {all} {(all == 1 ? "page" : "pages")} of {plan.Subject} in {result.Elapsed.TotalSeconds:0.0} s: {result.DocumentBytes} bytes of HTML.";
        if (result.SkippedPages.Count == 0)
        {
            yield break;
        }

        yield return result.SkippedPages.Count == 1
            ? "Warning: 1 page is not prerendered. It is served as without prerendering; this changes nothing in a sitemap:"
            : $"Warning: {result.SkippedPages.Count} pages are not prerendered. They are served as without prerendering; this changes nothing in a sitemap:";
        foreach (var kind in result.SkippedPages.GroupBy(p => p.Reasons[0].Code, StringComparer.Ordinal))
        {
            var pages = kind.ToList();
            yield return $"  {pages.Count} {kind.Key}:";
            foreach (var line in pages.Take(Shown).SelectMany(p => p.Reasons).SelectMany(r => r.Text.Split('\n')))
            {
                yield return "    " + line.TrimEnd();
            }

            if (pages.Count > Shown)
            {
                yield return $"    ... and {pages.Count - Shown} more.";
            }
        }

        var same = WhatAllMean(result);
        if (same != null)
        {
            yield return same;
        }
    }

    /// <summary>When no page at all could be prerendered and one reason is common to all, what that most likely means; else <c>null</c>.</summary>
    private static string WhatAllMean(FrontendPreRenderingResult result)
    {
        if (result.Pages.Count > 0)
        {
            return null;
        }

        var common = result.SkippedPages[0].Reasons.Select(r => r.Code).FirstOrDefault(c => result.SkippedPages.All(p => p.Reasons.Any(r => r.Code == c)));
        if (common == null)
        {
            return null;
        }

        var text = $"  NOT ONE page could be prerendered, each for the same reason ({common}). ";
        return text + common switch
        {
            "request_failed" => "Most likely the backend runs but cannot answer: a database or another service it needs is not running, or not reachable from this machine with the settings it was started with "
                + $"({nameof(PlatformFrontendOptions)}.{nameof(PlatformFrontendOptions.BackendEnvironmentVariables)} adds to them), or something in it, such as a rate limit, turns the build's many requests away. The first page's sentence has the backend's answer.",
            "never_at_rest" => "Most likely the backend does not answer the pages' requests in time, because it waits for a database or another service that is not there; or a part of the application that is on every page never comes to rest.",
            "not_found" => "Most likely something every page asks for is not where the application asks for it.",
            _ => "Look at what every page of the application has in common: its root component, its layout, its navigation.",
        };
    }
}
