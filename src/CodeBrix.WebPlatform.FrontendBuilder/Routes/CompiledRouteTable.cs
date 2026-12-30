using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.FrontendBuilder.Routes;

/// <summary>
/// The route table the compiler left in a frontend whose route enum derives <c>Sitemap</c>. The
/// build reads it from cargo's own output, which dx leaves on disk, and takes it out of the files
/// that ship (<see cref="RemoveFromSite"/>).
/// </summary>
internal static class CompiledRouteTable
{
    /// <summary>The cargo profile dx builds a release web application with, and so the name of its output folder.</summary>
    internal const string ReleaseProfile = "wasm-release";

    /// <summary>
    /// Where cargo leaves the compiled frontend of a release build (the same place in both of
    /// cargo's target layouts, which differ only in where the intermediate files are).
    /// </summary>
    /// <param name="targetDirectory">The frontend's <c>target</c> folder.</param>
    /// <param name="packageName">The frontend's package name.</param>
    internal static string GetPath(string targetDirectory, string packageName)
        => Path.Combine(targetDirectory, FrontendRequirements.WebAssemblyTarget, ReleaseProfile, packageName + ".wasm");

    /// <summary>Reads the route table of a frontend that was just built.</summary>
    /// <param name="path">The compiled frontend (<see cref="GetPath"/>).</param>
    /// <param name="subject">How messages name the frontend.</param>
    /// <returns>The table, or <c>null</c> when no route enum of the frontend derives <c>Sitemap</c>.</returns>
    /// <exception cref="FrontendBuildException">The file is missing or cannot be read, its table
    /// is damaged or of another release, or the application's markings have mistakes.</exception>
    internal static FrontendRouteTable Read(string path, string subject)
    {
        if (!File.Exists(path))
        {
            throw new FrontendBuildException(
                $"The route table of {subject} could not be read: cargo's output is not at '{path}'. cargo and dx must keep their output in the frontend's own target folder; remove a CARGO_TARGET_DIR variable or a target-dir setting of cargo's that moves it.");
        }

        try
        {
            using var file = File.OpenRead(path);
            var section = WasmCustomSections.Read(file, SiteMapSection.Name);
            return section == null ? null : SiteMapSection.Read(section);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new FrontendBuildException($"The route table of {subject}, in '{path}', cannot be used: {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Takes the route table out of every <c>.wasm</c> file of a site dx built, whatever the
    /// features of the build: it is for the build, and says more about an application (the areas
    /// that need a signed-in user, for one) than a visitor's browser needs. dx drops it when it
    /// splits a bundle and keeps it otherwise. A site without one is not touched. The names of the
    /// files stay: dx's hash in a name is over the file as it was, so a file whose content
    /// changes still changes its name.
    /// </summary>
    /// <param name="siteDirectory">The site.</param>
    /// <returns>The files that were changed.</returns>
    internal static IReadOnlyList<string> RemoveFromSite(string siteDirectory)
    {
        var changed = new List<string>();
        foreach (var path in Directory.EnumerateFiles(siteDirectory, "*.wasm", SearchOption.AllDirectories).ToList())
        {
            byte[] without;
            try
            {
                using var file = File.OpenRead(path);
                without = WasmCustomSections.Remove(file, SiteMapSection.Name);
            }
            catch (InvalidDataException)
            {
                // Not a WebAssembly file, whatever its name: an asset of the application's own.
                continue;
            }

            if (without != null)
            {
                File.WriteAllBytes(path, without);
                changed.Add(path);
            }
        }

        return changed;
    }
}
