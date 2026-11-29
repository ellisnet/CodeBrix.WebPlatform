using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.FileSources;

namespace CodeBrix.WebPlatform.Backend.Tests.SampleBackend.FileSources;

/// <summary>
/// A file source of the backend's own (its default name is <c>faulty</c>) whose files break the
/// <see cref="IFileSource"/> contract, each in its own way, and one that only starts at the wrong
/// position; for the tests of what the platform backend answers then.
/// </summary>
public sealed class FaultyFileSource : IFileSource
{
    /// <summary>Opened as a stream that cannot seek.</summary>
    public const string UnseekableName = "unseekable.bin";

    /// <summary>Opened as a stream shorter than the length it is listed with.</summary>
    public const string ShortName = "short.bin";

    /// <summary>Opening it throws.</summary>
    public const string ThrowsName = "throws.bin";

    /// <summary>Listed, but opening it gives no stream.</summary>
    public const string VanishedName = "vanished.bin";

    /// <summary>Opened as a stream that is not at its start: served from its start all the same.</summary>
    public const string MovedName = "moved.bin";

    /// <summary>The bytes of every file that has some.</summary>
    public static readonly byte[] Bytes = Enumerable.Range(0, 100).Select(i => (byte)i).ToArray();

    private static readonly FileSourceFile[] Files =
    {
        new(UnseekableName, "application/octet-stream", Bytes.Length, "u1"),
        new(ShortName, "application/octet-stream", Bytes.Length, "s1"),
        new(ThrowsName, "application/octet-stream", Bytes.Length, "t1"),
        new(VanishedName, "application/octet-stream", Bytes.Length, "v1"),
        new(MovedName, "application/octet-stream", Bytes.Length, "m1"),
    };

    /// <inheritdoc />
    public IReadOnlyList<FileSourceFile> ListFiles() => Files;

    /// <inheritdoc />
    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken)
    {
        switch (name)
        {
            case UnseekableName:
                return new ValueTask<Stream>(new UnseekableStream(new MemoryStream(Bytes, false)));
            case ShortName:
                return new ValueTask<Stream>(new MemoryStream(Bytes, 0, Bytes.Length / 2, false));
            case ThrowsName:
                throw new InvalidOperationException("The faulty source cannot open this file.");
            case MovedName:
                var moved = new MemoryStream(Bytes, false) { Position = 5 };
                return new ValueTask<Stream>(moved);
            default:
                return new ValueTask<Stream>((Stream)null);
        }
    }

    /// <summary>A stream that reads its inner stream but cannot seek.</summary>
    private sealed class UnseekableStream : Stream
    {
        private readonly Stream _inner;

        public UnseekableStream(Stream inner)
        {
            _inner = inner;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
