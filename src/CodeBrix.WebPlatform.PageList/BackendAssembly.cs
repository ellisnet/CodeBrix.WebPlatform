using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace CodeBrix.WebPlatform.PageList;

/// <summary>
/// The backend, loaded into this process as it is when it runs. The host was given the backend's
/// dependency file, so .NET finds the backend's assemblies and native libraries by itself, in the
/// versions the backend runs with; this class adds what the dependency file does not name, and
/// what the backend's code may ask about the program it is in.
/// </summary>
internal static class BackendAssembly
{
    /// <summary>Loads the backend. None of its code is run, and it is not started.</summary>
    /// <param name="path">Its assembly, as a full path.</param>
    /// <exception cref="PageListException">It cannot be loaded.</exception>
    internal static Assembly Load(string path)
    {
        var directory = Path.GetDirectoryName(path);
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", directory + Path.DirectorySeparatorChar);
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            var file = Path.Combine(directory, name.CultureName ?? string.Empty, name.Name + ".dll");
            return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
        };
        try
        {
            var backend = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            Assembly.SetEntryAssembly(backend);
            return backend;
        }
        catch (Exception exception) when (exception is IOException or BadImageFormatException)
        {
            throw new PageListException($"The backend's assembly '{path}' could not be loaded: {exception.Message}");
        }
    }

    /// <summary>
    /// The backend's assembly and every assembly it uses that is not a part of .NET, the
    /// backend's first and then in the order in which they are referenced.
    /// </summary>
    /// <param name="backend">The backend.</param>
    internal static IReadOnlyList<Assembly> WithReferences(Assembly backend)
    {
        var directory = Path.GetDirectoryName(backend.Location) + Path.DirectorySeparatorChar;
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Where(p => !p.StartsWith(directory, StringComparison.Ordinal))
            .Select(Path.GetFileNameWithoutExtension);
        var seen = new HashSet<string>(platform, StringComparer.OrdinalIgnoreCase) { backend.GetName().Name };
        var found = new List<Assembly> { backend };
        for (var i = 0; i < found.Count; i++)
        {
            foreach (var name in found[i].GetReferencedAssemblies().Where(n => seen.Add(n.Name)))
            {
                try
                {
                    found.Add(Assembly.Load(name));
                }
                catch (Exception exception) when (exception is IOException or BadImageFormatException)
                {
                    //Not there, or not for this machine: the backend does without it too until it uses it.
                }
            }
        }

        return found;
    }
}
