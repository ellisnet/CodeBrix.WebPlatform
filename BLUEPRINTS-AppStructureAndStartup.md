# CodeBrix.WebPlatform Blueprints: Application structure and startup

A CodeBrix.WebPlatform application is three things that work together. A
C#/.NET backend, an ordinary ASP.NET Core application, serves REST controllers
and SignalR hubs and renders no UI. One or more frontend applications are
written in Rust with Dioxus and compiled to WebAssembly, with as little
JavaScript as possible: the only JavaScript in the page is the glue the Rust
toolchain generates to connect WebAssembly to the browser. A small .NET build
program ties them together through the FrontendBuilder: it builds and reads
the backend, generates the typed Rust client the frontends call it with,
builds every frontend and puts the result where the backend serves it. The
framework is designed to need no Node.js - nothing in it uses, installs or
talks to Node.js.

These recipes cover what has to happen before the first page appears, on both
sides. On the backend, `Program.cs` makes the Backend library's two calls -
`AddPlatformBackend` among the services and `UsePlatformBackend` at the head
of the pipeline - and keeps its own registrations and middleware in one
services extension and one pipeline extension, with the application's own
`UseRouting` after the platform's call. On the frontend, `main.rs` launches
one root component whose first hook makes the platform's one set-up call
(generated from the backend), links the generated stylesheet and the icon,
and renders the router; around that come a panic hook that writes to the
console, the start address kept before the router rewrites it, a decision
made once from that address, and a splash that holds the router back until
the server has said who is signed in. The recipes start with the smallest
complete backend and frontend and grow from there.

Reach for this file when you start a new application, when you add sign-in,
hubs or a second frontend to the start-up code, or when something must be
settled before the first request or the first render. The project and folder
layout, the build program and the Cargo.toml these files sit in are in
BLUEPRINTS-ProjectLayoutAndBuild.md; the routes the root component's router
renders, including the not-found pages, are in
BLUEPRINTS-RoutingAndNavigation.md.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Start the backend with the two platform calls and no response compression](#start-the-backend-with-the-two-platform-calls-and-no-response-compression)
- [Write the backend's Program with the two platform calls in order](#write-the-backends-program-with-the-two-platform-calls-in-order)
- [Keep Program.cs to one services call, a settings check and one pipeline call](#keep-programcs-to-one-services-call-a-settings-check-and-one-pipeline-call)
- [Register the whole backend in one AddXxx extension](#register-the-whole-backend-in-one-addxxx-extension)
- [Build the pipeline around UsePlatformBackend](#build-the-pipeline-around-useplatformbackend)
- [Start each frontend from a small main.rs](#start-each-frontend-from-a-small-mainrs)
- [Start the frontend with one root component that sets the platform up first](#start-the-frontend-with-one-root-component-that-sets-the-platform-up-first)
- [Report a panic on the console and keep the start address before launching](#report-a-panic-on-the-console-and-keep-the-start-address-before-launching)
- [Decide at start-up, from the address, whether the page gets an audio engine](#decide-at-start-up-from-the-address-whether-the-page-gets-an-audio-engine)
- [Hold the router back behind a startup splash until the session is known](#hold-the-router-back-behind-a-startup-splash-until-the-session-is-known)

## Related blueprints

- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the solution layout, the build program and the FrontendBuilder calls that produce what these files start
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - the route enum and layouts the root component's router renders, and the not-found pages
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the session signal the set-up call's hooks write, and the shared state the root component provides
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the controllers and the generated client that the one set-up call configures
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the Content-Security-Policy, the request marker and the sign-in services registered here
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the settings, data access and services behind the one services extension
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - one backend serving several frontend applications
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet, such as the offline file and an application named below a path as the only one

---

## The backend's Program

### Start the backend with the two platform calls and no response compression

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api` (adds authentication and hubs), `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/backend` (which turns `CompressResponses` on for its file answers), `CodeBrix.WebPlatform.Audio/samples/AudioDemo/backend`

**When you want this.** The backend hosts one frontend application at the site
root and serves a few controllers, with no sign-in and no hubs.

**The shape.** `AddControllers`, the application's own services (here the
sound library as a singleton), then `AddPlatformBackend` with the options -
the only option set is the Content-Security-Policy. After `Build`,
`UsePlatformBackend` adds the security headers, the request-marker check and
the frontend application (no name: every path the API does not answer goes to
its `index.html`), and the application's own `UseRouting` and
`MapControllers` come after it. `Program` is `partial` so a test host can
name it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/Program.cs
    /// <summary>Starts the backend.</summary>
    /// <param name="args">Command-line arguments.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        // The sound files (SoundAndPicture.Assets): found once beside the backend, served from disk for every request.
        builder.Services.AddSingleton<SoundLibrary>();
        // The platform's backend library, first call. No response compression: sound files are compressed already,
        // and an answer to a ranged request is never compressed anyway.
        builder.Services.AddPlatformBackend(options =>
        {
            options.ContentSecurityPolicy = ContentSecurityPolicy;
        });
        var app = builder.Build();

        // Second call: the security headers, the request-marker check, and the frontend application (no name: it is
        // served at the site root, every path the backend's API does not answer going to its index.html).
        app.UsePlatformBackend();

        // The controllers: EffectsController (api/effects), TracksController (api/tracks).
        app.UseRouting();
        app.MapControllers();
        app.Run();
    }
```

**Watch for.**
- Call `UseRouting` yourself, after `UsePlatformBackend`: without it routing
  goes to the very start of the pipeline and a controller would win over a
  served file at the same address.
- Response compression is left off (`CompressResponses` defaults to `None`):
  sound files are compressed already, and the answer to a ranged request is
  never compressed anyway.

**See also.** "Send a Content-Security-Policy that lets WebAssembly compile
and nothing more" in BLUEPRINTS-SecurityAndAuth.md; AGENT-README.txt, BACKEND API REFERENCE: THE TWO CALLS
and THE OPTIONS.

### Write the backend's Program with the two platform calls in order

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Program.cs`, `samples/SoundAndPicture/backend/SoundAndPicture.Api/Program.cs`

**When you want this.** A backend that hosts frontend applications, a REST
API and a SignalR hub, with the platform's error bodies, security headers and
checks in place.

**The shape.** Services: controllers, SignalR, the hosted services, then
`AddPlatformBackend` (the standard error bodies and the options of everything
the second call sets up). Pipeline: `UsePlatformBackend` first (headers, the
request-marker and hub-origin checks, the frontend applications), then the
backend's own `UseRouting`, controllers and hubs. The hub is mapped at the
path its `[WireHub]` attribute declares, which is also the path the generated
frontend code connects to.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs
    /// <summary>Starts the backend.</summary>
    /// <param name="args">Command-line arguments.</param>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        builder.Services.AddSignalR();
        builder.Services.AddHostedService<ClockTicker>();
        // The platform's backend library, first call: the standard error bodies for requests
        // that cannot be read, and the options of everything the second call sets up.
        builder.Services.AddPlatformBackend(options =>
        {
            options.ContentSecurityPolicy = ContentSecurityPolicy;
            if (builder.Environment.IsDevelopment())
            {
                // `serve sales`: the page comes from dx's development server, whose proxy
                // (frontends/sales/Dioxus.toml) passes /api on to this backend. The hub check
                // accepts only this site's own origin, so the dev server's is listed here - in
                // Development only, and with the check left on.
                options.AdditionalHubOrigins.Add(DevServerOrigin);
            }
        });
        var app = builder.Build();

        // Second call: the security headers, the request-marker and hub-origin checks, and the
        // frontend applications. It reads the manifest the frontend build wrote into
        // frontend-built/ (in the project folder, the content root) and serves what was built:
        // the application without a name at the site root, "sales" below /sales and "admin"
        // below /admin. This backend lists no application anywhere.
        app.UsePlatformBackend();

        app.UseRouting();
        app.MapControllers();
        // The hub is mapped at the path it declares ([WireHub]), which is also the path the
        // generated frontend code connects to: one source for it.
        app.MapHub<ClockHub>(WireHubAttribute.GetPath(typeof(ClockHub)));
        app.Run();
    }
```

**Watch for.**
- `Program` is `public partial class`, with its constants public, so other code
  (a test host, for one) can read the policy and origin.
- The usings are explicit (implicit usings are off in the project).

**See also.** AGENT-README.txt, BACKEND API REFERENCE: THE TWO CALLS.

### Keep Program.cs to one services call, a settings check and one pipeline call

**Also seen in.** `samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs`; the example in AGENT-README.txt, BACKEND API REFERENCE: THE TWO CALLS

**When you want this.** Every platform backend. Program.cs stays a short,
readable list of what happens before the first request: register everything,
build, prove the configuration is usable, prepare the database, build the
pipeline, run. Everything else lives in extension methods you can read and
test one at a time.

**The shape.** `Main` creates the `WebApplication` builder, calls the
application's one services extension (`AddWorkSite`, which itself calls the
Backend library's `AddPlatformBackend`), builds, resolves the settings once so
a bad configuration stops the process with a clear log line, runs the
database step, calls the application's one pipeline extension (`UseWorkSite`,
which calls `UsePlatformBackend`), and runs.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Program.cs
/// <summary>The WorkSite REST backend and static file host.</summary>
public partial class Program
{
    /// <summary>Starts the application.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A task that completes when the application stops.</returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddWorkSite();
        var app = builder.Build();

        try
        {
            app.Services.GetRequiredService<WorkSiteSettings>();
        }
        catch (WorkSiteConfigurationException e)
        {
            app.Logger.LogCritical("{Message}", e.Message);
            throw;
        }

        await DatabaseInitializer.InitializeAsync(app.Services, app.Lifetime.ApplicationStopping);
        app.UseWorkSite();
        await app.RunAsync();
    }
}
```

The class is `public`, so the test project can name it in its
`WebApplicationFactory<Program>` hosts.

**Watch for.**
- Resolving `WorkSiteSettings` right after `Build()` is what turns a missing
  connection string or signing key into one `LogCritical` line and a failed
  start, instead of a failure on the first request that needs the value (see
  "Fail start-up with one message that lists every configuration problem" in
  BLUEPRINTS-BackendDataAndServices.md).
- The database step runs with `app.Lifetime.ApplicationStopping`, so stopping
  the host during a slow migration cancels it.

**See also.** "Register the whole backend in one AddXxx extension",
"Build the pipeline around UsePlatformBackend"; AGENT-README.txt, BACKEND API
REFERENCE: THE TWO CALLS.

### Register the whole backend in one AddXxx extension

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs` (`AddWorkSiteHubs`, the same idea one level down)

**When you want this.** You want Program.cs and every test host to get exactly
the same registrations from one call, and one file to read to know what the
backend is made of.

**The shape.** A static class with one `IServiceCollection` extension. It
registers, in order: the settings (lazily, from configuration), the database
data source, the repositories, the authentication services, MVC controllers,
the Backend library (`AddPlatformBackend`), an options hook that feeds a
platform option from the application's settings, JwtBearer with a configurator
class, authorization, the rate limiter, and the hubs.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs
/// <summary>Registers the WorkSite services.</summary>
public static class WorkSiteServices
{
    /// <summary>Adds settings, data access, authentication, rate limiting, the controllers, the platform backend and the hubs.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddWorkSite(this IServiceCollection services)
    {
        //Read lazily, after every configuration source (including test hosts) has been added.
        services.AddSingleton(provider => WorkSiteSettings.Load(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton(provider =>
        {
            var settings = provider.GetRequiredService<WorkSiteSettings>();
            var builder = new PgSqlDataSourceBuilder(settings.ConnectionString);
            builder.UseLoggerFactory(provider.GetRequiredService<ILoggerFactory>());
            return builder.Build();
        });

        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<ISessionRepository, SessionRepository>();
        services.AddSingleton<IClientRepository, ClientRepository>();
        services.AddSingleton<IProjectRepository, ProjectRepository>();
        services.AddSingleton<ITimeEntryRepository, TimeEntryRepository>();
        services.AddSingleton<IDashboardRepository, DashboardRepository>();
        services.AddSingleton<IReportRepository, ReportRepository>();
        services.AddSingleton<SchemaVersionReader>();
        services.AddSingleton<DemoAccountState>();

        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<AccessTokenIssuer>();
        services.AddSingleton<CredentialChecker>();
        services.AddSingleton<SessionService>();

        services.AddControllers();
        services.AddPlatformBackend();
        //WorkSite's Content-Security-Policy is its own setting, read when the pipeline is built.
        services.AddOptions<PlatformBackendOptions>()
            .Configure<WorkSiteSettings>((options, settings) => options.ContentSecurityPolicy = settings.Security.ContentSecurityPolicy);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, JwtBearerConfigurator>();
        services.AddAuthorization();
        services.AddRateLimiter(RateLimitPolicies.Configure);
        services.AddWorkSiteHubs();
        return services;
    }
}
```

**Watch for.**
- The order of `AddControllers()` and `AddPlatformBackend()` does not matter
  (AGENT-README.txt); the options hook for `PlatformBackendOptions` must come
  after `AddPlatformBackend`.
- Everything here is a singleton: the repositories are stateless over a shared
  data source, and the hubs' shared state must outlive any one connection.
- Nothing reads configuration while registering. See "Read the settings after
  every configuration source is in" in BLUEPRINTS-BackendDataAndServices.md.

**See also.** "Build the pipeline around UsePlatformBackend"; "Set the
Content-Security-Policy from the application's own settings" and "Configure
JwtBearer to read the access token from a cookie" in
BLUEPRINTS-SecurityAndAuth.md.

### Build the pipeline around UsePlatformBackend

**Also seen in.** the example in AGENT-README.txt, BACKEND API REFERENCE: THE TWO CALLS

**When you want this.** Every platform backend. The order of the middleware
decides which answers get the security headers, which requests the platform's
checks refuse before your code runs, and whether a controller or a built
frontend file answers an address.

**The shape.** One `WebApplication` extension. What must touch every answer
(HSTS outside Development) goes before `UsePlatformBackend()`. Everything of the
application goes after it, starting with its own `UseRouting()`, then the rate
limiter, authentication, authorization, the controllers and the hubs.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/WorkSitePipeline.cs
/// <summary>Builds the request pipeline.</summary>
public static class WorkSitePipeline
{
    /// <summary>
    /// HSTS outside Development, the platform backend (security headers, contract error bodies,
    /// cross-site request protection for the API and for the hubs, the built frontend in
    /// frontend-built/ served as its manifest says, and any files of WorkSite's own in wwwroot/),
    /// rate limiting, authentication, the
    /// controllers and the hubs.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication UseWorkSite(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UsePlatformBackend();

        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        app.MapWorkSiteHubs();
        return app;
    }
}
```

`UsePlatformBackend()` is where the backend gets, among other things, the
security headers and Content-Security-Policy, the standard error bodies for
answers the framework writes by itself, the X-Requested-With check on every
state-changing request below `/api`, the Origin check on every request below
`/api/hubs`, and the built frontend served from `frontend-built/` as its
manifest says (AGENT-README.txt, BACKEND API REFERENCE: THE TWO CALLS).

**Watch for.**
- Call `UseRouting()` yourself, after `UsePlatformBackend()`. Without it
  `WebApplication` puts routing at the very start of the pipeline, and a
  controller then wins over a served file at the same address.
- The application's part keeps the order the AGENT-README gives: routing,
  rate limiter, authentication, authorization, controllers, hubs.
- A backend whose root namespace ends in `.WebApplication` must spell the type
  out (`Microsoft.AspNetCore.Builder.WebApplication`); WorkSite's is
  `WorkSite.Api`, so it does not.

**See also.** "Keep Program.cs to one services call, a settings check and one
pipeline call"; "Map every hub at the path its WireHub attribute declares" in
BLUEPRINTS-LiveUpdates-HubsAndClients.md.

## The frontend's main.rs and root component

### Start each frontend from a small main.rs

**Also seen in.** `samples/WorkSite/frontend/src/main.rs`, `samples/SoundAndPicture/frontend/src/main.rs`

**When you want this.** Every frontend application of the site needs the same
start: its stylesheet, its icon, the platform's one set-up call and its
router.

**The shape.** `main.rs` opens with a `//!` comment saying what the
application is (where it is served, whether it is split, its look), declares
its modules, defines the two assets as constants and launches a root `App`
component that makes the set-up call in `use_hook` and renders
`document::Stylesheet`, `document::Link` and `Router::<Route>`. A split
application adds anything that must run in the main file before any piece
arrives (here the formatting self-check).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/main.rs
//! The sales application of the ApplicationSplitter sample, served below /sales and built with
//! bundle splitting: each page's code is a piece of WebAssembly the browser downloads when the
//! page is first opened (see `routes`), and smaller pieces are split off by hand (see `lazy`).
//! A light theme: white cards on a pale grey page, with emerald as the one accent colour.

mod components;
mod data;
mod format;
mod generated;
mod layout;
mod lazy;
mod pages;
mod routes;
mod selfcheck;

use dioxus::prelude::*;

use crate::routes::Route;

/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// The site icon (the CodeBrix icon as an .ico file). Served without a hash suffix, at the fixed
/// path `index.html` also links, so the browser finds it before the application has started.
const FAVICON: Asset = asset!("/assets/favicon.ico", AssetOptions::builder().with_hash_suffix(false));

fn main() {
    dioxus::launch(App);
}

#[component]
fn App() -> Element {
    // The platform's REST and SignalR clients, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    // The formatting self-check, run once before any piece of the application is downloaded.
    use_hook(|| selfcheck::at_start().len());
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        Router::<Route> {}
    }
}
```

**Watch for.**
- The family's Rust convention: a `//!` comment at the top of every module
  saying what it is, and 0 warnings from `cargo check --target
  wasm32-unknown-unknown`.
- `codebrix_webplatform::launch(App)` is the same start in a browser, and the
  one an application with prerendered pages needs ("Start the frontend so that
  the build machine can run it" in BLUEPRINTS-PrerenderedPages.md).

**See also.** "Start the frontend with one root component that sets the
platform up first" (the set-up call with session hooks); "Report a panic on
the console and keep the start address before launching".

### Start the frontend with one root component that sets the platform up first

**Also seen in.** the `main.rs` of every platform sample

**When you want this.** Every platform frontend. The REST client and the
SignalR client must know the backend's request marker and where an expired
session is renewed before the first request goes out, and the application must
say what happens when a session is renewed or ends.

**The shape.** `main` hands Dioxus the root component. The root component's
first hook calls the `configure_platform` function the build generates from the
backend (into `src/generated/mod.rs`), handing it two functions of the
application's own session module. A second hook prepares the document, a
future asks once who is signed in, and the markup puts the stylesheet, the
icon, the meta tags, the router and the toast layer on the page.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
fn main() {
    dioxus::launch(App);
}

#[component]
fn App() -> Element {
    // The platform's REST and SignalR clients, set up for this backend (its request marker and
    // session refresh are generated from it) with what WorkSite does when a session is renewed
    // or ends. On the first render, before any request.
    use_hook(|| generated::configure_platform(session::update_user, session::session_ended));
    use_hook(platform::prepare_document);
    // Ask once who is signed in; nothing else renders until the answer arrives.
    use_future(|| async { session::load().await });
    let loading = use_memo(|| *SESSION.read() == Session::Loading);

    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/svg+xml", href: FAVICON }
        document::Meta { name: "description", content: "WorkSite: record the hours you work for clients and projects, and see where your time goes." }
        document::Meta { name: "theme-color", content: "#4f46e5" }
        if loading() {
            StartupSplash {}
        } else {
            Router::<Route> {}
        }
        Toaster {}
    }
}
```

The generated function the first hook calls fills in what the backend declares
about itself and forwards the two hooks to the shared crate's one set-up call.
It is generated build output (shown here only so the reader can see what the
call does):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/mod.rs
/// The value the backend demands in `X-Requested-With` on every request that changes state
/// (its `[assembly: WireRequestMarker]`).
pub const REQUEST_MARKER: &str = "WorkSite";

/// Where an expired session is renewed: `WorkSite.Api.Controllers.AuthController.Refresh` (`[WireSessionRefresh]`).
pub const SESSION_REFRESH_PATH: &str = "/api/auth/refresh";

pub fn configure_platform(on_session_refreshed: impl Fn(UserResponse) + 'static, on_session_ended: impl Fn() + 'static) {
    codebrix_webplatform::configure(PlatformConfig {
        request_marker: Some(REQUEST_MARKER.to_string()),
        session_refresh_path: Some(SESSION_REFRESH_PATH.to_string()),
        on_session_refreshed: Some(codebrix_webplatform::setup::json_hook(on_session_refreshed)),
        on_session_ended: Some(Rc::new(on_session_ended)),
    });
}
```

**Watch for.**
- Make the set-up call in a `use_hook` of the root component, on the first
  render and before any request: the crate learns the application's Dioxus
  runtime there, and both hooks then run inside it, so they may write global
  signals. Calling it again replaces everything set before.
- `on_session_ended` is called only when the server refuses the refresh (a 4xx
  other than 408 and 429) or a request is still refused after one refresh. A
  refresh that gets no answer, a 5xx (503 while the site is offline), 408 or
  429 leaves the session alone and the request fails with that error.
- Session handling (what is stored, what is shown) is the application's code;
  the platform only calls the hooks. See
  "Keep who is signed in in one global signal and tell SignalR when it changes"
  in BLUEPRINTS-StateAndDataFlow.md.

**See also.** AGENT-README.txt "THE ONE SET-UP CALL" and "SESSION REFRESH
OUTCOMES".

### Report a panic on the console and keep the start address before launching

**Also seen in.** `samples/WorkSite/frontend/src/main.rs` (configure_platform in use_hook, the generated stylesheet asset); `CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/main.rs`; the `main.rs` of each ApplicationSplitter frontend

**When you want this.** Every platform frontend's `main.rs` does the same few
things: report a panic where a run without a screen can read it, launch
Dioxus, make the platform's one set-up call on the first render, and link the
generated stylesheet and the icon.

**The shape.** `main` installs a panic hook that writes the message to the
console as an error, keeps the page's start address before the router
rewrites it, and launches `App`. `App` calls the generated
`configure_platform` once through `use_hook`, puts the stylesheet and the
icon into the document head, and renders the router. The stylesheet is the
build's generated file; the icon is declared WITHOUT a hash suffix so its
address is the fixed one `index.html` links.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/main.rs
/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// The site icon (the CodeBrix icon as an .ico file). Served without a hash suffix, at the fixed path `index.html`
/// also links, so the browser finds it before the application has started.
const FAVICON: Asset = asset!("/assets/favicon.ico", AssetOptions::builder().with_hash_suffix(false));

/// The page a start without the audio engine is made for (the application then makes no engine at all).
pub const GRAPHICS_ONLY_PATH: &str = "/graphics-only";

fn main() {
    // A panic's message goes to the console (as an error), so that a run without a screen can read it back.
    std::panic::set_hook(Box::new(|info| web::console_error(&format!("panicked: {info}"))));
    web::keep_start_address();
    dioxus::launch(App);
}
```

```rust
// Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/main.rs
#[component]
fn App() -> Element {
    // The platform's REST client, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    // ...
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        // ...
        Router::<Route> {}
    }
}
```

**Watch for.**
- `panic = "abort"` in the release profile ends the application on a panic;
  the hook is the only trace a headless run gets.
- `keep_start_address()` must run before `dioxus::launch`: the router
  rewrites the address to its route and drops the query string (see "Keep the
  address the page was opened at before the router rewrites it" in
  BLUEPRINTS-RoutingAndNavigation.md).

**See also.** "Start each frontend from a small main.rs"; "Declare the request
marker even when nothing needs sign-in" in BLUEPRINTS-SecurityAndAuth.md;
AGENT-README.txt, THE ONE SET-UP CALL.

### Decide at start-up, from the address, whether the page gets an audio engine

**When you want this.** One page of the application must run with no sound
library at all (to show that the pictures work alone), and the decision has
to be made once, before anything registers with the shared timeline.

**The shape.** A constant names that page's path. `App` makes the shared
`Site` once through `use_hook`, passing whether the start path is that page;
`Site::new` makes the engine or not, and returns a problem text when the
browser offers no audio. A failed engine is not fatal: the page shows a
one-line banner and the pictures run on frame time.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/main.rs
/// The page a start without the audio engine is made for (the application then makes no engine at all).
pub const GRAPHICS_ONLY_PATH: &str = "/graphics-only";
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/main.rs
#[component]
fn App() -> Element {
    // The platform's REST client, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    // A start at the graphics-only page makes no engine: nothing is registered with the shared timeline, and the
    // canvas clock runs on frame time as it does in an application without sound.
    let made = use_hook(|| Site::new(web::start_path().trim_end_matches('/') != GRAPHICS_ONLY_PATH));
    let (site, problem) = made.clone();
    use_context_provider(|| site.clone());
    use_hook(|| {
        spawn(site.clone().run_frames());
        spawn(site.clone().load());
    });
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        if let Some(problem) = problem {
            p { class: "bg-red-950 px-4 py-2 text-sm text-red-200", "This browser offers no audio ({problem}); the pictures run on frame time." }
        }
        Router::<Route> {}
    }
```

**Watch for.**
- Because the decision is made once at start-up, reaching that page from
  inside the application cannot remove the engine: its navigation entry is a
  plain anchor (a full page load), and the page itself offers the full page
  load (see "Link to a page with a full page load when it must start the
  application afresh" in BLUEPRINTS-RoutingAndNavigation.md).

**See also.** "Share one state object through context and start its loops
once" in BLUEPRINTS-StateAndDataFlow.md; "Make one audio engine at start-up
and make the page's canvas clock the timeline's controller" in
BLUEPRINTS-SoundAndPictureInStep.md.

### Hold the router back behind a startup splash until the session is known

**When you want this.** The public pages and the signed-in pages render
differently depending on who is signed in (a "Sign in" button or "Open the
app", a redirect away from `/app`). Rendering the router before the server has
answered would flash the wrong state or redirect a signed-in user to sign-in.

**The shape.** The session lives in a global signal that starts as `Loading`.
The root component starts `session::load()` with `use_future`, derives a
`loading` memo from the signal, and renders a neutral splash instead of
`Router::<Route>` until the answer arrives. The splash is a `role="status"`
live region with the logo and a spinner.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
    // Ask once who is signed in; nothing else renders until the answer arrives.
    use_future(|| async { session::load().await });
    let loading = use_memo(|| *SESSION.read() == Session::Loading);

    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/svg+xml", href: FAVICON }
        document::Meta { name: "description", content: "WorkSite: record the hours you work for clients and projects, and see where your time goes." }
        document::Meta { name: "theme-color", content: "#4f46e5" }
        if loading() {
            StartupSplash {}
        } else {
            Router::<Route> {}
        }
        Toaster {}
    }
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
/// The neutral screen shown until `GET /api/auth/me` answers.
#[component]
fn StartupSplash() -> Element {
    rsx! {
        div {
            class: "flex min-h-dvh flex-col items-center justify-center gap-5 bg-slate-50",
            role: "status",
            "aria-live": "polite",
            LogoMark { class: "size-12" }
            div { class: "flex items-center gap-2 text-sm text-slate-500",
                Spinner { class: "size-4 text-indigo-600" }
                "Loading WorkSite\u{2026}"
            }
        }
    }
}
```

The answer that ends the splash comes from `session::load`:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
/// Asks the server who is signed in (once, at startup).
pub async fn load() {
    match api::auth::me().await {
        Ok(user) => set(Session::SignedIn(user)),
        Err(_) => set(Session::SignedOut),
    }
}
```

**Watch for.** Any error from `me()` (401 for nobody signed in, but also a
network failure) is read as "signed out"; the splash never stays up forever.

**See also.** "Start the frontend with one root component that sets the
platform up first"; "Keep who is signed in in one global signal and tell
SignalR when it changes" in BLUEPRINTS-StateAndDataFlow.md.
