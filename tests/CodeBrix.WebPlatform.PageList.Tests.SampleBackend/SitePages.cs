using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using CodeBrix.WebPlatform.Core.Pages;
using Microsoft.AspNetCore.Http;

namespace CodeBrix.WebPlatform.PageList.Tests.SampleBackend;

/// <summary>The pages of the sample backend, or one of the ways in which such a class can go wrong.</summary>
public sealed class SitePages : PagesBase
{
    /// <summary>The environment variable that says how the class behaves.</summary>
    public const string Variable = "SAMPLE_PAGES";

    private readonly string _behaviour = Environment.GetEnvironmentVariable(Variable);

    /// <summary>Makes the class.</summary>
    public SitePages()
    {
        if (_behaviour == "constructor")
        {
            throw new FileNotFoundException("The words are not there.");
        }
    }

    /// <inheritdoc />
    public override IEnumerable<SitePage> ListPages()
    {
        switch (_behaviour)
        {
            case "throw":
                throw new InvalidOperationException("The database is not there.", new TimeoutException("Nobody answered."));
            case "null":
                return null;
            case "hang":
                Thread.Sleep(Timeout.Infinite);
                return null;
            case "exit":
                Console.WriteLine("Good bye.");
                Environment.Exit(3);
                return null;
            case "late":
                return FailLate();
            case "many":
                return Enumerable.Range(0, 60000).Select(i => new SitePage("/words/" + i));
            default:
                return List();
        }
    }

    private static IEnumerable<SitePage> FailLate()
    {
        yield return new SitePage("/words/one");
        throw new FormatException("The second word cannot be read.");
    }

    private static IEnumerable<SitePage> List()
    {
        //What the class writes to the console must not get among the pages.
        Console.WriteLine("/words/from-the-console");
        Console.Error.WriteLine("reading the words");
        Console.WriteLine("base: " + AppContext.BaseDirectory);
        Console.WriteLine("current: " + Directory.GetCurrentDirectory());
        Console.WriteLine("entry: " + Assembly.GetEntryAssembly().GetName().Name);
        //A thread that never ends must not keep the program alive.
        new Thread(() => Thread.Sleep(Timeout.Infinite)).Start();
        yield return new SitePage("/words/one", new DateTimeOffset(2026, 3, 4, 5, 6, 7, 89, TimeSpan.FromHours(-7)));
        yield return new SitePage(new PathString("/words/café au lait").ToUriComponent());
        yield return null;
        yield return new SitePage("/line\nbreak\t\"quoted\" \0 𒀭", DateTimeOffset.MaxValue);
        yield return new SitePage(null);
    }
}
