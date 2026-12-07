# CodeBrix.WebPlatform Blueprints: Testing: controllers, hubs and seams with mocks

These recipes unit-test the classes a CodeBrix.WebPlatform backend is made
of: controllers, SignalR hubs and the services that send through a hub
context. Each test builds the class with `new`, hands it mocks from the
CodeBrix.TestMocks library and asserts with SilverAssertions. The recipes start
with the seams such a test needs: an interface on the one concrete dependency
a mock cannot replace, the registered `TimeProvider` that lets a test give a
controller a stopped clock or step it through a sequence of instants, and a
`Random` passed in so made-up values are repeatable or exactly what the test
says. Then come controllers (a signed-in user without a token, an action's
branches with mocked repositories, the platform's standard error body returned
as an object) and hubs (a mocked caller context and typed clients, a refusal
whose message the user will see, and a service that addresses one user's
connections through `IHubContext`).

The WorkSite sample's controllers and hubs already read the registered
`TimeProvider`, and its integration tests put a known clock in their test host;
these recipes show the same seam from the unit test's side. Reach for this
file when an action or hub method has logic of its own that you want tested
without a database, a server or a browser session, and when the result
depends on the clock or on random values. The mocking techniques themselves
are explained one by one in BLUEPRINTS-Testing-MockingBasics.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Put an interface on a concrete dependency only where a test needs a seam](#put-an-interface-on-a-concrete-dependency-only-where-a-test-needs-a-seam)
- [Read the clock through TimeProvider and stop it in a test](#read-the-clock-through-timeprovider-and-stop-it-in-a-test)
- [Step a mocked clock through a sequence of instants](#step-a-mocked-clock-through-a-sequence-of-instants)
- [Make made-up values repeatable: pass the Random in, seed it or mock it](#make-made-up-values-repeatable-pass-the-random-in-seed-it-or-mock-it)
- [Give a controller or hub a signed-in user without a token](#give-a-controller-or-hub-a-signed-in-user-without-a-token)
- [Unit-test a controller action with mocked repositories](#unit-test-a-controller-action-with-mocked-repositories)
- [Assert the standard error body from a controller unit test](#assert-the-standard-error-body-from-a-controller-unit-test)
- [Unit-test a SignalR hub method with a mocked caller context and clients](#unit-test-a-signalr-hub-method-with-a-mocked-caller-context-and-clients)
- [Assert that a hub method refuses with a message fit to show](#assert-that-a-hub-method-refuses-with-a-message-fit-to-show)
- [Test a service that sends through IHubContext](#test-a-service-that-sends-through-ihubcontext)

## Related blueprints

- [BLUEPRINTS-Testing-MockingBasics.md](BLUEPRINTS-Testing-MockingBasics.md) - the unit test project and each TestMocks technique these recipes use
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - the same controllers and hubs tested through the real pipeline and a real WebSocket
- [BLUEPRINTS-Testing-ProjectsAndAssertions.md](BLUEPRINTS-Testing-ProjectsAndAssertions.md) - test project setup, naming and the assertions WorkSite's own tests use
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - declaring the hubs and typed clients these tests drive
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the actions, validation and standard error body under test
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## Seams a unit test needs

### Put an interface on a concrete dependency only where a test needs a seam

**When you want this.** A controller or hub takes a sealed class (here, the
service that sends "your data changed" notices). A mock can only stand in for
an interface or for virtual members, so a unit test of the controller cannot
replace it. Give that one class an interface; leave everything else as it is.

**The shape.** `IChangeNotifier` declares the one method callers use.
`ChangeNotifier` implements it; the controllers, the timer hub and the
registration name the interface. Nothing else changes.

**Code.**

The notifier as WorkSite has it, a sealed class:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ChangeNotifier.cs
/// <summary>Tells a user's connections that one of their records changed.</summary>
public sealed class ChangeNotifier
{
    private readonly IHubContext<ChangesHub, IChangesClient> _hub;
```

The seam:

```csharp
// Pattern
/// <summary>
/// Everything that changes a user's data calls this once, after the change is stored. The
/// controllers and hubs depend on the interface so a unit test can hand them a mock.
/// </summary>
public interface IChangeNotifier
{
    /// <summary>Records that one of a user's records changed.</summary>
    /// <param name="userId">The user whose data changed.</param>
    /// <param name="entity">The kind of record.</param>
    /// <param name="kind">What happened to it.</param>
    /// <param name="id">The record's id.</param>
    /// <returns>A task that completes when the change has been passed on.</returns>
    Task NotifyAsync(Guid userId, ChangedEntity entity, ChangeKind kind, Guid id);
}
```

```csharp
// Pattern
public sealed class ChangeNotifier : IChangeNotifier
```

WorkSite's time entries controller already takes the registered
`TimeProvider` - the seam a unit test needs for "today" - but names the
notifier's concrete class:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
    private readonly ChangeNotifier _changes;
    private readonly TimeProvider _time;

    /// <summary>Creates the controller.</summary>
    /// <param name="entries">The time entry store.</param>
    /// <param name="projects">The project store.</param>
    /// <param name="clients">The client store.</param>
    /// <param name="changes">Tells the user's other tabs about a change.</param>
    /// <param name="time">The clock "today" is read from (a work date may be at most one day after it).</param>
    public TimeEntriesController(ITimeEntryRepository entries, IProjectRepository projects, IClientRepository clients,
        ChangeNotifier changes, TimeProvider time)
```

With the seam, only the notifier's type changes:

```csharp
// Pattern
private readonly IChangeNotifier _changes;
private readonly TimeProvider _time;

/// <summary>Creates the controller.</summary>
/// <param name="entries">The time entry store.</param>
/// <param name="projects">The project store.</param>
/// <param name="clients">The client store.</param>
/// <param name="changes">Tells the user's other tabs about a change.</param>
/// <param name="time">The clock "today" is read from.</param>
public TimeEntriesController(ITimeEntryRepository entries, IProjectRepository projects, IClientRepository clients,
    IChangeNotifier changes, TimeProvider time)
```

Registered once, under the interface. In this example the registration also
chooses between the local notifier and a Redis one (see "Relay change notices
between backend instances with Redis publish/subscribe" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md); a backend without Redis
keeps only the branch that returns the local notifier:

```csharp
// Pattern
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

**Watch for.**
- The repositories already have interfaces (`IReportRepository`,
  `ITimeEntryRepository`, ...) because the data library is consumed through
  them; they need no change to be mocked.
- One interface per seam a test needs - not one per class. A mock of a class
  the application owns and can build cheaply (`RunningTimers`) buys nothing.
- After such a refactor, run the integration tests too: they prove the
  registration resolves (a controller whose constructor names a type nobody
  registered fails at the first request); WorkSite's `ChangesHubTests` run
  over the real registration.

### Read the clock through TimeProvider and stop it in a test

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/DashboardController.cs`, `TimeEntriesController.cs` and the hubs and tickers under `Hubs/` (each takes `TimeProvider`)

**When you want this.** An action computes "the current month" or "today". If
it read `DateTime.UtcNow`, a test of the default range would depend on the day
it runs, and the month-end edge could not be tested at all. A controller that
takes the registered `TimeProvider` instead has the seam a unit test needs: the
test hands it a fixed clock and names the exact instant.

**The shape.** WorkSite registers `TimeProvider.System` once, as the one clock
its hubs, controllers and demo seed read "now" from. `ReportsController` takes
a `TimeProvider` and reads `GetUtcNow()`. WorkSite's API tests replace the
registered clock in their test host with a `TestClock` of their own; a unit
test that builds the controller with `new` gives it a mocked clock directly.
`TimeProvider` is an abstract class whose `GetUtcNow` is virtual, so a TestMocks
mock of it is a clock that says what the test wants - no extra package needed.

**Code.**

The registration, and the controller's constructor and range:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs
        // The one clock the hubs, the controllers and the demo seed read "now" from; the tests put a known one in its place.
        services.TryAddSingleton(TimeProvider.System);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
    private readonly IReportRepository _reports;
    private readonly TimeProvider _time;

    /// <summary>Creates the controller.</summary>
    /// <param name="reports">Computes the reports.</param>
    /// <param name="time">The clock "the current month" is read from.</param>
    public ReportsController(IReportRepository reports, TimeProvider time)
    {
        _reports = reports;
        _time = time;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
    private (DateOnly From, DateOnly To) Range(ValidationErrors errors, DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var start = from ?? ReportPeriods.StartOfMonth(today);
        var end = to ?? ReportPeriods.EndOfMonth(today);
        if (start > end)
        {
            errors.Add("to", "The end date must be on or after the start date.");
        }

        return (start, end);
    }
```

The integration tests' host swaps in its own clock:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
```

A stopped clock for unit tests:

```csharp
// Pattern
/// <summary>
/// Clocks for code that takes a <see cref="TimeProvider"/>. <see cref="TimeProvider"/> is an
/// abstract class whose <c>GetUtcNow</c> is virtual, so a mock of it is a clock that says what the
/// test wants.
/// </summary>
public static class Clock
{
    /// <summary>A clock stopped at one instant.</summary>
    /// <param name="utcNow">The instant every call returns.</param>
    /// <returns>The mock; hand <c>.Object</c> to the code under test.</returns>
    public static Mock<TimeProvider> At(DateTimeOffset utcNow)
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(utcNow);
        return clock;
    }
}
```

```csharp
// Pattern
[Fact]
public async Task Summary_defaults_to_the_month_the_clock_is_in()
{
    //Arrange
    var clock = Clock.At(new DateTimeOffset(2026, 2, 14, 23, 30, 0, TimeSpan.Zero));
    var reports = new Mock<IReportRepository>();
    ReportQuery asked = null;
    var summary = new ReportSummary();
    reports.Setup(r => r.GetSummaryAsync(UserId, It.IsAny<ReportQuery>(), It.IsAny<CancellationToken>()))
        .Callback<Guid, ReportQuery, CancellationToken>((_, query, _) => asked = query)
        .ReturnsAsync(summary);
    var sut = Create(reports.Object, clock.Object);

    //Act
    var result = await sut.Summary(null, null, null, null, null, TestContext.Current.CancellationToken);

    //Assert
    result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(summary);
    asked.Should().BeEquivalentTo(new
    {
        From = new DateOnly(2026, 2, 1),
        To = new DateOnly(2026, 2, 28),
        GroupBy = ReportGroupBy.Client,
    });
}
```

**Watch for.**
- A test that does not care about the time passes `TimeProvider.System`; no
  mock is needed for that.
- Convert with `.UtcDateTime` before `DateOnly.FromDateTime`: `GetUtcNow()`
  returns a `DateTimeOffset`.
- Code that reads the clock must not be `static`: it reads the injected
  `TimeProvider` field.
- The same seam serves the time-entry rule "at most one day in the future":
  `TimeEntriesController` reads today from its `TimeProvider`, and a test with
  a stopped clock can put a work date exactly two days ahead (see "Choose a
  strict mock to prove a dependency is never asked" in
  BLUEPRINTS-Testing-MockingBasics.md).
- WorkSite's `TestClock` (in the API tests' `Infrastructure/` folder) is a
  `TimeProvider` subclass that starts at midday on a fixed date and then runs
  at the wall clock's pace, so the hubs' tickers still see time pass; a mocked
  clock in a unit test stays stopped unless the test moves it (see "Step a
  mocked clock through a sequence of instants").

**See also.** "Test an action that depends on today's date by letting the
caller pass the date" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md, the
same problem solved over HTTP; "Fix the server's date in tests with a clock
the test host supplies" in the same file (the `TestClock` and how the test
host installs it).

### Step a mocked clock through a sequence of instants

**When you want this.** The code reads the clock more than once and the test
needs time to pass between the reads - a timer started at 10:00 and stopped at
11:30 must record 1.5 hours.

**The shape.** `SetupSequence` gives each call the next value. Count the reads
in the code under test and list one value per read; a comment says why there
are that many.

**Code.**

```csharp
// Pattern
[Fact]
public async Task Stop_records_the_elapsed_time_as_an_entry_dated_today()
{
    //Arrange
    var project = GivenProject();
    var start = new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero);
    //Start reads the clock twice (the start time, then the state it sends); Stop reads it once.
    _clock.SetupSequence(c => c.GetUtcNow())
        .Returns(start)
        .Returns(start)
        .Returns(start.AddMinutes(90));
    TimeEntryInput recorded = null;
    _entries.Setup(e => e.CreateAsync(UserId, It.IsAny<TimeEntryInput>(), It.IsAny<CancellationToken>()))
        .Callback<Guid, TimeEntryInput, CancellationToken>((_, input, _) => recorded = input)
        .ReturnsAsync(new TimeEntry { Id = Guid.NewGuid() });
    var hub = CreateHub();
    await hub.Start(project.Id, "  Measuring  ");

    //Act
    var entry = await hub.Stop();

    //Assert
    recorded.Should().BeEquivalentTo(new
    {
        ProjectId = project.Id,
        Hours = 1.5m,
        WorkDate = new DateOnly(2026, 3, 2),
        Description = "Measuring",
    });
    _changes.Verify(c => c.NotifyAsync(UserId, ChangedEntity.TimeEntry, ChangeKind.Created, entry.Id), Times.Once());
    _userConnections.Verify(u => u.TimerChanged(It.Is<TimerState>(s => !s.IsRunning)), Times.Once());
}
```

**Watch for.**
- A sequence that runs out returns the type's default (here
  `DateTimeOffset.MinValue`), which shows up as a nonsense duration, not as a
  clear failure. When the number of reads may change, prefer a plain `Setup`
  that returns a variable the test moves forward.
- The hub's own timer list (`RunningTimers`) is the real class: the test
  starts a timer through the hub and stops it through the hub.

### Make made-up values repeatable: pass the Random in, seed it or mock it

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ActivityHubTests.cs` and `ProjectFeedHubTests.cs` (seeded Random)

**When you want this.** A service produces made-up or random values (demo
figures, jitter, sample data). A test must either get the same values every
run or say exactly which values the "random" source gives.

**The shape.** WorkSite already takes the seam the right way: the class has a
constructor (or a static method) that receives the `Random`, and the
convenience constructor used by the container makes a new one. Tests use
either a seeded `new Random(n)` (the same sequence every run - for properties
that must hold whatever the values) or a mock of `Random` (its `Next` methods
are virtual - for asserting exact results).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ActivityFeed.cs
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
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ActivityHubTests.cs
        var feed = new ActivityFeed(new DateTimeOffset(2026, 11, 18, 9, 30, 0, TimeSpan.Zero), new Random(7));
```

Seeded, for "the same every run":

```csharp
// Pattern
[Fact]
public void Advance_is_repeatable_with_a_seeded_random()
{
    //Arrange
    var first = new ActivityFeed(Midnight, new Random(42));
    var second = new ActivityFeed(Midnight, new Random(42));

    //Act
    first.Advance();
    second.Advance();

    //Assert
    second.Advance().Should().BeEquivalentTo(first.Advance());
}
```

Mocked, for exact values:

```csharp
// Pattern
[Fact]
public void Advance_moves_every_figure_by_the_largest_step_when_the_random_says_so()
{
    //Arrange
    //Random.Next is virtual, so a mock can say exactly what "random" means for this test:
    //the largest value the range allows.
    var random = new Mock<Random>();
    random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns<int, int>((_, maxExclusive) => maxExclusive - 1);
    var feed = new ActivityFeed(Midnight, random.Object);

    //Act
    var stats = feed.Advance();

    //Assert
    stats.HoursLoggedToday.Should().Be(122.99m);
    stats.EntriesToday.Should().Be(63);
    stats.PeopleTrackingNow.Should().Be(43);
}
```

```csharp
// Pattern
[Fact]
public void Invent_takes_the_person_and_the_hours_from_the_random()
{
    //Arrange
    var random = new Mock<Random>();
    random.Setup(r => r.Next(1, 17)).Returns(6);
    random.Setup(r => r.Next(It.IsAny<int>())).Returns(0);
    var projectId = Guid.NewGuid();

    //Act
    var activity = ProjectFeedTicker.Invent(projectId, "Site survey", random.Object, Midnight);

    //Assert
    activity.Should().BeEquivalentTo(new
    {
        ProjectId = projectId,
        Person = "Maria",
        Hours = 1.5m,
        Text = "logged 1.5 h",
        At = Midnight.UtcDateTime,
    });
}
```

**Watch for.**
- `Returns<int, int>((min, max) => ...)` computes the answer from the call's
  arguments; a fixed `Returns(3)` would break the ranges the code relies on.
- Exact-argument and `It.IsAny` setups can sit side by side on one mock: the
  most recent matching setup wins, so put the general one first.
- `Random.Shared` (static) cannot be replaced; code that must be testable takes
  its `Random` as a parameter, as `ProjectFeedTicker.Invent` does. Keep
  `RandomNumberGenerator` for secrets (WorkSite's refresh tokens) - those are
  tested by their properties (length, uniqueness), never by value.

**See also.** "Hand time and randomness to the code under test" in
BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md, the seeded half of this recipe as
WorkSite's own tests use it.

## Controllers

### Give a controller or hub a signed-in user without a token

**When you want this.** A controller action reads the user id from
`User` (here through `User.GetUserId()`, the access token's `sub` claim). A
unit test calls the action directly - no authentication handler, no token - so
it has to supply the principal itself.

**The shape.** One small test helper builds a `ClaimsPrincipal` carrying the
same claim the token carries, and a `ControllerContext` whose `HttpContext`
has that user. Hubs take the same principal through a mocked
`HubCallerContext` (see "Unit-test a SignalR hub method with a mocked caller
context and clients").

**Code.**

```csharp
// Pattern
/// <summary>
/// A signed-in user as a controller or hub sees one: a principal carrying the claim the access
/// token carries. No token, no authentication handler - the unit under test only reads the claim.
/// </summary>
public static class SignedIn
{
    /// <summary>The principal of a signed-in user.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The principal.</returns>
    public static ClaimsPrincipal Principal(Guid userId)
        => new(new ClaimsIdentity([new Claim(AuthClaims.UserId, userId.ToString())], authenticationType: "Test"));

    /// <summary>A controller context whose request is made by a signed-in user.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The context, ready to assign to <c>controller.ControllerContext</c>.</returns>
    public static ControllerContext Controller(Guid userId)
        => new() { HttpContext = new DefaultHttpContext { User = Principal(userId) } };
}
```

```csharp
// Pattern
private static ReportsController Create(IReportRepository reports, TimeProvider time)
    => new(reports, time) { ControllerContext = SignedIn.Controller(UserId) };
```

**Watch for.**
- Use the application's own claim-name constant (`AuthClaims.UserId`), not the
  literal, so the helper follows a change of claim.
- `[Authorize]` is not evaluated when an action is called directly; whether an
  action refuses an anonymous caller is an integration test (WorkSite's
  `Security/AuthenticationRequiredTests.cs`).
- The `Create` helper is the one the reports controller tests in these files
  call; the hub tests use `SignedIn.Principal` in their mocked caller context.

### Unit-test a controller action with mocked repositories

**When you want this.** An action has logic of its own - defaults, parsing,
validation, choosing what to store - and you want each branch tested without a
database or a web host.

**The shape.** Build the controller with `new`, hand it mocks of its
repository interfaces, a clock and a signed-in `ControllerContext`, call the
action method, and assert on the returned `IActionResult` and on what the
mocks were asked. A test class can keep its mocks as fields, so each test
states only what is special about it, through small `Given...` helpers.

**Code.**

```csharp
// Pattern
public class TimeEntriesControllerTests
{
    private static readonly Guid UserId = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
    private static readonly DateTimeOffset Now = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<ITimeEntryRepository> _entries = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IClientRepository> _clients = new();
    private readonly Mock<IChangeNotifier> _changes = new();

    private TimeEntriesController CreateController()
        => new(_entries.Object, _projects.Object, _clients.Object, _changes.Object, Clock.At(Now).Object)
        {
            ControllerContext = SignedIn.Controller(UserId),
        };

    private Project GivenProject(bool archived = false, bool billable = true)
    {
        var project = new Project { Id = Guid.NewGuid(), ClientId = Guid.NewGuid(), IsArchived = archived, IsBillable = billable };
        _projects.Setup(p => p.GetAsync(UserId, project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);
        _clients.Setup(c => c.GetAsync(UserId, project.ClientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Client { Id = project.ClientId });
        return project;
    }
```

```csharp
// Pattern
[Fact]
public async Task Create_stores_the_entry_with_the_projects_billable_setting_and_announces_it()
{
    //Arrange
    var project = GivenProject(billable: false);
    var stored = new TimeEntry { Id = Guid.NewGuid(), ProjectId = project.Id };
    _entries.Setup(e => e.CreateAsync(UserId, It.IsAny<TimeEntryInput>(), It.IsAny<CancellationToken>())).ReturnsAsync(stored);
    var sut = CreateController();

    //Act
    var result = await sut.Create(Request(project.Id), TestContext.Current.CancellationToken);

    //Assert
    var created = result.Should().BeOfType<CreatedResult>().Which;
    created.Location.Should().Be($"/api/time-entries/{stored.Id}");
    created.Value.Should().BeSameAs(stored);
    _entries.Verify(e => e.CreateAsync(UserId,
            It.Is<TimeEntryInput>(i => i.ProjectId == project.Id && i.Hours == 2.5m && !i.IsBillable && i.Description == "Planning"),
            It.IsAny<CancellationToken>()),
        Times.Once());
    _changes.Verify(c => c.NotifyAsync(UserId, ChangedEntity.TimeEntry, ChangeKind.Created, stored.Id), Times.Once());
}
```

**Watch for.**
- xUnit creates a new instance of the test class for every test, so mocks kept
  in fields start clean each time.
- A loose mock's unconfigured async method returns a completed task (with a
  default result), so `await _changes.NotifyAsync(...)` inside the action needs
  no setup when the test only verifies the call afterwards.
- `BeOfType<CreatedResult>().Which` hands the typed result on for further
  assertions; `BeSameAs` proves the action returned the repository's object
  rather than a copy.

### Assert the standard error body from a controller unit test

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ProblemAssertions.cs` (the same over HTTP)

**When you want this.** An action answers a problem with the platform's
standard error body (`ApiProblem`: status, code, errors per field). Over HTTP
the integration tests read the JSON; in a unit test the action returns the
object itself, so assert on it directly.

**The shape.** WorkSite's controllers return `ObjectResult` whose `Value` is
an `ApiProblem` (the base class's `Invalid` and `ItemNotFound`). A
SilverAssertions chain narrows the result and the value with `BeOfType<T>()`
and continues with `.Which`; a dictionary assertion reaches one field's
messages with `ContainKey(...).WhoseValue`.

**Code.**

```csharp
// Pattern
[Theory]
[InlineData("1")]
[InlineData("year")]
public async Task Summary_rejects_an_unknown_grouping_without_asking_the_repository(string groupBy)
{
    //Arrange
    var reports = new Mock<IReportRepository>(MockBehavior.Strict);
    var sut = Create(reports.Object, TimeProvider.System);

    //Act
    var result = await sut.Summary(null, null, groupBy, null, null, TestContext.Current.CancellationToken);

    //Assert
    var problem = result.Should().BeOfType<ObjectResult>().Which.Value.Should().BeOfType<ApiProblem>().Which;
    problem.Status.Should().Be(400);
    problem.Code.Should().Be("validation_failed");
    problem.Errors.Should().ContainKey("groupBy");
}
```

```csharp
// Pattern
var problem = result.Should().BeOfType<ObjectResult>().Which.Value.Should().BeOfType<ApiProblem>().Which;
problem.Errors.Should().ContainKey("projectId").WhoseValue.Should().ContainSingle()
    .Which.Should().StartWith("This project is archived");
```

**Watch for.**
- The error body's content type and JSON names are the pipeline's business;
  keep one integration test per kind of problem for those, as WorkSite does.
- `ItemNotFound()` is also an `ObjectResult` (status 404), not a
  `NotFoundResult`: assert `.Which.StatusCode.Should().Be(404)`.
- `"validation_failed"` is the platform's code for a validation problem
  (`ApiProblemCodes.ValidationFailed` in the Core library).

**See also.** "Assert the platform's error body in one helper" in
BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md, the same check over HTTP.

## Hubs and hub contexts

### Unit-test a SignalR hub method with a mocked caller context and clients

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/TimerHubTests.cs (the same hub over a real WebSocket)

**When you want this.** A hub method has logic - checks, a computed result,
messages to the caller's other connections - and you want it tested without a
server, a WebSocket and a signed-in browser session. The integration tests
already prove the hub is reachable and authorized; the unit test proves what
it decides.

**The shape.** A hub is an ordinary class: construct it with its
dependencies, then set the two properties SignalR sets for each call -
`Context` (a mocked `HubCallerContext`: who is calling, and the connection's
`ConnectionAborted` token) and `Clients` (a mocked
`IHubCallerClients<TClient>` whose `User(id)` returns a mocked client
interface). Call the method; verify the typed client calls.

**Code.**

```csharp
// Pattern
private TimerHub CreateHub()
{
    //What SignalR gives a hub for one call: who is calling, and the clients it can reach.
    var context = new Mock<HubCallerContext>();
    context.Setup(c => c.User).Returns(SignedIn.Principal(UserId));
    context.Setup(c => c.ConnectionAborted).Returns(CancellationToken.None);
    var clients = new Mock<IHubCallerClients<ITimerClient>>();
    clients.Setup(c => c.User(HubUserIdProvider.IdOf(UserId))).Returns(_userConnections.Object);
    return new TimerHub(_timers, _projects.Object, _entries.Object, _changes.Object, _clock.Object)
    {
        Context = context.Object,
        Clients = clients.Object,
    };
}
```

```csharp
// Pattern
[Fact]
public async Task Start_sends_the_running_timer_to_every_tab_of_the_user()
{
    //Arrange
    var project = GivenProject();
    _clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero));
    var hub = CreateHub();

    //Act
    var state = await hub.Start(project.Id, "Measuring");

    //Assert
    state.Should().BeEquivalentTo(new { IsRunning = true, ProjectName = "Site survey", ClientName = "Harbor Works" });
    _userConnections.Verify(u => u.TimerChanged(state), Times.Once());
}
```

**Watch for.**
- Typed hubs (`Hub<ITimerClient>`) are what make this easy: the client is an
  interface the mock implements, and the verify names the message method. An
  untyped `SendAsync("name", ...)` would have to be matched by string.
- `HubCallerContext` is an abstract class; only the members the hub reads need
  setups (`User`, `ConnectionAborted`).
- The id the hub sends to must be the one the test set up:
  `HubUserIdProvider.IdOf(userId)` is the application's single formatting of a
  user id for SignalR, so the test uses it too.

### Assert that a hub method refuses with a message fit to show

**When you want this.** A hub refuses a call with a `HubException`, whose
message SignalR passes to the caller and the frontend shows. The test checks
the message and that nothing was sent or stored.

**The shape.** Wrap the call in a `Func<Task>`, await
`ThrowAsync<HubException>().WithMessage(...)`, then verify the absence of side
effects (`VerifyNoOtherCalls`, the in-memory state unchanged).

**Code.**

```csharp
// Pattern
[Fact]
public async Task Start_refuses_an_archived_project_with_a_message_fit_to_show()
{
    //Arrange
    var project = GivenProject(archived: true);
    var hub = CreateHub();

    //Act
    var act = () => hub.Start(project.Id, "Measuring");

    //Assert
    await act.Should().ThrowAsync<HubException>().WithMessage("This project is archived*");
    _timers.Get(UserId).Should().BeNull();
    _userConnections.VerifyNoOtherCalls();
}
```

```csharp
// Pattern
[Fact]
public async Task Stop_without_a_running_timer_records_nothing()
{
    //Arrange
    var hub = CreateHub();

    //Act
    var act = () => hub.Stop();

    //Assert
    await act.Should().ThrowAsync<HubException>().WithMessage("No timer is running.");
    _entries.VerifyNoOtherCalls();
    _changes.VerifyNoOtherCalls();
}
```

**Watch for.**
- Only a `HubException`'s message reaches the client; any other exception
  reaches it as a generic error. Asserting the exact type keeps a stray
  `InvalidOperationException` from passing.
- `WithMessage` without wildcards is an exact match.

**See also.** "Test a hub method's refusal as the sentence the user will see"
in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md, the same refusal over a
real connection.

### Test a service that sends through IHubContext

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ClockTicker.cs`, `ActivityTicker.cs` and `ProjectFeedTicker.cs` (send through `IHubContext` the same way)

**When you want this.** A service outside the hub (a controller helper, a
background ticker, the change notifier) sends to connections through
`IHubContext<THub, TClient>`. The test checks who was addressed and with what.

**The shape.** Mock three things - the context, its `Clients`
(`IHubClients<TClient>`) and the client interface - and wire them with
`Setup(...).Returns(...)`. Or write one recursive setup through the whole
chain (`h => h.Clients.User(...).Changed(...)`); the intermediate mocks are
made for you. Capture the message with a typed callback and compare it with a
partial anonymous expectation.

**Code.**

```csharp
// Pattern
[Fact]
public async Task NotifyAsync_sends_the_change_to_every_connection_of_the_user()
{
    //Arrange
    var hub = new Mock<IHubContext<ChangesHub, IChangesClient>>();
    var clients = new Mock<IHubClients<IChangesClient>>();
    var userConnections = new Mock<IChangesClient>();
    hub.Setup(h => h.Clients).Returns(clients.Object);
    clients.Setup(c => c.User(UserId.ToString("D"))).Returns(userConnections.Object);
    DataChange sent = null;
    userConnections.Setup(u => u.Changed(It.IsAny<DataChange>()))
        .Callback<DataChange>(change => sent = change)
        .Returns(Task.CompletedTask);
    var entryId = Guid.NewGuid();
    var sut = new ChangeNotifier(hub.Object, new Mock<IReportCache>().Object);

    //Act
    await sut.NotifyAsync(UserId, ChangedEntity.TimeEntry, ChangeKind.Deleted, entryId);

    //Assert
    sent.Should().BeEquivalentTo(new { Entity = ChangedEntity.TimeEntry, Kind = ChangeKind.Deleted, Id = entryId });
    clients.Verify(c => c.User(It.IsAny<string>()), Times.Once());
    clients.VerifyGet(c => c.All, Times.Never());
}
```

```csharp
// Pattern
var hub = new Mock<IHubContext<ChangesHub, IChangesClient>>();
//A recursive setup: the mock behind hub.Clients is created on the way.
hub.Setup(h => h.Clients.User(It.IsAny<string>()).Changed(It.IsAny<DataChange>()))
    .Callback(() => order.Add("notify"))
    .Returns(Task.CompletedTask);
```

**Watch for.**
- `VerifyGet(c => c.All, Times.Never())` is the unit-level form of "one user's
  change is never broadcast"; WorkSite's integration test
  `one_users_changes_are_not_announced_to_another_user` (in
  `Hubs/ChangesHubTests.cs`) proves the same over real connections.
- A mock reached through a recursive setup can be fetched afterwards with
  `Mock.Get(hub.Object.Clients)` if a test needs to verify on it.

**See also.** "Send from the server side in a test through the hub context,
and resend until heard" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md.
