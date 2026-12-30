using System;
using CodeBrix.WebPlatform.Core.PreRendering;

namespace CodeBrix.WebPlatform.Backend;

/// <summary>
/// What this start of the backend is for. A release build of a frontend whose pages are
/// prerendered (the <c>PreRender</c> setting of the frontend build) starts the backend on the
/// build machine for the data of the pages, for as long as it takes to draw them, and then stops
/// it. Such a start should only answer what the pages ask. The backend's program asks this class
/// and leaves everything else out: no database migrations, no workers, no calls to other
/// services, no rate limits.
/// </summary>
/// <example>
/// <code>
/// if (!PlatformBackendStart.IsForPreRendering)
/// {
///     builder.Services.AddHostedService&lt;MailSender&gt;();
/// }
/// </code>
/// </example>
public static class PlatformBackendStart
{
    /// <summary>
    /// True when the frontend build started this backend for the data of the pages it prerenders;
    /// false in every ordinary start. It can be asked anywhere, from the first line of the program on.
    /// </summary>
    /// <remarks>
    /// The build says it with the environment variable <see cref="PreRenderingStart.AddressVariable"/>.
    /// The platform's own part of such a start is quiet as well: the backend answers at the
    /// address the build gives it, whatever its settings or its code say, and at no other; it
    /// serves its API and the files of its web root but no built frontend, which the build is
    /// about to replace; an offline file is not looked at; a request counts as one over https;
    /// and it ends when the build ends.
    /// </remarks>
    public static bool IsForPreRendering => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(PreRenderingStart.AddressVariable));
}
