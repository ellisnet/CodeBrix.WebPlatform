namespace CodeBrix.WebPlatform.FrontendBuilder;

/// <summary>
/// One sitemap file with the pages of one frontend application, as the sitemap index names it
/// (part of <see cref="FrontendSiteFiles"/>).
/// </summary>
public sealed class FrontendSitemapFile
{
    internal FrontendSitemapFile(string applicationName, string path, int? addressCount)
    {
        ApplicationName = applicationName;
        Path = path;
        AddressCount = addressCount;
    }

    /// <summary>The name of the application whose pages it lists; "app" for the root application.</summary>
    public string ApplicationName { get; }

    /// <summary>The file, as a full path.</summary>
    public string Path { get; }

    /// <summary>
    /// How many pages it lists. <c>null</c> for a file of an earlier build that this one left as
    /// it was, because it built another application and does not know this one's routes.
    /// </summary>
    public int? AddressCount { get; }

    /// <summary>A line fit to show: the path and the number of pages.</summary>
    /// <returns>For example <c>/site/frontend-built/sitemap-app.xml 120 addresses</c>.</returns>
    public override string ToString() => Path + (AddressCount == null ? " (of an earlier build)" : AddressCount == 1 ? " 1 address" : $" {AddressCount} addresses");
}
