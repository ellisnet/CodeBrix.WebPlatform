using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Settings;

public class SiteFeaturesTests
{
    private static PlatformFrontendOptions Options(bool? robotsTxt)
    {
        var options = new PlatformFrontendOptions { RobotsTxt = robotsTxt, BaseUrl = "https://app.mysite.com" };
        options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = "home", Sitemap = true });
        options.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = "sales", PreRender = true });
        options.Applications.Add(new FrontendApplicationOptions { Name = "admin", FrontendDirectory = "admin" });
        return options;
    }

    [Fact]
    public void a_release_build_has_what_the_settings_say_and_a_build_without_features_has_nothing()
    {
        //Arrange
        var options = Options(robotsTxt: true);
        var settings = SiteSettings.Create(options, ProjectFileSettings.None);
        var plans = ApplicationPlan.Create(options, settings);

        //Act
        var features = new SiteFeatures(settings);

        //Assert
        (features.RobotsTxt && features.AnySitemap && features.AnyPreRender).Should().BeTrue();
        features.BaseUrl.Origin.Should().Be("https://app.mysite.com");
        plans.Select(features.HasSitemap).Should().Equal(true, false, false);
        plans.Select(features.HasPreRender).Should().Equal(false, true, false);
        (SiteFeatures.None.RobotsTxt || SiteFeatures.None.AnySitemap || SiteFeatures.None.AnyPreRender).Should().BeFalse();
        SiteFeatures.None.BaseUrl.Should().BeNull();
        plans.Any(p => SiteFeatures.None.HasSitemap(p) || SiteFeatures.None.HasPreRender(p) || SiteFeatures.None.NeedingRouteTable(p).Count > 0).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "Sitemap", "PreRender", "")]
    [InlineData(true, "RobotsTxt Sitemap", "RobotsTxt PreRender", "RobotsTxt")]
    public void NeedingRouteTable_names_the_settings_that_are_on_and_robots_txt_for_every_application(bool? robotsTxt, params string[] expected)
    {
        //Arrange
        var options = Options(robotsTxt);
        var settings = SiteSettings.Create(options, ProjectFileSettings.None);

        //Act
        var names = ApplicationPlan.Create(options, settings).Select(p => string.Join(" ", new SiteFeatures(settings).NeedingRouteTable(p)));

        //Assert
        names.Should().Equal(expected);
    }
}
