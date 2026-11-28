using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// Switches on range answers (<see cref="FileResult.EnableRangeProcessing"/>) for the file result
/// of an action marked <c>[WireFile(CanSeek = true)]</c>, so that the action answers
/// <c>Range</c> and <c>If-Range</c> requests without doing anything itself. Registered as a global
/// MVC filter by <see cref="PlatformBackendServiceCollectionExtensions.AddPlatformBackend"/>; it
/// always runs, and runs last, so it sees the result that is actually executed. A range past the
/// end of the file (416) is left without a body, so that the status-code pages give it the
/// standard problem body. Every other action and every other result is left exactly as it is.
/// </summary>
internal sealed class SeekableFileResultFilter : IAsyncAlwaysRunResultFilter, IOrderedFilter
{
    /// <summary>Last among the result filters, so a result another filter replaced is the one changed.</summary>
    public int Order => int.MaxValue;

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is not FileResult file || !CanSeek(context.ActionDescriptor.EndpointMetadata))
        {
            await next();
            return;
        }

        file.EnableRangeProcessing = true;
        await next();

        //The framework refuses a range past the end with a bodiless 416 that still carries the file's
        //Content-Type and a Content-Length of 0, which the status-code pages leave alone. Without them
        //the refusal gets the standard problem body like every other bodiless 4xx below /api; its
        //Content-Range (bytes */<size of the whole file>) stays.
        var response = context.HttpContext.Response;
        if (response.StatusCode == StatusCodes.Status416RangeNotSatisfiable && !response.HasStarted)
        {
            response.ContentType = null;
            response.ContentLength = null;
        }
    }

    /// <summary>True when the action's metadata carries <c>[WireFile(CanSeek = true)]</c>.</summary>
    internal static bool CanSeek(IList<object> metadata)
        => metadata != null && metadata.OfType<WireFileAttribute>().LastOrDefault()?.CanSeek == true;
}
