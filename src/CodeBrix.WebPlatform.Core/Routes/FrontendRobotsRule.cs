namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>What <c>robots.txt</c> is to say about a frontend route.</summary>
public enum FrontendRobotsRule
{
    /// <summary>Nothing: what is not named in <c>robots.txt</c> is allowed.</summary>
    None,

    /// <summary>
    /// The route is in a signed-in area, and the area is disallowed as a whole: one rule for the
    /// area (<see cref="FrontendRouteTable.SignedInAreas"/>), none for the route.
    /// </summary>
    DisallowArea,

    /// <summary>The route is a public page inside a signed-in area: a rule that allows this page.</summary>
    AllowPage,

    /// <summary>A rule that disallows this page and no other.</summary>
    DisallowPage,
}
