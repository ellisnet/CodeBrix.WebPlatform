using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.Core.FileSources;

/// <summary>
/// A FILE SOURCE: a set of files, each known by its name, that a platform backend serves to its
/// frontend without an action of its own (an add-in's artwork, a game's sounds, the developer's
/// own folder of data). It knows nothing of the web: the platform backend serves it, the
/// generated frontend code fetches from it, and a backend that serves its files its own way can
/// open them directly. A backend declares a source - and so registers it - with one
/// <c>[assembly: WireFileSource(typeof(T), ...)]</c> line
/// (<see cref="Mapping.WireFileSourceAttribute"/>).
/// </summary>
/// <remarks>
/// <para>THE CONTRACT. The files of a source are fixed while the backend runs, or change only as
/// a whole file at a time (a new file, or a new version with a new ETag): each file's
/// <see cref="FileSourceFile.Length"/>, <see cref="FileSourceFile.ETag"/> and content type are
/// known BEFORE it is opened. <see cref="OpenReadAsync"/> gives a stream that can SEEK, positioned
/// at the start, whose length is the file's <see cref="FileSourceFile.Length"/>: the backend
/// answers range requests for every file of every source from it (a part of a long sound track,
/// a large data file read piece by piece). A <see cref="MemoryStream"/>, a <see cref="FileStream"/>
/// and an embedded resource's stream all can.</para>
/// <para>An instance is used by many requests at once: every member must be safe to call from
/// several threads at the same time. A file name is the <see cref="FileSourceFile.Name"/> of one
/// of <see cref="ListFiles"/>' files, compared exactly (ordinal, case-sensitive).</para>
/// </remarks>
public interface IFileSource
{
    /// <summary>Every file of the source, in the order it wants them listed.</summary>
    /// <returns>The files; empty when there are none. Each name occurs once.</returns>
    IReadOnlyList<FileSourceFile> ListFiles();

    /// <summary>
    /// The file of a name, or null when the source has none of that name. The default looks
    /// through <see cref="ListFiles"/>; a source with many files gives a quicker lookup of its
    /// own.
    /// </summary>
    /// <param name="name">The file's name, exactly as listed.</param>
    /// <returns>The file, or null.</returns>
    FileSourceFile FindFile(string name)
    {
        if (name == null)
        {
            return null;
        }

        foreach (var file in ListFiles())
        {
            if (file != null && string.Equals(file.Name, name, StringComparison.Ordinal))
            {
                return file;
            }
        }

        return null;
    }

    /// <summary>
    /// Opens a file for reading: a stream that can seek, at its start, of the file's
    /// <see cref="FileSourceFile.Length"/>. The caller disposes it.
    /// </summary>
    /// <param name="name">The file's name, exactly as listed.</param>
    /// <param name="cancellationToken">Cancels the opening (the request was abandoned).</param>
    /// <returns>The stream, or null when the source has no such file.</returns>
    ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken);
}
