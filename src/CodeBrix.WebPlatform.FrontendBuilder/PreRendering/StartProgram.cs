using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// Runs a program to its end without showing its output: <see cref="ProcessRunner.RunAsync"/> in
/// a build, a stand-in in the tests of the prerendering step.
/// </summary>
/// <param name="fileName">The program.</param>
/// <param name="arguments">Its arguments.</param>
/// <param name="workingDirectory">Its working directory.</param>
/// <param name="environment">Environment variables to set, a <c>null</c> value to remove one; or <c>null</c>.</param>
/// <param name="cancellationToken">Stops the program.</param>
internal delegate Task<ProcessResult> StartProgram(string fileName, IReadOnlyList<string> arguments, string workingDirectory, IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken);
