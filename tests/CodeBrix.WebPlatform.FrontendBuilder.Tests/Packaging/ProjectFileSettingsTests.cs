using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Packaging;

/// <summary>
/// The settings a build program's project file holds, all the way: a small build program is
/// compiled with the package's buildTransitive targets file, imported where NuGet imports it, and
/// the library reads the settings from it - from the compiled assembly, and in the running program
/// from its entry assembly. Nothing is downloaded: the program has no package references.
/// </summary>
public class ProjectFileSettingsTests
{
    private const string AllFour = "<WebPlatformRobotsTxt>true</WebPlatformRobotsTxt><WebPlatformSitemap> False </WebPlatformSitemap><WebPlatformBaseUrl>https://app.mysite.com/portal;a%20b/</WebPlatformBaseUrl><WebPlatformPreRender>\"maybe\"</WebPlatformPreRender>";

    private static async Task<ProcessResult> Build(TempFolder folder, string properties)
    {
        var targets = Path.Combine(AppContext.BaseDirectory, "Packaging", "CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever.targets");
        // The way a package's targets file is imported: from obj/<project>.nuget.g.targets, before the SDK's own targets.
        folder.Write("program/obj/BuildProgram.csproj.test.targets", $"<Project><Import Project=\"{targets}\" /></Project>");
        folder.Write("program/BuildProgram.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
                <UseAppHost>false</UseAppHost>
                {properties}
              </PropertyGroup>
              <ItemGroup>
                <Reference Include="{Path.Combine(AppContext.BaseDirectory, "CodeBrix.WebPlatform.FrontendBuilder.dll")}" />
              </ItemGroup>
            </Project>
            """);
        folder.Write("program/Program.cs", """
            using System;
            using CodeBrix.WebPlatform.FrontendBuilder;
            using CodeBrix.WebPlatform.FrontendBuilder.Applications;

            var options = new PlatformFrontendOptions { Output = Console.Out };
            foreach (var folder in args)
            {
                options.Applications.Add(new FrontendApplicationOptions { Name = folder == "home" ? null : folder, FrontendDirectory = folder });
            }

            try
            {
                await new PlatformFrontend(options).BuildAsync();
            }
            catch (FrontendBuildException exception)
            {
                Console.WriteLine(exception.Message);
            }
            """);
        return await new ProcessRunner(null).RunAsync("dotnet", new[] { "build", "BuildProgram.csproj", "--nologo", "--output", folder.Combine("out"), "-nodeReuse:false" }, folder.Combine("program"), echo: false, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static async Task<string[]> Run(TempFolder folder, params string[] applications)
    {
        var run = await new ProcessRunner(null).RunAsync("dotnet", applications.Prepend(folder.Combine("out/BuildProgram.dll")), folder.Path, echo: false, cancellationToken: TestContext.Current.CancellationToken);
        run.Succeeded.Should().BeTrue(run.Output);
        return run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static ProjectFileSettings ReadCompiled(TempFolder folder)
    {
        var context = new AssemblyLoadContext("build-program", isCollectible: true);
        try
        {
            using var file = new MemoryStream(File.ReadAllBytes(folder.Combine("out/BuildProgram.dll")));
            return ProjectFileSettings.Read(context.LoadFromStream(file));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public async Task the_four_properties_reach_the_builder_as_assembly_metadata_of_the_build_program()
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var build = await Build(folder, AllFour);
        build.Succeeded.Should().BeTrue(build.Output);
        var settings = ReadCompiled(folder);
        var one = await Run(folder, "home");
        var several = await Run(folder, "home", "sales");

        //Assert
        settings.Get("WebPlatformRobotsTxt").Should().Be("true");
        settings.Get("WebPlatformSitemap").Should().Be("False");
        settings.Get("WebPlatformBaseUrl").Should().StartWith("https://app.mysite.com/portal;a").And.EndWith("b/");
        settings.Get("WebPlatformPreRender").Should().Be("\"maybe\"");
        one.Should().Contain("WebPlatformPreRender in the build program's project file is '\"maybe\"'; it must be true or false. Correct it, or remove it (off).");
        one.Count(l => l.StartsWith("WebPlatformBaseUrl in the build program's project file is 'https://app.mysite.com/portal;a", StringComparison.Ordinal)).Should().Be(1);
        several.Count(l => l.StartsWith("Warning: WebPlatform", StringComparison.Ordinal) && l.Contains(" is ignored, ", StringComparison.Ordinal)).Should().Be(4);
    }

    [Fact]
    public async Task a_build_program_that_sets_none_of_them_carries_none()
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var build = await Build(folder, "<GenerateAssemblyInfo>false</GenerateAssemblyInfo><WebPlatformRobotsTxt></WebPlatformRobotsTxt>");
        build.Succeeded.Should().BeTrue(build.Output);
        var settings = ReadCompiled(folder);

        //Assert
        ProjectFileSettings.PropertyNames.Select(settings.Get).Should().OnlyContain(v => v == null);
    }

    [Theory]
    [InlineData("GenerateAssemblyInfo")]
    [InlineData("GenerateAssemblyMetadataAttributes")]
    public async Task a_build_program_that_switches_the_metadata_off_does_not_compile_with_a_setting(string property)
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var build = await Build(folder, $"<{property}>false</{property}><WebPlatformSitemap>true</WebPlatformSitemap>");

        //Assert
        build.Succeeded.Should().BeFalse();
        build.Output.Should().Contain("properties of BuildProgram.csproj reach the frontend build as assembly metadata, which this project switches off");
    }

    [Fact]
    public void Read_takes_the_platforms_names_only_and_nothing_without_a_program()
    {
        //Act
        var settings = new ProjectFileSettings(new[] { KeyValuePair.Create("RepositoryUrl", "true"), KeyValuePair.Create("WebPlatformSitemap", "  "), KeyValuePair.Create("WebPlatformRobotsTxt", " true ") });

        //Assert
        settings.Get("RepositoryUrl").Should().BeNull();
        settings.Get("WebPlatformSitemap").Should().BeNull();
        settings.Get("WebPlatformRobotsTxt").Should().Be("true");
        ProjectFileSettings.Read(null).Get("WebPlatformRobotsTxt").Should().BeNull();
        ProjectFileSettings.Read(typeof(ProjectFileSettingsTests).Assembly).Get("WebPlatformRobotsTxt").Should().BeNull();
    }
}
