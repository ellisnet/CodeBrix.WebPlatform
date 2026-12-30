namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>What a segment of a frontend route stands for.</summary>
public enum FrontendRouteSegmentKind
{
    /// <summary>Text that stands in the address as it is written (<c>/sources</c>).</summary>
    Fixed,

    /// <summary>One segment of any text (<c>/:id</c>).</summary>
    Dynamic,

    /// <summary>Every segment that is left, or none (<c>/:..rest</c>); always the last one.</summary>
    CatchAll,
}
