using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Routes;

public class RecordedRouteTablesTests
{
    /// <summary>A table with everything a manifest can say about one.</summary>
    internal static FrontendRouteTable Everything { get; } = new(
        new FrontendRouteDeclaration[]
        {
            new() { Text = "/", Name = "Route::Home" },
            new() { Text = "/old/:id", Name = "Route::Home", IsRedirect = true },
            new() { Text = "/app/help", Name = "Route::Help", Marking = FrontendRouteMarking.Include },
            new() { Text = "/app", Name = "Route::App" },
            new() { Text = "/sign-in", Marking = FrontendRouteMarking.LeaveOut, PreRenderOff = true },
            new() { Text = "/say \"hi\\\"/\u00e9\u0001", Name = "Route::Quoted", Marking = FrontendRouteMarking.Disallow },
            new() { Text = "/lab/:one", Name = "Route::Lab" },
            new() { Text = "/teams/:team", Name = "Route::Team" },
            new() { Text = "/:..rest", Name = "Route::NotFound" },
        },
        new[] { "/app", "/teams/:team" },
        new[] { "/lab" });

    [Fact]
    public void Read_gives_back_what_the_manifest_writer_wrote()
    {
        //Arrange
        using var folder = new TempFolder();
        var applications = new FrontendApplicationSet(FrontendApplicationSet.FromNames(new[] { null, "sales", "admin" }), new Dictionary<string, FrontendRouteTable> { ["app"] = Everything, ["admin"] = Everything });
        var path = FrontendManifestWriter.Write(folder.Combine("frontend-built"), applications);

        //Act
        var tables = RecordedRouteTables.Read(path);

        //Assert
        tables.Keys.Should().Equal("app", "admin");
        FrontendManifestWriter.Create(new FrontendApplicationSet(applications, tables)).Should().Be(File.ReadAllText(path));
    }

    [Fact]
    public void Read_gives_nothing_for_a_missing_file_and_one_without_route_tables()
    {
        //Arrange
        using var folder = new TempFolder();
        var path = FrontendManifestWriter.Write(folder.Combine("frontend-built"), FrontendApplicationSet.SingleDefault);

        //Assert
        RecordedRouteTables.Read(folder.Combine("none.toml")).Should().BeEmpty();
        RecordedRouteTables.Read(path).Should().BeEmpty();
    }

    [Theory]
    [InlineData("not toml at all [")]
    [InlineData("format = 2\n[[application]]\nname = \"app\"\n[[application.route]]\ntext = \"/\"\n")]
    [InlineData("format = 1\napplication = 3\n")]
    [InlineData("format = 1\n[[application]]\nname = \"app\"\nroute = 3\n")]
    [InlineData("format = 1\n[[application]]\nname = \"app\"\n[[application.route]]\ntext = 3\n")]
    [InlineData("format = 1\n[[application]]\nname = \"app\"\nsigned-in-areas = [\"/nowhere\"]\n[[application.route]]\ntext = \"/\"\n")]
    public void Read_keeps_nothing_it_cannot_read(string manifest)
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("manifest.toml", manifest);

        //Assert
        RecordedRouteTables.Read(folder.Combine("manifest.toml")).Should().BeEmpty();
    }
}
