# CodeBrix.WebPlatform Blueprints: Live updates: hubs and their clients

These recipes cover the SignalR side of a CodeBrix.WebPlatform application from
the declaration to the page: a hub class with its `[WireHub]` path and a typed
client interface whose methods are the messages it sends, the one extension
that registers SignalR with the hubs' shared state and background senders,
mapping every hub at the path its attribute declares, and the clock every hub
and sender reads. On the frontend they show what the generator writes for a
hub - `use_hub()`, one `async fn` per method, `on_<message>` and
`use_<message>()` - and how a page uses it: holding the signed-in hubs in the
application's frame, telling the SignalR client when the session starts and
ends, showing the connection's state, asking for a first value at once,
sharing one hub through context, and counting every message on a page.

The second half is about calls: a hub method that answers or refuses with a
sentence fit to show, a form and a set of buttons that call hub methods with a
busy flag, a method whose answer may be null, every `HubError` handled on its
own, the shared `HubConnection` underneath the generated type, and a native
test of a page's hub code against the fake hub. Reach for this file when you
add a hub, when a page should connect to one, or when you are deciding what a
page does with a hub's answer or failure. Pushing, groups, per-user and
per-session messages, streams and several backend instances are in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Declare a public hub that answers once and pushes a message](#declare-a-public-hub-that-answers-once-and-pushes-a-message)
- [Declare a public hub that several frontend applications share](#declare-a-public-hub-that-several-frontend-applications-share)
- [Declare each hub's client interface and messages in the wire library](#declare-each-hubs-client-interface-and-messages-in-the-wire-library)
- [Register SignalR, the hubs' shared state and their background senders in one call](#register-signalr-the-hubs-shared-state-and-their-background-senders-in-one-call)
- [Map every hub at the path its WireHub attribute declares](#map-every-hub-at-the-path-its-wirehub-attribute-declares)
- [Inject TimeProvider into hubs and their senders](#inject-timeprovider-into-hubs-and-their-senders)
- [Hold the signed-in application's hubs in its frame while someone is signed in](#hold-the-signed-in-applications-hubs-in-its-frame-while-someone-is-signed-in)
- [Tell the SignalR client when the user signs in and out](#tell-the-signalr-client-when-the-user-signs-in-and-out)
- [Show the live connection's state as a small indicator](#show-the-live-connections-state-as-a-small-indicator)
- [Show a hub's latest message and connection state in a header](#show-a-hubs-latest-message-and-connection-state-in-a-header)
- [Show the latest hub message and ask for a first value at once](#show-the-latest-hub-message-and-ask-for-a-first-value-at-once)
- [Count hub messages on one page and call a hub method](#count-hub-messages-on-one-page-and-call-a-hub-method)
- [Share one hub and its state with the pages inside a layout through context](#share-one-hub-and-its-state-with-the-pages-inside-a-layout-through-context)
- [Answer a hub call with a result, or with an error fit to show](#answer-a-hub-call-with-a-result-or-with-an-error-fit-to-show)
- [Call a hub method from a form and show the server's own sentence](#call-a-hub-method-from-a-form-and-show-the-servers-own-sentence)
- [Drive a server-side action from hub calls with a busy flag and a toast](#drive-a-server-side-action-from-hub-calls-with-a-busy-flag-and-a-toast)
- [Answer null from a hub method with return WireOptional](#answer-null-from-a-hub-method-with-return-wireoptional)
- [Handle each HubError on its own](#handle-each-huberror-on-its-own)
- [Use the hub connection underneath: send, on and last_message](#use-the-hub-connection-underneath-send-on-and-last_message)
- [Test a page's use of a hub against the fake hub](#test-a-pages-use-of-a-hub-against-the-fake-hub)

## Related blueprints

- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - pushing from background services, one user's tabs, sessions, groups, streams and a Redis relay
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the contract attributes and the generated client the hub messages share with the REST actions
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - sign-in, the Origin check on /api/hubs and the session the signed-in hubs depend on
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - signals, context and toasts that hub handlers write to
- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - the backend's Program and the frontend's one set-up call the hubs rely on
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - testing hub handling natively with the fake hub
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - backend tests of the hubs over a real connection
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Declaring and mapping hubs

### Declare a public hub that answers once and pushes a message

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Hubs/ActivityHub.cs` (`Current` and `Stats`); `samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Hubs/ClockHub.cs` (one hub for three frontend applications)

**When you want this.** Live values every page can show, anyone may see, and
the server pushes on a beat: a clock, a ticker. The call gives the page a
value at once; the message keeps it current.

**The shape.** The hub derives from `Hub<TClient>`; `TClient` is an interface
whose methods are the messages the hub sends. `[WireHub("/api/hubs/...")]`
declares the path, which the backend maps by reading it back. Every public
hub method is callable. The generator writes one type per hub: `use_hub()`
(a share of the one connection while the component is mounted), one
`async fn` per method, and per message `on_<message>(handler)` and
`use_<message>()` (the latest value).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/IClockClient.cs
/// <summary>What the world-clock hub sends.</summary>
[WireRequired]
public interface IClockClient
{
    /// <summary>Sent to everyone once a second.</summary>
    /// <param name="tick">The local time in each city.</param>
    /// <returns>A task that completes when the message is sent.</returns>
    Task Tick(ClockTick tick);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ClockHub.cs
/// <summary>
/// The world clocks on the public pages: the local time in Paris, New York and Los Angeles, sent
/// to everyone once a second by <see cref="ClockTicker"/>. Open to visitors who are not signed in.
/// </summary>
[WireHub("/api/hubs/clock")]
[AllowAnonymous]
[WireRequired]
public sealed class ClockHub : Hub<IClockClient>
{
    private readonly TimeProvider _time;

    /// <summary>Creates the hub.</summary>
    /// <param name="time">The clock.</param>
    public ClockHub(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>The clocks right now, so a page can show them before the next tick arrives.</summary>
    /// <returns>The local time in each city.</returns>
    public ClockTick Now() => WorldClock.At(_time.GetUtcNow());
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs
    /// <summary>
    /// Maps every hub at the path its <c>[WireHub]</c> attribute declares, which is the path the
    /// generated frontend code connects to.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication MapWorkSiteHubs(this WebApplication app)
    {
        app.MapHub<ClockHub>(WireHubAttribute.GetPath(typeof(ClockHub)));
```

Generated (abridged):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/hubs.rs
/// Where `WorkSite.Api.Hubs.ClockHub` is served, and who may connect (open to everyone).
pub static CLOCK_HUB: HubDescriptor = HubDescriptor {
    name: "ClockHub",
    path: "/api/hubs/clock",
    requires_sign_in: false,
};

fn decode_clock_hub_tick(args: &[Value]) -> Option<ClockTick> {
    arg::<ClockTick>(args, 0)
}
// ...
/// `WorkSite.Api.Hubs.ClockHub` (open to everyone). Cloning is cheap: every clone shares the one connection.
#[derive(Clone)]
pub struct ClockHub {
    connection: HubConnection,
}

impl ClockHub {
    /// Takes a share of the hub's connection, opening it when this is the first. The connection
    /// closes when the last share is dropped. Inside a component, prefer [`ClockHub::use_hub`].
    pub fn connect() -> Self {
        ClockHub { connection: signalr::connect(&CLOCK_HUB) }
    }

    /// A hook: holds the hub's connection for as long as the calling component is mounted.
    pub fn use_hub() -> Self {
        ClockHub { connection: signalr::use_hub(&CLOCK_HUB) }
    // ...
    /// Calls `Now` and waits for its answer.
    pub async fn now(&self) -> Result<ClockTick, HubError> {
        self.connection.invoke("Now", Vec::new()).await
    }

    /// Runs `handler` each time the hub sends `Tick`, until the returned subscription is dropped.
    pub fn on_tick(&self, handler: impl Fn(ClockTick) + 'static) -> Subscription {
        self.connection.on("Tick", move |args| {
            if let Some(message) = decode_clock_hub_tick(args) {
                handler(message);
            }
        })
    }

    /// A hook: the most recent `Tick` message, or `None` before the first arrives. It
    /// holds the hub's connection for as long as the calling component is mounted.
    pub fn use_tick() -> ReadSignal<Option<ClockTick>> {
        signalr::use_hub_message(&CLOCK_HUB, "Tick", decode_clock_hub_tick)
    }
}
```

The component asks once and then follows the ticks:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/clocks.rs
/// A band of three digital clocks. Holds the clock hub's connection while it is mounted.
#[component]
pub fn WorldClocks() -> Element {
    let hub = ClockHub::use_hub();
    let tick = ClockHub::use_tick();
    let mut first = use_signal(|| None::<ClockTick>);
    // The first tick can be up to a second away; ask for the time straight away.
    use_future(move || {
        let hub = hub.clone();
        async move {
            if let Ok(now) = hub.now().await {
                first.set(Some(now));
            }
        }
    });
    let latest = tick().or_else(|| first());
```

**Watch for.**
- Map every hub below /api/hubs: the Backend library checks the Origin there,
  and a session cookie scoped to /api reaches it.
- Under `dx serve`, list the dev server's origin in `AdditionalHubOrigins`
  (Development only; ApplicationSplitter's Program.cs does).
- `[WireRequired]` on the hub says its return values are never null.
- Method and message names go over the wire as spelled in .NET (`Now`,
  `Tick`); SignalR does not allow overloads.
- Every public method declared on the hub is callable by the frontend, except
  overrides and `[WireIgnore]` methods.
- A message with one argument delivers that argument; with several the
  generator writes a `<Hub><Message>Args` struct, with none `()`. No
  application in this repository sends either.

**See also.** "Send a hub message with several arguments, or with none" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md; "Push to every connection
on a fixed beat from a hosted service" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md for the sender of
`Tick`; "Show the latest hub message and ask for a first value at once" for
the whole clock component; AGENT-README.txt, DECLARING A HUB.

### Declare a public hub that several frontend applications share

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Hubs/` (hubs that need sign-in)

**When you want this.** The server should push messages to every page of
every frontend application of a site, and each frontend should get a typed
Rust client for the hub without anyone writing its path or message names
twice.

**The shape.** A `Hub<TClient>` class carries `[WireHub("<path>")]`,
`[AllowAnonymous]` (a public hub) and `[WireRequired]`; its public methods are
what a page can call. An interface with `[WireRequired]` lists what the hub
sends (one `Task` method per message). The generator writes a `ClockHub` Rust
type with a call per method (`now()`), and per message an `on_tick` handler
and a `use_tick` hook.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Hubs/ClockHub.cs
/// <summary>
/// A public hub that tells the server's time. Every frontend application connects to it, which
/// shows that the platform's SignalR client works from an application served below a name.
/// </summary>
[WireHub("/api/hubs/clock")]
[AllowAnonymous]
[WireRequired]
public sealed class ClockHub : Hub<IClockClient>
{
    /// <summary>The server's time now.</summary>
    /// <returns>The time.</returns>
    public ServerClock Now() => ClockTicker.Read(DateTimeOffset.UtcNow, 0);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Hubs/IClockClient.cs
/// <summary>What the clock hub sends to every connected page.</summary>
[WireRequired]
public interface IClockClient
{
    /// <summary>The server's time, once a second.</summary>
    /// <param name="clock">The time.</param>
    /// <returns>A task that completes when the message is sent.</returns>
    Task Tick(ServerClock clock);
}
```

What the generator writes for it (generated code, shown so you know the names
to call):

```rust
// Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/generated/hubs.rs
/// Where `ApplicationSplitter.Api.Hubs.ClockHub` is served, and who may connect (open to everyone).
pub static CLOCK_HUB: HubDescriptor = HubDescriptor {
    name: "ClockHub",
    path: "/api/hubs/clock",
    requires_sign_in: false,
};
// ...
impl ClockHub {
    // ...
    /// A hook: holds the hub's connection for as long as the calling component is mounted.
    pub fn use_hub() -> Self {
        ClockHub { connection: signalr::use_hub(&CLOCK_HUB) }
    }
    // ...
    /// A hook: the connection's state, re-rendering the calling component when it changes.
    pub fn use_state(&self) -> ReadSignal<ConnectionState> {
        signalr::use_connection_state(&self.connection)
    }

    /// Calls `Now` and waits for its answer.
    pub async fn now(&self) -> Result<ServerClock, HubError> {
        self.connection.invoke("Now", Vec::new()).await
    }

    /// Runs `handler` each time the hub sends `Tick`, until the returned subscription is dropped.
    pub fn on_tick(&self, handler: impl Fn(ServerClock) + 'static) -> Subscription {
        // ...
    }

    /// A hook: the most recent `Tick` message, or `None` before the first arrives. It
    /// holds the hub's connection for as long as the calling component is mounted.
    pub fn use_tick() -> ReadSignal<Option<ServerClock>> {
        signalr::use_hub_message(&CLOCK_HUB, "Tick", decode_clock_hub_tick)
    }
}
```

**Watch for.**
- Map the hub at `WireHubAttribute.GetPath(typeof(ClockHub))` in Program.cs so
  the path has one source (see "Write the backend's Program with the two
  platform calls in order" in BLUEPRINTS-AppStructureAndStartup.md).
- The hub's path is below `/api`, so the dx proxy passes it on under `serve`,
  and a named application's pages (served below `/sales`) still connect to
  `/api/hubs/clock` at the site root.

**See also.** "Declare a public hub that answers once and pushes a message"
for the same arrangement in WorkSite; "Push from a background service with a
message factory the hub's own method shares" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md for the sender;
BLUEPRINTS-SplittingIntoSeveralApplications.md for the named applications;
AGENT-README.txt, DECLARING A HUB.

### Declare each hub's client interface and messages in the wire library

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Hubs/` (the hubs that derive from `Hub<TClient>`); `samples/WorkSite/frontend/src/live/` (the page code that reads the messages)

**When you want this.** A SignalR hub pushes messages to the browser. The
mapper can only describe typed hubs, so every message the hub sends is a
method on a client interface, with its argument a contract class.

**The shape.** For each hub, `<App>.Core/Hubs` holds `I<Name>Client` (one
`Task` method per message, `[WireRequired]` on the interface) and the
message classes. A hub the frontend only CALLS (an RPC with a result, or a
stream) gets an empty client interface. The hub classes in the API derive
from `Hub<I...Client>`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/ITimerClient.cs
/// <summary>What the timer hub sends to every connection of the user who owns the timer.</summary>
[WireRequired]
public interface ITimerClient
{
    /// <summary>Sent once a second while a timer runs.</summary>
    /// <param name="state">The timer with its elapsed time.</param>
    /// <returns>A task that completes when the message is sent.</returns>
    Task Tick(TimerState state);

    /// <summary>Sent when a timer is started, stopped or discarded, so every open tab agrees.</summary>
    /// <param name="state">The timer as it is now.</param>
    /// <returns>A task that completes when the message is sent.</returns>
    Task TimerChanged(TimerState state);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/IReportProgressClient.cs
/// <summary>What the report-progress hub sends: nothing. Progress comes back as a stream.</summary>
public interface IReportProgressClient
{
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/ReportProgress.cs
/// <summary>One step of a report being generated.</summary>
[WireRequired]
public sealed class ReportProgress
{
    /// <summary>How far along the report is, 0 to 100.</summary>
    public int Percent { get; set; }

    /// <summary>What is being done right now.</summary>
    public string Stage { get; set; }

    /// <summary>True for the last step.</summary>
    public bool IsComplete { get; set; }
}
```

**Watch for.**
- Typed hubs only: an untyped `Clients.All.SendAsync("name", ...)` is a
  string at run time and invisible to the mapper (MAINTAINER-README, THE
  HUBS).
- A message whose members are all value types (`DataChange`,
  `SessionEnded`, `Estimate`, `ActivityStats`) needs no attribute.
- The server can do work the browser should not: `CityTime` carries a local
  time "already worked out by the server" for each city.
- An empty interface (no messages) needs no `[WireRequired]` either.

**See also.** AGENT-README.txt, DECLARING A HUB.

### Register SignalR, the hubs' shared state and their background senders in one call

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs` (calls it last)

**When you want this.** A backend with several hubs, some fed by background
work. One extension registers everything the hubs need, so the services
method stays a list.

**The shape.** `AddSignalR()`; the system `TimeProvider`, the one clock the
hubs, the controllers and the demo seed read "now" from (with `TryAdd`, so a
clock registered earlier is kept; WorkSite's API tests put their own clock in
its place); the user id provider; one singleton per
piece of shared hub state (running timers, group bookkeeping, session
connections) and per notifier the REST controllers use; one hosted
`BackgroundService` per hub that pushes on its own.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs
/// <summary>Registers and maps the SignalR hubs.</summary>
public static class WorkSiteHubs
{
    /// <summary>
    /// Adds SignalR, the hubs' shared state and the background tasks that feed them, and the application's
    /// clock.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddWorkSiteHubs(this IServiceCollection services)
    {
        services.AddSignalR();
        // The one clock the hubs, the controllers and the demo seed read "now" from; the tests put a known one in its place.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IUserIdProvider, HubUserIdProvider>();
        services.AddSingleton<ActivityFeed>();
        services.AddSingleton<RunningTimers>();
        services.AddSingleton<ChangeNotifier>();
        services.AddSingleton<ProjectFeedGroups>();
        services.AddSingleton<SessionConnections>();
        services.AddSingleton<SessionNotifier>();
        services.AddHostedService<ClockTicker>();
        services.AddHostedService<ActivityTicker>();
        services.AddHostedService<TimerTicker>();
        services.AddHostedService<NotificationTicker>();
        services.AddHostedService<ProjectFeedTicker>();
        return services;
    }
```

**Watch for.**
- The shared state is in memory: timers, feed listeners and activity figures
  are lost when the backend restarts (acceptable for the sample, as its
  MAINTAINER-README.txt says).
- The notifiers (`ChangeNotifier`, `SessionNotifier`) are singletons over
  `IHubContext<THub, TClient>`, so a controller can send hub messages without
  being a hub.

### Map every hub at the path its WireHub attribute declares

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/HubOriginTests.cs`

**When you want this.** Every hub. The frontend connects to the path the
generator read from `[WireHub("/path")]`; the backend must map the hub at the
same path, and writing it twice invites drift.

**The shape.** Each hub class carries `[WireHub("/api/hubs/<name>")]` and
`[Authorize]` or `[AllowAnonymous]`; the mapping reads the path back with
`WireHubAttribute.GetPath(typeof(THub))`. The mapping extension is called from
the pipeline after the controllers.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs
    /// <summary>
    /// Maps every hub at the path its <c>[WireHub]</c> attribute declares, which is the path the
    /// generated frontend code connects to.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication MapWorkSiteHubs(this WebApplication app)
    {
        app.MapHub<ClockHub>(WireHubAttribute.GetPath(typeof(ClockHub)));
        app.MapHub<ActivityHub>(WireHubAttribute.GetPath(typeof(ActivityHub)));
        app.MapHub<EstimatorHub>(WireHubAttribute.GetPath(typeof(EstimatorHub)));
        app.MapHub<TimerHub>(WireHubAttribute.GetPath(typeof(TimerHub)));
        app.MapHub<ChangesHub>(WireHubAttribute.GetPath(typeof(ChangesHub)));
        app.MapHub<NotificationsHub>(WireHubAttribute.GetPath(typeof(NotificationsHub)));
        app.MapHub<ReportProgressHub>(WireHubAttribute.GetPath(typeof(ReportProgressHub)));
        app.MapHub<ProjectFeedHub>(WireHubAttribute.GetPath(typeof(ProjectFeedHub)));
        app.MapHub<SessionHub>(WireHubAttribute.GetPath(typeof(SessionHub)));
        return app;
    }
```

**Watch for.**
- Serve every hub below `/api/hubs`. The session cookie is scoped to `/api`,
  so a hub elsewhere would never see who is signed in; and the Backend
  library's Origin check covers every address below `/api/hubs`
  (`PlatformBackendPaths.Hubs`): a browser does not apply the same-origin
  policy to WebSockets and sends cookies with the handshake, so any request
  there whose Origin is not the site's own gets 403 `forbidden_origin` - for
  the public hubs too.
- The negotiate call is a POST under `/api`, so it needs `X-Requested-With`
  too; the frontend's one set-up call makes the SignalR client send it.
- A page served by the dx dev server is another origin: list it in
  `PlatformBackendOptions.AdditionalHubOrigins` (normally only in
  Development); never switch `RequireHubOrigin` off instead. WorkSite does
  not list one; ApplicationSplitter's Program.cs does.
- Typed hubs only (`Hub<TClient>`): an untyped `Clients.All.SendAsync("name",
  ...)` is a string at run time and invisible to the mapper.
- `GetPath` throws at start-up when the attribute is missing or the path does
  not start with `/`.

**See also.** AGENT-README.txt, DECLARING A HUB and `[WireHub("/path")]`.

### Inject TimeProvider into hubs and their senders

**When you want this.** Hubs and background senders depend on the clock (a
timer's elapsed time, a one-second beat, delays), and you want one place that
decides what the clock is.

**The shape.** `TimeProvider.System` is registered with `TryAddSingleton`, so
a host that registers its own `TimeProvider` first keeps it. Every hub and
sender takes `TimeProvider` and uses it for "now" (`GetUtcNow()`), for
`PeriodicTimer`, and for `Task.Delay`. WorkSite's controllers (today's date
for a default period or a date check) and its demo seed read the same clock.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs
        // The one clock the hubs, the controllers and the demo seed read "now" from; the tests put a known one in its place.
        services.TryAddSingleton(TimeProvider.System);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/TimerTicker.cs
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), _time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ReportProgressHub.cs
            await Task.Delay(TimeSpan.FromMilliseconds(400), _time, cancellationToken);
```

**Watch for.**
- `Random.Shared` still picks the irregular intervals; only the waiting goes
  through the time provider.
- WorkSite's test factory (`WorkSiteApiFactory`) removes the registered
  `TimeProvider` and puts its own `TestClock` in its place: it starts at
  midday UTC on a fixed date and runs at the wall clock's pace, so the
  server's date is known in every test while the tickers and timers still see
  time pass. Sign-in (tokens, sessions, cookie expiry) stays on the wall clock.

## Connecting from the page

### Hold the signed-in application's hubs in its frame while someone is signed in

**When you want this.** Several hubs (changes, notifications, session end, the
timer) matter on every signed-in page. They should connect when the user
signs in, stay connected while moving between pages, and close on sign-out.

**The shape.** One hook, `use_app_hubs`, called by the signed-in frame
component, which is mounted only while the session is `SignedIn`. Each
generated hub type's `use_hub()` takes a share of that hub's single connection
for as long as the component is mounted; `use_subscription` keeps each handler
registered for the same time. The hook returns the changes hub, whose
`use_state()` the frame shows as a connection indicator.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/app_hubs.rs
//! The hubs the signed-in app holds while its shell is mounted: changes (reload what changed
//! elsewhere), notifications (toasts), the session (sign out at once when the session ends
//! elsewhere) and the timer (see `timer`); plus the small connection indicator in the shell.

use codebrix_webplatform::signalr::{use_subscription, ConnectionState, Subscription};
use dioxus::prelude::*;

use crate::api::models::{Notification, SessionEnded, SessionEndReason};
use crate::generated::hubs::{ChangesHub, NotificationsHub, SessionHub};
use crate::live::notifications::toast_for;
use crate::live::{changes, timer};
use crate::state::{session, toast};

/// A hook for the app shell: connects the app-wide hubs for as long as the shell is mounted and
/// acts on what they send. Returns the changes hub, whose state the connection indicator shows.
pub fn use_app_hubs() -> ChangesHub {
    let changes_hub = ChangesHub::use_hub();
    let notifications = NotificationsHub::use_hub();
    let session_hub = SessionHub::use_hub();
    use_subscription(|| changes::follow(&changes_hub, changes::note));
    use_subscription(|| {
        notifications.on_notify(|notification: Notification| {
            let (kind, message) = toast_for(notification);
            toast::show(kind, message);
        })
    });
    use_subscription(|| follow_session(&session_hub, session::ended_elsewhere));
    timer::use_timer_provider();
    changes_hub
}

/// Passes the reason of every `Ended` message to `on_ended` until the subscription is dropped.
pub fn follow_session(hub: &SessionHub, on_ended: impl Fn(SessionEndReason) + 'static) -> Subscription {
    hub.on_ended(move |ended: SessionEnded| on_ended(ended.reason))
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
/// The frame itself, mounted only while someone is signed in, so the hubs it holds connect only
/// then.
#[component]
fn SignedInShell(user: UserResponse) -> Element {
    let route = use_route::<Route>();
    let changes = use_app_hubs();
    let live = changes.use_state();
```

**Watch for.**
- Handlers run inside the application's Dioxus runtime at the root scope, so
  they may write any signal, global signals included, with no wrapper.
- The connection closes about two seconds after the last share is dropped
  (AGENT-README, CONNECTING).
- The frame is split into `AppShell` (decides) and `SignedInShell` (holds the
  hubs) precisely so that the hubs that need sign-in never connect for nobody.

**See also.** AGENT-README.txt "codebrix_webplatform::signalr" (CONNECTING,
HOOKS).

### Tell the SignalR client when the user signs in and out

**When you want this.** Any application with `[Authorize]` hubs.

**The shape.** `signalr::session_ended()` closes every hub that needs sign-in
and keeps it closed; `signalr::session_started()` reconnects those that still
have shares. The application calls them where its own session state changes.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
/// Replaces the session and tells the SignalR client when sign-in starts or ends.
fn set(next: Session) {
    let change = hub_session_change(&SESSION.peek(), &next);
    if *SESSION.peek() != next {
        *SESSION.write() = next;
    }
    match change {
        Some(HubSession::Started) => signalr::session_started(),
        Some(HubSession::Ended) => signalr::session_ended(),
        None => {}
    }
}
```

The ControlGallery sample of the PlayTest repository calls `session_ended()`
before it sends the sign-out request:

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/state.rs
                        onclick: move |_| {
                            codebrix_webplatform::signalr::session_ended();
                            spawn(async move {
                                let _ = auth::sign_out_user().await;
                                *SIGNED_IN.write() = None;
                                note(log, "Signed out");
                            });
```

**Watch for.** Calling `session_ended()` as soon as the user asks to sign out
is fine: a hub that connects meanwhile waits for the sign-out request.

**See also.** "Hold the signed-in application's hubs in its frame while
someone is signed in"; "Sign out at once, in every tab of the session" in
BLUEPRINTS-SecurityAndAuth.md.

### Show the live connection's state as a small indicator

**When you want this.** Tell the user whether changes from other tabs and
devices are reaching this page, without alarming them.

**The shape.** A pure function maps the platform's `ConnectionState` to words
and a dot class (tested natively); a component takes the hub's
`ReadSignal<ConnectionState>` and renders it as a polite status line with
hidden lead-in text for screen readers.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/app_hubs.rs
/// The words and the dot colour of the connection indicator.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct LiveStatus {
    pub label: &'static str,
    pub dot: &'static str,
}

pub fn live_status(state: ConnectionState) -> LiveStatus {
    match state {
        ConnectionState::Connected => LiveStatus { label: "Live", dot: "bg-emerald-500" },
        ConnectionState::Connecting => LiveStatus { label: "Connecting\u{2026}", dot: "bg-amber-400 animate-pulse" },
        ConnectionState::Reconnecting => LiveStatus { label: "Reconnecting\u{2026}", dot: "bg-amber-400 animate-pulse" },
        ConnectionState::Disconnected => LiveStatus { label: "Offline", dot: "bg-slate-400" },
    }
}

/// "Live" while updates from other tabs arrive, "Reconnecting…" while the connection is being
/// made again, "Offline" when there is none.
#[component]
pub fn ConnectionIndicator(state: ReadSignal<ConnectionState>) -> Element {
    let status = live_status(state());
    rsx! {
        p {
            class: "inline-flex items-center gap-1.5 text-xs font-medium text-slate-500",
            role: "status",
            "aria-live": "polite",
            title: "Whether changes made in other tabs and devices reach this page as they happen",
            span { class: "{status.dot} size-2 rounded-full", "aria-hidden": "true" }
            span { class: "sr-only", "Live updates: " }
            "{status.label}"
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
                        div { class: "min-w-0 flex-1",
                            p { class: "truncate text-sm font-semibold text-slate-900", "{full_name}" }
                            p { class: "truncate text-xs text-slate-500", "{user.email}" }
                            ConnectionIndicator { state: live }
                        }
```

### Show a hub's latest message and connection state in a header

**Also seen in.** `samples/ApplicationSplitter/frontends/home/src/components/clock.rs`, `samples/ApplicationSplitter/frontends/admin/src/components/clock.rs` (the same pill in each application's own look)

**When you want this.** A live value should show on every page of an
application - here the server's time - with a small dot saying whether the
connection is up.

**The shape.** A component placed in the layout calls `ClockHub::use_hub()`
(it holds a share of the one connection for as long as the component is
mounted), `hub.use_state()` for the connection state and
`ClockHub::use_tick()` for the most recent message (`None` before the first).
A plain function maps each `ConnectionState` to a dot class and a word, so
other pages of the application reuse it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/clock.rs
/// The dot colour and the word for a connection state.
pub fn state_look(state: ConnectionState) -> (&'static str, &'static str) {
    match state {
        ConnectionState::Connected => ("bg-emerald-500", "Live"),
        ConnectionState::Connecting => ("bg-amber-400 animate-pulse", "Connecting"),
        ConnectionState::Reconnecting => ("bg-amber-500 animate-pulse", "Reconnecting"),
        ConnectionState::Disconnected => ("bg-gray-400", "Offline"),
    }
}

/// `14:05:09 UTC` with a dot for the connection's state.
#[component]
pub fn ClockPill() -> Element {
    let hub = ClockHub::use_hub();
    let state = hub.use_state();
    let tick = ClockHub::use_tick();
    let (dot, word) = state_look(state());
    rsx! {
        div {
            class: "inline-flex items-center gap-2 rounded-full bg-gray-100 px-3 py-1.5 text-xs font-medium text-gray-700 ring-1 ring-gray-200 ring-inset",
            title: "The server's time (UTC), sent by the clock hub once a second",
            span { class: "size-2 shrink-0 rounded-full {dot}", "aria-hidden": "true" }
            span { id: "clock-state", class: "hidden sm:inline", "{word}" }
            span { class: "sr-only", "Server time" }
            match tick() {
                Some(clock) => rsx! { span { id: "clock", class: "font-mono text-gray-900 tabular-nums", "{clock.utc_time}" } },
                None => rsx! { span { id: "clock-waiting", class: "font-mono text-gray-500", "--:--:--" } },
            }
            span { class: "hidden text-gray-500 md:inline", "UTC" }
        }
    }
}
```

**Watch for.**
- Every clone and every `use_hub` share ONE connection; it closes when the last
  share is dropped. A page that also uses the hub (Live, admin's System) adds
  no second WebSocket.
- In a split application the pill is in the layout, so it is in the main file
  and live on every page while pieces download.
- Each class name is a complete literal (`"bg-amber-400 animate-pulse"`) so
  Tailwind generates it.

**See also.** "Show the live connection's state as a small indicator" for
the same idea in WorkSite's signed-in frame; AGENT-README.txt, the
`codebrix_webplatform::signalr` entry.

### Show the latest hub message and ask for a first value at once

**Also seen in.** `samples/WorkSite/frontend/src/live/activity.rs` (the home page's activity ticker)

**When you want this.** The server pushes a value regularly (a clock tick every
second, activity figures now and then), and the page should not sit empty
until the first push arrives.

**The shape.** The component takes a share of the hub with `use_hub()` and
reads the generated `use_tick()` signal (the latest `Tick`, starting with the
last one the shared connection has seen). A `use_future` invokes the hub's
`now()` method once and keeps its answer in a local signal; the page shows the
tick if there is one, else that first answer. A pure function turns the value
(or nothing) into what is drawn, with placeholders before the first value.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/clocks.rs
//! World clocks for Paris, New York and Los Angeles, from `ClockHub`: the server sends each
//! city's local time once a second (`Tick`), already worked out, and the page only shows it.

use dioxus::prelude::*;

use crate::api::models::ClockTick;
use crate::generated::hubs::ClockHub;

/// The cities shown, in order (as the server names them).
pub const CITIES: [&str; 3] = ["Paris", "New York", "Los Angeles"];

/// What one clock shows.
#[derive(Clone, Debug, PartialEq)]
pub struct ClockFace {
    pub city: String,
    /// `HH:mm:ss`, or a placeholder before the first tick.
    pub time: String,
    /// "Wed, Nov 18", or empty before the first tick.
    pub date: String,
    pub ready: bool,
}

/// The clocks for [`CITIES`] from the latest tick; a neutral placeholder for a city the tick
/// does not have (or before any tick).
pub fn clock_faces(tick: Option<&ClockTick>) -> Vec<ClockFace> {
    CITIES
        .iter()
        .map(|city| {
            let found = tick.and_then(|tick| tick.cities.iter().find(|c| c.city == *city));
            match found {
                Some(time) => ClockFace {
                    city: time.city.clone(),
                    time: time.time.clone(),
                    date: time.date.format_with_weekday(time.date.year),
                    ready: true,
                },
                None => ClockFace { city: city.to_string(), time: "--:--:--".to_string(), date: String::new(), ready: false },
            }
        })
        .collect()
}

/// A band of three digital clocks. Holds the clock hub's connection while it is mounted.
#[component]
pub fn WorldClocks() -> Element {
    let hub = ClockHub::use_hub();
    let tick = ClockHub::use_tick();
    let mut first = use_signal(|| None::<ClockTick>);
    // The first tick can be up to a second away; ask for the time straight away.
    use_future(move || {
        let hub = hub.clone();
        async move {
            if let Ok(now) = hub.now().await {
                first.set(Some(now));
            }
        }
    });
    let latest = tick().or_else(|| first());
    let faces = clock_faces(latest.as_ref());
    rsx! {
        section { class: "border-t border-slate-200 bg-white", "aria-labelledby": "world-clocks-heading",
            div { class: "mx-auto flex max-w-6xl flex-col gap-4 px-4 py-6 sm:flex-row sm:items-center sm:justify-between sm:px-6 lg:px-8",
                h2 { id: "world-clocks-heading", class: "text-sm font-semibold text-slate-900", "World clocks" }
                ul { class: "grid grid-cols-3 gap-3 sm:gap-6",
                    for face in faces {
                        li { key: "{face.city}", class: "min-w-0 text-center sm:text-right",
                            p { class: "truncate text-xs font-medium text-slate-500", "{face.city}" }
                            p {
                                class: if face.ready { "text-lg font-bold text-slate-900 tabular-nums sm:text-xl" } else { "text-lg font-bold text-slate-300 tabular-nums sm:text-xl" },
                                role: "timer",
                                "aria-label": if face.ready { "{face.city}: {face.time}, {face.date}" } else { "{face.city}: waiting for the time" },
                                "{face.time}"
                            }
                            p { class: "min-h-4 text-xs text-slate-500", "{face.date}" }
                        }
                    }
                }
            }
        }
    }
}
```

The same shape for the activity figures:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/activity.rs
/// The ticker. Holds the activity hub's connection while it is mounted.
#[component]
pub fn ActivityTicker() -> Element {
    let hub = ActivityHub::use_hub();
    let stats = ActivityHub::use_stats();
    let mut first = use_signal(|| None::<ActivityStats>);
    use_future(move || {
        let hub = hub.clone();
        async move {
            if let Ok(current) = hub.current().await {
                first.set(Some(current));
            }
        }
    });
    let latest = stats().or_else(|| first());
```

**Watch for.**
- `role: "timer"` with an `aria-label` that says the time and date in full,
  and a separate label while waiting.
- `WorldClocks` sits in the public layout, so the clock hub is connected for
  as long as any public page is shown and closes when the user moves into the
  signed-in frame.
- The server sends the cities' local times already worked out; the page only
  shows them.

**See also.** "Declare a public hub that answers once and pushes a message"
for the hub; "Push at irregular intervals from shared state the hub can also
read" in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md for the activity
figures.

### Count hub messages on one page and call a hub method

**Also seen in.** `samples/WorkSite/frontend/src/live/project_feed.rs`, `timer.rs` (`use_subscription`)

**When you want this.** A page should react to every message while it is open
(count them, keep the last few) and call a hub method and show its answer.

**The shape.** `use_subscription` from `codebrix_webplatform::signalr` takes a
closure that returns the `Subscription` from `hub.on_tick(handler)`; the
subscription lives as long as the component. The handler is an `Fn`, so it
writes through local copies of the signals (signals are `Copy`). A button's
async handler clones the hub and awaits `hub.now()`, which returns
`Result<ServerClock, HubError>`; the error's `message()` is shown as it is.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/live.rs
#[component]
pub fn Live() -> Element {
    let hub = ClockHub::use_hub();
    let state = hub.use_state();
    let tick = ClockHub::use_tick();
    let received = use_signal(|| 0u64);
    let recent = use_signal(Vec::<ServerClock>::new);
    let mut answer = use_signal(|| None::<String>);

    // Every Tick while this page is open: count it and keep the last six.
    let listener = hub.clone();
    use_subscription(move || {
        listener.on_tick(move |clock| {
            // A signal is Copy: a local copy may be written from this `Fn` handler.
            let (mut received, mut recent) = (received, recent);
            received += 1;
            let mut list = recent.write();
            list.insert(0, clock);
            list.truncate(6);
        })
    });

    let ask = {
        let hub = hub.clone();
        move |_| {
            let hub = hub.clone();
            async move {
                answer.set(Some(match hub.now().await {
                    Ok(clock) => format!("The server answered {} UTC.", clock.utc_time),
                    Err(e) => e.message(),
                }));
            }
        }
    };
```

The connection state explained in words for the page:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/live.rs
    let (dot, word) = state_look(state());
    let explanation = match state() {
        ConnectionState::Connected => "The WebSocket to /api/hubs/clock is open; a message arrives every second.",
        ConnectionState::Connecting => "Negotiating with the hub and opening the WebSocket.",
        ConnectionState::Reconnecting => "The connection was lost; the client is trying again with a growing pause.",
        ConnectionState::Disconnected => "Not connected.",
    };
```

**Watch for.**
- `use_tick()` already gives the latest message; use a subscription only when
  you need EVERY message (counting, a list).

### Share one hub and its state with the pages inside a layout through context

**Also seen in.** `samples/WorkSite/frontend/src/pages/app/dashboard.rs` (`TimerPanel`); `samples/WorkSite/frontend/src/layouts/app_shell.rs` (`TimerChip`)

**When you want this.** One piece of live state (the running timer) is shown
in the frame and controlled from a page, and both must see the same value
without each opening its own subscription.

**The shape.** A hook called by the frame takes the hub, keeps a
`Signal<TimerModel>`, feeds it from the hub's messages, asks for the current
state with a `use_resource` that runs again after every reconnect, and offers
the hub and the signal to the components below with `use_context_provider`.
Components read them with `use_context::<TimerControl>()`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
/// Passes the hub's `Tick` and `TimerChanged` messages to `on_update` until the subscriptions
/// are dropped.
pub fn follow(hub: &TimerHub, on_update: impl Fn(TimerUpdate) + 'static) -> [Subscription; 2] {
    let on_update = Rc::new(on_update);
    let on_tick = on_update.clone();
    [
        hub.on_tick(move |state| on_tick(TimerUpdate::Tick(state))),
        hub.on_timer_changed(move |state| on_update(TimerUpdate::Changed(state))),
    ]
}

/// The timer hub and the timer's state, shared by the app shell with the pages inside it.
#[derive(Clone)]
pub struct TimerControl {
    hub: TimerHub,
    model: Signal<TimerModel>,
}

/// A hook for the app shell: holds the timer hub while the shell is mounted, keeps the timer's
/// state up to date (asking for it on connect and after every reconnect) and offers it to the
/// pages inside.
pub fn use_timer_provider() {
    let hub = TimerHub::use_hub();
    let model = use_signal(TimerModel::default);
    let reconnects = use_signal(|| 0u32);
    use_subscription(|| {
        follow(&hub, move |update| {
            let mut model = model;
            model.write().apply(update);
        })
    });
    use_subscription(|| {
        hub.connection().on_reconnected(move || {
            let mut reconnects = reconnects;
            reconnects += 1;
        })
    });
    let fetch = hub.clone();
    use_resource(move || {
        let _ = reconnects();
        let hub = fetch.clone();
        async move {
            if let Ok(state) = hub.get().await {
                let mut model = model;
                model.write().apply(TimerUpdate::Changed(state));
            }
        }
    });
    use_context_provider(|| TimerControl { hub: hub.clone(), model });
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
/// A reminder in the app shell while the timer runs: the elapsed time, linking to the dashboard
/// where the controls are. Nothing while no timer runs. `class` places it.
#[component]
pub fn TimerChip(#[props(default)] class: String) -> Element {
    let control = use_context::<TimerControl>();
    let running = control.model.read().running().cloned();
    let Some(state) = running else {
        return rsx! {};
    };
    rsx! {
        Link {
            to: Route::Dashboard {},
            class: "{class} inline-flex min-h-10 items-center gap-2 rounded-lg bg-indigo-50 px-3 text-sm font-semibold text-indigo-700 ring-1 ring-indigo-100 ring-inset hover:bg-indigo-100 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600",
            span { class: "size-2 animate-pulse rounded-full bg-indigo-600", "aria-hidden": "true" }
            span { class: "tabular-nums", role: "timer", "aria-label": "Timer running on {state.project_name}: {spoken_elapsed(state.elapsed_seconds)}",
                "{format_elapsed(state.elapsed_seconds)}"
            }
        }
    }
}
```

**Watch for.** The reconnect counter is the resource's only dependency: after
a reconnect the page may have missed a start or stop, so it asks again.

**See also.** "Keep per-user state in a hub and tell every tab when it
changes" in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md for the hub;
"Ignore a late message that would undo a newer state" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md for
`TimerModel::apply`.

## Calling hub methods and handling their answers

### Answer a hub call with a result, or with an error fit to show

**Also seen in.** `samples/WorkSite/frontend/src/live/estimator.rs`; `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/EstimatorHubTests.cs`; `CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/backend/PlotterDemo.Api/Hubs/IStationClient.cs` (another hub that sends nothing)

**When you want this.** The frontend calls the server over an open
connection and wants an answer or a sentence it can show the user.

**The shape.** A hub method with arguments and a return type. Bad input is
refused with `HubException`, whose message SignalR passes to the client; the
generated Rust method returns `Result<T, HubError>`, and `HubError::message()`
for such an error is the exception's own message. A hub that sends nothing
still has a (here empty) client interface.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/EstimatorHub.cs
/// <summary>
/// The "try it" estimator on the tour page: the visitor's hours and rate come in, the amount goes
/// back. Open to visitors who are not signed in.
/// </summary>
[WireHub("/api/hubs/estimator")]
[AllowAnonymous]
[WireRequired]
public sealed class EstimatorHub : Hub<IEstimatorClient>
{
    /// <summary>The most hours a day has.</summary>
    public const decimal MaxHours = 24m;

    /// <summary>The highest hourly rate WorkSite accepts.</summary>
    public const decimal MaxRate = 10000m;

    /// <summary>Works out what a day's hours are worth.</summary>
    /// <param name="hours">The hours worked in a day: more than 0, at most 24.</param>
    /// <param name="rate">The hourly rate: 0 to 10,000.</param>
    /// <returns>The amounts.</returns>
    /// <exception cref="HubException">The hours or the rate are out of range; the message is fit to show.</exception>
    public Estimate Estimate(decimal hours, decimal rate)
    {
        if (hours <= 0 || hours > MaxHours)
        {
            throw new HubException("Hours must be more than 0 and at most 24.");
        }

        if (rate < 0 || rate > MaxRate)
        {
            throw new HubException("The rate must be between 0 and 10,000.");
        }

        var amount = Math.Round(hours * rate, 2, MidpointRounding.AwayFromZero);
        return new Estimate { Hours = hours, Rate = rate, Amount = amount, WeeklyAmount = amount * 5 };
    }
}
```

The hub sends nothing, so its client interface is empty (a hub always needs
one):

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/IEstimatorClient.cs
namespace WorkSite.Core.Hubs;

/// <summary>What the estimator hub sends: nothing. The frontend only calls it.</summary>
public interface IEstimatorClient
{
}
```

What the generator writes for the method (generated code; the arguments
become typed parameters):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/hubs.rs
    /// Calls `Estimate` and waits for its answer.
    pub async fn estimate(&self, hours: f64, rate: f64) -> Result<Estimate, HubError> {
        self.connection.invoke("Estimate", vec![to_arg(&hours), to_arg(&rate)]).await
    }
```

The frontend calls it and shows the error text as it is:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/estimator.rs
/// Checks that both fields hold numbers (the server checks their range) and asks the hub.
/// The error is a sentence fit to show.
pub async fn estimate(hub: &EstimatorHub, hours: &str, rate: &str) -> Result<Estimate, String> {
    let Some(hours) = parse_number(hours) else {
        return Err("Enter the hours as a number, such as 7.5.".to_string());
    };
    let Some(rate) = parse_number(rate) else {
        return Err("Enter the hourly rate as a number, such as 90.".to_string());
    };
    hub.estimate(hours, rate).await.map_err(|error| error.message())
}
```

**Watch for.**
- Throw `HubException` for anything meant for the user: AGENT-README.txt
  says `HubError::message()` is then the exception's own message. Write it as
  a sentence.
- `decimal` is `f64` in the generated Rust by default (AGENT-README.txt, THE
  decimal CAVEAT: map it to a type of your own where exactness matters). The
  server checks the range; the frontend only checks that the text is a
  number.
- `MidpointRounding.AwayFromZero` is chosen explicitly for money.
- An invoke waits while the connection is being made; a send
  (`HubConnection::send`, no answer) fails at once unless connected.

**See also.** "Call a hub method from a form and show the server's own
sentence" for the form around the call; "Use the hub connection underneath:
send, on and last_message" for `send`; "Handle each HubError on its own".

### Call a hub method from a form and show the server's own sentence

**Also seen in.** `samples/WorkSite/frontend/src/live/timer.rs`

**When you want this.** A request-and-answer over a live connection (an
estimate worked out on the server), where the server checks the input and
answers out-of-range values with a sentence worth showing.

**The shape.** An async function checks that the text fields hold numbers
(locally, so nonsense never reaches the server) and awaits the generated
`hub.estimate(hours, rate)`; a failure becomes `HubError::message()`, which for
a `HubException` thrown by the hub is the exception's own message. The form's
`onsubmit` prevents the default, sets a busy flag and `spawn`s the call.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/estimator.rs
/// Reads a number typed by a person (`7.5`, ` 7,5 `), or `None`.
pub fn parse_number(text: &str) -> Option<f64> {
    let value: f64 = text.trim().replace(',', ".").parse().ok()?;
    value.is_finite().then_some(value)
}

/// Checks that both fields hold numbers (the server checks their range) and asks the hub.
/// The error is a sentence fit to show.
pub async fn estimate(hub: &EstimatorHub, hours: &str, rate: &str) -> Result<Estimate, String> {
    let Some(hours) = parse_number(hours) else {
        return Err("Enter the hours as a number, such as 7.5.".to_string());
    };
    let Some(rate) = parse_number(rate) else {
        return Err("Enter the hourly rate as a number, such as 90.".to_string());
    };
    hub.estimate(hours, rate).await.map_err(|error| error.message())
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/estimator.rs
/// The form and its answer. Holds the estimator hub's connection while it is mounted.
#[component]
pub fn Estimator() -> Element {
    let hub = EstimatorHub::use_hub();
    let hours = use_signal(|| "7.5".to_string());
    let rate = use_signal(|| "90".to_string());
    let mut busy = use_signal(|| false);
    let mut result = use_signal(|| None::<Result<Estimate, String>>);

    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let hub = hub.clone();
        let (hours, rate) = (hours(), rate());
        busy.set(true);
        spawn(async move {
            let answer = estimate(&hub, &hours, &rate).await;
            busy.set(false);
            result.set(Some(answer));
        });
    };

    rsx! {
        section { class: "{CARD} p-6 sm:p-8", "aria-labelledby": "estimator-heading",
            h2 { id: "estimator-heading", class: "text-2xl font-bold tracking-tight text-slate-900", "Try it: what is a day worth?" }
            p { class: "mt-2 max-w-2xl text-sm text-slate-600",
                "Type a day's hours and your hourly rate. The server works out the amounts and sends them straight back over a live connection."
            }
            div { class: "mt-6 grid gap-6 lg:grid-cols-[1fr_1fr]",
                form { class: "grid gap-4 sm:grid-cols-[1fr_1fr_auto] sm:items-end", novalidate: true, onsubmit: submit,
                    TextField { id: "estimate-hours", label: "Hours in the day", value: hours, inputmode: "decimal", required: true }
                    TextField { id: "estimate-rate", label: "Hourly rate ($)", value: rate, inputmode: "decimal", required: true }
                    button { r#type: "submit", class: BTN_PRIMARY, disabled: busy(), "aria-busy": if busy() { "true" } else { "false" },
                        if busy() { Spinner {} }
                        "Work it out"
                    }
                }
                div { "aria-live": "polite",
                    match result() {
                        None => rsx! { p { class: "text-sm text-slate-500", "The answer appears here." } },
                        Some(Ok(answer)) => rsx! {
                            div { class: "rounded-lg bg-indigo-50 px-4 py-3 ring-1 ring-indigo-100 ring-inset",
                                p { class: "text-2xl font-bold text-indigo-700 tabular-nums", "{format::money(answer.amount)}" }
                                p { class: "mt-1 text-sm text-indigo-900", "{describe(&answer)}" }
                            }
                        },
                        Some(Err(message)) => rsx! { FormAlert { message } },
                    }
                }
            }
        }
    }
}
```

**Watch for.**
- `novalidate: true` on the form: the browser's own validation bubbles are
  skipped in favour of the server's sentence.
- `parse_number` accepts a comma as the decimal mark and refuses `inf`.

**See also.** "Answer a hub call with a result, or with an error fit to show"
for the hub and the generated method.

### Drive a server-side action from hub calls with a busy flag and a toast

**Also seen in.** `samples/WorkSite/frontend/src/live/estimator.rs`

**When you want this.** Buttons that call hub methods (start, stop, discard)
should not double-fire, should show the server's refusal as a sentence, and
should update the page at once rather than waiting for the broadcast.

**The shape.** Each handler returns early when busy, clears the error, sets
busy and `spawn`s the call. On success it applies the answer to the shared
model straight away, shows a toast and (for stop) notes a time-entry change so
lists reload even without the changes hub. On failure the error's `message()`
goes into a `FormAlert`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
/// The timer's controls: a project and a description to start one; the elapsed time, Stop and
/// Discard while it runs. `projects` are the projects time can be recorded on.
#[component]
pub fn TimerPanel(projects: Vec<Project>) -> Element {
    let control = use_context::<TimerControl>();
    let model = control.model;
    let mut busy = use_signal(|| false);
    let mut error = use_signal(|| None::<String>);
    let project_id = use_signal(String::new);
    let description = use_signal(String::new);
    let running = model.read().running().cloned();

    let hub = control.hub.clone();
    let first_project = projects.first().map(|p| p.id.clone()).unwrap_or_default();
    let start = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let chosen = if project_id().is_empty() { first_project.clone() } else { project_id() };
        if chosen.is_empty() {
            error.set(Some("Choose a project.".to_string()));
            return;
        }
        let text = description().trim().to_string();
        let hub = hub.clone();
        busy.set(true);
        error.set(None);
        spawn(async move {
            let result = hub.start(&chosen, &text).await;
            busy.set(false);
            let mut model = model;
            match result {
                Ok(state) => model.write().apply(TimerUpdate::Changed(state)),
                Err(err) => error.set(Some(err.message())),
            }
        });
    };

    let stop_hub = control.hub.clone();
    let stop = move |_| {
        if busy() {
            return;
        }
        let hub = stop_hub.clone();
        busy.set(true);
        error.set(None);
        spawn(async move {
            let result = hub.stop().await;
            busy.set(false);
            let mut model = model;
            match result {
                Ok(entry) => {
                    model.write().apply(TimerUpdate::Changed(TimerState::default()));
                    toast::success(recorded_message(&entry));
                    // The changes hub says the same; this keeps the lists right without it.
                    changes::note(ChangeNote::One(ChangedEntity::TimeEntry));
                }
                Err(err) => error.set(Some(err.message())),
            }
        });
    };
```

**Watch for.** Each closure needs its own clone of the hub (`stop_hub`,
`discard_hub`), because each moves what it captures.

### Answer null from a hub method with return WireOptional

**When you want this.** A hub method whose honest answer is sometimes
"nothing" (no one has checked in yet).

**The shape.** The hub class carries `[WireRequired]`, so a reference-type
answer is required unless the method says otherwise: `[return: WireOptional]`
makes the generated method answer `Option<T>`.

**Code.**

```csharp
// Pattern
/// <summary>The last person to check in.</summary>
/// <returns>The person, or null when nobody has checked in.</returns>
[return: WireOptional]
public CrewMember LastArrival() => _board.LastArrival;
```

What the generator writes:

```rust
// Pattern
/// Calls `LastArrival` and waits for its answer.
pub async fn last_arrival(&self) -> Result<Option<CrewMember>, HubError> {
    self.connection.invoke("LastArrival", Vec::new()).await
}
```

```rust
// Pattern
#[test]
fn a_null_answer_is_none() {
    let fake = FakeHub::install(&SITE_BOARD_HUB);
    fake.on_invoke("LastArrival", |_| Ok(Value::Null));
    let hub = SiteBoardHub::connect();
    assert_eq!(block_on(last_arrival(&hub)), Ok(None));
    fake.on_invoke("LastArrival", |_| Ok(json!({"name": "Ana", "arrivedAt": "2026-12-06T07:00:00+00:00"})));
    assert_eq!(block_on(last_arrival(&hub)).unwrap().map(|m| m.name), Some("Ana".to_string()));
}
```

**Watch for.** Without the marker the generated type is `CrewMember`, and a
null answer fails with `HubError::Decode`. The marker also works on a single
parameter (`[WireRequired]` / `[WireOptional]` on the parameter wins over the
method's and the class's).

### Handle each HubError on its own

**When you want this.** A page that reacts differently to "the server said
no", "your session ended", "the connection dropped before the answer" and "the
page is going away", and keeps the connection's cause for the developer.

**The shape.** `HubError` has `NotConnected { cause }`, `NotSent { cause }`,
`Unauthorized`, `Network`, `Server(text)`, `Decode`, `Cancelled` and `Closed`.
`message()` is always fit to show (for `Server`, the `HubException`'s own
sentence); `cause()` gives the cause of the last failed connection attempt (a
refused socket, "negotiate answered 503" while the site is offline).

**Code.**

```rust
// Pattern
/// A hub failure as the page shows it, and its cause for the developer's log (never shown).
pub fn describe(error: &HubError) -> (String, Option<String>) {
    match error {
        // No connection, and the attempts to make one failed: the cause says why (a refused
        // socket, "negotiate answered 503" while the site is offline).
        HubError::NotConnected { cause } => (error.message(), cause.clone()),
        // The attempt could not even be made: a defect of the page or its set-up.
        HubError::NotSent { cause } => (error.message(), Some(cause.clone())),
        // The session is gone: the page offers to sign in again.
        HubError::Unauthorized => ("Your session has ended. Sign in again to use the site board.".to_string(), None),
        // The hub said no: its HubException's own sentence.
        HubError::Server(_) => (error.message(), None),
        // The connection was closed on purpose (the page is going away): nothing to say.
        HubError::Cancelled => (String::new(), None),
        // The connection dropped before the answer came: the call may or may not have happened.
        HubError::Closed => ("The connection dropped. Check the board before checking in again.".to_string(), None),
        HubError::Network | HubError::Decode => (error.message(), None),
    }
}

/// Checks someone in; the headcount afterwards, or a sentence fit to show.
pub async fn check_in(hub: &SiteBoardHub, name: &str) -> Result<i32, String> {
    hub.check_in(name.trim()).await.map_err(|error| describe(&error).0)
}
```

```rust
// Pattern
#[test]
fn the_hubs_refusal_is_shown_as_its_sentence() {
    let fake = FakeHub::install(&SITE_BOARD_HUB);
    fake.on_invoke("CheckIn", |_| {
        Err("An unexpected error occurred invoking 'CheckIn' on the server. HubException: Enter the name of the person arriving (at most 80 characters).".to_string())
    });
    let hub = SiteBoardHub::connect();
    assert_eq!(block_on(check_in(&hub, "  ")), Err("Enter the name of the person arriving (at most 80 characters).".to_string()));
}
```

**Watch for.** Match `NotConnected` and `NotSent` with their fields (or
`{ .. }`); `Network` and `Decode` are bare. A `Closed` call may have reached
the hub: for something that is not safe to repeat (a check-in), say so instead
of retrying. A hub that needs sign-in answers `Unauthorized` only after the
shared session refresh was refused; a refresh that merely failed (no answer,
a 5xx such as 503 while the site is offline, 408 or 429) leaves the
connection retrying and the calls failing with `NotConnected` or `NotSent`,
carrying the refresh's cause.

**See also.** "Answer a hub call with a result, or with an error fit to show"
for the simple form, `HubError::message()` alone.

### Use the hub connection underneath: send, on and last_message

**When you want this.** Something the generated type does not offer: a call
whose answer the page does not need, a handler that reads only one argument,
or the last message a shared connection saw before this panel opened.

**The shape.** `connection()` on the generated type gives the shared
`HubConnection`. `send(method, args)` sends without waiting and fails at once
unless Connected; `on(method, |args| ..)` registers a handler that gets the raw
arguments (read with `arg::<T>(args, index)`); `last_message(method)` is the
arguments of the latest such message (method names match without regard to
case).

**Code.**

```rust
// Pattern
/// Clears the board without waiting for the hub to answer: `send` fails at once unless the
/// connection is up, and never says whether the hub did it (the `BoardCleared` message does).
pub fn clear_without_waiting(hub: &SiteBoardHub) -> Result<(), HubError> {
    hub.connection().send("Clear", Vec::new())
}

/// Runs `handler` with the name of everyone who checks in, read straight from the message's
/// arguments by position.
pub fn on_arrival_name(hub: &SiteBoardHub, handler: impl Fn(String) + 'static) -> Subscription {
    hub.connection().on("CheckedIn", move |args| {
        if let Some(name) = arg::<String>(args, 0) {
            handler(name);
        }
    })
}

/// The most recent `CheckedIn` the connection has seen, read when a panel opens late.
pub fn latest_arrival(hub: &SiteBoardHub) -> Option<(String, i32)> {
    let args = hub.connection().last_message("CheckedIn")?;
    Some((arg::<String>(&args, 0)?, arg::<i32>(&args, 1)?))
}
```

```rust
// Pattern
#[test]
fn the_low_level_calls_send_listen_and_remember() {
    let fake = FakeHub::install(&SITE_BOARD_HUB);
    fake.on_invoke("LastArrival", |_| Ok(Value::Null));
    let hub = SiteBoardHub::connect();
    block_on(hub.last_arrival()).unwrap(); // connected now
    let names = Rc::new(RefCell::new(Vec::new()));
    let sink = names.clone();
    let _subscription = on_arrival_name(&hub, move |name| sink.borrow_mut().push(name));
    settle();
    fake.push("CheckedIn", vec![json!("Ben"), json!(5)]);
    assert_eq!(*names.borrow(), vec!["Ben".to_string()]);
    assert_eq!(latest_arrival(&hub), Some(("Ben".to_string(), 5)));
    clear_without_waiting(&hub).unwrap();
    settle();
    assert!(fake.sent().iter().any(|(method, args)| method == "Clear" && args.is_empty()));
}

#[test]
fn send_fails_at_once_while_not_connected() {
    let _fake = FakeHub::install(&SITE_BOARD_HUB);
    let hub = SiteBoardHub::connect();
    assert!(matches!(clear_without_waiting(&hub), Err(HubError::NotConnected { .. })));
}
```

**Watch for.** Method names are strings here: a rename on the backend is not
caught by the compiler, as it is for the generated methods. `invoke` (which the
generated methods use) waits while the connection is being made; `send` does
not, so call it only once the connection is up. Arguments are built with
`to_arg(&value)`.

## Testing the page's side

### Test a page's use of a hub against the fake hub

**Also seen in.** the test module of every file in `samples/WorkSite/frontend/src/live/` (`on_stream`, `on_stream_error`, `on_stream_open`, `sent()`)

**When you want this.** Native `cargo test` of the code that talks to a hub,
with no server.

**The shape.** `signalr::testing::FakeHub::install(&HUB)` before connecting;
`on_invoke` answers a call with JSON; `block_on` runs the call.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/clocks.rs
    #[test]
    fn now_gives_the_first_value_before_any_tick() {
        let fake = FakeHub::install(&CLOCK_HUB);
        fake.on_invoke("Now", |_| {
            Ok(json!({"utcNow": "2026-11-18T14:05:09Z", "cities": [
                {"city": "Paris", "timeZone": "Europe/Paris", "date": "2026-11-18", "time": "15:05:09", "utcOffsetMinutes": 60, "isDaylightSaving": false}
            ]}))
        });
        let hub = ClockHub::connect();
        let now = block_on(hub.now()).expect("the fake answers");
        assert_eq!(clock_faces(Some(&now))[0].time, "15:05:09");
    }
```

**See also.** "Test hub handling natively with the fake hub" in
BLUEPRINTS-Testing-BuildProgramAndFrontend.md, which walks through every
call the fake hub offers;
AGENT-README.txt, THE SHARED RUST CRATE ("TESTING WITH THE FAKE HUB").
