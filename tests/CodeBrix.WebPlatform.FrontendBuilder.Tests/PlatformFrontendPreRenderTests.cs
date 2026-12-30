using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests;

/// <summary>
/// What a build with prerendering checks before it starts anything. The step itself is in
/// <see cref="PreRendering.PreRenderStepTests"/>, a real build in <see cref="PlatformFrontendDxBuildTests"/>.
/// </summary>
public class PlatformFrontendPreRenderTests
{
    private static async Task<string> Refusal(Action<PlatformFrontendOptions> set, FrontendConfiguration configuration = FrontendConfiguration.Release, string dependencies = "")
    {
        using var folder = new TempFolder();
        var options = Frontends.CreateOptions(folder);
        File.AppendAllText(folder.Combine("frontend/Cargo.toml"), dependencies);
        set(options);
        Func<Task> act = () => new PlatformFrontend(options, folder.Combine("build-program")).BuildAsync(configuration, folder.Path, TestContext.Current.CancellationToken);
        return (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message;
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n[dev-dependencies]\ncodebrix-webplatform = { path = \"platform/codebrix-webplatform\" }\n")]
    [InlineData("\n[target.'cfg(target_arch = \"wasm32\")'.dependencies]\ncodebrix-webplatform = { path = \"platform/codebrix-webplatform\" }\n")]
    public async Task BuildAsync_refuses_a_prerendered_frontend_without_the_shared_crate(string dependencies)
        => (await Refusal(o => o.PreRender = true, dependencies: dependencies)).Should().StartWith("PreRender is on for the frontend, and its Cargo.toml in ").And.Contain("codebrix-webplatform = { path = \"platform/codebrix-webplatform\" }").And.EndWith("dx was not started.");

    [Theory]
    [InlineData(FrontendConfiguration.Release, "\n[dependencies]\ncodebrix-webplatform = { path = \"platform/codebrix-webplatform\" }\n")]
    [InlineData(FrontendConfiguration.Debug, "")]
    public async Task BuildAsync_goes_on_when_the_crate_is_there_or_nothing_is_prerendered(FrontendConfiguration configuration, string dependencies)
        => (await Refusal(o => o.PreRender = true, configuration, dependencies)).Should().NotContain("shared crate in [dependencies]");

    [Fact]
    public async Task BuildAsync_refuses_options_no_build_can_follow()
    {
        //Act
        var pages = await Refusal(o => o.PreRenderPagesAtOnce = 0);
        var none = await Refusal(o => o.PreRenderPageTimeLimit = TimeSpan.Zero);
        var parts = await Refusal(o => o.PreRenderPageTimeLimit = TimeSpan.FromSeconds(1.5));
        var start = await Refusal(o => o.BackendStartTimeLimit = TimeSpan.Zero);
        var variable = await Refusal(o => o.BackendEnvironmentVariables["A=B"] = "x");

        //Assert
        pages.Should().StartWith("PlatformFrontendOptions.PreRenderPagesAtOnce is 0.");
        none.Should().StartWith("PlatformFrontendOptions.PreRenderPageTimeLimit is 00:00:00.");
        parts.Should().Contain("whole seconds");
        start.Should().StartWith("PlatformFrontendOptions.BackendStartTimeLimit is 00:00:00.");
        variable.Should().Contain("\"A=B\", which cannot be the name of an environment variable");
    }

    [Fact]
    public void the_defaults_are_those_the_options_name()
    {
        //Act
        var options = new PlatformFrontendOptions();

        //Assert
        options.PreRenderPagesAtOnce.Should().BeNull();
        options.PreRenderPageTimeLimit.Should().Be(TimeSpan.FromSeconds(30));
        options.BackendStartTimeLimit.Should().Be(TimeSpan.FromMinutes(1));
        options.BackendEnvironmentVariables.Should().BeEmpty();
    }
}
