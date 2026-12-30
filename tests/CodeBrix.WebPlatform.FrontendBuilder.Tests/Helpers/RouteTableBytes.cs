using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;

/// <summary>
/// Writes, byte by byte, the route tables <c>#[derive(Sitemap)]</c> plants in a compiled frontend
/// (the format is described in the macro crate's <c>table.rs</c>), right and wrong ones.
/// </summary>
public static class RouteTableBytes
{
    /// <summary>One endpoint of a table.</summary>
    /// <param name="Kind">1 a page, 2 a redirect, 3 a child router.</param>
    /// <param name="Text">The route's text.</param>
    /// <param name="Marking">0 none, 1 include, 2 leave_out, 3 disallow.</param>
    /// <param name="Off">Whether it has <c>#[pre_render(off)]</c>.</param>
    /// <param name="Child">The child router's own table.</param>
    public sealed record Endpoint(byte Kind, string Text, byte Marking = 0, bool Off = false, byte[] Child = null);

    /// <summary>A page.</summary>
    public static Endpoint Page(string text, byte marking = 0, bool off = false) => new(1, text, marking, off);

    /// <summary>A table whose site map is the one the router would have for its pages.</summary>
    public static byte[] Table(string enumName, IReadOnlyList<Endpoint> endpoints, string[] signedIn = null, string[] off = null, ushort format = 1, string[] siteMap = null)
    {
        var body = new List<byte>();
        body.AddRange(Text(enumName));
        body.AddRange(SiteMap(siteMap ?? endpoints.Where(e => e.Kind == 1).Select(e => e.Text).ToArray()));
        body.AddRange(Texts(signedIn));
        body.AddRange(Texts(off));
        body.AddRange(Number(endpoints.Count));
        foreach (var endpoint in endpoints)
        {
            body.AddRange(new[] { endpoint.Kind, endpoint.Marking, (byte)(endpoint.Off ? 1 : 0) });
            body.AddRange(Text("Route::R" + body.Count));
            body.AddRange(Text(endpoint.Text));
            body.AddRange(endpoint.Child ?? Array.Empty<byte>());
        }

        return "CBSM"u8.ToArray().Concat(BitConverter.GetBytes(format)).Concat(BitConverter.GetBytes((uint)body.Count)).Concat(body).ToArray();
    }

    /// <summary>A site map with one branch for each route.</summary>
    private static IEnumerable<byte> SiteMap(IReadOnlyList<string> routes)
        => Number(routes.Count).Concat(routes.SelectMany(r => Branch(r.Substring(1).Split('/'))));

    private static IEnumerable<byte> Branch(string[] segments)
    {
        var segment = segments[0];
        var (tag, text) = segment.StartsWith(":..", StringComparison.Ordinal) ? ((byte)3, segment.Substring(3))
            : segment.StartsWith(':') ? ((byte)2, segment.Substring(1))
            : ((byte)1, segment);
        return new[] { tag }.Concat(Text(text)).Concat(segments.Length == 1 ? Number(0) : Number(1).Concat(Branch(segments.Skip(1).ToArray())));
    }

    private static IEnumerable<byte> Texts(string[] texts) => Number(texts?.Length ?? 0).Concat((texts ?? Array.Empty<string>()).SelectMany(Text));

    private static IEnumerable<byte> Text(string text) => Number(Encoding.UTF8.GetByteCount(text)).Concat(Encoding.UTF8.GetBytes(text));

    private static byte[] Number(int value) => BitConverter.GetBytes((ushort)value);
}
