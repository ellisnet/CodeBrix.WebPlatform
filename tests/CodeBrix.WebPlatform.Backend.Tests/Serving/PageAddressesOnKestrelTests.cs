using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using CodeBrix.WebPlatform.Core.PreRendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Serving;

/// <summary>
/// Percent-encoded addresses as they arrive on the wire, on a real Kestrel, whose own decoding
/// of a request's path decides which address the backend sees (the in-memory test server's
/// client decodes by itself).
/// </summary>
public sealed class PageAddressesOnKestrelTests : IAsyncLifetime
{
    private readonly TempWebRoot _webRoot = new();
    private WebApplication _app;
    private Uri _address;

    public async ValueTask InitializeAsync()
    {
        _webRoot.WriteBuiltFrontend(SampleRoutes.Applications);
        foreach (var address in new[] { "/", "/sources/a%20b%3F%25", "/sources/%2541", "/sources/A", "/caf%C3%A9/Zo%C3%AB", "/sources/x%5Cy" })
        {
            //"%2541" is the text "%41", which cannot be told from other addresses and so has no document.
            if (PreRenderedPages.GetFile(SampleRoutes.Root, address) != null)
            {
                _webRoot.WritePreRendered(SampleRoutes.Root, address);
            }
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = BackendHost.SampleApplicationName,
            EnvironmentName = "Production",
            ContentRootPath = _webRoot.ContentRoot,
            WebRootPath = _webRoot.Path,
        });
        builder.WebHost.UseKestrel(k => k.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddPlatformBackend();
        _app = builder.Build();
        _app.UsePlatformBackend();
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _address = new Uri(_app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.First());
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
        _webRoot.Dispose();
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/?x=1", "/")]
    [InlineData("/sources/../", "/")]
    [InlineData("/sources/a%20b%3f%25", "/sources/a%20b%3F%25")]
    [InlineData("/caf%c3%a9/Zo%c3%ab/", "/caf%C3%A9/Zo%C3%AB")]
    [InlineData("/%73ources/x%5cy", "/sources/x%5Cy")]
    [InlineData("/sources/A", "/sources/A")]
    [InlineData("/sources/%41", "/sources/A")]
    [InlineData("/sources/%2541", null)]
    [InlineData("/sources/a%2Fb", null)]
    [InlineData("/sources/%FF", null)]
    [InlineData("/sources//", null)]
    public async Task each_address_gets_its_own_pages_document_or_the_index_html(string target, string document)
    {
        //Act
        var (status, body) = await GetAsync(target);

        //Assert
        status.Should().Be(200);
        body.Should().Be(document == null ? TempWebRoot.DefaultIndex : TempWebRoot.PageDocument(document));
    }

    [Theory]
    [InlineData("/sources/a/b")]
    [InlineData("/%2Fsources/a")]
    [InlineData("/Sources/A")]
    public async Task an_address_of_no_route_is_404(string target)
    {
        //Act
        var (status, body) = await GetAsync(target);

        //Assert
        status.Should().Be(404);
        body.Should().Be(TempWebRoot.DefaultIndex);
    }

    /// <summary>Sends a GET with the target exactly as given and reads the answer to its end.</summary>
    private async Task<(int Status, string Body)> GetAsync(string target)
    {
        var token = TestContext.Current.CancellationToken;
        using var socket = new TcpClient();
        await socket.ConnectAsync(IPAddress.Loopback, _address.Port, token);
        await using var stream = socket.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"GET {target} HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n"), token);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var answer = await reader.ReadToEndAsync(token);
        var end = answer.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        return (int.Parse(answer.Split(' ')[1], CultureInfo.InvariantCulture), answer.Substring(end + 4));
    }
}
