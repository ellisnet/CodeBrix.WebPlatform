using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests;

/// <summary>
/// When a build reads and records route tables, and what a build of one application keeps of the
/// others'. That a real release build reads the table the compiler wrote is proved by
/// <see cref="PlatformFrontendDxBuildTests"/>.
/// </summary>
public class PlatformFrontendRouteTableTests
{
    private static FrontendRouteTable Table(string route) => new(new[] { new FrontendRouteDeclaration { Text = route } });

    private static (PlatformFrontend Frontend, IReadOnlyList<ApplicationPlan> Plans) Create(TempFolder folder, TextWriter output = null)
    {
        var options = new PlatformFrontendOptions { BackendAssemblyPath = folder.Combine("backend.dll"), Output = output ?? TextWriter.Null };
        foreach (var name in new[] { null, "sales", "admin" })
        {
            options.Applications.Add(new FrontendApplicationOptions { Name = name, FrontendDirectory = folder.Combine(name ?? "home") });
        }

        return (new PlatformFrontend(options), ApplicationPlan.Create(options));
    }

    [Fact]
    public void NeedsRouteTable_is_never_so_when_no_feature_asks_for_one()
    {
        //Arrange
        using var folder = new TempFolder();
        var (frontend, plans) = Create(folder);

        //Assert
        plans.Any(p => frontend.NeedsRouteTable(p, FrontendConfiguration.Release) || frontend.NeedsRouteTable(p, FrontendConfiguration.Debug)).Should().BeFalse();
    }

    [Fact]
    public void NeedsRouteTable_is_so_for_a_release_build_of_an_application_with_such_a_feature_only()
    {
        //Arrange
        using var folder = new TempFolder();
        var (frontend, plans) = Create(folder);
        frontend.RouteTableFeatures = plan => plan.Application.Name == "sales";

        //Assert
        plans.Where(p => frontend.NeedsRouteTable(p, FrontendConfiguration.Release)).Select(p => p.Application.Name).Should().Equal("sales");
        plans.Any(p => frontend.NeedsRouteTable(p, FrontendConfiguration.Debug)).Should().BeFalse();
    }

    [Fact]
    public void KeepRecordedRouteTables_keeps_the_others_tables_and_never_the_built_applications_old_one()
    {
        //Arrange
        using var folder = new TempFolder();
        var output = new StringWriter();
        var (frontend, plans) = Create(folder, output);
        frontend.RouteTableFeatures = _ => true;
        FrontendManifestWriter.Write(folder.Combine("built"), new FrontendApplicationSet(frontend.Applications, new Dictionary<string, FrontendRouteTable>
        {
            ["app"] = Table("/home"), ["sales"] = Table("/old-orders"),
        }));
        var tables = new Dictionary<string, FrontendRouteTable> { ["sales"] = Table("/orders") };

        //Act
        frontend.KeepRecordedRouteTables(tables, plans.Single(p => p.Application.Name == "sales"), FrontendConfiguration.Release, folder.Combine("built"));

        //Assert
        tables.Keys.Should().BeEquivalentTo(new[] { "app", "sales" });
        tables["app"].Routes.Single().Text.Should().Be("/home");
        tables["sales"].Routes.Single().Text.Should().Be("/orders");
        output.ToString().Should().Contain("No route table is recorded for the frontend application 'admin'").And.NotContain("root application");
    }

    [Fact]
    public void KeepRecordedRouteTables_keeps_nothing_of_an_application_no_feature_needs_one_for_and_nothing_in_a_debug_build()
    {
        //Arrange
        using var folder = new TempFolder();
        var output = new StringWriter();
        var (frontend, plans) = Create(folder, output);
        frontend.RouteTableFeatures = plan => plan.Application.Name == "admin";
        FrontendManifestWriter.Write(folder.Combine("built"), new FrontendApplicationSet(frontend.Applications, new Dictionary<string, FrontendRouteTable>
        {
            ["app"] = Table("/home"), ["admin"] = Table("/users"),
        }));
        var release = new Dictionary<string, FrontendRouteTable>();
        var debug = new Dictionary<string, FrontendRouteTable>();

        //Act
        frontend.KeepRecordedRouteTables(release, plans[1], FrontendConfiguration.Release, folder.Combine("built"));
        frontend.KeepRecordedRouteTables(debug, plans[1], FrontendConfiguration.Debug, folder.Combine("built"));

        //Assert
        release.Keys.Should().Equal("admin");
        debug.Should().BeEmpty();
        output.ToString().Should().BeEmpty();
    }
}
