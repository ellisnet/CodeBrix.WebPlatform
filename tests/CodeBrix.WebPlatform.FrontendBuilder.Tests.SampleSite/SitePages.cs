using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Pages;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite;

/// <summary>The pages of the articles, and one of an article that is no longer there.</summary>
public sealed class SitePages : ISitePages
{
    /// <inheritdoc />
    public IEnumerable<SitePage> ListPages()
        => Article.All.Select(a => a.Id).Append("lost").Select(id => new SitePage("/articles/" + Uri.EscapeDataString(id)));
}
