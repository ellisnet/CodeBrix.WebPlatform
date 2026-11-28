using CodeBrix.WebPlatform.Backend;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using SoundAndPicture.Assets;

namespace SoundAndPicture.Api;

/// <summary>
/// The one backend of the SoundAndPicture sample: the host of its frontend application (built into frontend-built/,
/// served at the site root) and of the sound files - the short sounds whole (api/effects), the music track as a file
/// that can be read in parts (api/tracks). The backend knows nothing about sound or pictures: it serves files from
/// disk, with a content type and an entity tag.
/// </summary>
public partial class Program
{
    /// <summary>
    /// The Content-Security-Policy every answer carries. Scripts, styles and connections come from this site only;
    /// <c>'wasm-unsafe-eval'</c> is what lets a browser compile WebAssembly. WebGPU and Web Audio need nothing more:
    /// the frontend draws and plays from its own WebAssembly, with no script of its own.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; "
        + "connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Starts the backend.</summary>
    /// <param name="args">Command-line arguments.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        // The sound files (SoundAndPicture.Assets): found once beside the backend, served from disk for every request.
        builder.Services.AddSingleton<SoundLibrary>();
        // The platform's backend library, first call. No response compression: sound files are compressed already,
        // and an answer to a ranged request is never compressed anyway.
        builder.Services.AddPlatformBackend(options =>
        {
            options.ContentSecurityPolicy = ContentSecurityPolicy;
        });
        var app = builder.Build();

        // Second call: the security headers, the request-marker check, and the frontend application (no name: it is
        // served at the site root, every path the backend's API does not answer going to its index.html).
        app.UsePlatformBackend();

        // The controllers: EffectsController (api/effects), TracksController (api/tracks).
        app.UseRouting();
        app.MapControllers();
        app.Run();
    }
}
