using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SiteFiles;

/// <summary>
/// The files of the whole site after every kind of build, for a site with a root application and
/// the applications "sales" and "admin". The builds are made as <see cref="PlatformFrontend"/>
/// makes them, with made-up sites in the place of dx's; a real one is in
/// <see cref="PlatformFrontendDxBuildTests"/>.
/// </summary>
public class SiteFilesStepTests
{
    private static readonly SitemapLimits Small = new(3, 100_000, 60, 5);

    private static FrontendRouteDeclaration Route(string text, FrontendRouteMarking marking = FrontendRouteMarking.None) => new() { Text = text, Marking = marking };

    /// <summary>A backend folder and the builds made into it.</summary>
    private sealed class Site : IDisposable
    {
        private readonly TempFolder _folder = new();
        private IReadOnlyDictionary<string, FrontendRouteTable> _recorded = new Dictionary<string, FrontendRouteTable>();

        public Site()
        {
            foreach (var name in new[] { "app", "sales", "admin" })
            {
                _folder.Write($"sites/{name}/index.html", name);
                _folder.Write($"sites/{name}/assets/{name}.js", name);
                Tables[name] = new FrontendRouteTable(new[] { Route("/"), Route("/pages/:id"), Route("/search", FrontendRouteMarking.Disallow) });
            }
        }

        public bool RobotsTxt { get; set; } = true;

        public bool Sitemap { get; set; } = true;

        /// <summary>The applications with a sitemap when <see cref="Sitemap"/> is on.</summary>
        public HashSet<string> Listed { get; } = new() { "app", "sales", "admin" };

        public Dictionary<string, FrontendRouteTable> Tables { get; } = new();

        /// <summary>How many pages the backend returns for <c>/pages/:id</c> of an application.</summary>
        public Dictionary<string, int> PageCounts { get; } = new() { ["app"] = 1, ["sales"] = 1, ["admin"] = 1 };

        public SitemapLimits Limits { get; set; } = Small;

        public FrontendCompression Compression { get; set; } = FrontendCompression.None;

        public List<string> Output { get; } = new();

        public string Built => _folder.Combine("backend/frontend-built");

        public string Read(string file) => File.ReadAllText(Path.Combine(Built, file));

        public void Write(string file, string text) => _folder.Write(file, text);

        /// <summary>Every file at the top of the built frontend folder but those every build writes there.</summary>
        public IEnumerable<string> Top => Directory.EnumerateFiles(Built).Select(Path.GetFileName).Where(n => n is not (".gitignore" or "index.html" or "codebrix-frontends.toml")).OrderBy(n => n, StringComparer.Ordinal);

        public IEnumerable<string> Index => XDocument.Load(Path.Combine(Built, "sitemap.xml")).Root.Elements().Select(e => e.Value);

        public IEnumerable<string> Addresses(string file) => XDocument.Load(Path.Combine(Built, file)).Root.Elements().Select(e => e.Elements().First().Value);

        /// <summary>A build of one application, or of all.</summary>
        public FrontendSiteFiles Build(string application = null, bool isDebug = false)
        {
            Output.Clear();
            var options = new PlatformFrontendOptions { RobotsTxt = RobotsTxt, Sitemap = Sitemap, BaseUrl = "https://www.example.com" };
            foreach (var name in Tables.Keys)
            {
                options.Applications.Add(new FrontendApplicationOptions { Name = name == "app" ? null : name, FrontendDirectory = name, Sitemap = Listed.Contains(name) ? null : false });
            }

            var settings = SiteSettings.Create(options, ProjectFileSettings.None);
            var plans = ApplicationPlan.Create(options, settings);
            var features = isDebug ? SiteFeatures.None : new SiteFeatures(settings);
            var tables = plans.Where(p => features.NeedingRouteTable(p).Count > 0)
                .Select(p => (p.Application.Name, Table: application == null || p.Application.Name == application ? Tables[p.Application.Name] : _recorded.GetValueOrDefault(p.Application.Name)))
                .Where(t => t.Table != null).ToDictionary(t => t.Name, t => t.Table);
            var applications = new FrontendApplicationSet(plans.Select(p => p.Application), tables);
            var pages = !features.AnySitemap ? SitePageList.None : new SitePageListBuilder(applications, plans, features, _ => { })
                .Build(new[] { "SitePages" }, Array.Empty<string>(), PageCounts.SelectMany(c => Enumerable.Range(1, c.Value).Select(i => new ReturnedPage((c.Key == "app" ? string.Empty : "/" + c.Key) + "/pages/" + i))));

            string SiteOf(string name) => _folder.Combine("sites/" + name);
            var step = SiteFilesStep.Prepare(applications, plans, features, pages, Built, application is null or "app" ? SiteOf("app") : null, Limits, Output.Add);
            if (application == null)
            {
                BuiltFrontendWriter.Write(Built, plans.Select(p => (p.Application, SiteOf(p.Application.Name))).ToList(), tables);
            }
            else
            {
                BuiltFrontendWriter.WriteOne(Built, applications, applications.Find(application), SiteOf(application), step.KeptFiles);
            }

            _recorded = tables;
            return step.Write(Compression, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".txt", ".xml" }, TestContext.Current.CancellationToken);
        }

        /// <summary>Forgets the recorded route tables, as if the manifest had been lost.</summary>
        public void ForgetRouteTables() => _recorded = new Dictionary<string, FrontendRouteTable>();

        public void Dispose() => _folder.Dispose();
    }

    private static string Snapshot(Site site) => string.Join('\n', site.Top.Select(f => f + "\n" + site.Read(f)));

    [Fact]
    public void a_full_build_writes_the_complete_set()
    {
        //Arrange
        using var site = new Site();
        site.PageCounts["app"] = 5;

        //Act
        var result = site.Build();

        //Assert
        site.Top.Should().Equal("robots.txt", "sitemap-admin.xml", "sitemap-app-2.xml", "sitemap-app.xml", "sitemap-sales.xml", "sitemap.xml");
        site.Index.Should().Equal(new[] { "app", "app-2", "sales", "admin" }.Select(n => $"https://www.example.com/sitemap-{n}.xml"));
        site.Addresses("sitemap-app.xml").Concat(site.Addresses("sitemap-app-2.xml")).Should().Equal(new[] { "", "pages/1", "pages/2", "pages/3", "pages/4", "pages/5" }.Select(a => "https://www.example.com/" + a));
        site.Addresses("sitemap-sales.xml").Should().Equal("https://www.example.com/sales", "https://www.example.com/sales/pages/1");
        var robots = new RobotsReader(site.Read("robots.txt"));
        robots.Sitemaps.Should().Equal("https://www.example.com/sitemap.xml");
        new[] { "/search", "/sales/search", "/admin/search?q=1" }.Any(robots.Allows).Should().BeFalse();
        new[] { "/", "/sales", "/api/x", "/assets/x.js", "/sales/assets/x.js" }.All(robots.Allows).Should().BeTrue();

        result.RobotsTxtFile.Should().Be(Path.Combine(site.Built, "robots.txt"));
        result.RobotsTxtRules.Should().HaveCount(12).And.Contain("Disallow: /search$");
        result.SitemapFile.Should().Be(Path.Combine(site.Built, "sitemap.xml"));
        result.Sitemaps.Select(s => s.ToString()).Should().Equal(new[] { "app.xml 3 addresses", "app-2.xml 3 addresses", "sales.xml 2 addresses", "admin.xml 2 addresses" }.Select(s => Path.Combine(site.Built, "sitemap-" + s)));
        result.RemovedFiles.Should().BeEmpty();
        site.Output.Should().Equal(
            "Wrote robots.txt: 12 lines from the markings of the routes, and the address of the sitemap.",
            "Wrote sitemap.xml, which names 4 files:",
            "  sitemap-app.xml to sitemap-app-2.xml: 6 addresses.",
            "  sitemap-sales.xml: 2 addresses.",
            "  sitemap-admin.xml: 2 addresses.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("app")]
    [InlineData("sales")]
    public void every_kind_of_release_build_gives_the_same_files_byte_for_byte(string application)
    {
        //Arrange
        using var site = new Site();
        site.Build();
        var before = Snapshot(site);

        //Act
        var result = site.Build(application);

        //Assert
        Snapshot(site).Should().Be(before);
        result.RemovedFiles.Should().BeEmpty();
    }

    [Fact]
    public void a_build_of_one_application_brings_the_others_pages_and_markings_up_to_date_too()
    {
        //Arrange
        using var site = new Site();
        site.Build();
        site.PageCounts["app"] = 2;
        site.Tables["sales"] = new FrontendRouteTable(new[] { Route("/"), Route("/secret", FrontendRouteMarking.Disallow) });

        //Act
        site.Build("sales");

        //Assert
        site.Addresses("sitemap-app.xml").Should().HaveCount(3);
        site.Addresses("sitemap-sales.xml").Should().Equal("https://www.example.com/sales");
        var robots = new RobotsReader(site.Read("robots.txt"));
        new[] { "/search", "/sales/secret", "/admin/search" }.Any(robots.Allows).Should().BeFalse();
        robots.Allows("/sales/search").Should().BeTrue();
    }

    [Theory]
    [InlineData("sales")]
    [InlineData("app")]
    public void the_sitemap_files_of_an_application_whose_routes_are_not_known_stay_as_they_are(string built)
    {
        //Arrange
        using var site = new Site { Compression = FrontendCompression.Gzip };
        site.PageCounts["admin"] = 60;
        site.Limits = Small with { Addresses = 40, Files = 10 };
        site.Build();
        var (first, second) = (site.Read("sitemap-admin.xml"), site.Read("sitemap-admin-2.xml"));
        site.ForgetRouteTables();
        site.PageCounts["admin"] = 1;

        //Act
        var result = site.Build(built);

        //Assert
        site.Read("sitemap-admin.xml").Should().Be(first);
        site.Read("sitemap-admin-2.xml").Should().Be(second);
        site.Top.Should().Contain(new[] { "sitemap-admin.xml.gz", "sitemap-admin-2.xml.gz" });
        site.Index.Should().Contain(new[] { "https://www.example.com/sitemap-admin.xml", "https://www.example.com/sitemap-admin-2.xml" }).And.Contain($"https://www.example.com/sitemap-{built}.xml");
        result.Sitemaps.Where(s => s.ApplicationName == "admin").Select(s => s.AddressCount).Should().HaveCount(2).And.OnlyContain(c => c == null);
        site.Output.Should().Contain("  sitemap-admin.xml to sitemap-admin-2.xml: left as an earlier build wrote it, because the routes of the application are not known to this build.");
        site.Output[0].Should().Contain("It has nothing of").And.Contain("the frontend application 'admin'");
    }

    [Fact]
    public void an_application_that_was_never_built_is_simply_not_there_yet()
    {
        //Arrange
        using var site = new Site();

        //Act
        site.Build("sales");

        //Assert
        site.Top.Should().Equal("robots.txt", "sitemap-sales.xml", "sitemap.xml");
        site.Index.Should().Equal("https://www.example.com/sitemap-sales.xml");
        new RobotsReader(site.Read("robots.txt")).Allows("/sales/search").Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("app")]
    [InlineData("sales")]
    public void files_that_are_no_longer_wanted_are_removed_with_their_copies(string application)
    {
        //Arrange
        using var site = new Site { Compression = FrontendCompression.Gzip };
        site.PageCounts["app"] = 60;
        site.Limits = Small with { Addresses = 40, Files = 10 };
        site.Build();
        var before = site.Top.ToList();
        site.PageCounts["app"] = 1;
        site.Listed.Remove("admin");
        site.RobotsTxt = false;

        //Act
        var result = site.Build(application);

        //Assert
        before.Should().Contain(new[] { "robots.txt.gz", "sitemap-app-2.xml.gz", "sitemap-app.xml.gz" });
        site.Top.Where(f => !f.EndsWith(".gz", StringComparison.Ordinal)).Should().Equal("sitemap-app.xml", "sitemap-sales.xml", "sitemap.xml");
        site.Top.Where(f => f.EndsWith(".gz", StringComparison.Ordinal)).Should().OnlyContain(f => File.Exists(Path.Combine(site.Built, f.Substring(0, f.Length - 3))));
        result.RemovedFiles.Should().Equal("robots.txt", "sitemap-admin.xml", "sitemap-app-2.xml");
        result.RobotsTxtFile.Should().BeNull();
        site.Output.Should().Contain("Removed robots.txt, sitemap-admin.xml, sitemap-app-2.xml of an earlier build.");
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("app", true)]
    [InlineData("sales", true)]
    [InlineData(null, false)]
    [InlineData("app", false)]
    [InlineData("sales", false)]
    public void a_debug_build_and_a_build_with_the_features_off_write_nothing_and_remove_the_old_files_only(string application, bool isDebug)
    {
        //Arrange
        using var site = new Site { Compression = FrontendCompression.BrotliAndGzip };
        site.Build();
        (site.RobotsTxt, site.Sitemap) = (isDebug, isDebug);

        //Act
        var result = site.Build(application, isDebug);

        //Assert
        site.Top.Should().BeEmpty();
        File.Exists(Path.Combine(site.Built, "index.html")).Should().BeTrue();
        result.RobotsTxtFile.Should().BeNull();
        result.SitemapFile.Should().BeNull();
        result.Sitemaps.Should().BeEmpty();
        result.RemovedFiles.Should().Equal("robots.txt", "sitemap-admin.xml", "sitemap-app.xml", "sitemap-sales.xml", "sitemap.xml");
    }

    [Fact]
    public void files_of_the_same_names_that_the_build_did_not_write_are_never_removed()
    {
        //Arrange
        using var site = new Site { RobotsTxt = false, Sitemap = false };
        site.Write("sites/app/robots.txt", "User-agent: *\nDisallow: /own\n");
        site.Write("sites/app/robots.txt.gz", "a copy");
        site.Write("sites/app/sitemap-old.xml", "<urlset/>");
        site.Build();

        //Act
        var results = new[] { site.Build("sales"), site.Build("sales", isDebug: true), site.Build("app", isDebug: true), site.Build() };

        //Assert
        site.Top.Should().Equal("robots.txt", "robots.txt.gz", "sitemap-old.xml");
        site.Read("robots.txt").Should().Contain("/own");
        results.SelectMany(r => r.RemovedFiles).Should().BeEmpty();
        site.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("robots.txt", null, "RobotsTxt is on, so the build writes the site's file of that name itself")]
    [InlineData("sitemap.xml", "app", "Sitemap is on, so the build writes the site's files of that kind itself")]
    [InlineData("Sitemap_news.XML", null, "Sitemap is on")]
    public void a_file_of_the_root_applications_own_stops_the_build_that_would_write_it_and_nothing_is_touched(string file, string application, string expected)
    {
        //Arrange
        using var site = new Site();
        site.Build();
        var before = Snapshot(site);
        site.Write("sites/app/" + file, "my own");

        //Act
        Action act = () => site.Build(application);

        //Assert
        act.Should().Throw<FrontendBuildException>().Which.Message.Should().StartWith($"The site of the root application has a file '{file}' of its own, and ").And.Contain(expected).And.Contain("Remove the file from the frontend's public folder");
        Snapshot(site).Should().Be(before);
    }

    [Fact]
    public void a_file_of_the_root_applications_own_is_no_clash_with_the_other_feature()
    {
        //Arrange
        using var site = new Site { RobotsTxt = false };
        site.Write("sites/app/robots.txt", "my own");

        //Act
        site.Build();
        site.Build("sales");

        //Assert
        site.Read("robots.txt").Should().Be("my own");
        site.Top.Should().Contain("sitemap.xml");
    }

    [Fact]
    public void a_foreign_file_in_the_built_frontend_folder_stops_a_build_of_another_application()
    {
        //Arrange
        using var site = new Site { RobotsTxt = false, Sitemap = false };
        site.Write("sites/app/robots.txt", "my own");
        site.Build();
        site.RobotsTxt = true;

        //Act
        Action act = () => site.Build("sales");

        //Assert
        act.Should().Throw<FrontendBuildException>().Which.Message.Should().Contain("robots.txt' was not written by the build's RobotsTxt, which is on now.").And.Contain("remove it there and build every application").And.Contain("WriteBuiltFile");
        site.Read("robots.txt").Should().Be("my own");
    }

    [Fact]
    public void a_file_in_a_named_applications_site_is_never_a_clash()
    {
        //Arrange
        using var site = new Site();
        site.Write("sites/sales/robots.txt", "nobody reads it there");

        //Act
        site.Build();

        //Assert
        site.Read("sales/robots.txt").Should().Be("nobody reads it there");
    }

    [Fact]
    public void robots_txt_alone_has_no_sitemap_line()
    {
        //Arrange
        using var site = new Site { Sitemap = false };

        //Act
        site.Build();

        //Assert
        site.Top.Should().Equal("robots.txt");
        site.Read("robots.txt").Should().NotContain("Sitemap:");
    }

    [Fact]
    public void robots_txt_without_a_marking_allows_everything()
    {
        //Arrange
        using var site = new Site();
        foreach (var name in site.Tables.Keys.ToList())
        {
            site.Tables[name] = new FrontendRouteTable(new[] { Route("/"), Route("/sign-in", FrontendRouteMarking.LeaveOut) });
        }

        //Act
        site.Build();

        //Assert
        site.Read("robots.txt").Should().Be($"# {SiteFileNames.Mark}\n# Everything is allowed.\nUser-agent: *\nDisallow:\n\nSitemap: https://www.example.com/sitemap.xml\n");
        site.Output[0].Should().Be("Wrote robots.txt: everything is allowed, and the address of the sitemap.");
    }

    [Fact]
    public void disallow_without_robots_txt_only_leaves_out_and_the_build_says_so()
    {
        //Arrange
        using var site = new Site { RobotsTxt = false };
        site.Listed.Remove("admin");

        //Act
        site.Build();

        //Assert
        site.Top.Should().NotContain("robots.txt");
        site.Addresses("sitemap-app.xml").Should().NotContain(a => a.Contains("search", StringComparison.Ordinal));
        site.Output[0].Should().Be("Note: '/search' of the root application, '/search' of the frontend application 'sales' are marked #[sitemap(disallow)], which without robots.txt only leaves them out of the sitemap, as #[sitemap(leave_out)] does. Set RobotsTxt to keep crawlers away as well.");
    }

    [Fact]
    public void an_application_without_a_page_gets_no_file()
    {
        //Arrange
        using var site = new Site();
        site.Tables["sales"] = new FrontendRouteTable(new[] { Route("/", FrontendRouteMarking.LeaveOut) });

        //Act
        site.Build();

        //Assert
        site.Top.Should().NotContain("sitemap-sales.xml");
        site.Index.Should().HaveCount(2);
    }

    [Fact]
    public void a_site_without_any_page_to_list_gets_no_sitemap_and_a_warning()
    {
        //Arrange
        using var site = new Site();
        site.Build();
        foreach (var name in site.Tables.Keys.ToList())
        {
            site.Tables[name] = new FrontendRouteTable(new[] { Route("/", FrontendRouteMarking.LeaveOut) });
        }

        //Act
        var result = site.Build();

        //Assert
        site.Top.Should().Equal("robots.txt");
        site.Read("robots.txt").Should().NotContain("Sitemap:");
        result.SitemapFile.Should().BeNull();
        site.Output.Should().Contain("Warning: no sitemap.xml was written, because no application has a page to list and a sitemap must name at least one.");
    }

    [Fact]
    public void a_marking_that_robots_txt_cannot_say_stops_the_build_only_when_it_is_written()
    {
        //Arrange
        using var site = new Site();
        site.Tables["app"] = new FrontendRouteTable(new[] { Route("/"), Route("/:page", FrontendRouteMarking.Disallow) });

        //Act
        Action act = () => site.Build();

        //Assert
        act.Should().Throw<FrontendBuildException>().Which.Message.Should().StartWith("The route '/:page' of the root application is marked #[sitemap(disallow)]");
        Directory.Exists(site.Built).Should().BeFalse();
        site.RobotsTxt = false;
        act.Should().NotThrow();
    }

    [Fact]
    public void an_address_that_is_too_long_stops_the_build_before_anything_is_touched()
    {
        //Arrange
        using var site = new Site();
        site.Build();
        var before = Snapshot(site);
        site.Tables["sales"] = new FrontendRouteTable(new[] { Route("/"), Route("/" + new string('x', 60 - "https://www.example.com/sales/".Length)) });

        //Act
        Action act = () => site.Build();

        //Assert
        act.Should().Throw<FrontendBuildException>().Which.Message.Should()
            .StartWith("An address is too long for a sitemap: complete with https://www.example.com, an address must have fewer than 60 characters. Give the page a shorter address, or leave it out")
            .And.Contain("1 because it is in the frontend application 'sales': 'https://www.example.com/sales/xxx");
        Snapshot(site).Should().Be(before);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void more_files_than_an_index_can_name_stop_the_build(int files, bool stops)
    {
        //Arrange
        using var site = new Site();
        site.PageCounts["app"] = ((files - 2) * 3) - 1;

        //Act
        Action act = () => site.Build();

        //Assert
        if (stops)
        {
            act.Should().Throw<FrontendBuildException>().Which.Message.Should().StartWith("The site needs more than 5 sitemap files, the most a sitemap index can name; the limit is reached in the frontend application 'admin'.").And.Contain("Let ListPages return fewer pages");
        }
        else
        {
            act.Should().NotThrow();
            site.Index.Should().HaveCount(5);
        }
    }

    [Fact]
    public void the_copies_are_the_ones_the_build_makes_and_an_old_one_never_stays()
    {
        //Arrange
        using var site = new Site { Compression = FrontendCompression.BrotliAndGzip };
        var first = site.Build();
        site.Compression = FrontendCompression.None;

        //Act
        using (var gzip = new GZipStream(File.OpenRead(Path.Combine(site.Built, "sitemap-app.xml.gz")), CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip, Encoding.UTF8))
        {
            reader.ReadToEnd().Should().Be(site.Read("sitemap-app.xml"));
        }

        var second = site.Build("sales");

        //Assert
        first.Compression.Files.Select(f => f.Path).Should().Equal("robots.txt", "sitemap-admin.xml", "sitemap-app.xml", "sitemap-sales.xml", "sitemap.xml");
        first.Compression.BrotliFileCount.Should().BeGreaterThan(3);
        second.Compression.Files.Should().BeEmpty();
        site.Top.Should().Equal("robots.txt", "sitemap-admin.xml", "sitemap-app.xml", "sitemap-sales.xml", "sitemap.xml");
    }

    [Fact]
    public void files_below_a_marked_address_that_a_public_page_may_show_are_named()
    {
        //Arrange
        using var site = new Site();
        site.Write("backend/wwwroot/account/logo.png", "a picture");
        site.Write("backend/wwwroot/images/logo.png", "a picture");
        site.Write("sites/app/search/index.html", "a page");
        site.Tables["app"] = new FrontendRouteTable(new[] { Route("/"), Route("/account") }, new[] { "/account" });

        //Act
        site.Build();

        //Assert
        site.Output.Should().Contain("Warning: robots.txt keeps crawlers from a file. A public page that shows one is read without it; put such files into the frontend's assets, or into a folder that is no route's:");
        site.Output.Should().ContainSingle(l => l.Contains("logo.png", StringComparison.Ordinal)).Which.Should().EndWith(": '/account/logo.png'");
    }

    /// <summary>The checks are made without a built frontend folder too, so that a mistake shows.</summary>
    [Fact]
    public void Prepare_checks_without_a_built_frontend_folder()
    {
        //Arrange
        var options = new PlatformFrontendOptions { FrontendDirectory = "home", RobotsTxt = true };
        var settings = SiteSettings.Create(options, ProjectFileSettings.None);
        var plans = ApplicationPlan.Create(options, settings);
        var applications = new FrontendApplicationSet(plans.Select(p => p.Application), new Dictionary<string, FrontendRouteTable> { ["app"] = new(new[] { Route("/:page", FrontendRouteMarking.Disallow) }) });

        //Act
        Action act = () => SiteFilesStep.Prepare(applications, plans, new SiteFeatures(settings), SitePageList.None, null, null, SitemapLimits.Protocol, _ => { });

        //Assert
        act.Should().Throw<FrontendBuildException>();
    }
}
