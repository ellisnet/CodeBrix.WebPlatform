using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodeBrix.RustTools.Projects;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// Finds, in cargo's resolution of a frontend, every SECOND COPY of a provided crate - a package
/// under the name of a crate the platform or a registered crate bundle provides, in a version
/// none of them provides - and sorts them: a second copy a frontend build can compile
/// (<see cref="CrateReach"/>: for the browser, or for the build machine through a build script
/// or a proc macro) is a CONFLICT and is explained - the developer's crate, the crates in
/// between, the crate in conflict, the version asked for, the versions provided and by whom, and
/// what to do; one only other platforms reach is no conflict (it is vendored, never compiled).
/// Which packages there are is taken from the resolution's LOCK FILE, the set <c>cargo vendor</c>
/// writes; cargo's metadata (every feature on) gives the graph and the requirements. Packages
/// are told apart by name and version, never by where their files are.
/// </summary>
internal static class CrateConflicts
{
    /// <summary>
    /// The second copies of provided crates in a resolution: the conflicts and the ones only
    /// other platforms reach.
    /// </summary>
    /// <param name="lockFile">The lock file the resolution wrote (every platform, every feature).</param>
    /// <param name="metadata">cargo's metadata of the same resolution (every feature on).</param>
    /// <param name="provided">The provided crates: name to versions.</param>
    /// <param name="reach">What a frontend build can compile.</param>
    internal static (IReadOnlyList<SecondCopy> Conflicts, IReadOnlyList<SecondCopy> OtherPlatformsOnly) Find(CargoLockFile lockFile, CargoMetadata metadata, IReadOnlyDictionary<string, HashSet<string>> provided, CrateReach reach)
    {
        var conflicts = new List<SecondCopy>();
        var others = new List<SecondCopy>();
        foreach (var locked in lockFile.Packages
            .Where(p => p.Source != null && provided.TryGetValue(p.Name, out var versions) && !versions.Contains(p.Version))
            .OrderBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Version, StringComparer.Ordinal))
        {
            var package = metadata.Packages.FirstOrDefault(p => p.Name == locked.Name && p.Version == locked.Version && p.Source != null);
            var copy = new SecondCopy(locked.Name, locked.Version, package);
            if (package == null || reach.Reaches(package.Id))
            {
                conflicts.Add(copy);
            }
            else
            {
                others.Add(copy);
            }
        }

        return (conflicts, others);
    }

    /// <summary>
    /// The conflicts explained, one line each.
    /// </summary>
    /// <param name="metadata">cargo's resolution of the frontend (every feature on).</param>
    /// <param name="conflicts">From <see cref="Find"/>.</param>
    /// <param name="provided">The provided crates: name to versions.</param>
    /// <param name="providerOf">Who provides a crate ("name version" to a description); a crate
    /// not listed is the platform's.</param>
    /// <param name="dependents">For each package, the packages that depend on it over an edge a
    /// frontend build uses (<see cref="CrateReach.Dependents"/>).</param>
    internal static IReadOnlyList<string> Explain(CargoMetadata metadata, IReadOnlyList<SecondCopy> conflicts, IReadOnlyDictionary<string, HashSet<string>> provided, IReadOnlyDictionary<string, string> providerOf, IReadOnlyDictionary<string, List<string>> dependents)
    {
        var roots = (metadata.ResolveRoot != null ? new[] { metadata.ResolveRoot } : metadata.WorkspaceMembers).ToList();
        var explanations = new List<string>();
        foreach (var conflict in conflicts)
        {
            var ours = CargoRequirement.Sort(provided[conflict.Name]);
            var providers = ours.Select(v => providerOf.TryGetValue(conflict.Name + " " + v, out var who) ? who : "the platform").Distinct(StringComparer.Ordinal).ToList();
            var providedText = $"{string.Join(" and ", providers)} provide{(providers.Count == 1 ? "s" : string.Empty)} {conflict.Name} {string.Join(" and ", ours)}";
            var sameLine = ours.Any(v => SameCompatibleLine(v, conflict.Version));
            var effect = sameLine
                ? $"cargo would take {conflict.Name} {conflict.Version} from crates.io in place of it"
                : $"cargo would fetch {conflict.Name} {conflict.Version} from crates.io as a second copy";
            var users = conflict.Package != null && dependents.TryGetValue(conflict.Package.Id, out var found) ? found.Distinct(StringComparer.Ordinal).ToList() : new List<string>();
            var causes = users
                .Select(id => (Id: id, Requirements: Requirements(metadata.GetPackage(id), conflict.Name)))
                .Where(u => u.Requirements.Any(r => !ours.Any(v => CargoRequirement.Matches(r, v))))
                .ToList();
            if (causes.Count == 0)
            {
                causes = users
                    .Where(id => !IsProvided(metadata.GetPackage(id), provided))
                    .Select(id => (Id: id, Requirements: Requirements(metadata.GetPackage(id), conflict.Name)))
                    .ToList();
            }

            if (causes.Count == 0)
            {
                explanations.Add($"{conflict.Name} {conflict.Version} would come from crates.io, but {providedText}; {effect}.");
                continue;
            }

            foreach (var (id, requirements) in causes)
            {
                var asked = string.Join(" and ", requirements.Select(r => $"{conflict.Name} {Shown(r)}"));
                var chain = Chain(roots, dependents, id);
                explanations.Add($"{Who(metadata, chain)} {asked}, but {providedText}; {effect}.");
            }
        }

        return explanations;
    }

    /// <summary>
    /// What is said of the second copies only other platforms reach (they are vendored so that
    /// the offline build resolves, and never compiled into the frontend).
    /// </summary>
    /// <param name="others">From <see cref="Find"/>.</param>
    /// <param name="hostTriple">The build machine's target name.</param>
    internal static string DescribeOtherPlatformsOnly(IReadOnlyList<SecondCopy> others, string hostTriple)
        => $"{string.Join(", ", others.Select(o => o.Name + " " + o.Version))} also come{(others.Count == 1 ? "s" : string.Empty)} with the frontend's crates, beside the provided version{(others.Count == 1 ? string.Empty : "s")}, but only for other platforms (neither for {CargoTargetPlatform.WebAssemblyTriple} nor for a build script or proc macro on this machine, {hostTriple}): put into the vendor folder so that the offline build resolves, never compiled into the frontend. On a build machine of another kind the answer can differ; it is worked out again there.";

    /// <summary>The whole refusal: what was found, one line each, and what the developer can do.</summary>
    /// <param name="frontendDirectory">The frontend's folder.</param>
    /// <param name="explanations">From <see cref="Explain"/>.</param>
    internal static string Message(string frontendDirectory, IReadOnlyList<string> explanations)
    {
        var text = new StringBuilder();
        text.Append($"The frontend '{frontendDirectory}' asks, through its own crates, for versions of crates that the platform or a registered crate bundle provides in other versions (CrateMode.ApplicationAddsCrates), and a frontend build would compile them - for the browser, or on this machine for a build script or a proc macro. The platform's crates and the bundles' are used as they are, never replaced or duplicated from crates.io, so this combination is refused:");
        foreach (var explanation in explanations)
        {
            text.Append(Environment.NewLine).Append("  - ").Append(explanation);
        }

        text.Append(Environment.NewLine).Append("What to do: for a crate the frontend names itself, ask for a version the provided one satisfies (\"1\" rather than \"=1.0.140\"); for a crate that comes with one of the frontend's crates, use a release of that crate whose requirement the provided version satisfies (often a newer one), or another crate; or use releases of the platform and of the packages that bring crate bundles that carry the version needed. Nothing was fetched.");
        return text.ToString();
    }

    private static IReadOnlyList<string> Requirements(CargoMetadataPackage package, string name)
        => package == null
            ? Array.Empty<string>()
            : package.Dependencies.Where(d => d.Name == name).Select(d => d.Requirement ?? "*").Distinct(StringComparer.Ordinal).ToList();

    private static string Shown(string requirement) => requirement == "*" ? "(any version)" : requirement;

    private static bool IsProvided(CargoMetadataPackage package, IReadOnlyDictionary<string, HashSet<string>> provided)
        => package != null && provided.TryGetValue(package.Name, out var versions) && versions.Contains(package.Version);

    private static string Who(CargoMetadata metadata, IReadOnlyList<string> chain)
    {
        string Name(string id)
        {
            var package = metadata.GetPackage(id);
            return package == null ? id : $"{package.Name} {package.Version}";
        }

        if (chain.Count == 1)
        {
            var isFrontend = string.Equals(chain[0], metadata.ResolveRoot, StringComparison.Ordinal);
            return isFrontend ? "the frontend's own Cargo.toml asks for" : $"the Cargo.toml of {Name(chain[0])} asks for";
        }

        var developers = Name(chain[1]);
        if (chain.Count == 2)
        {
            return $"{developers}, which the frontend names in its Cargo.toml, asks for";
        }

        var between = string.Join(", which depends on ", chain.Skip(2).Select(Name));
        return $"{developers}, which the frontend names in its Cargo.toml, depends on {between}, which asks for";
    }

    private static IReadOnlyList<string> Chain(IReadOnlyList<string> roots, IReadOnlyDictionary<string, List<string>> dependents, string target)
    {
        // Walk up from the crate that asks to the nearest workspace member, shortest way first.
        var previous = new Dictionary<string, string>(StringComparer.Ordinal) { [target] = null };
        var queue = new Queue<string>();
        queue.Enqueue(target);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (roots.Contains(id, StringComparer.Ordinal))
            {
                var chain = new List<string>();
                for (var step = id; step != null; step = previous.TryGetValue(step, out var next) ? next : null)
                {
                    chain.Add(step);
                }

                return chain;
            }

            if (dependents.TryGetValue(id, out var users))
            {
                foreach (var user in users.OrderBy(u => u, StringComparer.Ordinal))
                {
                    if (!previous.ContainsKey(user))
                    {
                        previous[user] = id;
                        queue.Enqueue(user);
                    }
                }
            }
        }

        return new[] { target };
    }

    private static bool SameCompatibleLine(string a, string b)
    {
        var x = a.Split('.', '-', '+');
        var y = b.Split('.', '-', '+');
        if (x.Length < 3 || y.Length < 3 || x[0] != y[0])
        {
            return false;
        }

        return x[0] != "0" || (x[1] == y[1] && (x[1] != "0" || x[2] == y[2]));
    }
}
