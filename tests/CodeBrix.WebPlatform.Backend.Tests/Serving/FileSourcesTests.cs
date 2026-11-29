using System;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using CodeBrix.WebPlatform.Backend.Tests.SampleBackend;
using CodeBrix.WebPlatform.Backend.Tests.SampleBackend.FileSources;
using CodeBrix.WebPlatform.Backend.Tests.SampleBackend.SignIn;
using CodeBrix.WebPlatform.Core.FileSources;
using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Core.Problems;
using CodeBrix.WebPlatform.Tests.FileSourceAddIn;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Serving;

/// <summary>
/// The file sources the sample backend declares ([assembly: WireFileSource]): the add-in's source,
/// whose type lives in an assembly of its own, open to everyone ("sample-art") and again for a
/// signed-in user ("members") and for the staff policy ("staff"); and a faulty source of the
/// backend's own. Each is served below /api/file-sources/&lt;name&gt;: its list, its files with
/// their content type, ETag and ranges, conditional requests, who may call, the error bodies.
/// </summary>
public class FileSourcesTests
{
    private const string Art = "/api/file-sources/sample-art";

    private static readonly byte[] Track = SampleArtFileSource.BytesOf(SampleArtFileSource.TrackName);

    private static byte[] Slice(byte[] bytes, int start, int end) => bytes.Skip(start).Take(end - start + 1).ToArray();

    [Fact]
    public async Task the_list_of_a_source_names_every_file_with_its_type_length_and_etag()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", Art);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType.MediaType.Should().Be("application/json");
        response.Header("Cache-Control").Should().Be("no-cache");
        var list = JsonDocument.Parse(await response.TextAsync()).RootElement.EnumerateArray().ToList();
        list.Select(f => f.GetProperty("name").GetString()).Should().Equal(
            SampleArtFileSource.ReadmeName, SampleArtFileSource.CardName, SampleArtFileSource.TrackName,
            SampleArtFileSource.EmptyName, SampleArtFileSource.NumbersName, SampleArtFileSource.ChimeName);
        var readme = list[0];
        readme.GetProperty("contentType").GetString().Should().Be("text/plain; charset=utf-8");
        readme.GetProperty("length").GetInt64().Should().Be(SampleArtFileSource.BytesOf(SampleArtFileSource.ReadmeName).Length);
        readme.GetProperty("etag").GetString().Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.ReadmeName));
        readme.GetProperty("lastModified").GetDateTimeOffset().Should().Be(SampleArtFileSource.ReadmeLastModified);
        list[2].GetProperty("length").GetInt64().Should().Be(Track.Length);
        list[2].TryGetProperty("lastModified", out _).Should().BeFalse();
    }

    [Fact]
    public async Task a_file_is_answered_with_its_bytes_type_etag_and_last_change()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", Art + "/readme.txt");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ToString().Should().Be("text/plain; charset=utf-8");
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.ReadmeName));
        response.Content.Headers.LastModified.Should().Be(SampleArtFileSource.ReadmeLastModified);
        response.Header("Cache-Control").Should().Be("no-cache");
        response.Header("Accept-Ranges").Should().Be("bytes");
        (await response.BytesAsync()).Should().Equal(SampleArtFileSource.BytesOf(SampleArtFileSource.ReadmeName));
    }

    [Fact]
    public async Task a_file_in_a_folder_is_found_by_its_name_with_each_segment_encoded()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", Art + "/cards/ace%20of%20spades.svg");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType.MediaType.Should().Be("image/svg+xml");
        (await response.BytesAsync()).Should().Equal(SampleArtFileSource.BytesOf(SampleArtFileSource.CardName));
    }

    [Theory]
    [InlineData("bytes=0-99", 0, 99)]
    [InlineData("bytes=4000-4999", 4000, 4999)]
    [InlineData("bytes=9000-", 9000, 9999)]
    [InlineData("bytes=-500", 9500, 9999)]
    [InlineData("bytes=9990-20000", 9990, 9999)]
    public async Task a_range_is_answered_with_206_the_bytes_asked_for_and_the_size_of_the_whole_file(string range, int start, int end)
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Range", range));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentRange.ToString().Should().Be($"bytes {start}-{end}/{Track.Length}");
        response.Content.Headers.ContentLength.Should().Be(end - start + 1);
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.TrackName));
        (await response.BytesAsync()).Should().Equal(Slice(Track, start, end));
    }

    [Fact]
    public async Task a_range_past_the_end_is_refused_with_416_and_the_standard_body()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var past = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Range", "bytes=10000-"));
        var empty = await client.SendWithAsync("GET", Art + "/empty.bin", ("Range", "bytes=0-"));

        //Assert
        await past.ShouldBeProblemAsync(HttpStatusCode.RequestedRangeNotSatisfiable, ApiProblemCodes.ValidationFailed);
        past.Content.Headers.ContentRange.ToString().Should().Be($"bytes */{Track.Length}");
        await empty.ShouldBeProblemAsync(HttpStatusCode.RequestedRangeNotSatisfiable, ApiProblemCodes.ValidationFailed);
        empty.Content.Headers.ContentRange.ToString().Should().Be("bytes */0");
    }

    [Fact]
    public async Task conditional_requests_are_answered_with_304_and_412()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();
        var etag = SampleArtFileSource.ETagOf(SampleArtFileSource.ReadmeName);

        //Act
        var unchanged = await client.SendWithAsync("GET", Art + "/readme.txt", ("If-None-Match", etag));
        var changed = await client.SendWithAsync("GET", Art + "/readme.txt", ("If-None-Match", "\"other\""));
        var notModifiedSince = await client.SendWithAsync("GET", Art + "/readme.txt", ("If-Modified-Since", SampleArtFileSource.ReadmeLastModified.ToString("r")));
        var precondition = await client.SendWithAsync("GET", Art + "/readme.txt", ("If-Match", "\"other\""));

        //Assert
        unchanged.StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await unchanged.BytesAsync()).Should().BeEmpty();
        unchanged.Header("ETag").Should().Be(etag);
        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        notModifiedSince.StatusCode.Should().Be(HttpStatusCode.NotModified);
        precondition.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task if_range_with_the_etag_gives_the_part_and_with_another_the_whole_file()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();
        var etag = SampleArtFileSource.ETagOf(SampleArtFileSource.TrackName);

        //Act
        var part = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Range", "bytes=-100"), ("If-Range", etag));
        var stale = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Range", "bytes=-100"), ("If-Range", "\"older\""));

        //Assert
        part.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        (await part.BytesAsync()).Should().Equal(Slice(Track, Track.Length - 100, Track.Length - 1));
        stale.StatusCode.Should().Be(HttpStatusCode.OK);
        (await stale.BytesAsync()).Should().Equal(Track);
    }

    [Fact]
    public async Task head_gives_the_headers_of_a_get_without_a_body()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var file = await client.SendAsync("HEAD", Art + "/music/track.bin");
        var list = await client.SendAsync("HEAD", Art);

        //Assert
        file.StatusCode.Should().Be(HttpStatusCode.OK);
        file.Content.Headers.ContentLength.Should().Be(Track.Length);
        file.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.TrackName));
        (await file.BytesAsync()).Should().BeEmpty();
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        (await list.BytesAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/missing.txt")]
    [InlineData("/cards")]
    [InlineData("/cards/")]
    [InlineData("/cards//ace%20of%20spades.svg")]
    [InlineData("/README.TXT")]
    public async Task a_file_the_source_does_not_have_is_404_with_the_standard_body(string file)
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", Art + file);

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        problem.GetProperty("title").GetString().Should().BeOneOf(ApiProblems.NoSuchFileTitle, ApiProblems.NoSuchApiRouteTitle);
    }

    [Fact]
    public async Task a_source_that_is_not_declared_is_an_unknown_api_route()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/api/file-sources/other/readme.txt");

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        problem.GetProperty("title").GetString().Should().Be(ApiProblems.NoSuchApiRouteTitle);
    }

    [Fact]
    public async Task a_source_answers_get_and_head_only_and_another_method_is_an_unknown_api_route()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("DELETE", Art + "/readme.txt", withMarker: true);

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        problem.GetProperty("title").GetString().Should().Be(ApiProblems.NoSuchApiRouteTitle);
    }

    [Fact]
    public async Task a_source_that_needs_sign_in_answers_401_with_an_empty_body_to_a_caller_who_is_not_signed_in()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var file = await client.SendAsync("GET", "/api/file-sources/members/readme.txt");
        var list = await client.SendAsync("GET", "/api/file-sources/members");

        //Assert
        file.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await file.BytesAsync()).Should().BeEmpty();
        list.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_source_that_needs_sign_in_serves_a_signed_in_user_privately()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(HeaderSignInHandler.HeaderName, "ada");

        //Act
        var file = await client.SendAsync("GET", "/api/file-sources/members/readme.txt");
        var list = await client.SendAsync("GET", "/api/file-sources/members");

        //Assert
        file.StatusCode.Should().Be(HttpStatusCode.OK);
        file.Headers.CacheControl.Private.Should().BeTrue();
        file.Headers.CacheControl.NoCache.Should().BeTrue();
        (await file.BytesAsync()).Should().Equal(SampleArtFileSource.BytesOf(SampleArtFileSource.ReadmeName));
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        list.Headers.CacheControl.Private.Should().BeTrue();
        list.Headers.CacheControl.NoCache.Should().BeTrue();
    }

    [Fact]
    public async Task a_source_with_a_policy_refuses_a_user_the_policy_does_not_let_in_with_403()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var other = host.CreateClient();
        other.DefaultRequestHeaders.Add(HeaderSignInHandler.HeaderName, "ada");
        using var staff = host.CreateClient();
        staff.DefaultRequestHeaders.Add(HeaderSignInHandler.HeaderName, SampleApplication.StaffUser);

        //Act
        var refused = await other.SendAsync("GET", "/api/file-sources/staff/readme.txt");
        var served = await staff.SendAsync("GET", "/api/file-sources/staff/readme.txt");

        //Assert
        await refused.ShouldBeProblemAsync(HttpStatusCode.Forbidden, ApiProblemCodes.Forbidden);
        served.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(FaultyFileSource.UnseekableName)]
    [InlineData(FaultyFileSource.ShortName)]
    [InlineData(FaultyFileSource.ThrowsName)]
    public async Task a_file_the_source_cannot_give_as_its_contract_says_is_500_with_the_standard_body_and_logged(string file)
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/api/file-sources/faulty/" + file);

        //Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError, ApiProblemCodes.ServerError);
        host.Logs.Messages(LogLevel.Error).Should().ContainSingle().Which.Should().Contain(file);
    }

    [Fact]
    public async Task a_listed_file_the_source_cannot_open_is_404()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/api/file-sources/faulty/" + FaultyFileSource.VanishedName);

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        problem.GetProperty("title").GetString().Should().Be(ApiProblems.NoSuchFileTitle);
    }

    [Fact]
    public async Task a_stream_that_is_not_at_its_start_is_served_from_its_start()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", "/api/file-sources/faulty/" + FaultyFileSource.MovedName);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.BytesAsync()).Should().Equal(FaultyFileSource.Bytes);
    }

    [Fact]
    public async Task with_response_compression_off_no_answer_of_a_source_is_compressed_or_varies()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + "/cards/ace%20of%20spades.svg", ("Accept-Encoding", "br, gzip"));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().BeNull();
        response.Header("Vary").Should().BeNull();
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.CardName));
    }

    [Theory]
    [InlineData("/cards/ace%20of%20spades.svg", SampleArtFileSource.CardName, "gzip", "gzip")]
    [InlineData("/cards/ace%20of%20spades.svg", SampleArtFileSource.CardName, "br, gzip", "br")]
    [InlineData("/readme.txt", SampleArtFileSource.ReadmeName, "gzip", "gzip")]
    [InlineData("/data/numbers.json", SampleArtFileSource.NumbersName, "br", "br")]
    public async Task with_response_compression_on_a_whole_file_of_a_compressible_type_is_compressed_with_a_weak_etag(string address, string name, string accepted, string expectedCoding)
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + address, ("Accept-Encoding", accepted));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().Be(expectedCoding);
        Compressed.Decode(await response.BytesAsync(), expectedCoding).Should().Equal(SampleArtFileSource.BytesOf(name));
        response.Header("Vary").Should().Be("Accept-Encoding");
        response.Header("ETag").Should().Be("W/" + SampleArtFileSource.ETagOf(name));
        response.Header("Accept-Ranges").Should().BeNull();
        response.Header("Cache-Control").Should().Be("no-cache");
    }

    [Fact]
    public async Task with_response_compression_on_the_list_of_a_source_is_compressed()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art, ("Accept-Encoding", "gzip"));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().Be("gzip");
        response.Header("Vary").Should().Be("Accept-Encoding");
        var list = JsonDocument.Parse(Compressed.Decode(await response.BytesAsync(), "gzip")).RootElement;
        list.GetArrayLength().Should().Be(6);
    }

    [Fact]
    public async Task with_response_compression_on_a_sound_is_sent_as_it_is_with_its_strong_etag_and_ranges()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswersAndJson);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + "/sounds/chime.ogg", ("Accept-Encoding", "br, gzip"));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().BeNull();
        (await response.BytesAsync()).Should().Equal(SampleArtFileSource.BytesOf(SampleArtFileSource.ChimeName));
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.ChimeName));
        response.Header("Accept-Ranges").Should().Be("bytes");
        response.Header("Vary").Should().BeNull();
    }

    [Fact]
    public async Task with_response_compression_on_a_range_request_is_answered_with_the_files_own_bytes()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Range", "bytes=100-199"), ("Accept-Encoding", "br, gzip"));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        response.Coding().Should().BeNull();
        response.Content.Headers.ContentRange.ToString().Should().Be($"bytes 100-199/{Track.Length}");
        (await response.BytesAsync()).Should().Equal(Slice(Track, 100, 199));
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.TrackName));
        response.Header("Vary").Should().Be("Accept-Encoding");
    }

    [Fact]
    public async Task with_response_compression_on_the_etag_of_a_compressed_answer_still_gives_304()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();
        var first = await client.SendWithAsync("GET", Art + "/cards/ace%20of%20spades.svg", ("Accept-Encoding", "gzip"));
        var weak = first.Header("ETag");

        //Act
        var again = await client.SendWithAsync("GET", Art + "/cards/ace%20of%20spades.svg", ("Accept-Encoding", "gzip"), ("If-None-Match", weak));
        var identity = await client.SendWithAsync("GET", Art + "/cards/ace%20of%20spades.svg", ("If-None-Match", SampleArtFileSource.ETagOf(SampleArtFileSource.CardName)));

        //Assert
        weak.Should().StartWith("W/");
        again.StatusCode.Should().Be(HttpStatusCode.NotModified);
        again.Coding().Should().BeNull();
        (await again.BytesAsync()).Should().BeEmpty();
        again.Header("ETag").Should().Be(weak);
        again.Header("Vary").Should().Be("Accept-Encoding");
        identity.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task with_response_compression_on_the_weak_etag_never_matches_an_if_range()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();
        var whole = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Accept-Encoding", "gzip"));
        var weak = whole.Header("ETag");

        //Act
        var response = await client.SendWithAsync("GET", Art + "/music/track.bin", ("Range", "bytes=-100"), ("If-Range", weak), ("Accept-Encoding", "gzip"));

        //Assert
        whole.Coding().Should().Be("gzip");
        weak.Should().StartWith("W/");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().BeNull();
        (await response.BytesAsync()).Should().Equal(Track);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("identity")]
    public async Task with_response_compression_on_a_client_that_accepts_no_coding_gets_the_file_as_it_is(string accepted)
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + "/cards/ace%20of%20spades.svg", ("Accept-Encoding", accepted));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().BeNull();
        (await response.BytesAsync()).Should().Equal(SampleArtFileSource.BytesOf(SampleArtFileSource.CardName));
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.CardName));
        response.Header("Accept-Ranges").Should().Be("bytes");
        response.Header("Vary").Should().Be("Accept-Encoding");
    }

    [Fact]
    public async Task with_response_compression_on_a_head_request_describes_the_file_as_it_is()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswers);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("HEAD", Art + "/cards/ace%20of%20spades.svg", ("Accept-Encoding", "gzip"));

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Coding().Should().BeNull();
        (await response.BytesAsync()).Should().BeEmpty();
        response.Content.Headers.ContentLength.Should().Be(SampleArtFileSource.BytesOf(SampleArtFileSource.CardName).Length);
        response.Header("ETag").Should().Be(SampleArtFileSource.ETagOf(SampleArtFileSource.CardName));
    }

    [Fact]
    public async Task with_response_compression_on_a_missing_file_is_answered_with_the_standard_body_uncompressed()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.CompressResponses = ResponseCompression.FileAnswersAndJson);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendWithAsync("GET", Art + "/no-such-file.svg", ("Accept-Encoding", "gzip"));

        //Assert
        response.Coding().Should().BeNull();
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
    }

    [Fact]
    public async Task the_start_up_log_names_the_sources_served()
    {
        //Act
        await using var host = await BackendHost.StartAsync();

        //Assert
        host.Logs.Messages(LogLevel.Information).Should().Contain(
            "Serving the file sources faulty (open to everyone), members (needs sign-in), sample-art (open to everyone), staff (policy staff) below /api/file-sources.");
    }

    [Fact]
    public async Task the_registry_service_holds_one_instance_of_each_declared_source()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync();

        //Act
        var registry = host.App.Services.GetRequiredService<FileSourceRegistry>();

        //Assert
        registry.Sources.Select(s => s.Name).Should().Equal("faulty", "members", "sample-art", "staff");
        registry.Find("sample-art").Source.Should().BeOfType<SampleArtFileSource>();
        registry.Find("members").Source.Should().NotBeSameAs(registry.Find("sample-art").Source);
        registry.Find("staff").Policy.Should().Be(SampleApplication.StaffPolicy);
        host.App.Services.GetRequiredService<FileSourceRegistry>().Should().BeSameAs(registry);
    }

    [Fact]
    public async Task switched_off_no_source_is_served_and_the_registry_still_holds_them()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.ServeFileSources = false);
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", Art + "/readme.txt");

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        problem.GetProperty("title").GetString().Should().Be(ApiProblems.NoSuchApiRouteTitle);
        host.App.Services.GetRequiredService<FileSourceRegistry>().Sources.Should().HaveCount(4);
        host.Logs.Messages(LogLevel.Information).Should().Contain(
            "The file sources faulty, members, sample-art, staff are declared but not served (PlatformBackendOptions.ServeFileSources is off).");
    }

    [Fact]
    public async Task an_excluded_source_is_not_served_and_the_others_are()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o => o.ExcludedFileSources.Add("sample-art"));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(HeaderSignInHandler.HeaderName, "ada");

        //Act
        var excluded = await client.SendAsync("GET", Art + "/readme.txt");
        var served = await client.SendAsync("GET", "/api/file-sources/members/readme.txt");

        //Assert
        await excluded.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        served.StatusCode.Should().Be(HttpStatusCode.OK);
        host.Logs.Messages(LogLevel.Information).Should().Contain(
            "The file sources sample-art are declared but not served (PlatformBackendOptions.ExcludedFileSources).");
    }

    [Fact]
    public void an_excluded_name_that_names_no_declared_source_stops_the_start_up()
    {
        //Arrange
        using var root = new TempWebRoot();
        var app = BackendHost.Build(root, o => o.ExcludedFileSources.Add("Sample-Art"));

        //Act
        Action act = () => app.UsePlatformBackend();

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*ExcludedFileSources names 'Sample-Art'*faulty, members, sample-art, staff*");
    }

    [Fact]
    public void a_declaration_that_cannot_be_used_stops_the_start_up()
    {
        //Arrange
        using var root = new TempWebRoot();
        //A backend assembly made here, whose one line names a type that is no file source.
        var backend = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("BrokenFileSourceBackend"), AssemblyBuilderAccess.Run);
        backend.SetCustomAttribute(new CustomAttributeBuilder(
            typeof(WireFileSourceAttribute).GetConstructor(new[] { typeof(Type), typeof(FileSourceAccess) }),
            new object[] { typeof(string), FileSourceAccess.AllowAnonymous }));
        var app = BackendHost.Build(root, o =>
        {
            o.BackendAssembly = backend;
            o.RequireRequestMarker = false;
        });

        //Act
        Action act = () => app.UsePlatformBackend();

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*BrokenFileSourceBackend*System.String does not implement CodeBrix.WebPlatform.Core.FileSources.IFileSource*");
    }

    [Fact]
    public async Task a_backend_that_declares_no_source_serves_none_and_says_nothing_about_them()
    {
        //Arrange
        await using var host = await BackendHost.StartAsync(configure: o =>
        {
            o.BackendAssembly = typeof(SampleArtFileSource).Assembly;
            o.RequireRequestMarker = false;
        });
        using var client = host.CreateClient();

        //Act
        var response = await client.SendAsync("GET", Art + "/readme.txt");

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, ApiProblemCodes.NotFound);
        problem.GetProperty("title").GetString().Should().Be(ApiProblems.NoSuchApiRouteTitle);
        host.App.Services.GetRequiredService<FileSourceRegistry>().Sources.Should().BeEmpty();
        host.Logs.Entries.Should().NotContain(e => e.Message.Contains("file source"));
    }
}
