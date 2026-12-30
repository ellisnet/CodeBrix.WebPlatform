using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.PageList;

/// <summary>
/// The classes of a backend that implement <c>ISitePages</c>. The interface is the one of the
/// Core assembly the BACKEND brings; this program has none of its own.
/// </summary>
internal sealed class SitePagesClasses
{
    internal const string CoreName = "CodeBrix.WebPlatform.Core";

    internal const string InterfaceName = "CodeBrix.WebPlatform.Core.Pages.ISitePages";

    private SitePagesClasses(IReadOnlyList<Type> usable, IReadOnlyList<(Type Type, string Reason)> passedOver, Type @interface)
    {
        Usable = usable;
        PassedOver = passedOver;
        Interface = @interface;
    }

    /// <summary>The classes to ask, in the order to ask them.</summary>
    internal IReadOnlyList<Type> Usable { get; }

    /// <summary>The classes that cannot be made, each with the reason as a clause.</summary>
    internal IReadOnlyList<(Type Type, string Reason)> PassedOver { get; }

    /// <summary>The interface, or <c>null</c> when the backend does not use a Core that has it.</summary>
    internal Type Interface { get; }

    /// <summary>Looks through assemblies, in their order, and in each by the classes' full names.</summary>
    /// <param name="assemblies">The backend and what it uses.</param>
    internal static SitePagesClasses Find(IReadOnlyList<Assembly> assemblies)
    {
        var @interface = assemblies.FirstOrDefault(a => a.GetName().Name == CoreName)?.GetType(InterfaceName);
        return Among(@interface, assemblies
            .Where(a => Array.Exists(a.GetReferencedAssemblies(), n => n.Name == CoreName))
            .SelectMany(a => TypesOf(a).OrderBy(t => t.FullName, StringComparer.Ordinal)));
    }

    /// <summary>Takes the classes that implement the interface out of some types.</summary>
    /// <param name="interface">The interface, or <c>null</c>: then there is no such class.</param>
    /// <param name="types">The types.</param>
    internal static SitePagesClasses Among(Type @interface, IEnumerable<Type> types)
    {
        var usable = new List<Type>();
        var passedOver = new List<(Type, string)>();
        foreach (var type in types.Where(t => @interface != null && !t.IsInterface && @interface.IsAssignableFrom(t)))
        {
            if (type.IsAbstract)
            {
                passedOver.Add((type, "it is abstract"));
            }
            else if (type.ContainsGenericParameters)
            {
                passedOver.Add((type, "it has type parameters"));
            }
            else
            {
                usable.Add(type);
            }
        }

        return new SitePagesClasses(usable, passedOver, @interface);
    }

    /// <summary>The types of an assembly; without those that cannot be loaded because something they use is not there.</summary>
    private static IEnumerable<Type> TypesOf(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(t => t != null);
        }
    }
}
