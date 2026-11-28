using System;

namespace CodeBrix.WebPlatform.Core.Mapping;

/// <summary>
/// Marks a REST action whose answer is a file, not JSON. The generated frontend code gets three
/// functions for it: one that builds the action's address, to be handed to the browser to
/// download or show (<c>&lt;name&gt;_url</c>), one that fetches the file and returns its bytes to
/// the frontend's own code (<c>&lt;name&gt;_bytes</c>), and one that fetches the file and hands
/// its body over in pieces as they arrive (<c>&lt;name&gt;_stream</c>). With
/// <see cref="CanSeek"/> it gets two more: one that reads a part of the file
/// (<c>&lt;name&gt;_range</c>) and one that streams the file from an offset
/// (<c>&lt;name&gt;_stream_from</c>).
/// </summary>
/// <remarks>The action must answer GET requests and must not read a body. It needs no declared response
/// type. No other action of the same controller may be named <c>&lt;Name&gt;Url</c>,
/// <c>&lt;Name&gt;Bytes</c> or <c>&lt;Name&gt;Stream</c>, nor, with <see cref="CanSeek"/>,
/// <c>&lt;Name&gt;Range</c> or <c>&lt;Name&gt;StreamFrom</c>.</remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class WireFileAttribute : Attribute
{
    /// <summary>
    /// True when parts of this file may be requested: the platform backend answers HTTP range
    /// requests (<c>Range</c>, <c>If-Range</c>) for the file result the action returns, without
    /// the action doing anything, and never compresses the answer; the generated frontend code
    /// gets the functions that read a part of the file and stream it from an offset. The action
    /// must return a file result whose content can be read from any position (bytes, a file on
    /// disk, or a seekable stream). Default false: the file is always answered whole.
    /// </summary>
    public bool CanSeek { get; set; }
}
