using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.RustTools.Projects;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// Which packages of a resolution a frontend build can COMPILE: walked from the frontend's
/// package over the edges that apply - its crates for the browser's target
/// (<see cref="CargoTargetPlatform.WebAssemblyTriple"/>), and build scripts, their
/// dependencies and proc macros for the build machine. cargo's resolution (and so its lock file
/// and <c>cargo vendor</c>) covers EVERY platform; a crate reached only through
/// <c>[target.'cfg(windows)'.dependencies]</c> of a crate compiled for the browser, for one,
/// is resolved and vendored but never compiled. The rules are cargo's: a normal or dev
/// dependency applies when its condition holds for the platform its dependent is compiled for,
/// and is compiled for that platform (for the build machine when it is a proc macro); a build
/// dependency applies when its condition holds for the BUILD MACHINE, and is compiled for it.
/// A condition that cannot be judged counts as one that holds.
/// </summary>
internal sealed class CrateReach
{
    private readonly HashSet<string> _reached = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _dependents = new(StringComparer.Ordinal);

    private CrateReach()
    {
    }

    /// <summary>For each package reached, the packages that reach it over an edge that applies.</summary>
    internal IReadOnlyDictionary<string, List<string>> Dependents => _dependents;

    /// <summary>Whether a frontend build can compile the package.</summary>
    /// <param name="packageId">cargo's package id.</param>
    internal bool Reaches(string packageId) => packageId != null && _reached.Contains(packageId);

    /// <summary>
    /// Walks a resolution (<c>cargo metadata</c> with every feature of the frontend switched on,
    /// unfiltered by platform).
    /// </summary>
    /// <param name="metadata">The resolution.</param>
    /// <param name="target">The browser's platform.</param>
    /// <param name="host">The build machine's platform.</param>
    internal static CrateReach Walk(CargoMetadata metadata, CargoTargetPlatform target, CargoTargetPlatform host)
    {
        var reach = new CrateReach();
        var seen = new HashSet<(string Id, bool OnHost)>();
        var queue = new Queue<(string Id, bool OnHost)>();
        var starts = metadata.ResolveRoot != null ? new[] { metadata.ResolveRoot } : metadata.WorkspaceMembers.ToArray();
        foreach (var start in starts)
        {
            if (seen.Add((start, false)))
            {
                queue.Enqueue((start, false));
            }
        }

        while (queue.Count > 0)
        {
            var (id, onHost) = queue.Dequeue();
            reach._reached.Add(id);
            var node = metadata.GetNode(id);
            if (node == null)
            {
                continue;
            }

            var platform = onHost ? host : target;
            foreach (var dependency in node.Deps)
            {
                var kinds = dependency.DepKinds.Count == 0
                    ? new[] { new CargoResolveDependencyKind { Kind = CargoDependencyKind.Normal } }
                    : dependency.DepKinds.ToArray();
                var procMacro = metadata.GetPackage(dependency.PackageId)?.IsProcMacro == true;
                foreach (var kind in kinds)
                {
                    bool applies;
                    bool nextOnHost;
                    if (kind.Kind == CargoDependencyKind.Build)
                    {
                        applies = host.MayApply(kind.Target);
                        nextOnHost = true;
                    }
                    else
                    {
                        applies = platform.MayApply(kind.Target);
                        nextOnHost = onHost || procMacro;
                    }

                    if (!applies)
                    {
                        continue;
                    }

                    if (!reach._dependents.TryGetValue(dependency.PackageId, out var list))
                    {
                        reach._dependents[dependency.PackageId] = list = new List<string>();
                    }

                    if (!list.Contains(id, StringComparer.Ordinal))
                    {
                        list.Add(id);
                    }

                    if (seen.Add((dependency.PackageId, nextOnHost)))
                    {
                        queue.Enqueue((dependency.PackageId, nextOnHost));
                    }
                }
            }
        }

        return reach;
    }

    /// <summary>
    /// The walk when the platforms could not be read: every package and edge of the resolution
    /// counts (the strict reading).
    /// </summary>
    /// <param name="metadata">The resolution.</param>
    internal static CrateReach Everything(CargoMetadata metadata)
    {
        var reach = new CrateReach();
        foreach (var node in metadata.ResolveNodes)
        {
            reach._reached.Add(node.Id);
            foreach (var dependency in node.Deps)
            {
                if (!reach._dependents.TryGetValue(dependency.PackageId, out var list))
                {
                    reach._dependents[dependency.PackageId] = list = new List<string>();
                }

                if (!list.Contains(node.Id, StringComparer.Ordinal))
                {
                    list.Add(node.Id);
                }
            }
        }

        return reach;
    }
}
