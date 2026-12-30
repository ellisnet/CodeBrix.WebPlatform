using System;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using Microsoft.AspNetCore.Http;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// What the route table of a frontend application says about the addresses its fallback answers:
/// whether an address is one of its pages', and where the page's prerendered document would be.
/// Made only for an application whose route table is recorded in the frontend manifest. The
/// answer depends on the address alone: nothing else of a request is looked at, so every visitor
/// gets the same one.
/// </summary>
internal sealed class ApplicationPages
{
    private readonly FrontendApplication _application;
    private readonly FrontendRouteTable _routeTable;
    private readonly bool _catchAllIsNotFound;

    /// <summary>The pages of an application.</summary>
    /// <param name="application">The application.</param>
    /// <param name="routeTable">Its route table.</param>
    /// <param name="catchAllIsNotFound"><see cref="PlatformBackendOptions.TreatCatchAllRouteAsNotFound"/>.</param>
    public ApplicationPages(FrontendApplication application, FrontendRouteTable routeTable, bool catchAllIsNotFound)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
        _routeTable = routeTable ?? throw new ArgumentNullException(nameof(routeTable));
        _catchAllIsNotFound = catchAllIsNotFound;
    }

    /// <summary>Looks an address up.</summary>
    /// <param name="path">The request's path, as the server decoded it.</param>
    /// <returns>Whether the address is a page's; and the file its document would be, relative to
    /// the built frontend, or <c>null</c> when the page has none in any case. Whether the file
    /// is there is not looked at.</returns>
    public (bool IsPage, string Document) Find(PathString path)
    {
        var address = AddressInApplication(path.Value);
        var match = address == null ? null : _routeTable.Match(address);
        if (match == null || (_catchAllIsNotFound && match.Route.TakesEveryAddress))
        {
            return (false, null);
        }

        return (true, match.IsPreRendered ? PreRenderedPages.GetFile(_application, address) : null);
    }

    /// <summary>
    /// The address as the application's routes write it, percent-encoded again. <c>null</c> when
    /// the application's name is not in its own (lowercase) letters: ASP.NET Core's routing finds
    /// the application all the same, but the router in the browser does not take such an address
    /// for one of the application's and shows no page of it.
    /// </summary>
    private string AddressInApplication(string path)
    {
        var address = path ?? string.Empty;
        if (!_application.IsDefault)
        {
            var start = "/" + _application.BasePath;
            if (!address.StartsWith(start, StringComparison.Ordinal))
            {
                return null;
            }

            address = address.Substring(start.Length);
        }

        //Every character that could mean something in an address is encoded, a percent sign too: the server has
        //decoded the path once, so whatever is left in it is text.
        return address.Length == 0 ? "/" : string.Join('/', address.Split('/').Select(Uri.EscapeDataString));
    }
}
