using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.FileSources;
using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Core.Problems;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// Serves the file sources the backend declares: for each, an endpoint for its list of files at
/// its address and one for its files below it, both GET and HEAD, with who may call them as the
/// declaration says.
/// </summary>
internal static class FileSourceServing
{
    /// <summary>The Cache-Control of an open source's answers: kept by the browser, revalidated with the ETag every time.</summary>
    public const string OpenCacheControl = "no-cache";

    /// <summary>The Cache-Control of a source that needs sign-in: the same, and never kept by a shared cache.</summary>
    public const string SignInCacheControl = "private, no-cache";

    /// <summary>The title of the 500 answer for a file the source could not give.</summary>
    public const string UnreadableFileTitle = "The file could not be read. Try again later.";

    private static readonly string[] ReadMethods = { HttpMethods.Get, HttpMethods.Head };

    /// <summary>
    /// Checks, before anything is mapped, that every name in
    /// <see cref="PlatformBackendOptions.ExcludedFileSources"/> names a declared source (only while
    /// <see cref="PlatformBackendOptions.ServeFileSources"/> is on).
    /// </summary>
    /// <exception cref="InvalidOperationException">An excluded name names no declared source.</exception>
    public static void CheckOptions(FileSourceRegistry registry, PlatformBackendOptions options)
    {
        if (!options.ServeFileSources)
        {
            return;
        }

        var unknown = options.ExcludedFileSources.Where(n => registry.Find(n) == null).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            var declared = registry.Sources.Count == 0 ? "it declares none" : "it declares " + string.Join(", ", registry.Sources.Select(s => s.Name));
            throw new InvalidOperationException(
                $"PlatformBackendOptions.ExcludedFileSources names {string.Join(", ", unknown.Select(n => "'" + n + "'"))}, but the backend declares no file source of that name ({declared}). "
                + "Write the names exactly as the sources' addresses have them, or remove the entry.");
        }
    }

    /// <summary>
    /// Maps every source that is served, and logs one line about what is served and one about
    /// what is declared but not served. Nothing is mapped or logged for a registry without
    /// sources. <paramref name="compression"/> is the rule of which answers the response
    /// compression takes (<see cref="FileSourceCompression.Off"/> when it is switched off).
    /// </summary>
    public static void Map(WebApplication app, FileSourceRegistry registry, PlatformBackendOptions options, FileSourceCompression compression, ILogger logger)
    {
        if (registry.Sources.Count == 0)
        {
            return;
        }

        if (!options.ServeFileSources)
        {
            logger.LogInformation("The file sources {Sources} are declared but not served (PlatformBackendOptions.ServeFileSources is off).",
                string.Join(", ", registry.Sources.Select(s => s.Name)));
            return;
        }

        var served = new List<RegisteredFileSource>();
        foreach (var source in registry.Sources)
        {
            if (options.ExcludedFileSources.Contains(source.Name))
            {
                continue;
            }

            MapSource(app, source, compression, logger);
            served.Add(source);
        }

        if (served.Count > 0)
        {
            logger.LogInformation("Serving the file sources {Sources} below {Prefix}.",
                string.Join(", ", served.Select(Describe)), WireFileSourceAttribute.PathPrefix);
        }

        var excluded = registry.Sources.Where(s => options.ExcludedFileSources.Contains(s.Name)).Select(s => s.Name).ToList();
        if (excluded.Count > 0)
        {
            logger.LogInformation("The file sources {Sources} are declared but not served (PlatformBackendOptions.ExcludedFileSources).",
                string.Join(", ", excluded));
        }
    }

    private static string Describe(RegisteredFileSource source)
        => source.Name + " (" + (source.RequiresSignIn ? source.Policy == null ? "needs sign-in" : "policy " + source.Policy : "open to everyone") + ")";

    private static void MapSource(WebApplication app, RegisteredFileSource source, FileSourceCompression compression, ILogger logger)
    {
        var metadata = new FileSourceEndpoint(source);
        var list = app.MapMethods(source.Path, ReadMethods, context => ListAsync(context, source, compression, logger))
            .WithMetadata(metadata)
            .WithDisplayName("CodeBrix.WebPlatform.Backend: the list of the file source " + source.Name);
        var files = app.MapMethods(source.Path + "/{**path}", ReadMethods, context => FileAsync(context, source, compression, logger))
            .WithMetadata(metadata)
            .WithDisplayName("CodeBrix.WebPlatform.Backend: the files of the file source " + source.Name);
        foreach (var endpoint in new[] { list, files })
        {
            if (!source.RequiresSignIn)
            {
                endpoint.AllowAnonymous();
            }
            else if (source.Policy == null)
            {
                endpoint.RequireAuthorization();
            }
            else
            {
                endpoint.RequireAuthorization(source.Policy);
            }
        }
    }

    private static async Task ListAsync(HttpContext context, RegisteredFileSource source, FileSourceCompression compression, ILogger logger)
    {
        IReadOnlyList<FileSourceFile> files;
        try
        {
            files = source.Source.ListFiles() ?? Array.Empty<FileSourceFile>();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "The file source {Source} could not list its files.", source.Name);
            await ApiProblemWriter.WriteAsync(context, Unreadable());
            return;
        }

        var entries = files.Where(f => f != null).Select(f => new FileSourceEntry
        {
            Name = f.Name,
            ContentType = f.ContentType,
            Length = f.Length,
            ETag = f.ETag,
            LastModified = f.LastModified,
        }).ToList();
        context.Response.Headers.CacheControl = CacheControlOf(source);
        context.Response.ContentType = "application/json; charset=utf-8";
        if (compression.IsCompressibleType(context.Response.ContentType))
        {
            FileSourceCompression.AddVary(context.Response);
        }
        if (HttpMethods.IsHead(context.Request.Method))
        {
            return;
        }

        await JsonSerializer.SerializeAsync(context.Response.Body, entries, JsonSerializerOptions.Web, context.RequestAborted);
    }

    private static async Task FileAsync(HttpContext context, RegisteredFileSource source, FileSourceCompression compression, ILogger logger)
    {
        var name = context.Request.RouteValues["path"] as string;
        if (string.IsNullOrEmpty(name) || FileSourceFile.DescribeNameProblem(name) != null)
        {
            await ApiProblemWriter.WriteAsync(context, ApiProblems.NotFound(ApiProblems.NoSuchFileTitle));
            return;
        }

        FileSourceFile file;
        Stream stream;
        try
        {
            file = source.Source.FindFile(name);
            stream = file == null ? null : await source.Source.OpenReadAsync(name, context.RequestAborted);
        }
        catch (Exception e) when (e is not OperationCanceledException || !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(e, "The file source {Source} could not open the file {File}.", source.Name, name);
            await ApiProblemWriter.WriteAsync(context, Unreadable());
            return;
        }

        if (stream == null)
        {
            await ApiProblemWriter.WriteAsync(context, ApiProblems.NotFound(ApiProblems.NoSuchFileTitle));
            return;
        }

        if (!stream.CanSeek || !stream.CanRead || stream.Length != file.Length)
        {
            var canSeek = stream.CanSeek;
            var length = canSeek ? stream.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unknown";
            await stream.DisposeAsync();
            logger.LogError("The file source {Source} gave a stream for {File} that breaks the IFileSource contract: it must be readable and seekable and have the listed length of {Listed} bytes (it can seek: {CanSeek}; its length: {Length}).",
                source.Name, name, file.Length, canSeek, length);
            await ApiProblemWriter.WriteAsync(context, Unreadable());
            return;
        }

        if (stream.Position != 0)
        {
            stream.Position = 0;
        }

        context.Response.Headers.CacheControl = CacheControlOf(source);
        var entityTag = EntityTagHeaderValue.Parse(file.ETag);
        var compressed = compression.WillCompress(context.Request, file.ContentType);
        if (compression.IsCompressibleType(file.ContentType))
        {
            FileSourceCompression.AddVary(context.Response);
        }

        if (compressed)
        {
            //The compressed answer is another representation than the file's own bytes: a WEAK tag
            //keeps If-None-Match working (weak comparison: 304) and never lets an If-Range match it
            //(strong comparison), and no Accept-Ranges is offered on it. A range request is never
            //compressed and keeps the strong tag.
            entityTag = new EntityTagHeaderValue(entityTag.Tag, isWeak: true);
        }

        var result = TypedResults.File(stream, file.ContentType, null, file.LastModified, entityTag, enableRangeProcessing: !compressed);
        var head = HttpMethods.IsHead(context.Request.Method);
        var body = context.Response.Body;
        if (head)
        {
            //The headers of a GET, without its body.
            context.Response.Body = Stream.Null;
        }

        try
        {
            await result.ExecuteAsync(context);
        }
        finally
        {
            if (head)
            {
                context.Response.Body = body;
            }
        }

        if (context.Response.StatusCode == StatusCodes.Status416RangeNotSatisfiable && !context.Response.HasStarted)
        {
            //The framework's bodiless 416 carries the file's type and a length of 0; without them the
            //platform's status-code handling gives it the standard body. Content-Range stays.
            context.Response.ContentType = null;
            context.Response.ContentLength = null;
        }
    }

    private static string CacheControlOf(RegisteredFileSource source) => source.RequiresSignIn ? SignInCacheControl : OpenCacheControl;

    private static ApiProblem Unreadable() => new()
    {
        Title = UnreadableFileTitle,
        Status = StatusCodes.Status500InternalServerError,
        Code = ApiProblemCodes.ServerError,
    };

    /// <summary>One file of a source's list, as it is written in JSON.</summary>
    internal sealed class FileSourceEntry
    {
        public string Name { get; init; }

        public string ContentType { get; init; }

        public long Length { get; init; }

        [JsonPropertyName("etag")]
        public string ETag { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTimeOffset? LastModified { get; init; }
    }
}
