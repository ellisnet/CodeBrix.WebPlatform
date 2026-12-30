using System;
using System.Linq;
using CodeBrix.WebPlatform.Core.Routes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.Routes;

public class FrontendRouteTableTests
{
    private static FrontendRouteDeclaration Route(string text, FrontendRouteMarking marking = FrontendRouteMarking.None, bool preRenderOff = false, bool redirect = false)
        => new() { Text = text, Name = "Route::" + text, Marking = marking, PreRenderOff = preRenderOff, IsRedirect = redirect };

    private static FrontendRoute Resolve(string text, FrontendRouteMarking marking = FrontendRouteMarking.None, bool preRenderOff = false, bool redirect = false, string[] signedIn = null, string[] off = null)
        => new FrontendRouteTable(new[] { Route(text, marking, preRenderOff, redirect), Route("/app"), Route("/lab") }, signedIn, off).Routes[0];

    private static void ShouldBe(FrontendRoute route, bool listed, FrontendRobotsRule robots, bool preRendered)
    {
        route.IsListed.Should().Be(listed);
        route.Robots.Should().Be(robots);
        route.IsPreRendered.Should().Be(preRendered);
    }

    [Fact]
    public void a_public_page_is_listed_and_prerendered_and_robots_says_nothing()
        => ShouldBe(Resolve("/about"), listed: true, FrontendRobotsRule.None, preRendered: true);

    [Theory]
    [InlineData("/app")]
    [InlineData("/app/orders")]
    [InlineData("/app/:id")]
    public void a_route_in_a_signed_in_area_is_not_listed_its_area_is_disallowed_and_it_is_never_prerendered(string text)
        => ShouldBe(Resolve(text, signedIn: new[] { "/app" }), listed: false, FrontendRobotsRule.DisallowArea, preRendered: false);

    [Theory]
    [InlineData("/")]
    [InlineData("/apple")]
    [InlineData("/help/app")]
    [InlineData("/:page")]
    public void a_route_beside_a_signed_in_area_is_public(string text)
        => ShouldBe(Resolve(text, signedIn: new[] { "/app" }), listed: true, FrontendRobotsRule.None, preRendered: true);

    [Fact]
    public void a_whole_signed_in_application_is_the_area_of_its_start_page()
    {
        //Act
        var table = new FrontendRouteTable(new[] { Route("/"), Route("/orders/:id") }, new[] { "/" });

        //Assert
        table.SignedInAreas.Single().Text.Should().Be("/");
        table.Routes.Should().OnlyContain(r => !r.IsListed && !r.IsPreRendered && r.Robots == FrontendRobotsRule.DisallowArea);
    }

    [Fact]
    public void include_makes_a_page_in_a_signed_in_area_public_but_it_follows_its_area_in_prerendering()
        => ShouldBe(Resolve("/app/help", FrontendRouteMarking.Include, signedIn: new[] { "/app" }), listed: true, FrontendRobotsRule.AllowPage, preRendered: false);

    [Fact]
    public void leave_out_only_takes_the_page_off_the_sitemap()
        => ShouldBe(Resolve("/sign-in", FrontendRouteMarking.LeaveOut), listed: false, FrontendRobotsRule.None, preRendered: true);

    [Fact]
    public void leave_out_in_a_signed_in_area_is_not_prerendered_and_has_no_rule_of_its_own()
        => ShouldBe(Resolve("/app/old", FrontendRouteMarking.LeaveOut, signedIn: new[] { "/app" }), listed: false, FrontendRobotsRule.None, preRendered: false);

    [Fact]
    public void disallow_takes_the_page_off_the_sitemap_disallows_it_and_is_never_prerendered()
        => ShouldBe(Resolve("/search", FrontendRouteMarking.Disallow), listed: false, FrontendRobotsRule.DisallowPage, preRendered: false);

    [Fact]
    public void pre_render_off_changes_nothing_but_prerendering()
    {
        ShouldBe(Resolve("/our-home", preRenderOff: true), listed: true, FrontendRobotsRule.None, preRendered: false);
        ShouldBe(Resolve("/lab/:one", off: new[] { "/lab" }), listed: true, FrontendRobotsRule.None, preRendered: false);
        ShouldBe(Resolve("/label", off: new[] { "/lab" }), listed: true, FrontendRobotsRule.None, preRendered: true);
    }

    [Fact]
    public void a_catch_all_route_is_never_listed_and_never_prerendered()
    {
        //Act
        var rest = Resolve("/docs/:..rest");
        var everything = Resolve("/:..segments");

        //Assert
        ShouldBe(rest, listed: false, FrontendRobotsRule.None, preRendered: false);
        rest.IsCatchAll.Should().BeTrue();
        rest.IsDynamic.Should().BeTrue();
        rest.TakesEveryAddress.Should().BeFalse();
        everything.TakesEveryAddress.Should().BeTrue();
    }

    [Fact]
    public void a_redirect_is_no_page()
        => ShouldBe(Resolve("/old", redirect: true, signedIn: new[] { "/app" }), listed: false, FrontendRobotsRule.None, preRendered: false);

    [Fact]
    public void a_route_knows_its_text_its_segments_and_whether_its_address_is_known()
    {
        //Act
        var routes = new FrontendRouteTable(new[] { Route("/"), Route("/sources/:id/"), Route("//a//b") }).Routes;

        //Assert
        routes.Select(r => r.Text).Should().Equal("/", "/sources/:id", "/a/b");
        routes.Select(r => r.IsDynamic).Should().Equal(false, true, false);
        routes[0].Segments.Should().BeEmpty();
        routes[1].Segments.Select(s => s.Kind).Should().Equal(FrontendRouteSegmentKind.Fixed, FrontendRouteSegmentKind.Dynamic);
        routes[1].Segments[1].Text.Should().Be("id");
        routes[1].ToString().Should().Be("/sources/:id (Route::/sources/:id/)");
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/?a=1", "/")]
    [InlineData("/sources", "/sources")]
    [InlineData("/sources/", "/sources")]
    [InlineData("/sources?sort=up/down#top", "/sources")]
    [InlineData("/sources/abc", "/sources/:id")]
    [InlineData("/sources/abc/", "/sources/:id")]
    [InlineData("/sources/a%2Fb", "/sources/:id")]
    [InlineData("/sources/new", "/sources/new")]
    [InlineData("/caf%C3%A9", "/café")]
    [InlineData("/docs", "/docs/:..rest")]
    [InlineData("/docs/a/b/c", "/docs/:..rest")]
    [InlineData("/old", "/old")]
    public void Match_finds_the_first_route_that_takes_the_whole_address(string address, string route)
    {
        //Arrange
        var table = new FrontendRouteTable(new[] { Route("/"), Route("/sources/new"), Route("/sources/:id"), Route("/sources"), Route("/café"), Route("/old", redirect: true), Route("/docs/:..rest") });

        //Act
        var match = table.Match(address);

        //Assert
        match.Route.Text.Should().Be(route);
    }

    [Theory]
    [InlineData("/nowhere")]
    [InlineData("/Sources")]
    [InlineData("/sources/abc/more")]
    [InlineData("/caf%E9")]
    [InlineData("sources")]
    [InlineData("")]
    [InlineData(null)]
    public void Match_gives_nothing_for_an_address_of_no_route(string address)
        => new FrontendRouteTable(new[] { Route("/"), Route("/sources"), Route("/sources/:id"), Route("/café") }).Match(address).Should().BeNull();

    [Fact]
    public void Match_keeps_to_the_order_of_the_table()
    {
        //Arrange
        var table = new FrontendRouteTable(new[] { Route("/:lang/:page"), Route("/:lang/about") });

        //Assert
        table.Match("/en/about").Route.Text.Should().Be("/:lang/:page");
    }

    [Fact]
    public void Match_takes_an_address_inside_a_signed_in_area_as_the_areas_whatever_route_shows_it()
    {
        //Arrange
        var table = new FrontendRouteTable(
            new[] { Route("/app/help", FrontendRouteMarking.Include), Route("/app"), Route("/lab"), Route("/:section/:page") }, new[] { "/app" }, new[] { "/lab" });

        //Act
        var inside = table.Match("/app/orders");
        var outside = table.Match("/shop/orders");
        var included = table.Match("/app/help");
        var lab = table.Match("/lab/one");

        //Assert
        inside.Route.Text.Should().Be("/:section/:page");
        inside.IsInSignedInArea.Should().BeTrue();
        (inside.IsListed, inside.IsPreRendered).Should().Be((false, false));
        (outside.IsListed, outside.IsPreRendered).Should().Be((true, true));
        (included.IsListed, included.IsPreRendered).Should().Be((true, false));
        (lab.IsListed, lab.IsPreRendered).Should().Be((true, false));
    }

    [Fact]
    public void an_area_may_have_a_dynamic_segment()
    {
        //Arrange
        var table = new FrontendRouteTable(new[] { Route("/teams/:id"), Route("/teams/:id/members") }, new[] { "/teams/:team/members" });

        //Assert
        table.Routes.Select(r => r.IsInSignedInArea).Should().Equal(false, true);
        table.Match("/teams/7/members/3").Should().BeNull();
        table.Match("/teams/7/members").IsInSignedInArea.Should().BeTrue();
        table.Match("/teams/7").IsInSignedInArea.Should().BeFalse();
    }

    [Fact]
    public void DescribeProblems_names_an_area_no_route_is_in()
    {
        //Act
        var problems = FrontendRouteTable.DescribeProblems(new[] { Route("/"), Route("/old", redirect: true) }, new[] { "/old" }, new[] { "/lab" });

        //Assert
        problems.Should().Equal(
            "#[sitemap(signed_in(\"/old\"))] matches no route: none is at '/old' or below it. Write the address as the routes are written, or remove the marking.",
            "#[pre_render(off(\"/lab\"))] matches no route: none is at '/lab' or below it. Write the address as the routes are written, or remove the marking.");
    }

    [Fact]
    public void DescribeProblems_names_an_include_outside_every_signed_in_area()
    {
        //Act
        var none = FrontendRouteTable.DescribeProblems(new[] { Route("/help", FrontendRouteMarking.Include) });
        var other = FrontendRouteTable.DescribeProblems(new[] { Route("/help", FrontendRouteMarking.Include), Route("/app") }, new[] { "/app" });

        //Assert
        none.Single().Should().StartWith("The route '/help' (Route::/help) is marked #[sitemap(include)]").And.Contain("the route enum has none").And.Contain("remove it");
        other.Single().Should().Contain("the areas are '/app'");
    }

    [Fact]
    public void DescribeProblems_names_two_routes_with_the_same_addresses_and_different_markings()
    {
        //Act
        var different = FrontendRouteTable.DescribeProblems(new[] { Route("/a/:one"), Route("/a/:two", FrontendRouteMarking.LeaveOut) });
        var same = FrontendRouteTable.DescribeProblems(new[] { Route("/a/:one"), Route("/a/:two"), Route("/a/:three", redirect: true) });

        //Assert
        different.Single().Should().StartWith("The routes '/a/:one' (Route::/a/:one) and '/a/:two' (Route::/a/:two) have the same addresses but not the same markings.");
        same.Should().BeEmpty();
    }

    [Theory]
    [InlineData("about", "does not start with '/'")]
    [InlineData(null, "does not start with '/'")]
    [InlineData("/a?b", "has a query or a hash")]
    [InlineData("/:..rest/more", "has something after its catch-all segment")]
    [InlineData("/:", "has a segment without a name")]
    public void DescribeProblems_names_a_text_that_is_no_route(string text, string problem)
        => FrontendRouteTable.DescribeProblems(new[] { new FrontendRouteDeclaration { Text = text } }).Single().Should().Contain(problem);

    [Fact]
    public void DescribeProblems_names_an_area_that_is_none_and_a_table_without_a_route()
    {
        FrontendRouteTable.DescribeProblems(new[] { Route("/a") }, new[] { "/a/:..rest" }).Single().Should().Contain("has a catch-all segment");
        FrontendRouteTable.DescribeProblems(Array.Empty<FrontendRouteDeclaration>()).Should().Equal("The route table has no route.");
    }

    [Fact]
    public void the_constructor_refuses_what_DescribeProblems_names()
    {
        //Act
        Action wrong = () => _ = new FrontendRouteTable(new[] { Route("/a", FrontendRouteMarking.Include), Route("b") });
        Action missing = () => _ = new FrontendRouteTable(null);

        //Assert
        wrong.Should().Throw<ArgumentException>().WithMessage("*'b'*does not start with*#[sitemap(include)]*");
        missing.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void an_area_given_twice_is_there_once()
        => new FrontendRouteTable(new[] { Route("/app") }, new[] { "/app", "/app/" }).SignedInAreas.Select(a => a.Text).Should().Equal("/app");
}
