using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests;

/// <summary>
/// When a build asks the backend for the pages of the site, and which backend it asks. What
/// becomes of the answer is in <see cref="Pages.SitePageListBuilderTests"/>; that a real build
/// makes the list is proved by <see cref="PlatformFrontendDxBuildTests"/>.
/// </summary>
public class PlatformFrontendSitePagesTests
{
    private static (PlatformFrontend Frontend, StringWriter Output) Create(TempFolder folder, Action<PlatformFrontendOptions> set)
    {
        var output = new StringWriter();
        var options = new PlatformFrontendOptions { FrontendDirectory = Frontends.CreateFrontend(folder), Output = output };
        set(options);
        return (new PlatformFrontend(options), output);
    }

    private static Task<BackendPages> Ask(PlatformFrontend frontend, FrontendConfiguration configuration = FrontendConfiguration.Release, string backendProjectDirectory = null)
        => frontend.AskForSitePagesAsync(frontend.SiteFeaturesFor(configuration), backendProjectDirectory, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(false, FrontendConfiguration.Release)]
    [InlineData(true, FrontendConfiguration.Debug)]
    public async Task a_build_that_needs_no_pages_does_not_look_at_the_backend(bool preRender, FrontendConfiguration configuration)
    {
        //Arrange
        using var folder = new TempFolder();
        var (frontend, output) = Create(folder, o =>
        {
            o.PreRender = preRender;
            o.RobotsTxt = true;
        });

        //Act
        var pages = await Ask(frontend, configuration);

        //Assert
        pages.Should().BeNull();
        output.ToString().Should().BeEmpty();
        frontend.SitePages.Should().BeSameAs(SitePageList.None);
    }

    /// <summary>
    /// A small backend of the test's own is built, as one with a project always is: a page that
    /// is added to its class is in the next answer, without anybody building the backend.
    /// </summary>
    [Fact]
    public async Task a_backend_named_by_its_project_is_built_every_time_and_its_class_works_in_the_projects_folder()
    {
        //Arrange
        using var folder = new TempFolder();
        var project = folder.Write("backend/MyBackend.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <Reference Include="{typeof(ISitePages).Assembly.Location}" />
              </ItemGroup>
            </Project>
            """);
        const string Source = """
            using System.Collections.Generic;
            using System.IO;
            using System.Linq;
            using CodeBrix.WebPlatform.Core.Pages;

            throw new System.InvalidOperationException("Not to be started.");

            internal sealed class SitePages : ISitePages
            {
                public IEnumerable<SitePage> ListPages() => File.ReadLines("words.txt").Select(w => new SitePage("/words/" + w));
            }
            """;
        folder.Write("backend/Program.cs", Source);
        folder.Write("backend/words.txt", "one\n");
        var (frontend, output) = Create(folder, o =>
        {
            o.PreRender = true;
            o.BackendProjectPath = project;
        });

        //Act
        using var first = await Ask(frontend, backendProjectDirectory: folder.Path);
        folder.Write("backend/Program.cs", Source.Replace("/words/", "/terms/", StringComparison.Ordinal));
        using var second = await Ask(frontend, backendProjectDirectory: folder.Path);

        //Assert
        first.Answer.Classes.Should().Equal("SitePages (MyBackend)");
        first.Answer.ReadPages().Should().Equal(new ReturnedPage("/words/one"));
        second.Answer.ReadPages().Should().Equal(new ReturnedPage("/terms/one"));
        output.ToString().Should().StartWith("Building the backend to ask it for the pages of the site ...");
        Directory.Exists(folder.Combine("backend/bin/Release")).Should().BeTrue();
    }

    [Fact]
    public async Task a_backend_named_by_its_assembly_is_taken_as_it_is_and_the_build_says_how_old_it_is()
    {
        //Arrange
        using var folder = new TempFolder();
        var (frontend, output) = Create(folder, o =>
        {
            o.Sitemap = true;
            o.BaseUrl = "https://www.example.com";
            o.BackendAssemblyPath = PagesBackend.Assembly;
        });

        //Act
        using var pages = await Ask(frontend, backendProjectDirectory: folder.Path);

        //Assert
        pages.Answer.Classes.Should().HaveCount(2);
        output.ToString().Should().StartWith($"Asking the backend for the pages of the site, as it was built at {File.GetLastWriteTime(PagesBackend.Assembly):yyyy-MM-dd HH:mm:ss} (").And.Contain("    current: " + folder.RealPath);
    }

    [Fact]
    public async Task a_backend_that_is_not_there_stops_the_build_with_what_to_do()
    {
        //Arrange
        using var folder = new TempFolder();
        var (unnamed, _) = Create(folder, o => o.PreRender = true);
        var (missing, _) = Create(folder, o =>
        {
            o.PreRender = true;
            o.BackendAssemblyPath = folder.Combine("Missing.dll");
        });

        //Act
        Func<Task> first = () => Ask(unnamed);
        Func<Task> second = () => Ask(missing);

        //Assert
        (await first.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().StartWith("Name the backend in the options: BackendProjectPath");
        (await second.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("Missing.dll' does not exist. Build the backend first");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5000)]
    [InlineData(1e13)]
    public async Task BuildAsync_refuses_a_time_limit_that_is_none(double milliseconds)
    {
        //Arrange
        using var folder = new TempFolder();
        var (frontend, _) = Create(folder, o => o.SitePagesTimeLimit = TimeSpan.FromMilliseconds(milliseconds));

        //Act
        Func<Task> act = () => frontend.BuildAsync(cancellationToken: TestContext.Current.CancellationToken);

        //Assert
        (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().StartWith("PlatformFrontendOptions.SitePagesTimeLimit is ").And.Contain("Timeout.InfiniteTimeSpan");
    }

    [Fact]
    public async Task without_a_time_limit_the_class_may_take_any_time()
    {
        //Arrange
        using var folder = new TempFolder();
        var (frontend, _) = Create(folder, o =>
        {
            o.PreRender = true;
            o.BackendAssemblyPath = PagesBackend.WithoutPagesAssembly;
            o.SitePagesTimeLimit = Timeout.InfiniteTimeSpan;
        });

        //Act
        using var pages = await Ask(frontend);

        //Assert
        pages.Answer.IsComplete.Should().BeTrue();
        new PlatformFrontendOptions().SitePagesTimeLimit.Should().Be(PlatformFrontendOptions.DefaultSitePagesTimeLimit);
    }
}
