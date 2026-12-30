using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>What the prerendering step works with; tests put stand-ins in the place of the programs and the backend.</summary>
internal sealed class PreRenderTools
{
    /// <summary>Runs a program to its end.</summary>
    internal StartProgram Run { get; init; }

    /// <summary>Starts the backend and waits until it answers.</summary>
    internal Func<CancellationToken, Task<IPreRenderBackend>> StartBackend { get; init; }

    /// <summary>The dx program.</summary>
    internal string DxPath { get; init; }

    /// <summary>The environment dx is given for an application.</summary>
    internal Func<ApplicationPlan, IReadOnlyDictionary<string, string>> DxEnvironment { get; init; }

    /// <summary>How many pages are drawn at the same time (<see cref="PlatformFrontendOptions.PreRenderPagesAtOnce"/>).</summary>
    internal int PagesAtOnce { get; init; }

    /// <summary>How long one page may take (<see cref="PlatformFrontendOptions.PreRenderPageTimeLimit"/>).</summary>
    internal TimeSpan PageTimeLimit { get; init; }

    /// <summary>Where the report goes, line by line.</summary>
    internal Action<string> Say { get; init; }
}
