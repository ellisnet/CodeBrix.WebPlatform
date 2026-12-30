using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>
/// What a backend answered when it was asked for the site's pages, for as long as the build needs
/// it: the answer is a file in a temporary folder, which goes when this is disposed.
/// </summary>
internal sealed class BackendPages : IDisposable
{
    private readonly string _folder;

    private BackendPages(string folder, PageListAnswer answer, string backendAssembly, string workingDirectory)
    {
        _folder = folder;
        Answer = answer;
        BackendAssembly = backendAssembly;
        WorkingDirectory = workingDirectory;
    }

    /// <summary>The backend's assembly, as it was asked: what is started when the build needs the backend itself.</summary>
    internal string BackendAssembly { get; }

    /// <summary>The current directory the backend's class had, and the backend gets.</summary>
    internal string WorkingDirectory { get; }

    /// <summary>The answer; complete.</summary>
    internal PageListAnswer Answer { get; }

    /// <summary>Asks the backend (<see cref="PageListProgram.RunAsync"/>).</summary>
    internal static async Task<BackendPages> AskAsync(ProcessRunner runner, string toolsBaseDirectory, string backendAssembly, string workingDirectory, TimeSpan timeLimit,
        IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken)
    {
        WorkFolders.RemoveLeftBehind(Path.GetTempPath(), PageListProgram.WorkFolderPrefix);
        var folder = WorkFolders.Reserve(Path.GetTempPath(), PageListProgram.WorkFolderPrefix);
        try
        {
            Directory.CreateDirectory(folder);
            return new BackendPages(folder, await PageListProgram.RunAsync(runner, toolsBaseDirectory, backendAssembly, workingDirectory, folder, timeLimit, environment, cancellationToken).ConfigureAwait(false), backendAssembly, workingDirectory);
        }
        catch
        {
            WorkFolders.Release(folder);
            throw;
        }
    }

    /// <summary>Removes the answer.</summary>
    public void Dispose() => WorkFolders.Release(_folder);
}
