namespace CodeBrix.WebPlatform.FrontendBuilder;

/// <summary>One reason why a page could not be prerendered (<see cref="FrontendSkippedPage"/>).</summary>
/// <param name="Code">A word for the kind of reason, such as <c>not_found</c>, <c>request_failed</c>
/// or <c>inline_style</c>: for counting and comparing.</param>
/// <param name="Text">The reason as a sentence for the developer.</param>
public sealed record FrontendSkipReason(string Code, string Text);
