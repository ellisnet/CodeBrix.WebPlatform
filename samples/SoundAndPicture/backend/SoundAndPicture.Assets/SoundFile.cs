using System;
using System.IO;
using System.Security.Cryptography;

namespace SoundAndPicture.Assets;

/// <summary>
/// One sound file the backend serves as it is, from disk: its name, where it is, its content type, its size and a
/// strong entity tag for HTTP caching and for the frontend's check that a file did not change between two ranged
/// reads. The bytes are not kept: they are read from the file for every answer.
/// </summary>
public sealed class SoundFile
{
    /// <summary>Describes a file on disk (its entity tag is computed from its bytes once, here).</summary>
    /// <param name="name">The file's name: its file name in lower case (for example "music.ogg").</param>
    /// <param name="path">The full path of the file.</param>
    /// <param name="contentType">The file's content type (for example "audio/ogg").</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SoundFile(string name, string path, string contentType)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(contentType);
        Name = name;
        Path = path;
        ContentType = contentType;
        using FileStream stream = File.OpenRead(path);
        Length = stream.Length;
        ETag = "\"" + Convert.ToHexStringLower(SHA256.HashData(stream)) + "\"";
    }

    /// <summary>The file's name (its file name in lower case).</summary>
    public string Name { get; }

    /// <summary>The full path of the file on disk.</summary>
    public string Path { get; }

    /// <summary>The file's content type.</summary>
    public string ContentType { get; }

    /// <summary>The file's size in bytes.</summary>
    public long Length { get; }

    /// <summary>A strong entity tag (the quoted lower-case hex SHA-256 of the bytes), for an HTTP ETag header.</summary>
    public string ETag { get; }
}
