using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// The application's own built backend, started for the time in which pages are prerendered: the
/// pages ask it for their data. It is told so (<see cref="PreRenderingStart.AddressVariable"/>),
/// is given a free port of this machine that only this machine reaches, and is ready when it
/// answers <see cref="PreRenderingStart.ReadyPath"/> with its own process id. It never outlives
/// the build: disposing it ends it with every process it started, and when the build itself is
/// ended from outside, the end of the backend's standard input tells the backend to stop.
/// </summary>
internal sealed class PreRenderBackend : IPreRenderBackend
{
    /// <summary>How often another port is tried when one is taken between looking and starting.</summary>
    internal const int PortAttempts = 3;

    /// <summary>What .NET names the reason a server cannot have its port, in every language of the machine.</summary>
    private const string PortTakenText = "AddressInUseException";

    private static readonly TimeSpan StopTime = TimeSpan.FromSeconds(10);

    private readonly Process _process;
    private readonly HttpClient _client;
    private readonly LastLines _output;
    private readonly TaskCompletionSource _ended;

    private PreRenderBackend(string address, Process process, LastLines output, TaskCompletionSource ended)
    {
        Address = address;
        _process = process;
        _output = output;
        _ended = ended;
        //No proxy of the machine may stand between the build and 127.0.0.1.
        _client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(5) };
    }

    /// <inheritdoc />
    public string Address { get; }

    /// <inheritdoc />
    public Task Ended => _ended.Task;

    /// <inheritdoc />
    public string LastOutput => _output.ToString();

    /// <summary>The process, for the tests.</summary>
    internal int ProcessId => _process.Id;

    /// <summary>Starts a backend and waits until it answers.</summary>
    /// <param name="assembly">The backend's assembly, in the folder its build left it in.</param>
    /// <param name="workingDirectory">The current directory it is started in, which is its content root.</param>
    /// <param name="variables">The developer's environment variables for it.</param>
    /// <param name="timeLimit">How long it may take to answer; <see cref="Timeout.InfiniteTimeSpan"/> for any time.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <exception cref="FrontendBuildException">It cannot be started, ends, or does not answer in time.</exception>
    internal static async Task<PreRenderBackend> StartAsync(string assembly, string workingDirectory, IEnumerable<KeyValuePair<string, string>> variables, TimeSpan timeLimit, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var backend = Start(assembly, workingDirectory, variables, $"http://127.0.0.1:{FreePort()}");
            try
            {
                if (await backend.WaitUntilReadyAsync(assembly, timeLimit, attempt < PortAttempts, cancellationToken).ConfigureAwait(false))
                {
                    return backend;
                }
            }
            catch
            {
                await backend.DisposeAsync().ConfigureAwait(false);
                throw;
            }

            await backend.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>The program and the arguments a built backend is started with: its own program when it brings its own .NET, else the machine's <c>dotnet</c>.</summary>
    internal static (string Program, IReadOnlyList<string> Arguments) GetCommand(string assembly)
    {
        var program = Path.ChangeExtension(assembly, OperatingSystem.IsWindows() ? ".exe" : null);
        return IsSelfContained(Path.ChangeExtension(assembly, ".runtimeconfig.json")) && File.Exists(program)
            ? (program, Array.Empty<string>())
            : ("dotnet", new[] { "exec", assembly });
    }

    /// <summary>
    /// The environment of a backend that is started for prerendering: the developer's variables,
    /// then the build's, which win.
    /// </summary>
    internal static IReadOnlyDictionary<string, string> GetEnvironment(IEnumerable<KeyValuePair<string, string>> variables, string address)
    {
        var environment = new Dictionary<string, string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var variable in variables)
        {
            environment[variable.Key] = variable.Value;
        }

        environment[PreRenderingStart.AddressVariable] = address;
        //The same in ASP.NET Core's own words, so that nothing reads another address out of the environment.
        environment["ASPNETCORE_URLS"] = address;
        environment["ASPNETCORE_PREFERHOSTINGURLS"] = "true";
        environment["ASPNETCORE_HTTP_PORTS"] = null;
        environment["ASPNETCORE_HTTPS_PORTS"] = null;
        //The requests are for 127.0.0.1, which a site's own list of host names does not have.
        environment["AllowedHosts"] = "*";
        return environment;
    }

    /// <summary>A port of this machine that nothing listens at.</summary>
    internal static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <inheritdoc />
    public async Task<bool> AnswersAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _client.GetStringAsync(Address + PreRenderingStart.ReadyPath, cancellationToken).ConfigureAwait(false) == _process.Id.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        try
        {
            //With everything it has started. It has nothing of its own to finish.
            _process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException || e is Win32Exception || e is AggregateException || e is NotSupportedException)
        {
            //Already gone.
        }

        using (var limit = new CancellationTokenSource(StopTime))
        {
            try
            {
                await _process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                //A child that nobody can end holds its output open; the backend itself is gone.
            }
        }

        _process.Dispose();
    }

    private static PreRenderBackend Start(string assembly, string workingDirectory, IEnumerable<KeyValuePair<string, string>> variables, string address)
    {
        var (program, arguments) = GetCommand(assembly);
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var variable in GetEnvironment(variables, address))
        {
            start.Environment[variable.Key] = variable.Value;
        }

        var output = new LastLines(60);
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => output.Add(e.Data);
        process.ErrorDataReceived += (_, e) => output.Add(e.Data);
        //Not before its last lines have arrived, unless a process it started holds its output open.
        process.Exited += async (_, _) =>
        {
            try
            {
                await Task.WhenAny(process.WaitForExitAsync(), Task.Delay(TimeSpan.FromSeconds(2))).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                //The build has stopped it and let go of it already.
            }

            ended.TrySetResult();
        };
        try
        {
            process.Start();
        }
        catch (Exception e) when (e is Win32Exception || e is FileNotFoundException)
        {
            process.Dispose();
            throw new FrontendBuildException($"The backend could not be started for the pages' data: '{program}' cannot be run ({e.Message}).", e);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new PreRenderBackend(address, process, output, ended);
    }

    /// <summary>Waits until the backend answers; false when its port was taken by something else and another may be tried.</summary>
    private async Task<bool> WaitUntilReadyAsync(string assembly, TimeSpan timeLimit, bool mayTryAnotherPort, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        while (!Ended.IsCompleted)
        {
            if (await AnswersAsync(cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            if (timeLimit != Timeout.InfiniteTimeSpan && watch.Elapsed > timeLimit)
            {
                throw new FrontendBuildException(
                    $"The backend '{assembly}' was started for the data of the pages to prerender, and did not answer within {timeLimit}. "
                    + "Look at what it does before it runs: with PlatformBackendStart.IsForPreRendering its program leaves out what the pages do not need, such as migrations, workers and calls to other services. "
                    + $"It must call AddPlatformBackend, as every platform backend does. If it only needs longer, set {nameof(PlatformFrontendOptions)}.{nameof(PlatformFrontendOptions.BackendStartTimeLimit)}. "
                    + "The built frontend was not changed." + LastOutputText());
            }

            await Task.WhenAny(Ended, Task.Delay(100, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (mayTryAnotherPort && LastOutput.Contains(PortTakenText, StringComparison.Ordinal))
        {
            return false;
        }

        throw new FrontendBuildException(
            $"The backend '{assembly}' was started for the data of the pages to prerender, and ended before it answered (exit code {ExitCode()}). "
            + $"It was started in '{_process.StartInfo.WorkingDirectory}' with the environment of the build program; what else it needs, such as a connection string or ASPNETCORE_ENVIRONMENT, goes into {nameof(PlatformFrontendOptions)}.{nameof(PlatformFrontendOptions.BackendEnvironmentVariables)}. "
            + "What only an ordinary start needs, its program can leave out by asking PlatformBackendStart.IsForPreRendering. The built frontend was not changed." + LastOutputText());
    }

    private string LastOutputText() => LastOutput.Length == 0 ? " It wrote nothing." : " Its output ended with:" + Environment.NewLine + LastOutput;

    private string ExitCode()
    {
        try
        {
            return _process.ExitCode.ToString(CultureInfo.InvariantCulture);
        }
        catch (InvalidOperationException)
        {
            return "unknown";
        }
    }

    /// <summary>Whether a runtime configuration is that of a program with .NET in its own folder.</summary>
    private static bool IsSelfContained(string runtimeConfiguration)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(runtimeConfiguration), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return document.RootElement.TryGetProperty("runtimeOptions", out var options) && options.TryGetProperty("includedFrameworks", out _);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException || e is InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>The last lines of a program that runs for long.</summary>
    private sealed class LastLines
    {
        private readonly Queue<string> _lines = new();
        private readonly int _count;

        internal LastLines(int count)
        {
            _count = count;
        }

        internal void Add(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            lock (_lines)
            {
                _lines.Enqueue(line);
                if (_lines.Count > _count)
                {
                    _lines.Dequeue();
                }
            }
        }

        public override string ToString()
        {
            lock (_lines)
            {
                return OutputText.Tail(string.Join('\n', _lines), _count);
            }
        }
    }
}
