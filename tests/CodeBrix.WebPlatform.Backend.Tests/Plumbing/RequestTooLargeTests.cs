using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Plumbing;

/// <summary>
/// A request the SERVER refuses while the application reads it - a body over Kestrel's
/// request-size limit - on a real Kestrel (the in-memory test server does not enforce the
/// limit): below /api it gets the standard problem body (413, "The request is too large."),
/// with the security headers, and no unhandled exception is logged; elsewhere it is left to
/// the server.
/// </summary>
public class RequestTooLargeTests
{
    private const long Limit = 1024;

    private static async Task<(WebApplication App, Uri Address, ListLoggerProvider Logs, TempWebRoot WebRoot)> StartKestrelAsync()
    {
        var webRoot = new TempWebRoot();
        var logs = new ListLoggerProvider();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = BackendHost.SampleApplicationName,
            EnvironmentName = "Production",
            ContentRootPath = webRoot.ContentRoot,
            WebRootPath = webRoot.Path,
        });
        builder.WebHost.UseKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = Limit;
            k.Listen(IPAddress.Loopback, 0);
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        builder.Services.AddPlatformBackend(o =>
        {
            o.RequireRequestMarker = false;
            o.ServeFrontendApplications = false;
        });
        var app = builder.Build();
        app.UsePlatformBackend();
        app.UseRouting();
        app.MapPost("/api/notes", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            return Results.Ok((await reader.ReadToEndAsync(context.RequestAborted)).Length);
        });
        app.MapPost("/upload", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            return Results.Ok((await reader.ReadToEndAsync(context.RequestAborted)).Length);
        });
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.First();
        return (app, new Uri(address), logs, webRoot);
    }

    [Fact]
    public async Task a_body_over_the_servers_size_limit_below_api_gets_413_with_the_standard_body_and_logs_no_unhandled_error()
    {
        //Arrange
        var (app, address, logs, webRoot) = await StartKestrelAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = address };
            using var tooLarge = new StringContent(new string('a', (int)Limit * 4), Encoding.UTF8, "text/plain");
            using var small = new StringContent("short", Encoding.UTF8, "text/plain");

            //Act
            using var response = await client.PostAsync("/api/notes", tooLarge, TestContext.Current.CancellationToken);
            var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            using var fine = await client.PostAsync("/api/notes", small, TestContext.Current.CancellationToken);

            //Assert
            response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
            response.Content.Headers.ContentType.Should().NotBeNull("the answer carries the standard problem body");
            response.Content.Headers.ContentType.MediaType.Should().Be("application/problem+json");
            response.Headers.Contains("X-Content-Type-Options").Should().BeTrue("the answer passes the platform's security headers like any other");
            using var problem = JsonDocument.Parse(body);
            problem.RootElement.GetProperty("title").GetString().Should().Be(ApiProblems.RequestTooLargeTitle);
            problem.RootElement.GetProperty("status").GetInt32().Should().Be(413);
            problem.RootElement.GetProperty("code").GetString().Should().Be("validation_failed");
            fine.StatusCode.Should().Be(HttpStatusCode.OK);
            logs.Entries.Where(e => e.Level >= LogLevel.Error).Should().BeEmpty("the client's too large request is no fault of the backend");
        }
        finally
        {
            await app.StopAsync(TestContext.Current.CancellationToken);
            await app.DisposeAsync();
            webRoot.Dispose();
        }
    }

    [Fact]
    public async Task a_body_over_the_size_limit_outside_api_is_left_to_the_server()
    {
        //Arrange
        var (app, address, _, webRoot) = await StartKestrelAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = address };
            using var tooLarge = new StringContent(new string('a', (int)Limit * 4), Encoding.UTF8, "text/plain");

            //Act
            using var response = await client.PostAsync("/upload", tooLarge, TestContext.Current.CancellationToken);
            var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            //Assert
            response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
            body.Should().BeEmpty();
        }
        finally
        {
            await app.StopAsync(TestContext.Current.CancellationToken);
            await app.DisposeAsync();
            webRoot.Dispose();
        }
    }
}
