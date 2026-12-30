using System;
using System.IO;
using System.Text;

namespace CodeBrix.WebPlatform.PageList;

/// <summary>Writes the answer (<see cref="PageListFormat"/>), page by page, so that a long list is never in memory.</summary>
internal sealed class PageListWriter : IDisposable
{
    private readonly BinaryWriter _writer;

    /// <summary>Starts an answer.</summary>
    /// <param name="stream">Where it goes; closed with the writer.</param>
    internal PageListWriter(Stream stream)
    {
        _writer = new BinaryWriter(stream, Encoding.UTF8);
        _writer.Write(PageListFormat.Version);
    }

    /// <summary>The class whose pages follow. It is in the file at once, so that a program that is stopped has left the name of the class it was busy with.</summary>
    internal void Class(string name, string assembly)
    {
        _writer.Write(PageListFormat.Class);
        _writer.Write(name);
        _writer.Write(assembly);
        _writer.Flush();
    }

    /// <summary>A page.</summary>
    internal void Page(string address, DateTimeOffset? lastChanged)
    {
        _writer.Write(PageListFormat.Page);
        _writer.Write(true);
        _writer.Write(address ?? string.Empty);
        _writer.Write(lastChanged.HasValue);
        if (lastChanged.HasValue)
        {
            _writer.Write(lastChanged.Value.Ticks);
            _writer.Write(lastChanged.Value.Offset.Ticks);
        }
    }

    /// <summary>A <c>null</c> in the list.</summary>
    internal void NoPage()
    {
        _writer.Write(PageListFormat.Page);
        _writer.Write(false);
    }

    /// <summary>A class that cannot be made.</summary>
    internal void PassedOver(string name, string reason)
    {
        _writer.Write(PageListFormat.PassedOver);
        _writer.Write(name);
        _writer.Write(reason);
    }

    /// <summary>What went wrong; the last record of such an answer.</summary>
    internal void Failure(string text)
    {
        _writer.Write(PageListFormat.Failure);
        _writer.Write(text);
    }

    /// <summary>The list is complete.</summary>
    internal void End() => _writer.Write(PageListFormat.End);

    /// <inheritdoc />
    public void Dispose() => _writer.Dispose();
}
