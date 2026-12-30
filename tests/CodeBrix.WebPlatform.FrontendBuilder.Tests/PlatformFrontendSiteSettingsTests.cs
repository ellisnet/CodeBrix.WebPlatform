using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests;

/// <summary>
/// What a build does with the settings for robots.txt, the sitemap, the site's address and
/// prerendered pages: what it says, when it stops, and that a debug build acts on none. What the
/// settings come to is in <see cref="Settings.SiteSettingsTests"/>. No dx is beside the builder
/// here, so a build that gets past the settings stops at the check of the machine.
/// </summary>
public class PlatformFrontendSiteSettingsTests
{
    private const string PastTheSettings = "The build cannot start: this machine is missing what it needs.";

    private static PlatformFrontend Create(TempFolder folder, PlatformFrontendOptions options, TextWriter output, params (string Name, string Value)[] projectFile)
    {
        options.BackendAssemblyPath = Frontends.SampleBackendAssembly;
        options.Output = output;
        return new PlatformFrontend(options, folder.Combine("build-program"), new ProjectFileSettings(projectFile.Select(p => KeyValuePair.Create(p.Name, p.Value))));
    }

    private static PlatformFrontendOptions Two(TempFolder folder)
    {
        var options = new PlatformFrontendOptions();
        foreach (var name in new[] { null, "sales" })
        {
            var crate = name ?? "home";
            folder.Write(crate + "/Cargo.toml", $"[package]\nname = \"{crate}\"\nversion = \"0.1.0\"\nedition = \"2021\"\n");
            options.Applications.Add(new FrontendApplicationOptions { Name = name, FrontendDirectory = folder.Combine(crate) });
        }

        return options;
    }

    private static async Task<string> FailureOf(PlatformFrontend frontend, FrontendConfiguration configuration)
    {
        Func<Task> act = () => frontend.BuildAsync(configuration, cancellationToken: TestContext.Current.CancellationToken);
        return (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message;
    }

    [Fact]
    public async Task BuildAsync_stops_a_release_build_with_every_wrong_setting_before_it_looks_at_anything_else()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = new PlatformFrontendOptions { FrontendDirectory = folder.Combine("no-frontend-here"), BaseUrl = "https://mysite.com/portal/" };
        var frontend = Create(folder, options, TextWriter.Null, ("WebPlatformRobotsTxt", "on"), ("WebPlatformPreRender", "1"));

        //Act
        var message = await FailureOf(frontend, FrontendConfiguration.Release);

        //Assert
        message.Split(Environment.NewLine).Should().Equal(
            "WebPlatformRobotsTxt in the build program's project file is 'on'; it must be true or false. Correct it, or remove it (off).",
            "WebPlatformPreRender in the build program's project file is '1'; it must be true or false. Correct it, or remove it (off).",
            "PlatformFrontendOptions.BaseUrl is 'https://mysite.com/portal/', and must be the address of the site alone, without '/portal/': crawlers look for robots.txt at the root of a host only. Write https://mysite.com/",
            "dx was not started.");
    }

    [Fact]
    public async Task BuildAsync_stops_a_release_build_with_a_sitemap_and_no_address_also_when_it_builds_another_application()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Two(folder);
        options.Applications[1].Sitemap = true;
        var frontend = Create(folder, options, TextWriter.Null);

        //Act
        Func<Task> act = () => frontend.BuildAsync(null, FrontendConfiguration.Release, cancellationToken: TestContext.Current.CancellationToken);

        //Assert
        await act.Should().ThrowAsync<FrontendBuildException>().WithMessage("The sitemap is on and the site's address is not given*PlatformFrontendOptions.BaseUrl*dx was not started.");
    }

    [Fact]
    public async Task BuildAsync_goes_on_when_the_settings_are_right_and_says_nothing_about_them()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Frontends.CreateOptions(folder);
        options.RobotsTxt = true;
        options.Sitemap = true;
        var output = new StringWriter();
        var frontend = Create(folder, options, output, ("WebPlatformBaseUrl", "https://app.mysite.com"), ("WebPlatformPreRender", "true"));

        //Act
        var message = await FailureOf(frontend, FrontendConfiguration.Release);

        //Assert
        message.Should().StartWith(PastTheSettings);
        output.ToString().Should().BeEmpty();
        var features = frontend.SiteFeaturesFor(FrontendConfiguration.Release);
        (features.RobotsTxt && features.AnySitemap && features.AnyPreRender).Should().BeTrue();
        features.BaseUrl.Origin.Should().Be("https://app.mysite.com");
    }

    [Fact]
    public async Task BuildAsync_says_once_that_two_values_differ()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Frontends.CreateOptions(folder);
        options.RobotsTxt = false;
        var output = new StringWriter();
        var frontend = Create(folder, options, output, ("WebPlatformRobotsTxt", "true"));

        //Act
        await FailureOf(frontend, FrontendConfiguration.Release);
        await FailureOf(frontend, FrontendConfiguration.Release);

        //Assert
        output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Single().Should().StartWith("Note: RobotsTxt is false in the C# options");
        frontend.SiteFeaturesFor(FrontendConfiguration.Release).RobotsTxt.Should().BeFalse();
    }

    [Fact]
    public async Task BuildAsync_warns_once_of_each_ignored_value_with_several_applications_and_stops_on_none()
    {
        //Arrange
        using var folder = new TempFolder();
        var output = new StringWriter();
        var frontend = Create(folder, Two(folder), output, ("WebPlatformSitemap", "true"), ("WebPlatformBaseUrl", "mysite"));

        //Act
        var message = await FailureOf(frontend, FrontendConfiguration.Release);
        await FailureOf(frontend, FrontendConfiguration.Release);

        //Assert
        message.Should().StartWith(PastTheSettings);
        var lines = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        lines.Length.Should().Be(2);
        lines[0].Should().StartWith("Warning: WebPlatformSitemap (true) in the build program's project file is ignored");
        lines[1].Should().StartWith("Warning: WebPlatformBaseUrl (mysite) in the build program's project file is ignored");
        frontend.SiteFeaturesFor(FrontendConfiguration.Release).AnySitemap.Should().BeFalse();
    }

    [Fact]
    public async Task BuildAsync_acts_on_no_setting_in_a_debug_build_and_only_says_what_would_stop_a_release_build()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Frontends.CreateOptions(folder);
        options.RobotsTxt = options.Sitemap = options.PreRender = true;
        var output = new StringWriter();
        var frontend = Create(folder, options, output, ("WebPlatformRobotsTxt", "false"));

        //Act
        var message = await FailureOf(frontend, FrontendConfiguration.Debug);

        //Assert
        message.Should().StartWith(PastTheSettings);
        output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Single().Should().StartWith("Warning: a release build would stop here: The sitemap is on and the site's address is not given");
        frontend.SiteFeaturesFor(FrontendConfiguration.Debug).Should().BeSameAs(SiteFeatures.None);
        frontend.NeedsRouteTable(ApplicationPlan.Create(options).Single(), FrontendConfiguration.Debug).Should().BeFalse();
    }

    [Fact]
    public async Task ServeAsync_neither_stops_on_a_wrong_setting_nor_mentions_it()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Frontends.CreateOptions(folder);
        options.BaseUrl = "mysite";
        var output = new StringWriter();
        var frontend = Create(folder, options, output);

        //Act
        Func<Task> act = () => frontend.ServeAsync(TestContext.Current.CancellationToken);

        //Assert
        (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().NotContain("BaseUrl");
        output.ToString().Should().NotContain("BaseUrl");
    }

    [Theory]
    [InlineData(false, false, false, "")]
    [InlineData(true, false, false, "app sales")]
    [InlineData(false, true, false, "sales")]
    [InlineData(false, false, true, "sales")]
    public void NeedsRouteTable_is_so_for_every_application_with_robots_txt_and_for_those_a_sitemap_or_prerendering_is_on_for(bool robotsTxt, bool sitemap, bool preRender, string expected)
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Two(folder);
        options.RobotsTxt = robotsTxt;
        options.Applications[1].Sitemap = sitemap;
        options.Applications[1].PreRender = preRender;

        //Act
        var frontend = Create(folder, options, TextWriter.Null);
        var plans = ApplicationPlan.Create(options);

        //Assert
        string.Join(" ", plans.Where(p => frontend.NeedsRouteTable(p, FrontendConfiguration.Release)).Select(p => p.Application.Name)).Should().Be(expected);
        plans.Any(p => frontend.NeedsRouteTable(p, FrontendConfiguration.Debug)).Should().BeFalse();
    }

    [Fact]
    public void RequireRouteTable_stops_for_an_application_whose_enum_lacks_the_derive()
    {
        //Arrange
        using var folder = new TempFolder();
        var options = Two(folder);
        options.RobotsTxt = true;
        options.Applications[1].PreRender = true;
        var frontend = Create(folder, options, TextWriter.Null);
        var plans = ApplicationPlan.Create(options);
        var table = new FrontendRouteTable(new[] { new FrontendRouteDeclaration { Text = "/" } });

        //Act
        Action home = () => frontend.RequireRouteTable(plans[0], null);
        Action sales = () => frontend.RequireRouteTable(plans[1], null);

        //Assert
        frontend.RequireRouteTable(plans[0], table).Should().BeSameAs(table);
        home.Should().Throw<FrontendBuildException>().WithMessage($"The routes of the root application in '{folder.Combine("home")}' are not known to the build, and RobotsTxt needs them.*");
        sales.Should().Throw<FrontendBuildException>().WithMessage("The routes of the frontend application 'sales' in * are not known to the build, and RobotsTxt, PreRender need them. Add the platform's Sitemap derive*use codebrix_webplatform::Sitemap;*");
    }
}
