using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SoundAndPicture.Assets;

namespace SoundAndPicture.Api.Controllers;

/// <summary>
/// The tracks (SoundAndPicture.Assets, Sounds/tracks/: Ogg/Vorbis files), served from disk as audio/ogg with a strong
/// entity tag from a <c>[WireFile(CanSeek = true)]</c> action: the platform answers range requests for it, so the
/// frontend's audio engine streams the track, seeks in it and follows the timeline's seeks with ranged reads
/// (generated <c>track_range</c> and <c>track_stream_from</c>). The answer is a FILE result, never a byte array built
/// per request.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/tracks")]
public sealed class TracksController : ControllerBase
{
    private readonly SoundLibrary library;

    /// <summary>Creates the controller.</summary>
    /// <param name="library">The sound files (one for the backend).</param>
    public TracksController(SoundLibrary library)
    {
        this.library = library;
    }

    /// <summary>A track by its file name (such as "music.ogg"), readable in parts.</summary>
    /// <param name="file">The file name.</param>
    /// <returns>The file from disk (audio/ogg) with its entity tag (206 for a range request), or 404 with the standard problem body.</returns>
    [HttpGet("{file}")]
    [WireFile(CanSeek = true)]
    public IActionResult Track(string file)
    {
        SoundFile track = library.GetTrack(file);
        if (track == null) return new ApiProblemResult(ApiProblems.NotFound("There is no track named '" + file + "'. The tracks are: " + string.Join(", ", library.TrackNames) + "."));
        return PhysicalFile(track.Path, track.ContentType, null, new EntityTagHeaderValue(track.ETag));
    }
}
