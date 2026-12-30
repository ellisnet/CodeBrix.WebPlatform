using System;
using CodeBrix.WebPlatform.PageList.Tests.SampleData;
using Microsoft.AspNetCore.Builder;

namespace CodeBrix.WebPlatform.PageList.Tests.SampleBackend;

/// <summary>The backend's program, which nothing may start: the pages are asked of its class only.</summary>
public static class Program
{
    /// <summary>Fails.</summary>
    /// <param name="args">Not looked at.</param>
    public static void Main(string[] args)
    {
        Console.Error.WriteLine($"THE BACKEND WAS STARTED ({WebApplication.CreateBuilder(args).Environment.ApplicationName}, {SampleSources.Ids.Length} sources).");
        throw new InvalidOperationException("The sample backend is not to be run.");
    }
}
