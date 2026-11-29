using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.RustTools.Projects;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// <see cref="CrateMode.ApplicationAddsCrates"/> while <c>dx serve</c> runs: watches the
/// frontend's <c>Cargo.toml</c> and, a short moment after its CONTENT changed, works out the
/// crates the frontend adds again (the given refresh: fetched into the vendor folder beside the
/// provided crates, a conflict explained), so that dx's next rebuild finds a crate added since
/// the serve started without a restart. Only one refresh runs at a time; a change while one runs
/// is looked at when it ends. What happens is said through the given writer; nothing here stops
/// the serve.
/// </summary>
internal sealed class AddedCratesWatcher : IDisposable
{
    private readonly string _manifestPath;
    private readonly Func<CancellationToken, Task<string>> _refresh;
    private readonly Action<string> _say;
    private readonly TimeSpan _delay;
    private readonly CancellationTokenSource _stop;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _timerLock = new();
    private FileSystemWatcher _watcher;
    private Timer _timer;
    private byte[] _lastHash;
    private Task _latest = Task.CompletedTask;

    private AddedCratesWatcher(string manifestPath, Func<CancellationToken, Task<string>> refresh, Action<string> say, TimeSpan delay, CancellationToken cancellationToken)
    {
        _manifestPath = manifestPath;
        _refresh = refresh;
        _say = say;
        _delay = delay;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _lastHash = HashOf(manifestPath);
    }

    /// <summary>
    /// Starts watching a frontend's <c>Cargo.toml</c>. Its content at this moment is the one the
    /// crates were last worked out for.
    /// </summary>
    /// <param name="frontendDirectory">The frontend folder.</param>
    /// <param name="refresh">Works the crates out again; returns a sentence about what it did.
    /// A <see cref="FrontendBuildException"/> is said, not thrown on.</param>
    /// <param name="say">Where the progress lines go.</param>
    /// <param name="delay">How long the file must stay unchanged before the crates are worked out
    /// (an editor writes a file in several steps).</param>
    /// <param name="cancellationToken">Stops the watching (with the serve).</param>
    internal static AddedCratesWatcher Start(string frontendDirectory, Func<CancellationToken, Task<string>> refresh, Action<string> say, TimeSpan delay, CancellationToken cancellationToken)
    {
        var watcher = new AddedCratesWatcher(Path.Combine(frontendDirectory, CargoManifest.FileName), refresh, say, delay, cancellationToken);
        watcher._timer = new Timer(_ => watcher.OnQuiet(), null, Timeout.Infinite, Timeout.Infinite);
        var files = new FileSystemWatcher(frontendDirectory, CargoManifest.FileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            IncludeSubdirectories = false,
        };
        files.Changed += (_, _) => watcher.Touched();
        files.Created += (_, _) => watcher.Touched();
        files.Renamed += (_, _) => watcher.Touched();
        files.EnableRaisingEvents = true;
        watcher._watcher = files;
        return watcher;
    }

    /// <summary>The refresh started last (or a completed task), for the tests to wait on.</summary>
    internal Task Latest
    {
        get
        {
            lock (_timerLock)
            {
                return _latest;
            }
        }
    }

    /// <summary>
    /// Looks at the file now: when its content differs from the content the crates were last
    /// worked out for, works them out again. The timer calls this once the file is quiet.
    /// </summary>
    internal async Task CheckNowAsync()
    {
        var token = _stop.Token;
        try
        {
            await _gate.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            var hash = HashOf(_manifestPath);
            if (hash == null)
            {
                //Being written, or gone for a moment: look again later.
                Touched();
                return;
            }

            if (_lastHash != null && hash.AsSpan().SequenceEqual(_lastHash))
            {
                return;
            }

            _lastHash = hash;
            _say($"  the frontend's {CargoManifest.FileName} changed while dx serve runs: working out the crates it adds again ...");
            var outcome = await _refresh(token).ConfigureAwait(false);
            _say("  " + outcome);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The serve ended.
        }
        catch (FrontendBuildException exception)
        {
            _say("  " + exception.Message);
            _say("  dx serve goes on; correct the frontend's " + CargoManifest.FileName + " and save it again.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _say($"  the crates the frontend adds could not be worked out again ({exception.Message}); stop dx serve and start it again.");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stop.Cancel();
        _watcher?.Dispose();
        Task latest;
        lock (_timerLock)
        {
            _timer?.Dispose();
            _timer = null;
            latest = _latest;
        }

        //A refresh still running sees the cancellation; the source goes once it has ended.
        latest.ContinueWith(_ => _stop.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void Touched()
    {
        lock (_timerLock)
        {
            _timer?.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnQuiet()
    {
        lock (_timerLock)
        {
            if (_timer == null)
            {
                return;
            }

            _latest = CheckNowAsync();
        }
    }

    /// <summary>The SHA-256 of the file, or null when it cannot be read just now (an editor may be writing it).</summary>
    private static byte[] HashOf(string path)
    {
        try
        {
            return File.Exists(path) ? SHA256.HashData(File.ReadAllBytes(path)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
