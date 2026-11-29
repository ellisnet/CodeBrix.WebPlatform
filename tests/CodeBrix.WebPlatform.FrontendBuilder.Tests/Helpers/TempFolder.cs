using System;
using System.IO;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;

/// <summary>A folder under the system temp folder that is deleted when disposed.</summary>
public sealed class TempFolder : IDisposable
{
    private readonly string _link;

    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cbwp-frontend-" + Guid.NewGuid().ToString("N"));
        RealPath = Path;
        Directory.CreateDirectory(Path);
    }

    private TempFolder(string real, string link)
    {
        RealPath = real;
        _link = link;
        Path = link;
    }

    /// <summary>
    /// A folder that is REACHED THROUGH A SYMBOLIC LINK: <see cref="Path"/> is the link (as a
    /// developer's folder may be: on macOS the temp folder itself is one), <see cref="RealPath"/>
    /// the folder it points to. Null when this system does not let the test make a link.
    /// </summary>
    public static TempFolder ThroughSymbolicLink()
    {
        var id = Guid.NewGuid().ToString("N");
        var real = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cbwp-frontend-real-" + id);
        var link = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cbwp-frontend-link-" + id);
        Directory.CreateDirectory(real);
        try
        {
            Directory.CreateSymbolicLink(link, real);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Directory.Delete(real, recursive: true);
            return null;
        }

        return new TempFolder(real, link);
    }

    public string Path { get; }

    /// <summary>The folder with no symbolic link in between (the same as <see cref="Path"/> for an ordinary one).</summary>
    public string RealPath { get; }

    public string Write(string relativePath, string content)
    {
        var full = System.IO.Path.Combine(Path, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full));
        File.WriteAllText(full, content);
        return full;
    }

    public string Combine(string relativePath) => System.IO.Path.Combine(Path, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));

    public void Dispose()
    {
        var root = RealPath;
        if (_link != null && Directory.Exists(_link))
        {
            Directory.Delete(_link);
        }

        if (!Directory.Exists(root))
        {
            return;
        }

        // git and libgit2 write their object files read-only; on Windows Directory.Delete refuses them.
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var attributes = File.GetAttributes(file);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
            }
        }

        Directory.Delete(root, recursive: true);
    }
}
