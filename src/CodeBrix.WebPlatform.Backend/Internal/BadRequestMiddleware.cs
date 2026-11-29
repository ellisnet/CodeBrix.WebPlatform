using System.Threading.Tasks;
using CodeBrix.WebPlatform.Backend.Problems;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// A request the server itself refuses while the application reads it - a body over the
/// request-size limit (413), one that arrives too slowly (408), a malformed one (400) - is
/// raised as a <see cref="BadHttpRequestException"/> from the read. Left alone it escapes the
/// pipeline: the server answers the status with NO body and logs an unhandled exception. Below
/// <c>/api</c>, while nothing of the answer has been sent, this answers it with the standard
/// problem body for the exception's status instead (<see cref="ApiProblems.ForStatus"/>) and
/// notes it at debug level; the request is the client's fault, not the backend's.
/// </summary>
internal sealed class BadRequestMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger _logger;

    public BadRequestMiddleware(RequestDelegate next, ILogger logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (BadHttpRequestException exception) when (ApiPaths.IsApi(context.Request.Path) && !context.Response.HasStarted)
        {
            _logger.LogDebug("A request to {Path} was refused with {Status}: {Reason}", context.Request.Path.Value, exception.StatusCode, exception.Message);
            context.Response.Clear();
            await ApiProblemWriter.WriteAsync(context, ApiProblems.ForStatus(exception.StatusCode)).ConfigureAwait(false);
        }
    }
}
