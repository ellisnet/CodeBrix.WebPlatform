using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Pages;

namespace CodeBrix.WebPlatform.PageList.Tests.SampleBackend;

/// <summary>A base class, which cannot be made and is passed over.</summary>
public abstract class PagesBase : ISitePages
{
    /// <inheritdoc />
    public abstract IEnumerable<SitePage> ListPages();
}
