using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>
/// One route of a frontend application with its markings worked out: what the sitemap,
/// <c>robots.txt</c> and prerendering do with it. Made by <see cref="FrontendRouteTable"/>.
/// </summary>
public sealed class FrontendRoute
{
    internal FrontendRoute(FrontendRouteDeclaration declaration, IReadOnlyList<FrontendRouteSegment> segments, bool isSignedIn, bool isPreRenderOff)
    {
        Declaration = declaration;
        Segments = segments;
        Text = FrontendRouteText.Join(segments);
        IsInSignedInArea = isSignedIn;
        IsDynamic = segments.Any(s => s.Kind != FrontendRouteSegmentKind.Fixed);
        IsCatchAll = segments.Count > 0 && segments[^1].Kind == FrontendRouteSegmentKind.CatchAll;
        IsPreRendered = !declaration.IsRedirect && !IsCatchAll && !isSignedIn && !isPreRenderOff && !declaration.PreRenderOff
            && declaration.Marking != FrontendRouteMarking.Disallow;
        IsListed = !declaration.IsRedirect && !IsCatchAll && declaration.Marking switch
        {
            FrontendRouteMarking.Include => true,
            FrontendRouteMarking.None => !isSignedIn,
            _ => false,
        };
        Robots = declaration.IsRedirect ? FrontendRobotsRule.None : declaration.Marking switch
        {
            FrontendRouteMarking.Include => isSignedIn ? FrontendRobotsRule.AllowPage : FrontendRobotsRule.None,
            FrontendRouteMarking.LeaveOut => FrontendRobotsRule.None,
            FrontendRouteMarking.Disallow => FrontendRobotsRule.DisallowPage,
            _ => isSignedIn ? FrontendRobotsRule.DisallowArea : FrontendRobotsRule.None,
        };
    }

    /// <summary>The route's text, relative to its application: <c>/</c>, <c>/sources/:id</c>; without query and hash, and without a slash at the end.</summary>
    public string Text { get; }

    /// <summary>The segments of the text; none for the application's start page (<c>/</c>).</summary>
    public IReadOnlyList<FrontendRouteSegment> Segments { get; }

    /// <summary>What the frontend declared.</summary>
    public FrontendRouteDeclaration Declaration { get; }

    /// <summary>How the frontend's source names the route (<c>Route::Source</c>), or <c>null</c>.</summary>
    public string Name => Declaration.Name;

    /// <summary>
    /// Whether the route has a dynamic or a catch-all segment, so that its addresses are not
    /// known from the route alone. A route without one is fixed: its text is its one address.
    /// </summary>
    public bool IsDynamic { get; }

    /// <summary>Whether the route ends in a catch-all segment. Such a route is never listed and never prerendered.</summary>
    public bool IsCatchAll { get; }

    /// <summary>
    /// Whether the route takes every address there is: it is a catch-all segment and nothing
    /// else (<c>/:..segments</c>). In an application that has one it is what the visitor sees
    /// for an address of no other route, which is most often the application's "page not found".
    /// </summary>
    public bool TakesEveryAddress => IsCatchAll && Segments.Count == 1;

    /// <summary>Whether the address is a redirect to another route, and no page.</summary>
    public bool IsRedirect => Declaration.IsRedirect;

    /// <summary>Whether the route is in an area that needs a signed-in user.</summary>
    public bool IsInSignedInArea { get; }

    /// <summary>Whether the route's pages are listed in the sitemap.</summary>
    public bool IsListed { get; }

    /// <summary>What <c>robots.txt</c> is to say about the route.</summary>
    public FrontendRobotsRule Robots { get; }

    /// <summary>Whether the route's pages may be prerendered.</summary>
    public bool IsPreRendered { get; }

    /// <summary>The route's text, and its name in the source when it is known.</summary>
    /// <returns>A text for messages.</returns>
    public override string ToString() => Name == null ? Text : $"{Text} ({Name})";

    /// <summary>Whether the route takes the whole of an address.</summary>
    internal bool Takes(IReadOnlyList<string> address)
        => (IsCatchAll ? address.Count >= Segments.Count - 1 : address.Count == Segments.Count) && FrontendRouteText.TakesStart(Segments, address);
}
