using System;
using CodeBrix.WebPlatform.Core.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>One page of a frontend application that the build lists in the sitemap, prerenders, or both.</summary>
internal sealed class FrontendPage
{
    /// <summary>Creates the page.</summary>
    internal FrontendPage(FrontendApplication application, string address, bool isListed, bool isPreRendered, DateTimeOffset? lastChanged)
    {
        Application = application;
        Address = address;
        IsListed = isListed;
        IsPreRendered = isPreRendered;
        LastChanged = lastChanged;
    }

    /// <summary>The application the page belongs to.</summary>
    internal FrontendApplication Application { get; }

    /// <summary>The page's address from the site's root, written the one way (<c>SitePageAddress</c>): <c>/sales/orders/7</c>.</summary>
    internal string Address { get; }

    /// <summary>The address as the application's routes write it, without the application's name: <c>/orders/7</c>. What <c>PreRenderedPages.GetFile</c> wants.</summary>
    internal string AddressInApplication
        => Application.IsDefault ? Address : Address.Length == Application.BasePath.Length + 1 ? "/" : Address.Substring(Application.BasePath.Length + 1);

    /// <summary>Whether the page goes into the sitemap.</summary>
    internal bool IsListed { get; }

    /// <summary>Whether the page is to be prerendered.</summary>
    internal bool IsPreRendered { get; }

    /// <summary>When its content last changed, or <c>null</c> when the backend does not say.</summary>
    internal DateTimeOffset? LastChanged { get; }

    /// <summary>The same page with a date.</summary>
    internal FrontendPage WithLastChanged(DateTimeOffset? lastChanged) => new(Application, Address, IsListed, IsPreRendered, lastChanged);
}
