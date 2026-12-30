using System;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>One page as the backend's class returned it, not yet looked at.</summary>
/// <param name="Address">The address as it was given; <c>null</c> for a <c>null</c> in the list.</param>
/// <param name="LastChanged">The date, or <c>null</c>.</param>
internal readonly record struct ReturnedPage(string Address, DateTimeOffset? LastChanged = null);
