using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CodeBrix.WebPlatform.BackendMapper.Model;
using CodeBrix.WebPlatform.Core.Mapping;

namespace CodeBrix.WebPlatform.BackendMapper.Reading;

/// <summary>
/// Reads the backend's <c>[assembly: WireFileSource(typeof(T), access, Name = .., Policy = ..)]</c>
/// lines. The type named on a line may live in another assembly: it is read from the metadata of
/// the assembly beside the backend (or in the reference paths), never made. The rules are Core's
/// own (<see cref="WireFileSourceAttribute.DescribeTypeProblem(Type)"/>,
/// <see cref="WireFileSourceAttribute.DescribeNameProblem(string)"/>), the ones the backend applies
/// at start-up, so the two cannot disagree.
/// </summary>
internal sealed class FileSourceReader
{
    private readonly MapContext _context;

    public FileSourceReader(MapContext context)
    {
        _context = context;
    }

    /// <summary>Reads every line of the assembly, in order, and reports every problem.</summary>
    public IReadOnlyList<FileSourceMap> Read(Assembly assembly)
    {
        var sources = new List<FileSourceMap>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in Attributes.FindAll(assembly.GetCustomAttributesData(), KnownNames.WireFileSource))
        {
            Type type;
            int access;
            try
            {
                type = line.ConstructorArguments.Count > 0 ? line.ConstructorArguments[0].Value as Type : null;
                access = line.ConstructorArguments.Count > 1 && line.ConstructorArguments[1].Value is int value ? value : 0;
            }
            catch (Exception e) when (e is FileNotFoundException or FileLoadException or TypeLoadException or BadImageFormatException)
            {
                _context.Problem("[assembly: WireFileSource]",
                    $"the type named on the line cannot be read ({e.Message}). Its assembly must sit beside the backend assembly (it does when the backend references it), or be named in BackendMapOptions.ReferencePaths.");
                continue;
            }

            var location = type == null ? "[assembly: WireFileSource]" : $"[assembly: WireFileSource(typeof({type.Name}))]";
            var before = _context.Problems.Count;
            var given = Attributes.Named(line, nameof(WireFileSourceAttribute.Name)) as string;
            var policy = Attributes.Named(line, nameof(WireFileSourceAttribute.Policy)) as string;
            var typeProblem = WireFileSourceAttribute.DescribeTypeProblem(type);
            if (typeProblem != null)
            {
                _context.Problem(location, typeProblem);
            }

            var name = given ?? WireFileSourceAttribute.DefaultName(type?.Name);
            var nameProblem = name == null ? null : WireFileSourceAttribute.DescribeNameProblem(name);
            if (nameProblem != null)
            {
                _context.Problem(location, given == null
                    ? $"{nameProblem} It was made from the type's name; give the source a name of its own (Name = \"...\" on its line)."
                    : nameProblem);
            }
            else if (name != null && !names.Add(name))
            {
                _context.Problem(location, $"two file sources are named '{name}'; give one of them another name (Name = \"...\" on its line).");
            }

            if (!Enum.IsDefined((FileSourceAccess)access))
            {
                _context.Problem(location, "the line does not say who may call the source. Use FileSourceAccess.AllowAnonymous or FileSourceAccess.Authorize.");
            }
            else if (policy != null && (string.IsNullOrWhiteSpace(policy) || access != (int)FileSourceAccess.Authorize))
            {
                _context.Problem(location, "Policy needs FileSourceAccess.Authorize and a policy name that is not blank.");
            }

            var requiresSignIn = access == (int)FileSourceAccess.Authorize;
            if (requiresSignIn)
            {
                _context.SignInSeen = true;
            }

            if (_context.Problems.Count != before)
            {
                continue;
            }

            sources.Add(new FileSourceMap(name, type.FullName, type.Assembly.GetName().Name,
                WireFileSourceAttribute.PathPrefix + "/" + name, requiresSignIn, policy));
        }

        return sources.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Reports every REST endpoint whose route is below <see cref="WireFileSourceAttribute.PathPrefix"/>
    /// while the backend declares file sources: the platform keeps those addresses for them.
    /// </summary>
    public void ReportRoutesBelowThePrefix(IEnumerable<RestController> controllers)
    {
        foreach (var controller in controllers)
        {
            foreach (var endpoint in controller.Endpoints)
            {
                var route = endpoint.RouteTemplate ?? string.Empty;
                if (route.Equals(WireFileSourceAttribute.PathPrefix, StringComparison.OrdinalIgnoreCase)
                    || route.StartsWith(WireFileSourceAttribute.PathPrefix + "/", StringComparison.OrdinalIgnoreCase))
                {
                    var typeName = controller.ClrName.Substring(controller.ClrName.LastIndexOf('.') + 1);
                    _context.Problem($"{typeName}.{endpoint.ActionName}",
                        $"the route '{route}' is below {WireFileSourceAttribute.PathPrefix}, which the platform keeps for the file sources the backend declares. Give the action another route.");
                }
            }
        }
    }
}
