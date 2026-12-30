using System;
using CodeBrix.WebPlatform.Core.Pages;
using CodeBrix.WebPlatform.PageList.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PageList.Tests;

/// <summary>What the program writes for the classes it finds. That it really runs against a built backend is tested with FrontendBuilder.</summary>
public class PageListerTests
{
    private const string Prefix = "CodeBrix.WebPlatform.PageList.Tests.Helpers.PageClasses+";

    private const string Assembly = "CodeBrix.WebPlatform.PageList.Tests";

    private static SitePagesClasses Classes(params Type[] types) => SitePagesClasses.Among(typeof(ISitePages), types);

    private static string FailureOf(Type type)
    {
        Action act = () => Answers.Of(Classes(type));
        return act.Should().Throw<PageListException>().Which.Message;
    }

    [Fact]
    public void Run_writes_every_class_and_every_page_with_its_date()
        => Answers.Of(Classes(typeof(PageClasses.Abstract), typeof(PageClasses.Dated), typeof(PageClasses.Closed), typeof(PageClasses.Struct))).Should().Equal(
            $"not {Prefix}Abstract: it is abstract",
            $"class {Prefix}Dated of {Assembly}", "/a 2026-03-04T05:06:07.0000000+05:30", "null", "", "/b",
            $"class {Prefix}Closed of {Assembly}", "/Int32",
            $"class {Prefix}Struct of {Assembly}", "/struct",
            "end");

    [Fact]
    public void Run_writes_an_empty_answer_when_there_is_no_class()
        => Answers.Of(Classes()).Should().Equal("end");

    [Fact]
    public void Run_says_what_a_class_without_a_constructor_it_can_use_needs()
        => FailureOf(typeof(PageClasses.NeedsSomething)).Should()
            .StartWith($"The class {Prefix}NeedsSomething ({Assembly}) implements ISitePages but has no public constructor without parameters").And.EndWith("open the data it needs.");

    [Fact]
    public void Run_says_what_to_return_in_place_of_null()
        => FailureOf(typeof(PageClasses.ReturnsNull)).Should().StartWith($"ListPages of the class {Prefix}ReturnsNull ({Assembly}) returned null.");

    [Fact]
    public void Run_names_the_class_that_throws_with_the_causes_and_the_place_in_its_own_code()
    {
        //Act
        var lines = FailureOf(typeof(PageClasses.Throws)).Split(Environment.NewLine);

        //Assert
        lines[0].Should().Be($"The class {Prefix}Throws ({Assembly}) failed in ListPages:");
        lines[1].Should().Be("    System.InvalidOperationException: No data.");
        lines[2].Should().Be("    System.TimeoutException: Nobody answered.");
        lines[3].Should().Contain("PageClasses.Throws.ListPages()").And.Contain("PageClasses.cs");
        lines.Should().HaveCount(4, "the program's own part of the trace is of no use to the developer");
    }

    [Fact]
    public void Run_shows_what_is_behind_a_static_field_that_fails()
        => FailureOf(typeof(PageClasses.FailsInItsInitializer)).Should().Contain("System.TypeInitializationException").And.Contain("System.FormatException: ");
}
