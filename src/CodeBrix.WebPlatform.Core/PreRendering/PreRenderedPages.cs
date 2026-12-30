using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.Core.PreRendering;

/// <summary>
/// Where the prerendered pages of the frontend applications are kept in the built frontend
/// (<see cref="BuiltFrontend.FolderName"/>). A prerendered page is a complete HTML document, the
/// application's own built <c>index.html</c> with the page's content written into it. The
/// frontend build writes the documents and the backend answers the pages' addresses with them;
/// both ask here for a page's place, so that they cannot disagree. An application's documents
/// are in the folder <see cref="FolderName"/> inside the application's own folder, so they are
/// replaced and removed with the application they belong to. The name of a document is made from
/// the page's address (<see cref="GetFile(FrontendApplication, string)"/>). A document is only
/// ever sent for its page's address, never under its own name. Beside the documents is the list
/// of their pages (<see cref="ReadList(string, FrontendApplication)"/>).
/// </summary>
public static class PreRenderedPages
{
    /// <summary>
    /// The name of the folder, inside each application's folder, that holds the application's
    /// prerendered pages. The name is fixed. No application can have it as its name, because of
    /// the underscore.
    /// </summary>
    public const string FolderName = "_codebrix-prerendered";

    /// <summary>
    /// The name of the list of an application's prerendered pages, which the frontend build
    /// writes into the application's <see cref="FolderName"/> folder beside the documents: the
    /// address of each page that has a document, from the site's root and percent-encoded, one to
    /// a line; UTF-8, with a line feed after each. It is for tools that check the pages, and is
    /// never served. No document can have the name.
    /// </summary>
    public const string ListFileName = "pages.txt";

    /// <summary>The extension of a document.</summary>
    public const string FileExtension = ".html";

    /// <summary>The bytes of the address's hash that make a document's name: enough that no two addresses share one, and short for the systems that limit the length of a path.</summary>
    private const int NameBytes = 16;

    /// <summary>The folder of an application's prerendered pages.</summary>
    /// <param name="application">The application.</param>
    /// <returns>The folder, relative to the built frontend folder, with <c>/</c> between its
    /// parts and none at its ends.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is null.</exception>
    public static string GetFolder(FrontendApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);
        return application.Folder.Length == 0 ? FolderName : application.Folder + "/" + FolderName;
    }

    /// <summary>
    /// The place of the document of a page. All ways of writing one address give the same place
    /// (a slash at the end, the letters of a percent-encoding, a query or a hash); two addresses
    /// never do, whatever their letters, their length or the names a file system keeps for
    /// itself: the name is a hash of the address, in lowercase hexadecimal digits.
    /// </summary>
    /// <param name="application">The application the page belongs to.</param>
    /// <param name="address">The page's address as a browser sends it (percent-encoded), relative
    /// to the application (<see cref="FrontendAddressMatch.AddressInApplication"/>).</param>
    /// <returns>The document's file, relative to the built frontend folder, with <c>/</c>
    /// between its parts; <c>null</c> when the address cannot have one
    /// (<see cref="DescribeAddressProblem(string)"/> says why).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is null.</exception>
    public static string GetFile(FrontendApplication application, string address)
    {
        var folder = GetFolder(application);
        var segments = Read(address, out var problem);
        if (problem != null)
        {
            return null;
        }

        // No segment has a slash in it, so two addresses never give the same text.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("/" + string.Join('/', segments)));
        return folder + "/" + Convert.ToHexStringLower(hash.AsSpan(0, NameBytes)) + FileExtension;
    }

    /// <summary>The place of the list of an application's prerendered pages (<see cref="ListFileName"/>).</summary>
    /// <param name="application">The application.</param>
    /// <returns>The file, relative to the built frontend folder, with <c>/</c> between its parts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is null.</exception>
    public static string GetListFile(FrontendApplication application) => GetFolder(application) + "/" + ListFileName;

    /// <summary>
    /// Reads the list of an application's prerendered pages (<see cref="ListFileName"/>).
    /// </summary>
    /// <param name="builtFrontendDirectory">The built frontend folder: <see cref="BuiltFrontend.FolderName"/>
    /// in the backend's folder.</param>
    /// <param name="application">The application.</param>
    /// <returns>The addresses from the site's root, percent-encoded, in the order in which the
    /// build had them; empty when the application has no prerendered pages.</returns>
    /// <exception cref="ArgumentException"><paramref name="builtFrontendDirectory"/> is null or blank.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is null.</exception>
    /// <exception cref="IOException">The list could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The list could not be read.</exception>
    public static IReadOnlyList<string> ReadList(string builtFrontendDirectory, FrontendApplication application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(builtFrontendDirectory);
        var file = Path.Combine(Path.GetFullPath(builtFrontendDirectory), GetListFile(application).Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(file) ? File.ReadAllLines(file).Where(l => l.Length > 0).ToArray() : Array.Empty<string>();
    }

    /// <summary>
    /// Says why the page at an address cannot have a prerendered document, or <c>null</c> when it
    /// can: the backend would never be asked for the address, or could not tell it from another
    /// one. Such a page is answered as every page that is not prerendered.
    /// </summary>
    /// <param name="address">The page's address as a browser sends it (percent-encoded), relative
    /// to the application.</param>
    /// <returns>The problem as a sentence, or <c>null</c>.</returns>
    public static string DescribeAddressProblem(string address)
    {
        Read(address, out var problem);
        return problem == null ? null : $"The page '{address}' cannot be prerendered: {problem}.";
    }

    /// <summary>
    /// Whether a path in the built frontend names the folder of an application's prerendered
    /// pages or something in it. True for every spelling that reaches the folder: either
    /// separator, any letter case, and the dots, spaces and stream names at the end of a folder's
    /// name that a Windows file system does not look at.
    /// </summary>
    /// <param name="relativePath">The path, relative to the built frontend folder.</param>
    /// <returns>True when the path belongs to the prerendered pages.</returns>
    public static bool IsInFolder(string relativePath)
        => !string.IsNullOrEmpty(relativePath) && Array.Exists(relativePath.Split('/', '\\'), IsFolderName);

    /// <summary>
    /// Removes the prerendered pages of one application from a built frontend, with their
    /// compressed copies. A build that writes no pages for an application (a debug build, or
    /// prerendering is off for it) leaves none of an earlier build behind.
    /// </summary>
    /// <param name="builtFrontendDirectory">The built frontend folder.</param>
    /// <param name="application">The application.</param>
    /// <returns>True when there was a folder to remove.</returns>
    /// <exception cref="ArgumentException"><paramref name="builtFrontendDirectory"/> is null or blank.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is null.</exception>
    /// <exception cref="IOException">The folder could not be removed.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder could not be removed.</exception>
    public static bool Remove(string builtFrontendDirectory, FrontendApplication application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(builtFrontendDirectory);
        var folder = Path.Combine(Path.GetFullPath(builtFrontendDirectory), GetFolder(application).Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(folder))
        {
            return false;
        }

        Directory.Delete(folder, recursive: true);
        return true;
    }

    /// <summary>The segments of an address, percent-decoded, or what keeps it from having a document.</summary>
    private static IReadOnlyList<string> Read(string address, out string problem)
    {
        var segments = FrontendRouteText.SplitAddress(address);
        problem = segments == null ? "its address does not start with '/'"
            : segments.Contains(string.Empty) ? "its address has an empty segment (two slashes that follow each other)"
            : segments.Any(s => s is "." or "..") ? "its address has a '.' or '..' segment, which a browser resolves before it asks"
            : segments.Any(HasUndecodedText) ? "its address has a percent-encoding that a web server does not decode (an encoded slash, %2F, or bytes that are no text), so that it could not be told from the address that holds those characters themselves"
            : segments.Count > 0 && IsFileName(segments[^1]) ? "the last segment of its address has a dot, and the backend answers such an address as a file's, never with a page"
            : null;
        return segments;
    }

    /// <summary>
    /// Whether a decoded segment still has a percent sign with two hexadecimal digits, or a
    /// slash. A web server hands on an encoded slash and bytes that are not UTF-8 as they are, so
    /// <c>%2F</c> and <c>%252F</c> are the same text to a backend.
    /// </summary>
    private static bool HasUndecodedText(string segment) => segment.Contains('/') || HasPercentEncoding(segment);

    /// <summary>Whether a segment has a percent sign with two hexadecimal digits after it.</summary>
    internal static bool HasPercentEncoding(string segment)
    {
        for (var i = segment.IndexOf('%'); i >= 0 && i + 2 < segment.Length; i = segment.IndexOf('%', i + 1))
        {
            if (char.IsAsciiHexDigit(segment[i + 1]) && char.IsAsciiHexDigit(segment[i + 2]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a segment looks like a file's name, as ASP.NET Core's <c>nonfile</c> route constraint sees it: it has a dot with something other than dots after it.</summary>
    internal static bool IsFileName(string segment)
    {
        var dot = segment.IndexOf('.');
        return dot >= 0 && segment.AsSpan(dot).TrimStart('.').Length > 0;
    }

    private static bool IsFolderName(string segment)
    {
        var colon = segment.IndexOf(':');
        var name = colon < 0 ? segment : segment.Substring(0, colon);
        return string.Equals(name.TrimEnd('.', ' '), FolderName, StringComparison.OrdinalIgnoreCase);
    }
}
