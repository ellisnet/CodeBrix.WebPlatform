using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBrix.TomlParse;
using CodeBrix.TomlParse.Model;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.FrontendBuilder.Routes;

/// <summary>
/// The route tables an earlier build recorded in the frontend manifest, so that a build of one
/// application can keep the others'. Unlike the backend's reader of the file, this one refuses
/// nothing: what it cannot read is simply not kept, because the build is about to write the file
/// again.
/// </summary>
internal static class RecordedRouteTables
{
    /// <summary>Reads the recorded tables.</summary>
    /// <param name="manifestFile">The manifest's path.</param>
    /// <returns>The tables by application name; empty when there is no manifest, or none that can be read.</returns>
    internal static IReadOnlyDictionary<string, FrontendRouteTable> Read(string manifestFile)
    {
        var tables = new Dictionary<string, FrontendRouteTable>(StringComparer.Ordinal);
        TomlTable document;
        try
        {
            document = File.Exists(manifestFile) ? TomlSerializer.Deserialize<TomlTable>(File.ReadAllText(manifestFile)) : null;
        }
        catch (Exception exception) when (exception is TomlException or IOException or UnauthorizedAccessException)
        {
            return tables;
        }

        if (document == null || Value<long>(document, FrontendManifest.FormatKey) != FrontendManifest.CurrentFormat || Value<TomlTableArray>(document, FrontendManifest.ApplicationTable) is not { } applications)
        {
            return tables;
        }

        foreach (var application in applications)
        {
            var name = Value<string>(application, FrontendManifest.NameKey);
            if (name != null && Value<TomlTableArray>(application, FrontendManifest.RouteTable) is { } routes)
            {
                var declarations = routes.Select(ReadRoute).ToArray();
                var signedIn = Areas(application, FrontendManifest.SignedInAreasKey);
                var preRenderOff = Areas(application, FrontendManifest.PreRenderOffAreasKey);
                if (FrontendRouteTable.DescribeProblems(declarations, signedIn, preRenderOff).Count == 0)
                {
                    tables[name] = new FrontendRouteTable(declarations, signedIn, preRenderOff);
                }
            }
        }

        return tables;
    }

    private static FrontendRouteDeclaration ReadRoute(TomlTable route) => new()
    {
        Text = Value<string>(route, FrontendManifest.RouteTextKey),
        Name = Value<string>(route, FrontendManifest.RouteNameKey),
        Marking = Value<string>(route, FrontendManifest.RouteMarkingKey) switch
        {
            FrontendManifest.IncludeMarking => FrontendRouteMarking.Include,
            FrontendManifest.LeaveOutMarking => FrontendRouteMarking.LeaveOut,
            FrontendManifest.DisallowMarking => FrontendRouteMarking.Disallow,
            _ => FrontendRouteMarking.None,
        },
        PreRenderOff = Value<bool>(route, FrontendManifest.RoutePreRenderOffKey),
        IsRedirect = Value<bool>(route, FrontendManifest.RouteRedirectKey),
    };

    private static string[] Areas(TomlTable application, string key)
        => (Value<TomlArray>(application, key) ?? new TomlArray()).OfType<string>().ToArray();

    private static T Value<T>(TomlTable table, string key) => table.TryGetValue(key, out var value) && value is T typed ? typed : default;
}
