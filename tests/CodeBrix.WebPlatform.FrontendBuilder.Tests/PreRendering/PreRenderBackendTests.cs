using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.PreRendering;

/// <summary>A real backend, started and stopped as a build that prerenders does it.</summary>
public class PreRenderBackendTests
{
    private static Task<PreRenderBackend> Start(TempFolder folder, string behaviour = "", TimeSpan? limit = null, CancellationToken? token = null, string assembly = null)
        => PreRenderBackend.StartAsync(assembly ?? SampleSite.Assembly, folder.Path, SampleSite.Behaving(behaviour), limit ?? TimeSpan.FromMinutes(2), token ?? TestContext.Current.CancellationToken);

    /// <summary>The process id the backend that hangs writes into its current directory.</summary>
    private static int ProcessIdIn(TempFolder folder) => int.Parse(File.ReadAllText(folder.Combine("process-id.txt")), CultureInfo.InvariantCulture);

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>With "elsewhere" the program names another address in code, which must not count.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("elsewhere")]
    public async Task StartAsync_gives_a_backend_that_knows_what_it_is_for_and_is_gone_when_disposed(string behaviour)
    {
        //Arrange
        using var folder = new TempFolder();
        using var client = new HttpClient();

        //Act
        var backend = await Start(folder, behaviour);
        var start = await client.GetStringAsync(backend.Address + "/api/start", TestContext.Current.CancellationToken);
        var answers = await backend.AnswersAsync(TestContext.Current.CancellationToken);
        var output = backend.LastOutput;
        var ended = backend.Ended.IsCompleted;
        var id = backend.ProcessId;
        var wasRunning = IsRunning(id);
        await backend.DisposeAsync();

        //Assert
        backend.Address.Should().StartWith("http://127.0.0.1:");
        start.Should().Be("started to prerender the pages");
        answers.Should().BeTrue();
        output.Should().Contain($"for prerendering: True; address: {backend.Address}; current: {folder.RealPath}").And.NotContain("Here the database would be brought up to date.");
        ended.Should().BeFalse();
        wasRunning.Should().BeTrue();
        IsRunning(id).Should().BeFalse();
    }

    [Fact]
    public async Task StartAsync_of_a_backend_that_ends_says_what_it_wrote_and_what_to_do()
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        Func<Task> act = () => Start(folder, "ends");

        //Assert
        (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("ended before it answered (exit code 3)").And.Contain("    The database is not there.")
            .And.Contain("PlatformBackendStart.IsForPreRendering").And.Contain("BackendEnvironmentVariables").And.Contain("The built frontend was not changed.");
    }

    [Fact]
    public async Task StartAsync_of_a_backend_that_does_not_answer_in_time_stops_it()
    {
        //Arrange
        using var folder = new TempFolder();
        var watch = Stopwatch.StartNew();

        //Act
        Func<Task> act = () => Start(folder, "hangs", TimeSpan.FromSeconds(5));

        //Assert
        (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("did not answer within 00:00:05").And.Contain("    Waiting for the database ...").And.Contain("BackendStartTimeLimit");
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromMinutes(1));
        IsRunning(ProcessIdIn(folder)).Should().BeFalse();
    }

    [Fact]
    public async Task StartAsync_that_is_cancelled_leaves_no_backend()
    {
        //Arrange
        using var folder = new TempFolder();
        using var stop = new CancellationTokenSource();

        //Act
        var start = Start(folder, "hangs", Timeout.InfiniteTimeSpan, stop.Token);
        while (!File.Exists(folder.Combine("process-id.txt")) || File.ReadAllText(folder.Combine("process-id.txt")).Length == 0)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        var wasRunning = IsRunning(ProcessIdIn(folder));
        await stop.CancelAsync();
        Func<Task> act = () => start;

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        wasRunning.Should().BeTrue();
        IsRunning(ProcessIdIn(folder)).Should().BeFalse();
    }

    [Fact]
    public async Task Ended_completes_when_the_backend_goes_away_by_itself()
    {
        //Arrange
        using var folder = new TempFolder();
        await using var backend = await Start(folder, "ends later");

        //Act
        await backend.Ended.WaitAsync(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);
        var answers = await backend.AnswersAsync(TestContext.Current.CancellationToken);

        //Assert
        answers.Should().BeFalse();
        backend.LastOutput.Should().Contain("The database went away.");
    }

    [Fact]
    public void GetEnvironment_adds_the_developers_variables_and_lets_none_of_them_change_the_builds()
    {
        //Arrange
        var variables = new Dictionary<string, string> { ["ConnectionStrings__Main"] = "x", ["ASPNETCORE_URLS"] = "http://*:80", [PreRenderingStart.AddressVariable] = "" };

        //Act
        var environment = PreRenderBackend.GetEnvironment(variables, "http://127.0.0.1:5");

        //Assert
        environment["ConnectionStrings__Main"].Should().Be("x");
        environment["ASPNETCORE_URLS"].Should().Be("http://127.0.0.1:5");
        environment[PreRenderingStart.AddressVariable].Should().Be("http://127.0.0.1:5");
        environment["ASPNETCORE_HTTPS_PORTS"].Should().BeNull();
        environment["AllowedHosts"].Should().Be("*");
    }

    [Fact]
    public void GetCommand_starts_a_backend_with_a_runtime_of_its_own_by_its_own_program()
    {
        //Arrange
        using var folder = new TempFolder();
        var assembly = folder.Write("My.Backend.dll", string.Empty);
        var program = folder.Write(OperatingSystem.IsWindows() ? "My.Backend.exe" : "My.Backend", string.Empty);
        folder.Write("My.Backend.runtimeconfig.json", "{\"runtimeOptions\":{\"tfm\":\"net10.0\",\"framework\":{\"name\":\"Microsoft.AspNetCore.App\"}}}");

        //Act
        var (shared, arguments) = PreRenderBackend.GetCommand(assembly);
        folder.Write("My.Backend.runtimeconfig.json", "{\"runtimeOptions\":{\"tfm\":\"net10.0\",\"includedFrameworks\":[]}}");
        var (own, none) = PreRenderBackend.GetCommand(assembly);

        //Assert
        shared.Should().Be("dotnet");
        arguments.Should().Equal("exec", assembly);
        own.Should().Be(program);
        none.Should().BeEmpty();
    }

    [Fact]
    public void FreePort_gives_a_port_of_this_machine()
        => PreRenderBackend.FreePort().Should().BeInRange(1024, IPEndPoint.MaxPort);
}
