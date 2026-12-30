using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Applications;

public class FrontendManifestWriterTests
{
    [Fact]
    public void Create_writes_who_wrote_it_the_format_and_one_table_per_application()
    {
        //Arrange
        var applications = FrontendApplicationSet.FromNames(new[] { null, "sales" });

        //Act
        var text = FrontendManifestWriter.Create(applications);

        //Assert
        text.Should().StartWith("# Written by CodeBrix.WebPlatform.FrontendBuilder");
        text.Should().Contain("never edit it and do not commit it");
        text.Should().Contain("written-by = \"CodeBrix.WebPlatform.FrontendBuilder\"\nformat = 1\n");
        text.Should().Contain("\n[[application]]\nname = \"app\"\ndefault = true\nfolder = \"\"\n");
        text.Should().Contain("\n[[application]]\nname = \"sales\"\ndefault = false\nfolder = \"sales\"\n");
        text.Should().NotContain("\r");
    }

    [Fact]
    public void Create_without_route_tables_writes_exactly_the_applications()
        => FrontendManifestWriter.Create(FrontendApplicationSet.FromNames(new[] { null, "sales" })).Should().Be(
            "# Written by CodeBrix.WebPlatform.FrontendBuilder when the frontend is built: the frontend\n"
            + "# applications in this folder, for the backend that serves them.\n"
            + "# Build output: never edit it and do not commit it; every build writes it anew.\n"
            + "written-by = \"CodeBrix.WebPlatform.FrontendBuilder\"\nformat = 1\n"
            + "\n[[application]]\nname = \"app\"\ndefault = true\nfolder = \"\"\n"
            + "\n[[application]]\nname = \"sales\"\ndefault = false\nfolder = \"sales\"\n");

    [Fact]
    public void Create_writes_the_route_table_of_an_application_that_has_one_below_it()
    {
        //Arrange
        var table = new FrontendRouteTable(
            new FrontendRouteDeclaration[]
            {
                new() { Text = "/app/help", Name = "Route::Help", Marking = FrontendRouteMarking.Include },
                new() { Text = "/app", Name = "Route::App" },
                new() { Text = "/sign-in", Marking = FrontendRouteMarking.LeaveOut, PreRenderOff = true },
                new() { Text = "/old", Name = "Route::App", IsRedirect = true },
                new() { Text = "/a\"b\\", Name = "Route::Quoted", Marking = FrontendRouteMarking.Disallow },
            },
            new[] { "/app" },
            new[] { "/sign-in", "/app/help" });
        var applications = new FrontendApplicationSet(FrontendApplicationSet.FromNames(new[] { null, "sales" }), new Dictionary<string, FrontendRouteTable> { ["app"] = table });

        //Act
        var text = FrontendManifestWriter.Create(applications);

        //Assert
        text.Should().EndWith("\n[[application]]\nname = \"app\"\ndefault = true\nfolder = \"\"\n"
            + "signed-in-areas = [\"/app\"]\npre-render-off-areas = [\"/sign-in\", \"/app/help\"]\n"
            + "\n[[application.route]]\ntext = \"/app/help\"\nname = \"Route::Help\"\nsitemap = \"include\"\n"
            + "\n[[application.route]]\ntext = \"/app\"\nname = \"Route::App\"\n"
            + "\n[[application.route]]\ntext = \"/sign-in\"\nsitemap = \"leave_out\"\npre-render-off = true\n"
            + "\n[[application.route]]\ntext = \"/old\"\nname = \"Route::App\"\nredirect = true\n"
            + "\n[[application.route]]\ntext = \"/a\\\"b\\\\\"\nname = \"Route::Quoted\"\nsitemap = \"disallow\"\n"
            + "\n[[application]]\nname = \"sales\"\ndefault = false\nfolder = \"sales\"\n");
    }

    [Fact]
    public void Write_puts_the_file_in_the_web_root_and_replaces_an_older_one()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("wwwroot/codebrix-frontends.toml", "old");

        //Act
        var path = FrontendManifestWriter.Write(folder.Combine("wwwroot"), FrontendApplicationSet.SingleDefault);

        //Assert
        path.Should().Be(folder.Combine("wwwroot/codebrix-frontends.toml"));
        path.Should().Be(FrontendManifestWriter.GetPath(folder.Combine("wwwroot")));
        File.ReadAllText(path).Should().Be(FrontendManifestWriter.Create(FrontendApplicationSet.SingleDefault));
    }

    [Fact]
    public void Write_creates_a_missing_web_root()
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var path = FrontendManifestWriter.Write(folder.Combine("not/there/yet"), FrontendApplicationSet.SingleDefault);

        //Assert
        File.Exists(path).Should().BeTrue();
    }

    [Fact]
    public void the_writer_refuses_missing_arguments()
    {
        //Act
        Action noSet = () => FrontendManifestWriter.Create(null);
        Action noRoot = () => FrontendManifestWriter.Write(" ", FrontendApplicationSet.SingleDefault);

        //Assert
        noSet.Should().Throw<ArgumentNullException>();
        noRoot.Should().Throw<ArgumentException>();
    }
}
