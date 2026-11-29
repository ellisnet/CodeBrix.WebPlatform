using CodeBrix.WebPlatform.Core.FileSources;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// The metadata of a file source's endpoints: it names the source, and tells the response
/// compression to apply <see cref="FileSourceCompression"/> to their answers (a whole file of a
/// compressible type may be compressed; a part is always the file's own bytes).
/// </summary>
internal sealed class FileSourceEndpoint
{
    public FileSourceEndpoint(RegisteredFileSource source)
    {
        Source = source;
    }

    public RegisteredFileSource Source { get; }
}
