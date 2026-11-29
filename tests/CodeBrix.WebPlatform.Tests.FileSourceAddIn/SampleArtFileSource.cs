using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.FileSources;

namespace CodeBrix.WebPlatform.Tests.FileSourceAddIn;

/// <summary>
/// The add-in's file source: a few files held in memory, of the kinds the tests need (text with a
/// time of last change, a name with a space and a folder, a long binary file for ranges, an empty
/// file, a JSON file, a sound). Its default name, made from the type's name, is <c>sample-art</c>.
/// </summary>
public sealed class SampleArtFileSource : IFileSource
{
    /// <summary>A text file with a time of last change.</summary>
    public const string ReadmeName = "readme.txt";

    /// <summary>A picture in a folder, with a space in its name.</summary>
    public const string CardName = "cards/ace of spades.svg";

    /// <summary>A long binary file, for the range answers.</summary>
    public const string TrackName = "music/track.bin";

    /// <summary>A file of no bytes.</summary>
    public const string EmptyName = "empty.bin";

    /// <summary>A JSON file, of a type the response compression takes.</summary>
    public const string NumbersName = "data/numbers.json";

    /// <summary>A sound, of a type that is compressed already (the response compression leaves it as it is).</summary>
    public const string ChimeName = "sounds/chime.ogg";

    /// <summary>When the readme last changed.</summary>
    public static readonly DateTimeOffset ReadmeLastModified = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static readonly (string Name, string ContentType, byte[] Bytes, DateTimeOffset? LastModified)[] Contents =
    {
        (ReadmeName, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Sample art for the file source tests.\n"), ReadmeLastModified),
        (CardName, "image/svg+xml", Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"14\"><rect width=\"10\" height=\"14\"/></svg>\n"), null),
        (TrackName, "application/octet-stream", Enumerable.Range(0, 10000).Select(i => (byte)(i * 7 % 251)).ToArray(), null),
        (EmptyName, "application/octet-stream", Array.Empty<byte>(), null),
        (NumbersName, "application/json", Encoding.UTF8.GetBytes("[" + string.Join(",", Enumerable.Range(1, 300)) + "]"), null),
        (ChimeName, "audio/ogg", Encoding.ASCII.GetBytes("OggS").Concat(Enumerable.Repeat((byte)'a', 2000)).ToArray(), null),
    };

    private readonly FileSourceFile[] _files;
    private readonly Dictionary<string, byte[]> _bytes = new(StringComparer.Ordinal);

    /// <summary>Makes the source (the platform calls this constructor).</summary>
    public SampleArtFileSource()
    {
        _files = Contents.Select(c => new FileSourceFile(c.Name, c.ContentType, c.Bytes.Length, FileSourceFile.ETagFromContent(c.Bytes), c.LastModified)).ToArray();
        foreach (var content in Contents)
        {
            _bytes[content.Name] = content.Bytes;
        }
    }

    /// <summary>The bytes of a file, for the tests to compare with.</summary>
    /// <param name="name">The file's name.</param>
    /// <returns>A copy of its bytes.</returns>
    public static byte[] BytesOf(string name) => Contents.Single(c => c.Name == name).Bytes.ToArray();

    /// <summary>The ETag a file is listed with.</summary>
    /// <param name="name">The file's name.</param>
    /// <returns>The tag, with its double quotes.</returns>
    public static string ETagOf(string name) => FileSourceFile.ETagFromContent(Contents.Single(c => c.Name == name).Bytes);

    /// <inheritdoc />
    public IReadOnlyList<FileSourceFile> ListFiles() => _files;

    /// <inheritdoc />
    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken)
        => new(name != null && _bytes.TryGetValue(name, out var bytes) ? new MemoryStream(bytes, false) : null);
}
