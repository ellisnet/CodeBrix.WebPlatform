using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using CodeBrix.WebPlatform.Backend.Tests.SampleBackend.Controllers;
using CodeBrix.WebPlatform.Core.Applications;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Plumbing;

/// <summary>
/// [WireFile(CanSeek = true)]: the action's file result answers range requests by itself - the
/// part asked for with 206 and the size of the whole file, a range past the end refused with 416
/// and the standard problem body, If-Range with the ETag - and is never compressed. An action
/// with [WireFile] alone ignores a Range header and answers the whole file, as before.
/// </summary>
public class SeekableFileTests
{
    private static readonly int TrackLength = FilesController.TrackBytes.Length;

    private static Task<BackendHost> StartAsync(Action<PlatformBackendOptions> configure = null)
        => BackendHost.StartAsync(root => root.WriteBuiltFrontend(FrontendApplicationSet.SingleDefault), configure);

    private static byte[] Slice(byte[] bytes, int start, int end) => bytes.Skip(start).Take(end - start + 1).ToArray();

    [Theory]
    [InlineData("bytes=0-99", 0, 99)]
    [InlineData("bytes=4000-4999", 4000, 4999)]
    [InlineData("bytes=9000-", 9000, 9999)]
    [InlineData("bytes=-500", 9500, 9999)]
    [InlineData("bytes=9990-20000", 9990, 9999)]
    public async Task a_range_is_answered_with_206_the_bytes_asked_for_and_the_size_of_the_whole_file(string range, int start, int end)
    {
        //Arrange
        await using var host = await StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", "/api/files/track", ("Range", range));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentType.MediaType.Should().Be("audio/ogg");
        response.Content.Headers.ContentRange.Unit.Should().Be("bytes");
        response.Content.Headers.ContentRange.From.Should().Be(start);
        response.Content.Headers.ContentRange.To.Should().Be(end);
        response.Content.Headers.ContentRange.Length.Should().Be(TrackLength);
        response.Content.Headers.ContentLength.Should().Be(end - start + 1);
        (await response.BytesAsync()).Should().Equal(Slice(FilesController.TrackBytes, start, end));
    }

    [Fact]
    public async Task a_range_of_a_file_returned_as_a_seekable_stream_is_answered_too()
    {
        //Arrange
        await using var host = await StartAsync();
        using var client = host.CreateClient();

        //Act
        var middle = await client.SendWithAsync("GET", "/api/files/track-stream", ("Range", "bytes=1234-5677"));
        var last = await client.SendWithAsync("GET", "/api/files/track-stream", ("Range", "bytes=-16"));

        //Assert
        middle.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        middle.Content.Headers.ContentRange.ToString().Should().Be($"bytes 1234-5677/{TrackLength}");
        (await middle.BytesAsync()).Should().Equal(Slice(FilesController.TrackBytes, 1234, 5677));
        last.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        last.Content.Headers.ContentRange.ToString().Should().Be($"bytes {TrackLength - 16}-{TrackLength - 1}/{TrackLength}");
        (await last.BytesAsync()).Should().Equal(Slice(FilesController.TrackBytes, TrackLength - 16, TrackLength - 1));
    }

    [Fact]
    public async Task a_file_on_disk_answers_ranges_and_if_range_with_its_own_last_modified()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(root =>
        {
            root.WriteBuiltFrontend(FrontendApplicationSet.SingleDefault);
            File.WriteAllBytes(Path.Combine(root.ContentRoot, FilesController.TrackFileName), FilesController.TrackBytes);
        });
        using var client = host.CreateClient();

        //Act
        var whole = await client.SendAsync("GET", "/api/files/track-file");
        var lastModified = whole.Content.Headers.LastModified;
        var part = await client.SendWithAsync("GET", "/api/files/track-file", ("Range", "bytes=-100"), ("If-Range", lastModified?.ToString("r")));
        var stale = await client.SendWithAsync("GET", "/api/files/track-file", ("Range", "bytes=-100"), ("If-Range", lastModified?.AddDays(-1).ToString("r")));

        //Assert
        whole.StatusCode.Should().Be(HttpStatusCode.OK);
        lastModified.Should().NotBeNull();
        (await whole.BytesAsync()).Should().Equal(FilesController.TrackBytes);
        part.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        part.Content.Headers.ContentRange.ToString().Should().Be($"bytes {TrackLength - 100}-{TrackLength - 1}/{TrackLength}");
        (await part.BytesAsync()).Should().Equal(Slice(FilesController.TrackBytes, TrackLength - 100, TrackLength - 1));
        stale.StatusCode.Should().Be(HttpStatusCode.OK);
        (await stale.BytesAsync()).Should().Equal(FilesController.TrackBytes);
    }

    [Fact]
    public async Task without_a_range_the_whole_file_is_answered_and_ranges_are_offered()
    {
        //Arrange
        await using var host = await StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/api/files/track");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Header("Accept-Ranges").Should().Be("bytes");
        response.Header("ETag").Should().Be(FilesController.TrackETag);
        response.Content.Headers.ContentRange.Should().BeNull();
        response.Content.Headers.ContentLength.Should().Be(TrackLength);
        (await response.BytesAsync()).Should().Equal(FilesController.TrackBytes);
    }

    [Theory]
    [InlineData("bytes=10000-")]
    [InlineData("bytes=20000-20099")]
    public async Task a_range_past_the_end_is_refused_with_416_and_the_standard_problem_body(string range)
    {
        //Arrange
        await using var host = await StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", "/api/files/track", ("Range", range));

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.RequestedRangeNotSatisfiable, "validation_failed");
        problem.GetProperty("title").GetString().Should().Be("The requested range is not in the file.");
        response.Content.Headers.ContentRange.ToString().Should().Be($"bytes */{TrackLength}");
    }

    [Fact]
    public async Task an_action_with_WireFile_alone_ignores_a_range_and_answers_the_whole_file()
    {
        //Arrange
        await using var host = await StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", "/api/files/data", ("Range", "bytes=0-99"));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentRange.Should().BeNull();
        response.Header("Accept-Ranges").Should().BeNull();
        (await response.BytesAsync()).Should().Equal(FilesController.DataBytes);
    }

    [Fact]
    public async Task an_if_range_with_the_current_etag_gets_the_part_and_a_stale_one_the_whole_file()
    {
        //Arrange
        await using var host = await StartAsync();
        using var client = host.CreateClient();

        //Act
        var current = await client.SendWithAsync("GET", "/api/files/track", ("Range", "bytes=100-199"), ("If-Range", FilesController.TrackETag));
        var stale = await client.SendWithAsync("GET", "/api/files/track", ("Range", "bytes=100-199"), ("If-Range", "\"track-0\""));

        //Assert
        current.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        (await current.BytesAsync()).Should().Equal(Slice(FilesController.TrackBytes, 100, 199));
        stale.StatusCode.Should().Be(HttpStatusCode.OK);
        stale.Content.Headers.ContentRange.Should().BeNull();
        (await stale.BytesAsync()).Should().Equal(FilesController.TrackBytes);
    }

    [Fact]
    public async Task a_seekable_answer_is_never_compressed_even_when_its_type_is_in_the_compressed_list()
    {
        //Arrange
        await using var host = await StartAsync(options =>
        {
            options.CompressResponses = ResponseCompression.FileAnswers;
            options.CompressedFileTypes.Add("audio/ogg");
        });
        using var client = host.CreateClient();

        //Act
        var whole = await client.SendWithAsync("GET", "/api/files/track", ("Accept-Encoding", "br, gzip"));
        var part = await client.SendWithAsync("GET", "/api/files/track", ("Accept-Encoding", "br, gzip"), ("Range", "bytes=0-99"));
        var data = await client.SendWithAsync("GET", "/api/files/seekable-data", ("Accept-Encoding", "br, gzip"));
        var unseekable = await client.SendWithAsync("GET", "/api/files/data", ("Accept-Encoding", "br, gzip"));

        //Assert
        whole.StatusCode.Should().Be(HttpStatusCode.OK);
        whole.Coding().Should().BeNull();
        whole.Content.Headers.ContentLength.Should().Be(TrackLength);
        (await whole.BytesAsync()).Should().Equal(FilesController.TrackBytes);
        part.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        part.Coding().Should().BeNull();
        (await part.BytesAsync()).Should().Equal(Slice(FilesController.TrackBytes, 0, 99));
        data.Coding().Should().BeNull();
        (await data.BytesAsync()).Should().Equal(FilesController.DataBytes);
        unseekable.Coding().Should().Be("br");
    }
}
