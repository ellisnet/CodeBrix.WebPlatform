using System.Collections.Generic;

namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>An area of a frontend application: every address at one address or below it.</summary>
public sealed class FrontendRouteArea
{
    internal FrontendRouteArea(IReadOnlyList<FrontendRouteSegment> segments)
    {
        Segments = segments;
        Text = FrontendRouteText.Join(segments);
    }

    /// <summary>
    /// The area's address, relative to its application: <c>/app</c>, or <c>/</c> for the whole
    /// application. It may have dynamic segments (<c>/teams/:team</c>).
    /// </summary>
    public string Text { get; }

    /// <summary>The segments of the address; none for the whole application.</summary>
    public IReadOnlyList<FrontendRouteSegment> Segments { get; }

    /// <summary>The area's address.</summary>
    /// <returns><see cref="Text"/>.</returns>
    public override string ToString() => Text;

    /// <summary>Whether a route is written at the area's address or below it.</summary>
    internal bool Holds(IReadOnlyList<FrontendRouteSegment> route)
    {
        if (route.Count < Segments.Count)
        {
            return false;
        }

        for (var i = 0; i < Segments.Count; i++)
        {
            if (!Segments[i].IsSamePlace(route[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether an address is the area's address or below it.</summary>
    internal bool HoldsAddress(IReadOnlyList<string> address)
        => address.Count >= Segments.Count && FrontendRouteText.TakesStart(Segments, address);
}
