using System.Collections.Generic;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.Settings;

/// <summary>
/// What ONE build does for <c>robots.txt</c>, the sitemap and prerendered pages, given its
/// configuration (<see cref="PlatformFrontend.SiteFeaturesFor"/>). Everything is off in a debug
/// build, so a build step that asks this object, and nothing else, acts in release builds only.
/// </summary>
internal sealed class SiteFeatures
{
    /// <summary>The features of a build that has none: every debug build.</summary>
    internal static readonly SiteFeatures None = new(null);

    private readonly bool _isOn;

    /// <summary>Creates the features of a release build.</summary>
    /// <param name="settings">The settings, or <c>null</c> for a build with every feature off.</param>
    internal SiteFeatures(SiteSettings settings)
    {
        _isOn = settings != null;
        RobotsTxt = settings?.RobotsTxt ?? false;
        AnySitemap = settings?.AnySitemap ?? false;
        AnyPreRender = settings?.AnyPreRender ?? false;
        BaseUrl = settings?.BaseUrl;
    }

    /// <summary>Whether the build writes the site's <c>robots.txt</c>.</summary>
    internal bool RobotsTxt { get; }

    /// <summary>Whether the build writes a sitemap: at least one application is listed.</summary>
    internal bool AnySitemap { get; }

    /// <summary>Whether the build prerenders pages of at least one application.</summary>
    internal bool AnyPreRender { get; }

    /// <summary>
    /// The site's address: never <c>null</c> when <see cref="AnySitemap"/> is so (the build has
    /// stopped before), and otherwise <c>null</c> when the developer gives none.
    /// </summary>
    internal SiteAddress BaseUrl { get; }

    /// <summary>Whether the build lists an application's pages in the sitemap.</summary>
    /// <param name="plan">The application.</param>
    internal bool HasSitemap(ApplicationPlan plan) => _isOn && plan.Sitemap;

    /// <summary>Whether the build prerenders an application's pages.</summary>
    /// <param name="plan">The application.</param>
    internal bool HasPreRender(ApplicationPlan plan) => _isOn && plan.PreRender;

    /// <summary>
    /// The settings, by name, that are on and need an application's route table; empty when none
    /// does. <c>robots.txt</c> needs the table of EVERY application: the site has one file, and
    /// each application's markings give lines of it.
    /// </summary>
    /// <param name="plan">The application.</param>
    internal IReadOnlyList<string> NeedingRouteTable(ApplicationPlan plan)
    {
        var names = new List<string>();
        if (RobotsTxt)
        {
            names.Add(nameof(PlatformFrontendOptions.RobotsTxt));
        }

        if (HasSitemap(plan))
        {
            names.Add(nameof(PlatformFrontendOptions.Sitemap));
        }

        if (HasPreRender(plan))
        {
            names.Add(nameof(PlatformFrontendOptions.PreRender));
        }

        return names;
    }
}
