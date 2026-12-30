using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.Settings;

/// <summary>
/// THE ONE PLACE that works out <c>robots.txt</c>, sitemap, site address and prerendering from
/// the C# options and the build program's project file. Creating it never fails: what is wrong is
/// in <see cref="Problems"/>, for the build to stop on. What a build may act on is
/// <see cref="SiteFeatures"/>, which knows the configuration.
/// <list type="bullet">
/// <item>One frontend application (however the options name it): the C# value that is set wins,
/// else the project file's, else off. Two values that differ are a note.</item>
/// <item>Several applications: the project file's values are ignored, not even checked, with a
/// note for each. A project file cannot say which application it means.</item>
/// <item>An application's own C# value comes before the one for the whole build.</item>
/// </list>
/// </summary>
internal sealed class SiteSettings
{
    private const string ProjectFile = "the build program's project file";

    private readonly List<string> _problems = new();
    private readonly List<string> _notes = new();
    private readonly bool _sitemap;
    private readonly bool _preRender;

    private SiteSettings(PlatformFrontendOptions options, ProjectFileSettings projectFile)
    {
        var several = options.Applications.Count > 1;
        if (several)
        {
            foreach (var property in ProjectFileSettings.PropertyNames.Where(p => projectFile.Get(p) != null))
            {
                _notes.Add(IgnoredText(property, projectFile.Get(property)));
            }

            projectFile = ProjectFileSettings.None;
        }

        var only = options.Applications.Count == 1 ? options.Applications[0] : null;
        RobotsTxt = Resolve(options.RobotsTxt, nameof(options.RobotsTxt), projectFile, ProjectFileSettings.RobotsTxtProperty);
        _sitemap = Resolve(only?.Sitemap ?? options.Sitemap, nameof(options.Sitemap), projectFile, ProjectFileSettings.SitemapProperty);
        _preRender = Resolve(only?.PreRender ?? options.PreRender, nameof(options.PreRender), projectFile, ProjectFileSettings.PreRenderProperty);
        AnySitemap = options.Applications.Count == 0 ? _sitemap : options.Applications.Any(HasSitemap);
        AnyPreRender = options.Applications.Count == 0 ? _preRender : options.Applications.Any(HasPreRender);
        BaseUrl = ResolveBaseUrl(options.BaseUrl, projectFile, several);
    }

    /// <summary>Whether the site gets a generated <c>robots.txt</c>.</summary>
    internal bool RobotsTxt { get; }

    /// <summary>The site's address, or <c>null</c> when none is given (or it is a problem).</summary>
    internal SiteAddress BaseUrl { get; }

    /// <summary>Whether any application is listed in the sitemap.</summary>
    internal bool AnySitemap { get; }

    /// <summary>Whether any application is prerendered.</summary>
    internal bool AnyPreRender { get; }

    /// <summary>What a release build must stop on, one complete sentence or two each.</summary>
    internal IReadOnlyList<string> Problems => _problems;

    /// <summary>What a release build must say, one line each: values that differ or are ignored.</summary>
    internal IReadOnlyList<string> Notes => _notes;

    /// <summary>Works the settings out.</summary>
    /// <param name="options">The C# options.</param>
    /// <param name="projectFile">What the build program's project file sets.</param>
    internal static SiteSettings Create(PlatformFrontendOptions options, ProjectFileSettings projectFile) => new(options, projectFile);

    /// <summary>Whether an application is listed in the sitemap.</summary>
    /// <param name="application">Its options; <c>null</c> for the application the options name without a list.</param>
    internal bool HasSitemap(FrontendApplicationOptions application) => application?.Sitemap ?? _sitemap;

    /// <summary>Whether an application's pages are prerendered.</summary>
    /// <param name="application">Its options; <c>null</c> for the application the options name without a list.</param>
    internal bool HasPreRender(FrontendApplicationOptions application) => application?.PreRender ?? _preRender;

    private bool Resolve(bool? option, string name, ProjectFileSettings projectFile, string property)
    {
        var text = projectFile.Get(property);
        if (text == null)
        {
            return option ?? false;
        }

        if (!bool.TryParse(text, out var value))
        {
            _problems.Add($"{property} in {ProjectFile} is '{text}'; it must be true or false. Correct it, or remove it (off).");
            return option ?? false;
        }

        if (option.HasValue && option.Value != value)
        {
            _notes.Add(DifferText(name, Text(option.Value), property, Text(value)));
        }

        return option ?? value;
    }

    private SiteAddress ResolveBaseUrl(string option, ProjectFileSettings projectFile, bool several)
    {
        const string Name = nameof(PlatformFrontendOptions.BaseUrl);
        var property = projectFile.Get(ProjectFileSettings.BaseUrlProperty);
        var isGiven = !string.IsNullOrWhiteSpace(option);
        var fromOption = isGiven ? Check($"{nameof(PlatformFrontendOptions)}.{Name}", option) : null;
        var fromProjectFile = property != null ? Check($"{ProjectFileSettings.BaseUrlProperty} in {ProjectFile}", property) : null;
        if (!isGiven && property == null && AnySitemap)
        {
            _problems.Add($"The sitemap is on and the site's address is not given; a sitemap holds complete addresses. Set {nameof(PlatformFrontendOptions)}.{Name}"
                + (several ? string.Empty : $" (or {ProjectFileSettings.BaseUrlProperty} in {ProjectFile})") + $" to it, for example {SiteAddress.Example}");
        }

        if (fromOption != null && fromProjectFile != null && fromOption.Origin != fromProjectFile.Origin)
        {
            _notes.Add(DifferText(Name, $"'{fromOption}'", ProjectFileSettings.BaseUrlProperty, $"'{fromProjectFile}'"));
        }

        return isGiven ? fromOption : fromProjectFile;
    }

    private SiteAddress Check(string what, string text)
    {
        var address = SiteAddress.Parse(text, out var problem);
        if (problem != null)
        {
            _problems.Add($"{what} {problem}");
        }

        return address;
    }

    private static string Text(bool value) => value ? "true" : "false";

    private static string DifferText(string name, string option, string property, string value)
        => $"Note: {name} is {option} in the C# options and {property} is {value} in {ProjectFile}; the C# value is used. Remove one of the two.";

    private static string IgnoredText(string property, string value)
    {
        var name = property.Substring("WebPlatform".Length);
        var perApplication = property is ProjectFileSettings.SitemapProperty or ProjectFileSettings.PreRenderProperty
            ? $", or {nameof(FrontendApplicationOptions)}.{name} for one application"
            : string.Empty;

        // An address may hold a password (SiteAddress.Parse refuses it); it is not repeated.
        var shown = value.Contains('@') ? string.Empty : $" ({value})";
        return $"Warning: {property}{shown} in {ProjectFile} is ignored, because the build has several frontend applications. Set it in the C# options: {nameof(PlatformFrontendOptions)}.{name}{perApplication}.";
    }
}
