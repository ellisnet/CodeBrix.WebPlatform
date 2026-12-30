using System.Collections.Generic;

namespace CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;

/// <summary>
/// What <see cref="CratePatch.Build"/> made of a crate's archive and patches: the folder, and how
/// it differs from the archive. Every path is relative to the crate folder, with forward slashes.
/// </summary>
public sealed class CratePatchResult
{
    /// <summary>The crate folder as the platform's vendor folder must hold it, checksum file included.</summary>
    public string Folder { get; init; }

    /// <summary>The files of the archive the patches changed; each begins with the change notice.</summary>
    public IReadOnlyList<string> ModifiedFiles { get; init; }

    /// <summary>The files the patches added; each begins with the change notice in its "added" form.</summary>
    public IReadOnlyList<string> AddedFiles { get; init; }

    /// <summary>The files of the archive the patches removed.</summary>
    public IReadOnlyList<string> RemovedFiles { get; init; }

    /// <summary>
    /// True when the Apache-2.0 text was put into the crate because its archive carries none.
    /// </summary>
    public bool LicenceAdded { get; init; }
}
