using System;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// The one rule of which answers of a file source are compressed as they are sent
/// (<see cref="PlatformBackendOptions.CompressResponses"/> not <see cref="ResponseCompression.None"/>),
/// shared by the file sources' endpoints (which give such an answer a weak ETag, no
/// <c>Accept-Ranges</c> and <c>Vary: Accept-Encoding</c>) and the response compression (which
/// compresses it): a whole-file GET - no <c>Range</c> header - of a type the compression takes
/// for a <c>[WireFile]</c> answer (JSON, or a type in <see cref="PlatformBackendOptions.CompressedFileTypes"/>),
/// from a client that accepts Brotli or gzip. A range request, a HEAD request and a type that is
/// compressed already are answered with the file's own bytes, so that every part is the file's.
/// </summary>
internal sealed class FileSourceCompression
{
    /// <summary>Nothing is compressed (<see cref="ResponseCompression.None"/>).</summary>
    public static readonly FileSourceCompression Off = new(ResponseCompression.None, null);

    private readonly ResponseCompression _mode;
    private readonly MediaTypePatterns _fileTypes;

    public FileSourceCompression(ResponseCompression mode, MediaTypePatterns fileTypes)
    {
        _mode = mode;
        _fileTypes = fileTypes;
    }

    /// <summary>Whether answers of this type are ever compressed, so that they vary by <c>Accept-Encoding</c>.</summary>
    public bool IsCompressibleType(string contentType)
        => _mode != ResponseCompression.None && PlatformResponseCompressionProvider.IsCompressedAnswer(contentType, true, _mode, _fileTypes);

    /// <summary>Whether the answer to this request, of this type, is compressed (when it is a 200).</summary>
    public bool WillCompress(HttpRequest request, string contentType)
        => HttpMethods.IsGet(request.Method)
            && !request.Headers.ContainsKey(HeaderNames.Range)
            && IsCompressibleType(contentType)
            && ContentCodings.Choose(request.Headers.AcceptEncoding, true, true) != null;

    /// <summary>Adds <c>Accept-Encoding</c> to the answer's <c>Vary</c> header, once.</summary>
    public static void AddVary(HttpResponse response)
    {
        foreach (var value in response.Headers.GetCommaSeparatedValues(HeaderNames.Vary))
        {
            if (string.Equals(value, HeaderNames.AcceptEncoding, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);
    }
}
