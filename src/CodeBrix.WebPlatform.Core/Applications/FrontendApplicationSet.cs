using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Routes;

namespace CodeBrix.WebPlatform.Core.Applications;

/// <summary>
/// The frontend applications of one platform application, in the order they were given: at
/// least one, no name twice, and at most one default application (the one at the site root).
/// The frontend build is told about them and builds them; the backend serves them. The set also
/// holds the route table of each application for which one is recorded
/// (<see cref="GetRouteTable(FrontendApplication)"/>).
/// </summary>
public sealed class FrontendApplicationSet : IReadOnlyList<FrontendApplication>
{
    private readonly FrontendApplication[] _applications;
    private readonly Dictionary<string, FrontendRouteTable> _routeTables = new(StringComparer.Ordinal);

    /// <summary>Creates the set.</summary>
    /// <param name="applications">The applications, first one first.</param>
    /// <exception cref="ArgumentNullException"><paramref name="applications"/> or one of them is null.</exception>
    /// <exception cref="ArgumentException">There is none, a name is there twice, or more than
    /// one is the default application; the message says which.</exception>
    public FrontendApplicationSet(IEnumerable<FrontendApplication> applications)
    {
        ArgumentNullException.ThrowIfNull(applications);
        _applications = applications.ToArray();
        if (_applications.Length == 0)
        {
            throw new ArgumentException("A platform application has at least one frontend application.", nameof(applications));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var application in _applications)
        {
            if (application == null)
            {
                throw new ArgumentNullException(nameof(applications), "A frontend application in the list is null.");
            }

            if (!seen.Add(application.Name))
            {
                throw new ArgumentException(
                    application.IsDefault
                        ? $"More than one frontend application has no name. Only one can be the default application ('{FrontendApplication.DefaultName}', at the site root); give the others names."
                        : $"The application name '{application.Name}' is used more than once.",
                    nameof(applications));
            }
        }
    }

    /// <summary>Creates the set with route tables of its applications.</summary>
    /// <param name="applications">The applications, first one first.</param>
    /// <param name="routeTables">Route tables by application name
    /// (<see cref="FrontendApplication.Name"/>); an application without one is simply not in it.
    /// <c>null</c> for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="applications"/> or one of them is null.</exception>
    /// <exception cref="ArgumentException">The set would not be valid, or a route table is null
    /// or for an application that is not in the set.</exception>
    public FrontendApplicationSet(IEnumerable<FrontendApplication> applications, IReadOnlyDictionary<string, FrontendRouteTable> routeTables)
        : this(applications)
    {
        foreach (var pair in routeTables ?? new Dictionary<string, FrontendRouteTable>())
        {
            if (pair.Value == null || Array.Find(_applications, a => string.Equals(a.Name, pair.Key, StringComparison.Ordinal)) == null)
            {
                throw new ArgumentException(
                    pair.Value == null ? $"The route table of the application '{pair.Key}' is null." : $"There is a route table for the application '{pair.Key}', which is not in the set.",
                    nameof(routeTables));
            }

            _routeTables.Add(pair.Key, pair.Value);
        }
    }

    /// <summary>The set of a platform application with one frontend application, the default one.</summary>
    public static FrontendApplicationSet SingleDefault { get; } = new FrontendApplicationSet(new[] { FrontendApplication.Default });

    /// <summary>The number of applications.</summary>
    public int Count => _applications.Length;

    /// <summary>The default application (the one at the site root), or null when every application has a name.</summary>
    public FrontendApplication Default => _applications.FirstOrDefault(a => a.IsDefault);

    /// <summary>The applications that are served below their names, in order.</summary>
    public IReadOnlyList<FrontendApplication> Named => _applications.Where(a => !a.IsDefault).ToArray();

    /// <summary>The application at a position.</summary>
    /// <param name="index">The position, from zero.</param>
    public FrontendApplication this[int index] => _applications[index];

    /// <summary>Creates the set from the names a build program gave: null or empty for the default application.</summary>
    /// <param name="names">The names, first application first.</param>
    /// <returns>The set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="names"/> is null.</exception>
    /// <exception cref="ArgumentException">A name breaks a rule, or the set would not be valid.</exception>
    public static FrontendApplicationSet FromNames(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return new FrontendApplicationSet(names.Select(FrontendApplication.FromName));
    }

    /// <summary>Finds an application by name.</summary>
    /// <param name="name">The name; null or empty means the default application.</param>
    /// <returns>The application, or null when the set has none of that name.</returns>
    public FrontendApplication Find(string name)
    {
        var wanted = string.IsNullOrEmpty(name) ? FrontendApplication.DefaultName : name;
        return _applications.FirstOrDefault(a => string.Equals(a.Name, wanted, StringComparison.Ordinal));
    }

    /// <summary>The route table recorded for an application.</summary>
    /// <param name="application">The application.</param>
    /// <returns>The table, or <c>null</c> when none is recorded: no feature that needs it was on
    /// for the application in the last release build, the application has not been built in Release
    /// since one is on, or the last build was a debug build.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is null.</exception>
    public FrontendRouteTable GetRouteTable(FrontendApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);
        return _routeTables.GetValueOrDefault(application.Name);
    }

    /// <summary>
    /// Finds the application an address of the site belongs to, and the route it leads to there:
    /// a named application's at its name and below it, otherwise the default application's.
    /// </summary>
    /// <param name="address">The address as a browser sends it (percent-encoded), from the site
    /// root: it starts with <c>/</c>. A query and a hash are not looked at.</param>
    /// <returns>The match; <c>null</c> when the address is no application's: it does not start
    /// with <c>/</c>, it is below <c>/api</c> or <c>/assets</c>, or it is below no named
    /// application's name and there is no default application.</returns>
    public FrontendAddressMatch Match(string address)
    {
        var segments = FrontendRouteText.SplitAddress(address);
        if (segments == null)
        {
            return null;
        }

        var first = segments.Count == 0 ? string.Empty : segments[0];
        var named = Array.Find(_applications, a => !a.IsDefault && string.Equals(a.BasePath, first, StringComparison.Ordinal));
        if (named != null)
        {
            var end = address.AsSpan(1).IndexOfAny('/', '?', '#');
            var rest = end < 0 ? string.Empty : address.Substring(end + 1);
            return new FrontendAddressMatch(named, rest.StartsWith('/') ? rest : "/" + rest, GetRouteTable(named));
        }

        return Default == null || FrontendApplication.IsPlatformSegment(first) ? null : new FrontendAddressMatch(Default, address, GetRouteTable(Default));
    }

    /// <inheritdoc />
    public IEnumerator<FrontendApplication> GetEnumerator() => ((IEnumerable<FrontendApplication>)_applications).GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => _applications.GetEnumerator();
}
