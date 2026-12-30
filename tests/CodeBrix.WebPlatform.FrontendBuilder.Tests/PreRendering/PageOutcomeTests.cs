using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.PreRendering;

/// <summary>The reports, in the words the shared crate's own tests fix (prerender/renderer/report.rs).</summary>
public class PageOutcomeTests
{
    private static PageOutcome Read(string report)
    {
        using var folder = new TempFolder();
        return PageOutcome.Read(folder.Write("report.json", report));
    }

    [Fact]
    public void Read_knows_a_page_that_is_drawn()
    {
        //Act
        var outcome = Read("""{"format":1,"outcome":"prerendered","page":"/shop/7","reasons":[],"documentBytes":3,"nodes":2,"answers":1,"answersBytes":9}""");

        //Assert
        outcome.Kind.Should().Be(PageOutcomeKind.PreRendered);
        outcome.DocumentBytes.Should().Be(3);
        outcome.Reasons.Should().BeEmpty();
    }

    [Theory]
    [InlineData("skipped", PageOutcomeKind.Skipped)]
    [InlineData("failed", PageOutcomeKind.Failed)]
    public void Read_gives_the_reasons_of_a_page_that_is_not(string word, object kind)
    {
        //Act
        var outcome = Read($$"""{"format":1,"outcome":"{{word}}","page":"/7","reasons":[{"code":"html","text":"It is \"odd\"."},{"code":"error","text":"And broken."}],"documentBytes":0,"nodes":0,"answers":0,"answersBytes":0}""");

        //Assert
        outcome.Kind.Should().Be((PageOutcomeKind)kind);
        outcome.Reasons.Should().Equal(new FrontendSkipReason("html", "It is \"odd\"."), new FrontendSkipReason("error", "And broken."));
    }

    [Theory]
    [InlineData("""{"format":2,"outcome":"prerendered","reasons":[],"documentBytes":3}""")]
    [InlineData("""{"format":1,"outcome":"new word","reasons":[],"documentBytes":3}""")]
    public void Read_of_a_report_of_another_version_fails_for_every_page_with_what_to_do(string report)
    {
        //Act
        var outcome = Read(report);

        //Assert
        outcome.Kind.Should().Be(PageOutcomeKind.Failed);
        outcome.Reasons.Single().Text.Should().Contain("Run MaterializeAsync");
    }

    [Theory]
    [InlineData("")]
    [InlineData("""{"format":1,"outco""")]
    [InlineData("""{"outcome":"prerendered"}""")]
    [InlineData("""[1]""")]
    public void Read_of_half_a_report_is_none(string report)
        => Read(report).Should().BeNull();

    [Fact]
    public void Read_of_a_report_that_is_not_there_is_none()
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var outcome = PageOutcome.Read(folder.Combine("none.json"));

        //Assert
        outcome.Should().BeNull();
    }
}
