using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Settings;

/// <summary>What the settings of the C# options and of the project file come to.</summary>
public class SiteSettingsTests
{
    private const string Address = "https://app.mysite.com/";

    private static ProjectFileSettings ProjectFile(string robotsTxt = null, string sitemap = null, string baseUrl = null, string preRender = null)
        => new(new Dictionary<string, string>
        {
            ["WebPlatformRobotsTxt"] = robotsTxt, ["WebPlatformSitemap"] = sitemap, ["WebPlatformBaseUrl"] = baseUrl, ["WebPlatformPreRender"] = preRender,
        });

    /// <summary>The options of a site with one application, in the form without a list.</summary>
    private static PlatformFrontendOptions Single(bool? robotsTxt = null, bool? sitemap = null, string baseUrl = null, bool? preRender = null)
        => new() { FrontendDirectory = "frontend", RobotsTxt = robotsTxt, Sitemap = sitemap, BaseUrl = baseUrl, PreRender = preRender };

    /// <summary>The options of a site with applications listed: "", "sales", "admin" ... with a setting of their own each.</summary>
    private static PlatformFrontendOptions Listed(bool? whole, params bool?[] own)
    {
        var options = new PlatformFrontendOptions { Sitemap = whole, PreRender = whole, BaseUrl = Address };
        foreach (var (value, index) in own.Select((v, i) => (v, i)))
        {
            options.Applications.Add(new FrontendApplicationOptions { Name = index == 0 ? null : "app-" + index, FrontendDirectory = "frontend" + index, Sitemap = value, PreRender = value });
        }

        return options;
    }

    [Fact]
    public void everything_is_off_when_nothing_is_set()
    {
        //Act
        var options = Single();
        var settings = SiteSettings.Create(options, ProjectFileSettings.None);

        //Assert
        (options.RobotsTxt ?? options.Sitemap ?? options.PreRender).Should().BeNull();
        options.BaseUrl.Should().BeNull();
        (settings.RobotsTxt || settings.AnySitemap || settings.AnyPreRender || settings.HasSitemap(null) || settings.HasPreRender(null)).Should().BeFalse();
        settings.BaseUrl.Should().BeNull();
        settings.Problems.Should().BeEmpty();
        settings.Notes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, null, false, false)]
    [InlineData(null, "true", true, false)]
    [InlineData(null, "True", true, false)]
    [InlineData(null, " false ", false, false)]
    [InlineData(null, " ", false, false)]
    [InlineData(true, null, true, false)]
    [InlineData(false, null, false, false)]
    [InlineData(true, "true", true, false)]
    [InlineData(false, "false", false, false)]
    [InlineData(true, "false", true, true)]
    [InlineData(false, "true", false, true)]
    public void Create_takes_the_options_value_then_the_project_files_then_off_for_one_application(bool? option, string property, bool expected, bool differs)
    {
        //Act
        var settings = SiteSettings.Create(Single(option, option, Address, option), ProjectFile(property, property, null, property));

        //Assert
        settings.RobotsTxt.Should().Be(expected);
        settings.HasSitemap(null).Should().Be(expected);
        settings.AnySitemap.Should().Be(expected);
        settings.HasPreRender(null).Should().Be(expected);
        settings.AnyPreRender.Should().Be(expected);
        settings.Problems.Should().BeEmpty();
        settings.Notes.Count.Should().Be(differs ? 3 : 0, "one line for each value that differs");
        settings.Notes.Any(n => n.Contains('\n')).Should().BeFalse();
    }

    [Fact]
    public void Create_says_in_one_line_which_two_values_differ_and_which_is_used()
        => SiteSettings.Create(Single(robotsTxt: false), ProjectFile(robotsTxt: "TRUE")).Notes.Should().Equal(
            "Note: RobotsTxt is false in the C# options and WebPlatformRobotsTxt is true in the build program's project file; the C# value is used. Remove one of the two.");

    [Theory]
    [InlineData(null, "https://app.mysite.com", "https://app.mysite.com", 0)]
    [InlineData("https://app.mysite.com", null, "https://app.mysite.com", 0)]
    [InlineData("https://app.mysite.com", "HTTPS://app.mysite.com:443/", "https://app.mysite.com", 0)]
    [InlineData("https://app.mysite.com", "https://www.mysite.com", "https://app.mysite.com", 1)]
    [InlineData(" ", "https://www.mysite.com", "https://www.mysite.com", 0)]
    public void Create_takes_the_options_address_then_the_project_files_for_one_application(string option, string property, string expected, int notes)
    {
        //Act
        var settings = SiteSettings.Create(Single(baseUrl: option), ProjectFile(baseUrl: property));

        //Assert
        settings.BaseUrl.Origin.Should().Be(expected);
        settings.Problems.Should().BeEmpty();
        settings.Notes.Count.Should().Be(notes);
        settings.Notes.All(n => n.Contains("BaseUrl is 'https://app.mysite.com/' in the C# options and WebPlatformBaseUrl is 'https://www.mysite.com/'")).Should().BeTrue();
    }

    [Theory]
    [InlineData(null, null, "true", true, 0)]
    [InlineData(true, null, null, true, 0)]
    [InlineData(false, true, null, true, 0)]
    [InlineData(true, false, null, false, 0)]
    [InlineData(true, false, "false", false, 0)]
    [InlineData(null, false, "true", false, 2)]
    public void Create_treats_a_list_of_one_as_one_application_whose_own_value_comes_first(bool? whole, bool? own, string property, bool expected, int notes)
    {
        //Arrange
        var options = Listed(whole, own);

        //Act
        var settings = SiteSettings.Create(options, ProjectFile(sitemap: property, preRender: property));

        //Assert
        settings.HasSitemap(options.Applications[0]).Should().Be(expected);
        settings.HasPreRender(options.Applications[0]).Should().Be(expected);
        settings.AnySitemap.Should().Be(expected);
        settings.AnyPreRender.Should().Be(expected);
        settings.Notes.Count.Should().Be(notes);
    }

    [Theory]
    [InlineData(null, null, null, false, false)]
    [InlineData(null, null, true, false, true)]
    [InlineData(true, null, null, true, true)]
    [InlineData(true, false, null, false, true)]
    [InlineData(false, true, null, true, false)]
    [InlineData(true, false, false, false, false)]
    public void Create_takes_each_applications_own_value_then_the_whole_builds_then_off_for_several(bool? whole, bool? first, bool? second, bool firstExpected, bool secondExpected)
    {
        //Arrange
        var options = Listed(whole, first, second);

        //Act
        var settings = SiteSettings.Create(options, ProjectFileSettings.None);
        var plans = ApplicationPlan.Create(options, settings);

        //Assert
        plans.Select(p => p.Sitemap).Should().Equal(firstExpected, secondExpected);
        plans.Select(p => p.PreRender).Should().Equal(firstExpected, secondExpected);
        settings.AnySitemap.Should().Be(firstExpected || secondExpected);
        settings.AnyPreRender.Should().Be(firstExpected || secondExpected);
        settings.Problems.Should().BeEmpty();
    }

    [Fact]
    public void Create_ignores_the_project_files_values_for_several_applications_with_a_warning_for_each()
    {
        //Arrange
        var options = Listed(null, null, null);
        options.BaseUrl = null;

        //Act
        var settings = SiteSettings.Create(options, ProjectFile("true", "yes, please", "https://mysite.com/portal/", "false"));

        //Assert
        (settings.RobotsTxt || settings.AnySitemap || settings.AnyPreRender).Should().BeFalse();
        settings.BaseUrl.Should().BeNull();
        settings.Problems.Should().BeEmpty("a value that is ignored is not checked");
        settings.Notes.Should().Equal(
            "Warning: WebPlatformRobotsTxt (true) in the build program's project file is ignored, because the build has several frontend applications. Set it in the C# options: PlatformFrontendOptions.RobotsTxt.",
            "Warning: WebPlatformSitemap (yes, please) in the build program's project file is ignored, because the build has several frontend applications. Set it in the C# options: PlatformFrontendOptions.Sitemap, or FrontendApplicationOptions.Sitemap for one application.",
            "Warning: WebPlatformBaseUrl (https://mysite.com/portal/) in the build program's project file is ignored, because the build has several frontend applications. Set it in the C# options: PlatformFrontendOptions.BaseUrl.",
            "Warning: WebPlatformPreRender (false) in the build program's project file is ignored, because the build has several frontend applications. Set it in the C# options: PlatformFrontendOptions.PreRender, or FrontendApplicationOptions.PreRender for one application.");
    }

    [Fact]
    public void Create_warns_only_of_the_ignored_values_that_are_set_and_uses_the_options_for_several_applications()
    {
        //Arrange
        var options = Listed(true, null, false);

        //Act
        var settings = SiteSettings.Create(options, ProjectFile(baseUrl: "https://jo:secret@mysite.com/"));

        //Assert
        settings.BaseUrl.ToString().Should().Be(Address);
        settings.HasSitemap(options.Applications[0]).Should().BeTrue();
        settings.Notes.Single().Should().StartWith("Warning: WebPlatformBaseUrl in the build program's").And.NotContain("secret");
    }

    [Theory]
    [InlineData("WebPlatformRobotsTxt")]
    [InlineData("WebPlatformSitemap")]
    [InlineData("WebPlatformPreRender")]
    public void Create_finds_a_project_file_value_that_is_neither_true_nor_false_also_when_the_options_win(string property)
    {
        //Arrange
        var projectFile = new ProjectFileSettings(new Dictionary<string, string> { [property] = "yes" });

        foreach (var options in new[] { Single(), Single(true, true, Address, true) })
        {
            //Act
            var settings = SiteSettings.Create(options, projectFile);

            //Assert
            settings.Problems.Should().Equal($"{property} in the build program's project file is 'yes'; it must be true or false. Correct it, or remove it (off).");
            settings.Notes.Should().BeEmpty();
        }
    }

    [Fact]
    public void Create_checks_an_address_whichever_way_it_is_given_and_whether_or_not_it_is_needed()
    {
        //Act
        var option = SiteSettings.Create(Single(baseUrl: "https://mysite.com/portal/"), ProjectFileSettings.None);
        var property = SiteSettings.Create(Single(), ProjectFile(baseUrl: "mysite.com"));
        var both = SiteSettings.Create(Single(baseUrl: Address), ProjectFile(baseUrl: "mysite.com"));

        //Assert
        option.Problems.Single().Should().StartWith("PlatformFrontendOptions.BaseUrl is 'https://mysite.com/portal/', and must be the address of the site alone");
        property.Problems.Single().Should().StartWith("WebPlatformBaseUrl in the build program's project file is 'mysite.com', which is not a complete web address");
        both.Problems.Single().Should().StartWith("WebPlatformBaseUrl in the build program's project file is 'mysite.com'");
        both.Notes.Should().BeEmpty();
    }

    [Fact]
    public void Create_needs_an_address_for_a_sitemap_and_for_nothing_else()
    {
        //Arrange
        var several = Listed(null, false, true);
        several.BaseUrl = null;

        //Act
        var one = SiteSettings.Create(Single(sitemap: true), ProjectFileSettings.None);
        var oneOfSeveral = SiteSettings.Create(several, ProjectFile(baseUrl: Address));
        var others = SiteSettings.Create(Single(robotsTxt: true, preRender: true), ProjectFileSettings.None);
        var wrong = SiteSettings.Create(Single(sitemap: true, baseUrl: "mysite.com"), ProjectFileSettings.None);

        //Assert
        one.Problems.Should().Equal("The sitemap is on and the site's address is not given; a sitemap holds complete addresses. Set PlatformFrontendOptions.BaseUrl (or WebPlatformBaseUrl in the build program's project file) to it, for example https://www.example.com/");
        oneOfSeveral.Problems.Should().Equal("The sitemap is on and the site's address is not given; a sitemap holds complete addresses. Set PlatformFrontendOptions.BaseUrl to it, for example https://www.example.com/");
        others.Problems.Should().BeEmpty();
        wrong.Problems.Count.Should().Be(1, "a wrong address is not a missing one too");
    }
}
