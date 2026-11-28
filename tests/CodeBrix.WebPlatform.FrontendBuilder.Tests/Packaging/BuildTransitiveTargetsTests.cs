using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Packaging;

/// <summary>
/// The package's buildTransitive targets file copies the packed crates (the archive and its
/// notices) beside the consuming program as frontend-crates/, whenever a file differs - so that a
/// program moved to an older package gets that package's archive.
/// </summary>
public class BuildTransitiveTargetsTests
{
    private static XDocument Load()
        => XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Packaging", "CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever.targets"));

    [Fact]
    public void the_targets_file_copies_the_packed_crates_beside_the_consuming_program_as_frontend_crates()
    {
        //Arrange
        var document = Load();

        //Act
        var item = document.Descendants("None").Single();

        //Assert
        item.Attribute("Include").Value.Should().Be(@"$(MSBuildThisFileDirectory)..\tools\frontend-crates\**\*");
        item.Attribute("Link").Value.Should().Be(@"frontend-crates\%(RecursiveDir)%(Filename)%(Extension)");
        item.Attribute("CopyToOutputDirectory").Value.Should().Be("IfDifferent", "a move to an older package must copy its older archive");
    }
}
