using System;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>The application's own backend while the build prerenders pages; disposing it stops it.</summary>
internal interface IPreRenderBackend : IAsyncDisposable
{
    /// <summary>Where it answers: <c>http://127.0.0.1:&lt;port&gt;</c>.</summary>
    string Address { get; }

    /// <summary>Completes when the backend has ended by itself, and its last lines are there.</summary>
    Task Ended { get; }

    /// <summary>Whether it still answers.</summary>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    Task<bool> AnswersAsync(CancellationToken cancellationToken);

    /// <summary>The last lines it wrote, for a message.</summary>
    string LastOutput { get; }
}
