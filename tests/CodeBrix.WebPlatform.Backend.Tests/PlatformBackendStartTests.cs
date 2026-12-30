using System;
using System.IO.Pipelines;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Internal;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using CodeBrix.WebPlatform.Backend.Tests.SampleBackend;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests;

/// <summary>
/// The platform's part of a start for prerendering, on a real Kestrel: the environment variable's
/// value is given to the services call directly, because the variable would reach every other
/// test of the process. That a backend process started with the variable is one of these is
/// proved by the FrontendBuilder's tests, which start one.
/// </summary>
public class PlatformBackendStartTests
{
    private static int FreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>A backend that names another address in code, redirects to https and is started for prerendering.</summary>
    private static async Task<(WebApplication App, ListLoggerProvider Logs)> StartAsync(TempWebRoot root, string address)
    {
        var logs = new ListLoggerProvider();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = BackendHost.SampleApplicationName,
            EnvironmentName = "Production",
            ContentRootPath = root.ContentRoot,
            WebRootPath = root.Path,
        });
        builder.WebHost.UseKestrel(k => k.Listen(IPAddress.Loopback, 0));
        builder.WebHost.UseUrls("http://127.0.0.1:1");
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        SampleApplication.AddServices(builder.Services);
        builder.Services.AddHttpsRedirection(o => o.HttpsPort = 443);
        PlatformBackendServiceCollectionExtensions.Add(builder.Services, null, address, null);
        var app = builder.Build();
        app.UseHttpsRedirection();
        app.UsePlatformBackend();
        app.MapGet("/api/scheme", (HttpContext context) => context.Request.Scheme);
        SampleApplication.UseApplication(app, true);
        app.Urls.Add("http://127.0.0.1:2");
        await app.StartAsync(TestContext.Current.CancellationToken);
        return (app, logs);
    }

    [Fact]
    public void IsForPreRendering_is_false_in_an_ordinary_start()
        => PlatformBackendStart.IsForPreRendering.Should().BeFalse();

    [Fact]
    public async Task a_start_for_prerendering_answers_at_the_builds_address_only_and_leaves_the_built_frontend_and_the_offline_file_alone()
    {
        //Arrange
        using var root = new TempWebRoot();
        root.WriteBuilt("index.html", "of an earlier build");
        root.WriteBuilt(FrontendManifest.FileName, "a manifest nobody can read");
        root.WriteOwn(PlatformBackendPaths.OfflineFileName, "offline");
        root.WriteOwn("words.json", "[1]");
        var address = $"http://127.0.0.1:{FreePort()}";
        using var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(address) };

        //Act
        var (app, logs) = await StartAsync(root, address);
        await using var running = app;
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.ToArray();
        var ready = await client.GetStringAsync(PreRenderingStart.ReadyPath, TestContext.Current.CancellationToken);
        var scheme = await client.GetStringAsync("/api/scheme", TestContext.Current.CancellationToken);
        var own = await client.GetStringAsync("/words.json", TestContext.Current.CancellationToken);
        var page = await client.GetAsync("/some/page", TestContext.Current.CancellationToken);
        var index = await client.GetAsync("/index.html", TestContext.Current.CancellationToken);

        //Assert
        addresses.Should().Equal(address);
        ready.Should().Be(Environment.ProcessId.ToString());
        scheme.Should().Be("https");
        own.Should().Be("[1]");
        page.StatusCode.Should().Be(HttpStatusCode.NotFound);
        index.StatusCode.Should().Be(HttpStatusCode.NotFound);
        logs.Entries.Where(e => !e.Message.Contains("file sources", StringComparison.Ordinal)).Should().BeEmpty("nothing is said about a frontend or the offline file");
    }

    [Fact]
    public async Task in_an_ordinary_start_nothing_answers_at_the_ready_path()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.GetAsync(PreRenderingStart.ReadyPath, TestContext.Current.CancellationToken);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("http://127.0.0.1:5001", "http://127.0.0.1:5001")]
    [InlineData(" http://127.0.0.1:5001/ ", "http://127.0.0.1:5001")]
    [InlineData("http://[::1]:5001", "http://[::1]:5001")]
    public void RequireAddress_takes_an_address_of_this_machine(string value, string expected)
        => PreRenderingRun.RequireAddress(value).Should().Be(expected);

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("https://127.0.0.1:5001")]
    [InlineData("http://0.0.0.0:5001")]
    [InlineData("http://192.168.0.4:5001")]
    [InlineData("http://www.example.com")]
    [InlineData("http://127.0.0.1:5001/portal")]
    [InlineData("http://me@127.0.0.1:5001")]
    public void AddPlatformBackend_refuses_an_address_others_could_reach_or_that_is_none(string value)
    {
        //Act
        Action act = () => PlatformBackendServiceCollectionExtensions.Add(new ServiceCollection(), null, value, null);

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{PreRenderingStart.AddressVariable} is \"{value}\"*Remove it for an ordinary start*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AddPlatformBackend_adds_nothing_to_an_ordinary_start(string value)
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        PlatformBackendServiceCollectionExtensions.Add(services, null, value, () => throw new InvalidOperationException("Nobody may read the input."));

        //Assert
        services.Any(s => s.ServiceType == typeof(PreRenderingRun)).Should().BeFalse();
    }

    [Fact]
    public async Task the_end_of_the_input_is_noticed_and_nothing_before_it()
    {
        //Arrange
        var pipe = new Pipe();
        var ended = new TaskCompletionSource();

        //Act
        PreRenderingRun.EndWith(() => pipe.Reader.AsStream(), ended.SetResult);
        await pipe.Writer.WriteAsync(new byte[] { 1, 2, 3 }, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        var early = ended.Task.IsCompleted;
        await pipe.Writer.CompleteAsync();
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        //Assert
        early.Should().BeFalse();
    }
}
