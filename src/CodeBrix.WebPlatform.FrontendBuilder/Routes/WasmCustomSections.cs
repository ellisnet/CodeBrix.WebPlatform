using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CodeBrix.WebPlatform.FrontendBuilder.Routes;

/// <summary>
/// Finds, and takes out, the custom sections of a WebAssembly file (the binary format of the WebAssembly core
/// specification: the eight bytes of its header, then sections, each with its kind and size). The
/// file is read section by section and everything else is stepped over: a frontend's own output
/// of cargo, with its debug information, can be a hundred megabytes.
/// </summary>
internal static class WasmCustomSections
{
    private const byte CustomSection = 0;

    private static ReadOnlySpan<byte> Header => new byte[] { 0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00 };

    /// <summary>
    /// Reads the content of the custom sections of one name, in the file's order, joined: the
    /// format allows several of one name, and a linker may write them so.
    /// </summary>
    /// <param name="file">The file, from its start; it must be able to seek.</param>
    /// <param name="name">The sections' name.</param>
    /// <returns>The bytes after the name, or <c>null</c> when there is no such section.</returns>
    /// <exception cref="InvalidDataException">The bytes are not a whole WebAssembly file of version 1.</exception>
    internal static byte[] Read(Stream file, string name)
    {
        var sections = Find(file, name);
        if (sections.Count == 0)
        {
            return null;
        }

        using var found = new MemoryStream();
        foreach (var (_, contentStart, end) in sections)
        {
            Copy(file, contentStart, end, found);
        }

        return found.ToArray();
    }

    /// <summary>
    /// Copies a file without the custom sections of one name; every other byte stays as it is.
    /// (A custom section is no part of the program, so the file means the same.)
    /// </summary>
    /// <param name="file">The file, from its start; it must be able to seek.</param>
    /// <param name="name">The sections' name.</param>
    /// <returns>The file without them, or <c>null</c> when it has none.</returns>
    /// <exception cref="InvalidDataException">The bytes are not a whole WebAssembly file of version 1.</exception>
    internal static byte[] Remove(Stream file, string name)
    {
        var sections = Find(file, name);
        if (sections.Count == 0)
        {
            return null;
        }

        using var kept = new MemoryStream();
        long at = 0;
        foreach (var (start, _, end) in sections)
        {
            Copy(file, at, start, kept);
            at = end;
        }

        Copy(file, at, file.Length, kept);
        return kept.ToArray();
    }

    private static void Copy(Stream file, long from, long to, MemoryStream target)
    {
        var bytes = new byte[to - from];
        file.Position = from;
        file.ReadExactly(bytes);
        target.Write(bytes);
    }

    /// <summary>Where the custom sections of a name are: the section's start, its content's start (after the name) and its end.</summary>
    private static List<(long Start, long ContentStart, long End)> Find(Stream file, string name)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrEmpty(name);
        var header = new byte[Header.Length];
        if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length || !Header.SequenceEqual(header))
        {
            throw new InvalidDataException("it is not a WebAssembly file of version 1.");
        }

        var wanted = Encoding.UTF8.GetBytes(name);
        var found = new List<(long, long, long)>();
        while (true)
        {
            var start = file.Position;
            var kind = file.ReadByte();
            if (kind < 0)
            {
                return found;
            }

            var size = ReadUnsigned(file);
            var end = file.Position + size;
            if (end > file.Length)
            {
                throw new InvalidDataException("a section runs past the end of the file.");
            }

            if (kind == CustomSection)
            {
                var length = ReadUnsigned(file);
                if (file.Position + length > end)
                {
                    throw new InvalidDataException("the name of a custom section runs past the end of its section.");
                }

                if (length == wanted.Length)
                {
                    var bytes = new byte[length];
                    file.ReadExactly(bytes);
                    if (bytes.AsSpan().SequenceEqual(wanted))
                    {
                        found.Add((start, file.Position, end));
                    }
                }
            }

            file.Position = end;
        }
    }

    /// <summary>An unsigned LEB128 number of 32 bits, as every size in the format is.</summary>
    private static long ReadUnsigned(Stream file)
    {
        long value = 0;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var next = file.ReadByte();
            if (next < 0)
            {
                throw new InvalidDataException("the file ends in the middle of a number.");
            }

            value |= (long)(next & 0x7F) << shift;
            if ((next & 0x80) == 0)
            {
                return value;
            }
        }

        throw new InvalidDataException("a size is longer than 32 bits.");
    }
}
