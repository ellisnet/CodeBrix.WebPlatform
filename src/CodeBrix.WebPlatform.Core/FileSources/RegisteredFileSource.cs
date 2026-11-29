using System;
using CodeBrix.WebPlatform.Core.Mapping;

namespace CodeBrix.WebPlatform.Core.FileSources;

/// <summary>
/// A file source as the backend registered it: the source itself, its name and who may call it,
/// as one <see cref="WireFileSourceAttribute"/> line declared them.
/// </summary>
public sealed class RegisteredFileSource
{
    /// <summary>Describes a registered source.</summary>
    /// <param name="name">The source's name (see <see cref="WireFileSourceAttribute.DescribeNameProblem(string)"/>).</param>
    /// <param name="source">The source.</param>
    /// <param name="access">Who may call it.</param>
    /// <param name="policy">With <see cref="FileSourceAccess.Authorize"/>, the authorization policy
    /// a caller must satisfy; null for the application's default policy.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">The name breaks a rule, <paramref name="access"/> is
    /// not a <see cref="FileSourceAccess"/> value, or a policy is given that cannot be used (blank,
    /// or with <see cref="FileSourceAccess.AllowAnonymous"/>).</exception>
    public RegisteredFileSource(string name, IFileSource source, FileSourceAccess access, string policy = null)
    {
        var problem = WireFileSourceAttribute.DescribeNameProblem(name);
        if (problem != null)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        ArgumentNullException.ThrowIfNull(source);
        if (!Enum.IsDefined(access))
        {
            throw new ArgumentException($"The file source '{name}' says who may call it with {(int)access}, which is not a FileSourceAccess value: use FileSourceAccess.AllowAnonymous or FileSourceAccess.Authorize.", nameof(access));
        }

        if (policy != null && (string.IsNullOrWhiteSpace(policy) || access != FileSourceAccess.Authorize))
        {
            throw new ArgumentException($"The file source '{name}' names a policy, which needs FileSourceAccess.Authorize and a policy name that is not blank.", nameof(policy));
        }

        Name = name;
        Source = source;
        Access = access;
        Policy = policy;
    }

    /// <summary>The source's name: its address below <see cref="WireFileSourceAttribute.PathPrefix"/>.</summary>
    public string Name { get; }

    /// <summary>The source.</summary>
    public IFileSource Source { get; }

    /// <summary>Who may call it.</summary>
    public FileSourceAccess Access { get; }

    /// <summary>With <see cref="FileSourceAccess.Authorize"/>, the policy a caller must satisfy; null for the default policy.</summary>
    public string Policy { get; }

    /// <summary>True when only a signed-in user may call it.</summary>
    public bool RequiresSignIn => Access == FileSourceAccess.Authorize;

    /// <summary>
    /// The source's address: <c>/api/file-sources/&lt;name&gt;</c> answers its list of files, and
    /// each file is below it (<c>/api/file-sources/&lt;name&gt;/&lt;file name&gt;</c>).
    /// </summary>
    public string Path => WireFileSourceAttribute.PathPrefix + "/" + Name;

    /// <inheritdoc/>
    public override string ToString()
        => $"{Name} ({Source.GetType().FullName}, {(RequiresSignIn ? Policy == null ? "needs sign-in" : "policy " + Policy : "open to everyone")})";
}
