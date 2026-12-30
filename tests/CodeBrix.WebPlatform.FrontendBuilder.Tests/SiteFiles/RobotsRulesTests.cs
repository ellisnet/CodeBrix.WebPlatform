using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SiteFiles;

/// <summary>
/// What the lines of <c>robots.txt</c> do, asked with a reader of the test project's own
/// (<see cref="RobotsReader"/>): which addresses a crawler may fetch, not how the lines look.
/// </summary>
public class RobotsRulesTests
{
    private const FrontendRouteMarking Include = FrontendRouteMarking.Include;
    private const FrontendRouteMarking LeaveOut = FrontendRouteMarking.LeaveOut;
    private const FrontendRouteMarking Disallow = FrontendRouteMarking.Disallow;

    /// <summary>What a page of any application loads, and addresses that belong to nobody's marked pages.</summary>
    private static readonly string[] NeverBlocked =
    {
        "/api/sources", "/api/sources/7?x=1", "/api/hubs/live/negotiate", "/assets/app-dxh1234.js", "/assets/app_bg-dxh1234.wasm", "/assets/fonts/Text.ttf",
        "/sales/assets/sales_bg-dxh1.wasm", "/admin/assets/admin-dxh1.js", "/favicon.ico", "/sitemap.xml", "/logo.png",
    };

    private static FrontendRouteDeclaration Route(string text, FrontendRouteMarking marking = FrontendRouteMarking.None) => new() { Text = text, Marking = marking };

    private static FrontendRouteTable Table(string[] signedIn, params FrontendRouteDeclaration[] routes) => new(routes, signedIn);

    private static RobotsRules Create(FrontendRouteTable home, FrontendRouteTable sales = null, FrontendRouteTable admin = null)
        => RobotsRules.Create(new FrontendApplicationSet(
            FrontendApplicationSet.FromNames(new[] { null, "sales", "admin" }),
            new Dictionary<string, FrontendRouteTable> { ["app"] = home, ["sales"] = sales, ["admin"] = admin }.Where(t => t.Value != null).ToDictionary(t => t.Key, t => t.Value)));

    private static RobotsReader Read(RobotsRules rules) => new("User-agent: *\n" + string.Join('\n', rules.Lines));

    private static void Check(RobotsRules rules, string[] blocked, string[] allowed)
    {
        var reader = Read(rules);
        rules.Problems.Should().BeEmpty();
        blocked.Where(reader.Allows).Should().BeEmpty("they are to be kept from crawlers");
        allowed.Concat(NeverBlocked).Where(a => !reader.Allows(a)).Should().BeEmpty("they are to stay open");
        foreach (var address in blocked.Concat(allowed).Concat(NeverBlocked))
        {
            reader.AllowsByTheFirstRule(address).Should().Be(reader.Allows(address), "the lines are in the order in which they count, also for " + address);
            rules.Allow(address.Replace("ö", "%C3%B6", StringComparison.Ordinal).Replace("ß", "%C3%9F", StringComparison.Ordinal)).Should().Be(reader.Allows(address), address);
        }
    }

    [Fact]
    public void public_pages_and_pages_left_out_give_no_line()
        => Create(Table(null, Route("/"), Route("/about"), Route("/sign-in", LeaveOut), Route("/sources/:id"), Route("/:..rest"))).Lines.Should().BeEmpty();

    [Fact]
    public void a_disallowed_page_is_exactly_that_page_with_and_without_a_query()
        => Check(
            Create(Table(null, Route("/"), Route("/search", Disallow), Route("/search-tips"), Route("/search/help"))),
            new[] { "/search", "/search?word=x", "/search?", "/search/", "/search/?word=x" },
            new[] { "/", "/search-tips", "/search-tips?x=1", "/searching", "/search/help", "/search/help/", "/research", "/en/search" });

    [Fact]
    public void a_signed_in_area_is_its_address_and_everything_below_it_and_nothing_beside_it()
        => Check(
            Create(Table(new[] { "/app" }, Route("/"), Route("/app"), Route("/app/files/:id"), Route("/app/help", Include), Route("/apple"))),
            new[] { "/app", "/app?tab=1", "/app/", "/app/files/7", "/app/files/7/x", "/app/unknown", "/app/help/more", "/app/helper" },
            new[] { "/", "/apple", "/apple/pie", "/app-store", "/app.html", "/app/help", "/app/help?topic=1", "/app/help/" });

    [Fact]
    public void a_disallowed_page_with_a_dynamic_segment_leaves_the_pages_above_beside_and_below_it_open()
        => Check(
            Create(Table(null, Route("/sources"), Route("/sources/new"), Route("/sources/:id", Disallow), Route("/sources/:id/notes"), Route("/sources-of-light"))),
            new[] { "/sources/7", "/sources/7?x=1", "/sources/7/", "/sources/7/?x=1", "/sources/newer", "/sources/ne", "/sources/a%2Fb" },
            new[] { "/sources", "/sources?x=1", "/sources/", "/sources/?x=1", "/sources/new", "/sources/new?x=1", "/sources/new/", "/sources/7/notes", "/sources/7/notes?x=1", "/sources/7/notes/", "/sources/7/notes/?x=1", "/sources-of-light", "/sources-of-light/" });

    [Fact]
    public void a_disallowed_page_with_a_dynamic_segment_in_the_middle_takes_one_segment_only()
        => Check(
            Create(Table(null, Route("/teams/new/edit"), Route("/teams/:team"), Route("/teams/:team/edit", Disallow), Route("/teams/:team/:part/edit"), Route("/teams/:team/:part"), Route("/docs/:page/raw", Disallow), Route("/docs/:..rest"))),
            new[] { "/teams/7/edit", "/teams/7/edit?x=1", "/teams/7/edit/", "/docs/a/raw", "/docs/a/raw/" },
            new[] { "/teams/7", "/teams/7/edits", "/teams/7/notes/edit", "/teams/7/notes/edit?x=1", "/teams/7/notes/edit/", "/teams/new/edit", "/teams/new/edit/", "/docs/a/b/raw", "/docs/a/b/c/raw", "/docs/raw" });

    [Fact]
    public void an_area_with_a_dynamic_segment_leaves_the_page_above_it_open()
        => Check(
            Create(Table(new[] { "/teams/:team", "/shops/:shop/back" }, Route("/teams"), Route("/teams/:team"), Route("/teams/:team/plan"), Route("/teams/:team/about", Include), Route("/shops/:shop"), Route("/shops/:shop/back"), Route("/shops/:shop/back/orders"), Route("/shops/:shop/:shelf/back"))),
            new[] { "/teams/7", "/teams/7?x=1", "/teams/7/", "/teams/7/plan", "/shops/7/back", "/shops/7/back?x=1", "/shops/7/back/orders" },
            new[] { "/teams", "/teams/", "/teams?x=1", "/teams/?x=1", "/teams/7/about", "/teams/7/about/", "/shops", "/shops/7", "/shops/7/", "/shops/7/backs", "/shops/7/top/back" });

    [Fact]
    public void an_included_page_with_a_dynamic_segment_opens_its_pages_only()
        => Check(
            Create(Table(new[] { "/app" }, Route("/app"), Route("/app/help"), Route("/app/help/drafts"), Route("/app/help/:topic", Include), Route("/app/help/:topic/edit"), Route("/app/guide/:..path", Include))),
            new[] { "/app", "/app/help", "/app/help/", "/app/help/?x=1", "/app/help/a/edit", "/app/help/a/edit/", "/app/help/drafts", "/app/help/drafts/", "/app/helpers" },
            new[] { "/app/help/a", "/app/help/a?x=1", "/app/help/a/", "/app/guide", "/app/guide/a/b", "/app/guide?x=1" });

    [Fact]
    public void a_disallowed_catch_all_is_everything_from_its_address_on_but_the_public_pages_below_it()
        => Check(
            Create(Table(null, Route("/docs/intro"), Route("/docs/:..path", Disallow), Route("/docs-of-old"))),
            new[] { "/docs", "/docs/", "/docs?x=1", "/docs/a", "/docs/a/b", "/docs/introduction", "/docs/intro/more" },
            new[] { "/docs/intro", "/docs/intro/", "/docs/intro?x=1", "/docs-of-old" });

    [Fact]
    public void a_whole_signed_in_root_application_never_becomes_a_bare_disallow()
    {
        //Arrange
        var home = Table(new[] { "/" }, Route("/"), Route("/orders/:id"), Route("/orders"), Route("/help", Include), Route("/api"), Route("/assets"), Route("/sales/x"), Route("/:..rest"));

        //Act
        var rules = Create(home, sales: Table(null, Route("/"), Route("/orders/:id")));

        //Assert
        rules.Lines.Select(l => l.Pattern).Should().NotContain("/").And.NotContain("/*");
        rules.Notes.Should().BeEmpty();
        Check(
            rules,
            new[] { "/", "/?x=1", "/orders", "/orders/", "/orders/7", "/orders/7/x" },
            new[] { "/help", "/help/", "/help?x=1", "/sales", "/sales/", "/sales/orders/7", "/sales/x", "/admin", "/admin/users", "/api", "/assets", "/images/logo.png" });
    }

    [Fact]
    public void a_whole_signed_in_root_application_can_have_a_public_start_page()
        => Check(
            Create(Table(new[] { "/" }, Route("/", Include), Route("/orders"))),
            new[] { "/orders", "/orders/7" },
            new[] { "/", "/?x=1", "/sales" });

    [Fact]
    public void a_whole_signed_in_named_application_leaves_its_files_and_the_other_applications_open()
        => Check(
            Create(Table(null, Route("/"), Route("/orders")), admin: Table(new[] { "/" }, Route("/"), Route("/users/:id"), Route("/users"), Route("/status", Include))),
            new[] { "/admin", "/admin/", "/admin?x=1", "/admin/?x=1", "/admin/users", "/admin/users/7" },
            new[] { "/", "/orders", "/users", "/users/7", "/administration", "/admin/status", "/admin/logo.png", "/admin/index.html" });

    [Fact]
    public void the_lines_of_every_application_are_below_its_own_name()
        => Check(
            Create(Table(null, Route("/search", Disallow)), Table(new[] { "/account" }, Route("/"), Route("/account")), Table(null, Route("/", Disallow), Route("/search"))),
            new[] { "/search", "/sales/account", "/sales/account/x", "/admin", "/admin/", "/admin?x=1" },
            new[] { "/", "/account", "/sales", "/sales/search", "/admin/search", "/sales/accounts" });

    [Fact]
    public void routes_that_no_visitor_can_reach_never_give_a_line()
        => Create(
            Table(new[] { "/api", "/sales" }, Route("/"), Route("/api/x"), Route("/sales/account"), Route("/assets/:file", Disallow), Route("/admin", Disallow)),
            Table(new[] { "/assets" }, Route("/assets/list")))
            .Lines.Should().BeEmpty();

    [Fact]
    public void an_area_that_starts_with_a_dynamic_segment_gives_no_line_and_a_note()
    {
        //Act
        var rules = Create(
            Table(new[] { "/:tenant/back" }, Route("/"), Route("/:tenant"), Route("/:tenant/back")),
            admin: Table(new[] { "/" }, Route("/users"), Route("/:section/:page")));

        //Assert
        rules.Notes.Should().HaveCount(2);
        rules.Notes[0].Should().StartWith("robots.txt has no line for '/:tenant/back' of the root application, which needs a signed-in user: the address starts with a dynamic segment");
        rules.Notes[1].Should().Contain("'/:section/:page' of the application 'admin'");
        Check(rules, new[] { "/admin/users" }, new[] { "/", "/acme", "/acme/back", "/admin/a/b", "/pricing" });
    }

    [Theory]
    [InlineData("/:page")]
    [InlineData("/:section/:page")]
    [InlineData("/:..rest")]
    public void a_disallowed_page_that_starts_with_a_dynamic_segment_is_refused_with_what_to_do(string route)
    {
        //Act
        var rules = Create(Table(null, Route("/"), Route(route, Disallow)));

        //Assert
        rules.Lines.Should().BeEmpty();
        rules.Problems.Should().ContainSingle().Which.Should().StartWith($"The route '{route}' of the root application is marked #[sitemap(disallow)], but its address starts with a dynamic segment.")
            .And.Contain($"('/pages{route}', for example)").And.Contain("#[sitemap(leave_out)]");
    }

    [Fact]
    public void text_that_means_something_in_a_pattern_or_is_not_ascii_is_encoded()
    {
        //Act
        var rules = Create(Table(null, Route("/a*b", Disallow), Route("/c$", Disallow), Route("/größe", Disallow), Route("/it's (x)", Disallow)));

        //Assert
        rules.Lines.Select(l => l.Pattern).Should().Contain(new[] { "/a%2Ab$", "/c%24$", "/gr%C3%B6%C3%9Fe$", "/it's%20(x)$" });
        Check(rules, new[] { "/a%2Ab", "/c%24", "/c%24?x", "/größe", "/größe/" }, new[] { "/aXb", "/c", "/cd" });
    }

    [Fact]
    public void the_same_routes_give_the_same_lines()
    {
        //Arrange
        FrontendRouteTable Home() => Table(new[] { "/app" }, Route("/app"), Route("/app/help", Include), Route("/search", Disallow));

        //Assert
        Create(Home()).Lines.Should().Equal(Create(Home()).Lines);
        Create(Home()).Lines.Select(l => l.ToString()).Should().Equal(
            "Allow: /app/help/$", "Allow: /app/help/?", "Allow: /app/help$", "Allow: /app/help?",
            "Disallow: /search/$", "Disallow: /search/?", "Disallow: /search$", "Disallow: /search?",
            "Disallow: /app$", "Disallow: /app/", "Disallow: /app?");
    }

    [Fact]
    public void a_route_with_more_combinations_than_are_tried_still_keeps_its_public_pages_open()
        => Check(
            Create(Table(null, Enumerable.Range(0, 40).Select(i => Route("/a/word" + i)).Append(Route("/a/:x/edit/:y/raw", Disallow)).Append(Route("/a/:p/:q/:r/:s")).Append(Route("/a/new/:q/top/:s")).ToArray())),
            new[] { "/a/7/edit/8/raw" },
            new[] { "/a/word3", "/a/7/edit/8/other", "/a/7/other/8/raw", "/a/7/8/9/raw", "/a/new/8/top/raw" });

    [Fact]
    public void a_large_route_enum_takes_no_noticeable_time()
    {
        //Arrange
        var routes = Enumerable.Range(0, 60).SelectMany(i => new[]
        {
            Route($"/area{i}/new", i % 3 == 0 ? Disallow : FrontendRouteMarking.None), Route($"/area{i}/:id/edit", Disallow), Route($"/area{i}/:id/:part"), Route($"/area{i}/:id"), Route($"/area{i}"),
        }).Append(Route("/:section/:page")).ToArray();
        var table = Table(new[] { "/area1", "/area2" }, routes);
        var watch = Stopwatch.StartNew();

        //Act
        var rules = Create(table);

        //Assert
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
        Check(rules, new[] { "/area1/x", "/area3/new", "/area59/7/edit" }, new[] { "/area4/new", "/area59/7/notes", "/area59", "/x/y" });
    }

    /// <summary>
    /// Many made-up route enums, with dynamic, catch-all and overlapping routes, against what the
    /// route table itself says of every address: a public page is never kept from a crawler.
    /// </summary>
    [Fact]
    public void no_public_page_of_any_route_table_is_ever_blocked()
    {
        //Arrange
        var random = new Random(20);
        var wrong = new List<string>();
        var (tables, blocked, missed) = (0, 0, 0);

        //Act
        for (var round = 0; round < 400; round++)
        {
            var routes = Enumerable.Range(0, random.Next(2, 9)).Select(_ => Text(random)).Append("/").Distinct().Select(t => (Text: t, Marking: (FrontendRouteMarking)random.Next(0, 4)))
                .Select(r => Route(r.Text, r.Text.StartsWith("/:", StringComparison.Ordinal) ? FrontendRouteMarking.None : r.Marking))
                .OrderBy(r => string.Join('/', r.Text.Split('/').Select(s => s.StartsWith(":..", StringComparison.Ordinal) ? "3" : s.StartsWith(':') ? "2" : "1")), StringComparer.Ordinal).ToArray();
            var areas = routes.Where(_ => random.Next(4) == 0).Select(r => r.Text).Where(t => !t.Contains(":..", StringComparison.Ordinal)).Concat(random.Next(8) == 0 ? new[] { "/" } : Array.Empty<string>()).ToArray();
            if (FrontendRouteTable.DescribeProblems(routes, areas).Count > 0)
            {
                continue;
            }

            tables++;
            var table = Table(areas, routes);
            var rules = Create(table);
            var reader = Read(rules);
            foreach (var address in Addresses())
            {
                var match = table.Match(address);
                var isPublic = match == null || match.Route.Robots == FrontendRobotsRule.AllowPage || (match.Route.Robots != FrontendRobotsRule.DisallowPage && !match.IsInSignedInArea);
                if (!reader.Allows(address))
                {
                    blocked++;
                    if (isPublic && match != null)
                    {
                        wrong.Add($"{address} with {string.Join(' ', routes.Select(r => $"{r.Text}={r.Marking}"))} signed in: {string.Join(' ', areas)}");
                    }
                }
                else if (!isPublic && rules.Notes.Count == 0)
                {
                    missed++;
                }
            }
        }

        //Assert
        tables.Should().BeGreaterThan(200);
        blocked.Should().BeGreaterThan(10_000);
        missed.Should().BeLessThan(blocked / 100, "what is marked is kept from crawlers but for rare tangles of dynamic routes");
        wrong.Take(5).Should().BeEmpty();
    }

    private static string Text(Random random)
        => "/" + string.Join('/', Enumerable.Range(0, random.Next(1, 5)).Select(i => random.Next(i == 0 ? 8 : 5) switch { 0 => ":x" + i, 1 when i == 3 => ":..rest", var n => new[] { "a", "bb" }[n % 2] }));

    private static IEnumerable<string> Addresses()
    {
        var words = new[] { "a", "bb", "other" };
        yield return "/";
        yield return "/?q=1";
        var level = new List<string> { string.Empty };
        for (var depth = 0; depth < 5; depth++)
        {
            level = level.SelectMany(a => words.Select(w => a + "/" + w)).ToList();
            foreach (var address in level.SelectMany(a => new[] { a, a + "/", a + "?q=1", a + "/?q=1" }))
            {
                yield return address;
            }
        }
    }
}
