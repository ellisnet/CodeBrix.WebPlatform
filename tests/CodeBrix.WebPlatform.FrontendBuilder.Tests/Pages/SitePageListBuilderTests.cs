using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Pages;

/// <summary>
/// The list of the site's pages and the report of a build, for a site with a root application and
/// the applications "sales" and "admin". No process is started.
/// </summary>
public class SitePageListBuilderTests
{
    private const string Class = "SitePages (MyBackend)";

    private static readonly DateTimeOffset Date = new(2026, 3, 4, 0, 0, 0, TimeSpan.Zero);

    private static readonly FrontendRouteTable Home = new(
        new[]
        {
            Route("/"),
            Route("/about"),
            Route("/sign-in", FrontendRouteMarking.LeaveOut),
            Route("/search", FrontendRouteMarking.Disallow),
            Route("/our-home", preRenderOff: true),
            Route("/app"),
            Route("/app/help", FrontendRouteMarking.Include),
            Route("/app/files/:id"),
            Route("/sources/:id", name: "Route::Source"),
            Route("/drafts/:id", FrontendRouteMarking.LeaveOut, name: "Route::Draft"),
            Route("/docs/:..path"),
            Route("/:section/:page", name: "Route::Page"),
            new FrontendRouteDeclaration { Text = "/old", IsRedirect = true },
            Route("/:..segments", name: "Route::NotFound"),
        },
        new[] { "/app" });

    private static readonly FrontendRouteTable Sales = new(new[] { Route("/"), Route("/orders/:id") });

    private static FrontendRouteDeclaration Route(string text, FrontendRouteMarking marking = FrontendRouteMarking.None, bool preRenderOff = false, string name = null)
        => new() { Text = text, Marking = marking, PreRenderOff = preRenderOff, Name = name };

    private sealed class Site
    {
        public Site(bool sitemap = true, bool preRender = true, FrontendRouteTable home = null, bool salesIsKnown = true, bool hasRoot = true)
        {
            var options = new PlatformFrontendOptions { BaseUrl = "https://www.example.com", Sitemap = sitemap, PreRender = preRender };
            if (hasRoot)
            {
                options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = "home" });
            }

            options.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = "sales" });
            options.Applications.Add(new FrontendApplicationOptions { Name = "admin", FrontendDirectory = "admin", Sitemap = false, PreRender = false });
            var settings = SiteSettings.Create(options, ProjectFileSettings.None);
            Plans = ApplicationPlan.Create(options, settings);
            var tables = new Dictionary<string, FrontendRouteTable>();
            if (hasRoot)
            {
                tables.Add("app", home ?? Home);
            }

            if (salesIsKnown)
            {
                tables.Add("sales", Sales);
            }

            Builder = new SitePageListBuilder(new FrontendApplicationSet(Plans.Select(p => p.Application), tables), Plans, new SiteFeatures(settings), Report.Add);
        }

        public IReadOnlyList<ApplicationPlan> Plans { get; }

        public List<string> Report { get; } = new();

        public SitePageList List { get; private set; }

        private SitePageListBuilder Builder { get; }

        public Site With(params string[] addresses) => With(addresses.Select(a => new ReturnedPage(a)));

        public Site With(IEnumerable<ReturnedPage> pages)
        {
            List = Builder.Build(new[] { Class }, Array.Empty<string>(), pages);
            return this;
        }

        public Site WithoutClass(params string[] passedOver)
        {
            List = Builder.Build(Array.Empty<string>(), passedOver, Array.Empty<ReturnedPage>());
            return this;
        }

        public ApplicationPlan Plan(string name) => Plans.Single(p => p.Application.Name == name);

        public IEnumerable<string> Listed(string name) => List.PagesToList(Plan(name)).Select(p => p.Address);

        public IEnumerable<string> PreRendered(string name) => List.PagesToPreRender(Plan(name)).Select(p => p.Address);
    }

    [Fact]
    public void Build_knows_the_pages_of_the_fixed_routes_without_the_backend()
    {
        //Act
        var site = new Site().WithoutClass();

        //Assert
        site.Listed("app").Should().Equal("/", "/about", "/our-home", "/app/help");
        site.PreRendered("app").Should().Equal("/", "/about", "/sign-in");
        site.Listed("sales").Should().Equal("/sales");
        site.PreRendered("sales").Should().Equal("/sales");
        site.List.Knows(site.Plan("admin")).Should().BeFalse();
        site.List.Pages(site.Plan("admin")).Should().BeEmpty();
    }

    [Fact]
    public void Build_puts_every_returned_page_into_its_application_in_the_given_order()
    {
        //Act
        var site = new Site().With("/sources/b", "/sales/orders/7", "/sources/a?from=list#top", "/drafts/1", "/begin/small-rites/", "/caf\u00E9/au lait");

        //Assert
        site.Listed("app").Skip(4).Should().Equal("/sources/b", "/sources/a", "/begin/small-rites", "/caf%C3%A9/au%20lait");
        site.PreRendered("app").Skip(3).Should().Equal("/sources/b", "/sources/a", "/drafts/1", "/begin/small-rites", "/caf%C3%A9/au%20lait");
        site.Listed("sales").Should().Equal("/sales", "/sales/orders/7");
        site.Report.Should().Equal(
            $"The site's pages, with 6 addresses from {Class}:",
            "  the root application: 8 for the sitemap, 8 to prerender.",
            "  the frontend application 'sales': 2 for the sitemap, 2 to prerender.");
    }

    [Fact]
    public void every_page_knows_its_address_in_its_application_and_so_the_place_of_its_document()
    {
        //Act
        var site = new Site().With("/sources/a", "/sales/orders/7");

        //Assert
        site.List.Pages(site.Plan("sales")).Select(p => p.AddressInApplication).Should().Equal("/", "/orders/7");
        site.List.Pages(site.Plan("app"))[^1].AddressInApplication.Should().Be("/sources/a");
        foreach (var page in site.Plans.SelectMany(site.List.PagesToPreRender))
        {
            PreRenderedPages.GetFile(page.Application, page.AddressInApplication).Should().NotBeNull(page.Address);
        }
    }

    [Fact]
    public void Build_keeps_the_dates_also_of_pages_it_knows_already()
    {
        //Act
        var site = new Site().With(new[] { new ReturnedPage("/about/", Date), new ReturnedPage("/", null), new ReturnedPage("/sources/a", Date.AddDays(1)), new ReturnedPage("/sales", Date.AddDays(2)) });

        //Assert
        site.List.Pages(site.Plan("app")).Where(p => p.LastChanged != null).Select(p => (p.Address, p.LastChanged.Value)).Should().Equal(("/about", Date), ("/sources/a", Date.AddDays(1)));
        site.List.Pages(site.Plan("sales")).Single().LastChanged.Should().Be(Date.AddDays(2));
        site.Listed("app").Should().OnlyHaveUniqueItems();
        site.Report.Any(l => l.StartsWith("Warning: ", StringComparison.Ordinal) && l.Contains("left out", StringComparison.Ordinal)).Should().BeFalse("an address of a fixed route is not a mistake");
    }

    [Theory]
    [InlineData(true, false, "/drafts/1", "1 address was dropped: 1 of '/drafts/:id' of the root application, marked leave_out.")]
    [InlineData(false, true, "/our-home", "1 address was dropped: 1 of '/our-home' of the root application, not to be prerendered.")]
    [InlineData(true, true, "/search", "1 address was dropped: 1 of '/search' of the root application, marked disallow.")]
    [InlineData(true, true, "/docs/a/b", "1 address was dropped: 1 of '/docs/:..path' of the root application, a catch-all route.")]
    [InlineData(true, true, "/app/x", "1 address was dropped: 1 of '/:section/:page' of the root application, in a signed-in area.")]
    public void Build_drops_the_addresses_of_pages_that_are_not_wanted_and_counts_them(bool sitemap, bool preRender, string address, string expected)
    {
        //Act
        var site = new Site(sitemap, preRender).With(address);

        //Assert
        site.List.Pages(site.Plan("app")).Select(p => p.Address).Should().NotContain(address);
        site.Report.Should().Contain("  " + expected);
        site.Report.Any(l => l.Contains("left out. Correct", StringComparison.Ordinal)).Should().BeFalse();
    }

    [Fact]
    public void Build_counts_the_dropped_addresses_by_route()
        => new Site().With("/app", "/app/files/1", "/app/files/2", "/app/files/3").Report.Should()
            .Contain("  4 addresses were dropped: 3 of '/app/files/:id' of the root application, in a signed-in area; 1 of '/app' of the root application, in a signed-in area.");

    [Theory]
    [InlineData(null, "the page in the list is null")]
    [InlineData("", "it is empty: ''")]
    [InlineData("https://www.example.com/about", "it does not start with '/' (an address is given from the site's root, without the site's own address): 'https://www.example.com/about'")]
    [InlineData("/sources//a", "it has an empty segment (two slashes that follow each other): '/sources//a'")]
    [InlineData("/sources/a\r", "it holds a control character (a line end, a tab) or ends with a space: '/sources/a\\u000D'")]
    [InlineData("/sources/a.b", "its last segment has a dot, and the backend answers such an address as a file's, never with a page: '/sources/a.b'")]
    [InlineData("/api/orders", "nothing below /api or /assets is an application's page: '/api/orders'")]
    [InlineData("/assets/generated", "nothing below /api or /assets is an application's page: '/assets/generated'")]
    [InlineData("/one/two/three", "the root application has no page there (only its route '/:..segments' takes the address, as it takes every other): '/one/two/three'")]
    [InlineData("/sales/refunds/1", "the frontend application 'sales' has no page there: '/sales/refunds/1'")]
    [InlineData("/old", "it is the address of a redirect; the page has the address the redirect leads to: '/old'")]
    public void Build_leaves_an_odd_address_out_and_says_why(string address, string expected)
    {
        //Act
        var site = new Site().With("/sources/a", address, "/sources/b");

        //Assert
        site.Listed("app").Skip(4).Should().Equal("/sources/a", "/sources/b");
        var heading = site.Report.IndexOf("Warning: 1 address the backend returned is left out. Correct it in ListPages, or do not return it:");
        heading.Should().BeGreaterThan(0);
        site.Report[heading + 1].Should().Be("  1 because " + expected);
    }

    [Fact]
    public void Build_takes_a_page_once_however_its_address_is_written()
    {
        //Act
        var site = new Site().With("/sources/a", "/sources/a/", "/sources/a?page=2", "/sources/%61", "/about", "/about/");

        //Assert
        site.Listed("app").Skip(4).Should().Equal("/sources/a");
        site.Report.Should().Contain("Warning: 4 addresses the backend returned are left out. Correct them in ListPages, or do not return them:");
        site.Report.Single(l => l.StartsWith("  4 because the same page is in the list before", StringComparison.Ordinal)).Should().EndWith(": '/sources/a/', '/sources/a?page=2', '/sources/%61' and 1 more");
    }

    [Fact]
    public void Build_keeps_the_report_short_whatever_the_number_and_length_of_the_addresses()
    {
        //Arrange
        var pages = Enumerable.Range(0, 70000).Select(i => new ReturnedPage(i % 2 == 0 ? $"/sources/{i}" : $"/sources/{new string('x', 5000)}{i}.html"));

        //Act
        var site = new Site().With(pages);

        //Assert
        site.Listed("app").Should().HaveCount(35004);
        site.Report.Should().Contain("Warning: 35000 addresses the backend returned are left out. Correct them in ListPages, or do not return them:");
        site.Report.Sum(l => l.Length).Should().BeLessThan(2000);
        site.Report.Should().Contain(l => l.EndsWith("xxx...' and 34997 more", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_lists_a_page_whose_address_only_the_sitemap_can_have()
    {
        //Act
        var site = new Site().With("/sources/a%2Fb");

        //Assert
        site.Listed("app").Should().Contain("/sources/a%2Fb");
        site.PreRendered("app").Should().NotContain("/sources/a%2Fb");
        site.Report.Should().Contain("Warning: 1 page cannot be prerendered and is served as without prerendering:");
    }

    [Fact]
    public void Build_says_which_addresses_belong_to_an_application_without_the_features_or_without_a_known_route_table()
    {
        //Act
        var site = new Site(salesIsKnown: false).With("/admin/users", "/admin/users/1", "/sales/orders/7", "/sources/a", "/a/b");

        //Assert
        site.List.Knows(site.Plan("sales")).Should().BeFalse();
        site.Report.Skip(1).Should().Equal(
            "  the root application: 6 for the sitemap, 5 to prerender.",
            "  the frontend application 'sales': not known, because its routes are not known to this build.",
            "  2 addresses are not used, because Sitemap and PreRender are off there: 2 of the frontend application 'admin'.",
            "  1 address is not used, because the routes there are not known to this build: 1 of the frontend application 'sales'.",
            "Warning: no page is known of this route with a dynamic segment, so none is prerendered:",
            "  '/drafts/:id' (Route::Draft) of the root application",
            $"  {Class} returned no address that leads there. Let ListPages return the addresses of the pages.",
            "  To leave the pages of such a route out on purpose, mark the route #[pre_render(off)].");
    }

    [Fact]
    public void Build_says_so_for_an_address_no_application_is_served_at()
        => new Site(hasRoot: false).With("/about", "/sales/orders/7").Report.Should().Contain("  1 because no application is served there (there is none at the site's root): '/about'");

    [Fact]
    public void Build_names_the_dynamic_routes_and_what_to_add_when_the_backend_has_no_class()
    {
        //Act
        var site = new Site().WithoutClass("Abstract is passed over: it is abstract");
        var report = string.Join('\n', site.Report);

        //Assert
        report.Should().Contain("Warning: no page is known of these routes with a dynamic segment, so none is in the sitemap or prerendered:\n"
            + "  '/sources/:id' (Route::Source) of the root application\n  '/drafts/:id' (Route::Draft) of the root application\n  '/:section/:page' (Route::Page) of the root application\n"
            + "  '/orders/:id' of the frontend application 'sales'\n"
            + "  The backend has no class that says which pages there are. Add one beside the data");
        report.Should().Contain("public sealed class SitePages : ISitePages").And.Contain("(Abstract is passed over: it is abstract.)");
        report.Should().EndWith("mark the route #[sitemap(leave_out)] and #[pre_render(off)].");
        report.Should().NotContain("files").And.NotContain("docs", "a signed-in route and a catch-all need no pages");
    }

    [Fact]
    public void Build_does_not_ask_for_the_pages_of_a_left_out_route_when_only_the_sitemap_is_on()
    {
        //Act
        var site = new Site(preRender: false).With("/sources/a", "/a/b", "/sales/orders/1");

        //Assert
        site.Report.Any(l => l.StartsWith("Warning:", StringComparison.Ordinal)).Should().BeFalse();
        site.PreRendered("app").Should().BeEmpty();
        site.Listed("app").Should().Equal("/", "/about", "/our-home", "/app/help", "/sources/a", "/a/b");
    }

    [Fact]
    public void Build_leaves_out_the_page_of_a_fixed_route_a_visitor_cannot_open()
    {
        //Arrange
        var home = new FrontendRouteTable(new[] { Route("/"), Route("/news.html"), Route("/api/help"), Route("/sales/first"), Route("/caf\u00E9"), Route("/:a/:b"), Route("/late/one"), Route("/:c/:d") });

        //Act
        var site = new Site(home: home).With("/x/y", "/sales/orders/1");

        //Assert
        site.Listed("app").Should().Equal("/", "/caf%C3%A9", "/x/y");
        site.Report.SkipWhile(l => !l.StartsWith("Warning:", StringComparison.Ordinal)).Should().Equal(
            "Warning: 3 pages of routes without a dynamic segment are left out, because a visitor who opens the address does not get the page. Give the route another address, or mark it #[sitemap(leave_out)] and #[pre_render(off)]:",
            "  1 because its last segment has a dot, and the backend answers such an address as a file's, never with a page: '/news.html'",
            "  1 because nothing below /api or /assets is an application's page: '/api/help'",
            "  1 because the addresses there belong to the frontend application 'sales': '/sales/first'");
    }

    [Fact]
    public void None_has_no_page_of_any_application()
    {
        //Arrange
        var plan = new Site().Plan("sales");

        //Assert
        SitePageList.None.Knows(plan).Should().BeFalse();
        SitePageList.None.PagesToList(plan).Should().BeEmpty();
        SitePageList.None.PagesToPreRender(plan).Should().BeEmpty();
    }
}
