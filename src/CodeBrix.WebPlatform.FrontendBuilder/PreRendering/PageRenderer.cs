using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// Draws pages of one application with its program (<see cref="NativeFrontend"/>): one process for
/// each page, so that whatever the application keeps for the length of a visit is fresh. The
/// arguments, the environment and the report are the contract in the module comment of the shared
/// Rust crate's <c>prerender/renderer/mod.rs</c>.
/// </summary>
internal sealed class PageRenderer
{
    /// <summary>The variable that tells the program where the backend is (<c>prerender/backend.rs</c>).</summary>
    internal const string BackendVariable = "CODEBRIX_WEBPLATFORM_PRERENDER_BACKEND";

    /// <summary>The program ends by itself a little after the page's limit; this much later it is ended.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);

    private readonly StartProgram _run;
    private readonly string _program;
    private readonly string _indexHtml;
    private readonly string _folder;
    private readonly TimeSpan _limit;
    private readonly IReadOnlyDictionary<string, string> _environment;

    /// <summary>Creates the renderer.</summary>
    /// <param name="run">What runs programs.</param>
    /// <param name="program">The application's program.</param>
    /// <param name="indexHtml">The application's built index.html.</param>
    /// <param name="folder">A folder for the documents and reports; it exists.</param>
    /// <param name="backendAddress">Where the backend answers.</param>
    /// <param name="limit">How long one page may take, in whole seconds.</param>
    internal PageRenderer(StartProgram run, string program, string indexHtml, string folder, string backendAddress, TimeSpan limit)
    {
        _run = run;
        _program = program;
        _indexHtml = indexHtml;
        _folder = folder;
        _limit = limit;
        _environment = new Dictionary<string, string> { [BackendVariable] = backendAddress };
    }

    /// <summary>Where the document of a page is written.</summary>
    /// <param name="number">The page's number in its application, from 0.</param>
    internal string DocumentFile(int number) => Path.Combine(_folder, number.ToString(CultureInfo.InvariantCulture) + ".html");

    /// <summary>The arguments for one page.</summary>
    internal IReadOnlyList<string> GetArguments(FrontendPage page, int number)
    {
        var arguments = new List<string> { "--page", page.AddressInApplication };
        if (!page.Application.IsDefault)
        {
            arguments.Add("--base-path");
            arguments.Add("/" + page.Application.BasePath);
        }

        arguments.AddRange(new[] { "--index-html", _indexHtml, "--document", DocumentFile(number), "--report", ReportFile(number) });
        arguments.AddRange(new[] { "--limit-seconds", ((int)_limit.TotalSeconds).ToString(CultureInfo.InvariantCulture) });
        return arguments;
    }

    /// <summary>Draws one page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="number">Its number, which names its files.</param>
    /// <param name="cancellationToken">Stops the program.</param>
    internal async Task<PageOutcome> DrawAsync(FrontendPage page, int number, CancellationToken cancellationToken)
    {
        ProcessResult run;
        using (var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            limited.CancelAfter((_limit * 1.25) + Grace);
            try
            {
                run = await _run(_program, GetArguments(page, number), _folder, _environment, limited.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return PageOutcome.Of(PageOutcomeKind.Skipped, "ended", $"The page {page.Address} is not prerendered: the program that draws it did not end and was stopped.");
            }
        }

        if (run.NotFound)
        {
            return PageOutcome.Of(PageOutcomeKind.Failed, "program", $"The program that draws the pages cannot be run on this machine: {run.Output}");
        }

        var outcome = run.Succeeded ? PageOutcome.Read(ReportFile(number)) : null;
        if (outcome != null)
        {
            return outcome;
        }

        var said = OutputText.Tail(run.Output, 6);
        //2: the order was not understood, and the order of another page would not be either. Anything else is about this page, since the program has
        //shown that it starts: a drawing without an end that uses up the stack, for one.
        return run.ExitCode == 2
            ? PageOutcome.Of(PageOutcomeKind.Failed, "order", "The frontend and the build program do not fit together: the program that draws the pages does not understand the build. Run MaterializeAsync with this build program before the build, so that the frontend is compiled with this version's shared crate. It said:" + Environment.NewLine + said)
            : PageOutcome.Of(PageOutcomeKind.Skipped, "ended", $"The page {page.Address} is not prerendered: the program that draws it ended before it was done (exit code {run.ExitCode}). Look for a component that draws itself without an end." + (said.Length == 0 ? string.Empty : " It said:" + Environment.NewLine + said));
    }

    private string ReportFile(int number) => Path.Combine(_folder, number.ToString(CultureInfo.InvariantCulture) + ".json");
}
