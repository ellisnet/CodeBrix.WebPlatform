using System;
using System.Text;
using CodeBrix.WebPlatform.Core.FileSources;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.FileSources;

public class FileSourceFileTests
{
    [Fact]
    public void a_file_keeps_what_it_was_given_with_its_etag_in_double_quotes()
    {
        //Arrange
        var changed = new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero);

        //Act
        var file = new FileSourceFile("cards/ace of spades.svg", " image/svg+xml ", 120, "v1", changed);

        //Assert
        file.Name.Should().Be("cards/ace of spades.svg");
        file.ContentType.Should().Be("image/svg+xml");
        file.Length.Should().Be(120);
        file.ETag.Should().Be("\"v1\"");
        file.LastModified.Should().Be(changed);
        file.ToString().Should().Be("cards/ace of spades.svg (image/svg+xml, 120 bytes, \"v1\")");
    }

    [Fact]
    public void a_quoted_etag_is_kept_as_it_is()
        => new FileSourceFile("a.bin", "application/octet-stream", 0, "\"abc-1\"").ETag.Should().Be("\"abc-1\"");

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("cards/standard/ace-of-spades.svg")]
    [InlineData("music/the long track (live).ogg")]
    [InlineData("ünïcode/naïve.txt")]
    [InlineData(".hidden")]
    [InlineData("times/12:30 start.txt")]
    [InlineData("1:2.txt")]
    public void a_name_of_segments_separated_by_slashes_can_be_used(string name)
        => FileSourceFile.DescribeNameProblem(name).Should().BeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/readme.txt")]
    [InlineData("cards/")]
    [InlineData("cards//ace.svg")]
    [InlineData("cards/../readme.txt")]
    [InlineData("./readme.txt")]
    [InlineData("..")]
    [InlineData("cards\\ace.svg")]
    [InlineData("line\nbreak.txt")]
    [InlineData("C:")]
    [InlineData("C:/Windows/win.ini")]
    [InlineData("c:win.ini")]
    [InlineData("cards/d:/ace.svg")]
    public void a_name_with_an_empty_dot_or_dot_dot_segment_a_drive_a_backslash_or_a_control_character_is_refused(string name)
        => FileSourceFile.DescribeNameProblem(name).Should().NotBeNull();

    [Fact]
    public void a_name_longer_than_the_limit_is_refused()
        => FileSourceFile.DescribeNameProblem(new string('a', FileSourceFile.MaximumNameLength + 1)).Should().Contain("at most");

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("svg")]
    [InlineData("/svg")]
    [InlineData("image/")]
    [InlineData("image/png\r\n")]
    public void a_content_type_that_is_not_one_type_and_subtype_is_refused(string contentType)
    {
        //Act
        Action act = () => new FileSourceFile("a.png", contentType, 1, "t");

        //Assert
        act.Should().Throw<ArgumentException>().WithParameterName("contentType");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"\"")]
    [InlineData("W/\"weak\"")]
    [InlineData("has space")]
    [InlineData("has\"quote")]
    [InlineData("naïve")]
    public void an_etag_that_is_not_a_strong_tag_of_visible_ascii_is_refused(string etag)
    {
        //Act
        Action act = () => new FileSourceFile("a.png", "image/png", 1, etag);

        //Assert
        act.Should().Throw<ArgumentException>().WithParameterName("etag");
    }

    [Fact]
    public void a_negative_length_is_refused()
    {
        //Act
        Action act = () => new FileSourceFile("a.png", "image/png", -1, "t");

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void a_bad_name_is_refused_with_the_problem_as_the_message()
    {
        //Act
        Action act = () => new FileSourceFile("a/../b", "image/png", 1, "t");

        //Assert
        act.Should().Throw<ArgumentException>().WithParameterName("name").WithMessage("*'..' segment*");
    }

    [Fact]
    public void the_etag_made_from_content_is_the_same_for_the_same_bytes_and_differs_for_others()
    {
        //Arrange
        var bytes = Encoding.UTF8.GetBytes("hello");

        //Act
        var first = FileSourceFile.ETagFromContent(bytes);
        var again = FileSourceFile.ETagFromContent(Encoding.UTF8.GetBytes("hello"));
        var other = FileSourceFile.ETagFromContent(Encoding.UTF8.GetBytes("hellp"));

        //Assert
        first.Should().Be("\"2cf24dba5fb0a30e26e83b2ac5b9e29e\"");
        again.Should().Be(first);
        other.Should().NotBe(first);
        new FileSourceFile("a.txt", "text/plain", 5, first).ETag.Should().Be(first);
    }
}
