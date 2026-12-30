using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SiteFiles;

/// <summary>The names of the site's files, and whose a file is.</summary>
public class SiteFileNamesTests
{
    private static readonly FrontendApplicationSet Applications = FrontendApplicationSet.FromNames(new[] { null, "sales", "sales-2" });

    [Fact]
    public void OfApplication_passes_over_a_number_that_gives_another_applications_name()
    {
        //Assert
        SiteFileNames.OfApplication(Applications[0], Applications).Take(3).Should().Equal("sitemap-app.xml", "sitemap-app-2.xml", "sitemap-app-3.xml");
        SiteFileNames.OfApplication(Applications[1], Applications).Take(3).Should().Equal("sitemap-sales.xml", "sitemap-sales-3.xml", "sitemap-sales-4.xml");
        SiteFileNames.OfApplication(Applications[2], Applications).Take(2).Should().Equal("sitemap-sales-2.xml", "sitemap-sales-2-2.xml");
    }

    [Theory]
    [InlineData("sitemap-sales.xml", 0, 1, 0)]
    [InlineData("sitemap-sales-3.xml", 0, 3, 0)]
    [InlineData("sitemap-sales-2.xml", 0, 0, 1)]
    [InlineData("sitemap-sales-2-12.xml", 0, 0, 12)]
    [InlineData("sitemap-app-10.xml", 10, 0, 0)]
    [InlineData("sitemap-app-1.xml", 0, 0, 0)]
    [InlineData("sitemap-app-02.xml", 0, 0, 0)]
    [InlineData("sitemap-app-.xml", 0, 0, 0)]
    [InlineData("sitemap-sales-east.xml", 0, 0, 0)]
    [InlineData("sitemap.xml", 0, 0, 0)]
    public void PartOf_finds_the_one_application_a_file_belongs_to(string file, int app, int sales, int sales2)
        => Applications.Select(a => SiteFileNames.PartOf(file, a, Applications)).Should().Equal(app, sales, sales2);

    [Fact]
    public void IsMarked_tells_the_builds_own_files_by_their_first_lines()
    {
        //Arrange
        using var folder = new TempFolder();

        //Assert
        SiteFileNames.IsMarked(folder.Write("robots.txt", "# " + SiteFileNames.Mark + "\nUser-agent: *\n")).Should().BeTrue();
        SiteFileNames.IsMarked(folder.Write("own.txt", "User-agent: *\nDisallow:\n")).Should().BeFalse();
        SiteFileNames.IsMarked(folder.Write("empty.txt", string.Empty)).Should().BeFalse();
    }
}
