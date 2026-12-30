using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.FrontendBuilder.Routes;

/// <summary>
/// Reads what <c>#[derive(Sitemap)]</c> plants in a compiled frontend: the custom section
/// <see cref="Name"/>, one route table after the other when several route enums derive it. The
/// format is described where it is written, in the macro crate's <c>table.rs</c>
/// (<c>Rust/codebrix-webplatform/macros/src</c>); the two change together, with
/// <see cref="Format"/>.
/// </summary>
/// <remarks>
/// A child router's enum plants a table of its own, and its parent's table holds the same table
/// where the child stands. The application's table is the one no other table holds. Its routes are
/// checked against the router's own site map, which travels in the table unchanged: should a
/// release of the router read an enum in another way than the derive does, the build says so
/// instead of writing a wrong table.
/// </remarks>
internal static class SiteMapSection
{
    /// <summary>The section's name.</summary>
    internal const string Name = "codebrix_site_map";

    /// <summary>The version of the format this reads.</summary>
    internal const int Format = 1;

    private const byte PageKind = 1;
    private const byte RedirectKind = 2;
    private const byte ChildKind = 3;
    private const int MaximumDepth = 32;

    private static ReadOnlySpan<byte> Magic => "CBSM"u8;

    /// <summary>Reads the application's route table from the section.</summary>
    /// <param name="section">The section's content.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidDataException">The section is damaged, or was written in another
    /// format, or holds the tables of several route enums that do not belong together, or the
    /// markings have mistakes. The message says which, and what to do.</exception>
    internal static FrontendRouteTable Read(byte[] section)
    {
        ArgumentNullException.ThrowIfNull(section);
        var tables = new List<PlantedTable>();
        var reader = new Reader(section, 0, section.Length);
        while (!reader.IsAtEnd)
        {
            tables.Add(ReadTable(reader, 0));
        }

        if (tables.Count == 0)
        {
            throw new InvalidDataException("it is empty.");
        }

        var children = tables.SelectMany(t => t.ChildNames).ToHashSet(StringComparer.Ordinal);
        var roots = tables.Where(t => !children.Contains(t.EnumName)).DistinctBy(t => t.EnumName, StringComparer.Ordinal).ToArray();
        if (roots.Length != 1)
        {
            throw new InvalidDataException(
                roots.Length == 0
                    ? "every route enum in it is a child router of another one."
                    : $"{roots.Length} route enums derive Sitemap and none of them is a child router of another: {string.Join(", ", roots.Select(r => r.EnumName))}. An application has one router: leave the derive on the enum its Router component names, and on the child routers of that enum.");
        }

        var root = roots[0];
        RequireTheRoutersOwnRoutes(root);
        var problems = FrontendRouteTable.DescribeProblems(root.Routes, root.SignedInAreas, root.PreRenderOffAreas);
        if (problems.Count > 0)
        {
            throw new InvalidDataException($"the markings of the route enum {root.EnumName} have mistakes." + string.Concat(problems.Select(p => Environment.NewLine + "  - " + p)));
        }

        return new FrontendRouteTable(root.Routes, root.SignedInAreas, root.PreRenderOffAreas);
    }

    private static PlantedTable ReadTable(Reader outer, int depth)
    {
        if (depth > MaximumDepth || !outer.Take(Magic.Length).SequenceEqual(Magic))
        {
            throw Damaged("a table does not start where one should");
        }

        var format = outer.Number16();
        var length = outer.Number32();
        if (format != Format)
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                $"it is written in format {format}, and this release of the platform reads format {Format}: the frontend was compiled with the shared crate of another release. Materialize the frontend with this build program (PlatformFrontend.MaterializeAsync) and build it again."));
        }

        var reader = outer.Part(length);
        var table = new PlantedTable { EnumName = reader.Text() };
        ReadSiteMap(reader, string.Empty, table.SiteMap, 0);
        table.SignedInAreas.AddRange(reader.Texts());
        table.PreRenderOffAreas.AddRange(reader.Texts());
        for (var count = reader.Number16(); count > 0; count--)
        {
            ReadEndpoint(reader, table, depth);
        }

        if (!reader.IsAtEnd)
        {
            throw Damaged("a table is longer than what it holds");
        }

        return table;
    }

    private static void ReadEndpoint(Reader reader, PlantedTable table, int depth)
    {
        var kind = reader.Byte();
        var marking = reader.Byte() switch
        {
            0 => FrontendRouteMarking.None,
            1 => FrontendRouteMarking.Include,
            2 => FrontendRouteMarking.LeaveOut,
            3 => FrontendRouteMarking.Disallow,
            _ => throw Damaged("a route has a marking that does not exist"),
        };
        var preRenderOff = reader.Byte() != 0;
        var name = reader.Text();
        var text = reader.Text();
        switch (kind)
        {
            case PageKind:
            case RedirectKind:
                table.Routes.Add(new FrontendRouteDeclaration { Text = text, Name = name, Marking = marking, PreRenderOff = preRenderOff, IsRedirect = kind == RedirectKind });
                break;
            case ChildKind:
                var child = ReadTable(reader, depth + 1);
                table.ChildNames.Add(child.EnumName);
                table.ChildNames.AddRange(child.ChildNames);
                table.SignedInAreas.AddRange(child.SignedInAreas.Select(a => Join(text, a)));
                table.PreRenderOffAreas.AddRange(child.PreRenderOffAreas.Select(a => Join(text, a)));
                table.Routes.AddRange(child.Routes.Select(r => new FrontendRouteDeclaration
                {
                    Text = Join(text, r.Text),
                    Name = r.Name,
                    Marking = r.Marking,
                    PreRenderOff = r.PreRenderOff,
                    IsRedirect = r.IsRedirect,
                }));
                break;
            default:
                throw Damaged("a route is of a kind that does not exist");
        }
    }

    /// <summary>Reads the router's own site map: every path from the top of its tree to a leaf is one route.</summary>
    private static void ReadSiteMap(Reader reader, string above, List<string> routes, int depth)
    {
        if (depth > MaximumDepth * 8)
        {
            throw Damaged("the router's site map does not end");
        }

        for (var count = reader.Number16(); count > 0; count--)
        {
            var tag = reader.Byte();
            var text = reader.Text();
            var here = tag switch
            {
                1 => Join(above, "/" + text),
                2 => Join(above, "/:" + text),
                3 => Join(above, "/:.." + text),
                4 => above,
                _ => throw new InvalidDataException("the router's site map has a kind of segment the platform does not know. The frontend uses another release of dioxus-router than the platform's; use the platform's crates."),
            };
            var before = routes.Count;
            ReadSiteMap(reader, here, routes, depth + 1);
            if (routes.Count == before)
            {
                routes.Add(here.Length == 0 ? "/" : here);
            }
        }
    }

    private static void RequireTheRoutersOwnRoutes(PlantedTable table)
    {
        var declared = table.Routes.Where(r => !r.IsRedirect).Select(r => r.Text).ToHashSet(StringComparer.Ordinal);
        var routers = table.SiteMap.ToHashSet(StringComparer.Ordinal);
        var differences = routers.Except(declared, StringComparer.Ordinal).Select(r => $"the router has '{r}' and no variant of the enum writes it")
            .Concat(declared.Except(routers, StringComparer.Ordinal).Select(r => $"the enum writes '{r}' and the router does not have it"))
            .ToArray();
        if (differences.Length > 0)
        {
            throw new InvalidDataException(
                $"the routes of {table.EnumName} are not the ones in the router's own site map: {string.Join("; ", differences)}. A #[nest(..)] with no route in it does this: remove it. Otherwise the frontend uses another release of dioxus-router than the platform's; use the platform's crates.");
        }
    }

    /// <summary>An address below another one; <c>/</c> stands for nothing in both.</summary>
    private static string Join(string above, string below)
    {
        var joined = above.TrimEnd('/') + (below == "/" ? string.Empty : below);
        return joined.Length == 0 ? "/" : joined;
    }

    private static InvalidDataException Damaged(string what)
        => new($"it is damaged ({what}). Remove the frontend's target folder and build again.");

    /// <summary>One table as it stands in the section, a child router's routes in their place.</summary>
    private sealed class PlantedTable
    {
        public string EnumName { get; init; }

        public List<string> SiteMap { get; } = new();

        public List<string> SignedInAreas { get; } = new();

        public List<string> PreRenderOffAreas { get; } = new();

        public List<FrontendRouteDeclaration> Routes { get; } = new();

        public List<string> ChildNames { get; } = new();
    }

    /// <summary>Reads numbers and texts from a part of the section, and never past its end.</summary>
    private sealed class Reader
    {
        private static readonly UTF8Encoding Utf8 = new(false, throwOnInvalidBytes: true);

        private readonly byte[] _bytes;
        private readonly int _end;
        private int _at;

        public Reader(byte[] bytes, int start, int end)
        {
            _bytes = bytes;
            _at = start;
            _end = end;
        }

        public bool IsAtEnd => _at == _end;

        public ReadOnlySpan<byte> Take(int count)
        {
            if (count > _end - _at)
            {
                throw Damaged("it ends too early");
            }

            var taken = _bytes.AsSpan(_at, count);
            _at += count;
            return taken;
        }

        public byte Byte() => Take(1)[0];

        public int Number16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

        public int Number32()
        {
            var value = BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
            return value > int.MaxValue ? throw Damaged("a table is longer than a file can be") : (int)value;
        }

        public string Text()
        {
            try
            {
                return Utf8.GetString(Take(Number16()));
            }
            catch (DecoderFallbackException)
            {
                throw Damaged("a text is not UTF-8");
            }
        }

        public IReadOnlyList<string> Texts()
        {
            var texts = new string[Number16()];
            for (var i = 0; i < texts.Length; i++)
            {
                texts[i] = Text();
            }

            return texts;
        }

        public Reader Part(int length)
        {
            Take(length);
            return new Reader(_bytes, _at - length, _at);
        }
    }
}
