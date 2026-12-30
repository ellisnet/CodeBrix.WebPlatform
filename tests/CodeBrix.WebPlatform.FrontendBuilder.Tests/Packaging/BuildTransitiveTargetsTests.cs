using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Packaging;

/// <summary>
/// The package's buildTransitive targets file copies the packed crates (the archive and its
/// notices) and the page-list program beside the consuming program, whenever a file differs - so
/// that a program moved to an older package gets that package's files.
/// </summary>
public class BuildTransitiveTargetsTests
{
    private static XDocument Load()
        => XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Packaging", "CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever.targets"));

    [Theory]
    [InlineData(PlatformCrates.FolderName)]
    [InlineData(PageListProgram.FolderName)]
    public void the_targets_file_copies_what_the_package_carries_beside_the_consuming_program(string name)
    {
        //Arrange
        var document = Load();

        //Act
        var item = document.Descendants("None").Single(i => i.Attribute("Link").Value.StartsWith(name + "\\", StringComparison.Ordinal));

        //Assert
        item.Attribute("Include").Value.Should().Be($@"$(MSBuildThisFileDirectory)..\tools\{name}\**\*");
        item.Attribute("Link").Value.Should().Be($@"{name}\%(RecursiveDir)%(Filename)%(Extension)");
        item.Attribute("CopyToOutputDirectory").Value.Should().Be("IfDifferent", "a move to an older package must copy its older files");
        document.Descendants("None").Should().HaveCount(2);
    }

    [Fact]
    public void the_page_list_program_is_beside_a_program_that_references_the_project_and_is_one_file()
    {
        //Arrange
        var program = PageListProgram.GetPath(AppContext.BaseDirectory);

        //Assert
        Directory.GetFiles(Path.GetDirectoryName(program)).Should().Equal(program);
        AssemblyName.GetAssemblyName(program).Name.Should().Be("CodeBrix.WebPlatform.PageList");
        File.Exists(Path.Combine(AppContext.BaseDirectory, PageListProgram.FileName)).Should().BeFalse("the build program never loads it");
        typeof(PlatformFrontend).Assembly.GetReferencedAssemblies().Select(a => a.Name).Should().NotContain("CodeBrix.WebPlatform.PageList");
    }
}
