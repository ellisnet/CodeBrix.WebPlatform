using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>The text of routes and addresses, split into segments as the frontend's router splits them.</summary>
internal static class FrontendRouteText
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);

    /// <summary>Reads the text of a route or an area.</summary>
    /// <param name="text">The text.</param>
    /// <param name="problem">What is wrong with it, as the rest of a sentence, or <c>null</c>.</param>
    /// <returns>The segments, without empty ones (a slash at the end or a doubled one stands for nothing), or <c>null</c>.</returns>
    internal static IReadOnlyList<FrontendRouteSegment> Parse(string text, out string problem)
    {
        problem = null;
        if (string.IsNullOrEmpty(text) || text[0] != '/')
        {
            problem = "does not start with '/'";
            return null;
        }

        if (text.AsSpan().IndexOfAny('?', '#') >= 0)
        {
            problem = "has a query or a hash, which are no part of a route's text here";
            return null;
        }

        var segments = new List<FrontendRouteSegment>();
        foreach (var part in text.Split('/').Where(p => p.Length > 0))
        {
            if (segments.Count > 0 && segments[^1].Kind == FrontendRouteSegmentKind.CatchAll)
            {
                problem = "has something after its catch-all segment, which takes the whole rest of an address";
                return null;
            }

            var segment = part[0] != ':'
                ? new FrontendRouteSegment(FrontendRouteSegmentKind.Fixed, part)
                : part.StartsWith(":..", StringComparison.Ordinal)
                    ? new FrontendRouteSegment(FrontendRouteSegmentKind.CatchAll, part.Substring(3))
                    : new FrontendRouteSegment(FrontendRouteSegmentKind.Dynamic, part.Substring(1));
            if (segment.Text.Length == 0)
            {
                problem = $"has a segment without a name ('{part}')";
                return null;
            }

            segments.Add(segment);
        }

        return segments;
    }

    /// <summary>The text of segments: <c>/</c> for none.</summary>
    internal static string Join(IReadOnlyList<FrontendRouteSegment> segments)
        => segments.Count == 0 ? "/" : string.Concat(segments.Select(s => "/" + s));

    /// <summary>
    /// Splits an address as the router does: the query and the hash are cut off, ONE slash at the
    /// end stands for nothing, and every segment is percent-decoded (one that is not valid
    /// afterwards is taken as it is). <c>null</c> for an address that does not start with <c>/</c>.
    /// </summary>
    internal static IReadOnlyList<string> SplitAddress(string address)
    {
        if (string.IsNullOrEmpty(address) || address[0] != '/')
        {
            return null;
        }

        var end = address.IndexOf('#');
        var path = end < 0 ? address : address.Substring(0, end);
        end = path.IndexOf('?');
        path = end < 0 ? path : path.Substring(0, end);
        path = path.EndsWith('/') ? path.Substring(0, path.Length - 1) : path;
        return path.Split('/').Skip(1).Select(Decode).ToArray();
    }

    /// <summary>
    /// Whether the segments take the start of an address (fixed text is compared letter for
    /// letter). A catch-all segment takes the rest.
    /// </summary>
    internal static bool TakesStart(IReadOnlyList<FrontendRouteSegment> segments, IReadOnlyList<string> address)
    {
        for (var i = 0; i < segments.Count; i++)
        {
            if (segments[i].Kind == FrontendRouteSegmentKind.CatchAll)
            {
                return true;
            }

            if (i >= address.Count || (segments[i].Kind == FrontendRouteSegmentKind.Fixed && !string.Equals(segments[i].Text, address[i], StringComparison.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }

    private static string Decode(string segment)
    {
        if (!segment.Contains('%'))
        {
            return segment;
        }

        var bytes = Encoding.UTF8.GetBytes(segment);
        var decoded = new List<byte>(bytes.Length);
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'%' && i + 2 < bytes.Length && char.IsAsciiHexDigit((char)bytes[i + 1]) && char.IsAsciiHexDigit((char)bytes[i + 2]))
            {
                decoded.Add(Convert.ToByte(Encoding.ASCII.GetString(bytes, i + 1, 2), 16));
                i += 2;
            }
            else
            {
                decoded.Add(bytes[i]);
            }
        }

        try
        {
            return StrictUtf8.GetString(decoded.ToArray());
        }
        catch (DecoderFallbackException)
        {
            return segment;
        }
    }
}
