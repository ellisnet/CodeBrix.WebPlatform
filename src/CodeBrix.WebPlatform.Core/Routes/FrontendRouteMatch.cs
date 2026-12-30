namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>
/// The route an address leads to, and what the sitemap and prerendering do with that ONE address.
/// That can be less than they do with the route: an address of a public route that lies inside a
/// signed-in area belongs to the area.
/// </summary>
public sealed class FrontendRouteMatch
{
    internal FrontendRouteMatch(FrontendRoute route, bool isInSignedInArea, bool isInPreRenderOffArea)
    {
        Route = route;
        IsInSignedInArea = isInSignedInArea;
        IsListed = route.IsListed && (!isInSignedInArea || route.Declaration.Marking == FrontendRouteMarking.Include);
        IsPreRendered = route.IsPreRendered && !isInSignedInArea && !isInPreRenderOffArea;
    }

    /// <summary>The route: the one the application shows for the address.</summary>
    public FrontendRoute Route { get; }

    /// <summary>Whether the address lies in an area that needs a signed-in user.</summary>
    public bool IsInSignedInArea { get; }

    /// <summary>Whether the address is listed in the sitemap.</summary>
    public bool IsListed { get; }

    /// <summary>Whether the address may be prerendered.</summary>
    public bool IsPreRendered { get; }
}
