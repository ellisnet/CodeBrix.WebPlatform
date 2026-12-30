namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>
/// One route as the frontend declares it, before the areas it is in are taken into account:
/// what a <see cref="FrontendRouteTable"/> is made from.
/// </summary>
public sealed class FrontendRouteDeclaration
{
    /// <summary>
    /// The route's text, relative to its application: <c>/</c>, <c>/sources/:id</c>,
    /// <c>/docs/:..rest</c>; without query and hash. Required.
    /// </summary>
    public string Text { get; init; }

    /// <summary>
    /// How the frontend's source names the route (<c>Route::Source</c>), for messages; for a
    /// redirect, the variant it stands on. <c>null</c> when it is not known.
    /// </summary>
    public string Name { get; init; }

    /// <summary>The route's own <c>#[sitemap(..)]</c> marking.</summary>
    public FrontendRouteMarking Marking { get; init; }

    /// <summary>Whether the route has the marking <c>#[pre_render(off)]</c>.</summary>
    public bool PreRenderOff { get; init; }

    /// <summary>
    /// Whether the address is a redirect to another route: it is no page (never listed, never
    /// prerendered), but the application answers it.
    /// </summary>
    public bool IsRedirect { get; init; }
}
