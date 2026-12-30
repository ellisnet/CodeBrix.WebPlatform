using System;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using CodeBrix.WebPlatform.Core.Applications;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// Serves the built frontend's and the web root's files and the frontend applications'
/// single-page-app fallbacks, and answers unknown API addresses.
/// </summary>
internal static class FrontendServing
{
    /// <summary>
    /// The key of the <see cref="HttpContext.Items"/> entry that marks an answer as a served
    /// file, so that it is never compressed as it is sent.
    /// </summary>
    internal static readonly object FrontendFileItem = new();

    private static readonly string[] ReadMethods = { HttpMethods.Get, HttpMethods.Head };

    /// <summary>The request headers that can turn a file's answer into a 206, 304 or 412. RFC 9110 (13.2.1) has them ignored when the answer is a 404.</summary>
    private static readonly string[] ConditionalHeaders =
    {
        HeaderNames.IfMatch, HeaderNames.IfNoneMatch, HeaderNames.IfModifiedSince, HeaderNames.IfUnmodifiedSince, HeaderNames.IfRange, HeaderNames.Range,
    };

    /// <summary>
    /// The static files of <paramref name="provider"/>; every file they serve is marked as a
    /// served file and gets its Cache-Control (<see cref="CacheControlFor"/>).
    /// </summary>
    public static StaticFileOptions CreateStaticFileOptions(IFileProvider provider, FrontendFileProvider files,
        IContentTypeProvider contentTypes, string hashedCacheControl, string unhashedCacheControl)
    {
        return new StaticFileOptions
        {
            FileProvider = provider,
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = file =>
            {
                file.Context.Items[FrontendFileItem] = true;
                var cacheControl = CacheControlFor(files.IsBuiltFile(file.File), file.File.Name, hashedCacheControl, unhashedCacheControl);
                if (cacheControl != null)
                {
                    file.Context.Response.Headers.CacheControl = cacheControl;
                }
            },
        };
    }

    /// <summary>
    /// The Cache-Control of a served file: <paramref name="hashed"/> for a built frontend's file
    /// whose name carries dx's content hash, <paramref name="unhashed"/> for every other file
    /// (the web root's whatever their names); null for none.
    /// </summary>
    public static string CacheControlFor(bool builtFile, string name, string hashed, string unhashed)
        => builtFile && HashedFileNames.IsHashed(name) ? hashed : unhashed;

    /// <summary>
    /// Serves the files, preceded, when <paramref name="precompressed"/> is on, by the answer
    /// with a built frontend's file's compressed copy.
    /// </summary>
    public static void UseFiles(IApplicationBuilder app, StaticFileOptions options, FrontendFileProvider files, bool precompressed,
        string hashedCacheControl, string unhashedCacheControl)
    {
        if (precompressed)
        {
            var middleware = new Func<RequestDelegate, RequestDelegate>(next =>
                new PrecompressedFileMiddleware(next, files, options.ContentTypeProvider, hashedCacheControl, unhashedCacheControl).InvokeAsync);
            app.Use(middleware);
        }

        app.UseStaticFiles(options);
    }

    /// <summary>
    /// Maps the fallbacks: for the default application every address that does not look like a
    /// file; for a named application X, <c>/X</c> and below; with no default application, only
    /// <c>/</c>, from the web root's own index.html when there is one. Each answers GET and HEAD
    /// only, never below <c>/api</c>, and never wins over a controller or hub (fallbacks have
    /// the lowest priority). The index.html served is the one the static files would serve at
    /// its address (<see cref="PlatformBackendOptions.FilePrecedence"/>). For an application whose
    /// route table is recorded, a page's prerendered document is served in its place when there is
    /// one, and an address that is no page's gets the index.html with the status 404.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <param name="applications">The frontend applications; null for none.</param>
    /// <param name="files">The files of both folders.</param>
    /// <param name="useFiles">Serves them (<see cref="UseFiles"/>).</param>
    /// <param name="usePreRenderedPages">Serves the prerendered pages, in the same way.</param>
    /// <param name="catchAllIsNotFound"><see cref="PlatformBackendOptions.TreatCatchAllRouteAsNotFound"/>.</param>
    public static void MapFallbacks(WebApplication app, FrontendApplicationSet applications, FrontendFileProvider files,
        Action<IApplicationBuilder> useFiles, Action<IApplicationBuilder> usePreRenderedPages, bool catchAllIsNotFound)
    {
        var defaultApplication = applications?.Default;
        if (defaultApplication != null)
        {
            MapFallback(app, "{*path:nonfile}", ServeApplication(defaultApplication), "default frontend application");
        }
        else
        {
            MapFallback(app, "/", ServeIndex(app, "/index.html", useFiles), "site root without a default frontend application");
        }

        foreach (var application in applications?.Named ?? Array.Empty<FrontendApplication>())
        {
            MapFallback(app, application.BasePath + "/{*path:nonfile}", ServeApplication(application), "frontend application " + application.Name);
        }

        RequestDelegate ServeApplication(FrontendApplication application)
        {
            var index = application.IsDefault ? "/index.html" : "/" + application.Folder + "/index.html";
            var serveIndex = ServeIndex(app, index, useFiles);
            var routeTable = applications.GetRouteTable(application);
            return routeTable == null
                ? serveIndex
                : ServePages(app, new ApplicationPages(application, routeTable, catchAllIsNotFound), index, files, usePreRenderedPages, serveIndex);
        }
    }

    /// <summary>Answers every address below <c>/api</c> that nothing else answers with 404 <c>not_found</c>.</summary>
    public static void MapUnknownApiRoutes(WebApplication app)
    {
        app.MapFallback(PlatformBackendPaths.Api.TrimStart('/') + "/{**path}",
                context => ApiProblemWriter.WriteAsync(context, ApiProblems.NotFound(ApiProblems.NoSuchApiRouteTitle)))
            .AllowAnonymous()
            .WithDisplayName("CodeBrix.WebPlatform.Backend: unknown API route");
    }

    /// <summary>Answers with one file, an application's index.html, whatever the address.</summary>
    private static RequestDelegate ServeIndex(WebApplication app, string index, Action<IApplicationBuilder> useFiles)
    {
        var branch = ((IEndpointRouteBuilder)app).CreateApplicationBuilder();
        branch.Use(next => context =>
        {
            ServeAsFile(context, index);
            return next(context);
        });
        useFiles(branch);
        return branch.Build();
    }

    /// <summary>
    /// Answers with the prerendered document of the address's page; with the application's
    /// index.html when it has none; and with the index.html and the status 404 when the address
    /// is no page's. A document is made from the built index.html, so none is served while the
    /// web root's index.html is served in its place.
    /// </summary>
    private static RequestDelegate ServePages(WebApplication app, ApplicationPages pages, string index, FrontendFileProvider files,
        Action<IApplicationBuilder> usePreRenderedPages, RequestDelegate serveIndex)
    {
        var branch = ((IEndpointRouteBuilder)app).CreateApplicationBuilder();
        usePreRenderedPages(branch);
        //Reached when there is no such document.
        branch.Run(serveIndex);
        var servePage = branch.Build();

        return context =>
        {
            var (isPage, document) = pages.Find(context.Request.Path);
            if (!isPage)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                foreach (var header in ConditionalHeaders)
                {
                    context.Request.Headers.Remove(header);
                }

                return serveIndex(context);
            }

            if (document == null || files.GetServedBuiltFile(index) == null)
            {
                return serveIndex(context);
            }

            ServeAsFile(context, "/" + document);
            return servePage(context);
        };
    }

    private static void ServeAsFile(HttpContext context, string file)
    {
        context.Request.Path = new PathString(file);
        //Static files hand a request with an endpoint on to the endpoint; this one is served as a file.
        context.SetEndpoint(null);
    }

    private static void MapFallback(WebApplication app, string pattern, RequestDelegate serve, string description)
    {
        app.MapFallback(pattern, context =>
            {
                if (ApiPaths.IsApi(context.Request.Path))
                {
                    //Nothing below /api is ever answered with an index.html.
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return Task.CompletedTask;
                }

                return serve(context);
            })
            .WithMetadata(new HttpMethodMetadata(ReadMethods))
            .AllowAnonymous()
            .WithDisplayName("CodeBrix.WebPlatform.Backend: " + description);
    }

    /// <summary>
    /// Logs, once at start-up, which frontend applications are served, the applications whose
    /// index.html the built frontend lacks, and the addresses both folders have files at.
    /// </summary>
    public static void Describe(FrontendApplicationSet applications, FrontendFileProvider files, FrontendFilePrecedence precedence, ILogger logger)
    {
        if (applications == null)
        {
            logger.LogInformation("No frontend manifest was found in {Folder}/, so no frontend application is served; build the frontend to serve one. The API is served as usual.",
                BuiltFrontend.FolderName);
        }
        else
        {
            logger.LogInformation("Serving the frontend applications {Applications} from {Folder}/.",
                string.Join(", ", applications.Select(a => a.IsDefault ? a.Name + " at /" : a.Name + " at /" + a.BasePath)), BuiltFrontend.FolderName);
            foreach (var application in applications)
            {
                var index = application.IsDefault ? "index.html" : application.Folder + "/index.html";
                if (!files.Built.GetFileInfo(index).Exists)
                {
                    logger.LogWarning("The frontend application {Application} has no {Index} in {Folder}/, so its addresses answer 404; build the frontend.",
                        application.Name, index, BuiltFrontend.FolderName);
                }
            }
        }

        var clashes = files.FindClashes();
        if (clashes.Count > 0)
        {
            const int Listed = 20;
            var listed = string.Join(", ", clashes.Take(Listed)) + (clashes.Count > Listed ? $" and {clashes.Count - Listed} more" : string.Empty);
            if (precedence == FrontendFilePrecedence.WebRootWins)
            {
                logger.LogWarning("{Count} address(es) name a file in both wwwroot/ and {Folder}/; the wwwroot/ file is served and the built frontend's is hidden (FilePrecedence is WebRootWins): {Addresses}.",
                    clashes.Count, BuiltFrontend.FolderName, listed);
            }
            else
            {
                logger.LogWarning("{Count} address(es) name a file in both {Folder}/ and wwwroot/; the built frontend's file is served and the wwwroot/ file is hidden (FilePrecedence is BuiltFrontendWins): {Addresses}.",
                    clashes.Count, BuiltFrontend.FolderName, listed);
            }
        }
    }
}
