using System.Collections.Generic;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// What <see cref="AddedCrates.ResolveAsync"/> found for one frontend: the crate folders it adds
/// from crates.io, and the staging folder that holds the ones just fetched.
/// </summary>
internal sealed class AddedCratesOutcome
{
    internal AddedCratesOutcome(IReadOnlyList<string> folders, string stagingDirectory)
    {
        Folders = folders;
        StagingDirectory = stagingDirectory;
    }

    /// <summary>The crate folders (name-version) the frontend adds.</summary>
    internal IReadOnlyList<string> Folders { get; }

    /// <summary>Where the crates fetched this time are; null when nothing was fetched.</summary>
    internal string StagingDirectory { get; }
}
