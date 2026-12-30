using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SiteFiles;

/// <summary>The files of a sitemap: where one ends and the next begins, and what is in them, byte by byte.</summary>
public class SitemapWriterTests
{
    private const string Origin = "https://www.example.com";

    private static readonly SitemapLimits Small = new(3, 100_000, 60, 5);

    private static readonly FrontendApplicationSet Applications = FrontendApplicationSet.FromNames(new[] { null, "sales" });

    private static FrontendPage Page(string address, DateTimeOffset? date = null) => new(FrontendApplication.Default, address, true, false, date);

    private static IEnumerable<FrontendPage> Pages(int count, int length = 0)
        => Enumerable.Range(1, count).Select(i => Page("/p" + i.ToString().PadLeft(length, '0')));

    private static List<SitemapPart> Split(IEnumerable<FrontendPage> pages, SitemapLimits limits, List<string> tooLong = null)
        => new SitemapWriter(Origin, limits).Split(pages, SiteFileNames.OfApplication(FrontendApplication.Default, Applications), a => (tooLong ?? throw new InvalidOperationException(a)).Add(a)).ToList();

    private static byte[] Write(IEnumerable<FrontendPage> pages)
    {
        using var stream = new MemoryStream();
        new SitemapWriter(Origin, SitemapLimits.Protocol).Write(stream, pages);
        return stream.ToArray();
    }

    [Fact]
    public void the_limits_are_those_of_the_protocol()
        => SitemapLimits.Protocol.Should().Be(new SitemapLimits(50_000, 50L * 1024 * 1024, 2_048, 50_000));

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "sitemap-app.xml 1")]
    [InlineData(3, "sitemap-app.xml 3")]
    [InlineData(4, "sitemap-app.xml 3, sitemap-app-2.xml 1")]
    [InlineData(7, "sitemap-app.xml 3, sitemap-app-2.xml 3, sitemap-app-3.xml 1")]
    public void Split_begins_a_new_file_when_the_number_of_addresses_is_reached(int pages, string expected)
        => string.Join(", ", Split(Pages(pages), Small).Select(p => $"{p.FileName} {p.AddressCount}")).Should().Be(expected);

    [Theory]
    [InlineData(49_999, 1)]
    [InlineData(50_000, 1)]
    [InlineData(50_001, 2)]
    public void Split_holds_to_fifty_thousand_addresses(int pages, int files)
    {
        //Act
        var parts = Split(Pages(pages), SitemapLimits.Protocol);

        //Assert
        parts.Should().HaveCount(files);
        parts[0].AddressCount.Should().Be(Math.Min(pages, 50_000));
        parts.Sum(p => p.AddressCount).Should().Be(pages);
    }

    /// <summary>
    /// 26,000 long addresses with one that is made exactly as long as the limit wants it: the
    /// file is one byte short of 50 MB, exactly 50 MB, and would be one byte over.
    /// </summary>
    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    public void Split_holds_to_fifty_megabytes(int over, int files)
    {
        //Arrange
        const int Limit = 52_428_800;
        var pages = Pages(26_000, 1_950).ToList();
        var missing = Limit + over - Write(pages).Length;
        var perEntry = Write(new[] { Page("/") }).Length - Write(Array.Empty<FrontendPage>()).Length - 1;
        while (missing > 1_900 + perEntry)
        {
            pages.Add(Page("/" + new string('x', 1_800 - 1)));
            missing -= 1_800 + perEntry;
        }

        pages.Add(Page("/" + new string('y', missing - perEntry - 1)));

        //Act
        var parts = Split(pages, SitemapLimits.Protocol);

        //Assert
        Write(pages).Length.Should().Be(Limit + over);
        parts.Should().HaveCount(files);
        parts[0].Bytes.Should().BeLessThanOrEqualTo(Limit);
        parts[0].Bytes.Should().Be(Write(pages.Take(parts[0].AddressCount)).Length);
        parts[0].AddressCount.Should().Be(files == 1 ? pages.Count : pages.Count - 1);
    }

    [Theory]
    [InlineData(2_047, false)]
    [InlineData(2_048, true)]
    [InlineData(2_049, true)]
    public void Split_reports_an_address_of_two_thousand_and_forty_eight_characters(int length, bool isTooLong)
    {
        //Arrange
        var tooLong = new List<string>();
        var page = Page("/" + new string('x', length - Origin.Length - 1));

        //Act
        Split(new[] { Page("/a"), page }, SitemapLimits.Protocol, tooLong);

        //Assert
        tooLong.Should().Equal(isTooLong ? new[] { Origin + page.Address } : Array.Empty<string>());
    }

    [Fact]
    public void Write_gives_the_addresses_complete_escaped_and_with_a_date_only_where_there_is_one()
    {
        //Act
        var text = Encoding.UTF8.GetString(Write(new[]
        {
            Page("/"),
            Page("/a&b'c", new DateTimeOffset(2026, 3, 4, 5, 6, 7, 890, TimeSpan.FromHours(-8))),
            Page("/gr%C3%B6%C3%9Fe", new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero)),
            Page("/<\">"),
        }));

        //Assert
        text.Should().Be($"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!-- {SiteFileNames.Mark} -->
            <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
            <url><loc>https://www.example.com/</loc></url>
            <url><loc>https://www.example.com/a&amp;b&apos;c</loc><lastmod>2026-03-04T05:06:07-08:00</lastmod></url>
            <url><loc>https://www.example.com/gr%C3%B6%C3%9Fe</loc><lastmod>2026-12-31T00:00:00+00:00</lastmod></url>
            <url><loc>https://www.example.com/&lt;&quot;&gt;</loc></url>
            </urlset>

            """);
        XDocument.Parse(text).Root.Elements().Select(e => e.Elements().First().Value).Should().Equal(Origin + "/", Origin + "/a&b'c", Origin + "/gr%C3%B6%C3%9Fe", Origin + "/<\">");
    }

    [Fact]
    public void Write_does_not_depend_on_the_culture()
    {
        //Arrange
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var pages = new[] { Page("/a", new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.FromMinutes(330))) };
        var expected = Write(pages);
        try
        {
            //Act
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ar-SA");

            //Assert
            Write(pages).Should().Equal(expected);
            Encoding.UTF8.GetString(expected).Should().Contain("<lastmod>2026-03-04T05:06:07+05:30</lastmod>");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void WriteIndex_names_the_files_at_the_root_of_the_site()
    {
        //Arrange
        using var stream = new MemoryStream();

        //Act
        new SitemapWriter(Origin, SitemapLimits.Protocol).WriteIndex(stream, new[] { "sitemap-app.xml", "sitemap-app-2.xml" });

        //Assert
        Encoding.UTF8.GetString(stream.ToArray()).Should().Be($"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!-- {SiteFileNames.Mark} -->
            <sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
            <sitemap><loc>https://www.example.com/sitemap-app.xml</loc></sitemap>
            <sitemap><loc>https://www.example.com/sitemap-app-2.xml</loc></sitemap>
            </sitemapindex>

            """);
    }
}
