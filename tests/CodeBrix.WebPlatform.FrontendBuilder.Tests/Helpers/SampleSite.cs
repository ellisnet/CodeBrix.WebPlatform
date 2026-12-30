using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;

/// <summary>
/// The small whole site of tests/CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite: its
/// backend, in the folder its own build put it in, and its frontend's source.
/// </summary>
public static class SampleSite
{
    /// <summary>The backend's assembly, as the build of this test project recorded it.</summary>
    public static string Assembly { get; } = Path.GetFullPath(typeof(SampleSite).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "SampleSite").Value);

    /// <summary>The environment that makes the backend behave in a way (<c>Program.Variable</c> there).</summary>
    public static Dictionary<string, string> Behaving(string behaviour) => new() { ["SAMPLE_SITE"] = behaviour };

    /// <summary>Copies the frontend's source into a folder: what the developer writes, nothing a build made.</summary>
    public static void CopyFrontend(string destination)
    {
        var source = Path.Combine(ProjectFolder(), "frontend");
        foreach (var file in new[] { "Cargo.toml", "Dioxus.toml", "tailwind.css", "src/main.rs" })
        {
            var copy = Path.Combine(destination, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.Copy(Path.Combine(source, file.Replace('/', Path.DirectorySeparatorChar)), copy);
        }
    }

    private static string ProjectFolder()
    {
        var name = Path.GetFileNameWithoutExtension(Assembly);
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(Assembly)); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, name + ".csproj")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The sample site's project was not found above " + Assembly);
    }
}
