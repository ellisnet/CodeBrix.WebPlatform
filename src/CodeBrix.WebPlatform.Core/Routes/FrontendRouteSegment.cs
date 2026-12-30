using System;

namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>One segment of a frontend route's text: the part between two slashes.</summary>
public sealed class FrontendRouteSegment
{
    internal FrontendRouteSegment(FrontendRouteSegmentKind kind, string text)
    {
        Kind = kind;
        Text = text;
    }

    /// <summary>What the segment stands for.</summary>
    public FrontendRouteSegmentKind Kind { get; }

    /// <summary>The fixed text, or the name of a dynamic or catch-all segment without its colon and dots.</summary>
    public string Text { get; }

    /// <summary>The segment as a route writes it, without the slash: <c>sources</c>, <c>:id</c> or <c>:..rest</c>.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Kind switch
    {
        FrontendRouteSegmentKind.Dynamic => ":" + Text,
        FrontendRouteSegmentKind.CatchAll => ":.." + Text,
        _ => Text,
    };

    /// <summary>
    /// Whether two segments stand for the same part of an address: the same fixed text, or both
    /// one segment of any text (whatever their names), or both the rest.
    /// </summary>
    internal bool IsSamePlace(FrontendRouteSegment other)
        => Kind == other.Kind && (Kind != FrontendRouteSegmentKind.Fixed || string.Equals(Text, other.Text, StringComparison.Ordinal));
}
