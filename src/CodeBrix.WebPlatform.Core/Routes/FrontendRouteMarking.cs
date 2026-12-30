namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>
/// What a route's own <c>#[sitemap(..)]</c> marking says. It beats the signed-in area the route
/// is in.
/// </summary>
public enum FrontendRouteMarking
{
    /// <summary>No marking: the route follows its area, and is public outside every signed-in area.</summary>
    None,

    /// <summary><c>include</c>: a public page inside a signed-in area. It is not prerendered.</summary>
    Include,

    /// <summary>
    /// <c>leave_out</c>: not listed in the sitemap; <c>robots.txt</c> says nothing about it. Its
    /// pages may be prerendered all the same, outside a signed-in area.
    /// </summary>
    LeaveOut,

    /// <summary><c>disallow</c>: not listed in the sitemap, and disallowed in <c>robots.txt</c>. Never prerendered.</summary>
    Disallow,
}
