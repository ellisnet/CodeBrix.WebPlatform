using System.Collections.Generic;

namespace CodeBrix.WebPlatform.Core.Pages;

/// <summary>
/// THE PAGES OF THE SITE: the addresses the frontend build cannot know by itself. It knows every
/// route of the frontend applications, so it knows the page of a route without a dynamic segment
/// (<c>/about</c>); of a route with one (<c>/sources/:id</c>) it does not know which pages there
/// are, but the backend does, because it has the data. A backend whose build lists its pages in a
/// sitemap or prerenders them has ONE small class that implements this interface, beside the
/// data; nothing is registered anywhere, the build finds it.
/// </summary>
/// <remarks>
/// <para>WHERE IT IS USED. A release build of the frontend with <c>Sitemap</c> or <c>PreRender</c>
/// on makes the class of the built backend (built first when the build knows its project) with
/// its public constructor without parameters and calls <see cref="ListPages"/> once, in a process
/// of its own that has the backend's assemblies and runtime. The BACKEND IS NOT STARTED: there is
/// no dependency injection, no configuration and no request. Settings reach the class as
/// environment variables (<c>PlatformFrontendOptions.BackendEnvironmentVariables</c>). It reads
/// what is there without a running backend: data compiled into it, a file, a database it opens
/// itself. The current directory is the backend project's folder when
/// the build knows it, and <c>AppContext.BaseDirectory</c> is the built backend's folder. The
/// running backend does not use the class.</para>
/// <para>WHAT BECOMES OF THE ADDRESSES. Each one is matched with the frontend applications and
/// their routes. One that leads to a page of a route with a dynamic segment makes that page known.
/// One that leads to a route without gives nothing new except its
/// <see cref="SitePage.LastChanged"/>. Dropped, and counted in the build's output: an address
/// that is neither listed nor prerendered, because its route is left out or in a signed-in area.
/// Not used, and named in the build's output: an address that is written wrongly
/// (<see cref="SitePageAddress"/>), given twice, or no page's. So the class may return everything
/// it knows. To keep a page out of both the sitemap and
/// prerendering, do not return it.</para>
/// <para>The class may be <c>internal</c>, and may be in a library the backend references. When
/// there are several, all are asked, and their pages together are the list. A class that is
/// abstract or has type parameters is passed over. One that has no public constructor without
/// parameters, throws, or returns <c>null</c> stops the build.</para>
/// </remarks>
public interface ISitePages
{
    /// <summary>
    /// Lists the pages. The result may be made while it is read (<c>yield return</c>), so a long
    /// list never needs to be in memory. The order is the order in the sitemap; one that is the
    /// same for the same data keeps the built files the same.
    /// </summary>
    /// <returns>The pages; empty for none, never <c>null</c>.</returns>
    IEnumerable<SitePage> ListPages();
}
