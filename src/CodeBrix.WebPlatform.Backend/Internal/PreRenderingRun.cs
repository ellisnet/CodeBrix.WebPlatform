using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.PreRendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CodeBrix.WebPlatform.Backend.Internal;

/// <summary>
/// The platform's part of a start for prerendering (<see cref="PlatformBackendStart"/>), as
/// services of the backend:
/// <list type="bullet">
/// <item>THE ADDRESS. Just before the server starts, the build's address takes the place of every
/// other one: those of the settings, of <c>UseUrls</c>, of <c>Run(url)</c>, and Kestrel's own end
/// points. So the backend is where the build looks for it, and no other machine reaches it.</item>
/// <item>READY. A request for <see cref="PreRenderingStart.ReadyPath"/> is answered before anything
/// of the backend sees it.</item>
/// <item>HTTPS. Every request counts as one over https, as a visitor's does, so that a redirect to
/// https does not stand between the pages and their data.</item>
/// <item>THE END. The build keeps the backend's standard input open. When it ends, the build has
/// ended without stopping the backend, and the backend stops by itself.</item>
/// </list>
/// </summary>
internal sealed class PreRenderingRun : IHostedLifecycleService, IStartupFilter
{
    /// <summary>How long the backend may take to stop by itself when the build is gone.</summary>
    private static readonly TimeSpan StopTime = TimeSpan.FromSeconds(10);

    private readonly string _address;
    private readonly IServiceProvider _services;

    private PreRenderingRun(string address, IServiceProvider services)
    {
        _address = address;
        _services = services;
    }

    /// <summary>
    /// Registers it when this start is one for prerendering.
    /// </summary>
    /// <param name="services">The backend's services.</param>
    /// <param name="address">The value of <see cref="PreRenderingStart.AddressVariable"/>.</param>
    /// <param name="buildInput">What ends when the build ends; <c>null</c> for nothing.</param>
    /// <exception cref="InvalidOperationException">The address is not one of this machine alone.</exception>
    internal static void AddTo(IServiceCollection services, string address, Func<Stream> buildInput)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return;
        }

        var checkedAddress = RequireAddress(address);
        IHostApplicationLifetime lifetime = null;
        services.AddSingleton(provider =>
        {
            lifetime = provider.GetService<IHostApplicationLifetime>();
            return new PreRenderingRun(checkedAddress, provider);
        });
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<PreRenderingRun>());
        services.AddSingleton<IStartupFilter>(provider => provider.GetRequiredService<PreRenderingRun>());
        if (buildInput != null)
        {
            //From now on, not from the server's start: what the backend does in between may take long, or never end.
            EndWith(buildInput, () =>
            {
                lifetime?.StopApplication();
                Thread.Sleep(StopTime);
                Environment.Exit(1);
            });
        }
    }

    /// <summary>Waits, on a thread of its own, for the end of a stream and then does something.</summary>
    internal static void EndWith(Func<Stream> buildInput, Action end)
        => new Thread(() =>
        {
            try
            {
                using var input = buildInput();
                var buffer = new byte[256];
                while (input.Read(buffer, 0, buffer.Length) > 0)
                {
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ObjectDisposedException)
            {
                //The other end is gone.
            }

            end();
        }) { IsBackground = true, Name = "CodeBrix.WebPlatform: the end of the frontend build" }.Start();

    /// <summary>Checks the address, without a slash at its end.</summary>
    internal static string RequireAddress(string address)
    {
        var trimmed = address.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && IPAddress.TryParse(uri.DnsSafeHost, out var ip) && IPAddress.IsLoopback(ip)
            && uri.PathAndQuery == "/" && uri.Fragment.Length == 0 && uri.UserInfo.Length == 0)
        {
            return uri.GetLeftPart(UriPartial.Authority);
        }

        throw new InvalidOperationException(
            $"The environment variable {PreRenderingStart.AddressVariable} is \"{trimmed}\". The frontend build sets it when it starts a backend for the pages it prerenders, to an http address that only this machine reaches, such as http://127.0.0.1:5001. "
            + "Remove it for an ordinary start; to try such a start by hand, write an address of that form.");
    }

    /// <inheritdoc />
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var addresses = _services.GetService<IServer>()?.Features.Get<IServerAddressesFeature>();
        if (addresses != null && !addresses.Addresses.IsReadOnly)
        {
            addresses.Addresses.Clear();
            addresses.Addresses.Add(_address);
            addresses.PreferHostingUrls = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        => app =>
        {
            app.Use(following => context =>
            {
                if (context.Request.Path == PreRenderingStart.ReadyPath)
                {
                    context.Response.ContentType = "text/plain";
                    return context.Response.WriteAsync(Environment.ProcessId.ToString(CultureInfo.InvariantCulture), context.RequestAborted);
                }

                context.Request.Scheme = Uri.UriSchemeHttps;
                return following(context);
            });
            next(app);
        };

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
