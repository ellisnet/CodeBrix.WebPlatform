using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Serving;

/// <summary>
/// The status 404 for an address that is no page of an application whose route table is
/// recorded, with the application's index.html as the body
/// (PlatformBackendOptions.TreatCatchAllRouteAsNotFound).
/// </summary>
public sealed class NotFoundStatusFixture : IAsyncLifetime
{
    public BackendHost Host { get; private set; }

    /// <summary>The same site with TreatCatchAllRouteAsNotFound switched off.</summary>
    public BackendHost CatchAllIsAPage { get; private set; }

    public async ValueTask InitializeAsync()
    {
        Host = await BackendHost.StartAsync(WriteFiles);
        CatchAllIsAPage = await BackendHost.StartAsync(WriteFiles, options => options.TreatCatchAllRouteAsNotFound = false);
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        await CatchAllIsAPage.DisposeAsync();
    }

    private static void WriteFiles(TempWebRoot root)
    {
        root.WriteBuiltFrontend(SampleRoutes.Applications);
        root.WriteWithCopies("sales/index.html", Encoding.UTF8.GetBytes(TempWebRoot.NamedIndex("sales")));
    }
}

public class NotFoundStatusTests : IClassFixture<NotFoundStatusFixture>
{
    private readonly NotFoundStatusFixture _fixture;

    public NotFoundStatusTests(NotFoundStatusFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Index(string application) => application == null ? TempWebRoot.DefaultIndex : TempWebRoot.NamedIndex(application);

    [Theory]
    [InlineData("/no-such-page", null)]
    [InlineData("/sources", null)]
    [InlineData("/sources/7/more", null)]
    [InlineData("/Features", null)]
    [InlineData("/assets/generated", null)]
    [InlineData("/sales/no-such-page", "sales")]
    [InlineData("/sales/orders/7/more?x=1", "sales")]
    public async Task an_address_only_the_top_level_catch_all_route_takes_is_404_or_200_as_the_option_says(string path, string application)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();
        using var other = _fixture.CatchAllIsAPage.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);
        var switchedOff = await other.SendAsync("GET", path);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Header("Content-Type").Should().Be("text/html; charset=utf-8");
        response.Header("Cache-Control").Should().Be("no-cache");
        response.Header("X-Frame-Options").Should().Be("DENY");
        (await response.TextAsync()).Should().Be(Index(application));
        await switchedOff.ShouldBeIndexAsync(Index(application));
    }

    [Theory]
    [InlineData("/help/no-such-page", "help")]
    [InlineData("/help/topics", "help")]
    [InlineData("/HELP/topics/7", "help")]
    [InlineData("/Sales/orders/7", "sales")]
    public async Task an_address_no_route_takes_is_404_whatever_the_option_says(string path, string application)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();
        using var other = _fixture.CatchAllIsAPage.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);
        var switchedOff = await other.SendAsync("GET", path);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.TextAsync()).Should().Be(Index(application));
        switchedOff.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await switchedOff.TextAsync()).Should().Be(Index(application));
    }

    [Theory]
    [InlineData("/", null)]
    [InlineData("/features", null)]
    [InlineData("/features/", null)]
    [InlineData("/sources/no-such-source", null)]
    [InlineData("/caf%C3%A9/x", null)]
    [InlineData("/old/7", null)]
    [InlineData("/lab", null)]
    [InlineData("/app/clients", null)]
    [InlineData("/docs/any/thing/below", null)]
    [InlineData("/index.html", null)]
    [InlineData("/sales", "sales")]
    [InlineData("/sales/", "sales")]
    [InlineData("/sales/orders/7", "sales")]
    [InlineData("/help/topics/7", "help")]
    [InlineData("/admin", "admin")]
    [InlineData("/admin/no-such-page", "admin")]
    [InlineData("/Admin/no-such-page", "admin")]
    public async Task every_routes_address_and_every_address_of_an_application_without_a_table_is_200(string path, string application)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);

        //Assert
        await response.ShouldBeIndexAsync(Index(application));
    }

    [Fact]
    public async Task HEAD_is_404_too_without_a_body()
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();

        //Act
        var response = await client.SendAsync("HEAD", "/no-such-page");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentLength.Should().Be(TempWebRoot.DefaultIndex.Length);
        (await response.TextAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/no-such-page", null)]
    [InlineData("/sales/no-such-page", "br")]
    public async Task conditional_and_range_requests_do_not_change_a_404(string path, string coding)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();
        var first = await client.SendWithAsync("GET", path, ("Accept-Encoding", "br"));
        var tag = first.Headers.ETag.Tag;
        var date = first.Content.Headers.LastModified.Value.ToString("R");

        //Act
        var answers = new[]
        {
            first,
            await client.SendWithAsync("GET", path, ("Accept-Encoding", "br"), ("If-None-Match", tag)),
            await client.SendWithAsync("GET", path, ("Accept-Encoding", "br"), ("If-Modified-Since", date)),
            await client.SendWithAsync("GET", path, ("Accept-Encoding", "br"), ("If-Match", "\"other\"")),
            await client.SendWithAsync("GET", path, ("Accept-Encoding", "br"), ("Range", "bytes=0-3"), ("If-Range", tag)),
        };

        //Assert
        foreach (var answer in answers)
        {
            answer.StatusCode.Should().Be(HttpStatusCode.NotFound);
            answer.Coding().Should().Be(coding);
            Encoding.UTF8.GetString(await answer.DecodedAsync()).Should().Be(coding == null ? TempWebRoot.DefaultIndex : TempWebRoot.NamedIndex("sales"));
        }
    }

    [Theory]
    [InlineData("/assets/missing.js")]
    [InlineData("/no-such-file.pdf")]
    [InlineData("/sales/orders/v1.2")]
    public async Task a_missing_file_stays_a_404_without_the_application(string path)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", path);

        //Assert
        await response.ShouldBePlainNotFoundAsync();
        (await response.TextAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData("GET", "/api")]
    [InlineData("GET", "/api/no-such-route")]
    [InlineData("POST", "/API/no-such-route")]
    public async Task an_unknown_api_address_keeps_its_own_answer(string method, string path)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();

        //Act
        var response = await client.SendAsync(method, path, withMarker: true);

        //Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task without_the_unknown_api_answer_an_api_address_is_still_never_an_index_html()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(root => root.WriteBuiltFrontend(SampleRoutes.Applications),
            options => options.AnswerUnknownApiRoutes = false);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/api/no-such-route");

        //Assert
        await response.ShouldBePlainNotFoundAsync();
    }

    [Theory]
    [InlineData("POST", "/no-such-page")]
    [InlineData("DELETE", "/sales/no-such-page")]
    public async Task other_methods_stay_405(string method, string path)
    {
        //Arrange
        using var client = _fixture.Host.CreateClient();

        //Act
        var response = await client.SendAsync(method, path, withMarker: true);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task an_application_without_an_index_html_stays_a_404_without_a_body()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(root =>
        {
            root.WriteBuiltFrontend(SampleRoutes.Applications);
            root.WritePreRendered(SampleRoutes.Sales, "/orders/42");
            File.Delete(Path.Combine(root.BuiltPath, "sales", "index.html"));
        });
        using var client = host.CreateClient();

        //Act
        var page = await client.SendAsync("GET", "/sales/orders/42");
        var noPage = await client.SendAsync("GET", "/sales/no-such-page");

        //Assert
        await page.ShouldBePlainNotFoundAsync();
        await noPage.ShouldBePlainNotFoundAsync();
    }
}
