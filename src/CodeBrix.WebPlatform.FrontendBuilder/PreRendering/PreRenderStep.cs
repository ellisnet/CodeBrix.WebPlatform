using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// The build step that prerenders the pages of the applications for which that is on.
/// <list type="number">
/// <item><see cref="PrepareAsync"/>, before the built frontend folder is touched, does the whole
/// work: it compiles each frontend for this machine, starts the backend once for all of them,
/// draws every page into a folder of its own below the frontend's <c>target</c>, and stops the
/// backend. Whatever stops the build stops it here, so the old site stays whole.</item>
/// <item><c>Write</c>, after the applications are in their places, moves the documents to
/// where the backend looks for them, writes the list of the pages, compresses, and removes the
/// documents of applications that are no longer prerendered: all of them in a debug build.</item>
/// </list>
/// A page that cannot be prerendered is reported and the build goes on. What would keep EVERY
/// page of an application from being prerendered (it does not compile for this machine, does not
/// start through the platform, the backend does not run) stops the build: the site would look
/// right and lack what the developer switched on.
/// </summary>
internal sealed class PreRenderStep : IDisposable
{
    /// <summary>The start of the names of the folders the pages are drawn into, in a frontend's <c>target</c> folder.</summary>
    internal const string WorkFolderPrefix = "prerendered-pages-";

    /// <summary>How often a build that draws many pages says how far it is.</summary>
    private static readonly TimeSpan ProgressTime = TimeSpan.FromSeconds(15);

    private readonly List<Drawn> _drawn = new();
    private readonly List<string> _workFolders = new();
    private readonly PreRenderTools _tools;

    private PreRenderStep(PreRenderTools tools)
    {
        _tools = tools;
    }

    /// <summary>One application's pages, drawn.</summary>
    private sealed record Drawn(PreRenderApplication Application, IReadOnlyList<string> Warnings, IReadOnlyList<PageOutcome> Outcomes, PageRenderer Renderer, TimeSpan Elapsed);

    /// <summary>The compiler's warnings about an application that only the build for this machine gave.</summary>
    internal IReadOnlyList<string> WarningsOf(ApplicationPlan plan) => _drawn.FirstOrDefault(d => d.Application.Plan == plan)?.Warnings ?? Array.Empty<string>();

    /// <summary>Draws the pages.</summary>
    /// <param name="applications">The applications whose pages this build prerenders; empty for none.</param>
    /// <param name="tools">What it works with.</param>
    /// <param name="cancellationToken">Stops everything, the backend too.</param>
    /// <exception cref="FrontendBuildException">No page of an application can be prerendered; the message says why and what to do.</exception>
    internal static async Task<PreRenderStep> PrepareAsync(IReadOnlyList<PreRenderApplication> applications, PreRenderTools tools, CancellationToken cancellationToken)
    {
        var step = new PreRenderStep(tools);
        try
        {
            await step.DrawAsync(applications, cancellationToken).ConfigureAwait(false);
            return step;
        }
        catch
        {
            step.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Puts the documents in their places, and removes those that no longer belong there.
    /// </summary>
    /// <param name="directory">The built frontend folder, with the applications in their places.</param>
    /// <param name="notPreRendered">The registered applications that are not prerendered in this kind of build.</param>
    /// <param name="compression">The compressed copies the build makes.</param>
    /// <param name="extensions">The extensions of the files it makes them of.</param>
    /// <param name="cancellationToken">Stops the work between files.</param>
    /// <returns>What was done, by application.</returns>
    /// <exception cref="FrontendBuildException">A file could not be written or removed.</exception>
    internal IReadOnlyDictionary<ApplicationPlan, FrontendPreRenderingResult> Write(string directory, IEnumerable<ApplicationPlan> notPreRendered, FrontendCompression compression, IReadOnlyCollection<string> extensions, CancellationToken cancellationToken)
    {
        var results = new Dictionary<ApplicationPlan, FrontendPreRenderingResult>();
        try
        {
            foreach (var plan in notPreRendered)
            {
                if (PreRenderedPages.Remove(directory, plan.Application))
                {
                    _tools.Say($"Removed the prerendered pages an earlier build left of {plan.Subject}.");
                }
            }

            foreach (var drawn in _drawn)
            {
                var result = Write(directory, drawn, compression, extensions, cancellationToken);
                results.Add(drawn.Application.Plan, result);
                foreach (var line in PreRenderReport.Lines(drawn.Application.Plan, result))
                {
                    _tools.Say(line);
                }

                if (result.Compression.Files.Count > 0)
                {
                    _tools.Say($"Compressed them ({compression}) in {result.Compression.Elapsed.TotalSeconds:0.0} s"
                        + (result.Compression.BrotliFileCount > 0 ? $": {result.Compression.BrotliBytes} bytes with Brotli" : string.Empty)
                        + (result.Compression.GzipFileCount > 0 ? $"{(result.Compression.BrotliFileCount > 0 ? "," : ":")} {result.Compression.GzipBytes} with gzip" : string.Empty) + ".");
                }
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            throw new FrontendBuildException($"The prerendered pages could not be brought up to date in '{directory}': {e.Message} Check that nothing else holds the files open, and build again.", e);
        }

        return results;
    }

    /// <summary>Removes the folders the pages were drawn in.</summary>
    public void Dispose()
    {
        foreach (var folder in _workFolders)
        {
            WorkFolders.Release(folder);
        }

        _workFolders.Clear();
    }

    private static FrontendPreRenderingResult Write(string directory, Drawn drawn, FrontendCompression compression, IReadOnlyCollection<string> extensions, CancellationToken cancellationToken)
    {
        var (application, _, outcomes, renderer, elapsed) = drawn;
        var root = application.Plan.Application;
        var pages = new List<string>();
        var skipped = new List<FrontendSkippedPage>();
        var files = new List<string>();
        var bytes = 0L;
        for (var i = 0; i < outcomes.Count; i++)
        {
            var page = application.Pages[i];
            if (outcomes[i].Kind != PageOutcomeKind.PreRendered)
            {
                skipped.Add(new FrontendSkippedPage(page.Address, outcomes[i].Reasons));
                continue;
            }

            //The list of the site's pages has only pages that can have a document.
            var file = PreRenderedPages.GetFile(root, page.AddressInApplication);
            var destination = Full(directory, file);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Move(renderer.DocumentFile(i), destination, overwrite: true);
            files.Add(root.IsDefault ? file : file.Substring(root.Folder.Length + 1));
            pages.Add(page.Address);
            bytes += outcomes[i].DocumentBytes;
        }

        string list = null;
        if (pages.Count > 0)
        {
            list = Full(directory, PreRenderedPages.GetListFile(root));
            File.WriteAllText(list, string.Concat(pages.Select(p => p + "\n")), new UTF8Encoding(false));
        }

        var compressed = OutputCompressor.Compress(root.IsDefault ? directory : Path.Combine(directory, root.Folder), files, compression, extensions, cancellationToken, removeStaleCopies: false);
        return new FrontendPreRenderingResult(pages, skipped, list, bytes, compressed, elapsed);
    }

    private async Task DrawAsync(IReadOnlyList<PreRenderApplication> applications, CancellationToken cancellationToken)
    {
        var ready = new List<(PreRenderApplication Application, string Program, IReadOnlyList<string> Warnings, string Folder)>();
        foreach (var application in applications)
        {
            var plan = application.Plan;
            var folder = CreateWorkFolder(plan);
            if (application.Pages.Count == 0)
            {
                _tools.Say($"No page of {plan.Subject} is to be prerendered.");
                ready.Add((application, null, Array.Empty<string>(), folder));
                continue;
            }

            _tools.Say($"Compiling {plan.Subject} for this machine, to prerender {(application.Pages.Count == 1 ? "1 page" : application.Pages.Count + " pages")} (cargo) ...");
            var (program, warnings) = await NativeFrontend.BuildAsync(_tools.Run, plan, application.Binary, _tools.DxPath, _tools.DxEnvironment(plan), folder, cancellationToken).ConfigureAwait(false);
            ready.Add((application, program, Report(plan, warnings.Except(application.KnownWarnings).ToArray()), folder));
        }

        if (ready.All(r => r.Program == null))
        {
            _drawn.AddRange(ready.Select(r => new Drawn(r.Application, r.Warnings, Array.Empty<PageOutcome>(), null, TimeSpan.Zero)));
            return;
        }

        _tools.Say("Starting the backend for the data of the pages ...");
        var backend = await _tools.StartBackend(cancellationToken).ConfigureAwait(false);
        await using (backend.ConfigureAwait(false))
        {
            foreach (var (application, program, warnings, folder) in ready)
            {
                var watch = Stopwatch.StartNew();
                var renderer = new PageRenderer(_tools.Run, program, Path.Combine(application.Site, "index.html"), folder, backend.Address, _tools.PageTimeLimit);
                var outcomes = program == null ? Array.Empty<PageOutcome>() : await DrawPagesAsync(application, renderer, backend, cancellationToken).ConfigureAwait(false);
                _drawn.Add(new Drawn(application, warnings, outcomes, renderer, watch.Elapsed));
            }
        }
    }

    /// <summary>Draws the pages of one application, several at once.</summary>
    private async Task<PageOutcome[]> DrawPagesAsync(PreRenderApplication application, PageRenderer renderer, IPreRenderBackend backend, CancellationToken cancellationToken)
    {
        var pages = application.Pages;
        var outcomes = new PageOutcome[pages.Count];
        PageOutcome failure = null;
        var done = 0;
        var progress = Stopwatch.StartNew();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _ = StopWithAsync(backend, stop);
        try
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = _tools.PagesAtOnce, CancellationToken = stop.Token };
            await Parallel.ForEachAsync(Enumerable.Range(0, pages.Count), options, async (i, token) =>
            {
                var outcome = await renderer.DrawAsync(pages[i], i, token).ConfigureAwait(false);
                if (outcome.Kind == PageOutcomeKind.Failed)
                {
                    //It would be the same for every page.
                    Interlocked.CompareExchange(ref failure, outcome, null);
                    await stop.CancelAsync().ConfigureAwait(false);
                    return;
                }

                outcomes[i] = outcome;
                var count = Interlocked.Increment(ref done);
                lock (progress)
                {
                    if (progress.Elapsed >= ProgressTime && count < pages.Count)
                    {
                        progress.Restart();
                        _tools.Say($"  {count} of {pages.Count} pages are drawn ...");
                    }
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            //The backend has ended, or a page showed that none can be drawn.
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (backend.Ended.IsCompleted || (Array.Exists(outcomes, o => o == null || HasFailedRequest(o)) && !await StillAnswersAsync(backend, cancellationToken).ConfigureAwait(false)))
        {
            throw new FrontendBuildException(
                $"The backend {(backend.Ended.IsCompleted ? "ended" : "stopped answering")} while the pages of {application.Plan.Subject} were being prerendered, so they have no data. "
                + $"The built frontend was not changed. {(backend.LastOutput.Length == 0 ? "The backend wrote nothing." : "The backend's output ended with:" + Environment.NewLine + backend.LastOutput)}");
        }

        if (failure != null)
        {
            throw new FrontendBuildException(
                $"The pages of {application.Plan.Subject} cannot be prerendered, not one of them: {failure.Reasons[0].Text}{Environment.NewLine}The built frontend was not changed. "
                + $"To build without prerendered pages, switch {nameof(PlatformFrontendOptions.PreRender)} off for the application.");
        }

        return outcomes;
    }

    /// <summary>Stops the drawing when the backend ends.</summary>
    private static async Task StopWithAsync(IPreRenderBackend backend, CancellationTokenSource stop)
    {
        await backend.Ended.ConfigureAwait(false);
        try
        {
            await stop.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            //The pages are drawn, and the build has stopped the backend itself.
        }
    }

    private static bool HasFailedRequest(PageOutcome outcome) => outcome.Reasons.Any(r => r.Code is "request_failed" or "never_at_rest");

    /// <summary>Whether the backend answers, asked again a few times: it may be busy with what the pages asked.</summary>
    private static async Task<bool> StillAnswersAsync(IPreRenderBackend backend, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (await backend.AnswersAsync(cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            await Task.WhenAny(backend.Ended, Task.Delay(500, cancellationToken)).ConfigureAwait(false);
        }

        return false;
    }

    private string CreateWorkFolder(ApplicationPlan plan)
    {
        WorkFolders.RemoveLeftBehind(plan.TargetDirectory, WorkFolderPrefix);
        var folder = WorkFolders.Reserve(plan.TargetDirectory, WorkFolderPrefix);
        _workFolders.Add(folder);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private IReadOnlyList<string> Report(ApplicationPlan plan, IReadOnlyList<string> warnings)
    {
        if (warnings.Count > 0)
        {
            _tools.Say($"The Rust compiler gave {warnings.Count} more warning(s) for {plan.Subject}, compiled for this machine:");
            foreach (var line in warnings.SelectMany(w => w.Split('\n')))
            {
                _tools.Say("    " + line);
            }
        }

        return warnings;
    }

    private static string Full(string directory, string relative) => Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar));
}
