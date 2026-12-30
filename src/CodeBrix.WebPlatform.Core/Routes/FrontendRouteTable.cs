using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.WebPlatform.Core.Routes;

/// <summary>
/// The route table of one frontend application: its routes, in the order in which its router
/// tries them, with the application's markings worked out. The frontend build reads it from the
/// compiled frontend (the routes of the enum that derives <c>Sitemap</c>) and records it in the
/// frontend manifest, where the backend finds it. Which route an address leads to is worked out
/// here and nowhere else (<see cref="Match(string)"/>), so that the build and the backend cannot
/// disagree. All texts are relative to the application: they never hold the name it is served
/// below.
/// </summary>
public sealed class FrontendRouteTable
{
    private readonly FrontendRoute[] _routes;
    private readonly FrontendRouteArea[] _signedInAreas;
    private readonly FrontendRouteArea[] _preRenderOffAreas;

    /// <summary>Creates the table and works out every route's markings.</summary>
    /// <param name="routes">The routes, in the order in which the router tries them.</param>
    /// <param name="signedInAreas">The addresses of the areas that need a signed-in user
    /// (<c>/app</c>; <c>/</c> for the whole application), or <c>null</c> for none.</param>
    /// <param name="preRenderOffAreas">The addresses of the areas that are not to be prerendered,
    /// or <c>null</c> for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="routes"/> is null.</exception>
    /// <exception cref="ArgumentException">There is something wrong with the routes or the
    /// markings; the message has every line of <see cref="DescribeProblems"/>.</exception>
    public FrontendRouteTable(IEnumerable<FrontendRouteDeclaration> routes, IEnumerable<string> signedInAreas = null, IEnumerable<string> preRenderOffAreas = null)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var problems = new List<string>();
        (_routes, _signedInAreas, _preRenderOffAreas) = Read(routes, signedInAreas, preRenderOffAreas, problems);
        if (problems.Count > 0)
        {
            throw new ArgumentException(string.Join(Environment.NewLine, problems), nameof(routes));
        }
    }

    /// <summary>The routes, redirects included, in the order in which the router tries them.</summary>
    public IReadOnlyList<FrontendRoute> Routes => _routes;

    /// <summary>The areas that need a signed-in user, in the order of the markings.</summary>
    public IReadOnlyList<FrontendRouteArea> SignedInAreas => _signedInAreas;

    /// <summary>The areas that are not to be prerendered, in the order of the markings.</summary>
    public IReadOnlyList<FrontendRouteArea> PreRenderOffAreas => _preRenderOffAreas;

    /// <summary>
    /// Says what is wrong with routes and markings that are to make a table: a text that is no
    /// route; an area no route is in; an <c>include</c> on a route outside every signed-in area;
    /// two routes with the same addresses and different markings; no route at all.
    /// </summary>
    /// <param name="routes">The routes.</param>
    /// <param name="signedInAreas">The addresses of the signed-in areas, or <c>null</c>.</param>
    /// <param name="preRenderOffAreas">The addresses of the areas that are not to be prerendered, or <c>null</c>.</param>
    /// <returns>One sentence or two for each problem, with the route named and what to do; empty
    /// when a table can be made.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="routes"/> is null.</exception>
    public static IReadOnlyList<string> DescribeProblems(IEnumerable<FrontendRouteDeclaration> routes, IEnumerable<string> signedInAreas = null, IEnumerable<string> preRenderOffAreas = null)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var problems = new List<string>();
        Read(routes, signedInAreas, preRenderOffAreas, problems);
        return problems;
    }

    /// <summary>
    /// Finds the route an address leads to: the first one of the table that takes the whole
    /// address, which is the one the application's router shows. Fixed text is compared letter
    /// for letter, a slash at the end stands for nothing, and the query and the hash are not
    /// looked at. Whether the text of a dynamic segment is one the application accepts (a number,
    /// say) is not known here: such an address matches the route.
    /// </summary>
    /// <param name="address">The address as a browser sends it (percent-encoded), relative to the
    /// application: it starts with <c>/</c> and does not hold the name the application is served
    /// below.</param>
    /// <returns>The match, or <c>null</c> when the address is no route's.</returns>
    public FrontendRouteMatch Match(string address)
    {
        var segments = FrontendRouteText.SplitAddress(address);
        if (segments == null)
        {
            return null;
        }

        var route = Array.Find(_routes, r => r.Takes(segments));
        return route == null
            ? null
            : new FrontendRouteMatch(route, Array.Exists(_signedInAreas, a => a.HoldsAddress(segments)), Array.Exists(_preRenderOffAreas, a => a.HoldsAddress(segments)));
    }

    private static (FrontendRoute[] Routes, FrontendRouteArea[] SignedIn, FrontendRouteArea[] PreRenderOff) Read(
        IEnumerable<FrontendRouteDeclaration> routes, IEnumerable<string> signedInAreas, IEnumerable<string> preRenderOffAreas, List<string> problems)
    {
        var declared = new List<(FrontendRouteDeclaration Declaration, IReadOnlyList<FrontendRouteSegment> Segments)>();
        foreach (var route in routes)
        {
            var segments = FrontendRouteText.Parse(route?.Text, out var problem);
            if (problem == null)
            {
                declared.Add((route, segments));
            }
            else
            {
                problems.Add($"The route '{route?.Text}'{Named(route)} {problem}.");
            }
        }

        if (declared.Count == 0 && problems.Count == 0)
        {
            problems.Add("The route table has no route.");
        }

        var pages = declared.Where(d => !d.Declaration.IsRedirect).Select(d => d.Segments).ToArray();
        var signedIn = ReadAreas(signedInAreas, "sitemap(signed_in", pages, problems);
        var preRenderOff = ReadAreas(preRenderOffAreas, "pre_render(off", pages, problems);
        var result = declared
            .Select(d => new FrontendRoute(d.Declaration, d.Segments, signedIn.Any(a => a.Holds(d.Segments)), preRenderOff.Any(a => a.Holds(d.Segments))))
            .ToArray();
        foreach (var route in result.Where(r => r.Declaration.Marking == FrontendRouteMarking.Include && !r.IsInSignedInArea))
        {
            problems.Add($"The route '{route.Text}'{Named(route.Declaration)} is marked #[sitemap(include)], which makes a page inside a signed-in area public, but it is in no such area"
                + (signedIn.Length == 0 ? " (the route enum has none)" : $" (the areas are {string.Join(", ", signedIn.Select(a => $"'{a.Text}'"))})")
                + ". It is listed without a marking: remove it, or mark the area on the enum with #[sitemap(signed_in(\"/address\"))].");
        }

        AddClashes(result, problems);
        return (result, signedIn, preRenderOff);
    }

    private static FrontendRouteArea[] ReadAreas(IEnumerable<string> areas, string marking, IReadOnlyList<IReadOnlyList<FrontendRouteSegment>> pages, List<string> problems)
    {
        var result = new List<FrontendRouteArea>();
        foreach (var text in areas ?? Array.Empty<string>())
        {
            var segments = FrontendRouteText.Parse(text, out var problem);
            if (problem == null && segments.Any(s => s.Kind == FrontendRouteSegmentKind.CatchAll))
            {
                problem = "has a catch-all segment; an area holds everything below its address already, so leave that part out";
            }

            if (problem != null)
            {
                problems.Add($"The area in #[{marking}(\"{text}\"))] {problem}.");
                continue;
            }

            var area = new FrontendRouteArea(segments);
            if (!pages.Any(area.Holds))
            {
                problems.Add($"#[{marking}(\"{text}\"))] matches no route: none is at '{area.Text}' or below it. Write the address as the routes are written, or remove the marking.");
            }

            if (!result.Any(a => a.Holds(segments) && a.Segments.Count == segments.Count))
            {
                result.Add(area);
            }
        }

        return result.ToArray();
    }

    /// <summary>
    /// Two pages with the same addresses: the router only ever shows the first, so a marking on
    /// the other one that says something else would be lost without a word.
    /// </summary>
    private static void AddClashes(IReadOnlyList<FrontendRoute> routes, List<string> problems)
    {
        for (var i = 0; i < routes.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                var (first, second) = (routes[j], routes[i]);
                if (first.IsRedirect || second.IsRedirect || first.Segments.Count != second.Segments.Count || !first.Segments.Zip(second.Segments).All(p => p.First.IsSamePlace(p.Second)))
                {
                    continue;
                }

                if (first.Declaration.Marking != second.Declaration.Marking || first.Declaration.PreRenderOff != second.Declaration.PreRenderOff)
                {
                    problems.Add($"The routes '{first.Text}'{Named(first.Declaration)} and '{second.Text}'{Named(second.Declaration)} have the same addresses but not the same markings. The router always shows the first one: give both the same markings, or remove one of the routes.");
                }

                break;
            }
        }
    }

    private static string Named(FrontendRouteDeclaration route) => route?.Name == null ? string.Empty : $" ({route.Name})";
}
