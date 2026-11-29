using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.FileSources;

namespace CodeBrix.WebPlatform.Core.Tests.FileSources;

/// <summary>A file source of two files in memory; its default name is "memory".</summary>
public sealed class MemoryFileSource : IFileSource
{
    public static readonly byte[] Hello = Encoding.UTF8.GetBytes("hello");

    private static readonly FileSourceFile[] Files =
    {
        new("hello.txt", "text/plain", Hello.Length, FileSourceFile.ETagFromContent(Hello)),
        new("folder/second.txt", "text/plain", Hello.Length, "\"second\""),
    };

    public IReadOnlyList<FileSourceFile> ListFiles() => Files;

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken)
        => new(name == "hello.txt" || name == "folder/second.txt" ? new MemoryStream(Hello, false) : null);
}

/// <summary>An abstract source: the platform cannot make one.</summary>
public abstract class AbstractFileSource : IFileSource
{
    public abstract IReadOnlyList<FileSourceFile> ListFiles();

    public abstract ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken);
}

/// <summary>A source whose only constructor takes a folder: the platform cannot make one.</summary>
public sealed class FolderFileSource : IFileSource
{
    public FolderFileSource(string folder)
    {
        Folder = folder;
    }

    public string Folder { get; }

    public IReadOnlyList<FileSourceFile> ListFiles() => Array.Empty<FileSourceFile>();

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken) => new((Stream)null);
}

/// <summary>A source whose constructor fails.</summary>
public sealed class FailingFileSource : IFileSource
{
    public FailingFileSource()
    {
        throw new IOException("The art folder is missing.");
    }

    public IReadOnlyList<FileSourceFile> ListFiles() => Array.Empty<FileSourceFile>();

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken) => new((Stream)null);
}

/// <summary>A generic source: refused.</summary>
public sealed class GenericFileSource<T> : IFileSource
{
    public IReadOnlyList<FileSourceFile> ListFiles() => Array.Empty<FileSourceFile>();

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken) => new((Stream)null);
}

/// <summary>A class that is no file source.</summary>
public sealed class NotAFileSource
{
}
