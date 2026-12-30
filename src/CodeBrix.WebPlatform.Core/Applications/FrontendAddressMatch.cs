using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.Core.Applications;

/// <summary>
/// The frontend application an address of the site belongs to, and the route it leads to there
/// (<see cref="FrontendApplicationSet.Match(string)"/>).
/// </summary>
public sealed class FrontendAddressMatch
{
    internal FrontendAddressMatch(FrontendApplication application, string addressInApplication, FrontendRouteTable routeTable)
    {
        Application = application;
        AddressInApplication = addressInApplication;
        RouteTable = routeTable;
        Route = routeTable?.Match(addressInApplication);
    }

    /// <summary>The application that is served at the address.</summary>
    public FrontendApplication Application { get; }

    /// <summary>
    /// The address as the application's own routes write it: without the name the application is
    /// served below (<c>/orders/7</c> for <c>/sales/orders/7</c>), otherwise as it was given.
    /// </summary>
    public string AddressInApplication { get; }

    /// <summary>The application's route table, or <c>null</c> when none is recorded for it.</summary>
    public FrontendRouteTable RouteTable { get; }

    /// <summary>
    /// The route the address leads to. <c>null</c> when the application has no such route - and
    /// when no route table is recorded for it, so that nothing is known
    /// (<see cref="RouteTable"/> tells the two apart).
    /// </summary>
    public FrontendRouteMatch Route { get; }
}
