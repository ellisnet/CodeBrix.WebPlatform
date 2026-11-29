using CodeBrix.WebPlatform.Backend.Internal;
using Microsoft.AspNetCore.Http;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Internal;

public class FileSourceCompressionTests
{
    private static readonly MediaTypePatterns Defaults = MediaTypePatterns.Parse(new PlatformBackendOptions().CompressedFileTypes, "CompressedFileTypes");

    private static readonly FileSourceCompression On = new(ResponseCompression.FileAnswers, Defaults);

    private static HttpRequest Request(string method, string acceptEncoding, string range = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        if (acceptEncoding != null)
        {
            context.Request.Headers.AcceptEncoding = acceptEncoding;
        }

        if (range != null)
        {
            context.Request.Headers.Range = range;
        }

        return context.Request;
    }

    [Theory]
    [InlineData("image/svg+xml", true)]
    [InlineData("application/json", true)]
    [InlineData("text/plain; charset=utf-8", true)]
    [InlineData("application/xml", true)]
    [InlineData("audio/ogg", false)]
    [InlineData("image/png", false)]
    [InlineData("image/jpeg", false)]
    [InlineData("font/woff2", false)]
    public void WillCompress_takes_a_whole_file_get_of_a_compressible_type(string contentType, bool expected)
        => On.WillCompress(Request("GET", "gzip"), contentType).Should().Be(expected);

    [Fact]
    public void WillCompress_never_takes_a_range_request()
        => On.WillCompress(Request("GET", "br, gzip", "bytes=0-9"), "image/svg+xml").Should().BeFalse();

    [Fact]
    public void WillCompress_never_takes_a_head_request()
        => On.WillCompress(Request("HEAD", "br, gzip"), "image/svg+xml").Should().BeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("identity")]
    [InlineData("gzip;q=0, br;q=0")]
    public void WillCompress_never_takes_a_request_that_accepts_no_coding(string acceptEncoding)
        => On.WillCompress(Request("GET", acceptEncoding), "image/svg+xml").Should().BeFalse();

    [Fact]
    public void Off_compresses_nothing_and_varies_nothing()
    {
        //Act
        var compresses = FileSourceCompression.Off.WillCompress(Request("GET", "gzip"), "image/svg+xml");
        var varies = FileSourceCompression.Off.IsCompressibleType("image/svg+xml");

        //Assert
        compresses.Should().BeFalse();
        varies.Should().BeFalse();
    }

    [Fact]
    public void AddVary_adds_accept_encoding_once_beside_what_is_there()
    {
        //Arrange
        var response = new DefaultHttpContext().Response;
        response.Headers.Vary = "Origin";

        //Act
        FileSourceCompression.AddVary(response);
        FileSourceCompression.AddVary(response);

        //Assert
        response.Headers.Vary.ToString().Should().Be("Origin,Accept-Encoding");
    }
}
