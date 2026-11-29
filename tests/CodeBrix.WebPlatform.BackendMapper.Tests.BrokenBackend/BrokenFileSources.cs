using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BrokenBackend;
using CodeBrix.WebPlatform.Core.FileSources;
using CodeBrix.WebPlatform.Core.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

//Every way a file source declaration can be wrong, and one good one (so that a route below the
//file sources' prefix is reported too).
[assembly: WireFileSource(typeof(Unmarked), FileSourceAccess.AllowAnonymous)]
[assembly: WireFileSource(typeof(AbstractArt), FileSourceAccess.AllowAnonymous)]
[assembly: WireFileSource(typeof(FolderArt), FileSourceAccess.AllowAnonymous)]
[assembly: WireFileSource(typeof(GoodArt), FileSourceAccess.AllowAnonymous, Name = "Bad Name")]
[assembly: WireFileSource(typeof(GoodArt), FileSourceAccess.AllowAnonymous, Name = "client")]
[assembly: WireFileSource(typeof(GoodArt), (FileSourceAccess)0, Name = "undeclared")]
[assembly: WireFileSource(typeof(GoodArt), FileSourceAccess.AllowAnonymous, Name = "open", Policy = "staff")]
//(Two lines that are exactly alike are one line to the compiler, so the second one differs.)
[assembly: WireFileSource(typeof(GoodArt), FileSourceAccess.AllowAnonymous, Name = "twice")]
[assembly: WireFileSource(typeof(GoodArt), FileSourceAccess.Authorize, Name = "twice")]
[assembly: WireFileSource(typeof(GoodArt), FileSourceAccess.AllowAnonymous)]

namespace BrokenBackend;

/// <summary>A file source that cannot be made: it is abstract.</summary>
public abstract class AbstractArt : IFileSource
{
    public abstract IReadOnlyList<FileSourceFile> ListFiles();

    public abstract ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken);
}

/// <summary>A file source that cannot be made: its only constructor takes a folder.</summary>
public sealed class FolderArt : IFileSource
{
    public FolderArt(string folder)
    {
        Folder = folder;
    }

    public string Folder { get; }

    public IReadOnlyList<FileSourceFile> ListFiles() => Array.Empty<FileSourceFile>();

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken) => new((Stream)null);
}

/// <summary>A good file source (its default name is "good-art").</summary>
public sealed class GoodArt : IFileSource
{
    public IReadOnlyList<FileSourceFile> ListFiles() => Array.Empty<FileSourceFile>();

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken) => new((Stream)null);
}

/// <summary>An action whose route is below the file sources' prefix.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/file-sources/good-art")]
public sealed class ArtShadowController : ControllerBase
{
    [HttpGet("cover.png")]
    [WireFile]
    public IActionResult Cover() => throw new NotSupportedException();
}
