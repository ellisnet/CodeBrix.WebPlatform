using System;
using System.Security.Cryptography;

namespace CodeBrix.WebPlatform.Core.FileSources;

/// <summary>
/// One file of a <see cref="IFileSource"/>: its name, its content type, its length and its ETag
/// (and, when known, when it last changed). Everything is checked when it is made, so a file
/// that exists is one the platform can serve.
/// </summary>
/// <example>
/// <code>
/// var bytes = File.ReadAllBytes(path);
/// var file = new FileSourceFile("cards/ace-of-spades.svg", "image/svg+xml", bytes.Length,
///     FileSourceFile.ETagFromContent(bytes));
/// </code>
/// </example>
public sealed class FileSourceFile
{
    /// <summary>The most characters a file's name may have.</summary>
    public const int MaximumNameLength = 1024;

    /// <summary>Describes a file.</summary>
    /// <param name="name">The file's name in its source (see <see cref="DescribeNameProblem(string)"/>).</param>
    /// <param name="contentType">The content type it is served with, such as <c>image/svg+xml</c>
    /// or <c>audio/ogg</c>.</param>
    /// <param name="length">Its size in bytes.</param>
    /// <param name="etag">Its entity tag: a strong tag that changes whenever the content does,
    /// with or without its double quotes (<c>"v1"</c> or <c>v1</c>); see
    /// <see cref="ETagFromContent(ReadOnlySpan{byte})"/>.</param>
    /// <param name="lastModified">When it last changed; null when that is not known.</param>
    /// <exception cref="ArgumentException">The name, the content type or the tag cannot be used
    /// (the message says why).</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    public FileSourceFile(string name, string contentType, long length, string etag, DateTimeOffset? lastModified = null)
    {
        var nameProblem = DescribeNameProblem(name);
        if (nameProblem != null)
        {
            throw new ArgumentException(nameProblem, nameof(name));
        }

        if (string.IsNullOrWhiteSpace(contentType) || HasControl(contentType) || contentType.Trim().IndexOf('/') <= 0
            || contentType.Trim().EndsWith('/'))
        {
            throw new ArgumentException($"The content type '{contentType}' of the file '{name}' is not a type/subtype on one line, such as image/png.", nameof(contentType));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Name = name;
        ContentType = contentType.Trim();
        Length = length;
        ETag = NormalizeETag(etag, name);
        LastModified = lastModified;
    }

    /// <summary>The file's name in its source: segments separated by <c>/</c>, such as <c>cards/ace-of-spades.svg</c>.</summary>
    public string Name { get; }

    /// <summary>The content type it is served with.</summary>
    public string ContentType { get; }

    /// <summary>Its size in bytes.</summary>
    public long Length { get; }

    /// <summary>Its strong entity tag, with its double quotes, as it is sent in the <c>ETag</c> header (<c>"v1"</c>).</summary>
    public string ETag { get; }

    /// <summary>When it last changed; null when that is not known.</summary>
    public DateTimeOffset? LastModified { get; }

    /// <summary>
    /// Says what is wrong with a file's name, or null when it can be used. A name is one or more
    /// segments separated by <c>/</c> (<c>readme.txt</c>, <c>cards/ace-of-spades.svg</c>), at most
    /// <see cref="MaximumNameLength"/> characters: no segment is empty (so no <c>/</c> at either
    /// end or twice in a row), <c>.</c> or <c>..</c>, or ends with <c>:</c>; the name does not
    /// start with a drive (a letter and <c>:</c>); no backslash and no control character - so
    /// that a source that joins a name to a folder on Windows can never leave the folder. Any
    /// other character may be used (the generated frontend code encodes each segment in the
    /// address). Names are compared exactly: <c>A.png</c> and <c>a.png</c> are two files.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The problem as a sentence, or null.</returns>
    public static string DescribeNameProblem(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "A file's name cannot be empty.";
        }

        if (name.Length > MaximumNameLength)
        {
            return $"A file's name may have at most {MaximumNameLength} characters; '{name.Substring(0, 40)}...' has {name.Length}.";
        }

        if (name.IndexOf('\\') >= 0 || HasControl(name))
        {
            return $"The file name '{name}' has a backslash or a control character; separate its folders with '/'.";
        }

        foreach (var segment in name.Split('/'))
        {
            if (segment.Length == 0 || segment == "." || segment == "..")
            {
                return $"The file name '{name}' has an empty, '.' or '..' segment; write it as folder/file, without a '/' at either end.";
            }

            if (segment.EndsWith(':'))
            {
                return $"The file name '{name}' has a segment that ends with ':' (on Windows, a drive); leave the ':' out.";
            }
        }

        if (name.Length >= 2 && name[1] == ':' && char.IsAsciiLetter(name[0]))
        {
            return $"The file name '{name}' starts with a drive ('{name.Substring(0, 2)}'); a name is relative to its source.";
        }

        return null;
    }

    /// <summary>
    /// A strong entity tag made from a file's content: the first 128 bits of its SHA-256, in
    /// hexadecimal, in double quotes. The same bytes always give the same tag.
    /// </summary>
    /// <param name="content">The file's bytes.</param>
    /// <returns>The tag, as <see cref="ETag"/> holds it.</returns>
    public static string ETagFromContent(ReadOnlySpan<byte> content)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(content, hash);
        return "\"" + Convert.ToHexStringLower(hash.Slice(0, 16)) + "\"";
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Name} ({ContentType}, {Length} bytes, {ETag})";

    private static string NormalizeETag(string etag, string name)
    {
        var tag = etag;
        if (tag != null && tag.Length >= 2 && tag[0] == '"' && tag[^1] == '"')
        {
            tag = tag.Substring(1, tag.Length - 2);
        }

        if (string.IsNullOrEmpty(tag) || tag.Length > 256)
        {
            throw new ArgumentException($"The ETag of the file '{name}' must be a tag of 1 to 256 characters.", nameof(etag));
        }

        foreach (var c in tag)
        {
            //RFC 9110's etagc without obs-text: '!' and '#' to '~'; a weak tag (W/"...") is refused here.
            if (c < '!' || c > '~' || c == '"')
            {
                throw new ArgumentException($"The ETag of the file '{name}' may only have visible ASCII characters other than '\"' (a strong tag, not W/\"...\").", nameof(etag));
            }
        }

        return "\"" + tag + "\"";
    }

    private static bool HasControl(string text)
    {
        foreach (var c in text)
        {
            if (char.IsControl(c))
            {
                return true;
            }
        }

        return false;
    }
}
