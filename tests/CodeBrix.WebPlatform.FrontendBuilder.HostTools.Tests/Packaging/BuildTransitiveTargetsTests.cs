using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.HostTools.Tests.Packaging;

/// <summary>
/// Each host-tools package's buildTransitive targets file copies the packed programs (and their
/// licence and notices files) beside the consuming program as frontend-tools/&lt;rid&gt;/, whenever
/// a file differs - so that a program moved to an older package gets that package's programs.
/// </summary>
public class BuildTransitiveTargetsTests
{
    private static XDocument Load(string packageSuffix)
        => XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Packaging", "CodeBrix.WebPlatform.FrontendBuilder." + packageSuffix + ".ApacheLicenseForever.targets"));

    [Theory]
    [InlineData("LinuxX64")]
    [InlineData("LinuxArm64")]
    [InlineData("WindowsX64")]
    [InlineData("MacOSArm64")]
    [InlineData("MacOSX64")]
    public void the_targets_file_copies_the_packed_programs_beside_the_consuming_program_as_frontend_tools(string packageSuffix)
    {
        //Arrange
        var document = Load(packageSuffix);

        //Act
        var item = document.Descendants("None").Single();

        //Assert
        item.Attribute("Include").Value.Should().Be(@"$(MSBuildThisFileDirectory)..\tools\frontend-tools\**\*");
        item.Attribute("Link").Value.Should().Be(@"frontend-tools\%(RecursiveDir)%(Filename)%(Extension)");
        item.Attribute("CopyToOutputDirectory").Value.Should().Be("IfDifferent", "a move to an older package must copy its older programs");
    }
}
