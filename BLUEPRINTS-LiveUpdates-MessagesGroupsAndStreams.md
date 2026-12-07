# CodeBrix.WebPlatform Blueprints: Live updates: messages, groups and streams

These recipes cover what travels over a hub once it is declared: messages the
server pushes on a beat or now and then from a hosted service, to everyone, to
every signed-in connection, to every tab of one user, to the connections of
one sign-in session, or to the groups a page has joined; and streams the page
reads item by item and cancels by dropping. Each subject is shown from both
ends where the samples have both - the hub or sender on the backend and the
page code that follows it, including the reload of exactly the lists a change
touched, the late message that must not undo a newer state, joining groups
again after a reconnect, and a progress bar with a Cancel button that really
stops the work.

The last recipes go beyond what the samples show: a message with several
arguments or none, a stream written with a `ChannelReader<T>`, and a relay
over Redis publish/subscribe so a backend that runs as several instances still
reaches every tab of a user. Reach for this file when the server has something
to say without being asked, when the same user has several tabs open, or when
a long job should report its progress. Declaring a hub, connecting to it and
calling it are in BLUEPRINTS-LiveUpdates-HubsAndClients.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Push to every connection on a fixed beat from a hosted service](#push-to-every-connection-on-a-fixed-beat-from-a-hosted-service)
- [Push from a background service with a message factory the hub's own method shares](#push-from-a-background-service-with-a-message-factory-the-hubs-own-method-shares)
- [Push at irregular intervals from shared state the hub can also read](#push-at-irregular-intervals-from-shared-state-the-hub-can-also-read)
- [Broadcast to every signed-in connection from a sign-in hub](#broadcast-to-every-signed-in-connection-from-a-sign-in-hub)
- [Turn every server notification into a toast](#turn-every-server-notification-into-a-toast)
- [Send a hub message with several arguments, or with none](#send-a-hub-message-with-several-arguments-or-with-none)
- [Address every connection of one user](#address-every-connection-of-one-user)
- [Keep per-user state in a hub and tell every tab when it changes](#keep-per-user-state-in-a-hub-and-tell-every-tab-when-it-changes)
- [Send each user their own tick](#send-each-user-their-own-tick)
- [Ignore a late message that would undo a newer state](#ignore-a-late-message-that-would-undo-a-newer-state)
- [Tell a user's other tabs that their data changed, from the REST controllers](#tell-a-users-other-tabs-that-their-data-changed-from-the-rest-controllers)
- [Reload the data a page shows when it changed somewhere else](#reload-the-data-a-page-shows-when-it-changed-somewhere-else)
- [Tell exactly the connections of one sign-in session that it ended](#tell-exactly-the-connections-of-one-sign-in-session-that-it-ended)
- [Sign the page out at once when the session ends in another tab](#sign-the-page-out-at-once-when-the-session-ends-in-another-tab)
- [Join and leave SignalR groups with an ownership check](#join-and-leave-signalr-groups-with-an-ownership-check)
- [Send only to the groups that have listeners](#send-only-to-the-groups-that-have-listeners)
- [Join and leave server groups as the list on screen changes](#join-and-leave-server-groups-as-the-list-on-screen-changes)
- [Stream progress from a hub method and stop when the frontend drops it](#stream-progress-from-a-hub-method-and-stop-when-the-frontend-drops-it)
- [Follow a server stream with a progress bar and cancel it by dropping the task](#follow-a-server-stream-with-a-progress-bar-and-cancel-it-by-dropping-the-task)
- [Stream from a hub with a ChannelReader](#stream-from-a-hub-with-a-channelreader)
- [Relay change notices between backend instances with Redis publish/subscribe](#relay-change-notices-between-backend-instances-with-redis-publishsubscribe)

## Related blueprints

- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - declaring and mapping hubs, the generated hub client, connecting and calling
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the sign-out and password change that end a session in every tab
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the hosted services and singletons behind the senders
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - the Redis connection and key prefix the relay uses
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - resources that load again when a change stamp moves
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - backend tests of users, groups, sessions and streams
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Pushing messages from the server

### Push to every connection on a fixed beat from a hosted service

**When you want this.** The server sends the same message to everyone on a
regular beat, whether or not anyone is connected.

**The shape.** A `BackgroundService` takes `IHubContext<THub, TClient>` and a
`TimeProvider`, and loops on a `PeriodicTimer` built on that time provider,
sending through `Clients.All`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ClockTicker.cs
/// <summary>Sends the world clocks to every connection of <see cref="ClockHub"/> once a second.</summary>
public sealed class ClockTicker : BackgroundService
{
    private readonly IHubContext<ClockHub, IClockClient> _hub;
    private readonly TimeProvider _time;

    /// <summary>Creates the ticker.</summary>
    /// <param name="hub">The hub's connections.</param>
    /// <param name="time">The clock.</param>
    public ClockTicker(IHubContext<ClockHub, IClockClient> hub, TimeProvider time)
    {
        _hub = hub;
        _time = time;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), _time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await _hub.Clients.All.Tick(WorldClock.At(_time.GetUtcNow()));
        }
    }
}
```

**Watch for.** `WaitForNextTickAsync(stoppingToken)` ends the loop when the
host stops. The timer is built on the injected `TimeProvider` (see "Inject
TimeProvider into hubs and their senders" in
BLUEPRINTS-LiveUpdates-HubsAndClients.md).

### Push from a background service with a message factory the hub's own method shares

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Hubs/ClockTicker.cs`, `ActivityTicker.cs`, `NotificationTicker.cs`

**When you want this.** The server sends something on a schedule - a clock, a
heartbeat, progress - to every page, whether or not a page asked.

**The shape.** A `BackgroundService` registered with `AddHostedService` takes
`IHubContext<ClockHub, IClockClient>` in its constructor and, on a
`PeriodicTimer`, calls the typed `Clients.All.Tick(...)`. The message factory
is a public static method so the hub's own `Now` method builds the same
message.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Hubs/ClockTicker.cs
/// <summary>Sends the server's time to every page connected to the clock hub, once a second.</summary>
public sealed class ClockTicker : BackgroundService
{
    private readonly IHubContext<ClockHub, IClockClient> _hub;

    /// <summary>Creates the ticker.</summary>
    /// <param name="hub">The clock hub.</param>
    public ClockTicker(IHubContext<ClockHub, IClockClient> hub)
    {
        _hub = hub;
    }

    /// <summary>The message for a moment.</summary>
    /// <param name="now">The moment.</param>
    /// <param name="tick">The number of the tick.</param>
    /// <returns>The message.</returns>
    public static ServerClock Read(DateTimeOffset now, long tick)
        => new ServerClock { UtcTime = now.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture), Tick = tick };

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        long tick = 0;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await _hub.Clients.All.Tick(Read(DateTimeOffset.UtcNow, ++tick));
        }
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs
        builder.Services.AddHostedService<ClockTicker>();
```

**Watch for.**
- The message is a `[WireRequired]` contract class (`ServerClock`), so the
  generated Rust model has plain, non-optional fields.
- This ticker reads the wall clock directly; WorkSite's tickers take an
  injected `TimeProvider` instead (see "Push to every connection on a fixed
  beat from a hosted service" and "Inject TimeProvider into hubs and their
  senders" in BLUEPRINTS-LiveUpdates-HubsAndClients.md).

### Push at irregular intervals from shared state the hub can also read

**Also seen in.** `samples/WorkSite/frontend/src/live/activity.rs`

**When you want this.** A live figure changes now and then; the hub pushes
each change, and a page that just connected asks for the current value.

**The shape.** A singleton holds the figures behind a lock and offers a
snapshot (`Current`) and a step (`Advance`). The hub's method answers the
snapshot; a hosted service waits a random interval (through the injected
`TimeProvider`), advances the figures and sends them to everyone.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ActivityFeed.cs
/// <summary>
/// The made-up live figures of the home page: they start from a value that depends on the time
/// of day and are nudged upward a little at a time.
/// </summary>
public sealed class ActivityFeed
{
    private readonly object _gate = new();
    private readonly Random _random;
    private decimal _hours;
    private int _people;
    private int _entries;

    /// <summary>Creates the feed.</summary>
    /// <param name="time">The clock the starting values are taken from.</param>
    public ActivityFeed(TimeProvider time)
        : this(time.GetUtcNow(), new Random())
    {
    }

    /// <summary>Creates the feed from a given instant and source of made-up values.</summary>
    /// <param name="now">The instant the starting values are taken from.</param>
    /// <param name="random">The source of the made-up changes.</param>
    public ActivityFeed(DateTimeOffset now, Random random)
    {
        _random = random;
        var minutes = (int)now.TimeOfDay.TotalMinutes;
        _hours = Math.Round(120m + (minutes * 1.85m), 2);
        _entries = 60 + (minutes * 2 / 3);
        _people = 40 + (minutes % 37);
    }

    /// <summary>The figures as they are now.</summary>
    public ActivityStats Current
    {
        get
        {
            lock (_gate)
            {
                return Snapshot();
            }
        }
    }

    /// <summary>Moves the figures on a little and returns them.</summary>
    /// <returns>The new figures.</returns>
    public ActivityStats Advance()
    {
        lock (_gate)
        {
            _hours += Math.Round((decimal)_random.Next(25, 300) / 100m, 2);
            _entries += _random.Next(1, 4);
            _people = Math.Clamp(_people + _random.Next(-2, 4), 12, 180);
            return Snapshot();
        }
    }

    private ActivityStats Snapshot()
        => new() { HoursLoggedToday = _hours, PeopleTrackingNow = _people, EntriesToday = _entries };
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ActivityTicker.cs
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(1500, 5000)), _time, stoppingToken);
            await _hub.Clients.All.Stats(_feed.Advance());
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ActivityHub.cs
    /// <summary>The figures right now, so a page can show them before the next change arrives.</summary>
    /// <returns>The current figures.</returns>
    public ActivityStats Current() => _feed.Current;
```

**Watch for.** The figures are made up and the pages say so; what to copy is
the arrangement - one shared, locked object, a snapshot for "now" and a sender
for changes.

### Broadcast to every signed-in connection from a sign-in hub

**Also seen in.** `samples/WorkSite/frontend/src/live/notifications.rs`

**When you want this.** A message for everyone who is signed in (here:
made-up reminders shown as toasts), not for visitors.

**The shape.** An empty `[Authorize]` hub; a hosted service sends through
`Clients.All` of that hub. Since only signed-in connections can connect,
`All` is every signed-in connection.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/NotificationsHub.cs
/// <summary>
/// Reminders for the signed-in user, shown as toasts. They are made up and sent at irregular
/// intervals by <see cref="NotificationTicker"/>; the frontend calls nothing here. Needs sign-in.
/// </summary>
[WireHub("/api/hubs/notifications")]
[Authorize]
public sealed class NotificationsHub : Hub<INotificationsClient>
{
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/NotificationTicker.cs
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var number = Random.Shared.Next(Reminders.Length);
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(Random.Shared.Next(20, 46)), _time, stoppingToken);
            await _hub.Clients.All.Notify(Reminder(number++, _time.GetUtcNow()));
        }
    }
```

**Watch for.** Each message carries its own id, from `Guid.CreateVersion7()`
(see `NotificationTicker.Reminder`), even when its text repeats.

**See also.** "Turn every server notification into a toast" for the page's
side.

### Turn every server notification into a toast

**When you want this.** The server pushes notices (an invoice sent, a nearly
full week) and the page should show them the way it shows its own notices.

**The shape.** A pure mapping from the generated `NotificationKind` to the
application's `ToastKind`, and a `toast_for` function the hub handler calls.
The handler is registered in `use_app_hubs` (see "Hold the signed-in
application's hubs in its frame while someone is signed in" in
BLUEPRINTS-LiveUpdates-HubsAndClients.md) and writes to
the global toast list.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/notifications.rs
//! Notifications: every `Notify` message from `NotificationsHub` becomes a toast. (The backend
//! sends made-up notices now and then, to show the feature.)

use crate::api::models::{Notification, NotificationKind};
use crate::state::toast::ToastKind;

/// The toast a notification is shown as.
pub fn toast_kind(kind: NotificationKind) -> ToastKind {
    match kind {
        NotificationKind::Info => ToastKind::Info,
        NotificationKind::Success => ToastKind::Success,
        NotificationKind::Warning => ToastKind::Warning,
    }
}

/// The kind and text of the toast for `notification`.
pub fn toast_for(notification: Notification) -> (ToastKind, String) {
    (toast_kind(notification.kind), notification.message)
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/app_hubs.rs
    use_subscription(|| {
        notifications.on_notify(|notification: Notification| {
            let (kind, message) = toast_for(notification);
            toast::show(kind, message);
        })
    });
```

**Watch for.** The backend writes this enum as its number; the test pushes
`"kind": 2` and checks it decodes (see "Test hub handling natively with the
fake hub" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

**See also.** "Broadcast to every signed-in connection from a sign-in hub"
for the sender.

### Send a hub message with several arguments, or with none

**When you want this.** A message that is naturally two values (who arrived,
and the headcount now), or a bare signal (the board was cleared), without
wrapping them in a class.

**The shape.** The client interface's method takes the arguments as they are.
The generator writes a struct `<Hub><Message>Args` for a message with several
arguments, and hands `()` for one with none. `Clients.Others` reaches every
connection but the caller's (who has the method's answer instead);
`Clients.All` reaches the caller too.

**Code.**

```csharp
// Pattern
/// <summary>What the site board hub sends.</summary>
[WireRequired]
public interface ISiteBoardClient
{
    /// <summary>Someone checked in on site (sent to everyone but the caller).</summary>
    /// <param name="name">Who arrived.</param>
    /// <param name="headcount">How many people are on site now.</param>
    /// <returns>A task that completes when sent.</returns>
    Task CheckedIn(string name, int headcount);

    /// <summary>The board was cleared at the end of the day (sent to everyone).</summary>
    /// <returns>A task that completes when sent.</returns>
    Task BoardCleared();
}
```

```csharp
// Pattern
public async Task<int> CheckIn(string name)
{
    var text = (name ?? string.Empty).Trim();
    if (text.Length == 0 || text.Length > 80)
    {
        throw new HubException("Enter the name of the person arriving (at most 80 characters).");
    }

    var headcount = _board.CheckIn(new CrewMember { Name = text, ArrivedAt = _time.GetUtcNow() });
    await Clients.Others.CheckedIn(text, headcount);
    return headcount;
}

// ...

public async Task Clear()
{
    _board.Clear();
    await Clients.All.BoardCleared();
}
```

What the generator writes in hubs.rs:

```rust
// Pattern
/// The arguments of the `CheckedIn` message of `SiteBoardHub`.
#[derive(Clone, Debug, PartialEq)]
pub struct SiteBoardHubCheckedInArgs {
    pub name: String,
    pub headcount: i32,
}
// ...
    pub fn on_checked_in(&self, handler: impl Fn(SiteBoardHubCheckedInArgs) + 'static) -> Subscription {
    // ...
    pub fn on_board_cleared(&self, handler: impl Fn(()) + 'static) -> Subscription {
```

The page keeps its decisions in a plain type and registers both handlers while
mounted:

```rust
// Pattern
impl Board {
    /// Someone else checked in.
    pub fn checked_in(&mut self, message: SiteBoardHubCheckedInArgs) {
        self.arrivals.push(message.name);
        self.headcount = message.headcount;
    }

    /// The board was cleared.
    pub fn cleared(&mut self) {
        *self = Board::default();
    }
}

/// The board, kept up to date while the component is mounted.
#[component]
pub fn SiteBoardPanel() -> Element {
    let hub = SiteBoardHub::use_hub();
    let board = use_signal(Board::default);
    use_subscription(|| {
        (
            hub.on_checked_in(move |message| {
                let mut board = board;
                board.write().checked_in(message);
            }),
            hub.on_board_cleared(move |()| {
                let mut board = board;
                board.write().cleared();
            }),
        )
    });
    let board = board.read();
    rsx! {
        section { "aria-label": "Site board",
            p { "On site: {board.headcount}" }
            ul { for name in board.arrivals.iter() { li { "{name}" } } }
        }
    }
}
```

```rust
// Pattern
#[test]
fn messages_with_two_arguments_and_with_none_reach_the_board() {
    let fake = FakeHub::install(&SITE_BOARD_HUB);
    let hub = SiteBoardHub::connect();
    let board = Rc::new(RefCell::new(Board::default()));
    let (arrived, cleared) = (board.clone(), board.clone());
    let _subscriptions = (
        hub.on_checked_in(move |message| arrived.borrow_mut().checked_in(message)),
        hub.on_board_cleared(move |()| cleared.borrow_mut().cleared()),
    );
    settle();
    fake.push("CheckedIn", vec![json!("Ana"), json!(3)]);
    assert_eq!(*board.borrow(), Board { arrivals: vec!["Ana".into()], headcount: 3 });
    fake.push("BoardCleared", vec![]);
    assert_eq!(*board.borrow(), Board::default());
}
```

**Watch for.** The caller of `CheckIn` does not get its own `CheckedIn`
(`Clients.Others`); a page that wants every arrival in one list adds its own
from the method's answer. `use_board_cleared()` is a `ReadSignal<Option<()>>`:
it says only that a clear has happened, not how many. Arguments are decoded by
position; a message whose arguments do not decode is dropped, not delivered.

**See also.** "Declare a public hub that answers once and pushes a message"
in BLUEPRINTS-LiveUpdates-HubsAndClients.md for the one-argument form every
application in this repository uses.

## One user's connections and tabs

### Address every connection of one user

**When you want this.** A user may have several tabs (and browsers) open; a
message about their data must reach all of their connections and no one
else's.

**The shape.** An `IUserIdProvider` returns the access token's user id claim
for each connection; a static helper formats a `Guid` the same way everywhere,
so senders call `Clients.User(HubUserIdProvider.IdOf(userId))`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/HubUserIdProvider.cs
/// <summary>
/// Tells SignalR which user a connection belongs to (the access token's user id), so that a
/// message can be sent to every connection of one user.
/// </summary>
public sealed class HubUserIdProvider : IUserIdProvider
{
    /// <summary>A user id in the form SignalR addresses users by.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The id as text.</returns>
    public static string IdOf(Guid userId) => userId.ToString("D");

    /// <inheritdoc />
    public string GetUserId(HubConnectionContext connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var userId = AuthClaims.TryGetGuid(connection.User, AuthClaims.UserId);
        return userId.HasValue ? IdOf(userId.Value) : null;
    }
}
```

It is registered once, in `AddWorkSiteHubs`:
`services.AddSingleton<IUserIdProvider, HubUserIdProvider>();`.

**Watch for.** A connection without a valid user id gets `null`, so it is in
no user's set; only `[Authorize]` hubs address users.

### Keep per-user state in a hub and tell every tab when it changes

**Also seen in.** `samples/WorkSite/frontend/src/live/timer.rs`; `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/TimerHubTests.cs`

**When you want this.** A user starts something in one tab (a running timer)
and every tab must agree on its state at once; stopping it creates a real
record.

**The shape.** A singleton store keyed by user id. The `[Authorize]` hub reads
the user id from `Context.User`; `Start` checks the project with that id,
stores the timer and sends `TimerChanged` to all the user's connections;
`Stop` removes the timer, records a time entry through the repository, sends
`TimerChanged` with the "not running" state, and sends the REST side's
data-changed notice; `Discard` clears without recording. Each method returns
its result to the caller as well.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/TimerHub.cs
    private Guid UserId => Context.User.GetUserId();

    /// <summary>The signed-in user's timer as it is now.</summary>
    /// <returns>The timer, or "not running".</returns>
    public TimerState Get() => _timers.State(UserId, _time.GetUtcNow());

    /// <summary>Starts a timer on one of the user's projects, replacing a timer that is already running.</summary>
    /// <param name="projectId">The project.</param>
    /// <param name="description">What is being worked on; may be empty.</param>
    /// <returns>The timer.</returns>
    /// <exception cref="HubException">The project is not the user's, or is archived.</exception>
    public async Task<TimerState> Start(Guid projectId, string description)
    {
        var userId = UserId;
        var project = await _projects.GetAsync(userId, projectId, Context.ConnectionAborted);
        if (project == null)
        {
            throw new HubException("Choose one of your projects.");
        }

        if (project.IsArchived)
        {
            throw new HubException("This project is archived. Choose another project.");
        }

        var text = (description ?? string.Empty).Trim();
        if (text.Length > InputRules.MaxEntryDescriptionLength)
        {
            throw new HubException($"The description can be at most {InputRules.MaxEntryDescriptionLength} characters.");
        }

        _timers.Start(userId, new RunningTimer
        {
            ProjectId = project.Id,
            ProjectName = project.Name,
            ClientName = project.ClientName,
            IsBillable = project.IsBillable,
            Description = text,
            StartedAt = _time.GetUtcNow(),
        });
        var state = _timers.State(userId, _time.GetUtcNow());
        await Clients.User(HubUserIdProvider.IdOf(userId)).TimerChanged(state);
        return state;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/TimerHub.cs
    /// <summary>
    /// Stops the timer and records the elapsed time as a time entry dated today (UTC). The hours
    /// are rounded to two decimals, with a minimum of 0.01.
    /// </summary>
    /// <returns>The new time entry.</returns>
    /// <exception cref="HubException">No timer is running.</exception>
    public async Task<TimeEntry> Stop()
    {
        var userId = UserId;
        var timer = _timers.Remove(userId);
        if (timer == null)
        {
            throw new HubException("No timer is running.");
        }

        var now = _time.GetUtcNow();
        var hours = Math.Clamp(Math.Round((decimal)(now - timer.StartedAt).TotalHours, 2, MidpointRounding.AwayFromZero), 0.01m, 24m);
        TimeEntry entry;
        try
        {
            entry = await _entries.CreateAsync(userId, new TimeEntryInput
            {
                ProjectId = timer.ProjectId,
                WorkDate = DateOnly.FromDateTime(now.UtcDateTime),
                Hours = hours,
                Description = timer.Description,
                IsBillable = timer.IsBillable,
            }, Context.ConnectionAborted);
        }
        catch (ReferenceNotFoundException)
        {
            throw new HubException("The project no longer exists, so the time could not be recorded.");
        }

        await Clients.User(HubUserIdProvider.IdOf(userId)).TimerChanged(new TimerState());
        await _changes.NotifyAsync(userId, ChangedEntity.TimeEntry, ChangeKind.Created, entry.Id);
        return entry;
    }

    /// <summary>Stops the timer without recording anything. Does nothing when no timer is running.</summary>
    /// <returns>A task that completes when every tab has been told.</returns>
    public async Task Discard()
    {
        var userId = UserId;
        _timers.Remove(userId);
        await Clients.User(HubUserIdProvider.IdOf(userId)).TimerChanged(new TimerState());
    }
```

What the generator writes for these methods and the message (generated
code): a method returning `Task<T>` answers `Result<T, HubError>`, one
returning `Task` answers `Result<(), HubError>`.

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/hubs.rs
    /// Calls `Start` and waits for its answer.
    pub async fn start(&self, project_id: &str, description: &str) -> Result<TimerState, HubError> {
        self.connection.invoke("Start", vec![to_arg(&project_id), to_arg(&description)]).await
    }

    /// Calls `Stop` and waits for its answer.
    pub async fn stop(&self) -> Result<TimeEntry, HubError> {
        self.connection.invoke("Stop", Vec::new()).await
    }

    /// Calls `Discard` and waits for its answer.
    pub async fn discard(&self) -> Result<(), HubError> {
        self.connection.invoke("Discard", Vec::new()).await
    }
    // ...
    /// Runs `handler` each time the hub sends `TimerChanged`, until the returned subscription is dropped.
    pub fn on_timer_changed(&self, handler: impl Fn(TimerState) + 'static) -> Subscription {
        self.connection.on("TimerChanged", move |args| {
            if let Some(message) = decode_timer_hub_timer_changed(args) {
                handler(message);
            }
        })
    }
```

The store of running timers, one per user:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/RunningTimers.cs
/// <summary>
/// The timers that are running, one at most per user. They are kept in memory: a restart of the
/// backend forgets them, which is acceptable for a demonstration.
/// </summary>
public sealed class RunningTimers
{
    private readonly ConcurrentDictionary<Guid, RunningTimer> _timers = new();

    /// <summary>The users who have a timer running.</summary>
    public IReadOnlyCollection<Guid> Users => _timers.Keys.ToList();

    /// <summary>Starts (or restarts) a user's timer.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="timer">The timer.</param>
    public void Start(Guid userId, RunningTimer timer) => _timers[userId] = timer;

    /// <summary>A user's running timer, or null.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The timer, or null when none is running.</returns>
    public RunningTimer Get(Guid userId) => _timers.TryGetValue(userId, out var timer) ? timer : null;

    /// <summary>Removes a user's timer.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The timer that was running, or null.</returns>
    public RunningTimer Remove(Guid userId) => _timers.TryRemove(userId, out var timer) ? timer : null;

    /// <summary>A user's timer as it is sent to the frontend.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The state; "not running" when the user has no timer.</returns>
    public TimerState State(Guid userId, DateTimeOffset now)
    {
        var timer = Get(userId);
        if (timer == null)
        {
            return new TimerState();
        }

        return new TimerState
        {
            IsRunning = true,
            ProjectId = timer.ProjectId,
            ProjectName = timer.ProjectName,
            ClientName = timer.ClientName,
            Description = timer.Description,
            StartedAt = timer.StartedAt.UtcDateTime,
            ElapsedSeconds = Math.Max(0, (int)(now - timer.StartedAt).TotalSeconds),
        };
    }
}
```

**Watch for.**
- `Context.ConnectionAborted` is the cancellation token for repository work
  inside a hub method.
- The state sent to the frontend is a wire class (`TimerState`, in
  WorkSite.Core); the stored `RunningTimer` is the server's own and never
  crosses the wire.
- The hub validates the same way the REST action does (description length
  from `InputRules`) and refuses with `HubException`.
- `Clients.User` needs the backend to say which user a connection belongs to
  (see "Address every connection of one user").

**See also.** "Share one hub and its state with the pages inside a layout
through context" and "Drive a server-side action from hub calls with a busy
flag and a toast" in BLUEPRINTS-LiveUpdates-HubsAndClients.md for the page's
side; "Send each user their own tick" for
the `Tick` sender; "Ignore a late message that would undo a newer state".

### Send each user their own tick

**When you want this.** A per-user value changes every second (the elapsed
time of a running timer) and only that user's connections should get it.

**The shape.** A hosted service loops on a one-second `PeriodicTimer`, walks
the users that have state, and sends each one's state to
`Clients.User(...)`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/TimerTicker.cs
/// <summary>Sends each running timer to every connection of its user once a second.</summary>
public sealed class TimerTicker : BackgroundService
{
    private readonly IHubContext<TimerHub, ITimerClient> _hub;
    private readonly RunningTimers _timers;
    private readonly TimeProvider _time;

    /// <summary>Creates the ticker.</summary>
    /// <param name="hub">The hub's connections.</param>
    /// <param name="timers">The running timers.</param>
    /// <param name="time">The clock.</param>
    public TimerTicker(IHubContext<TimerHub, ITimerClient> hub, RunningTimers timers, TimeProvider time)
    {
        _hub = hub;
        _timers = timers;
        _time = time;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), _time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = _time.GetUtcNow();
            foreach (var userId in _timers.Users)
            {
                var state = _timers.State(userId, now);
                if (state.IsRunning)
                {
                    await _hub.Clients.User(HubUserIdProvider.IdOf(userId)).Tick(state);
                }
            }
        }
    }
}
```

### Ignore a late message that would undo a newer state

**When you want this.** The server sends a tick every second while a timer
runs and a separate message when it starts or stops. A tick already in flight
when the user stops the timer must not bring the old timer back.

**The shape.** A plain model type with an `apply(update)` method. A change
message always replaces the state; a tick replaces it only when it is the same
running timer (same start time) or when the page knows nothing yet. Native
tests pin both cases.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
/// A message from the hub about the timer.
#[derive(Clone, Debug, PartialEq)]
pub enum TimerUpdate {
    /// The once-a-second `Tick` of a running timer.
    Tick(TimerState),
    /// The timer started or stopped (`TimerChanged`, or the answer to a call this page made).
    Changed(TimerState),
}

/// What this page knows about the user's timer.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct TimerModel {
    state: Option<TimerState>,
}

impl TimerModel {
    pub fn apply(&mut self, update: TimerUpdate) {
        match update {
            TimerUpdate::Changed(state) => self.state = Some(state),
            // A tick only moves the timer this page already shows: one that arrives just after
            // a stop must not bring the old timer back.
            TimerUpdate::Tick(state) => {
                let same_timer = match &self.state {
                    None => true,
                    Some(current) => current.is_running && state.is_running && current.started_at == state.started_at,
                };
                if same_timer {
                    self.state = Some(state);
                }
            }
        }
    }

    /// The timer, while one is running.
    pub fn running(&self) -> Option<&TimerState> {
        self.state.as_ref().filter(|state| state.is_running)
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
    #[test]
    fn a_late_tick_after_a_stop_is_ignored() {
        let mut model = TimerModel::default();
        model.apply(TimerUpdate::Changed(running("2026-11-18T09:00:00Z", 60)));
        model.apply(TimerUpdate::Changed(TimerState::default()));
        model.apply(TimerUpdate::Tick(running("2026-11-18T09:00:00Z", 61)));
        assert_eq!(model.running(), None);
    }

    #[test]
    fn a_tick_from_another_timer_waits_for_its_change_message() {
        let mut model = TimerModel::default();
        model.apply(TimerUpdate::Changed(running("2026-11-18T09:00:00Z", 60)));
        model.apply(TimerUpdate::Tick(running("2026-11-18T10:00:00Z", 1)));
        assert_eq!(model.running().map(|s| s.elapsed_seconds), Some(60));
        // Before the page knows anything, any tick is the best information there is.
        let mut fresh = TimerModel::default();
        fresh.apply(TimerUpdate::Tick(running("2026-11-18T10:00:00Z", 1)));
        assert!(fresh.running().is_some());
    }
```

### Tell a user's other tabs that their data changed, from the REST controllers

**Also seen in.** `samples/WorkSite/frontend/src/live/changes.rs`; `samples/WorkSite/backend/WorkSite.Api/Hubs/NotificationsHub.cs` and `SessionHub.cs` (the other hubs the frontend only listens to); `samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs`, `ProjectsController.cs`, `TimeEntriesController.cs`

**When you want this.** A change made through the REST API in one tab should
make the user's other tabs refresh the lists it affects.

**The shape.** An `[Authorize]` hub with no methods - the frontend only
listens - and a client interface with one message. A singleton notifier over
`IHubContext<ChangesHub, IChangesClient>` sends a `DataChange` (which kind of
record, what happened, its id) to every connection of the user. Each
controller takes the notifier and calls it after a successful change.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ChangesHub.cs
/// <summary>
/// Data-changed notices: when a client, project or time entry is created, changed or deleted,
/// every connection of that user is told, so other open tabs can refresh. Needs sign-in. The
/// notices are sent by <see cref="ChangeNotifier"/>; the frontend calls nothing here.
/// </summary>
[WireHub("/api/hubs/changes")]
[Authorize]
public sealed class ChangesHub : Hub<IChangesClient>
{
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/IChangesClient.cs
/// <summary>What the data-changed hub sends to every connection of the user whose data changed.</summary>
[WireRequired]
public interface IChangesClient
{
    /// <summary>Sent after a client, project or time entry is created, changed or deleted.</summary>
    /// <param name="change">What changed.</param>
    /// <returns>A task that completes when the message is sent.</returns>
    Task Changed(DataChange change);
}
```

For a hub with no methods the generated type has only the connection, its
state and the message functions (generated code):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/hubs.rs
    /// Runs `handler` each time the hub sends `Changed`, until the returned subscription is dropped.
    pub fn on_changed(&self, handler: impl Fn(DataChange) + 'static) -> Subscription {
        self.connection.on("Changed", move |args| {
            if let Some(message) = decode_changes_hub_changed(args) {
                handler(message);
            }
        })
    }

    /// A hook: the most recent `Changed` message, or `None` before the first arrives. It
    /// holds the hub's connection for as long as the calling component is mounted.
    pub fn use_changed() -> ReadSignal<Option<DataChange>> {
        signalr::use_hub_message(&CHANGES_HUB, "Changed", decode_changes_hub_changed)
    }
```

The notifier the controllers call:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ChangeNotifier.cs
/// <summary>Tells a user's connections that one of their records changed.</summary>
public sealed class ChangeNotifier
{
    private readonly IHubContext<ChangesHub, IChangesClient> _hub;

    /// <summary>Creates the notifier.</summary>
    /// <param name="hub">The hub's connections.</param>
    public ChangeNotifier(IHubContext<ChangesHub, IChangesClient> hub)
    {
        _hub = hub;
    }

    /// <summary>Sends a data-changed notice to every connection of a user.</summary>
    /// <param name="userId">The user whose data changed.</param>
    /// <param name="entity">The kind of record.</param>
    /// <param name="kind">What happened to it.</param>
    /// <param name="id">The record's id.</param>
    /// <returns>A task that completes when the notice is sent.</returns>
    public Task NotifyAsync(Guid userId, ChangedEntity entity, ChangeKind kind, Guid id)
        => _hub.Clients.User(HubUserIdProvider.IdOf(userId)).Changed(new DataChange { Entity = entity, Kind = kind, Id = id });
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs
        try
        {
            var client = await _clients.CreateAsync(CurrentUserId, input, cancellationToken);
            await _changes.NotifyAsync(CurrentUserId, ChangedEntity.Client, ChangeKind.Created, client.Id);
            return Created($"/api/clients/{client.Id}", client);
        }
```

**Watch for.**
- The notice also reaches the tab that made the change; the frontend decides
  what to reload.
- An empty hub still needs `[WireHub]`, `[Authorize]` and a client interface,
  and must be mapped, or the frontend has nothing to connect to.

**See also.** "Reload the data a page shows when it changed somewhere else"
for the page's side, which treats a reconnect as a change to everything;
"Relay change notices between backend instances with Redis
publish/subscribe" for a backend that runs as several instances.

### Reload the data a page shows when it changed somewhere else

**Also seen in.** every signed-in page's `use_resource` (`src/pages/app/*.rs`)

**When you want this.** The same account is open in two tabs, or a server-side
action (stopping the timer) creates data: every page showing data built from
the changed kind of item should load it again, and nothing else should.

**The shape.** The changes hub sends `Changed` with the kind of item. A
global `ChangeStamps` signal keeps one counter per kind; a reconnect bumps all
of them (changes may have been missed). Each list a page loads names the kinds
it is built from (constants such as `TIME_ENTRIES`), and the page reads their
combined stamp inside its `use_resource` through `use_change_stamp`, so the
resource runs again exactly when one of them changes. Code that changes data
itself can also call `changes::note`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/changes.rs
//! Reloading data that changed somewhere else (another tab, the running timer): `ChangesHub`
//! sends a `Changed` message for every client, project or time entry the user's account
//! creates, updates or deletes, and the pages showing data built from that kind of item load it
//! again.
//!
//! The app keeps one counter per kind of item ([`ChangeStamps`]). Each list or summary a page
//! loads names the kinds it is built from (the constants below) and reads their combined stamp
//! inside its `use_resource`, so the resource runs again exactly when one of them changes.

use std::rc::Rc;

use codebrix_webplatform::signalr::Subscription;
use dioxus::prelude::*;

use crate::api::models::{ChangedEntity, DataChange};
use crate::generated::hubs::ChangesHub;

/// Clients with their project counts and hours (the clients page).
pub const CLIENTS_WITH_TOTALS: &[ChangedEntity] = &[ChangedEntity::Client, ChangedEntity::Project, ChangedEntity::TimeEntry];
/// The clients a filter or a form offers.
pub const CLIENT_CHOICES: &[ChangedEntity] = &[ChangedEntity::Client];
/// Projects with their client's name and their hours (the projects page).
pub const PROJECTS_WITH_TOTALS: &[ChangedEntity] = &[ChangedEntity::Project, ChangedEntity::Client, ChangedEntity::TimeEntry];
/// The projects a filter or a form offers, named with their client (archiving a client also
/// takes its projects off the active list).
pub const PROJECT_CHOICES: &[ChangedEntity] = &[ChangedEntity::Project, ChangedEntity::Client];
/// Time entries, which show their project's and their client's name (the time log).
pub const TIME_ENTRIES: &[ChangedEntity] = &[ChangedEntity::TimeEntry, ChangedEntity::Project, ChangedEntity::Client];
/// Totals worked out from the entries, by client and project (the dashboard, the reports).
pub const SUMMARIES: &[ChangedEntity] = &[ChangedEntity::TimeEntry, ChangedEntity::Project, ChangedEntity::Client];

/// What the changes hub reported.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ChangeNote {
    /// One item of this kind changed.
    One(ChangedEntity),
    /// The connection was lost for a while, so changes may have been missed: anything may be stale.
    All,
}

/// How many changes of each kind this page has heard of.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct ChangeStamps {
    clients: u64,
    projects: u64,
    time_entries: u64,
}

impl ChangeStamps {
    pub fn apply(&mut self, note: ChangeNote) {
        match note {
            ChangeNote::One(entity) => self.record(entity),
            ChangeNote::All => {
                for entity in ChangedEntity::ALL {
                    self.record(entity);
                }
            }
        }
    }

    fn record(&mut self, entity: ChangedEntity) {
        let counter = match entity {
            ChangedEntity::Client => &mut self.clients,
            ChangedEntity::Project => &mut self.projects,
            ChangedEntity::TimeEntry => &mut self.time_entries,
        };
        *counter = counter.wrapping_add(1);
    }

    /// A number that changes whenever an item of one of these kinds changes.
    pub fn stamp(&self, built_from: &[ChangedEntity]) -> u64 {
        ChangedEntity::ALL
            .iter()
            .filter(|entity| built_from.contains(entity))
            .map(|entity| match entity {
                ChangedEntity::Client => self.clients,
                ChangedEntity::Project => self.projects,
                ChangedEntity::TimeEntry => self.time_entries,
            })
            .fold(0u64, u64::wrapping_add)
    }
}

pub static CHANGE_STAMPS: GlobalSignal<ChangeStamps> = Signal::global(ChangeStamps::default);

/// Records a change; the pages showing data built from it load it again.
pub fn note(change: ChangeNote) {
    CHANGE_STAMPS.write().apply(change);
}

/// A hook: the combined stamp of `built_from`, for a `use_resource` to read so that it runs again
/// when data of one of those kinds changes.
pub fn use_change_stamp(built_from: &'static [ChangedEntity]) -> Memo<u64> {
    use_memo(move || CHANGE_STAMPS.read().stamp(built_from))
}

/// Passes every `Changed` message, and every reconnect, to `on_note` until the subscriptions are
/// dropped.
pub fn follow(hub: &ChangesHub, on_note: impl Fn(ChangeNote) + 'static) -> [Subscription; 2] {
    let on_note = Rc::new(on_note);
    let on_change = on_note.clone();
    [
        hub.on_changed(move |change: DataChange| on_change(ChangeNote::One(change.entity))),
        hub.connection().on_reconnected(move || on_note(ChangeNote::All)),
    ]
}
```

How a page uses it:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
    // Loads again when clients, their projects or their hours change elsewhere.
    let changes = use_change_stamp(CLIENTS_WITH_TOTALS);
    let mut clients = use_resource(move || {
        let _ = changes();
        let archived = show_archived();
        async move { api::clients::list(Some(archived)).await }
    });
```

**Watch for.**
- The stamp is a sum of counters, so it moves on every relevant change even
  when kinds alternate (a test checks it).
- `on_reconnected` is on the hub's connection (`hub.connection()`), not on the
  generated hub type.
- An unknown entity in a message is ignored by the generated decoder (a test
  pushes `"Nonsense"`).
- A handler that captures the generated hub type or a `HubConnection` holds a
  share of the connection, which then never closes; capture a `Weak` instead
  (see "Join and leave server groups as the list on screen changes").

**See also.** "Tell a user's other tabs that their data changed, from the
REST controllers" for the sender; "Test hub handling natively with the fake
hub" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md.

### Tell exactly the connections of one sign-in session that it ended

**Also seen in.** `samples/WorkSite/frontend/src/live/app_hubs.rs`; `samples/WorkSite/frontend/src/state/session.rs`; `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/SessionHubTests.cs`

**When you want this.** After a sign-out (or a password change in another
browser), every page still open on the ended session should sign out at once,
while other sessions of the same user stay signed in.

**The shape.** An empty `[Authorize]` hub records, in `OnConnectedAsync`,
which user and session each connection belongs to (from the token's claims)
and forgets it in `OnDisconnectedAsync`. A singleton notifier picks the
connection ids - those of one session, or all of a user's but one session's -
and sends `Ended` with the reason through `Clients.Clients(ids)`. The auth
actions call it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/SessionHub.cs
/// <summary>
/// Session-ended notices: when the user signs out, or changes their password in another browser,
/// the pages still open on the ended session are told and sign out at once. The notices are sent
/// by <see cref="SessionNotifier"/>; the frontend calls nothing here. Needs sign-in.
/// </summary>
[WireHub("/api/hubs/session")]
[Authorize]
public sealed class SessionHub : Hub<ISessionClient>
{
    private readonly SessionConnections _connections;

    /// <summary>Creates the hub.</summary>
    /// <param name="connections">Which session each connection belongs to.</param>
    public SessionHub(SessionConnections connections)
    {
        _connections = connections;
    }

    /// <inheritdoc />
    public override Task OnConnectedAsync()
    {
        var sessionId = Context.User.GetSessionId();
        if (sessionId.HasValue)
        {
            _connections.Add(Context.ConnectionId, Context.User.GetUserId(), sessionId.Value);
        }

        return base.OnConnectedAsync();
    }

    /// <inheritdoc />
    public override Task OnDisconnectedAsync(Exception exception)
    {
        _connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/SessionConnections.cs
/// <summary>Which sign-in session each connection of the session hub belongs to.</summary>
public sealed class SessionConnections
{
    private readonly ConcurrentDictionary<string, (Guid UserId, Guid SessionId)> _connections = new(StringComparer.Ordinal);

    /// <summary>Records a new connection.</summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="userId">The signed-in user.</param>
    /// <param name="sessionId">The sign-in session.</param>
    public void Add(string connectionId, Guid userId, Guid sessionId) => _connections[connectionId] = (userId, sessionId);

    /// <summary>Forgets a connection that has closed.</summary>
    /// <param name="connectionId">The connection.</param>
    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    /// <summary>The connections of one session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The connection ids.</returns>
    public IReadOnlyList<string> OfSession(Guid sessionId)
        => _connections.Where(c => c.Value.SessionId == sessionId).Select(c => c.Key).ToList();

    /// <summary>The connections of a user that belong to any session but one.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="keepSessionId">The session to leave out.</param>
    /// <returns>The connection ids.</returns>
    public IReadOnlyList<string> OfUserExcept(Guid userId, Guid keepSessionId)
        => _connections.Where(c => c.Value.UserId == userId && c.Value.SessionId != keepSessionId).Select(c => c.Key).ToList();
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/SessionNotifier.cs
/// <summary>Tells the pages of an ended session to sign out.</summary>
public sealed class SessionNotifier
{
    private readonly IHubContext<SessionHub, ISessionClient> _hub;
    private readonly SessionConnections _connections;

    /// <summary>Creates the notifier.</summary>
    /// <param name="hub">The hub's connections.</param>
    /// <param name="connections">Which session each connection belongs to.</param>
    public SessionNotifier(IHubContext<SessionHub, ISessionClient> hub, SessionConnections connections)
    {
        _hub = hub;
        _connections = connections;
    }

    /// <summary>Tells every page of a session that the user signed out.</summary>
    /// <param name="sessionId">The session that ended.</param>
    /// <returns>A task that completes when the notices are sent.</returns>
    public Task SignedOutAsync(Guid sessionId)
        => SendAsync(_connections.OfSession(sessionId), SessionEndReason.SignedOut);

    /// <summary>Tells the pages of a user's other sessions that the password changed.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="keepSessionId">The session the password was changed from, which stays signed in.</param>
    /// <returns>A task that completes when the notices are sent.</returns>
    public Task PasswordChangedAsync(Guid userId, Guid keepSessionId)
        => SendAsync(_connections.OfUserExcept(userId, keepSessionId), SessionEndReason.PasswordChanged);

    private Task SendAsync(IReadOnlyList<string> connectionIds, SessionEndReason reason)
        => connectionIds.Count == 0
            ? Task.CompletedTask
            : _hub.Clients.Clients(connectionIds).Ended(new SessionEnded { Reason = reason });
}
```

**Watch for.**
- The sign-out action reads the session id BEFORE ending the session, then
  notifies (see "Sign out at once, in every tab of the session" in
  BLUEPRINTS-SecurityAndAuth.md).
- SignalR's users and groups cannot say "this session", so the mapping is the
  application's own.

**See also.** "Sign the page out at once when the session ends in another
tab" for the page's side.

### Sign the page out at once when the session ends in another tab

**Also seen in.** `samples/WorkSite/frontend/src/state/session.rs` (`ended_elsewhere`, `end_notice`)

**When you want this.** The user signs out or changes the password in another
tab, and this tab should stop showing signed-in data immediately, with a
notice saying why.

**The shape.** The session hub sends `Ended` with a reason. `follow_session`
subscribes a handler that passes the reason on; the app hook passes it to
`session::ended_elsewhere`, which shows the notice and signs the page out (the
frame then redirects to sign-in).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/app_hubs.rs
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
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/app_hubs.rs
    #[test]
    fn an_ended_message_passes_on_its_reason() {
        let fake = FakeHub::install(&SESSION_HUB);
        let hub = SessionHub::connect();
        let reasons = Rc::new(RefCell::new(Vec::new()));
        let sink = reasons.clone();
        let _subscription = follow_session(&hub, move |reason| sink.borrow_mut().push(reason));
        settle();
        fake.push("Ended", vec![json!({"reason": "PasswordChanged"})]);
        fake.push("Ended", vec![json!({"reason": "SignedOut"})]);
        fake.push("Ended", vec![json!({"reason": "Unknown"})]);
        assert_eq!(*reasons.borrow(), vec![SessionEndReason::PasswordChanged, SessionEndReason::SignedOut]);
        assert!(session::end_notice(reasons.borrow()[0]).contains("password"));
    }
```

**Watch for.** An unknown reason in the message is dropped by the generated
decoder rather than signing the page out with a wrong sentence (the test's
third push).

**See also.** "Tell exactly the connections of one sign-in session that it
ended" for the sender; "Sign out at once, in every tab of the session" in
BLUEPRINTS-SecurityAndAuth.md.

## Groups

### Join and leave SignalR groups with an ownership check

**Also seen in.** `samples/WorkSite/frontend/src/live/project_feed.rs`; `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ProjectFeedHubTests.cs`

**When you want this.** The frontend subscribes to the feeds of the records it
shows (projects), and must only be able to subscribe to its own.

**The shape.** The hub's `Join(projectId)` looks the project up with the
caller's user id and refuses with `HubException` when it is not theirs, then
adds the connection to the project's SignalR group and records it in a
singleton; `Leave` reverses that; `OnDisconnectedAsync` forgets the
connection. The singleton knows which projects have listeners, which SignalR
groups cannot tell you.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ProjectFeedHub.cs
    /// <summary>Starts sending this connection a project's activity.</summary>
    /// <param name="projectId">One of the user's projects.</param>
    /// <returns>A task that completes when the connection has joined.</returns>
    /// <exception cref="HubException">The project is not the user's.</exception>
    public async Task Join(Guid projectId)
    {
        var project = await _projects.GetAsync(Context.User.GetUserId(), projectId, Context.ConnectionAborted);
        if (project == null)
        {
            throw new HubException("Choose one of your projects.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ProjectFeedGroups.GroupOf(projectId), Context.ConnectionAborted);
        _groups.Join(Context.ConnectionId, projectId, project.Name);
    }

    /// <summary>Stops sending this connection a project's activity. Does nothing if it had not joined.</summary>
    /// <param name="projectId">The project.</param>
    /// <returns>A task that completes when the connection has left.</returns>
    public async Task Leave(Guid projectId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ProjectFeedGroups.GroupOf(projectId), Context.ConnectionAborted);
        _groups.Leave(Context.ConnectionId, projectId);
    }

    /// <inheritdoc />
    public override Task OnDisconnectedAsync(Exception exception)
    {
        _groups.Disconnected(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
```

What the generator writes for the two methods (generated code):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/hubs.rs
    /// Calls `Join` and waits for its answer.
    pub async fn join(&self, project_id: &str) -> Result<(), HubError> {
        self.connection.invoke("Join", vec![to_arg(&project_id)]).await
    }

    /// Calls `Leave` and waits for its answer.
    pub async fn leave(&self, project_id: &str) -> Result<(), HubError> {
        self.connection.invoke("Leave", vec![to_arg(&project_id)]).await
    }
```

The bookkeeping singleton:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ProjectFeedGroups.cs
/// <summary>Which connections listen to which project's activity feed.</summary>
public sealed class ProjectFeedGroups
{
    private readonly object _gate = new();
    private readonly Dictionary<string, HashSet<Guid>> _byConnection = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, string> _names = new();

    /// <summary>The SignalR group of a project's feed.</summary>
    /// <param name="projectId">The project.</param>
    /// <returns>The group name.</returns>
    public static string GroupOf(Guid projectId) => "project:" + projectId.ToString("N");

    /// <summary>Records that a connection joined a project's feed.</summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="projectId">The project.</param>
    /// <param name="projectName">The project's name.</param>
    public void Join(string connectionId, Guid projectId, string projectName)
    {
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out var projects))
            {
                projects = new HashSet<Guid>();
                _byConnection[connectionId] = projects;
            }

            projects.Add(projectId);
            _names[projectId] = projectName;
        }
    }

    /// <summary>Records that a connection left a project's feed.</summary>
    /// <param name="connectionId">The connection.</param>
    /// <param name="projectId">The project.</param>
    public void Leave(string connectionId, Guid projectId)
    {
        lock (_gate)
        {
            if (_byConnection.TryGetValue(connectionId, out var projects) && projects.Remove(projectId) && projects.Count == 0)
            {
                _byConnection.Remove(connectionId);
            }
        }
    }

    /// <summary>Forgets a connection that has closed.</summary>
    /// <param name="connectionId">The connection.</param>
    public void Disconnected(string connectionId)
    {
        lock (_gate)
        {
            _byConnection.Remove(connectionId);
        }
    }

    /// <summary>The projects that have at least one listener, with their names.</summary>
    /// <returns>The projects.</returns>
    public IReadOnlyList<(Guid ProjectId, string ProjectName)> Listened()
    {
        lock (_gate)
        {
            return _byConnection.Values.SelectMany(p => p).Distinct().Select(id => (id, _names[id])).ToList();
        }
    }
}
```

**Watch for.**
- Group names are built in one static method (`GroupOf`), used by the hub and
  the sender alike.
- `Leave` on a group the connection never joined does nothing.
- The application's own bookkeeping is cleaned in `OnDisconnectedAsync`,
  or a closed tab would keep a feed "listened" for ever.
- The server forgets a connection's groups when it is lost, so the page joins
  again after every reconnect.

**See also.** "Send only to the groups that have listeners" for the sender;
"Join and leave server groups as the list on screen changes" for the page's
side.

### Send only to the groups that have listeners

**When you want this.** A sender produces per-group messages and should not
do work for groups nobody listens to.

**The shape.** A hosted service waits a random interval, asks the bookkeeping
singleton which projects have listeners, and sends one message to each
project's group.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ProjectFeedTicker.cs
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(3000, 8000)), _time, stoppingToken);
            foreach (var (projectId, projectName) in _groups.Listened())
            {
                await _hub.Clients.Group(ProjectFeedGroups.GroupOf(projectId))
                    .Activity(Invent(projectId, projectName, Random.Shared, _time.GetUtcNow()));
            }
        }
    }
```

### Join and leave server groups as the list on screen changes

**When you want this.** A hub sends activity per project to the connections
that joined that project's group; the page should follow exactly the projects
it is showing, and join them again after a reconnect (the server forgets the
joins when a connection is lost).

**The shape.** A `ProjectFeed` object owns the hub and the set of joined ids.
`show(ids)` plans the difference with a pure function, records the wanted set
first (so a second call meanwhile plans from there), leaves what went, joins
what is new, and forgets any join that failed so the next call tries again.
`forget_joins` is called from `on_reconnected` through a weak reference, which
bumps a counter signal; an effect that reads the counter and the list (made
reactive with `use_reactive!`) calls `show` in a spawned task.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/project_feed.rs
/// How many activities the feed lists.
pub const RECENT_LIMIT: usize = 8;

/// Which feeds to join and which to leave to go from `joined` to `wanted`.
pub fn plan(joined: &BTreeSet<String>, wanted: &BTreeSet<String>) -> (Vec<String>, Vec<String>) {
    let join = wanted.difference(joined).cloned().collect();
    let leave = joined.difference(wanted).cloned().collect();
    (join, leave)
}

/// Puts `activity` first and keeps the newest `limit`.
pub fn push_recent(recent: &mut Vec<ProjectActivity>, activity: ProjectActivity, limit: usize) {
    recent.insert(0, activity);
    recent.truncate(limit);
}

/// The feeds this page has joined on the hub.
pub struct ProjectFeed {
    hub: ProjectFeedHub,
    joined: RefCell<BTreeSet<String>>,
}

impl ProjectFeed {
    pub fn new(hub: ProjectFeedHub) -> Rc<ProjectFeed> {
        Rc::new(ProjectFeed { hub, joined: RefCell::new(BTreeSet::new()) })
    }

    /// Joins the feeds of `shown` that are not joined yet and leaves the joined ones that are not
    /// shown any more. Returns the first error from a join (that feed counts as not joined).
    pub async fn show(&self, shown: &[String]) -> Result<(), HubError> {
        let wanted: BTreeSet<String> = shown.iter().cloned().collect();
        // Recorded before the calls go out, so that a second `show` meanwhile plans from here.
        let (join, leave) = plan(&self.joined.replace(wanted.clone()), &wanted);
        for id in leave {
            // Leaving a feed that is already gone does no harm, so its outcome does not matter.
            let _ = self.hub.leave(&id).await;
        }
        let mut first_error = None;
        for id in join {
            if let Err(error) = self.hub.join(&id).await {
                self.joined.borrow_mut().remove(&id);
                first_error.get_or_insert(error);
            }
        }
        first_error.map_or(Ok(()), Err)
    }

    /// After a reconnect: the server has forgotten every join, so the next `show` joins them all.
    pub fn forget_joins(&self) {
        self.joined.borrow_mut().clear();
    }

    pub fn hub(&self) -> &ProjectFeedHub {
        &self.hub
    }
}

/// The feed card for the projects in `project_ids` (the ones the page is showing). Holds the feed
/// hub's connection while it is mounted.
#[component]
pub fn ProjectActivityFeed(project_ids: Vec<String>) -> Element {
    let hub = ProjectFeedHub::use_hub();
    let feed = use_hook(|| ProjectFeed::new(hub.clone()));
    let recent = use_signal(Vec::<ProjectActivity>::new);
    let reconnects = use_signal(|| 0u32);
    let mut error = use_signal(|| None::<String>);
    use_subscription(|| {
        feed.hub().on_activity(move |activity| {
            let mut recent = recent;
            push_recent(&mut recent.write(), activity, RECENT_LIMIT);
        })
    });
    use_subscription(|| {
        // A weak reference: the feed holds the connection, which must not keep itself alive.
        let weak = Rc::downgrade(&feed);
        feed.hub().connection().on_reconnected(move || {
            if let Some(feed) = weak.upgrade() {
                feed.forget_joins();
            }
            let mut reconnects = reconnects;
            reconnects += 1;
        })
    });
    let syncing = feed.clone();
    use_effect(use_reactive!(|project_ids| {
        let _ = reconnects();
        let feed = syncing.clone();
        // Not tied to the effect: a join already sent must finish even if the list changes again.
        spawn(async move {
            let outcome = feed.show(&project_ids).await;
            error.set(outcome.err().map(|e| e.message()));
        });
    }));
```

**Watch for.**
- The weak reference: the feed holds the connection, which must not keep
  itself alive through its own handler.
- The task is spawned rather than awaited in the effect, so a join already
  sent finishes even if the list changes again.
- The activity list is `aria-live` with `aria-relevant: "additions"`, and each
  time is a `time` element with `datetime` and the shared crate's
  `browser::local_time` as its text.

**See also.** "Join and leave SignalR groups with an ownership check" for the
hub's side.

## Streams

### Stream progress from a hub method and stop when the frontend drops it

**Also seen in.** `samples/WorkSite/frontend/src/live/report_progress.rs`; `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ReportProgressHubTests.cs`

**When you want this.** Long server work reports its progress step by step,
and the user can cancel it.

**The shape.** A hub method returning `IAsyncEnumerable<T>` with a
`CancellationToken` parameter is a stream. Argument checks happen in the
public method, before the stream starts, so they come back as a
`HubException`; the steps come from a private async iterator whose token is
marked `[EnumeratorCancellation]`. The generated Rust method is a plain `fn`
returning a `HubStream<T>`; nothing is sent until it is first polled, and
dropping it cancels the token on the server. `next().await` gives
`Some(Ok(item))` per item, a failure once as `Some(Err(..))`, then `None`; a
`HubException` thrown before the first item arrives as that failure.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ReportProgressHub.cs
/// <summary>
/// Report generation progress: the frontend asks for a report and reads a stream of progress
/// steps over a few seconds. The work is made up; cancelling the stream stops it. Needs sign-in.
/// </summary>
[WireHub("/api/hubs/report-progress")]
[Authorize]
[WireRequired]
public sealed class ReportProgressHub : Hub<IReportProgressClient>
{
    private static readonly string[] Stages =
    [
        "Collecting time entries", "Collecting time entries", "Grouping by client", "Grouping by project",
        "Adding up hours", "Adding up amounts", "Checking totals", "Laying out the pages", "Writing the file", "Done",
    ];

    private readonly TimeProvider _time;

    /// <summary>Creates the hub.</summary>
    /// <param name="time">The clock.</param>
    public ReportProgressHub(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>Generates a report for a date range, streaming its progress.</summary>
    /// <param name="from">The first day of the report.</param>
    /// <param name="to">The last day of the report.</param>
    /// <param name="cancellationToken">Cancelled when the frontend drops the stream.</param>
    /// <returns>Ten steps, about 400 ms apart, the last one complete.</returns>
    /// <exception cref="HubException">The range ends before it starts.</exception>
    public IAsyncEnumerable<ReportProgress> Generate(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (to < from)
        {
            throw new HubException("The end date must be on or after the start date.");
        }

        return Steps(cancellationToken);
    }

    private async IAsyncEnumerable<ReportProgress> Steps([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var i = 0; i < Stages.Length; i++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(400), _time, cancellationToken);
            yield return new ReportProgress
            {
                Percent = (i + 1) * 100 / Stages.Length,
                Stage = Stages[i],
                IsComplete = i == Stages.Length - 1,
            };
        }
    }
}
```

What the generator writes (generated code):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/hubs.rs
    /// Calls `Generate` and reads the items it streams back. Dropping the stream cancels it.
    pub fn generate(&self, from: Date, to: Date) -> HubStream<ReportProgress> {
        self.connection.stream("Generate", vec![to_arg(&from), to_arg(&to)])
    }
```

The frontend reads the stream in a task, and cancelling the task drops it:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/report_progress.rs
        run.set(ReportRun::started());
        let stream = hub.generate(from, to);
        task.set(Some(spawn(async move {
            follow(stream, |next| run.set(next.clone())).await;
            task.set(None);
        })));
    };
    let cancel = move |_| {
        if let Some(running) = task.take() {
            // Dropping the stream (with the task) tells the server to stop.
            running.cancel();
            run.set(ReportRun::Cancelled);
        }
```

**Watch for.**
- The mapper skips the `CancellationToken` parameter; the frontend passes only
  `from` and `to`.
- A stream from the frontend to the hub is not supported, only from the hub.
- The work here is made up and builds no file; the pages say so.

**See also.** "Follow a server stream with a progress bar and cancel it by
dropping the task" for the whole frontend side; "Stream from a hub with a
ChannelReader" for the other stream form.

### Follow a server stream with a progress bar and cancel it by dropping the task

**When you want this.** A long server-side job reports progress step by step,
and the user can cancel it part-way.

**The shape.** The generated hub method for a streaming hub method returns a
`HubStream<T>`. A plain state type (`ReportRun`) folds each item into the next
state: progress, finished, failed with the error's sentence, or failed because
the stream ended early. An async `follow` reads the stream to its end. The
component `spawn`s the follow and keeps the `Task`; Cancel calls
`task.cancel()`, which drops the stream, and dropping a stream before its end
cancels it on the server. A native `progress` element shows the percent.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/report_progress.rs
/// Where a report run is.
#[derive(Clone, Debug, PartialEq)]
pub enum ReportRun {
    Idle,
    Running { percent: i32, stage: String },
    Finished,
    Failed(String),
    Cancelled,
}

impl ReportRun {
    /// A run that has just been asked for.
    pub fn started() -> ReportRun {
        ReportRun::Running { percent: 0, stage: "Starting\u{2026}".to_string() }
    }

    /// The run after the stream's next item; `None` is the end of the stream.
    pub fn next(self, item: Option<Result<ReportProgress, HubError>>) -> ReportRun {
        match (self, item) {
            (_, Some(Ok(progress))) if progress.is_complete => ReportRun::Finished,
            (_, Some(Ok(progress))) => ReportRun::Running { percent: progress.percent.clamp(0, 100), stage: progress.stage },
            (_, Some(Err(error))) => ReportRun::Failed(error.message()),
            (ReportRun::Running { .. }, None) => {
                ReportRun::Failed("The server stopped before the report was finished. Try again.".to_string())
            }
            (run, None) => run,
        }
    }

    pub fn is_running(&self) -> bool {
        matches!(self, ReportRun::Running { .. })
    }

    /// The percent the progress bar shows.
    pub fn percent(&self) -> i32 {
        match self {
            ReportRun::Running { percent, .. } => *percent,
            ReportRun::Finished => 100,
            _ => 0,
        }
    }
}

/// Reads `stream` to its end, passing each new state to `on_update`, and returns the last.
pub async fn follow(mut stream: HubStream<ReportProgress>, mut on_update: impl FnMut(&ReportRun)) -> ReportRun {
    let mut run = ReportRun::started();
    loop {
        run = run.next(stream.next().await);
        on_update(&run);
        if !run.is_running() {
            return run;
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/report_progress.rs
/// The "Generate report" card. `range` is the report's period, or `None` while the filters are
/// not valid. Holds the progress hub's connection while it is mounted.
#[component]
pub fn ReportGenerator(range: Option<(Date, Date)>) -> Element {
    let hub = ReportProgressHub::use_hub();
    let mut run = use_signal(|| ReportRun::Idle);
    let mut task = use_signal(|| None::<Task>);

    let generate = move |_| {
        let Some((from, to)) = range else {
            return;
        };
        if run.peek().is_running() {
            return;
        }
        run.set(ReportRun::started());
        let stream = hub.generate(from, to);
        task.set(Some(spawn(async move {
            follow(stream, |next| run.set(next.clone())).await;
            task.set(None);
        })));
    };
    let cancel = move |_| {
        if let Some(running) = task.take() {
            // Dropping the stream (with the task) tells the server to stop.
            running.cancel();
            run.set(ReportRun::Cancelled);
        }
    };

    let current = run();
    let percent = current.percent();
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/report_progress.rs
            if current != ReportRun::Idle {
                div { class: "mt-5 space-y-2",
                    progress {
                        class: "block h-2 w-full overflow-hidden rounded-full bg-slate-100 accent-indigo-600 [&::-moz-progress-bar]:bg-indigo-600 [&::-webkit-progress-bar]:bg-slate-100 [&::-webkit-progress-value]:bg-indigo-600",
                        max: "100",
                        value: "{percent}",
                        "aria-labelledby": "generate-heading",
                        "{percent}%"
                    }
```

**Watch for.**
- Nothing is sent until the stream is first polled; the stream is read by the
  task that awaits it.
- The `progress` element is styled with Tailwind arbitrary variants for the
  browser-specific pseudo-elements (`[&::-webkit-progress-value]:bg-...`) - no
  inline style.

**See also.** "Stream progress from a hub method and stop when the frontend
drops it" for the hub and the generated method.

### Stream from a hub with a ChannelReader

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Hubs/ReportProgressHub.cs` and `CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/backend/PlotterDemo.Api/Hubs/StationHub.cs` (streams written with `IAsyncEnumerable<T>`)

**When you want this.** The items are produced by a loop of their own (a
timer, a reader of another stream), and a channel between producer and hub is
the natural shape.

**The shape.** A hub method returning `ChannelReader<T>` is a stream, exactly
like one returning `IAsyncEnumerable<T>`: the generated function returns
`HubStream<T>`, and dropping it cancels the stream on the server (the
`CancellationToken` parameter, which the generator skips). The method checks
its arguments, starts the writer and returns the reader at once; the writer
completes the channel when it ends.

**Code.**

```csharp
// Pattern
public ChannelReader<BoardReading> Readings(int count, CancellationToken cancellationToken)
{
    if (count < 1 || count > 20)
    {
        throw new HubException("Ask for 1 to 20 readings.");
    }

    var channel = Channel.CreateBounded<BoardReading>(new BoundedChannelOptions(4) { SingleReader = true, SingleWriter = true });
    _ = WriteReadingsAsync(channel.Writer, count, cancellationToken);
    return channel.Reader;
}

private async Task WriteReadingsAsync(ChannelWriter<BoardReading> writer, int count, CancellationToken cancellationToken)
{
    Exception failure = null;
    try
    {
        for (var i = 1; i <= count; i++)
        {
            if (i > 1)
            {
                await Task.Delay(ReadingInterval, _time, cancellationToken);
            }

            await writer.WriteAsync(new BoardReading { Sequence = i, Headcount = _board.Headcount, At = _time.GetUtcNow() },
                cancellationToken);
        }
    }
    catch (OperationCanceledException)
    {
        //The frontend dropped the stream: stop quietly.
    }
    catch (Exception e)
    {
        failure = e;
    }

    writer.TryComplete(failure);
}
```

What the generator writes in hubs.rs:

```rust
// Pattern
/// Calls `Readings` and reads the items it streams back. Dropping the stream cancels it.
pub fn readings(&self, count: i32) -> HubStream<BoardReading> {
    self.connection.stream("Readings", vec![to_arg(&count)])
}
```

```rust
// Pattern
/// Follows the headcount for `count` readings, handing each to `on_reading`. Dropping the future
/// (the component unmounts) drops the stream, which cancels it on the server.
pub async fn follow_headcount(hub: &SiteBoardHub, count: i32, mut on_reading: impl FnMut(BoardReading)) -> Result<(), HubError> {
    let mut readings = hub.readings(count);
    while let Some(reading) = readings.next().await {
        on_reading(reading?);
    }
    Ok(())
}
```

```rust
// Pattern
#[test]
fn the_headcount_stream_delivers_every_reading() {
    let fake = FakeHub::install(&SITE_BOARD_HUB);
    fake.on_stream("Readings", |args| {
        let count = arg::<i32>(args, 0).unwrap_or_default();
        (1..=count).map(|i| json!({"sequence": i, "headcount": 4, "at": "2026-12-06T07:00:00+00:00"})).collect()
    });
    let hub = SiteBoardHub::connect();
    let mut seen = Vec::new();
    block_on(follow_headcount(&hub, 3, |reading| seen.push(reading.sequence))).unwrap();
    assert_eq!(seen, vec![1, 2, 3]);
}
```

**Watch for.** A `HubException` thrown before the reader is returned ends the
stream with that sentence (`Some(Err(HubError::Server(..)))` in the frontend).
Do not leave the writer's task unobserved without catching: complete the
channel with the failure, or the stream never ends. A bounded channel makes a
slow reader slow the writer down.

**See also.** "Stream progress from a hub method and stop when the frontend
drops it" for the `IAsyncEnumerable<T>` form.

## Several backend instances

### Relay change notices between backend instances with Redis publish/subscribe

**When you want this.** The backend runs as more than one instance behind a
load balancer. A user's tabs may be connected to any instance, but SignalR
sends only to the connections of the instance that sends. A change made on one
instance must reach the user's tabs on all of them.

**The shape.** With Redis configured, the change notifier PUBLISHES the notice
on a Redis channel instead of sending it. A hosted service in every instance
subscribes to that channel and sends each notice to its own connections of
that user, through the same typed hub context. The channel is a literal name
under the application's prefix. The subscription uses the library's message
queue, which delivers in publish order, one at a time, and is made in
`StartAsync`, before the host reports that it has started.

**Code.**

```csharp
// Pattern
/// <summary>A data-changed notice as it travels between backend instances over Redis (JSON).</summary>
public sealed class ChangeMessage
{
    /// <summary>The user whose data changed.</summary>
    public Guid UserId { get; set; }

    /// <summary>The kind of record.</summary>
    public ChangedEntity Entity { get; set; }

    /// <summary>What happened to it.</summary>
    public ChangeKind Kind { get; set; }

    /// <summary>The record's id.</summary>
    public Guid Id { get; set; }
}
```

```csharp
// Pattern
public sealed class RedisChangeNotifier : IChangeNotifier
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IReportCache _reports;
    private readonly RedisChannel _channel;

    /// <summary>Creates the notifier.</summary>
    /// <param name="redis">The application's one multiplexer.</param>
    /// <param name="reports">The report cache to clear.</param>
    /// <param name="keyPrefix">The application's key prefix; the channel is named with it.</param>
    public RedisChangeNotifier(IConnectionMultiplexer redis, IReportCache reports, string keyPrefix)
    {
        _redis = redis;
        _reports = reports;
        _channel = ChannelFor(keyPrefix);
    }

    /// <summary>The channel the notices travel on.</summary>
    /// <param name="keyPrefix">The application's key prefix.</param>
    /// <returns>The channel: a literal name, never a pattern.</returns>
    public static RedisChannel ChannelFor(string keyPrefix) => RedisChannel.Literal(keyPrefix + "changes");

    /// <inheritdoc />
    public async Task NotifyAsync(Guid userId, ChangedEntity entity, ChangeKind kind, Guid id)
    {
        await _reports.InvalidateAsync(userId);
        var message = new ChangeMessage { UserId = userId, Entity = entity, Kind = kind, Id = id };
        await _redis.GetSubscriber().PublishAsync(_channel, JsonSerializer.Serialize(message));
    }
}
```

The relay in every instance:

```csharp
// Pattern
public sealed class RedisChangeRelay : BackgroundService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IHubContext<ChangesHub, IChangesClient> _hub;
    private readonly RedisChannel _channel;
    private readonly ILogger<RedisChangeRelay> _logger;
    private ChannelMessageQueue _queue;
```

```csharp
// Pattern
/// <summary>Subscribes BEFORE the host reports that it has started, so no notice published after start-up is missed.</summary>
/// <param name="cancellationToken">Cancels the start.</param>
/// <returns>A task that completes when the subscription is in place.</returns>
public override async Task StartAsync(CancellationToken cancellationToken)
{
    if (_redis != null)
    {
        //The queue form delivers messages one at a time, in the order they were published.
        _queue = await _redis.GetSubscriber().SubscribeAsync(_channel);
    }

    await base.StartAsync(cancellationToken);
}

/// <inheritdoc />
public override async Task StopAsync(CancellationToken cancellationToken)
{
    if (_queue != null)
    {
        await _queue.UnsubscribeAsync();
    }

    await base.StopAsync(cancellationToken);
}

/// <inheritdoc />
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    if (_queue == null)
    {
        return;
    }

    while (!stoppingToken.IsCancellationRequested)
    {
        ChannelMessage message;
        try
        {
            message = await _queue.ReadAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ChannelClosedException)
        {
            return;
        }

        await DeliverAsync(message.Message);
    }
}

private async Task DeliverAsync(RedisValue payload)
{
    ChangeMessage change;
    try
    {
        change = JsonSerializer.Deserialize<ChangeMessage>((string)payload);
    }
    catch (JsonException e)
    {
        //One bad message must not stop the relay.
        _logger.LogWarning(e, "A change notice from Redis could not be read and was dropped.");
        return;
    }

    if (change != null)
    {
        await _hub.Clients.User(HubUserIdProvider.IdOf(change.UserId))
            .Changed(new DataChange { Entity = change.Entity, Kind = change.Kind, Id = change.Id });
    }
}
```

Registered so that a backend without Redis keeps sending directly:

```csharp
// Pattern
//One instance: send notices straight to the connections. With Redis (one or several
//instances): publish them, and let every instance's relay send them to its connections.
services.AddSingleton<ChangeNotifier>();
services.AddSingleton<IChangeNotifier>(provider =>
{
    var settings = provider.GetRequiredService<WorkSiteSettings>();
    if (string.IsNullOrWhiteSpace(settings.RedisConnectionString))
    {
        return provider.GetRequiredService<ChangeNotifier>();
    }

    return new RedisChangeNotifier(provider.GetRequiredService<IConnectionMultiplexer>(),
        provider.GetRequiredService<IReportCache>(), settings.Cache.KeyPrefix);
});
```

```csharp
// Pattern
services.AddHostedService(provider =>
{
    var settings = provider.GetRequiredService<WorkSiteSettings>();
    var redis = string.IsNullOrWhiteSpace(settings.RedisConnectionString)
        ? null
        : provider.GetRequiredService<IConnectionMultiplexer>();
    return new RedisChangeRelay(redis, provider.GetRequiredService<IHubContext<ChangesHub, IChangesClient>>(),
        settings.Cache.KeyPrefix, provider.GetRequiredService<ILogger<RedisChangeRelay>>());
});
```

**Watch for.**
- The handler form of `Subscribe` may run handlers concurrently; the
  `ChannelMessageQueue` form is sequential. Notices about one record must not
  overtake each other, so use the queue.
- Name channels with `RedisChannel.Literal` (or `Pattern` when you mean a
  pattern); the key prefix of `WithKeyPrefix` does not apply to channels, so
  add the prefix to the name yourself.
- Publish/subscribe is fire-and-forget: an instance that is not subscribed at
  the moment of publishing never gets the notice, and its tabs show older data
  until they next load it (after a lost connection the frontend reloads
  everything it shows).
- The cache is cleared before publishing, once, because all instances share
  the one Redis.
- The frontend needs no change: the notice reaches the tab through the same
  hub and the same `Changed` message.

**See also.** "Tell a user's other tabs that their data changed, from the
REST controllers" for the notifier this one stands in for;
BLUEPRINTS-RedisCaching.md for the multiplexer and the key prefix; the CodeBrix.Redis library's
AGENT-README, PUBLISH/SUBSCRIBE - ISubscriber and ORDERED PUB/SUB
CONSUMPTION.
