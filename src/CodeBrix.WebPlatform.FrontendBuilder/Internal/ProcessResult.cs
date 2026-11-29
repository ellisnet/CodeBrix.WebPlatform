namespace CodeBrix.WebPlatform.FrontendBuilder.Internal;

/// <summary>
/// What a program run by <see cref="ProcessRunner"/> returned.
/// </summary>
internal sealed class ProcessResult
{
    /// <summary>The program's exit code; -1 when it could not be started.</summary>
    public int ExitCode { get; init; }

    /// <summary>True when the program was not found.</summary>
    public bool NotFound { get; init; }

    /// <summary>Everything the program wrote, standard output and standard error together.</summary>
    public string Output { get; init; } = string.Empty;

    /// <summary>What the program wrote to standard output alone (for a program whose answer is
    /// there, such as <c>cargo metadata</c>, while its warnings go to standard error).</summary>
    public string StandardOutput { get; init; } = string.Empty;

    /// <summary>True when the program ran and exited with code 0.</summary>
    public bool Succeeded => !NotFound && ExitCode == 0;
}
