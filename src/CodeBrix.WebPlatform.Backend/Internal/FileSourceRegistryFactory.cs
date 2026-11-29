using System;
using System.IO;
using System.Reflection;
using CodeBrix.WebPlatform.Core.FileSources;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// Makes the backend's <see cref="FileSourceRegistry"/> (a singleton service) from the
/// <c>[assembly: WireFileSource]</c> lines of the backend assembly: the same assembly the request
/// marker is read from.
/// </summary>
internal static class FileSourceRegistryFactory
{
    /// <summary>
    /// The sources declared on <see cref="PlatformBackendOptions.BackendAssembly"/>, otherwise on
    /// the assembly the host's application name names. When that assembly cannot be told or
    /// loaded, no source can have been declared on it, and the registry is empty (the backend
    /// then behaves exactly as one that declares none).
    /// </summary>
    /// <exception cref="InvalidOperationException">A declaration cannot be used; the message lists every problem.</exception>
    public static FileSourceRegistry Create(PlatformBackendOptions options, string applicationName)
    {
        var assembly = options.BackendAssembly ?? TryLoad(applicationName);
        return assembly == null ? FileSourceRegistry.Empty : FileSourceRegistry.FromAssembly(assembly);
    }

    private static Assembly TryLoad(string applicationName)
    {
        if (string.IsNullOrWhiteSpace(applicationName))
        {
            return null;
        }

        try
        {
            return Assembly.Load(new AssemblyName(applicationName));
        }
        catch (Exception e) when (e is FileNotFoundException || e is FileLoadException || e is BadImageFormatException || e is ArgumentException)
        {
            return null;
        }
    }
}
