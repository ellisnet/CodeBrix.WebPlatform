namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>What became of one page.</summary>
internal enum PageOutcomeKind
{
    /// <summary>Its document has been written.</summary>
    PreRendered,

    /// <summary>The page is not one to publish; the build goes on without it.</summary>
    Skipped,

    /// <summary>No page of the application can be drawn.</summary>
    Failed,
}
