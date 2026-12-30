using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>
/// Starts the page-list program (CodeBrix.WebPlatform.PageList), which asks the built backend for
/// the pages of the site. It is a process of its own that .NET starts with the BACKEND's runtime
/// configuration and dependency file, so the backend's class runs on the runtime and with the
/// assemblies the backend runs with, and this process never loads any of them. The package copies
/// the program beside the build program as <c>frontend-page-list/</c>.
/// </summary>
internal static class PageListProgram
{
    /// <summary>The folder, beside the build program, that holds the program. A contract with the package's targets file.</summary>
    internal const string FolderName = "frontend-page-list";

    /// <summary>The program's file.</summary>
    internal const string FileName = "CodeBrix.WebPlatform.PageList.dll";

    /// <summary>The start of the names of the temporary folders the answers are written in.</summary>
    internal const string WorkFolderPrefix = "codebrix-page-list-";

    /// <summary>Where the program is beside a build program.</summary>
    /// <param name="toolsBaseDirectory">The build program's folder.</param>
    internal static string GetPath(string toolsBaseDirectory) => Path.Combine(toolsBaseDirectory, FolderName, FileName);

    /// <summary>Asks a built backend for its pages.</summary>
    /// <param name="runner">What starts the program. What the backend's class writes to the console goes to the build's output.</param>
    /// <param name="toolsBaseDirectory">The build program's folder.</param>
    /// <param name="backendAssembly">The backend's assembly, as a full path.</param>
    /// <param name="workingDirectory">The current directory of the backend's class.</param>
    /// <param name="answerDirectory">A folder of the caller's, which exists, for the answer.</param>
    /// <param name="timeLimit">How long it may take; <see cref="Timeout.InfiniteTimeSpan"/> for any time.</param>
    /// <param name="environment">Environment variables to set, or <c>null</c>.</param>
    /// <param name="cancellationToken">Stops the program.</param>
    /// <returns>The complete answer.</returns>
    /// <exception cref="FrontendBuildException">The program or a file of the backend is missing,
    /// the backend's class fails, or the time is over; the message says what to do.</exception>
    internal static async Task<PageListAnswer> RunAsync(ProcessRunner runner, string toolsBaseDirectory, string backendAssembly, string workingDirectory, string answerDirectory,
        TimeSpan timeLimit, IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken)
    {
        var file = Path.Combine(answerDirectory, "pages.bin");
        var arguments = GetArguments(toolsBaseDirectory, backendAssembly, file);
        ProcessResult run;
        using (var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            limited.CancelAfter(timeLimit);
            try
            {
                run = await runner.RunAsync("dotnet", arguments, workingDirectory, environment, echo: true, limited.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                var busy = PageListAnswer.Open(file).Classes.LastOrDefault();
                throw new FrontendBuildException(
                    $"Listing the site's pages took longer than {timeLimit} and was stopped{(busy == null ? string.Empty : $"; it was in the class {busy}")}. "
                    + $"Look at what its ListPages waits for, or set {nameof(PlatformFrontendOptions)}.{nameof(PlatformFrontendOptions.SitePagesTimeLimit)} to a longer time.");
            }
        }

        var answer = PageListAnswer.Open(file);
        if (answer.Failure != null)
        {
            throw new FrontendBuildException("The site's pages could not be listed. " + answer.Failure);
        }

        if (!run.Succeeded || !answer.IsComplete)
        {
            var busy = answer.Classes.LastOrDefault();
            throw new FrontendBuildException(
                (run.NotFound
                    ? "The site's pages could not be listed: the dotnet program could not be started."
                    : $"The site's pages could not be listed: the process that asks the backend '{backendAssembly}' ended before it was done (exit code {run.ExitCode}){(busy == null ? ". The backend must be able to start on this machine, with the .NET runtime it is built for" : $", in the class {busy}")}. Its output ended with:")
                + Environment.NewLine + OutputText.Tail(run.Output, 20));
        }

        return answer;
    }

    /// <summary>The arguments <c>dotnet</c> is started with.</summary>
    /// <exception cref="FrontendBuildException">The program or a file of the backend is missing.</exception>
    internal static IReadOnlyList<string> GetArguments(string toolsBaseDirectory, string backendAssembly, string answerFile)
    {
        var program = GetPath(toolsBaseDirectory);
        if (!File.Exists(program))
        {
            throw new FrontendBuildException(
                $"The page-list program is not beside the build program: '{program}' does not exist. It comes with the CodeBrix.WebPlatform.FrontendBuilder package, which copies it into the {FolderName} folder of the build program's output. Restore and rebuild the build program, and keep that folder when you copy the program somewhere else.");
        }

        if (!File.Exists(backendAssembly))
        {
            throw new FrontendBuildException(
                $"The site's pages are asked of the built backend, and its assembly '{backendAssembly}' does not exist. Build the backend first, or name its project in {nameof(PlatformFrontendOptions)}.{nameof(PlatformFrontendOptions.BackendProjectPath)}, so that every build does it.");
        }

        var configuration = Path.ChangeExtension(backendAssembly, ".runtimeconfig.json");
        if (!File.Exists(configuration))
        {
            throw new FrontendBuildException(
                $"The site's pages are asked of the built backend, and '{configuration}' does not exist, so '{Path.GetFileName(backendAssembly)}' is not a program that can be started. Name the backend's own project (the one that is run) in {nameof(PlatformFrontendOptions)}.{nameof(PlatformFrontendOptions.BackendProjectPath)}, or its assembly in the folder it is built into in {nameof(PlatformFrontendOptions.BackendAssemblyPath)}.");
        }

        var arguments = new List<string> { "exec", "--runtimeconfig", configuration };
        var dependencies = Path.ChangeExtension(backendAssembly, ".deps.json");
        if (File.Exists(dependencies))
        {
            //With this .NET takes the backend's assemblies from the backend's folder and settles their versions as it does for the running backend.
            arguments.Add("--depsfile");
            arguments.Add(dependencies);
        }

        arguments.Add(program);
        arguments.Add(backendAssembly);
        arguments.Add(answerFile);
        return arguments;
    }
}
