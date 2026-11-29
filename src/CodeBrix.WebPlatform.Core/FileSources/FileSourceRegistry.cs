using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CodeBrix.WebPlatform.Core.Mapping;

namespace CodeBrix.WebPlatform.Core.FileSources;

/// <summary>
/// The file sources of one backend, by name. <see cref="FromAssembly(Assembly)"/> makes it from
/// the backend's <c>[assembly: WireFileSource(...)]</c> lines - the declaration IS the
/// registration - and makes one instance of each source. The platform backend does that once at
/// start-up, serves what it holds, and offers it to the application's own code as a service; a
/// backend that serves the files its own way uses it (or the source types) directly.
/// </summary>
public sealed class FileSourceRegistry
{
    private readonly RegisteredFileSource[] _sources;
    private readonly Dictionary<string, RegisteredFileSource> _byName;

    /// <summary>Holds the sources given.</summary>
    /// <param name="sources">The sources; their names must differ.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sources"/> is null.</exception>
    /// <exception cref="ArgumentException">An entry is null, or two have the same name.</exception>
    public FileSourceRegistry(IEnumerable<RegisteredFileSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        _byName = new Dictionary<string, RegisteredFileSource>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            if (source == null)
            {
                throw new ArgumentException("A registered file source is null.", nameof(sources));
            }

            if (!_byName.TryAdd(source.Name, source))
            {
                throw new ArgumentException($"Two file sources are named '{source.Name}'; give one of them another name (Name = \"...\" on its [assembly: WireFileSource] line).", nameof(sources));
            }
        }

        _sources = _byName.Values.OrderBy(s => s.Name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>A registry without sources: what a backend that declares none has.</summary>
    public static FileSourceRegistry Empty { get; } = new(Array.Empty<RegisteredFileSource>());

    /// <summary>The sources, ordered by name.</summary>
    public IReadOnlyList<RegisteredFileSource> Sources => _sources;

    /// <summary>The source of a name, or null when there is none.</summary>
    /// <param name="name">The source's name.</param>
    /// <returns>The source, or null.</returns>
    public RegisteredFileSource Find(string name)
        => name != null && _byName.TryGetValue(name, out var source) ? source : null;

    /// <summary>
    /// Reads the <c>[assembly: WireFileSource(...)]</c> lines of a backend assembly and makes one
    /// instance of each source type (with its public constructor without parameters). Every
    /// problem is reported at once.
    /// </summary>
    /// <param name="backendAssembly">The backend assembly, the one that carries the lines.</param>
    /// <returns>The registry; <see cref="Empty"/>'s like when the assembly declares no source.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="backendAssembly"/> is null.</exception>
    /// <exception cref="InvalidOperationException">A line cannot be used - it names no type, a
    /// type that is not a class, is abstract or generic, does not implement
    /// <see cref="IFileSource"/> or has no public constructor without parameters; a type whose
    /// constructor throws; a name that breaks a rule or is used twice; an access that is not a
    /// <see cref="FileSourceAccess"/> value; a policy without <see cref="FileSourceAccess.Authorize"/>.
    /// The message lists every problem and what to do.</exception>
    public static FileSourceRegistry FromAssembly(Assembly backendAssembly)
    {
        ArgumentNullException.ThrowIfNull(backendAssembly);
        return FromDeclarations(backendAssembly.GetCustomAttributes<WireFileSourceAttribute>(), backendAssembly.GetName().Name);
    }

    /// <summary>The work of <see cref="FromAssembly(Assembly)"/>, for the declarations given.</summary>
    internal static FileSourceRegistry FromDeclarations(IEnumerable<WireFileSourceAttribute> declarations, string assemblyName)
    {
        var problems = new List<string>();
        var sources = new List<RegisteredFileSource>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        Exception firstFailure = null;
        foreach (var declaration in declarations)
        {
            var typeProblem = WireFileSourceAttribute.DescribeTypeProblem(declaration.SourceType);
            var name = declaration.GetName();
            var label = declaration.SourceType == null ? "a line without a type" : declaration.SourceType.FullName;
            var before = problems.Count;
            if (typeProblem != null)
            {
                problems.Add(typeProblem);
            }

            var nameProblem = name == null ? null : WireFileSourceAttribute.DescribeNameProblem(name);
            if (nameProblem != null)
            {
                problems.Add(declaration.Name == null
                    ? $"{label}: {nameProblem} It was made from the type's name; give the source a name of its own (Name = \"...\" on its line)."
                    : $"{label}: {nameProblem}");
            }
            else if (name != null && !names.Add(name))
            {
                problems.Add($"{label}: two file sources are named '{name}'; give one of them another name (Name = \"...\" on its line).");
            }

            if (!Enum.IsDefined(declaration.Access))
            {
                problems.Add($"{label}: who may call the source is {(int)declaration.Access}, which is not a FileSourceAccess value; use FileSourceAccess.AllowAnonymous or FileSourceAccess.Authorize.");
            }
            else if (declaration.Policy != null && (string.IsNullOrWhiteSpace(declaration.Policy) || declaration.Access != FileSourceAccess.Authorize))
            {
                problems.Add($"{label}: Policy needs FileSourceAccess.Authorize and a policy name that is not blank.");
            }

            if (problems.Count != before)
            {
                continue;
            }

            IFileSource source;
            try
            {
                source = (IFileSource)Activator.CreateInstance(declaration.SourceType);
            }
            catch (Exception e) when (e is TargetInvocationException or MemberAccessException or InvalidCastException or NotSupportedException)
            {
                var cause = e is TargetInvocationException { InnerException: not null } invocation ? invocation.InnerException : e;
                firstFailure ??= cause;
                problems.Add($"{label}: its constructor failed ({cause.GetType().Name}: {cause.Message}).");
                continue;
            }

            sources.Add(new RegisteredFileSource(name, source, declaration.Access, declaration.Policy));
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"The file sources the backend {assemblyName} declares ([assembly: WireFileSource]) cannot be used:"
                + string.Concat(problems.Select(p => Environment.NewLine + "  - " + p)), firstFailure);
        }

        return sources.Count == 0 ? Empty : new FileSourceRegistry(sources);
    }
}
