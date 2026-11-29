namespace CodeBrix.WebPlatform.BackendMapper.Model;

/// <summary>
/// One file source the backend declares with <c>[assembly: WireFileSource(typeof(T), ...)]</c>:
/// its name, its address and who may call it. The source type may live in any assembly the
/// backend references; the mapper reads its metadata only.
/// </summary>
public sealed class FileSourceMap
{
    internal FileSourceMap(string name, string clrName, string assemblyName, string path, bool requiresSignIn, string policy)
    {
        Name = name;
        ClrName = clrName;
        AssemblyName = assemblyName;
        Path = path;
        RequiresSignIn = requiresSignIn;
        Policy = policy;
    }

    /// <summary>The source's name, such as <c>card-art</c>.</summary>
    public string Name { get; }

    /// <summary>The full name of the .NET type that implements the source.</summary>
    public string ClrName { get; }

    /// <summary>The name of the assembly that type lives in (the backend's own, or one it references).</summary>
    public string AssemblyName { get; }

    /// <summary>The source's address, such as <c>/api/file-sources/card-art</c>: its list, and its files below it.</summary>
    public string Path { get; }

    /// <summary>True when only a signed-in user may call the source.</summary>
    public bool RequiresSignIn { get; }

    /// <summary>The authorization policy the source demands; null for the default one or for a source open to everyone.</summary>
    public string Policy { get; }
}
