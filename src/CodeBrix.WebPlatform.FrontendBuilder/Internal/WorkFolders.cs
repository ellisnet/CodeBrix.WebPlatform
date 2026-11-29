using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace CodeBrix.WebPlatform.FrontendBuilder.Internal;

/// <summary>
/// Temporary work folders named <c>&lt;prefix&gt;&lt;process id&gt;-&lt;guid&gt;</c>, and the
/// removal of those a run left behind (a build program that was stopped, or crashed, half-way):
/// a folder is removed when the process that made it no longer runs, or when it is this
/// process's own and no longer in use. A folder of the earlier form without a process id is
/// removed once it is an hour old.
/// </summary>
internal static class WorkFolders
{
    private static readonly ConcurrentDictionary<string, byte> InUse = new(StringComparer.Ordinal);

    private static readonly TimeSpan EarlierFormAge = TimeSpan.FromHours(1);

    /// <summary>A new work folder's full path (not yet made), marked as in use until <see cref="Release"/>.</summary>
    /// <param name="parent">The folder it goes in.</param>
    /// <param name="prefix">Its name's start.</param>
    internal static string Reserve(string parent, string prefix)
    {
        var path = Path.Combine(parent, prefix + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N"));
        InUse[path] = 0;
        return path;
    }

    /// <summary>Removes a work folder (best effort) and its in-use mark.</summary>
    /// <param name="path">The folder.</param>
    internal static void Release(string path)
    {
        if (path == null)
        {
            return;
        }

        DeleteQuietly(path);
        InUse.TryRemove(path, out _);
    }

    /// <summary>Whether a work folder of this process is in use (reserved and not yet released).</summary>
    /// <param name="path">The folder.</param>
    internal static bool IsInUse(string path) => InUse.ContainsKey(path);

    /// <summary>Removes the work folders of this prefix that a run left behind (see the class).</summary>
    /// <param name="parent">The folder they are in.</param>
    /// <param name="prefix">Their name's start.</param>
    internal static void RemoveLeftBehind(string parent, string prefix)
    {
        if (!Directory.Exists(parent))
        {
            return;
        }

        string[] folders;
        try
        {
            folders = Directory.GetDirectories(parent, prefix + "*");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var folder in folders)
        {
            if (IsLeftBehind(folder, Path.GetFileName(folder).Substring(prefix.Length)))
            {
                DeleteQuietly(folder);
            }
        }
    }

    private static bool IsLeftBehind(string folder, string rest)
    {
        if (InUse.ContainsKey(folder))
        {
            return false;
        }

        var dash = rest.IndexOf('-');
        if (dash <= 0 || !int.TryParse(rest.AsSpan(0, dash), NumberStyles.None, CultureInfo.InvariantCulture, out var processId))
        {
            try
            {
                return DateTime.UtcNow - Directory.GetLastWriteTimeUtc(folder) > EarlierFormAge;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        return processId == Environment.ProcessId || !IsRunning(processId);
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Removes a folder and everything in it; a failure is ignored (the next run tries again).</summary>
    internal static void DeleteQuietly(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Best effort: the next run removes it.
        }
    }
}
