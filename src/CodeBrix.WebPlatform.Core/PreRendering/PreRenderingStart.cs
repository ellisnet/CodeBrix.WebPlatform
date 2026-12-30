namespace CodeBrix.WebPlatform.Core.PreRendering;

/// <summary>
/// The two names the frontend build and the backend share for the time in which pages are
/// prerendered: a release build then starts the application's own backend for the data of the
/// pages, and stops it afterwards. A backend's own code asks
/// <c>CodeBrix.WebPlatform.Backend.PlatformBackendStart.IsForPreRendering</c> and needs neither.
/// </summary>
public static class PreRenderingStart
{
    /// <summary>
    /// The environment variable that tells a backend that it is started for prerendering. Its
    /// value is the address the backend has to answer at, an <c>http</c> address of this machine
    /// alone: <c>http://127.0.0.1:5001</c>. In an ordinary start it is not set.
    /// </summary>
    public const string AddressVariable = "CODEBRIX_WEBPLATFORM_PRERENDERING";

    /// <summary>
    /// The path at which a backend started for prerendering says that it is ready: it answers a
    /// GET there with its process id as plain text, so that the build knows that the backend it
    /// has started is the one that answers. In an ordinary start nothing answers there.
    /// </summary>
    public const string ReadyPath = "/_codebrix-prerendering/ready";
}
