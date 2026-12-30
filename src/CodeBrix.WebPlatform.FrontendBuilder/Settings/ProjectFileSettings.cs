using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.FrontendBuilder.Settings;

/// <summary>
/// The site settings written as properties in the build program's project file, as text. The
/// targets file of this library's package (<c>buildTransitive</c>) makes each property that is set
/// an assembly metadata attribute of the build program, whose key is the property's name;
/// <see cref="Read"/> finds them there when the program runs. What the values mean, and whether
/// they are used at all, is decided by <see cref="SiteSettings"/>.
/// </summary>
internal sealed class ProjectFileSettings
{
    // THE NAMES ARE A CONTRACT with the targets file, which writes them as the metadata keys.

    /// <summary>The project-file property for <see cref="PlatformFrontendOptions.RobotsTxt"/>.</summary>
    internal const string RobotsTxtProperty = "WebPlatformRobotsTxt";

    /// <summary>The project-file property for <see cref="PlatformFrontendOptions.Sitemap"/>.</summary>
    internal const string SitemapProperty = "WebPlatformSitemap";

    /// <summary>The project-file property for <see cref="PlatformFrontendOptions.BaseUrl"/>.</summary>
    internal const string BaseUrlProperty = "WebPlatformBaseUrl";

    /// <summary>The project-file property for <see cref="PlatformFrontendOptions.PreRender"/>.</summary>
    internal const string PreRenderProperty = "WebPlatformPreRender";

    /// <summary>Every property, in the order messages about them are given.</summary>
    internal static readonly IReadOnlyList<string> PropertyNames = new[] { RobotsTxtProperty, SitemapProperty, BaseUrlProperty, PreRenderProperty };

    /// <summary>A project file that sets none of them.</summary>
    internal static readonly ProjectFileSettings None = new(new Dictionary<string, string>());

    private readonly IReadOnlyDictionary<string, string> _values;

    /// <summary>Creates the settings from the properties' values; a blank value is one that is not set.</summary>
    /// <param name="values">The values by property name. Other names are ignored.</param>
    internal ProjectFileSettings(IEnumerable<KeyValuePair<string, string>> values)
    {
        var kept = new Dictionary<string, string>();
        foreach (var (name, value) in values)
        {
            if (PropertyNames.Contains(name) && !string.IsNullOrWhiteSpace(value))
            {
                kept[name] = value.Trim();
            }
        }

        _values = kept;
    }

    /// <summary>The value of a property as it was written, or <c>null</c> when it is not set.</summary>
    /// <param name="property">The property's name.</param>
    internal string Get(string property) => _values.GetValueOrDefault(property);

    /// <summary>Reads what the project file of a compiled program set.</summary>
    /// <param name="program">The build program's assembly (the entry assembly of the process), or
    /// <c>null</c> when there is none: nothing is set.</param>
    internal static ProjectFileSettings Read(Assembly program)
        => program == null
            ? None
            : new ProjectFileSettings(program.GetCustomAttributes<AssemblyMetadataAttribute>().Select(a => KeyValuePair.Create(a.Key, a.Value)));
}
