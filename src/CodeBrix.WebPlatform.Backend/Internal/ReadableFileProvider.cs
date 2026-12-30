using System;
using System.IO;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// The files of another provider that can be read and are not empty; any other one is "not
/// found". The prerendered pages are read through it: a page that is missing, half written or
/// not readable is then answered as a page that was not prerendered, never with an error.
/// </summary>
internal sealed class ReadableFileProvider : IFileProvider
{
    private readonly IFileProvider _inner;

    /// <summary>The readable files of <paramref name="inner"/>.</summary>
    /// <param name="inner">The files.</param>
    public ReadableFileProvider(IFileProvider inner) => _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    /// <inheritdoc/>
    public IFileInfo GetFileInfo(string subpath)
    {
        var info = _inner.GetFileInfo(subpath);
        return IsReadable(info) ? info : new NotFoundFileInfo(subpath ?? string.Empty);
    }

    /// <inheritdoc/>
    public IDirectoryContents GetDirectoryContents(string subpath) => _inner.GetDirectoryContents(subpath);

    /// <inheritdoc/>
    public IChangeToken Watch(string filter) => _inner.Watch(filter);

    private static bool IsReadable(IFileInfo info)
    {
        try
        {
            if (!info.Exists || info.IsDirectory || info.Length == 0)
            {
                return false;
            }

            using var stream = info.CreateReadStream();
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return false;
        }
    }
}
