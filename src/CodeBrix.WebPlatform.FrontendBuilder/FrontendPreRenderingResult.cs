using System;
using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.PreRendering;

namespace CodeBrix.WebPlatform.FrontendBuilder;

/// <summary>
/// What a release build did about the prerendered pages of one application
/// (<see cref="PlatformFrontendOptions.PreRender"/>). Found in
/// <see cref="FrontendBuildResult.PreRendering"/>. A build succeeds although pages were skipped;
/// a build program that wants to be stricter looks at <see cref="SkippedPages"/>.
/// </summary>
public sealed class FrontendPreRenderingResult
{
    internal FrontendPreRenderingResult(IReadOnlyList<string> pages, IReadOnlyList<FrontendSkippedPage> skippedPages, string listFile, long documentBytes, FrontendCompressionResult compression, TimeSpan elapsed)
    {
        Pages = pages;
        SkippedPages = skippedPages;
        ListFile = listFile;
        DocumentBytes = documentBytes;
        Compression = compression;
        Elapsed = elapsed;
    }

    /// <summary>
    /// The pages that were prerendered: their addresses from the site's root, percent-encoded,
    /// first those of the routes without a dynamic segment, then the others in the order in which
    /// the backend lists them. The place of a page's document is
    /// <see cref="PreRenderedPages.GetFile(Core.Applications.FrontendApplication, string)"/>.
    /// </summary>
    public IReadOnlyList<string> Pages { get; }

    /// <summary>The pages that were to be prerendered and could not be, in the same order, each with the reasons.</summary>
    public IReadOnlyList<FrontendSkippedPage> SkippedPages { get; }

    /// <summary>
    /// The file with the lines of <see cref="Pages"/> beside the documents
    /// (<see cref="PreRenderedPages.ListFileName"/>), as a full path; <c>null</c> when no page was
    /// prerendered.
    /// </summary>
    public string ListFile { get; }

    /// <summary>The size of all documents together, uncompressed.</summary>
    public long DocumentBytes { get; }

    /// <summary>The compressed copies of the documents, as for an application's files (<see cref="FrontendBuildResult.Compression"/>).</summary>
    public FrontendCompressionResult Compression { get; }

    /// <summary>How long it took to draw the pages, without compiling the frontend for this machine and without the compression.</summary>
    public TimeSpan Elapsed { get; }
}
