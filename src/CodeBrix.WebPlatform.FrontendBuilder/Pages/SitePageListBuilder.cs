using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Pages;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>
/// Makes the list of the site's pages (<see cref="SitePageList"/>) from the applications' route
/// tables and the addresses the backend returned, and says what became of every address that is
/// not in it. Which route an address leads to, and what may be done with the page, is worked out
/// by Core (<see cref="FrontendApplicationSet.Match(string)"/>) and only read here. Nothing in it
/// stops a build: one odd address among many thousands is reported and left out.
/// </summary>
internal sealed class SitePageListBuilder
{
    private const int MaximumRoutesInALine = 5;

    private readonly FrontendApplicationSet _applications;
    private readonly IReadOnlyList<ApplicationPlan> _plans;
    private readonly SiteFeatures _features;
    private readonly Action<string> _say;

    private readonly Dictionary<string, List<FrontendPage>> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _fixedPages = new(StringComparer.Ordinal);
    private readonly HashSet<FrontendRoute> _routesWithPages = new();
    private readonly AddressExamples _unused = new();
    private readonly AddressExamples _notPreRendered = new();
    private readonly AddressExamples _unusedRoutes = new();
    private readonly Dictionary<string, int> _dropped = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _switchedOff = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _unknown = new(StringComparer.Ordinal);

    /// <summary>Creates the builder for one build.</summary>
    /// <param name="applications">The applications with the route tables that are known.</param>
    /// <param name="plans">Every registered application.</param>
    /// <param name="features">What the build does.</param>
    /// <param name="say">Where the report goes, line by line.</param>
    internal SitePageListBuilder(FrontendApplicationSet applications, IReadOnlyList<ApplicationPlan> plans, SiteFeatures features, Action<string> say)
    {
        _applications = applications;
        _plans = plans;
        _features = features;
        _say = say;
    }

    /// <summary>Makes the list and writes the report.</summary>
    /// <param name="classes">The backend's classes that were asked, for the messages.</param>
    /// <param name="passedOver">Those that could not be, each with the reason.</param>
    /// <param name="returned">The pages they returned; read once, one by one.</param>
    internal SitePageList Build(IReadOnlyList<string> classes, IReadOnlyList<string> passedOver, IEnumerable<ReturnedPage> returned)
    {
        foreach (var plan in _plans.Where(p => TakesPart(p) && Table(p) != null))
        {
            AddFixedPages(plan);
        }

        var count = AddReturned(returned);
        Report(classes, passedOver, count);
        return new SitePageList(_pages.ToDictionary(p => p.Key, p => (IReadOnlyList<FrontendPage>)p.Value, StringComparer.Ordinal));
    }

    private bool TakesPart(ApplicationPlan plan) => _features.HasSitemap(plan) || _features.HasPreRender(plan);

    private FrontendRouteTable Table(ApplicationPlan plan) => _applications.GetRouteTable(plan.Application);

    private void AddFixedPages(ApplicationPlan plan)
    {
        var pages = new List<FrontendPage>();
        _pages.Add(plan.Application.Name, pages);
        foreach (var route in Table(plan).Routes.Where(r => !r.IsDynamic && !r.IsRedirect))
        {
            var address = SitePageAddress.OfRoute(route, out var problem);
            address = plan.Application.IsDefault ? address : "/" + plan.Application.BasePath + (address == "/" ? string.Empty : address);
            var match = _applications.Match(address);
            var isOwn = match != null && match.Application.Equals(plan.Application);
            if (isOwn && match.Route?.Route != route)
            {
                //The router shows another route at this address: an earlier one takes it.
                continue;
            }

            var isListed = (isOwn ? match.Route.IsListed : route.IsListed) && _features.HasSitemap(plan);
            var isPreRendered = (isOwn ? match.Route.IsPreRendered : route.IsPreRendered) && _features.HasPreRender(plan);
            if (!isListed && !isPreRendered)
            {
                continue;
            }

            problem ??= isOwn ? null : match == null ? "nothing below /api or /assets is an application's page" : $"the addresses there belong to {PlanOf(match.Application).Subject}";
            if (problem != null)
            {
                _unusedRoutes.Add(problem, address);
                continue;
            }

            isPreRendered = isPreRendered && CanBePreRendered(address, match.AddressInApplication);
            if (isListed || isPreRendered)
            {
                _fixedPages.Add(address, pages.Count);
                pages.Add(new FrontendPage(plan.Application, address, isListed, isPreRendered, null));
            }
        }
    }

    private int AddReturned(IEnumerable<ReturnedPage> returned)
    {
        var count = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in returned)
        {
            count++;
            var problem = page.Address == null ? "the page in the list is null" : null;
            var address = problem == null ? SitePageAddress.Normalize(page.Address, out problem) : null;
            if (problem == null && !seen.Add(address))
            {
                problem = "the same page is in the list before (addresses that differ only in a query, a slash at the end or their percent-encoding are the same page)";
            }

            problem ??= Add(address, page.LastChanged);
            if (problem != null)
            {
                _unused.Add(problem, page.Address);
            }
        }

        return count;
    }

    /// <summary>Puts one page where it belongs.</summary>
    /// <returns>Why the address is no page's, as a clause, or <c>null</c>.</returns>
    private string Add(string address, DateTimeOffset? lastChanged)
    {
        var match = _applications.Match(address);
        if (match == null)
        {
            return IsBelowTheBackendsOwn(address)
                ? "nothing below /api or /assets is an application's page"
                : "no application is served there (there is none at the site's root)";
        }

        var plan = PlanOf(match.Application);
        if (!TakesPart(plan) || match.RouteTable == null)
        {
            Count(TakesPart(plan) ? _unknown : _switchedOff, plan.Subject);
            return null;
        }

        var route = match.Route?.Route;
        if (route == null || route.TakesEveryAddress)
        {
            return $"{plan.Subject} has no page there{(route == null ? string.Empty : $" (only its route '{route.Text}' takes the address, as it takes every other)")}";
        }

        if (route.IsRedirect)
        {
            return "it is the address of a redirect; the page has the address the redirect leads to";
        }

        var isListed = match.Route.IsListed && _features.HasSitemap(plan);
        var isPreRendered = match.Route.IsPreRendered && _features.HasPreRender(plan);
        if (!isListed && !isPreRendered)
        {
            Count(_dropped, $"of '{route.Text}'{Of(plan)}, {DroppedBecause(match.Route)}");
            return null;
        }

        if (!route.IsDynamic)
        {
            if (lastChanged != null && _fixedPages.TryGetValue(address, out var index))
            {
                var pages = _pages[plan.Application.Name];
                pages[index] = pages[index].WithLastChanged(lastChanged);
            }

            return null;
        }

        _routesWithPages.Add(route);
        isPreRendered = isPreRendered && CanBePreRendered(address, match.AddressInApplication);
        if (isListed || isPreRendered)
        {
            _pages[plan.Application.Name].Add(new FrontendPage(plan.Application, address, isListed, isPreRendered, lastChanged));
        }

        return null;
    }

    private bool CanBePreRendered(string address, string addressInApplication)
    {
        if (PreRenderedPages.DescribeAddressProblem(addressInApplication) == null)
        {
            return true;
        }

        //Every other reason it knows has kept the address out of the list already.
        _notPreRendered.Add("the backend cannot tell the address from another one (a name in it holds a slash, or a percent sign with two hexadecimal digits)", address);
        return false;
    }

    private static string DroppedBecause(FrontendRouteMatch match)
        => match.Route.IsCatchAll ? "a catch-all route"
            : match.Route.Declaration.Marking == FrontendRouteMarking.LeaveOut ? "marked leave_out"
            : match.Route.Declaration.Marking == FrontendRouteMarking.Disallow ? "marked disallow"
            : match.IsInSignedInArea ? "in a signed-in area"
            : "not to be prerendered";

    private static bool IsBelowTheBackendsOwn(string address)
        => new[] { "/api", "/assets" }.Any(p => address.StartsWith(p, StringComparison.OrdinalIgnoreCase) && (address.Length == p.Length || address[p.Length] == '/'));

    private ApplicationPlan PlanOf(FrontendApplication application) => _plans.First(p => p.Application.Equals(application));

    private static string Of(ApplicationPlan plan) => plan.IsOneOfSeveral ? " of " + plan.Subject : string.Empty;

    private static void Count(Dictionary<string, int> counts, string what) => counts[what] = counts.GetValueOrDefault(what) + 1;

    private void Report(IReadOnlyList<string> classes, IReadOnlyList<string> passedOver, int count)
    {
        _say(classes.Count == 0
            ? "The site's pages:"
            : $"The site's pages, with {Number(count, "address", "addresses")} from {string.Join(" and ", classes)}:");
        foreach (var plan in _plans.Where(TakesPart))
        {
            _say($"  {plan.Subject}: " + (!_pages.TryGetValue(plan.Application.Name, out var pages)
                ? "not known, because its routes are not known to this build."
                : string.Join(", ", new[]
                {
                    _features.HasSitemap(plan) ? $"{pages.Count(p => p.IsListed)} for the sitemap" : null,
                    _features.HasPreRender(plan) ? $"{pages.Count(p => p.IsPreRendered)} to prerender" : null,
                }.Where(t => t != null)) + "."));
        }

        if (_dropped.Count > 0)
        {
            _say($"  {Number(_dropped.Values.Sum(), "address was", "addresses were")} dropped: {Join(_dropped, "{0} {1}")}.");
        }

        if (_switchedOff.Count > 0)
        {
            _say($"  {Number(_switchedOff.Values.Sum(), "address is", "addresses are")} not used, because Sitemap and PreRender are off there: {Join(_switchedOff, "{0} of {1}")}.");
        }

        if (_unknown.Count > 0)
        {
            _say($"  {Number(_unknown.Values.Sum(), "address is", "addresses are")} not used, because the routes there are not known to this build: {Join(_unknown, "{0} of {1}")}.");
        }

        Warn(_unused, $"Warning: {Number(_unused.Count, "address", "addresses")} the backend returned {(_unused.Count == 1 ? "is" : "are")} left out. Correct {(_unused.Count == 1 ? "it" : "them")} in ListPages, or do not return {(_unused.Count == 1 ? "it" : "them")}:");
        Warn(_unusedRoutes, $"Warning: {Number(_unusedRoutes.Count, "page", "pages")} of routes without a dynamic segment {(_unusedRoutes.Count == 1 ? "is" : "are")} left out, because a visitor who opens the address does not get the page. Give the route another address, or mark it #[sitemap(leave_out)] and #[pre_render(off)]:");
        Warn(_notPreRendered, $"Warning: {Number(_notPreRendered.Count, "page", "pages")} cannot be prerendered and {(_notPreRendered.Count == 1 ? "is" : "are")} served as without prerendering:");
        ReportRoutesWithoutPages(classes, passedOver);
    }

    private void Warn(AddressExamples addresses, string heading)
    {
        if (addresses.Count == 0)
        {
            return;
        }

        _say(heading);
        foreach (var line in addresses.Lines())
        {
            _say("  " + line);
        }
    }

    /// <summary>Names the routes with a dynamic segment of which not one page is known, and says what to add.</summary>
    private void ReportRoutesWithoutPages(IReadOnlyList<string> classes, IReadOnlyList<string> passedOver)
    {
        var lines = new List<string>();
        var (anyListed, anyPreRendered) = (false, false);
        foreach (var plan in _plans.Where(p => _pages.ContainsKey(p.Application.Name)))
        {
            var routes = Table(plan).Routes;
            for (var i = 0; i < routes.Count; i++)
            {
                var route = routes[i];
                var isListed = route.IsListed && _features.HasSitemap(plan);
                var isPreRendered = route.IsPreRendered && _features.HasPreRender(plan);
                if (!route.IsDynamic || (!isListed && !isPreRendered) || _routesWithPages.Contains(route) || routes.Take(i).Any(r => HasTheSameAddresses(r, route)))
                {
                    continue;
                }

                anyListed |= isListed;
                anyPreRendered |= isPreRendered;
                lines.Add($"  '{route.Text}'{(route.Name == null ? string.Empty : $" ({route.Name})")}{Of(plan)}");
            }
        }

        if (lines.Count == 0)
        {
            return;
        }

        _say($"Warning: no page is known of {(lines.Count == 1 ? "this route" : "these routes")} with a dynamic segment, so none is {(anyListed && anyPreRendered ? "in the sitemap or prerendered" : anyListed ? "in the sitemap" : "prerendered")}:");
        lines.ForEach(_say);
        _say(classes.Count > 0
            ? $"  {string.Join(" and ", classes)} returned no address that leads there. Let ListPages return the addresses of the pages."
            : "  The backend has no class that says which pages there are. Add one beside the data, with a public constructor without parameters: public sealed class SitePages : ISitePages { public IEnumerable<SitePage> ListPages() => ...; } (CodeBrix.WebPlatform.Core.Pages); it returns the addresses of the pages, and the build finds it."
                + (passedOver.Count == 0 ? string.Empty : $" ({string.Join("; ", passedOver)}.)"));
        _say("  To leave the pages of such a route out on purpose, mark the route "
            + string.Join(" and ", new[] { anyListed ? "#[sitemap(leave_out)]" : null, anyPreRendered ? "#[pre_render(off)]" : null }.Where(m => m != null)) + ".");
    }

    /// <summary>Whether two routes differ at most in the names of their dynamic segments; the router then only ever shows the first.</summary>
    private static bool HasTheSameAddresses(FrontendRoute first, FrontendRoute second)
        => first.Segments.Count == second.Segments.Count
            && first.Segments.Zip(second.Segments).All(p => p.First.Kind == p.Second.Kind && (p.First.Kind != FrontendRouteSegmentKind.Fixed || p.First.Text == p.Second.Text));

    private static string Number(int count, string one, string several) => $"{count} {(count == 1 ? one : several)}";

    private static string Join(Dictionary<string, int> counts, string format)
    {
        var parts = counts.OrderByDescending(c => c.Value).Take(MaximumRoutesInALine).Select(c => string.Format(CultureInfo.InvariantCulture, format, c.Value, c.Key)).ToList();
        var rest = counts.OrderByDescending(c => c.Value).Skip(MaximumRoutesInALine).ToList();
        return string.Join("; ", parts) + (rest.Count == 0 ? string.Empty : $"; and {rest.Sum(c => c.Value)} of {rest.Count} more");
    }
}
