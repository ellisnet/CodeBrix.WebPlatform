using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.Backend.Tests.Helpers;

/// <summary>Applications with route tables, as a frontend build with prerendering on records them.</summary>
public static class SampleRoutes
{
    /// <summary>
    /// A default application and "sales", both with a route table that ends in a "page not
    /// found" route, "admin" without a table, and "help", whose table has no such route.
    /// </summary>
    public static FrontendApplicationSet Applications { get; } = new(
        FrontendApplicationSet.FromNames(new[] { null, "sales", "admin", "help" }),
        new Dictionary<string, FrontendRouteTable>
        {
            ["app"] = new(
                new FrontendRouteDeclaration[]
                {
                    new() { Text = "/" },
                    new() { Text = "/old/:id", IsRedirect = true },
                    new() { Text = "/features" },
                    new() { Text = "/sources/:id" },
                    new() { Text = "/caf\u00e9/:name" },
                    new() { Text = "/lab" },
                    new() { Text = "/app/clients" },
                    new() { Text = "/docs/:..path" },
                    new() { Text = "/status" },
                    new() { Text = "/:..segments" },
                },
                new[] { "/app" },
                new[] { "/lab" }),
            ["sales"] = Table("/", "/orders/:id", "/status", "/:..segments"),
            ["help"] = Table("/", "/topics/:id"),
        });

    /// <summary>The default application of <see cref="Applications"/>.</summary>
    public static FrontendApplication Root => Applications.Default;

    /// <summary>The application "sales".</summary>
    public static FrontendApplication Sales => Applications.Find("sales");

    private static FrontendRouteTable Table(params string[] routes)
        => new(routes.Select(r => new FrontendRouteDeclaration { Text = r }));
}
