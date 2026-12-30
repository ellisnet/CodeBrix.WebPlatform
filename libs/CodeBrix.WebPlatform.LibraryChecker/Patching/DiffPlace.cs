using System.Collections.Generic;

namespace CodeBrix.WebPlatform.LibraryChecker.Patching;

/// <summary>
/// One changed place of a unified diff: a run of removed and added lines. Runs with at most
/// <see cref="UnifiedDiff.PlaceGap"/> unchanged lines between them are one place, as
/// <c>diff -u</c> puts them into one hunk; how much context a patch file was written with makes
/// no difference.
/// </summary>
public sealed class DiffPlace
{
    /// <summary>The changed file, relative to the patched folder, with forward slashes.</summary>
    public string Path { get; init; }

    /// <summary>The line of the file the patch starts from at which the place begins (1-based).</summary>
    public int Line { get; init; }

    /// <summary>The lines the patch takes out of the place, without their mark.</summary>
    public IReadOnlyList<string> RemovedLines { get; init; }

    /// <summary>The lines the patch puts into the place, without their mark.</summary>
    public IReadOnlyList<string> AddedLines { get; init; }

    /// <summary>
    /// The unchanged lines within the place, and the up to three unchanged lines before and after
    /// it that the patch shows.
    /// </summary>
    public IReadOnlyList<string> NearbyLines { get; init; }
}
