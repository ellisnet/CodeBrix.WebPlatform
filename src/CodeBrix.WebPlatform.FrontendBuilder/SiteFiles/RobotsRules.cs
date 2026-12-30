using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;

namespace CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;

/// <summary>
/// The <c>Allow</c> and <c>Disallow</c> lines the markings of the applications' routes give.
/// <para>
/// WHAT A LINE MAY TAKE. What is not named is allowed, so every line must take the addresses that
/// are meant and no others. A page (<c>/search</c>) is four lines: <c>/search$</c>,
/// <c>/search?</c> (a query follows), and the same two with the slash at the end that the router
/// ignores. An area (<c>/app</c>) is <c>/app$</c>, <c>/app?</c> and <c>/app/</c>, which does not
/// take <c>/apple</c>. A dynamic segment is <c>*</c>, which in <c>robots.txt</c> takes slashes
/// too, and also nothing at all: <c>/sources/*</c> alone would take <c>/sources/</c>,
/// <c>/sources/new</c> and <c>/sources/7/notes</c>. Which of these are public pages is worked out
/// with EXAMPLES: addresses of every route, with the fixed texts of the other routes in the place
/// of its dynamic segments. The route table says of each what is right; where the lines so far say
/// something else, the line for exactly that kind of address is added.
/// </para>
/// <para>
/// WHEN NO LINE CAN SAY IT, THE PUBLIC PAGE WINS: a <c>Disallow</c> that would still take an example
/// of a public page is left out. That needs a rare tangle of overlapping dynamic routes; it is
/// said in <see cref="Notes"/>.
/// </para>
/// <para>
/// WHICH LINE COUNTS. For the crawlers that follow RFC 9309 the longest pattern that takes the
/// address, and an <c>Allow</c> among equals. The lines are written in exactly that order, so a
/// crawler that takes the first one that fits comes to the same answer.
/// </para>
/// <para>
/// WHAT NO LINE EVER TAKES: <c>/api</c>, an application's <c>/assets</c>, a named application's
/// addresses by another one's routes - a crawler that draws a page must be able to fetch all of
/// it. That is why every line starts with a FIXED first segment of the application's own routes.
/// A whole signed-in application (<c>signed_in("/")</c>) is therefore written as one area for
/// each first segment, never as <c>Disallow: /</c>; an area that starts with a dynamic segment
/// gets no line, which <see cref="Notes"/> says; and a page marked <c>disallow</c> that starts
/// with one is refused (<see cref="Problems"/>), because the developer would rely on it.
/// </para>
/// </summary>
internal sealed class RobotsRules
{
    private readonly HashSet<RobotsRule> _rules = new();
    private readonly List<string> _notes = new();
    private readonly List<string> _problems = new();

    private RobotsRules()
    {
    }

    /// <summary>The lines, the one that counts first.</summary>
    internal IReadOnlyList<RobotsRule> Lines { get; private set; }

    /// <summary>What a marking asks for and no line can say, as sentences.</summary>
    internal IReadOnlyList<string> Notes => _notes;

    /// <summary>The markings the build must refuse, as sentences that say what to do.</summary>
    internal IReadOnlyList<string> Problems => _problems;

    /// <summary>Works the lines out.</summary>
    /// <param name="applications">Every application of the site, with the route tables that are known.</param>
    internal static RobotsRules Create(FrontendApplicationSet applications)
    {
        var rules = new RobotsRules();
        foreach (var application in applications.Where(a => applications.GetRouteTable(a) != null))
        {
            new ApplicationRules(rules, application, applications).Add();
        }

        rules.Lines = rules._rules.OrderByDescending(r => r.Pattern.Length).ThenByDescending(r => r.IsAllowed).ThenBy(r => r.Pattern, StringComparer.Ordinal).ToArray();
        return rules;
    }

    /// <summary>Whether the lines let a crawler fetch an address (from the site's root, percent-encoded).</summary>
    internal bool Allow(string address) => Lines.FirstOrDefault(r => r.Takes(address))?.IsAllowed ?? true;

    /// <summary>The lines of one application. Patterns are lists of segments, <c>null</c> for a dynamic one.</summary>
    private sealed class ApplicationRules
    {
        /// <summary>The most combinations of texts tried for one route (see <see cref="Fill"/>).</summary>
        private const int MaximumExamples = 256;

        /// <summary>What may follow an address that is still the same page's.</summary>
        private static readonly string[] Endings = { string.Empty, "?q", "/", "/?q" };

        private readonly RobotsRules _site;
        private readonly FrontendApplication _application;
        private readonly FrontendRouteTable _table;
        private readonly string _root;
        private readonly HashSet<string> _taken;
        private readonly bool _isWhollySignedIn;
        private readonly FrontendRoute[] _routes;
        private readonly List<string[]> _signedIn = new();
        private readonly HashSet<RobotsRule> _rules = new();

        internal ApplicationRules(RobotsRules site, FrontendApplication application, FrontendApplicationSet applications)
        {
            _site = site;
            _application = application;
            _table = applications.GetRouteTable(application);
            _root = application.IsDefault ? string.Empty : "/" + application.BasePath;
            _taken = new HashSet<string>(application.IsDefault ? applications.Named.Select(a => a.BasePath) : Array.Empty<string>(), StringComparer.Ordinal);
            _isWhollySignedIn = _table.SignedInAreas.Any(a => a.Segments.Count == 0);
            _routes = _table.Routes.Where(r => !r.IsRedirect && !r.TakesEveryAddress && HasItsOwnFirstSegment(RobotsPattern.Of(r.Segments))).ToArray();
        }

        /// <summary>One address the route table was asked about, with the lines that would say exactly that.</summary>
        private sealed record Example(string Address, bool IsAllowed, string[] Lines, FrontendRoute Route);

        internal void Add()
        {
            FindSignedInAreas();
            RefuseDynamicPages();
            foreach (var area in _signedIn.Concat(_routes.Where(r => r.IsCatchAll && r.Robots == FrontendRobotsRule.DisallowPage).Select(r => RobotsPattern.Of(r.Segments)).Where(a => !StartsDynamic(a) && !IsSignedIn(a))))
            {
                if (!_signedIn.Any(a => a.Length < area.Length && RobotsPattern.Holds(a, area)))
                {
                    AddArea(area);
                }
            }

            var examples = Examples().DistinctBy(e => e.Address).ToList();
            var open = examples.Where(e => e.IsAllowed).ToList();
            var closed = examples.Where(e => !e.IsAllowed && !StartsDynamic(RobotsPattern.Of(e.Route.Segments))).ToList();
            closed.ForEach(e => Say(e));
            open.ForEach(e => Say(e));
            //What the lines that allow have opened too much, as far as that closes no public page.
            closed.ForEach(e => Say(e, open));
            open.ForEach(LeaveOpen);
            _site._rules.UnionWith(_rules);
        }

        /// <summary>The areas that get lines; for a whole signed-in application one for each first segment of its pages.</summary>
        private void FindSignedInAreas()
        {
            var routes = _routes.Where(r => _isWhollySignedIn && r.Robots != FrontendRobotsRule.AllowPage && r.Segments.Count > 0).Select(r => (r.Text, Pattern: RobotsPattern.Of(r.Segments).Take(1).ToArray()));
            var areas = (_isWhollySignedIn ? routes : _table.SignedInAreas.Select(a => (a.Text, Pattern: RobotsPattern.Of(a.Segments)))).Where(a => HasItsOwnFirstSegment(a.Pattern)).ToList();
            foreach (var (_, pattern) in areas.Where(a => !StartsDynamic(a.Pattern)))
            {
                if (!_signedIn.Any(a => a.SequenceEqual(pattern)))
                {
                    _signedIn.Add(pattern);
                }
            }

            var without = areas.Where(a => StartsDynamic(a.Pattern)).Select(a => $"'{a.Text}'").Distinct(StringComparer.Ordinal).ToList();
            if (without.Count > 0)
            {
                _site._notes.Add($"robots.txt has no line for {string.Join(", ", without)} of {ApplicationPlan.Describe(_application)}, which {(without.Count == 1 ? "needs" : "need")} a signed-in user: the address starts with a dynamic segment, so a line for it would keep crawlers from the files that public pages load as well. A crawler that comes there sees what a visitor who is not signed in sees.");
            }
        }

        private void RefuseDynamicPages()
        {
            if (_isWhollySignedIn)
            {
                return;
            }

            foreach (var route in _table.Routes.Where(r => r.Robots == FrontendRobotsRule.DisallowPage && r.Segments.Count > 0 && r.Segments[0].Kind != FrontendRouteSegmentKind.Fixed))
            {
                _site._problems.Add($"The route '{route.Text}'{(route.Name == null ? string.Empty : $" ({route.Name})")} of {ApplicationPlan.Describe(_application)} is marked #[sitemap(disallow)], but its address starts with a dynamic segment. "
                    + "A line for it in robots.txt would also keep crawlers from other pages and from the files that pages load, and they would read those pages empty. "
                    + "Give the route a fixed first segment ('/pages" + route.Text + "', for example), or mark it #[sitemap(leave_out)], which keeps it out of the sitemap and leaves robots.txt alone.");
            }
        }

        /// <summary>The lines for everything at an address and below it.</summary>
        private void AddArea(string[] pattern)
        {
            var text = _root + RobotsPattern.Write(pattern);
            foreach (var line in pattern[^1] == null ? new[] { text } : new[] { text + "$", text + "?", text + "/" })
            {
                _rules.Add(new RobotsRule(false, line));
            }
        }

        /// <summary>Adds the line that makes the lines right for an example, when they are not and one can.</summary>
        /// <param name="example">The example.</param>
        /// <param name="open">Examples the line must not close; <c>null</c> when that is looked at later.</param>
        private void Say(Example example, IReadOnlyList<Example> open = null)
        {
            var now = Deciding(example.Address);
            if ((now?.IsAllowed ?? true) == example.IsAllowed)
            {
                return;
            }

            foreach (var line in example.Lines.Select(l => new RobotsRule(example.IsAllowed, l)).Where(l => Precedes(l, now)))
            {
                //The public pages the line would close need lines of their own that count before it.
                var with = open?.Where(o => line.Takes(o.Address) && Precedes(line, Deciding(o.Address)))
                    .Select(o => o.Lines.Select(l => new RobotsRule(true, l)).FirstOrDefault(l => Precedes(l, line))).ToList() ?? new List<RobotsRule>();
                if (!with.Contains(null))
                {
                    _rules.Add(line);
                    _rules.UnionWith(with);
                    return;
                }
            }
        }

        /// <summary>Takes the lines away that still close a public page.</summary>
        private void LeaveOpen(Example example)
        {
            for (var line = Deciding(example.Address); line is { IsAllowed: false }; line = Deciding(example.Address))
            {
                _rules.Remove(line);
                _site._notes.Add($"robots.txt goes without the line '{line}' that the markings of {ApplicationPlan.Describe(_application)} ask for: it would also keep crawlers from the public page '{example.Route.Text}', because the dynamic segments of the routes there overlap.");
            }
        }

        /// <summary>The line that counts for an address, or <c>null</c> when none takes it.</summary>
        private RobotsRule Deciding(string address)
            => _rules.Where(r => r.Takes(address)).Aggregate((RobotsRule)null, (best, r) => best == null || Precedes(r, best) ? r : best);

        /// <summary>Whether a line counts before another one that takes the same address.</summary>
        private static bool Precedes(RobotsRule rule, RobotsRule other)
            => other == null || rule.Pattern.Length > other.Pattern.Length || (rule.Pattern.Length == other.Pattern.Length && rule.IsAllowed && !other.IsAllowed);

        /// <summary>Whether crawlers may fetch the addresses of a pattern, as the markings say it.</summary>
        private bool IsAllowed(string[] pattern)
        {
            var rule = _table.Match(RobotsPattern.Example(pattern))?.Route.Robots ?? FrontendRobotsRule.None;
            return rule == FrontendRobotsRule.AllowPage || (rule != FrontendRobotsRule.DisallowPage && !IsSignedIn(pattern));
        }

        private bool IsSignedIn(string[] pattern) => (_isWhollySignedIn && pattern.Length == 0) || _signedIn.Any(a => RobotsPattern.Holds(a, pattern));

        /// <summary>
        /// Addresses of every route that a line can take: those whose first segment is one the
        /// lines start with. In the place of a dynamic segment stand any text, and every fixed text
        /// the routes with that first segment have, since that is where they overlap.
        /// </summary>
        private IEnumerable<Example> Examples()
        {
            var firsts = _signedIn.Select(a => a[0]).Concat(_routes.Where(r => r.Robots == FrontendRobotsRule.DisallowPage && r.Segments.Count > 0).Select(r => RobotsPattern.Of(r.Segments)).Select(p => p.Length == 0 ? null : p[0]))
                .Where(f => f != null).Distinct(StringComparer.Ordinal).ToArray();
            var longest = _routes.Select(r => r.Segments.Count).DefaultIfEmpty(0).Max();
            foreach (var route in _routes)
            {
                var pattern = RobotsPattern.Of(route.Segments);
                foreach (var first in pattern.Length == 0 ? new string[] { null } : pattern[0] == null ? firsts : firsts.Where(f => f == pattern[0]))
                {
                    var texts = _routes.Select(r => RobotsPattern.Of(r.Segments)).Where(p => p.Length > 1 && (p[0] == null || p[0] == first)).SelectMany(p => p.Skip(1)).Append(null).Distinct(StringComparer.Ordinal).ToArray();
                    foreach (var length in route.IsCatchAll ? Enumerable.Range(pattern.Length, Math.Max(2, longest + 2 - pattern.Length)) : new[] { pattern.Length })
                    {
                        var dynamic = pattern.Concat(new string[length - pattern.Length]).ToArray();
                        if (length > 0)
                        {
                            dynamic[0] = first;
                        }

                        foreach (var example in Fill(dynamic, texts).SelectMany(e => ExamplesOf(e, route)))
                        {
                            yield return example;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// A pattern with texts in the place of its dynamic segments: every combination, or, when
        /// these are too many, one text at a time and the texts of one other route at a time.
        /// </summary>
        private IEnumerable<string[]> Fill(string[] pattern, string[] texts)
        {
            var places = Enumerable.Range(0, pattern.Length).Where(i => pattern[i] == null).ToArray();
            if (Math.Pow(texts.Length, places.Length) > MaximumExamples)
            {
                return places.SelectMany(p => texts.Select(t => With(pattern, p, t))).Append(pattern)
                    .Concat(_routes.Select(r => RobotsPattern.Of(r.Segments)).Where(o => o.Length <= pattern.Length && o.Select((text, i) => pattern[i] == null || text == null || pattern[i] == text).All(fits => fits))
                        .Select(o => pattern.Select((text, i) => text ?? (i < o.Length ? o[i] : null)).ToArray()));
            }

            return places.Aggregate((IEnumerable<string[]>)new[] { pattern }, (all, p) => all.SelectMany(a => texts.Select(t => With(a, p, t))));
        }

        private static string[] With(string[] pattern, int place, string text)
        {
            var copy = (string[])pattern.Clone();
            copy[place] = text;
            return copy;
        }

        private IEnumerable<Example> ExamplesOf(string[] pattern, FrontendRoute route)
        {
            var isAllowed = IsAllowed(pattern);
            var (address, line) = (_root + (pattern.Length == 0 ? string.Empty : RobotsPattern.Example(pattern)), _root + RobotsPattern.Write(pattern));
            foreach (var ending in address.Length == 0 ? Endings.Skip(2) : Endings)
            {
                var end = ending.Length == 0 ? "$" : ending == "/" ? "/$" : ending.TrimEnd('q');
                var isShort = !ending.StartsWith('/');
                yield return new Example(
                    address + ending,
                    isAllowed,
                    //A star at the end takes a query as well. A star before the slash makes the line one longer, so that it counts before "/*".
                    pattern.Length > 0 && pattern[^1] == null && isShort ? new[] { line } : isShort || pattern.Length == 0 ? new[] { line + end } : new[] { line + end, line + "*" + end },
                    route);
            }
        }

        /// <summary>Whether the application's pages can be there: not below <c>/api</c> or <c>/assets</c>, nor below a named application's name.</summary>
        private bool HasItsOwnFirstSegment(string[] pattern)
            => pattern.Length == 0 || pattern[0] == null
                || (!_taken.Contains(pattern[0]) && !string.Equals(pattern[0], "api", StringComparison.OrdinalIgnoreCase) && !string.Equals(pattern[0], "assets", StringComparison.OrdinalIgnoreCase));

        private static bool StartsDynamic(string[] pattern) => pattern.Length > 0 && pattern[0] == null;
    }
}
