using System;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Pages;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.Pages;

public class SitePageAddressTests
{
    [Theory]
    [InlineData("/", "/")]
    [InlineData("/?a=1", "/")]
    [InlineData("/#top", "/")]
    [InlineData("/sources/abc", "/sources/abc")]
    [InlineData("/sources/abc/", "/sources/abc")]
    [InlineData("/sources/abc?page=2&x=/y#z?", "/sources/abc")]
    [InlineData("/Sources/ABC", "/Sources/ABC")]
    [InlineData("/caf\u00E9/au lait", "/caf%C3%A9/au%20lait")]
    [InlineData("/caf%c3%a9/au%20lait", "/caf%C3%A9/au%20lait")]
    [InlineData("/%61b", "/ab")]
    [InlineData("/a%2Fb", "/a%2Fb")]
    [InlineData("/a%252Fb", "/a%252Fb")]
    [InlineData("/100%", "/100%25")]
    [InlineData("/100%25", "/100%25")]
    [InlineData("/%zz", "/%25zz")]
    [InlineData("/a;b=c,d@e:f!$&'()*+~", "/a;b=c,d@e:f!$&'()*+~")]
    [InlineData("/<a>\"\\^`{|}[]", "/%3Ca%3E%22%5C%5E%60%7B%7C%7D%5B%5D")]
    [InlineData("/%3Fa%23", "/%3Fa%23")]
    [InlineData("/text/\U0001222D", "/text/%F0%92%88%AD")]
    [InlineData("/wait...", "/wait...")]
    [InlineData("/v1.0/notes", "/v1.0/notes")]
    public void Normalize_writes_every_address_of_a_page_the_same_way(string address, string expected)
    {
        //Act
        var normalized = SitePageAddress.Normalize(address, out var problem);

        //Assert
        normalized.Should().Be(expected);
        problem.Should().BeNull();
        SitePageAddress.Normalize(normalized, out _).Should().Be(normalized, "an address in its one form stays as it is");
        normalized.Should().MatchRegex(@"^(/([A-Za-z0-9\-._~!$&'()*+,;=:@]|%[0-9A-F]{2})*)+$", "that is all a path may hold (RFC 3986)");
        PreRenderedPages.GetFile(FrontendApplication.Default, normalized).Should().Be(PreRenderedPages.GetFile(FrontendApplication.Default, address), "it is the same page");
    }

    [Theory]
    [InlineData(null, "it is empty")]
    [InlineData("  ", "it is empty")]
    [InlineData("about", "it does not start with '/'")]
    [InlineData(" /about", "it does not start with '/'")]
    [InlineData("https://www.example.com/about", "without the site's own address")]
    [InlineData("//about", "empty segment")]
    [InlineData("/about//", "empty segment")]
    [InlineData("/a/../b", "'.' or '..' segment")]
    [InlineData("/a/%2e%2e/b", "'.' or '..' segment")]
    [InlineData("/about\n", "control character")]
    [InlineData("/about ", "ends with a space")]
    [InlineData("/a%0Ab", "it holds a control character")]
    [InlineData("/a%00", "it holds a control character")]
    [InlineData("/a%FF", "bytes that are no text")]
    [InlineData("/%41%FF/b?c", "bytes that are no text")]
    [InlineData("/a%EF%BF%BD", "bytes that are no text")]
    [InlineData("/a\uFFFD", "bytes that are no text")]
    [InlineData("/sources/list.html", "its last segment has a dot")]
    [InlineData("/sources/list%2Ehtml/", "its last segment has a dot")]
    public void Normalize_says_why_an_address_can_be_no_pages(string address, string expected)
    {
        //Act
        var normalized = SitePageAddress.Normalize(address, out var problem);

        //Assert
        normalized.Should().BeNull();
        problem.Should().Contain(expected).And.NotEndWith(".");
    }

    [Fact]
    public void Normalize_refuses_half_a_character()
    {
        //Act
        SitePageAddress.Normalize("/a" + '\uD808', out var problem);

        //Assert
        problem.Should().Be("it holds bytes that are no text");
    }

    [Fact]
    public void Normalize_gives_an_address_the_route_table_matches_as_it_does_the_given_one()
    {
        //Arrange
        var table = new FrontendRouteTable(new[] { new FrontendRouteDeclaration { Text = "/caf\u00E9/:id" } });

        //Act
        var address = SitePageAddress.Normalize("/caf\u00E9/a b/?c", out _);

        //Assert
        table.Match(address).Route.Text.Should().Be("/caf\u00E9/:id");
    }

    [Theory]
    [InlineData("/", "/", false)]
    [InlineData("/about/", "/about", false)]
    [InlineData("/caf\u00E9/au lait", "/caf%C3%A9/au%20lait", false)]
    [InlineData("/news.html", "/news.html", true)]
    public void OfRoute_is_the_address_of_a_route_without_a_dynamic_segment(string text, string expected, bool hasProblem)
    {
        //Arrange
        var table = new FrontendRouteTable(new[] { new FrontendRouteDeclaration { Text = text } });

        //Act
        var address = SitePageAddress.OfRoute(table.Routes[0], out var problem);

        //Assert
        address.Should().Be(expected);
        (problem != null).Should().Be(hasProblem);
        table.Match(address).Route.Should().BeSameAs(table.Routes[0]);
    }

    [Fact]
    public void OfRoute_refuses_a_route_that_has_many_addresses()
    {
        //Arrange
        var route = new FrontendRouteTable(new[] { new FrontendRouteDeclaration { Text = "/sources/:id" } }).Routes[0];

        //Act
        Action act = () => SitePageAddress.OfRoute(route, out _);

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("The route '/sources/:id' has a dynamic segment*");
    }

    [Fact]
    public void a_page_has_no_date_unless_one_is_given()
        => new SitePage("/sources/abc").LastChanged.Should().BeNull();
}
