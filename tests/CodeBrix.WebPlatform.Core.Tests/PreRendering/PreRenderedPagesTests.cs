using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.PreRendering;

public class PreRenderedPagesTests
{
    private static readonly FrontendApplication Sales = FrontendApplication.Named("sales");

    [Fact]
    public void GetFolder_is_inside_the_applications_own_folder()
    {
        //Act
        var root = PreRenderedPages.GetFolder(FrontendApplication.Default);
        var named = PreRenderedPages.GetFolder(Sales);

        //Assert
        root.Should().Be("_codebrix-prerendered");
        named.Should().Be("sales/_codebrix-prerendered");
    }

    [Fact]
    public void the_folder_name_can_be_no_applications_name()
        => FrontendApplication.DescribeNameProblem(PreRenderedPages.FolderName).Should().NotBeNull();

    // The exact names are a contract between the build and a backend of the same release: these texts change only with it.
    [Theory]
    [InlineData("/", "8a5edab282632443219e051e4ade2d1d")]
    [InlineData("/sources/7", "86518aeed9e3a4be17c40161d130c9cf")]
    public void GetFile_names_a_document_by_the_hash_of_its_address(string address, string name)
        => PreRenderedPages.GetFile(Sales, address).Should().Be("sales/_codebrix-prerendered/" + name + ".html");

    [Theory]
    [InlineData("/")]
    [InlineData("/Con")]
    [InlineData("/aux/nul.")]
    [InlineData("/index")]
    [InlineData("/assets/generated")]
    [InlineData("/a:b/c*d/%3Cx%3E/%22")]
    [InlineData("/back%5Cslash")]
    [InlineData("/100%25")]
    [InlineData("/%E2%82%AC/caf%C3%A9")]
    public void GetFile_gives_every_address_a_name_any_file_system_takes(string address)
        => Regex.IsMatch(PreRenderedPages.GetFile(FrontendApplication.Default, address), "^_codebrix-prerendered/[0-9a-f]{32}\\.html$").Should().BeTrue();

    [Fact]
    public void GetFile_of_a_very_long_address_is_as_short_as_any_other()
    {
        //Arrange
        var address = "/" + new string('a', 5000) + "/" + new string('b', 5000);

        //Act
        var file = PreRenderedPages.GetFile(FrontendApplication.Default, address);

        //Assert
        file.Length.Should().Be(PreRenderedPages.GetFile(FrontendApplication.Default, "/").Length);
    }

    [Theory]
    [InlineData("/sources/7", "/sources/7/")]
    [InlineData("/sources/7", "/sources/7?tab=notes")]
    [InlineData("/sources/7", "/sources/7#line-3")]
    [InlineData("/sources/7", "/%73ources/7")]
    [InlineData("/caf\u00e9", "/caf%C3%A9")]
    [InlineData("/caf%c3%a9", "/caf%C3%A9")]
    [InlineData("/", "/?from=mail")]
    public void GetFile_is_the_same_for_every_way_of_writing_an_address(string first, string second)
        => PreRenderedPages.GetFile(Sales, second).Should().Be(PreRenderedPages.GetFile(Sales, first));

    [Fact]
    public void GetFile_is_different_for_different_addresses_whatever_a_file_system_makes_of_their_letters()
    {
        //Arrange
        var addresses = new[]
        {
            "/", "/sources", "/Sources", "/sources/7", "/sources7", "/sources%5C7", "/sources/7%20", "/sources/7%3F", "/caf%C3%A9", "/cafe%CC%81", "/50%25", "/50",
        };

        //Act
        var files = addresses.Select(a => PreRenderedPages.GetFile(Sales, a)).ToList();

        //Assert
        files.Should().NotContainNulls();
        files.Distinct(StringComparer.OrdinalIgnoreCase).Should().HaveCount(addresses.Length);
    }

    [Theory]
    [InlineData(null, "does not start with '/'")]
    [InlineData("", "does not start with '/'")]
    [InlineData("sources", "does not start with '/'")]
    [InlineData("//", "an empty segment")]
    [InlineData("/sources//7", "an empty segment")]
    [InlineData("/sources//", "an empty segment")]
    [InlineData("/sources/../7", "a '.' or '..' segment")]
    [InlineData("/%2e%2E/7", "a '.' or '..' segment")]
    [InlineData("/a%2Fb", "%2F")]
    [InlineData("/a%252Fb", "%2F")]
    [InlineData("/a%FFb", "%2F")]
    [InlineData("/sources/v1.2", "has a dot")]
    [InlineData("/sources/v1%2E2", "has a dot")]
    [InlineData("/.hidden", "has a dot")]
    [InlineData("/sources/v1.2/", "has a dot")]
    public void DescribeAddressProblem_says_why_an_address_has_no_document_and_GetFile_gives_none(string address, string expected)
    {
        //Act
        var problem = PreRenderedPages.DescribeAddressProblem(address);
        var file = PreRenderedPages.GetFile(Sales, address);

        //Assert
        problem.Should().StartWith($"The page '{address}' cannot be prerendered: ").And.Contain(expected);
        file.Should().BeNull();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/v1.2/notes")]
    [InlineData("/and-so-on...")]
    [InlineData("/100%25")]
    [InlineData("/%25zz")]
    public void DescribeAddressProblem_is_null_for_an_address_that_can_have_a_document(string address)
    {
        //Act
        var problem = PreRenderedPages.DescribeAddressProblem(address);
        var file = PreRenderedPages.GetFile(Sales, address);

        //Assert
        problem.Should().BeNull();
        file.Should().NotBeNull();
    }

    [Fact]
    public void GetFile_takes_the_address_a_match_gives()
    {
        //Arrange
        var table = new FrontendRouteTable(new FrontendRouteDeclaration[] { new() { Text = "/" }, new() { Text = "/orders/:id" } });
        var set = new FrontendApplicationSet(FrontendApplicationSet.FromNames(new[] { null, "sales" }), new Dictionary<string, FrontendRouteTable> { ["sales"] = table });

        //Act
        var match = set.Match("/sales/orders/7/");

        //Assert
        PreRenderedPages.GetFile(match.Application, match.AddressInApplication).Should().Be(PreRenderedPages.GetFile(Sales, "/orders/7"));
    }

    [Theory]
    [InlineData("_codebrix-prerendered", true)]
    [InlineData("/_codebrix-prerendered/", true)]
    [InlineData("/_codebrix-prerendered/a.html", true)]
    [InlineData("sales/_codebrix-prerendered/a.html", true)]
    [InlineData("\\sales\\_codebrix-prerendered\\a.html", true)]
    [InlineData("/_CodeBrix-PreRendered/a.html", true)]
    [InlineData("/_codebrix-prerendered./a.html", true)]
    [InlineData("/_codebrix-prerendered. ::$INDEX_ALLOCATION/a.html", true)]
    [InlineData("//sales/./_codebrix-prerendered/a.html.br", true)]
    [InlineData("/codebrix-prerendered/a.html", false)]
    [InlineData("/_codebrix-prerendered-notes/a.html", false)]
    [InlineData("/index.html", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsInFolder_knows_every_spelling_of_the_folder(string path, bool expected)
        => PreRenderedPages.IsInFolder(path).Should().Be(expected);

    [Fact]
    public void Remove_takes_away_one_applications_pages_and_nothing_else()
    {
        //Arrange
        var built = Directory.CreateTempSubdirectory("cbwp-core-").FullName;
        try
        {
            foreach (var file in new[] { "index.html", "sales/index.html", PreRenderedPages.GetFile(FrontendApplication.Default, "/"), PreRenderedPages.GetFile(Sales, "/"), PreRenderedPages.GetFile(Sales, "/") + ".br" })
            {
                var path = Path.Combine(built, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "x");
            }

            //Act
            var removed = PreRenderedPages.Remove(built, Sales);
            var again = PreRenderedPages.Remove(built, Sales);

            //Assert
            removed.Should().BeTrue();
            again.Should().BeFalse();
            Directory.EnumerateFiles(built, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(built, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal)
                .Should().Equal(PreRenderedPages.GetFile(FrontendApplication.Default, "/"), "index.html", "sales/index.html");
        }
        finally
        {
            Directory.Delete(built, recursive: true);
        }
    }

    [Fact]
    public void Remove_of_a_built_frontend_that_does_not_exist_does_nothing()
        => PreRenderedPages.Remove(Path.Combine(Path.GetTempPath(), "cbwp-" + Guid.NewGuid().ToString("N")), Sales).Should().BeFalse();

    [Fact]
    public void ReadList_gives_the_addresses_of_one_applications_list()
    {
        //Arrange
        var built = Directory.CreateTempSubdirectory("cbwp-core-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(built, PreRenderedPages.GetFolder(Sales)));
            File.WriteAllText(Path.Combine(built, PreRenderedPages.GetListFile(Sales)), "/sales\n/sales/orders/caf%C3%A9\n");

            //Act
            var sales = PreRenderedPages.ReadList(built, Sales);
            var root = PreRenderedPages.ReadList(built, FrontendApplication.Default);

            //Assert
            sales.Should().Equal("/sales", "/sales/orders/caf%C3%A9");
            root.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(built, recursive: true);
        }
    }

    [Fact]
    public void the_list_is_in_the_folder_that_is_never_served_under_a_name_no_document_has()
    {
        //Act
        var root = PreRenderedPages.GetListFile(FrontendApplication.Default);
        var named = PreRenderedPages.GetListFile(Sales);

        //Assert
        root.Should().Be("_codebrix-prerendered/pages.txt");
        named.Should().Be("sales/_codebrix-prerendered/pages.txt");
        PreRenderedPages.IsInFolder(named).Should().BeTrue();
        root.Should().NotEndWith(PreRenderedPages.FileExtension);
    }
}
