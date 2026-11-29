using System;
using System.Text;

namespace CodeBrix.WebPlatform.Core.Mapping;

/// <summary>
/// Declares, and so registers, a FILE SOURCE of the backend: a named set of files that the
/// platform backend serves below <see cref="PathPrefix"/> and that the generated frontend code
/// fetches by file name. The type named here implements
/// <see cref="FileSources.IFileSource"/>; it may live in any assembly the backend references
/// (an add-in's, or the developer's own). Put the line on the backend assembly - the one whose
/// controllers and hubs the frontend's client code is generated from - once per source. Who may
/// call the source is stated on the same line, as the platform's rules demand for every address.
/// </summary>
/// <remarks>
/// <para>WHAT THE TYPE MUST OFFER: it is a class (not abstract, not generic) that implements
/// <see cref="FileSources.IFileSource"/> and has a public constructor without parameters. The
/// platform backend makes ONE instance of it at start-up and uses it for every request, from
/// several requests at once.</para>
/// <para>THE NAME of the source is <see cref="Name"/> when it is set, otherwise the type's name
/// made into one (<see cref="DefaultName(string)"/>: <c>CardArtFileSource</c> becomes
/// <c>card-art</c>). It is the source's address below <see cref="PathPrefix"/> and, in snake
/// case, the module of its generated client functions (<c>card_art</c>).</para>
/// <para>BackendMapper reads the line from the backend's metadata (it never runs the backend)
/// and the Backend package reads it at start-up, so the two cannot drift apart.</para>
/// </remarks>
/// <example>
/// <code>
/// [assembly: WireFileSource(typeof(CardArtFileSource), FileSourceAccess.AllowAnonymous)]
/// [assembly: WireFileSource(typeof(ReportFiles), FileSourceAccess.Authorize, Name = "reports", Policy = "staff")]
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
public sealed class WireFileSourceAttribute : Attribute
{
    /// <summary>
    /// The address every file source is served below: <c>/api/file-sources/&lt;name&gt;</c>
    /// answers the source's list of files, <c>/api/file-sources/&lt;name&gt;/&lt;file name&gt;</c>
    /// one file. It is fixed, because the generated frontend code and the backend must agree on
    /// it without the mapper seeing the backend's run-time configuration.
    /// </summary>
    public const string PathPrefix = "/api/file-sources";

    /// <summary>The most characters a source's name may have.</summary>
    public const int MaximumNameLength = 40;

    private static readonly string[] ReservedNames =
    {
        //Not valid as Rust module names, even raw.
        "self", "super", "crate",
        //Would hide a name the generated code uses.
        "client", "serde", "std", "core", "alloc", "codebrix-webplatform",
    };

    /// <summary>Creates the declaration.</summary>
    /// <param name="sourceType">The type that implements <see cref="FileSources.IFileSource"/>.</param>
    /// <param name="access">Who may call the source.</param>
    public WireFileSourceAttribute(Type sourceType, FileSourceAccess access)
    {
        SourceType = sourceType;
        Access = access;
    }

    /// <summary>The type that implements <see cref="FileSources.IFileSource"/>.</summary>
    public Type SourceType { get; }

    /// <summary>Who may call the source.</summary>
    public FileSourceAccess Access { get; }

    /// <summary>
    /// The source's name, when it is not to be made from the type's name: lowercase letters,
    /// digits and hyphens, starting with a letter (see <see cref="DescribeNameProblem(string)"/>).
    /// Null (the default): <see cref="DefaultName(string)"/> of the type's name.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The authorization policy a caller must satisfy, with <see cref="FileSourceAccess.Authorize"/>
    /// only. Null (the default): the application's default policy (a signed-in user).
    /// </summary>
    public string Policy { get; set; }

    /// <summary>The source's name: <see cref="Name"/>, or the one made from the type's name.</summary>
    /// <returns>The name; null when there is neither a name nor a type.</returns>
    public string GetName() => Name ?? DefaultName(SourceType?.Name);

    /// <summary>
    /// The name a source gets from its type's name when the declaration gives none: a trailing
    /// <c>FileSource</c> (otherwise <c>Source</c>) is dropped when something is left, the words
    /// of the Pascal-case name are joined with hyphens and the whole is written in lowercase
    /// (<c>CardArtFileSource</c> is <c>card-art</c>, <c>SVGIconsSource</c> <c>svg-icons</c>,
    /// <c>Tiles2DFiles</c> <c>tiles2d-files</c>); an underscore becomes a hyphen. The result
    /// may still break a rule (<see cref="DescribeNameProblem(string)"/>); the declaration then
    /// gives <see cref="Name"/>.
    /// </summary>
    /// <param name="typeName">The type's name, without its namespace.</param>
    /// <returns>The name; null for a null or empty type name.</returns>
    public static string DefaultName(string typeName)
    {
        if (string.IsNullOrEmpty(typeName))
        {
            return null;
        }

        var stem = typeName;
        foreach (var suffix in new[] { "FileSource", "Source" })
        {
            if (stem.Length > suffix.Length && stem.EndsWith(suffix, StringComparison.Ordinal))
            {
                stem = stem.Substring(0, stem.Length - suffix.Length);
                break;
            }
        }

        var text = new StringBuilder();
        for (var i = 0; i < stem.Length; i++)
        {
            var c = stem[i];
            if (c == '_')
            {
                text.Append('-');
                continue;
            }

            if (char.IsUpper(c) && i > 0)
            {
                var previous = stem[i - 1];
                var next = i + 1 < stem.Length ? stem[i + 1] : '\0';
                if (char.IsLower(previous) || (char.IsUpper(previous) && char.IsLower(next)))
                {
                    text.Append('-');
                }
            }

            text.Append(char.ToLowerInvariant(c));
        }

        return text.ToString();
    }

    /// <summary>
    /// Says what is wrong with a name for a file source, or null when it can be used. A name is
    /// lowercase letters (a-z), digits and hyphens, starts with a letter, does not end with a
    /// hyphen, and has at most <see cref="MaximumNameLength"/> characters; a few names are
    /// reserved because the generated Rust code could not use them as a module's name (self,
    /// super, crate, client, serde, std, core, alloc, codebrix-webplatform).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The problem as a sentence, or null.</returns>
    public static string DescribeNameProblem(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "A file source's name cannot be empty.";
        }

        if (name.Length > MaximumNameLength)
        {
            return $"The file source name '{name}' is longer than {MaximumNameLength} characters.";
        }

        foreach (var c in name)
        {
            if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
            {
                return $"The file source name '{name}' may only have lowercase letters (a-z), digits and hyphens.";
            }
        }

        if (name[0] < 'a' || name[0] > 'z')
        {
            return $"The file source name '{name}' must start with a letter.";
        }

        if (name[^1] == '-')
        {
            return $"The file source name '{name}' must not end with a hyphen.";
        }

        if (Array.IndexOf(ReservedNames, name) >= 0)
        {
            return $"The file source name '{name}' is reserved: the generated Rust code cannot give a module that name.";
        }

        return null;
    }

    /// <summary>
    /// Says what is wrong with a type named on the line, or null when the platform can make and
    /// use it: a class, not abstract and not generic, that implements
    /// <see cref="FileSources.IFileSource"/> and has a public constructor without parameters. It
    /// reads only what a type's metadata says, so the same rules hold where the type is merely
    /// read (BackendMapper) and where it is made (the Backend package).
    /// </summary>
    /// <param name="sourceType">The type.</param>
    /// <returns>The problem as a sentence, or null.</returns>
    public static string DescribeTypeProblem(Type sourceType)
    {
        if (sourceType == null)
        {
            return "The [assembly: WireFileSource(...)] line names no type: name the class that implements IFileSource, typeof(MyFileSource).";
        }

        var name = sourceType.FullName ?? sourceType.Name;
        if (!sourceType.IsClass || sourceType.IsAbstract)
        {
            return $"The file source type {name} must be a class that is not abstract (and not an interface or a struct), so that the platform can make one.";
        }

        if (sourceType.IsGenericType || sourceType.ContainsGenericParameters)
        {
            return $"The file source type {name} must not be generic; declare a class of its own for each source.";
        }

        var implements = false;
        foreach (var contract in sourceType.GetInterfaces())
        {
            if (contract.FullName == typeof(FileSources.IFileSource).FullName)
            {
                implements = true;
                break;
            }
        }

        if (!implements)
        {
            return $"The file source type {name} does not implement {typeof(FileSources.IFileSource).FullName}.";
        }

        if (sourceType.GetConstructor(Type.EmptyTypes) == null)
        {
            return $"The file source type {name} has no public constructor without parameters, so the platform cannot make one. Add one (a source that needs settings takes them from a class of its own that calls the base constructor with them).";
        }

        return null;
    }
}
