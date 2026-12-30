using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Sizes;
using CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using CodeBrix.WebPlatform.FrontendBuilder.Tools;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests;

/// <summary>
/// One REAL build of a small Dioxus frontend with the dx adopted for this machine
/// (native_libraries/&lt;rid&gt;/), the platform's crates and the packaged Tailwind, into a backend
/// project folder. OPT-IN: dx compiles Dioxus for WebAssembly (minutes), so the tests run only
/// when the environment variable <see cref="OptInVariable"/> is "1"; otherwise they are skipped
/// with the reason. The builds are made once for the class (<see cref="BuiltFrontendFixture"/>,
/// <see cref="SplitFrontendFixture"/> for bundle splitting, and <see cref="RouteTableFixture"/>,
/// release builds, for the route table, and <see cref="PreRenderFixture"/> for prerendered pages). <see cref="DxFolderVariable"/>
/// names another folder with dx and wasm-bindgen to build with, for a dx not yet adopted.
/// </summary>
public class PlatformFrontendDxBuildTests : IClassFixture<PlatformFrontendDxBuildTests.BuiltFrontendFixture>, IClassFixture<PlatformFrontendDxBuildTests.SplitFrontendFixture>, IClassFixture<PlatformFrontendDxBuildTests.RouteTableFixture>, IClassFixture<PlatformFrontendDxBuildTests.PreRenderFixture>
{
    /// <summary>The variable that switches these tests on.</summary>
    public const string OptInVariable = "CODEBRIX_WEBPLATFORM_DX_BUILD_TESTS";

    /// <summary>
    /// The variable that names a folder holding the dx and wasm-bindgen to build with instead of
    /// the adopted ones (native_libraries/&lt;rid&gt;/): a freshly built dx before it is adopted.
    /// </summary>
    public const string DxFolderVariable = "CODEBRIX_WEBPLATFORM_DX_BUILD_TESTS_DX_FOLDER";

    private readonly BuiltFrontendFixture _built;

    private readonly SplitFrontendFixture _split;

    private readonly RouteTableFixture _routes;

    private readonly PreRenderFixture _pages;

    public PlatformFrontendDxBuildTests(BuiltFrontendFixture built, SplitFrontendFixture split, RouteTableFixture routes, PreRenderFixture pages)
    {
        _built = built;
        _split = split;
        _routes = routes;
        _pages = pages;
    }

    private void SkipUnlessRoutesBuilt()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(OptInVariable) == "1", $"A real dx build takes minutes; set {OptInVariable}=1 to run it.");
        Assert.SkipWhen(_routes.SkipReason != null, _routes.SkipReason ?? string.Empty);
        if (_routes.Failure != null)
        {
            throw new InvalidOperationException("The build failed: " + _routes.Failure.Message, _routes.Failure);
        }
    }

    private void SkipUnlessPreRendered()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(OptInVariable) == "1", $"Set {OptInVariable}=1 to build a frontend with dx (minutes).");
        if (_pages.SkipReason != null)
        {
            Assert.Skip(_pages.SkipReason);
        }

        if (_pages.Failure != null)
        {
            throw new InvalidOperationException("The build failed: " + _pages.Failure.Message, _pages.Failure);
        }
    }

    private void SkipUnlessSplitBuilt()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(OptInVariable) == "1", $"A real dx build takes minutes; set {OptInVariable}=1 to run it.");
        Assert.SkipWhen(_split.SkipReason != null, _split.SkipReason ?? string.Empty);
        if (_split.Failure != null)
        {
            if (_split.Failure.Message.Contains("the dx program does not match this library", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The split build tests need a dx with the shared-chunk options (dioxus-cli patch 0011 and splitter patch 0007): the dx they ran with does not report its shared chunks, so it predates them. "
                    + $"Adopt the rebuilt dx into native_libraries/, or name its folder in {DxFolderVariable}. dx said: " + _split.Failure.Message,
                    _split.Failure);
            }

            throw new InvalidOperationException("The split build failed: " + _split.Failure.Message, _split.Failure);
        }
    }

    private void SkipUnlessBuilt()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(OptInVariable) == "1", $"A real dx build takes minutes; set {OptInVariable}=1 to run it.");
        Assert.SkipWhen(_built.SkipReason != null, _built.SkipReason ?? string.Empty);
        if (_built.Failure != null)
        {
            throw new InvalidOperationException("The build failed: " + _built.Failure.Message, _built.Failure);
        }
    }

    [Fact]
    public void BuildAsync_writes_the_site_into_frontend_built_of_the_backend_project_folder()
    {
        SkipUnlessBuilt();

        //Arrange
        var built = _built.Folder.Combine("backend/" + BuiltFrontend.FolderName);

        //Assert
        _built.Result.BuiltFrontendDirectory.Should().Be(built);
        _built.Result.BuiltApplicationDirectory.Should().Be(built);
        _built.Result.BuiltFileCount.Should().BeGreaterThan(0);
        File.Exists(Path.Combine(built, "index.html")).Should().BeTrue();
        Directory.EnumerateFiles(built, "*.wasm", SearchOption.AllDirectories).Should().NotBeEmpty();
        File.ReadAllText(Path.Combine(built, FrontendManifest.FileName)).Should().Be(FrontendManifestWriter.Create(FrontendApplicationSet.SingleDefault));
        File.ReadAllText(Path.Combine(built, BuildOutputFolder.IgnoreFileName)).Should().Be(BuildOutputFolder.IgnoreFileText);
        Directory.Exists(_built.Folder.Combine("backend/wwwroot")).Should().BeFalse("the build never writes the developer's wwwroot");
        _built.Result.Compression.Compression.Should().Be(FrontendCompression.None, "a debug build is not compressed by default");
        Directory.EnumerateFiles(built, "*.br", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Fact]
    public void BuildAsync_leaves_the_target_folder_ignoring_itself()
    {
        SkipUnlessBuilt();

        //Assert
        File.ReadAllText(_built.Folder.Combine("frontend/target/.gitignore")).Should().Be(BuildOutputFolder.IgnoreFileText);
        File.Exists(_built.Folder.Combine("frontend/.gitignore")).Should().BeFalse();
    }

    /// <summary>
    /// NEEDS THE PATCHED dx (brief 3.1: dx's default Tailwind output assets/generated/tailwind.css).
    /// With a dx that still writes assets/tailwind.css this fails: the class added after
    /// materializing is missing from assets/generated/tailwind.css, and assets/tailwind.css
    /// appears in the developer's assets folder.
    /// </summary>
    [Fact]
    public void the_dx_build_writes_the_tailwind_stylesheet_into_assets_generated_and_nothing_into_assets()
    {
        SkipUnlessBuilt();

        //Assert
        File.ReadAllText(_built.Folder.Combine("frontend/assets/generated/tailwind.css")).Should().Contain(".text-fuchsia-900", "dx regenerates the stylesheet during the build");
        File.ReadAllText(_built.Folder.Combine("frontend/assets/generated/.gitignore")).Should().Be(BuildOutputFolder.IgnoreFileText);
        Directory.GetFileSystemEntries(_built.Folder.Combine("frontend/assets")).Select(Path.GetFileName).Should().Equal("generated");
    }

    /// <summary>
    /// dx runs Tailwind before it compiles, and Tailwind scans every folder that does not ignore
    /// itself: BuildAsync writes target/.gitignore BEFORE dx starts, so what lies in target/ never
    /// reaches the stylesheet (the fixture removes that file after materializing and puts a class
    /// name into target/).
    /// </summary>
    [Fact]
    public void BuildAsync_keeps_whatever_lies_in_the_target_folder_out_of_the_stylesheet()
    {
        SkipUnlessBuilt();

        //Act
        var css = Directory.EnumerateFiles(_built.Result.BuiltApplicationDirectory, "tailwind*.css", SearchOption.AllDirectories).Single();

        //Assert
        File.ReadAllText(css).Should().Contain(".text-fuchsia-900");
        File.ReadAllText(css).Should().NotContain(".text-lime-300", "target/ ignores itself before dx runs Tailwind");
        File.ReadAllText(_built.Folder.Combine("frontend/target/.gitignore")).Should().Be(BuildOutputFolder.IgnoreFileText);
    }

    [Fact]
    public void BuildAsync_reports_the_compiler_warnings_that_dx_only_logs()
    {
        SkipUnlessBuilt();

        //Assert
        _built.Result.CompilerWarnings.Should().ContainSingle()
            .Which.Should().StartWith("warning: function `unused_helper` is never used\n");
        // The compiler writes the path with the platform's separator: src\main.rs on Windows.
        _built.Result.CompilerWarnings[0].Should().Contain(Path.Combine("src", "main.rs"));
        _built.Result.CompilerWarnings[0].Should().NotContain("\u001b");
    }

    [Fact]
    public void BuildAsync_reports_the_size_of_the_webassembly_without_names_by_default()
    {
        SkipUnlessBuilt();

        //Act
        var main = _built.Result.Sizes.Files.Single();

        //Assert
        main.Kind.Should().Be(WasmFileKind.Main);
        main.Bytes.Should().Be(new FileInfo(Path.Combine(_built.Result.BuiltApplicationDirectory, main.Path)).Length);
        main.CodeBytes.Should().BeGreaterThan(0);
        main.HasFunctionNames.Should().BeFalse();
        main.Crates.Should().BeEmpty();
    }

    [Fact]
    public void KeepFunctionNames_builds_webassembly_whose_code_the_size_report_breaks_down_by_crate()
    {
        SkipUnlessBuilt();

        //Act
        var main = _built.NamesResult.Sizes.Files.Single();

        //Assert
        main.HasFunctionNames.Should().BeTrue();
        main.Crates.Select(c => c.Crate).Should().Contain("dioxus_core");
        main.Crates.Select(c => c.Crate).Should().Contain("dx_build_test");
        main.Crates.Sum(c => c.CodeBytes).Should().BeGreaterThan(main.CodeBytes / 2);
    }

    /// <summary>NEEDS THE PATCHED dx (dioxus-cli patch 0011, splitter patch 0007).</summary>
    [Fact]
    public void a_split_build_with_a_low_threshold_makes_several_shared_chunks_and_reports_them()
    {
        SkipUnlessSplitBuilt();

        //Act
        var chunks = ChunkFiles(_split.Low);

        //Assert
        _split.Low.WasmSplit.Should().BeTrue();
        chunks.Count.Should().BeGreaterThan(1, "with a threshold of one byte every set of pieces that shares code gets a chunk of its own");
        _split.Low.SharedChunks.Should().Be(chunks.Count, "dx reports every chunk it wrote");
        _split.Low.Sizes.Files.Count(f => f.Kind == WasmFileKind.SharedChunk && f.Path.Contains("-dxh", StringComparison.Ordinal)).Should().Be(chunks.Count);
        chunks.Should().Contain(name => name.StartsWith("chunk_0_", StringComparison.Ordinal));
    }

    /// <summary>NEEDS THE PATCHED dx (splitter patches 0003 and 0007).</summary>
    [Fact]
    public void a_split_build_with_several_shared_chunks_built_twice_gives_the_same_files_byte_for_byte()
    {
        SkipUnlessSplitBuilt();

        //Act
        var first = FileHashes(_split.Low.BuiltApplicationDirectory);
        var second = FileHashes(_split.LowAgain.BuiltApplicationDirectory);

        //Assert
        first.Count.Should().BeGreaterThan(0);
        second.Should().Equal(first);
    }

    /// <summary>NEEDS THE PATCHED dx (dioxus-cli patch 0011, splitter patch 0007).</summary>
    [Fact]
    public void a_split_build_with_a_shared_chunk_limit_of_one_makes_exactly_one_shared_chunk()
    {
        SkipUnlessSplitBuilt();

        //Assert
        ChunkFiles(_split.OneChunk).Should().ContainSingle().Which.Should().StartWith("chunk_0_");
        _split.OneChunk.SharedChunks.Should().Be(1);
    }

    /// <summary>
    /// The site of a build holds exactly that build's files: BuildAsync empties dx's output
    /// folder (target/dx) before dx starts - dx itself never cleans it - and replaces the
    /// application's part of the built frontend folder. Built after two builds with more chunks
    /// in the same frontend folder, and with stale files put into both folders.
    /// NEEDS THE PATCHED dx (dioxus-cli patch 0011).
    /// </summary>
    [Fact]
    public void a_split_build_ships_none_of_an_earlier_builds_chunks_pieces_or_loader()
    {
        SkipUnlessSplitBuilt();

        foreach (var folder in new[] { _split.OneChunk.OutputDirectory, _split.OneChunk.BuiltApplicationDirectory })
        {
            //Act
            var names = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToList();

            //Assert
            names.Should().NotContain(SplitFrontendFixture.StaleFiles, folder);
            names.Count(n => n.StartsWith("__wasm_split", StringComparison.Ordinal) && n.EndsWith(".js", StringComparison.Ordinal)).Should().Be(1, $"one loader in {folder}");
            names.Count(n => n.StartsWith("chunk_", StringComparison.Ordinal) && n.Contains("-dxh", StringComparison.Ordinal) && n.EndsWith(".wasm", StringComparison.Ordinal)).Should().Be(1, $"the one chunk of this build in {folder}");
        }
    }

    /// <summary>NEEDS THE PATCHED dx (dioxus-cli patch 0013).</summary>
    [Fact]
    public void a_split_build_names_each_piece_file_after_its_piece()
    {
        SkipUnlessSplitBuilt();

        //Act
        var pieces = Directory.EnumerateFiles(_split.Low.BuiltApplicationDirectory, "module_*-dxh*.wasm", SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .Select(name => name.Substring(name.IndexOf('_', "module_".Length) + 1).Split("-dxh")[0])
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        //Assert
        pieces.Should().Equal("first", "lazy_LazyAlpha", "lazy_LazyBeta", "second", "third");
    }

    [Fact]
    public void a_release_build_reads_the_route_table_from_cargos_output()
    {
        SkipUnlessRoutesBuilt();

        //Act
        var table = CompiledRouteTable.Read(CompiledRouteTable.GetPath(_routes.Folder.Combine("frontend/target"), "dx-route-test"), "the frontend");

        //Assert
        table.SignedInAreas.Select(a => a.Text).Should().Equal("/app", "/shop/account");
        table.PreRenderOffAreas.Select(a => a.Text).Should().Equal("/lab");
        table.Routes.Select(r => $"{r} {(r.IsRedirect ? "redirect" : r.Robots)}{(r.IsListed ? " listed" : string.Empty)}{(r.IsPreRendered ? " prerendered" : string.Empty)}").Should().Equal(
            "/ (Route::Home) None listed prerendered",
            "/sign-in (Route::SignIn) None prerendered",
            "/app/help (Route::Help) AllowPage listed",
            "/app (Route::Dashboard) DisallowArea",
            "/search (Route::Search) DisallowPage",
            "/our-home (Route::OurHome) None listed",
            "/lab/:experiment (Route::Lab) None listed",
            "/sources (Route::Sources) None listed prerendered",
            "/sources/:id (Route::Source) None listed prerendered",
            "/shop (ShopRoute::ShopHome) None listed prerendered",
            "/shop/account (ShopRoute::Account) DisallowArea",
            "/shop/:item (ShopRoute::Item) None listed prerendered",
            "/old (Route::NotFound) redirect",
            "/:..segments (Route::NotFound) None");
    }

    [Fact]
    public void a_release_build_records_the_route_table_in_the_manifest_when_a_feature_needs_it_and_a_debug_build_does_not()
    {
        SkipUnlessRoutesBuilt();

        //Act
        var expected = CompiledRouteTable.Read(CompiledRouteTable.GetPath(_routes.Folder.Combine("frontend/target"), "dx-route-test"), "the frontend");
        var recorded = new FrontendApplicationSet(FrontendApplicationSet.SingleDefault, new Dictionary<string, FrontendRouteTable> { ["app"] = expected });

        //Assert
        File.ReadAllText(_routes.Result.ManifestFile).Should().Be(FrontendManifestWriter.Create(recorded));
        File.ReadAllText(_routes.Split.ManifestFile).Should().Be(FrontendManifestWriter.Create(
            new FrontendApplicationSet(FrontendApplicationSet.FromNames(new[] { null, "sales" }), new Dictionary<string, FrontendRouteTable> { ["app"] = expected, ["sales"] = RouteTableFixture.SalesTable })), "a build of one application keeps the other's table");
        File.ReadAllText(_routes.Without.ManifestFile).Should().Be(FrontendManifestWriter.Create(FrontendApplicationSet.SingleDefault));
    }

    [Fact]
    public void a_release_build_with_a_sitemap_lists_the_pages_of_the_compiled_routes_and_of_the_backends_class()
    {
        SkipUnlessRoutesBuilt();

        //Assert
        _routes.SplitPages.Should().Equal("/ /app/help /our-home /sources /shop /sources/first /sources/second", string.Empty);
        _routes.SplitOutput.ToString().Should().Contain("  the root application: 7 for the sitemap.").And.Contain("  the frontend application 'sales': 0 for the sitemap.")
            .And.Contain("  '/lab/:experiment' (Route::Lab) of the root application").And.Contain("  '/orders/:id' (Route::Order) of the frontend application 'sales'");
    }

    [Fact]
    public void a_release_build_writes_robots_txt_and_the_sitemap_and_a_debug_build_removes_them()
    {
        SkipUnlessRoutesBuilt();

        //Arrange
        var built = _routes.Result.BuiltFrontendDirectory;

        //Act
        var files = _routes.Result.SiteFiles;
        var addresses = XDocument.Load(Path.Combine(built, "sitemap-app.xml")).Root.Elements().Select(e => e.Value);

        //Assert
        File.ReadAllText(Path.Combine(built, "robots.txt")).Should().Be($"""
            # {SiteFileNames.Mark}
            # Everything is allowed that no line below disallows. The longest line that fits an address counts; the longest are first.
            User-agent: *
            Disallow: /shop/account$
            Disallow: /shop/account/
            Disallow: /shop/account?
            Allow: /app/help/$
            Allow: /app/help/?
            Allow: /app/help$
            Allow: /app/help?
            Disallow: /search/$
            Disallow: /search/?
            Disallow: /search$
            Disallow: /search?
            Disallow: /app$
            Disallow: /app/
            Disallow: /app?

            Sitemap: https://www.example.com/sitemap.xml

            """);
        XDocument.Load(Path.Combine(built, "sitemap.xml")).Root.Elements().Select(e => e.Value).Should().Equal("https://www.example.com/sitemap-app.xml");
        addresses.Should().Equal(new[] { "/", "/app/help", "/our-home", "/sources", "/shop" }.Select(a => "https://www.example.com" + a));
        files.Sitemaps.Single().AddressCount.Should().Be(5);
        files.Compression.Files.Select(f => f.Path).Should().Equal("robots.txt", "sitemap-app.xml", "sitemap.xml");
        new[] { "robots.txt.br", "robots.txt.gz", "sitemap-app.xml.br", "sitemap-app.xml.gz" }.All(f => File.Exists(Path.Combine(built, f))).Should().BeTrue();

        _routes.Without.SiteFiles.RemovedFiles.Should().Equal("robots.txt", "sitemap-app.xml", "sitemap.xml");
        Directory.EnumerateFiles(_routes.Without.BuiltFrontendDirectory).Select(Path.GetFileName).Should().NotContain(f => f.StartsWith("robots", StringComparison.Ordinal) || f.StartsWith("sitemap", StringComparison.Ordinal));

        Directory.EnumerateFiles(_routes.Split.BuiltFrontendDirectory, "sitemap*.xml").Select(Path.GetFileName).Should().BeEquivalentTo(new[] { "sitemap.xml", "sitemap-app.xml" }, "no page of the other application is known");
        _routes.SplitOutput.ToString().Should().Contain("Note: '/search' of the root application is marked #[sitemap(disallow)]");
    }

    [Fact]
    public void a_release_build_stops_when_a_setting_needs_the_routes_and_the_enum_lacks_the_derive()
    {
        SkipUnlessRoutesBuilt();

        _routes.PlainFailure.Should().NotBeNull();
        _routes.PlainFailure.Message.Should().StartWith("The routes of the frontend in ").And.Contain("RobotsTxt needs them. Add the platform's Sitemap derive");
        Directory.Exists(_routes.Folder.Combine("backend-plain/" + BuiltFrontend.FolderName)).Should().BeFalse("nothing is copied from a build that stops");
    }

    [Fact]
    public void no_shipped_webassembly_file_holds_the_route_table()
    {
        SkipUnlessRoutesBuilt();

        foreach (var result in new[] { _routes.Result, _routes.Split, _routes.Without })
        {
            //Act
            var files = Directory.EnumerateFiles(result.BuiltFrontendDirectory, "*.wasm", SearchOption.AllDirectories).ToList();

            //Assert
            files.Should().NotBeEmpty();
            foreach (var path in files)
            {
                using var file = File.OpenRead(path);
                WasmCustomSections.Read(file, SiteMapSection.Name).Should().BeNull(path);
                Encoding.Latin1.GetString(File.ReadAllBytes(path)).Contains("CBSM", StringComparison.Ordinal).Should().BeFalse(path);
            }
        }
    }

    /// <summary>
    /// The chunk files the loader fetches: those dx gave its content hash. (A debug build also
    /// keeps dx's unhashed working copies in its wasm/ folder, which nothing requests.)
    /// </summary>
    [Fact]
    public void a_release_build_prerenders_the_pages_from_the_answers_of_the_real_backend()
    {
        SkipUnlessPreRendered();

        //Arrange
        var result = _pages.Result.PreRendering;
        var folder = Path.Combine(_pages.Copy, PreRenderedPages.FolderName);

        //Act
        string Document(string address) => File.ReadAllText(Path.Combine(_pages.Copy, PreRenderedPages.GetFile(FrontendApplication.Default, address)));
        var article = Document("/articles/harbour");

        //Assert
        result.Pages.Should().Equal("/", "/articles/harbour", "/articles/caf%C3%A9-au-lait");
        PreRenderedPages.ReadList(_pages.Copy, FrontendApplication.Default).Should().Equal(result.Pages);
        result.SkippedPages.Select(p => p.ToString()).Should().Equal("/styled (inline_style)", "/articles/lost (not_found)");
        Directory.GetFiles(folder, "*.html").Should().HaveCount(3, "neither the page that is switched off nor the signed-in area nor a skipped page has a document");
        Directory.GetFiles(folder, "*.html.br").Length.Should().Be(3);
        Directory.GetFiles(folder, "*.html.gz").Length.Should().Be(3);
        article.Should().Contain("<title>The harbour in winter</title>").And.Contain("Three boats stayed in the water").And.Contain("<div id=\"main\" data-attach=\"").And.Contain("id=\"codebrix-prerender\"").And.Contain("/api/articles/harbour");
        Document("/").Should().Contain("The backend was started to prerender the pages.").And.Contain("href=\"/articles/caf");
        var sitemap = XDocument.Load(Path.Combine(_pages.Copy, "sitemap-app.xml")).Root.Elements().Select(e => e.Value);
        sitemap.Should().Equal(new[] { "", "plain", "styled", "articles/harbour", "articles/caf%C3%A9-au-lait", "articles/lost" }.Select(a => "https://www.example.com/" + a));
        _pages.Output.ToString().Should().Contain("Prerendered 3 of 5 pages of the frontend in ").And.Contain("    The page /styled is not prerendered: it has a style attribute");
    }

    [Fact]
    public void the_backend_is_gone_after_the_build_and_nothing_is_left_of_the_drawing()
    {
        SkipUnlessPreRendered();

        //Act
        var id = int.Parse(File.ReadAllText(_pages.Folder.Combine("backend/process-id.txt")), CultureInfo.InvariantCulture);
        Action act = () => Process.GetProcessById(id);

        //Assert
        act.Should().Throw<ArgumentException>();
        Directory.GetDirectories(_pages.Folder.Combine("frontend/target"), PreRenderStep.WorkFolderPrefix + "*").Should().BeEmpty();
    }

    [Fact]
    public void a_second_release_build_does_not_compile_the_frontend_for_this_machine_again_and_writes_the_same_documents()
    {
        SkipUnlessPreRendered();

        //Assert
        _pages.SecondProgramTime.Should().Be(_pages.FirstProgramTime);
        _pages.Second.PreRendering.Pages.Should().Equal(_pages.Result.PreRendering.Pages);
        _pages.FirstDocuments.Should().HaveCount(10, "three documents with two copies each, and the list");
        FileHashes(Path.Combine(_pages.Copy, PreRenderedPages.FolderName)).Should().Equal(_pages.FirstDocuments);
    }

    [Fact]
    public void the_backend_answers_a_prerendered_address_with_its_document()
    {
        SkipUnlessPreRendered();

        //Arrange
        string FileOf(string address) => File.ReadAllText(Path.Combine(_pages.Copy, PreRenderedPages.GetFile(FrontendApplication.Default, address)));
        var index = File.ReadAllText(Path.Combine(_pages.Copy, "index.html"));

        //Assert
        _pages.Served["/articles/harbour"].Should().Be("200 " + FileOf("/articles/harbour"));
        _pages.Served["/articles/caf%C3%A9-au-lait"].Should().Be("200 " + FileOf("/articles/caf%C3%A9-au-lait"));
        _pages.Served["/styled"].Should().Be("200 " + index);
        _pages.Served["/account"].Should().Be("200 " + index);
        _pages.Served["/no/such/page"].Should().Be("404 " + index);
        _pages.Served["/api/start"].Should().Be("200 started for the visitors");
    }

    [Fact]
    public void a_debug_build_removes_the_prerendered_pages_of_a_release_build()
    {
        SkipUnlessPreRendered();

        //Assert
        _pages.Debug.PreRendering.Should().BeNull();
        File.Exists(Path.Combine(_pages.Debug.BuiltFrontendDirectory, "index.html")).Should().BeTrue();
        Directory.Exists(Path.Combine(_pages.Debug.BuiltFrontendDirectory, PreRenderedPages.FolderName)).Should().BeFalse();
    }

    private static List<string> ChunkFiles(FrontendBuildResult result)
        => Directory.EnumerateFiles(result.BuiltApplicationDirectory, "chunk_*-dxh*.wasm", SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

    private static List<string> FileHashes(string folder)
        => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/') + " " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))))
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Materializes and builds the small frontend once, in Debug, into a backend project folder;
    /// then once more with <see cref="PlatformFrontendOptions.KeepFunctionNames"/>, into another.
    /// </summary>
    public sealed class BuiltFrontendFixture : IAsyncLifetime
    {
        /// <summary>The temporary folder with frontend/ and backend/.</summary>
        public TempFolder Folder { get; } = new TempFolder();

        /// <summary>Why the build cannot run on this machine, or null.</summary>
        public string SkipReason { get; private set; }

        /// <summary>The build's failure, or null.</summary>
        public Exception Failure { get; private set; }

        /// <summary>What the build made.</summary>
        public FrontendBuildResult Result { get; private set; }

        /// <summary>What the second build, with the function names kept, made.</summary>
        public FrontendBuildResult NamesResult { get; private set; }

        public async ValueTask InitializeAsync()
        {
            if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            {
                return;
            }

            var dx = AdoptedProgram(HostTools.DxName);
            var wasmBindgen = AdoptedProgram(HostTools.WasmBindgenName);
            if (dx == null || !File.Exists(dx) || !File.Exists(wasmBindgen))
            {
                SkipReason = NoDxReason();
                return;
            }

            Folder.Write("frontend/Cargo.toml",
                "[package]\nname = \"dx-build-test\"\nversion = \"0.1.0\"\nedition = \"2021\"\n\n[dependencies]\n"
                + "dioxus = { version = \"=0.7.10\", default-features = false, features = [\"minimal\", \"web\", \"router\", \"document\", \"mounted\", \"asset\"] }\n"
                + "web-sys = { version = \"0.3\", features = [\"Document\", \"Element\", \"HtmlElement\", \"Location\", \"Window\"] }\n");
            Folder.Write("frontend/Dioxus.toml", "[application]\nname = \"dx-build-test\"\n");
            Folder.Write("frontend/tailwind.css", "@import \"tailwindcss\";\n");
            Folder.Write("frontend/src/main.rs",
                "use dioxus::prelude::*;\n\nconst TAILWIND_CSS: Asset = asset!(\"/assets/generated/tailwind.css\");\n\n"
                + "fn main() {\n    dioxus::launch(App);\n}\n\n#[component]\nfn App() -> Element {\n"
                + "    rsx! {\n        document::Stylesheet { href: TAILWIND_CSS }\n        div { class: \"flex text-indigo-600\", \"Hello\" }\n    }\n}\n"
                + "\nfn unused_helper() -> u32 {\n    42\n}\n");
            Directory.CreateDirectory(Folder.Combine("backend"));
            Directory.CreateDirectory(Folder.Combine("backend-names"));
            var options = new PlatformFrontendOptions
            {
                FrontendDirectory = Folder.Combine("frontend"),
                BackendAssemblyPath = Frontends.SampleBackendAssembly,
                DxPath = dx,
                WasmBindgenPath = wasmBindgen,
            };
            try
            {
                var frontend = new PlatformFrontend(options);
                await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

                // A class that only a stylesheet written during the build can hold.
                File.WriteAllText(Folder.Combine("frontend/src/main.rs"), File.ReadAllText(Folder.Combine("frontend/src/main.rs")).Replace("text-indigo-600", "text-indigo-600 text-fuchsia-900", StringComparison.Ordinal));

                // A target/ without its .gitignore (as after `cargo clean` and a cargo command),
                // holding a class name only an unignored target/ could give the stylesheet.
                File.Delete(Folder.Combine("frontend/target/.gitignore"));
                Folder.Write("frontend/target/stray/notes.html", "<div class=\"text-lime-300\"></div>\n");
                Result = await frontend.BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend"), TestContext.Current.CancellationToken);
                options.KeepFunctionNames = true;
                NamesResult = await new PlatformFrontend(options).BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend-names"), TestContext.Current.CancellationToken);
            }
            catch (FrontendBuildException exception)
            {
                Failure = exception;
            }
        }

        public ValueTask DisposeAsync()
        {
            Folder.Dispose();
            return ValueTask.CompletedTask;
        }

        /// <summary>
        /// The dx or wasm-bindgen to build with: in the folder <see cref="DxFolderVariable"/>
        /// names, else the one adopted for this machine (native_libraries/&lt;rid&gt;/).
        /// </summary>
        internal static string AdoptedProgram(string name)
        {
            var rid = HostTools.CurrentRuntimeIdentifier;
            var suffix = rid != null && rid.StartsWith("win-", StringComparison.Ordinal) ? ".exe" : string.Empty;
            var folder = Environment.GetEnvironmentVariable(DxFolderVariable);
            if (!string.IsNullOrEmpty(folder))
            {
                return Path.Combine(folder, name + suffix);
            }

            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "native_libraries")))
                {
                    return Path.Combine(directory.FullName, "native_libraries", rid ?? "none", name + suffix);
                }
            }

            return null;
        }

        /// <summary>Why no build can be made: no dx where one is looked for.</summary>
        internal static string NoDxReason()
        {
            var folder = Environment.GetEnvironmentVariable(DxFolderVariable);
            return string.IsNullOrEmpty(folder)
                ? $"No dx is adopted for {HostTools.CurrentRuntimeIdentifier} in native_libraries/."
                : $"{DxFolderVariable} names {folder}, which holds no dx and wasm-bindgen.";
        }
    }

    /// <summary>
    /// Materializes a small frontend with bundle splitting - three lazy_loader! pieces and two
    /// lazy components, which share code in two different sets - and builds it in Debug three
    /// times, each into a backend project folder of its own: with a shared chunk threshold of
    /// one byte, the same again, and with a shared chunk limit of one.
    /// </summary>
    public sealed class SplitFrontendFixture : IAsyncLifetime
    {
        /// <summary>The temporary folder with frontend/ and the backend folders.</summary>
        public TempFolder Folder { get; } = new TempFolder();

        /// <summary>Why the builds cannot run on this machine, or null.</summary>
        public string SkipReason { get; private set; }

        /// <summary>A build's failure, or null.</summary>
        public Exception Failure { get; private set; }

        /// <summary>The build with a threshold of one byte.</summary>
        public FrontendBuildResult Low { get; private set; }

        /// <summary>The same build again.</summary>
        public FrontendBuildResult LowAgain { get; private set; }

        /// <summary>The build with a shared chunk limit of one.</summary>
        public FrontendBuildResult OneChunk { get; private set; }

        /// <summary>
        /// Files an earlier build could have left, put into dx's output folder and the built
        /// frontend folder before <see cref="OneChunk"/> is built.
        /// </summary>
        public static readonly string[] StaleFiles =
        {
            "chunk_7_split-dxh0123456789abcdef.wasm",
            "module_9_stale-dxh0123456789abcdef.wasm",
            "__wasm_split-dxh0123456789abcdef.js",
        };

        public async ValueTask InitializeAsync()
        {
            if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            {
                return;
            }

            var dx = BuiltFrontendFixture.AdoptedProgram(HostTools.DxName);
            var wasmBindgen = BuiltFrontendFixture.AdoptedProgram(HostTools.WasmBindgenName);
            if (dx == null || !File.Exists(dx) || !File.Exists(wasmBindgen))
            {
                SkipReason = BuiltFrontendFixture.NoDxReason();
                return;
            }

            Folder.Write("frontend/Cargo.toml",
                "[package]\nname = \"dx-split-test\"\nversion = \"0.1.0\"\nedition = \"2021\"\n\n[dependencies]\n"
                + "dioxus = { version = \"=0.7.10\", default-features = false, features = [\"minimal\", \"web\", \"document\", \"asset\", \"wasm-split\"] }\n"
                + "web-sys = { version = \"0.3\", features = [\"Document\", \"Element\", \"HtmlElement\", \"Location\", \"Window\"] }\n");
            Folder.Write("frontend/Dioxus.toml", "[application]\nname = \"dx-split-test\"\n");
            Folder.Write("frontend/tailwind.css", "@import \"tailwindcss\";\n");
            Folder.Write("frontend/src/main.rs", SplitSource);
            foreach (var backend in new[] { "backend-low", "backend-low-again", "backend-one" })
            {
                Directory.CreateDirectory(Folder.Combine(backend));
            }

            var options = new PlatformFrontendOptions
            {
                FrontendDirectory = Folder.Combine("frontend"),
                BackendAssemblyPath = Frontends.SampleBackendAssembly,
                DxPath = dx,
                WasmBindgenPath = wasmBindgen,
                WasmSplit = true,
                SharedChunkThreshold = 1,
            };
            try
            {
                var frontend = new PlatformFrontend(options);
                await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
                Low = await frontend.BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend-low"), TestContext.Current.CancellationToken);
                LowAgain = await frontend.BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend-low-again"), TestContext.Current.CancellationToken);
                // What an earlier build could leave behind: files of other names in dx's output
                // folder and in the backend's built frontend folder. The build with fewer chunks
                // that follows must ship none of them (nor the earlier builds' chunks).
                foreach (var stale in StaleFiles)
                {
                    Folder.Write(Path.GetRelativePath(Folder.Path, Path.Combine(LowAgain.OutputDirectory, "assets", stale)), "stale");
                    Folder.Write("backend-one/" + BuiltFrontend.FolderName + "/assets/" + stale, "stale");
                }

                options.SharedChunkLimit = 1;
                OneChunk = await new PlatformFrontend(options).BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend-one"), TestContext.Current.CancellationToken);
            }
            catch (FrontendBuildException exception)
            {
                Failure = exception;
            }
        }

        public ValueTask DisposeAsync()
        {
            Folder.Dispose();
            return ValueTask.CompletedTask;
        }

        /// <summary>
        /// The split frontend: pieces "first", "second" and "third" (lazy_loader!) and the lazy
        /// components Alpha and Beta (both in the piece "lazy"); first, second and Alpha share
        /// one function, second, third and Beta another.
        /// </summary>
        private const string SplitSource = """
            use dioxus::prelude::*;

            static FIRST: wasm_split::LazyLoader<u32, String> = wasm_split::lazy_loader!(extern "first" fn first_piece(n: u32) -> String);
            static SECOND: wasm_split::LazyLoader<u32, String> = wasm_split::lazy_loader!(extern "second" fn second_piece(n: u32) -> String);
            static THIRD: wasm_split::LazyLoader<u32, String> = wasm_split::lazy_loader!(extern "third" fn third_piece(n: u32) -> String);

            fn main() {
                dioxus::launch(App);
            }

            #[component]
            fn App() -> Element {
                let text = use_resource(|| async move {
                    let mut out = String::new();
                    if FIRST.load().await {
                        out.push_str(&FIRST.call(1).unwrap_or_default());
                    }
                    if SECOND.load().await {
                        out.push_str(&SECOND.call(2).unwrap_or_default());
                    }
                    if THIRD.load().await {
                        out.push_str(&THIRD.call(3).unwrap_or_default());
                    }
                    out
                });
                let shown = text.read().clone().unwrap_or_default();
                rsx! {
                    div { "{shown}" }
                    SuspenseBoundary {
                        fallback: |_| rsx! { "loading" },
                        Alpha {}
                        Beta {}
                    }
                }
            }

            fn first_piece(n: u32) -> String {
                format!("{}{}", shared_one_two(n), n)
            }

            fn second_piece(n: u32) -> String {
                format!("{}{}", shared_one_two(n), shared_two_three(n))
            }

            fn third_piece(n: u32) -> String {
                format!("{}{}", shared_two_three(n), n)
            }

            #[inline(never)]
            fn shared_one_two(n: u32) -> String {
                let letters: String = (0..n * 7).map(|i| char::from(b'a' + (i % 26) as u8)).collect();
                letters.repeat(3) + "one-two"
            }

            #[inline(never)]
            fn shared_two_three(n: u32) -> String {
                let mut values: Vec<u64> = (0..u64::from(n) * 11).collect();
                values.sort_by(|a, b| b.cmp(a));
                values.iter().map(|v| v.to_string()).collect::<Vec<_>>().join("-") + "two-three"
            }

            #[component(lazy)]
            fn Alpha() -> Element {
                rsx! { p { "{shared_one_two(4)}" } }
            }

            #[component(lazy)]
            fn Beta() -> Element {
                rsx! { p { "{shared_two_three(5)}" } }
            }
            """;
    }

    /// <summary>
    /// Materializes a small frontend whose route enum derives <c>Sitemap</c> with every kind of
    /// marking, a redirect, a catch-all and a child router from a path crate, and builds it in
    /// Release with a setting that needs the route table (<c>RobotsTxt</c>), once more as one of
    /// two applications with bundle splitting and <c>Sitemap</c>, and then in Debug; last, in
    /// Release, a frontend whose route enum does not derive <c>Sitemap</c>.
    /// </summary>
    public sealed class RouteTableFixture : IAsyncLifetime
    {
        /// <summary>The temporary folder with frontend/, shop/ and the backend folders.</summary>
        public TempFolder Folder { get; } = new TempFolder();

        /// <summary>Why the builds cannot run on this machine, or null.</summary>
        public string SkipReason { get; private set; }

        /// <summary>A build's failure, or null.</summary>
        public Exception Failure { get; private set; }

        /// <summary>The release build.</summary>
        public FrontendBuildResult Result { get; private set; }

        /// <summary>
        /// The release build of one application of two, with bundle splitting, into a backend whose
        /// manifest holds the other one's route table (<see cref="SalesTable"/>).
        /// </summary>
        public FrontendBuildResult Split { get; private set; }

        /// <summary>What that build lists of each application, the addresses with a space between them.</summary>
        public IReadOnlyList<string> SplitPages { get; private set; }

        /// <summary>What that build said.</summary>
        public StringWriter SplitOutput { get; } = new StringWriter();

        /// <summary>The route table an earlier build recorded for the application that is not built.</summary>
        internal static readonly FrontendRouteTable SalesTable = new(new[] { new FrontendRouteDeclaration { Text = "/orders/:id", Name = "Route::Order" } });

        /// <summary>
        /// The debug build with the same settings, which records no route table, into a folder with
        /// the files of the release build.
        /// </summary>
        public FrontendBuildResult Without { get; private set; }

        /// <summary>What a release build with the same settings said of a frontend whose route enum lacks the derive, or null.</summary>
        public Exception PlainFailure { get; private set; }

        public async ValueTask InitializeAsync()
        {
            if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            {
                return;
            }

            var dx = BuiltFrontendFixture.AdoptedProgram(HostTools.DxName);
            var wasmBindgen = BuiltFrontendFixture.AdoptedProgram(HostTools.WasmBindgenName);
            if (dx == null || !File.Exists(dx) || !File.Exists(wasmBindgen))
            {
                SkipReason = BuiltFrontendFixture.NoDxReason();
                return;
            }

            Folder.Write("shop/Cargo.toml",
                "[package]\nname = \"shop\"\nversion = \"0.1.0\"\nedition = \"2021\"\n\n[dependencies]\ncodebrix-webplatform = \"*\"\n"
                + "dioxus = { version = \"=0.7.10\", default-features = false, features = [\"minimal\", \"router\"] }\n");
            Folder.Write("shop/src/lib.rs", ShopSource);
            Folder.Write("frontend/Cargo.toml",
                "[package]\nname = \"dx-route-test\"\nversion = \"0.1.0\"\nedition = \"2024\"\n\n[dependencies]\n"
                + "codebrix-webplatform = { path = \"platform/codebrix-webplatform\" }\nshop = { path = \"../shop\" }\n"
                + "dioxus = { version = \"=0.7.10\", default-features = false, features = [\"minimal\", \"web\", \"router\", \"document\", \"asset\", \"wasm-split\"] }\n");
            Folder.Write("frontend/Dioxus.toml", "[application]\nname = \"dx-route-test\"\n");
            Folder.Write("frontend/tailwind.css", "@import \"tailwindcss\";\n");
            Folder.Write("frontend/src/main.rs", FrontendSource);
            foreach (var backend in new[] { "backend", "backend-split", "backend-without", "backend-plain" })
            {
                Directory.CreateDirectory(Folder.Combine(backend));
            }

            PlatformFrontendOptions Options(bool sitemap) => new()
            {
                FrontendDirectory = Folder.Combine("frontend"),
                BackendAssemblyPath = PagesBackend.WithoutPagesAssembly,
                DxPath = dx,
                WasmBindgenPath = wasmBindgen,
                RobotsTxt = true,
                Sitemap = sitemap,
                BaseUrl = "https://www.example.com/",
            };
            try
            {
                var frontend = new PlatformFrontend(Options(sitemap: true));
                await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
                Result = await frontend.BuildAsync(FrontendConfiguration.Release, Folder.Combine("backend"), TestContext.Current.CancellationToken);

                // A build of ONE of two applications: the other one's table is in the manifest already.
                var two = new PlatformFrontendOptions { BackendAssemblyPath = PagesBackend.Assembly, DxPath = dx, WasmBindgenPath = wasmBindgen, WasmSplit = true, Sitemap = true, BaseUrl = "https://www.example.com", Output = SplitOutput };
                two.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Folder.Combine("frontend") });
                two.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = Folder.Combine("sales") });
                var both = new PlatformFrontend(two);
                FrontendManifestWriter.Write(Folder.Combine("backend-split/" + BuiltFrontend.FolderName), new FrontendApplicationSet(both.Applications, new Dictionary<string, FrontendRouteTable> { ["sales"] = SalesTable }));
                Split = await both.BuildAsync(null, FrontendConfiguration.Release, Folder.Combine("backend-split"), TestContext.Current.CancellationToken);
                SplitPages = both.Applications.Zip(ApplicationPlan.Create(two), (a, p) => string.Join(' ', both.SitePages.PagesToList(p).Select(l => l.Address))).ToList();

                // The debug build finds everything the release build wrote.
                foreach (var file in Directory.EnumerateFiles(Result.BuiltFrontendDirectory, "*", SearchOption.AllDirectories))
                {
                    var copy = Folder.Combine("backend-without/" + BuiltFrontend.FolderName + "/" + Path.GetRelativePath(Result.BuiltFrontendDirectory, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(file, copy);
                }

                Without = await frontend.BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend-without"), TestContext.Current.CancellationToken);

                // The same frontend folder (its compiled crates are used again) as another package, whose enum lacks the derive.
                Folder.Write("frontend/Cargo.toml", File.ReadAllText(Folder.Combine("frontend/Cargo.toml")).Replace("dx-route-test", "dx-plain-test", StringComparison.Ordinal));
                Folder.Write("frontend/src/main.rs", PlainSource);
                try
                {
                    await new PlatformFrontend(Options(sitemap: false)).BuildAsync(FrontendConfiguration.Release, Folder.Combine("backend-plain"), TestContext.Current.CancellationToken);
                }
                catch (FrontendBuildException exception)
                {
                    PlainFailure = exception;
                }
            }
            catch (FrontendBuildException exception)
            {
                Failure = exception;
            }
        }

        public ValueTask DisposeAsync()
        {
            Folder.Dispose();
            return ValueTask.CompletedTask;
        }

        private const string ShopSource = """
            use codebrix_webplatform::Sitemap;
            use dioxus::prelude::*;

            #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
            #[sitemap(signed_in("/account"))]
            pub enum ShopRoute {
                #[route("/")]
                ShopHome {},
                #[route("/:item")]
                Item { item: String },
                #[route("/account")]
                Account {},
            }

            #[component]
            fn ShopHome() -> Element {
                rsx! { "The shop" }
            }

            #[component]
            fn Item(item: String) -> Element {
                rsx! { "{item}" }
            }

            #[component]
            fn Account() -> Element {
                rsx! { "The account" }
            }
            """;

        private const string FrontendSource = """
            use codebrix_webplatform::Sitemap;
            use dioxus::prelude::*;
            use shop::ShopRoute;

            #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
            #[sitemap(signed_in("/app"))]
            #[pre_render(off("/lab"))]
            enum Route {
                #[route("/")]
                Home {},
                #[route("/sign-in?:next")]
                #[sitemap(leave_out)]
                SignIn { next: String },
                #[route("/app")]
                Dashboard {},
                #[route("/app/help")]
                #[sitemap(include)]
                Help {},
                #[route("/search?:word")]
                #[sitemap(disallow)]
                Search { word: String },
                #[route("/our-home")]
                #[pre_render(off)]
                OurHome {},
                #[route("/lab/:experiment")]
                Lab { experiment: String },
                #[nest("/sources")]
                    #[route("/")]
                    Sources {},
                    #[route("/:id")]
                    Source { id: String },
                #[end_nest]
                #[child("/shop")]
                Shop { child: ShopRoute },
                #[redirect("/old", || Route::Sources {})]
                #[route("/:..segments")]
                NotFound { segments: Vec<String> },
            }

            fn main() {
                dioxus::launch(App);
            }

            #[component]
            fn App() -> Element {
                rsx! { Router::<Route> {} }
            }

            #[component]
            fn Home() -> Element {
                rsx! { h1 { "Home" } }
            }

            #[component]
            fn SignIn(next: String) -> Element {
                rsx! { "Sign in for {next}" }
            }

            #[component]
            fn Dashboard() -> Element {
                rsx! { "The dashboard" }
            }

            #[component]
            fn Help() -> Element {
                rsx! { "Help" }
            }

            #[component]
            fn Search(word: String) -> Element {
                rsx! { "{word}" }
            }

            #[component]
            fn OurHome() -> Element {
                rsx! { "Our home" }
            }

            #[component]
            fn Lab(experiment: String) -> Element {
                rsx! { "{experiment}" }
            }

            #[component]
            fn Sources() -> Element {
                rsx! { "Sources" }
            }

            #[component]
            fn Source(id: String) -> Element {
                rsx! { "{id}" }
            }

            #[component]
            fn NotFound(segments: Vec<String>) -> Element {
                rsx! { "There is no page {segments:?}" }
            }
            """;

        private const string PlainSource = """
            use dioxus::prelude::*;

            #[derive(Clone, Debug, PartialEq, Routable)]
            enum Route {
                #[route("/")]
                Home {},
            }

            fn main() {
                dioxus::launch(App);
            }

            #[component]
            fn App() -> Element {
                rsx! { Router::<Route> {} }
            }

            #[component]
            fn Home() -> Element {
                rsx! { h1 { "Home" } }
            }
            """;
    }

    /// <summary>
    /// The sample site (<see cref="SampleSite"/>) built in Release with prerendering, the sitemap
    /// and <c>robots.txt</c>, its own backend really started for the pages; then again, served by
    /// that backend as visitors get it; and last in Debug.
    /// </summary>
    public sealed class PreRenderFixture : IAsyncLifetime
    {
        /// <summary>The temporary folder with frontend/ and backend/.</summary>
        public TempFolder Folder { get; } = new TempFolder();

        /// <summary>Why the builds cannot run on this machine, or null.</summary>
        public string SkipReason { get; private set; }

        /// <summary>A build's failure, or null.</summary>
        public Exception Failure { get; private set; }

        /// <summary>The first release build.</summary>
        public FrontendBuildResult Result { get; private set; }

        /// <summary>The built frontend of the second release build, kept from the debug build.</summary>
        public string Copy { get; private set; }

        /// <summary>The files of the first build's prerendered pages, with their hashes.</summary>
        public IReadOnlyList<string> FirstDocuments { get; private set; }

        /// <summary>The same release build once more.</summary>
        public FrontendBuildResult Second { get; private set; }

        /// <summary>The debug build after them.</summary>
        public FrontendBuildResult Debug { get; private set; }

        /// <summary>What the first build said.</summary>
        public StringWriter Output { get; } = new StringWriter();

        /// <summary>When cargo last wrote the frontend's program for this machine: after the first and after the second build.</summary>
        public DateTime FirstProgramTime { get; private set; }

        /// <summary><see cref="FirstProgramTime"/> after the second build.</summary>
        public DateTime SecondProgramTime { get; private set; }

        /// <summary>What the backend answers in an ordinary start: the status and the body, by address.</summary>
        public Dictionary<string, string> Served { get; } = new();

        public async ValueTask InitializeAsync()
        {
            if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            {
                return;
            }

            var dx = BuiltFrontendFixture.AdoptedProgram(HostTools.DxName);
            var wasmBindgen = BuiltFrontendFixture.AdoptedProgram(HostTools.WasmBindgenName);
            if (dx == null || !File.Exists(dx) || !File.Exists(wasmBindgen))
            {
                SkipReason = BuiltFrontendFixture.NoDxReason();
                return;
            }

            SampleSite.CopyFrontend(Folder.Combine("frontend"));
            Directory.CreateDirectory(Folder.Combine("backend"));
            var token = TestContext.Current.CancellationToken;
            var frontend = new PlatformFrontend(new PlatformFrontendOptions
            {
                FrontendDirectory = Folder.Combine("frontend"),
                BackendAssemblyPath = SampleSite.Assembly,
                DxPath = dx,
                WasmBindgenPath = wasmBindgen,
                RobotsTxt = true,
                Sitemap = true,
                BaseUrl = "https://www.example.com",
                PreRender = true,
                Output = Output,
            });
            DateTime ProgramTime() => File.GetLastWriteTimeUtc(Folder.Combine("frontend/target/" + NativeFrontend.Profile + "/sample-site" + (OperatingSystem.IsWindows() ? ".exe" : string.Empty)));
            try
            {
                await frontend.MaterializeAsync(token);
                Result = await frontend.BuildAsync(FrontendConfiguration.Release, Folder.Combine("backend"), token);
                FirstProgramTime = ProgramTime();
                FirstDocuments = FileHashes(Path.Combine(Result.BuiltFrontendDirectory, PreRenderedPages.FolderName));
                Second = await frontend.BuildAsync(FrontendConfiguration.Release, Folder.Combine("backend"), token);
                SecondProgramTime = ProgramTime();
                Copy = Folder.Combine("copy");
                foreach (var file in Directory.EnumerateFiles(Second.BuiltFrontendDirectory, "*", SearchOption.AllDirectories))
                {
                    var copy = Path.Combine(Copy, Path.GetRelativePath(Second.BuiltFrontendDirectory, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(file, copy);
                }

                await ServeAsync();
                Debug = await frontend.BuildAsync(FrontendConfiguration.Debug, Folder.Combine("backend"), token);
            }
            catch (FrontendBuildException exception)
            {
                Failure = exception;
            }
        }

        /// <summary>Starts the backend as its developer does, over what was built, and asks it for pages.</summary>
        private async Task ServeAsync()
        {
            var address = $"http://127.0.0.1:{PreRenderBackend.FreePort()}";
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var backend = new ProcessRunner(null).RunAsync("dotnet", new[] { SampleSite.Assembly }, Folder.Combine("backend"), new Dictionary<string, string> { ["ASPNETCORE_URLS"] = address }, echo: false, stop.Token);
            try
            {
                using var client = new HttpClient();
                foreach (var page in new[] { "/api/start", "/articles/harbour", "/articles/caf%C3%A9-au-lait", "/styled", "/account", "/no/such/page" })
                {
                    for (var attempt = 0; ; attempt++)
                    {
                        try
                        {
                            using var response = await client.GetAsync(address + page, stop.Token);
                            Served[page] = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync(stop.Token)}";
                            break;
                        }
                        catch (HttpRequestException) when (attempt < 300 && !backend.IsCompleted)
                        {
                            await Task.Delay(100, stop.Token);
                        }
                    }
                }
            }
            finally
            {
                await stop.CancelAsync();
                try
                {
                    await backend;
                }
                catch (OperationCanceledException)
                {
                    //Stopped, as it was to be.
                }
            }
        }

        public ValueTask DisposeAsync()
        {
            Folder.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
