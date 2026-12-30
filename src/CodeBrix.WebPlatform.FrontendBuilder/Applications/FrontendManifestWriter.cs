using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.FrontendBuilder.Applications;

/// <summary>
/// Writes the frontend manifest (<see cref="FrontendManifest"/>): the small file in the built
/// frontend folder (<see cref="BuiltFrontend.FolderName"/>) that tells the backend which
/// frontend applications are registered and where their sites are, with the route table of each
/// application the set holds one for. The frontend build writes
/// it whenever it fills that folder, for every registered application; the backend reads it
/// when it starts. The file is build output.
/// </summary>
public static class FrontendManifestWriter
{
    /// <summary>The text of the manifest for a set of applications (UTF-8, line feeds).</summary>
    /// <param name="applications">The registered applications, with the route tables to record.</param>
    /// <returns>The file's content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="applications"/> is null.</exception>
    public static string Create(FrontendApplicationSet applications)
    {
        ArgumentNullException.ThrowIfNull(applications);
        var text = new StringBuilder();
        text.Append("# Written by CodeBrix.WebPlatform.FrontendBuilder when the frontend is built: the frontend\n");
        text.Append("# applications in this folder, for the backend that serves them.\n");
        text.Append("# Build output: never edit it and do not commit it; every build writes it anew.\n");
        text.Append(FrontendManifest.WrittenByKey).Append(" = \"").Append(FrontendManifest.WrittenBy).Append("\"\n");
        text.Append(FrontendManifest.FormatKey).Append(" = ").Append(FrontendManifest.CurrentFormat).Append('\n');
        foreach (var application in applications)
        {
            // Names and folders are lowercase letters, digits and hyphens, so they need no escaping.
            text.Append('\n');
            text.Append("[[").Append(FrontendManifest.ApplicationTable).Append("]]\n");
            text.Append(FrontendManifest.NameKey).Append(" = \"").Append(application.Name).Append("\"\n");
            text.Append(FrontendManifest.DefaultKey).Append(" = ").Append(application.IsDefault ? "true" : "false").Append('\n');
            text.Append(FrontendManifest.FolderKey).Append(" = \"").Append(application.Folder).Append("\"\n");
            var table = applications.GetRouteTable(application);
            if (table != null)
            {
                AppendRouteTable(text, table);
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// An application's route table as it was declared: the areas and each route with its own
    /// marking. What follows from them is worked out again when the file is read.
    /// </summary>
    private static void AppendRouteTable(StringBuilder text, FrontendRouteTable table)
    {
        AppendAreas(text, FrontendManifest.SignedInAreasKey, table.SignedInAreas);
        AppendAreas(text, FrontendManifest.PreRenderOffAreasKey, table.PreRenderOffAreas);
        foreach (var route in table.Routes)
        {
            text.Append('\n');
            text.Append("[[").Append(FrontendManifest.ApplicationTable).Append('.').Append(FrontendManifest.RouteTable).Append("]]\n");
            text.Append(FrontendManifest.RouteTextKey).Append(" = ").Append(Quoted(route.Text)).Append('\n');
            if (route.Name != null)
            {
                text.Append(FrontendManifest.RouteNameKey).Append(" = ").Append(Quoted(route.Name)).Append('\n');
            }

            var marking = route.Declaration.Marking switch
            {
                FrontendRouteMarking.Include => FrontendManifest.IncludeMarking,
                FrontendRouteMarking.LeaveOut => FrontendManifest.LeaveOutMarking,
                FrontendRouteMarking.Disallow => FrontendManifest.DisallowMarking,
                _ => null,
            };
            if (marking != null)
            {
                text.Append(FrontendManifest.RouteMarkingKey).Append(" = \"").Append(marking).Append("\"\n");
            }

            if (route.Declaration.PreRenderOff)
            {
                text.Append(FrontendManifest.RoutePreRenderOffKey).Append(" = true\n");
            }

            if (route.IsRedirect)
            {
                text.Append(FrontendManifest.RouteRedirectKey).Append(" = true\n");
            }
        }
    }

    private static void AppendAreas(StringBuilder text, string key, IReadOnlyList<FrontendRouteArea> areas)
    {
        if (areas.Count > 0)
        {
            text.Append(key).Append(" = [").AppendJoin(", ", areas.Select(a => Quoted(a.Text))).Append("]\n");
        }
    }

    /// <summary>A text as a TOML basic string: quotes, backslashes and control characters escaped.</summary>
    private static string Quoted(string value)
    {
        var text = new StringBuilder("\"");
        foreach (var c in value)
        {
            if (c is '"' or '\\')
            {
                text.Append('\\').Append(c);
            }
            else if (char.IsControl(c))
            {
                text.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
            else
            {
                text.Append(c);
            }
        }

        return text.Append('"').ToString();
    }

    /// <summary>The manifest's path in a built frontend folder.</summary>
    /// <param name="builtFrontendDirectory">The built frontend folder.</param>
    /// <returns>The path of <see cref="FrontendManifest.FileName"/> in it.</returns>
    public static string GetPath(string builtFrontendDirectory)
        => Path.Combine(Path.GetFullPath(builtFrontendDirectory), FrontendManifest.FileName);

    /// <summary>Writes the manifest into a built frontend folder, replacing the one that is there.</summary>
    /// <param name="builtFrontendDirectory">The built frontend folder; created when missing.</param>
    /// <param name="applications">The registered applications.</param>
    /// <returns>The path of the file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="applications"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="builtFrontendDirectory"/> is blank.</exception>
    public static string Write(string builtFrontendDirectory, FrontendApplicationSet applications)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(builtFrontendDirectory);
        var path = GetPath(builtFrontendDirectory);
        var text = Create(applications);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }
}
