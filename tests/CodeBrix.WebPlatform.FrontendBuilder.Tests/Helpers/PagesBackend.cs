using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;

/// <summary>
/// The sample backend that lists its pages (tests/CodeBrix.WebPlatform.PageList.Tests.SampleBackend),
/// in the folder its own build put it in, with everything a built backend has.
/// </summary>
public static class PagesBackend
{
    /// <summary>The name of its page class, as messages show it.</summary>
    public const string PagesClass = "CodeBrix.WebPlatform.PageList.Tests.SampleBackend.SitePages (CodeBrix.WebPlatform.PageList.Tests.SampleBackend)";

    /// <summary>The name of the page class in the library it uses.</summary>
    public const string LibraryPagesClass = "CodeBrix.WebPlatform.PageList.Tests.SampleData.SourcePages (CodeBrix.WebPlatform.PageList.Tests.SampleData)";

    /// <summary>Its assembly, as the build of this test project recorded it.</summary>
    public static string Assembly { get; } = Recorded("PagesBackend");

    /// <summary>
    /// A backend without a page class: <see cref="Frontends.SampleBackendAssembly"/> in the folder
    /// its own build put it in, where its runtime configuration is beside it.
    /// </summary>
    public static string WithoutPagesAssembly { get; } = Recorded("PlainBackend");

    /// <summary>The folder of its assembly.</summary>
    public static string Folder => Path.GetDirectoryName(Assembly);

    /// <summary>The environment that makes its page class behave in a way (<c>SitePages.Variable</c> there).</summary>
    public static IReadOnlyDictionary<string, string> Behaving(string behaviour) => new Dictionary<string, string> { ["SAMPLE_PAGES"] = behaviour };

    private static string Recorded(string name)
        => Path.GetFullPath(typeof(PagesBackend).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == name).Value);
}
