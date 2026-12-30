using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CodeBrix.WebPlatform.PageList;

/// <summary>Asks the backend's page classes for the pages and writes them into the answer.</summary>
internal static class PageLister
{
    private const int MaximumCauses = 5;

    private const int MaximumFrames = 8;

    /// <summary>What a line of a stack trace has in it from where on it is no longer the developer's code: this program, or .NET's way of calling from here.</summary>
    private static readonly string[] NotTheDevelopers = { " " + typeof(PageLister).FullName + ".", " System.Reflection.", " InvokeStub_" };

    /// <summary>Asks every class in turn.</summary>
    /// <param name="classes">The classes.</param>
    /// <param name="answer">Where the pages go. Its end is not written.</param>
    /// <exception cref="PageListException">A class cannot be made, fails or returns <c>null</c>.</exception>
    internal static void Run(SitePagesClasses classes, PageListWriter answer)
    {
        foreach (var (type, reason) in classes.PassedOver)
        {
            answer.PassedOver(type.FullName, reason);
        }

        if (classes.Usable.Count == 0)
        {
            return;
        }

        var listPages = classes.Interface.GetMethod("ListPages");
        var page = classes.Interface.Assembly.GetType("CodeBrix.WebPlatform.Core.Pages.SitePage");
        var address = page.GetProperty("Address");
        var lastChanged = page.GetProperty("LastChanged");
        foreach (var type in classes.Usable)
        {
            answer.Class(type.FullName, type.Assembly.GetName().Name);
            var pages = List(type, listPages);
            try
            {
                foreach (var item in pages)
                {
                    if (item == null)
                    {
                        answer.NoPage();
                    }
                    else
                    {
                        answer.Page((string)address.GetValue(item), (DateTimeOffset?)lastChanged.GetValue(item));
                    }
                }
            }
            catch (Exception exception)
            {
                throw Failed(type, "failed while its pages were read", exception);
            }
        }
    }

    private static IEnumerable List(Type type, MethodInfo listPages)
    {
        var constructor = type.GetConstructor(Type.EmptyTypes);
        if (constructor == null && !type.IsValueType)
        {
            throw new PageListException(
                $"The class {Name(type)} implements ISitePages but has no public constructor without parameters, so it cannot be made: the backend is not started for the page list, and there is no dependency injection. "
                + "Give it such a constructor, and let the class itself open the data it needs.");
        }

        object instance;
        try
        {
            instance = constructor == null ? Activator.CreateInstance(type) : constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, null, null);
        }
        catch (Exception exception)
        {
            throw Failed(type, "could not be made: its constructor failed", exception);
        }

        object pages;
        try
        {
            pages = listPages.Invoke(instance, BindingFlags.DoNotWrapExceptions, null, null, null);
        }
        catch (Exception exception)
        {
            throw Failed(type, "failed in ListPages", exception);
        }

        return (IEnumerable)pages ?? throw new PageListException($"ListPages of the class {Name(type)} returned null. Return the pages, or an empty list (Array.Empty<SitePage>()) when there are none.");
    }

    private static string Name(Type type) => $"{type.FullName} ({type.Assembly.GetName().Name})";

    /// <summary>
    /// The failure of a developer's class: the exceptions with their messages, and where in the
    /// developer's code the innermost one came from. This program's own part of the trace is left out.
    /// </summary>
    private static PageListException Failed(Type type, string what, Exception exception)
    {
        var text = new StringBuilder($"The class {Name(type)} {what}:");
        var trace = new List<string>();
        var cause = exception;
        for (var i = 0; cause != null && i < MaximumCauses; i++, cause = cause.InnerException)
        {
            text.Append(Environment.NewLine).Append("    ").Append(cause.GetType().FullName).Append(": ").Append(cause.Message);
            var frames = OwnFrames(cause.StackTrace);
            trace = frames.Count > 0 ? frames : trace;
        }

        foreach (var frame in trace.Take(MaximumFrames))
        {
            text.Append(Environment.NewLine).Append("      ").Append(frame);
        }

        return new PageListException(text.ToString());
    }

    private static List<string> OwnFrames(string stackTrace)
        => (stackTrace ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .TakeWhile(l => !Array.Exists(NotTheDevelopers, l.Contains))
            .ToList();
}
