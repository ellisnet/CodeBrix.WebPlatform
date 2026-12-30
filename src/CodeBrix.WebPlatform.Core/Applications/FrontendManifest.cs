using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.Core.Applications;

/// <summary>
/// The names used in the frontend manifest: the small file the frontend build writes into the
/// built frontend folder (<see cref="BuiltFrontend.FolderName"/> in the backend project's folder),
/// beside the built frontend applications, to tell the backend which applications were built
/// and where they are, and the route table of each application for which a feature of the build
/// needs one. The build writes it anew every time and the backend only
/// reads it; it is build output, never edited and never committed, and it is not served.
/// </summary>
public static class FrontendManifest
{
    /// <summary>The file's name, at the top of the built frontend folder (<see cref="BuiltFrontend.FolderName"/>).</summary>
    public const string FileName = "codebrix-frontends.toml";

    /// <summary>The value of <see cref="WrittenByKey"/> in a file the frontend build wrote.</summary>
    public const string WrittenBy = "CodeBrix.WebPlatform.FrontendBuilder";

    /// <summary>The layout this version of the platform writes and reads.</summary>
    public const long CurrentFormat = 1;

    /// <summary>The key that says who wrote the file.</summary>
    public const string WrittenByKey = "written-by";

    /// <summary>The key that holds the layout's number.</summary>
    public const string FormatKey = "format";

    /// <summary>The name of the table array with one table per application.</summary>
    public const string ApplicationTable = "application";

    /// <summary>The key, in an application's table, that holds its name.</summary>
    public const string NameKey = "name";

    /// <summary>The key, in an application's table, that says whether it is the default application.</summary>
    public const string DefaultKey = "default";

    /// <summary>The key, in an application's table, that holds its folder below the built frontend folder (empty for that folder itself).</summary>
    public const string FolderKey = "folder";

    /// <summary>
    /// The name of the table array, in an application's table, with one table per route of its
    /// route table, in the order in which the application's router tries them. An application
    /// with no such table has no route table recorded.
    /// </summary>
    public const string RouteTable = "route";

    /// <summary>The key, in an application's table, that lists the areas that need a signed-in user; written only with a route table that has some.</summary>
    public const string SignedInAreasKey = "signed-in-areas";

    /// <summary>The key, in an application's table, that lists the areas that are not to be prerendered; written only with a route table that has some.</summary>
    public const string PreRenderOffAreasKey = "pre-render-off-areas";

    /// <summary>The key, in a route's table, that holds the route's text.</summary>
    public const string RouteTextKey = "text";

    /// <summary>The key, in a route's table, that holds its name in the frontend's source; written only when it is known.</summary>
    public const string RouteNameKey = "name";

    /// <summary>The key, in a route's table, that holds its own sitemap marking (<see cref="IncludeMarking"/>, <see cref="LeaveOutMarking"/> or <see cref="DisallowMarking"/>); written only when it has one.</summary>
    public const string RouteMarkingKey = "sitemap";

    /// <summary>The key, in a route's table, that is true for a route marked not to be prerendered; written only then.</summary>
    public const string RoutePreRenderOffKey = "pre-render-off";

    /// <summary>The key, in a route's table, that is true for a redirect; written only then.</summary>
    public const string RouteRedirectKey = "redirect";

    /// <summary>The value of <see cref="RouteMarkingKey"/> for <see cref="FrontendRouteMarking.Include"/>.</summary>
    public const string IncludeMarking = "include";

    /// <summary>The value of <see cref="RouteMarkingKey"/> for <see cref="FrontendRouteMarking.LeaveOut"/>.</summary>
    public const string LeaveOutMarking = "leave_out";

    /// <summary>The value of <see cref="RouteMarkingKey"/> for <see cref="FrontendRouteMarking.Disallow"/>.</summary>
    public const string DisallowMarking = "disallow";
}
