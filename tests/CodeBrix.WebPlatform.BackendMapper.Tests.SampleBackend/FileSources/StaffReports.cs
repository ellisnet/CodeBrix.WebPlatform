using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.FileSources;

namespace SampleBackend.FileSources;

/// <summary>A file source of the backend's own (declared as "type", for staff, in WireDeclarations.cs). It is never made.</summary>
public sealed class StaffReports : IFileSource
{
    public IReadOnlyList<FileSourceFile> ListFiles() => Array.Empty<FileSourceFile>();

    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken) => new((Stream)null);
}
