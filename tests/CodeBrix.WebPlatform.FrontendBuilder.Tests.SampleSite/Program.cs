using System;
using System.IO;
using System.Threading;
using CodeBrix.WebPlatform.Backend;
using CodeBrix.WebPlatform.Core.PreRendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite;

/// <summary>
/// The backend of the sample site, as a developer writes one: what only an ordinary start needs
/// is left out of a start for prerendering. The environment variable SAMPLE_SITE makes the start
/// go wrong in one way or another.
/// </summary>
public static class Program
{
    /// <summary>The environment variable that says how the backend behaves.</summary>
    public const string Variable = "SAMPLE_SITE";

    /// <summary>The Content-Security-Policy of every answer.</summary>
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Starts the backend.</summary>
    /// <param name="args">Command-line arguments.</param>
    public static void Main(string[] args)
    {
        Console.WriteLine($"for prerendering: {PlatformBackendStart.IsForPreRendering}; address: {Environment.GetEnvironmentVariable(PreRenderingStart.AddressVariable)}; current: {Environment.CurrentDirectory}");
        if (PlatformBackendStart.IsForPreRendering)
        {
            //For the tests, which look whether the process is gone afterwards.
            File.WriteAllText("process-id.txt", Environment.ProcessId.ToString());
        }
        else
        {
            Console.WriteLine("Here the database would be brought up to date.");
        }

        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        builder.Services.AddPlatformBackend(options => options.ContentSecurityPolicy = ContentSecurityPolicy);
        var app = builder.Build();
        switch (Environment.GetEnvironmentVariable(Variable))
        {
            case "ends":
                Console.Error.WriteLine("The database is not there.");
                Environment.Exit(3);
                break;
            case "hangs":
                Console.WriteLine("Waiting for the database ...");
                Thread.Sleep(Timeout.Infinite);
                break;
            case "ends later":
                app.Lifetime.ApplicationStarted.Register(() => new Timer(_ => Environment.FailFast("The database went away."), null, 1000, Timeout.Infinite));
                break;
        }

        app.UsePlatformBackend();
        app.UseRouting();
        app.MapControllers();
        if (Environment.GetEnvironmentVariable(Variable) == "elsewhere")
        {
            //As a program that names its own address in code; a start for prerendering must not listen there.
            app.Run("http://127.0.0.1:1");
        }

        app.Run();
    }
}
