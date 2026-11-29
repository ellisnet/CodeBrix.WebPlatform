using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Core.Tests.FileSources;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.Mapping;

public class WireFileSourceAttributeTests
{
    [Theory]
    [InlineData("CardArtFileSource", "card-art")]
    [InlineData("CardArtSource", "card-art")]
    [InlineData("CardArt", "card-art")]
    [InlineData("SVGIconsSource", "svg-icons")]
    [InlineData("Tiles2DFiles", "tiles2d-files")]
    [InlineData("Game_Sounds", "game-sounds")]
    [InlineData("FileSource", "file")]
    [InlineData("Source", "source")]
    [InlineData("MemoryFileSource", "memory")]
    public void DefaultName_makes_the_words_of_the_type_name_lowercase_and_hyphenated(string typeName, string name)
        => WireFileSourceAttribute.DefaultName(typeName).Should().Be(name);

    [Fact]
    public void DefaultName_of_no_type_name_is_null()
        => WireFileSourceAttribute.DefaultName(null).Should().BeNull();

    [Fact]
    public void GetName_is_the_given_name_or_the_one_made_from_the_type()
    {
        //Arrange
        var named = new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous) { Name = "art" };
        var unnamed = new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.Authorize);

        //Act
        var given = named.GetName();
        var made = unnamed.GetName();

        //Assert
        given.Should().Be("art");
        made.Should().Be("memory");
        unnamed.SourceType.Should().Be(typeof(MemoryFileSource));
        unnamed.Access.Should().Be(FileSourceAccess.Authorize);
        WireFileSourceAttribute.PathPrefix.Should().Be("/api/file-sources");
    }

    [Theory]
    [InlineData("art")]
    [InlineData("card-art-2")]
    [InlineData("a")]
    [InlineData("type")]
    public void a_name_of_lowercase_letters_digits_and_hyphens_that_starts_with_a_letter_can_be_used(string name)
        => WireFileSourceAttribute.DescribeNameProblem(name).Should().BeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Art")]
    [InlineData("card_art")]
    [InlineData("card art")]
    [InlineData("2d")]
    [InlineData("-art")]
    [InlineData("art-")]
    [InlineData("self")]
    [InlineData("super")]
    [InlineData("crate")]
    [InlineData("client")]
    [InlineData("serde")]
    [InlineData("std")]
    [InlineData("codebrix-webplatform")]
    [InlineData("a234567890123456789012345678901234567890x")]
    public void a_name_that_breaks_a_rule_or_is_reserved_is_refused(string name)
        => WireFileSourceAttribute.DescribeNameProblem(name).Should().NotBeNull();

    [Fact]
    public void a_type_the_platform_can_make_has_no_problem()
        => WireFileSourceAttribute.DescribeTypeProblem(typeof(MemoryFileSource)).Should().BeNull();
}
