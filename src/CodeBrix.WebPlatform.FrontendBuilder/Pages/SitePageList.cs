using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>
/// THE PAGES OF THE SITE in one build: the one list that the sitemap and prerendering are made
/// from (<see cref="PlatformFrontend.SitePages"/>). It has only what the build is to do: with the
/// sitemap off for an application none of its pages is listed, with prerendering off none is to
/// be prerendered. Made by <see cref="SitePageListBuilder"/>.
/// </summary>
internal sealed class SitePageList
{
    /// <summary>The list of a build that needs none.</summary>
    internal static readonly SitePageList None = new(new Dictionary<string, IReadOnlyList<FrontendPage>>());

    private readonly IReadOnlyDictionary<string, IReadOnlyList<FrontendPage>> _pages;

    /// <summary>Creates the list.</summary>
    /// <param name="pages">The pages by application name; an application whose pages are not known is not in it.</param>
    internal SitePageList(IReadOnlyDictionary<string, IReadOnlyList<FrontendPage>> pages)
    {
        _pages = pages;
    }

    /// <summary>
    /// Whether an application's pages are known. False when neither the sitemap nor prerendering
    /// is on for it, and, in a build of one application, for another one whose route table no
    /// earlier release build has recorded.
    /// </summary>
    internal bool Knows(ApplicationPlan plan) => _pages.ContainsKey(plan.Application.Name);

    /// <summary>
    /// Every page of an application that is listed or prerendered: first those of the routes
    /// without a dynamic segment, in the order of the route table, then the others in the order in
    /// which the backend returned them. No address is there twice. Empty when none is known.
    /// </summary>
    internal IReadOnlyList<FrontendPage> Pages(ApplicationPlan plan) => _pages.TryGetValue(plan.Application.Name, out var pages) ? pages : Array.Empty<FrontendPage>();

    /// <summary>The pages of an application that go into the sitemap.</summary>
    internal IEnumerable<FrontendPage> PagesToList(ApplicationPlan plan) => Pages(plan).Where(p => p.IsListed);

    /// <summary>The pages of an application that are to be prerendered.</summary>
    internal IEnumerable<FrontendPage> PagesToPreRender(ApplicationPlan plan) => Pages(plan).Where(p => p.IsPreRendered);
}
