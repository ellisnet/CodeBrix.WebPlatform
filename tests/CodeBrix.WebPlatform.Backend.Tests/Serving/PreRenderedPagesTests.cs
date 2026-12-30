using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using CodeBrix.WebPlatform.Backend.Tests.SampleBackend.Controllers;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using Microsoft.Extensions.Logging;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Serving;

/// <summary>The applications of <see cref="SampleRoutes"/>, some of whose pages were prerendered.</summary>
public sealed class PreRenderedPagesFixture : IAsyncLifetime
{
    public BackendHost Host { get; private set; }

    public static void WriteFiles(TempWebRoot root)
    {
        root.WriteBuiltFrontend(SampleRoutes.Applications);
        foreach (var address in new[] { "/", "/features", "/sources/7", "/sources/a%20b%3F%25", "/caf%C3%A9/Zo%C3%AB", "/sources/Case", "/status" })
        {
            root.WritePreRendered(SampleRoutes.Root, address);
        }

        root.WritePreRendered(SampleRoutes.Root, "/sources/compressed", copies: true);
        root.WritePreRendered(SampleRoutes.Sales, "/");
        root.WritePreRendered(SampleRoutes.Sales, "/orders/42");

        //Left by nothing the build does: documents of pages that are never prerendered.
        root.WritePreRendered(SampleRoutes.Root, "/app/clients");
        root.WritePreRendered(SampleRoutes.Root, "/lab");
        root.WritePreRendered(SampleRoutes.Root, "/old/7");
        root.WritePreRendered(SampleRoutes.Root, "/docs/one/two");
        root.WritePreRendered(SampleRoutes.Root, "/no-route");
        root.WritePreRendered(SampleRoutes.Applications.Find("admin"), "/users");
    }

    public async ValueTask InitializeAsync() => Host = await BackendHost.StartAsync(WriteFiles);

    public async ValueTask DisposeAsync() => await Host.DisposeAsync();
}

public class PreRenderedPagesTests : IClassFixture<PreRenderedPagesFixture>
{
    private readonly BackendHost _host;

    public PreRenderedPagesTests(PreRenderedPagesFixture fixture)
    {
        _host = fixture.Host;
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/features", "/features")]
    [InlineData("/features/", "/features")]
    [InlineData("/features?from=mail&x=/y", "/features")]
    [InlineData("/sources/7", "/sources/7")]
    [InlineData("/sources/7/?tab=notes", "/sources/7")]
    [InlineData("/%73ources/7", "/sources/7")]
    [InlineData("/sources/a%20b%3f%25", "/sources/a%20b%3F%25")]
    [InlineData("/caf%c3%a9/Zo%C3%AB", "/caf%C3%A9/Zo%C3%AB")]
    [InlineData("/sales", "/")]
    [InlineData("/sales/", "/")]
    [InlineData("/sales/orders/42", "/orders/42")]
    [InlineData("/sales/orders/42/?print=1", "/orders/42")]
    public async Task a_prerendered_page_is_answered_with_its_document(string path, string address)
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);

        //Assert
        await response.ShouldBeIndexAsync(TempWebRoot.PageDocument(address));
    }

    [Theory]
    [InlineData("/sources/8", null)]
    [InlineData("/sources/case", null)]
    [InlineData("/sources/v1.2/", null)]
    [InlineData("/sales/orders/43", "sales")]
    [InlineData("/admin/users", "admin")]
    [InlineData("/app/clients", null)]
    [InlineData("/lab", null)]
    [InlineData("/old/7", null)]
    [InlineData("/docs/one/two", null)]
    public async Task a_page_without_a_document_of_its_own_is_answered_with_the_applications_index_html(string path, string application)
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);

        //Assert
        await response.ShouldBeIndexAsync(application == null ? TempWebRoot.DefaultIndex : TempWebRoot.NamedIndex(application));
    }

    [Fact]
    public async Task HEAD_of_a_prerendered_page_answers_like_GET_without_a_body()
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var get = await client.SendAsync("GET", "/sources/7");
        var head = await client.SendAsync("HEAD", "/sources/7");

        //Assert
        head.StatusCode.Should().Be(HttpStatusCode.OK);
        head.Content.Headers.ContentLength.Should().Be(TempWebRoot.PageDocument("/sources/7").Length);
        (await head.TextAsync()).Should().BeEmpty();
        HeadersOf(head).Should().Equal(HeadersOf(get));
        head.Headers.ETag.Should().Be(get.Headers.ETag);
    }

    [Fact]
    public async Task a_document_carries_the_headers_the_fallback_gives_an_index_html()
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var index = await client.SendAsync("GET", "/sources/8");
        var page = await client.SendAsync("GET", "/sources/7");

        //Assert
        HeadersOf(page).Should().Equal(HeadersOf(index));
        page.Header("Cache-Control").Should().Be("no-cache");
        page.Header("Content-Type").Should().Be("text/html; charset=utf-8");
        page.Header("X-Content-Type-Options").Should().Be("nosniff");
        page.Headers.ETag.Should().NotBeNull();
        page.Content.Headers.LastModified.Should().NotBeNull();
        page.Content.Headers.ContentLength.Should().Be(TempWebRoot.PageDocument("/sources/7").Length);
    }

    [Theory]
    [InlineData("gzip, br", "br")]
    [InlineData("gzip", "gzip")]
    [InlineData(null, null)]
    public async Task a_documents_compressed_copy_is_served_as_any_built_files(string acceptEncoding, string expected)
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", "/sources/compressed", ("Accept-Encoding", acceptEncoding));
        var again = await client.SendWithAsync("GET", "/sources/compressed", ("Accept-Encoding", acceptEncoding), ("If-None-Match", response.Headers.ETag.Tag));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().Be(expected);
        response.Header("Vary").Should().Be("Accept-Encoding");
        response.Header("Content-Type").Should().Be("text/html; charset=utf-8");
        response.Header("Cache-Control").Should().Be("no-cache");
        Encoding.UTF8.GetString(await response.DecodedAsync()).Should().Be(TempWebRoot.PageDocument("/sources/compressed"));
        again.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task no_header_of_a_visitor_chooses_the_document()
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var visitor = await client.SendWithAsync("GET", "/sources/7", ("User-Agent", "Mozilla/5.0"), ("Cookie", "session=1"), ("X-Test-User", "boss"), ("Accept-Language", "de"));
        var crawler = await client.SendWithAsync("GET", "/sources/7", ("User-Agent", "Googlebot/2.1"));

        //Assert
        await visitor.ShouldBeIndexAsync(TempWebRoot.PageDocument("/sources/7"));
        await crawler.ShouldBeIndexAsync(TempWebRoot.PageDocument("/sources/7"));
        crawler.Header("Vary").Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(".br")]
    [InlineData(".gz")]
    public async Task a_document_is_never_served_under_its_own_name(string suffix)
    {
        //Arrange
        using var client = _host.CreateClient();
        var file = PreRenderedPages.GetFile(SampleRoutes.Root, "/sources/compressed") + suffix;
        var named = PreRenderedPages.GetFile(SampleRoutes.Sales, "/");
        File.Exists(Path.Combine(_host.WebRoot.BuiltPath, file)).Should().BeTrue();

        //Act
        var paths = new[]
        {
            "/" + file, "//" + file, "/./" + file, "/x/../" + file, "/" + file.ToUpperInvariant(), "/" + file.Replace("prerendered/", "prerendered./", StringComparison.Ordinal),
            "/" + file.Replace("_codebrix", "%5Fcodebrix", StringComparison.Ordinal), "/" + file.Replace("/", "%5C", StringComparison.Ordinal), "/" + named,
        };

        //Assert
        foreach (var path in paths)
        {
            await (await client.SendWithAsync("GET", path, ("Accept-Encoding", "br, gzip"))).ShouldBePlainNotFoundAsync();
        }
    }

    [Theory]
    [InlineData("/_codebrix-prerendered")]
    [InlineData("/_codebrix-prerendered/")]
    public async Task the_folder_of_the_documents_is_an_address_like_any_other(string path)
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.TextAsync()).Should().Be(TempWebRoot.DefaultIndex);
    }

    [Theory]
    [InlineData("/status")]
    [InlineData("/sales/status")]
    public async Task a_controller_wins_over_a_prerendered_page(string path)
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);

        //Assert
        (await response.TextAsync()).Should().Be(SiteStatusController.Answer);
    }

    [Theory]
    [InlineData("POST", "/features")]
    [InlineData("PUT", "/sales/orders/42")]
    [InlineData("DELETE", "/")]
    public async Task only_GET_and_HEAD_are_answered(string method, string path)
    {
        //Arrange
        using var client = _host.CreateClient();

        //Act
        var response = await client.SendAsync(method, path, withMarker: true);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await response.TextAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task real_files_are_served_as_ever_and_a_file_that_is_never_served_hides_no_page()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(root =>
        {
            PreRenderedPagesFixture.WriteFiles(root);
            //A file without an extension has no content type, so its address is the application's.
            root.WriteBuilt("sources/7", "not a page");
        });
        using var client = host.CreateClient();

        //Act
        var index = await client.SendAsync("GET", "/index.html");
        var wasm = await client.SendAsync("GET", "/app.wasm");
        var withoutType = await client.SendAsync("GET", "/sources/7");

        //Assert
        await index.ShouldBeIndexAsync(TempWebRoot.DefaultIndex);
        (await wasm.BytesAsync()).Should().Equal(TempWebRoot.WasmBytes);
        await withoutType.ShouldBeIndexAsync(TempWebRoot.PageDocument("/sources/7"));
    }

    [Fact]
    public async Task the_answers_are_the_same_when_the_host_adds_routing_itself()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(PreRenderedPagesFixture.WriteFiles, useRouting: false);
        using var client = host.CreateClient();

        //Act
        var page = await client.SendWithAsync("GET", "/sources/compressed", ("Accept-Encoding", "br"));
        var noPage = await client.SendAsync("GET", "/no-route");
        var controller = await client.SendAsync("GET", "/status");

        //Assert
        page.Coding().Should().Be("br");
        Encoding.UTF8.GetString(await page.DecodedAsync()).Should().Be(TempWebRoot.PageDocument("/sources/compressed"));
        noPage.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await noPage.TextAsync()).Should().Be(TempWebRoot.DefaultIndex);
        (await controller.TextAsync()).Should().Be(SiteStatusController.Answer);
    }

    [Fact]
    public async Task a_missing_empty_or_unreadable_document_is_answered_with_the_index_html()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(PreRenderedPagesFixture.WriteFiles);
        using var client = host.CreateClient();
        string Document(string address) => Path.Combine(host.WebRoot.BuiltPath, PreRenderedPages.GetFile(SampleRoutes.Root, address));
        var before = await client.SendAsync("GET", "/features");

        //Act
        File.Delete(Document("/features"));
        await File.WriteAllTextAsync(Document("/sources/7"), string.Empty, TestContext.Current.CancellationToken);
        File.Delete(Document("/sources/Case"));
        Directory.CreateDirectory(Document("/sources/Case"));
        var answers = new List<HttpResponseMessage>
        {
            await client.SendAsync("GET", "/features"),
            await client.SendAsync("GET", "/sources/7"),
            await client.SendAsync("GET", "/sources/Case"),
        };
        if (!OperatingSystem.IsWindows() && Environment.UserName != "root")
        {
            File.SetUnixFileMode(Document("/"), UnixFileMode.None);
            answers.Add(await client.SendAsync("GET", "/"));
        }

        //Assert
        await before.ShouldBeIndexAsync(TempWebRoot.PageDocument("/features"));
        foreach (var answer in answers)
        {
            await answer.ShouldBeIndexAsync(TempWebRoot.DefaultIndex);
        }
    }

    [Fact]
    public async Task an_unreadable_copy_is_as_good_as_none()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(PreRenderedPagesFixture.WriteFiles);
        using var client = host.CreateClient();
        var document = Path.Combine(host.WebRoot.BuiltPath, PreRenderedPages.GetFile(SampleRoutes.Root, "/sources/compressed"));
        await File.WriteAllBytesAsync(document + ".br", Array.Empty<byte>(), TestContext.Current.CancellationToken);

        //Act
        var response = await client.SendWithAsync("GET", "/sources/compressed", ("Accept-Encoding", "br"));

        //Assert
        response.Coding().Should().BeNull();
        await response.ShouldBeIndexAsync(TempWebRoot.PageDocument("/sources/compressed"));
    }

    [Fact]
    public async Task without_precompressed_serving_the_document_itself_is_sent()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(PreRenderedPagesFixture.WriteFiles, options => options.ServePrecompressedFiles = false);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", "/sources/compressed", ("Accept-Encoding", "br, gzip"));

        //Assert
        response.Coding().Should().BeNull();
        await response.ShouldBeIndexAsync(TempWebRoot.PageDocument("/sources/compressed"));
    }

    [Theory]
    [InlineData(FrontendFilePrecedence.BuiltFrontendWins, true)]
    [InlineData(FrontendFilePrecedence.WebRootWins, false)]
    public async Task a_web_root_index_html_that_is_served_in_place_of_the_built_one_is_served_for_its_pages_too(FrontendFilePrecedence precedence, bool documents)
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(root =>
        {
            PreRenderedPagesFixture.WriteFiles(root);
            root.WriteOwn("index.html", TempWebRoot.OwnRootIndex);
        }, options => options.FilePrecedence = precedence);
        using var client = host.CreateClient();

        //Act
        var page = await client.SendAsync("GET", "/features");
        var named = await client.SendAsync("GET", "/sales/orders/42");

        //Assert
        await page.ShouldBeIndexAsync(documents ? TempWebRoot.PageDocument("/features") : TempWebRoot.OwnRootIndex);
        await named.ShouldBeIndexAsync(TempWebRoot.PageDocument("/orders/42"));
    }

    [Fact]
    public async Task documents_are_not_served_while_no_route_table_is_recorded()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(root =>
        {
            root.WriteBuiltFrontend(FrontendApplicationSet.FromNames(new[] { null, "sales" }));
            root.WritePreRendered(SampleRoutes.Root, "/features");
        });
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/features");

        //Assert
        await response.ShouldBeIndexAsync(TempWebRoot.DefaultIndex);
    }

    [Fact]
    public async Task applications_given_in_code_with_their_route_tables_are_served_the_same_way()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(PreRenderedPagesFixture.WriteFiles, applications: SampleRoutes.Applications);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/sales/orders/42");

        //Assert
        await response.ShouldBeIndexAsync(TempWebRoot.PageDocument("/orders/42"));
    }

    [Fact]
    public async Task while_offline_a_prerendered_page_answers_the_offline_page()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(PreRenderedPagesFixture.WriteFiles);
        using var client = host.CreateClient();

        //Act
        host.WebRoot.WriteOwn(PlatformBackendPaths.OfflineFileName, "Back soon.");
        var page = await client.SendAsync("GET", "/features");
        var noPage = await client.SendAsync("GET", "/no-route");
        host.WebRoot.DeleteOwn(PlatformBackendPaths.OfflineFileName);
        var after = await client.SendAsync("GET", "/features");

        //Assert
        page.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await page.TextAsync()).Should().Be("Back soon.");
        noPage.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await after.ShouldBeIndexAsync(TempWebRoot.PageDocument("/features"));
    }

    [Fact]
    public void prerendered_pages_give_no_warning_at_start_up()
        => _host.Logs.Messages(LogLevel.Warning).Should().BeEmpty();

    /// <summary>The headers of an answer that do not depend on the file's bytes or time.</summary>
    private static string[] HeadersOf(HttpResponseMessage response)
        => response.Headers.Concat(response.Content.Headers)
            .Where(h => h.Key is not ("ETag" or "Last-Modified" or "Content-Length" or "Date"))
            .Select(h => h.Key + ": " + string.Join(", ", h.Value))
            .OrderBy(h => h, StringComparer.Ordinal)
            .ToArray();
}
