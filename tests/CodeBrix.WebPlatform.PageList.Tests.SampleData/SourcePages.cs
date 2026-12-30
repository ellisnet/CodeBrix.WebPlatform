using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Pages;

namespace CodeBrix.WebPlatform.PageList.Tests.SampleData;

/// <summary>The pages of the sources: a class of a library, and not a public one.</summary>
internal sealed class SourcePages : ISitePages
{
    IEnumerable<SitePage> ISitePages.ListPages() => SampleSources.Ids.Select(id => new SitePage("/sources/" + id));
}
