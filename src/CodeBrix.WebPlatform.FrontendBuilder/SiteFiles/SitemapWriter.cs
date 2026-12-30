using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;

namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// Writes the files of a sitemap (sitemaps.org, version 0.9): the files with the pages'
/// addresses, and the index that names them. It works in two passes over the pages:
/// <see cref="Split"/> only measures, so that every limit is known to hold before a file is
/// touched, and <see cref="Write"/> writes, page by page; no file is ever held in memory. A page's
/// date is written when the backend gave one, as it was given, and nothing else ever is: the time
/// of the build says nothing about a page. The same pages always give the same bytes.
/// </summary>
internal sealed class SitemapWriter
{
    private const string Schema = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly string Start = Declaration("urlset");

    private const string End = "</urlset>\n";

    private readonly string _origin;
    private readonly SitemapLimits _limits;

    /// <summary>Creates the writer.</summary>
    /// <param name="origin">The site's address without a slash at the end.</param>
    /// <param name="limits">The limits to hold to.</param>
    internal SitemapWriter(string origin, SitemapLimits limits)
    {
        _origin = origin;
        _limits = limits;
    }

    /// <summary>
    /// Works out which files an application's pages need: a new one begins when the next page
    /// would take the file over the number of addresses or over the size, whichever comes first.
    /// </summary>
    /// <param name="pages">The application's pages; none gives no file.</param>
    /// <param name="fileNames">The names for the files, one after the other.</param>
    /// <param name="tooLong">Takes each address that is too long; the build is to stop then.</param>
    internal IEnumerable<SitemapPart> Split(IEnumerable<FrontendPage> pages, IEnumerable<string> fileNames, Action<string> tooLong)
    {
        using var names = fileNames.GetEnumerator();
        var empty = Utf8.GetByteCount(Start) + Utf8.GetByteCount(End);
        var (count, bytes) = (0, (long)empty);
        foreach (var page in pages)
        {
            if (_origin.Length + page.Address.Length >= _limits.AddressLength)
            {
                tooLong(_origin + page.Address);
            }

            var length = Utf8.GetByteCount(Entry(page));
            if (count > 0 && (count == _limits.Addresses || bytes + length > _limits.Bytes))
            {
                names.MoveNext();
                yield return new SitemapPart(names.Current, count, bytes);
                (count, bytes) = (0, empty);
            }

            count++;
            bytes += length;
        }

        if (count > 0)
        {
            names.MoveNext();
            yield return new SitemapPart(names.Current, count, bytes);
        }
    }

    /// <summary>Writes one file with pages.</summary>
    /// <param name="stream">Where to.</param>
    /// <param name="pages">The pages of this file.</param>
    internal void Write(Stream stream, IEnumerable<FrontendPage> pages)
    {
        using var writer = new StreamWriter(stream, Utf8, leaveOpen: true);
        writer.Write(Start);
        foreach (var page in pages)
        {
            writer.Write(Entry(page));
        }

        writer.Write(End);
    }

    /// <summary>Writes the index that names the files.</summary>
    /// <param name="stream">Where to.</param>
    /// <param name="fileNames">The files, at the site's root.</param>
    internal void WriteIndex(Stream stream, IEnumerable<string> fileNames)
    {
        using var writer = new StreamWriter(stream, Utf8, leaveOpen: true);
        writer.Write(Declaration("sitemapindex"));
        foreach (var name in fileNames)
        {
            writer.Write($"<sitemap><loc>{Escape(_origin + "/" + name)}</loc></sitemap>\n");
        }

        writer.Write("</sitemapindex>\n");
    }

    private static string Declaration(string element)
        => $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!-- {SiteFileNames.Mark} -->\n<{element} xmlns=\"{Schema}\">\n";

    private string Entry(FrontendPage page)
        => $"<url><loc>{Escape(_origin + page.Address)}</loc>{(page.LastChanged is { } date ? $"<lastmod>{date.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)}</lastmod>" : string.Empty)}</url>\n";

    /// <summary>The five characters the protocol wants escaped.</summary>
    private static string Escape(string address)
        => address.AsSpan().IndexOfAny("&'\"<>") < 0
            ? address
            : address.Replace("&", "&amp;", StringComparison.Ordinal).Replace("'", "&apos;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal)
                .Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);
}
