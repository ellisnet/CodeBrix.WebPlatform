using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CodeBrix.WebPlatform.FrontendBuilder.Internal;

/// <summary>
/// A path with every symbolic link in it resolved, as cargo reports paths (it opens a manifest
/// by its canonical path). A folder reached through a link - on macOS the temporary folder
/// itself is one - has two spellings; comparing or combining paths only makes sense on one.
/// </summary>
internal static class RealPath
{
    private const int MaximumLinks = 64;

    /// <summary>
    /// The full path with every symbolic link resolved, component by component. A component
    /// that does not exist is kept as it is (with the rest of the path after it).
    /// </summary>
    /// <param name="path">A path, relative to the current folder or full.</param>
    internal static string Of(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var pending = new Queue<string>(Components(full, root));
        var current = root;
        var links = 0;
        while (pending.Count > 0)
        {
            var next = Path.Combine(current, pending.Dequeue());
            var target = LinkTarget(next);
            if (target == null || links >= MaximumLinks)
            {
                current = next;
                continue;
            }

            links++;
            var resolved = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(current, target));
            var rest = pending.ToList();
            root = Path.GetPathRoot(resolved) ?? string.Empty;
            current = root;
            pending = new Queue<string>(Components(resolved, root).Concat(rest));
        }

        return current.Length > root.Length ? current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : current;
    }

    private static IEnumerable<string> Components(string full, string root)
        => full.Substring(root.Length).Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);

    private static string LinkTarget(string path)
    {
        try
        {
            FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : File.Exists(path) ? new FileInfo(path) : null;
            return info?.LinkTarget;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
