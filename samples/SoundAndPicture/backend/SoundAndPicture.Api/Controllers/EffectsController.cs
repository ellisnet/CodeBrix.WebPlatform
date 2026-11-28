using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SoundAndPicture.Assets;

namespace SoundAndPicture.Api.Controllers;

/// <summary>
/// The short sounds (SoundAndPicture.Assets, Sounds/effects/: FLAC files), served unchanged from disk by file name
/// (api/effects/hit.flac). The frontend reads a whole file with the generated <c>effect_bytes</c> function and hands
/// the bytes to the audio engine, which decodes it once and plays it any number of times - also when the canvas
/// clock reaches a named point it was cued at.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/effects")]
public sealed class EffectsController : ControllerBase
{
    private readonly SoundLibrary library;

    /// <summary>Creates the controller.</summary>
    /// <param name="library">The sound files (one for the backend).</param>
    public EffectsController(SoundLibrary library)
    {
        this.library = library;
    }

    /// <summary>A short sound by its file name (such as "hit.flac").</summary>
    /// <param name="file">The file name.</param>
    /// <returns>The file from disk (audio/flac) with its entity tag, or 404 with the standard problem body.</returns>
    [HttpGet("{file}")]
    [WireFile]
    public IActionResult Effect(string file)
    {
        SoundFile sound = library.GetEffect(file);
        if (sound == null) return new ApiProblemResult(ApiProblems.NotFound("There is no sound named '" + file + "'. The sounds are: " + string.Join(", ", library.EffectNames) + "."));
        return PhysicalFile(sound.Path, sound.ContentType, null, new EntityTagHeaderValue(sound.ETag));
    }
}
