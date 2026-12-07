# CodeBrix.WebPlatform Blueprints: Testing: mocking with TestMocks

These recipes cover unit tests of a CodeBrix.WebPlatform backend written with
xUnit v3, the CodeBrix.TestMocks library and SilverAssertions, in a project of
their own that needs no Docker, no database and no web host. They start with
where such a project sits beside the Docker-backed integration tests and how
to decide what to mock and what to run for real, then go through the mocking
library one technique at a time: matching a call's arguments precisely,
capturing what a dependency was given, answering differently on successive
calls, failing on cue - including a library's own interface throwing its own
exceptions - verifying calls, counts and the absence of calls, strict mocks,
the order of two side effects, a log line through a mocked `ILogger`, letting
`[AutoMockData]` build the class under test, and waiting for an effect that
arrives on another thread. A table of the SilverAssertions idioms the tests
rely on sits with the project set-up at the start, so every failure says what
was expected and what came instead.

The examples are written against a WorkSite-shaped backend: its repositories,
its change notifier and hubs, and a report cache in front of a repository with
Redis behind it (the caching recipes in BLUEPRINTS-RedisCaching.md build that
cache). Reach for this file when you are writing the first mock-based test of
a backend class, or when a test needs one particular mocking technique and you
want the exact TestMocks call and its pitfalls. The recipes that apply these
techniques to controllers, hubs, the clock and randomness are in
BLUEPRINTS-Testing-ControllersHubsAndSeams.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Keep mocked unit tests in their own project beside the Docker-backed tests](#keep-mocked-unit-tests-in-their-own-project-beside-the-docker-backed-tests)
- [Decide what to mock and what to run for real](#decide-what-to-mock-and-what-to-run-for-real)
- [Write the assertions with SilverAssertions so a failure explains itself](#write-the-assertions-with-silverassertions-so-a-failure-explains-itself)
- [Match a call's arguments precisely](#match-a-calls-arguments-precisely)
- [Capture what a dependency was given](#capture-what-a-dependency-was-given)
- [Return different answers on successive calls](#return-different-answers-on-successive-calls)
- [Make a dependency fail and check what the code turns the failure into](#make-a-dependency-fail-and-check-what-the-code-turns-the-failure-into)
- [Mock a library's interface to produce a failure on cue](#mock-a-librarys-interface-to-produce-a-failure-on-cue)
- [Verify what was called, how often, and that nothing else was](#verify-what-was-called-how-often-and-that-nothing-else-was)
- [Choose a strict mock to prove a dependency is never asked](#choose-a-strict-mock-to-prove-a-dependency-is-never-asked)
- [Check that two side effects happen in the right order](#check-that-two-side-effects-happen-in-the-right-order)
- [Verify a log line through a mocked ILogger](#verify-a-log-line-through-a-mocked-ilogger)
- [Let AutoMockData build the class under test and its mocks](#let-automockdata-build-the-class-under-test-and-its-mocks)
- [Wait in a test for something that happens on another thread](#wait-in-a-test-for-something-that-happens-on-another-thread)

## Related blueprints

- [BLUEPRINTS-Testing-ControllersHubsAndSeams.md](BLUEPRINTS-Testing-ControllersHubsAndSeams.md) - the same techniques applied to controllers, hubs, a mocked clock and randomness
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - the real Redis server behind the cache these mocks stand in for, and tests of generated documents and content
- [BLUEPRINTS-Testing-ProjectsAndAssertions.md](BLUEPRINTS-Testing-ProjectsAndAssertions.md) - the test projects, the runner and the assertions the WorkSite sample's own tests use
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - the integration tests through the real pipeline that the unit tests sit beside
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - the cache and the Redis interfaces the examples mock
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## The unit test project and what to mock

### Keep mocked unit tests in their own project beside the Docker-backed tests

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests` (`WorkSite.Api.Tests`, `WorkSite.Core.Tests`, `WorkSite.DataAccess.Tests`, each named for the project it tests)

**When you want this.** The backend's integration tests start PostgreSQL in
Docker and fail, rather than skip, when Docker is missing. Unit tests whose
every dependency is a mock need none of that. A separate project for them runs
in moments on any machine, and the name says what kind of test lives there.

**The shape.** The mock-based tests in this file and in
BLUEPRINTS-Testing-ControllersHubsAndSeams.md are written against a
WorkSite-shaped backend. Their project, `backend/tests/WorkSite.Api.UnitTests`
in these examples, references the API project and the test stack: xUnit v3,
the TestMocks library and SilverAssertions - and NOT CodeBrix.Docker. It sits in
the solution's Tests folder next to `WorkSite.Api.Tests` (the real pipeline
over real PostgreSQL, and Redis where the backend uses it), so
`dotnet test --solution` runs both.

**Code.**

```xml
<!-- Pattern -->
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <OutputType>Exe</OutputType>
    <IsPackable>false</IsPackable>
    <RootNamespace>WorkSite.Api.UnitTests</RootNamespace>
  </PropertyGroup>

  <!--
    Unit tests of the API's own classes, every dependency a mock: no Docker, no database, no Redis,
    no web host. What needs the real thing is in WorkSite.Api.Tests.
  -->
  <ItemGroup>
    <ProjectReference Include="..\..\WorkSite.Api\WorkSite.Api.csproj" />
  </ItemGroup>

  <!-- The package references: the TestMocks library, SilverAssertions, xunit.v3,
       xunit.runner.visualstudio and Microsoft.NET.Test.Sdk (see Watch for). -->

</Project>
```

```xml
<!-- Pattern -->
<Solution>
  <Folder Name="/Tests/">
    <Project Path="backend/tests/WorkSite.Api.Tests/WorkSite.Api.Tests.csproj" />
    <Project Path="backend/tests/WorkSite.Api.UnitTests/WorkSite.Api.UnitTests.csproj" />
    <Project Path="backend/tests/WorkSite.Core.Tests/WorkSite.Core.Tests.csproj" />
    <Project Path="backend/tests/WorkSite.DataAccess.Tests/WorkSite.DataAccess.Tests.csproj" />
    <Project Path="build/WorkSite.BuildFrontend.Tests/WorkSite.BuildFrontend.Tests.csproj" />
  </Folder>
```

The test files follow the family's naming: `<ClassUnderTest>Tests.cs`, methods
`MemberName_snake_case_description`, `//Arrange //Act //Assert` comments, and
the folders mirror the API project (`Caching/`, `Controllers/`, `Hubs/`, plus
`TestDoubles/` for the helpers every test uses).

**Watch for.**
- The TestMocks library and the test framework must be on compatible
  releases. The library brings `xunit.v3.extensibility.core` as a dependency
  of its own; if the project's `xunit.v3` reference is older than the release
  that dependency asks for, restore reports NU1608 ("package version outside
  of dependency constraint") - a warning, so a zero-warnings build fails. Raise
  `xunit.v3` to a stable release that matches; the project file is the source
  of truth for which releases the project uses.
- `global.json` beside the solution must select the Microsoft Testing Platform
  runner (`"test": { "runner": "Microsoft.Testing.Platform" }`), as the
  CodeBrix.WebPlatform repository's does, and `--nologo` must not be passed to `dotnet test` (TestMocks
  AGENT-README, INSTALLATION).
- A class name can appear in both projects (`TimerHubTests` is a unit test in
  one and a SignalR-over-WebSocket test in the other); the namespaces keep them
  apart.

**See also.** CodeBrix.TestMocks AGENT-README, MINIMUM VIABLE PROJECT; "Run
the tests on Microsoft.Testing.Platform from the repository's global.json" and
"Put the test projects in a Tests folder of the sample's solution" in
BLUEPRINTS-Testing-ProjectsAndAssertions.md.

### Decide what to mock and what to run for real

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests` (DataAccess and Api tests on a real PostgreSQL)

**When you want this.** Before writing a test, choose its kind. The WorkSite
sample answers half the question already: every repository is tested against a
real PostgreSQL, and every endpoint and hub through the real pipeline, because
SQL and HTTP behaviour are exactly what a mock would get wrong. Mocks earn
their place where the real thing cannot show what the test is about.

**The shape.** Each part of the backend gets the kind of test that can show
its behaviour (the unit test project and the Redis rows belong to the
WorkSite-shaped examples of these files):

| What is tested | Kind | Why |
|---|---|---|
| SQL, schema, user isolation in queries | real PostgreSQL in Docker (`WorkSite.DataAccess.Tests`) | the database is the behaviour |
| routes, auth, cookies, status codes, contract shape, hubs over WebSocket | real pipeline over real PostgreSQL (and Redis) (`WorkSite.Api.Tests`) | the framework is the behaviour |
| a controller's or hub's own decisions, ordering of side effects, failure handling, clock and randomness | mocks (`WorkSite.Api.UnitTests`) | only the class's own logic is under test, and failures must happen on cue |
| Redis commands, expiry, pub/sub delivery | real Redis in Docker | the server is the behaviour |
| what a cache does when Redis fails | a mocked `IDatabase` | a real server cannot be made to fail on cue |

A test may mix the two: a relay test runs on a real Redis server and puts mocks
where SignalR would be (see "Wait in a test for something that happens on
another thread").

**Code.**

```csharp
// Pattern
/// <summary>
/// What the cache does when Redis fails - the one thing a real server cannot be made to do on cue.
/// The commands themselves are tested against a real server in WorkSite.Api.Tests.
/// </summary>
public class RedisReportCacheTests
```

```csharp
// Pattern
//The hub's collaborators. RunningTimers is real: it is a small in-memory class of the
//application's own, and the real one is simpler than a mock of it would be.
private readonly RunningTimers _timers = new();
private readonly Mock<IProjectRepository> _projects = new();
private readonly Mock<ITimeEntryRepository> _entries = new();
private readonly Mock<IChangeNotifier> _changes = new();
private readonly Mock<TimeProvider> _clock = new();
private readonly Mock<ITimerClient> _userConnections = new();
```

**Watch for.**
- Do not mock what you own and is cheap to build: an in-memory class, a
  model, a pure function (`ReportCacheKeys` is tested with plain assertions).
- A mock of a library interface (`IDatabase`, `IHubContext`) checks only that
  your code made the call you expected; keep one real-server test for each
  such call so the call is proved to work.
- TestMocks does not fake HTTP, databases, the clock or the file system; mock
  your own abstractions over them (TestMocks AGENT-README, WHAT THIS PACKAGE
  DOES NOT DO). For the clock, .NET's abstract `TimeProvider` is that
  abstraction (see "Read the clock through TimeProvider and stop it in a
  test" in BLUEPRINTS-Testing-ControllersHubsAndSeams.md).

**See also.** BLUEPRINTS-Testing-DatabaseContainers.md, starting at "Create a
throw-away PostgreSQL container with labels, a free port and a TCP health
check", for the real-database half.

### Write the assertions with SilverAssertions so a failure explains itself

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests` and `CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests` (SilverAssertions throughout)

**When you want this.** Every test. The assertion's failure message is the
first thing a reader sees; the right assertion says what was expected and
what came instead.

**The shape.** The idioms these tests rely on, each with the reason to prefer
it:

| Need | Assertion |
|---|---|
| narrow a type and keep going | `result.Should().BeOfType<ObjectResult>().Which...` |
| the very object, not a copy | `Should().BeSameAs(expected)` |
| some properties of an object | `Should().BeEquivalentTo(new { A = 1, B = 2 })` |
| a whole graph, order of lists included | `BeEquivalentTo(expected, o => o.WithStrictOrdering())` |
| a list in this exact order | `Should().Equal("invalidate", "notify")` |
| exactly one item, then about it | `Should().ContainSingle().Which...` |
| one dictionary entry's value | `Should().ContainKey("projectId").WhoseValue...` |
| a duration near a value | `ttl.Value.Should().BeCloseTo(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(10))` |
| an async failure | `await act.Should().ThrowAsync<T>().WithMessage("*part*")` |
| an async success | `await act.Should().NotThrowAsync()` |
| something that finishes later | `await tcs.Should().CompleteWithinAsync(timeout)` |

**Code.**

```csharp
// Pattern
cached.Should().BeEquivalentTo(Summary(), options => options.WithStrictOrdering());
```

```csharp
// Pattern
var ttl = await db.KeyTimeToLiveAsync(key);
ttl.Should().NotBeNull();
ttl.Value.Should().BeCloseTo(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(10));
```

```csharp
// Pattern
JsonSerializer.Deserialize<ChangeMessage>((string)published.Should().ContainSingle().Which)
    .Should().BeEquivalentTo(new { UserId, Entity = ChangedEntity.Project, Kind = ChangeKind.Deleted, Id = id });
```

**Watch for.**
- `BeEquivalentTo` ignores order in collections; `Equal` does not. Choose by
  whether order is part of the contract.
- `BeCloseTo` on numbers is for integral types (with an unsigned delta); use
  `BeApproximately` for `decimal` and `double` (SilverAssertions AGENT-README,
  pitfall 5).
- A `.Should()` on something that is already an assertion is a compile error
  by design.

## Setting up what a mock answers

### Match a call's arguments precisely

**When you want this.** A verification or setup must say which call it means:
this user, a query with this grouping, this exact cancellation token.
`It.IsAny<T>()` everywhere lets a wrong call through and fails later, somewhere
less clear.

**The shape.** Plain values match by equality; `It.Is<T>(predicate)` matches
on the parts that matter; `It.IsAny<T>()` is for the arguments the test does
not care about. In a setup or verify expression every argument must be written
out, including optional ones.

**Code.**

```csharp
// Pattern
[Fact]
public async Task GetSummaryAsync_passes_the_request_token_to_the_database()
{
    //Arrange
    using var request = new CancellationTokenSource();
    var cache = new Mock<IReportCache>();
    var database = new Mock<IReportRepository>();
    database.Setup(d => d.GetSummaryAsync(It.IsAny<Guid>(), It.IsAny<ReportQuery>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(new ReportSummary());
    var sut = new CachedReportRepository(database.Object, cache.Object);

    //Act
    await sut.GetSummaryAsync(UserId, October(), request.Token);

    //Assert
    database.Verify(d => d.GetSummaryAsync(UserId, It.Is<ReportQuery>(q => q.GroupBy == ReportGroupBy.Project), request.Token),
        Times.Once());
}
```

```csharp
// Pattern
[Theory]
[InlineData("project", ReportGroupBy.Project)]
[InlineData(" WEEK ", ReportGroupBy.Week)]
[InlineData("month", ReportGroupBy.Month)]
public async Task Summary_reads_the_grouping_as_text(string groupBy, ReportGroupBy expected)
{
    //Arrange
    var reports = new Mock<IReportRepository>();
    reports.Setup(r => r.GetSummaryAsync(It.IsAny<Guid>(), It.IsAny<ReportQuery>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(new ReportSummary());
    var sut = Create(reports.Object, TimeProvider.System);

    //Act
    await sut.Summary(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), groupBy, null, null,
        TestContext.Current.CancellationToken);

    //Assert
    reports.Verify(r => r.GetSummaryAsync(UserId, It.Is<ReportQuery>(q => q.GroupBy == expected), It.IsAny<CancellationToken>()),
        Times.Once());
}
```

**Watch for.**
- The repository methods end in `CancellationToken cancellationToken =
  default`. An expression tree cannot leave an optional argument out (C# error
  CS0854), so every setup and verify names it - usually
  `It.IsAny<CancellationToken>()`.
- A request object (`ReportQuery`) is a new instance per call, so equality by
  reference fails; match its properties with `It.Is`.
- Pass `TestContext.Current.CancellationToken` to the code under test where it
  takes a token: xUnit v3 flags tests that do not (xUnit1051).

### Capture what a dependency was given

**When you want this.** The assertion is about the object the code under test
built and passed on - the query a controller made from its query string, the
input a hub gave the repository - and several of its properties matter at once.

**The shape.** Two ways: a typed `Callback<...>` that stores the argument in a
local, or `Capture.In(list)` written in place of the argument. Then assert on
the captured object with a partial, anonymous expectation in
`BeEquivalentTo` - only the members the expectation names are compared.

**Code.**

```csharp
// Pattern
ReportQuery asked = null;
var summary = new ReportSummary();
reports.Setup(r => r.GetSummaryAsync(UserId, It.IsAny<ReportQuery>(), It.IsAny<CancellationToken>()))
    .Callback<Guid, ReportQuery, CancellationToken>((_, query, _) => asked = query)
    .ReturnsAsync(summary);
```

```csharp
// Pattern
asked.Should().BeEquivalentTo(new
{
    From = new DateOnly(2026, 2, 1),
    To = new DateOnly(2026, 2, 28),
    GroupBy = ReportGroupBy.Client,
});
```

```csharp
// Pattern
var stored = new List<ReportSummary>();
cache.Setup(c => c.SetSummaryAsync(UserId, query, Capture.In(stored))).Returns(Task.CompletedTask);
```

```csharp
// Pattern
stored.Should().ContainSingle().Which.Should().BeSameAs(computed);
```

**Watch for.**
- The callback's type arguments must match the method's parameters in order,
  optional ones included (`Guid, ReportQuery, CancellationToken`).
- `Callback` comes before `ReturnsAsync` in the chain for a method that returns
  a value.
- With an anonymous expectation, leave out what you do not care about; do not
  try `Excluding(...)` on it (SilverAssertions AGENT-README, pitfall 6).

### Return different answers on successive calls

**When you want this.** The same call must answer differently the second time:
a delete that succeeds and then finds nothing, a read that works and then
times out.

**The shape.** `SetupSequence(...)` lists one answer per call;
`ReturnsAsync` and `ThrowsAsync` work in a sequence as they do in a setup.

**Code.**

```csharp
// Pattern
[Fact]
public async Task Delete_answers_404_the_second_time()
{
    //Arrange
    var id = Guid.NewGuid();
    _entries.SetupSequence(e => e.DeleteAsync(UserId, id, It.IsAny<CancellationToken>()))
        .ReturnsAsync(true)
        .ReturnsAsync(false);
    var sut = CreateController();

    //Act
    var first = await sut.Delete(id, TestContext.Current.CancellationToken);
    var second = await sut.Delete(id, TestContext.Current.CancellationToken);

    //Assert
    first.Should().BeOfType<NoContentResult>();
    second.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(404);
    _changes.Verify(c => c.NotifyAsync(UserId, ChangedEntity.TimeEntry, ChangeKind.Deleted, id), Times.Once());
}
```

**Watch for.**
- The verification at the end shows the point of the test: the change notice
  goes out once, for the delete that happened.
- For a clock read several times, the same tool applies (see "Step a mocked
  clock through a sequence of instants" in
  BLUEPRINTS-Testing-ControllersHubsAndSeams.md).

### Make a dependency fail and check what the code turns the failure into

**When you want this.** The interesting branch runs only when a dependency
throws: a foreign key that vanished between the check and the insert, a
database that timed out. A mock throws on cue; the test then checks both the
answer and what did NOT happen afterwards.

**The shape.** `ThrowsAsync(exception)` on an async setup. If the code turns
the exception into an answer, assert the answer; if it lets the exception
through, wrap the call in a `Func<Task>` and assert with SilverAssertions'
`ThrowAsync<T>()` - awaited.

**Code.**

```csharp
// Pattern
[Fact]
public async Task Create_turns_a_project_deleted_meanwhile_into_a_validation_error()
{
    //Arrange
    var project = GivenProject();
    _entries.Setup(e => e.CreateAsync(UserId, It.IsAny<TimeEntryInput>(), It.IsAny<CancellationToken>()))
        .ThrowsAsync(new ReferenceNotFoundException("project_id"));
    var sut = CreateController();

    //Act
    var result = await sut.Create(Request(project.Id), TestContext.Current.CancellationToken);

    //Assert
    result.Should().BeOfType<ObjectResult>().Which.Value.Should().BeOfType<ApiProblem>()
        .Which.Errors.Should().ContainKey("projectId");
    _changes.Verify(c => c.NotifyAsync(It.IsAny<Guid>(), It.IsAny<ChangedEntity>(), It.IsAny<ChangeKind>(), It.IsAny<Guid>()),
        Times.Never());
}
```

```csharp
// Pattern
[Fact]
public async Task GetSummaryAsync_does_not_cache_when_the_database_fails()
{
    //Arrange
    var cache = new Mock<IReportCache>();
    var database = new Mock<IReportRepository>();
    database.Setup(d => d.GetSummaryAsync(It.IsAny<Guid>(), It.IsAny<ReportQuery>(), It.IsAny<CancellationToken>()))
        .ThrowsAsync(new TimeoutException("The database did not answer."));
    var sut = new CachedReportRepository(database.Object, cache.Object);

    //Act
    var act = () => sut.GetSummaryAsync(UserId, October(), TestContext.Current.CancellationToken);

    //Assert
    await act.Should().ThrowAsync<TimeoutException>().WithMessage("*did not answer*");
    cache.Verify(c => c.SetSummaryAsync(It.IsAny<Guid>(), It.IsAny<ReportQuery>(), It.IsAny<ReportSummary>()), Times.Never());
}
```

**Watch for.**
- An un-awaited `ThrowAsync` passes silently (SilverAssertions AGENT-README,
  pitfall 4). `await` every async assertion, `WithMessage` included.
- `WithMessage` takes a wildcard pattern (`*` and `?`), not a regular
  expression.
- `ThrowsAsync` returns a faulted task, as a real async method does;
  `Throws` throws during the call itself, which behaves differently for code
  that starts several calls before awaiting them.

### Mock a library's interface to produce a failure on cue

**When you want this.** The code must survive a failure of something it does
not own - Redis unreachable, a command timing out - and a real server will not
fail on cue.

**The shape.** CodeBrix.Redis is used through interfaces
(`IConnectionMultiplexer`, `IDatabase`), so a mock of the multiplexer can hand
out a mocked database whose calls throw the library's own exception types.
The application's code, prefixing view included, runs for real on top of the
mock. The commands themselves are proved against a real server in a separate
test (see "Test the cache against a real Redis server with a key prefix per
test" in BLUEPRINTS-Testing-DocumentsCachesAndContent.md).

**Code.**

```csharp
// Pattern
private readonly Mock<IDatabase> _database = new();
private readonly Mock<ILogger<RedisReportCache>> _logger = new();

private RedisReportCache CreateCache()
{
    var redis = new Mock<IConnectionMultiplexer>();
    redis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(_database.Object);
    return new RedisReportCache(redis.Object, new CacheSettings { KeyPrefix = "worksite:" }, _logger.Object);
}
```

```csharp
// Pattern
[Fact]
public async Task GetSummaryAsync_is_a_miss_when_redis_cannot_be_reached()
{
    //Arrange
    _database.Setup(d => d.HashGetAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<CommandFlags>()))
        .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, CommandFlags.None, "No connection is available."));
    var sut = CreateCache();

    //Act
    var cached = await sut.GetSummaryAsync(UserId, Query());

    //Assert
    cached.Should().BeNull();
    _logger.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<RedisConnectionException>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()),
        Times.Once());
}
```

```csharp
// Pattern
[Fact]
public async Task GetSummaryAsync_reads_the_users_hash_under_the_application_prefix()
{
    //Arrange
    _database.Setup(d => d.HashGetAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<CommandFlags>()))
        .ReturnsAsync(RedisValue.Null);
    var sut = CreateCache();

    //Act
    await sut.GetSummaryAsync(UserId, Query());

    //Assert
    _database.Verify(d => d.HashGetAsync((RedisKey)"worksite:reports:c0ffee0012344abc8def001122334455",
        (RedisValue)"2026-10-01|2026-10-31|client|-|-", CommandFlags.None), Times.Once());
}
```

**Watch for.**
- `GetDatabase(int db = -1, object asyncState = null)` has optional
  parameters; the setup must name both.
- The exception constructors without `CommandFlags` are marked obsolete (a
  CS0618 warning, so the 0-warnings bar fails); use the overloads that take
  `CommandFlags`.
- The prefix test shows that `WithKeyPrefix` wraps whatever database it is
  given: the mock receives the prefixed key, exactly what a server would.
- A mocked `IDatabase` cannot tell you that a command is valid or that a
  transaction commits - keep those for the real server.

## Verifying what happened

### Verify what was called, how often, and that nothing else was

**When you want this.** The behaviour under test is a side effect: a notice
sent once, a store never written, a property never read.

**The shape.** `Verify(expression, Times.X())` for methods, `VerifyGet` for
property reads, `VerifyNoOtherCalls()` for "and nothing besides what I
verified or set up". `Times` offers `Once`, `Never`, `AtLeastOnce`,
`Exactly(n)`, `Between(...)` and more.

**Code.**

```csharp
// Pattern
clients.Verify(c => c.User(It.IsAny<string>()), Times.Once());
clients.VerifyGet(c => c.All, Times.Never());
```

```csharp
// Pattern
_entries.Verify(e => e.CreateAsync(It.IsAny<Guid>(), It.IsAny<TimeEntryInput>(), It.IsAny<CancellationToken>()), Times.Never());
_changes.VerifyNoOtherCalls();
```

```csharp
// Pattern
[Fact]
public async Task Summary_rejects_a_range_that_ends_before_it_starts()
{
    //Arrange
    var reports = new Mock<IReportRepository>();
    var sut = Create(reports.Object, TimeProvider.System);

    //Act
    var result = await sut.Summary(new DateOnly(2026, 10, 31), new DateOnly(2026, 10, 1), null, null, null,
        TestContext.Current.CancellationToken);

    //Assert
    result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(400);
    reports.VerifyNoOtherCalls();
}
```

**Watch for.**
- `VerifyNoOtherCalls` fails on any call that no earlier `Verify` covered; a
  setup alone does not count as verified. Verify the calls you expect first,
  then call it.
- Verify against the mock the code under test actually received. With
  hand-built mocks that is automatic; with auto-generated ones it needs
  `[Frozen]` (see "Let AutoMockData build the class under test and its
  mocks").

### Choose a strict mock to prove a dependency is never asked

**When you want this.** The point of the test is that a dependency is not
touched at all: a cache hit must not reach the database, an invalid request
must not reach the repository, the export must bypass the cache.

**The shape.** `new Mock<T>(MockBehavior.Strict)` with no setups throws a
`MockException` on any call, so the test fails at the offending call with its
name in the message. Everything else stays loose (the default), so unrelated
calls do not break the test.

**Code.**

```csharp
// Pattern
[Fact]
public async Task GetSummaryAsync_returns_a_cached_summary_without_asking_the_database()
{
    //Arrange
    var query = October();
    var cachedSummary = new ReportSummary { TotalHours = 12.5m };
    var cache = new Mock<IReportCache>();
    cache.Setup(c => c.GetSummaryAsync(UserId, query)).ReturnsAsync(cachedSummary);
    //Strict: any call the test did not set up throws, so "the database was never asked" is
    //checked by the mock itself.
    var database = new Mock<IReportRepository>(MockBehavior.Strict);
    var sut = new CachedReportRepository(database.Object, cache.Object);

    //Act
    var summary = await sut.GetSummaryAsync(UserId, query, TestContext.Current.CancellationToken);

    //Assert
    summary.Should().BeSameAs(cachedSummary);
    cache.Verify(c => c.SetSummaryAsync(It.IsAny<Guid>(), It.IsAny<ReportQuery>(), It.IsAny<ReportSummary>()), Times.Never());
}
```

```csharp
// Pattern
[Fact]
public async Task Create_rejects_a_work_date_two_days_after_the_clocks_today()
{
    //Arrange
    var projects = new Mock<IProjectRepository>(MockBehavior.Strict);
    var sut = new TimeEntriesController(_entries.Object, projects.Object, _clients.Object, _changes.Object, Clock.At(Now).Object)
    {
        ControllerContext = SignedIn.Controller(UserId),
    };
    var request = Request(Guid.NewGuid());
    request.WorkDate = new DateOnly(2026, 3, 4);

    //Act
    var result = await sut.Create(request, TestContext.Current.CancellationToken);

    //Assert
    result.Should().BeOfType<ObjectResult>().Which.Value.Should().BeOfType<ApiProblem>()
        .Which.Errors.Should().ContainKey("workDate");
}
```

**Watch for.**
- Strict everywhere makes every refactor break tests that are not about it.
  Use it for the one dependency the test is about; the TestMocks AGENT-README
  advises loose plus `VerifyNoOtherCalls()` as the alternative.
- A strict mock's exception is thrown inside the code under test. If that code
  catches broad exceptions, the failure can turn into a wrong answer instead
  of a failed test - assert the answer too.

### Check that two side effects happen in the right order

**When you want this.** Order is part of the contract. The change notifier
must clear the user's cached reports BEFORE it tells the user's tabs, because a
tab that hears "your data changed" asks again at once and must not be answered
from the cache.

**The shape.** Two ways, both in the TestMocks library. A callback log: each
setup appends a name to a list, and the test asserts the list with `Equal`
(order matters, unlike `BeEquivalentTo`). A `MockSequence`: strict mocks whose
setups are made `InSequence`, so a call out of turn throws.

**Code.**

```csharp
// Pattern
[Fact]
public async Task NotifyAsync_clears_the_users_reports_before_telling_the_connections()
{
    //Arrange
    var order = new List<string>();
    var cache = new Mock<IReportCache>();
    cache.Setup(c => c.InvalidateAsync(UserId)).Callback(() => order.Add("invalidate")).Returns(Task.CompletedTask);
    var hub = new Mock<IHubContext<ChangesHub, IChangesClient>>();
    //A recursive setup: the mock behind hub.Clients is created on the way.
    hub.Setup(h => h.Clients.User(It.IsAny<string>()).Changed(It.IsAny<DataChange>()))
        .Callback(() => order.Add("notify"))
        .Returns(Task.CompletedTask);
    var sut = new ChangeNotifier(hub.Object, cache.Object);

    //Act
    await sut.NotifyAsync(UserId, ChangedEntity.Project, ChangeKind.Updated, Guid.NewGuid());

    //Assert
    order.Should().Equal("invalidate", "notify");
}
```

```csharp
// Pattern
[Fact]
public async Task NotifyAsync_runs_the_two_steps_in_a_strict_sequence()
{
    //Arrange
    var sequence = new MockSequence();
    var cache = new Mock<IReportCache>(MockBehavior.Strict);
    var userConnections = new Mock<IChangesClient>(MockBehavior.Strict);
    cache.InSequence(sequence).Setup(c => c.InvalidateAsync(UserId)).Returns(Task.CompletedTask);
    userConnections.InSequence(sequence).Setup(u => u.Changed(It.IsAny<DataChange>())).Returns(Task.CompletedTask);
    var hub = new Mock<IHubContext<ChangesHub, IChangesClient>>();
    hub.Setup(h => h.Clients.User(UserId.ToString("D"))).Returns(userConnections.Object);
    var sut = new ChangeNotifier(hub.Object, cache.Object);

    //Act
    var act = () => sut.NotifyAsync(UserId, ChangedEntity.Client, ChangeKind.Created, Guid.NewGuid());

    //Assert
    await act.Should().NotThrowAsync();
    cache.VerifyAll();
    userConnections.VerifyAll();
}
```

**Watch for.**
- Use strict mocks with `MockSequence`. On a loose mock a call out of turn
  matches no setup and quietly returns a default value, so nothing fails.
- `VerifyAll()` at the end proves both steps ran; the sequence alone proves
  only that nothing ran out of turn.
- Check that such a test can fail: swapping the two lines in the notifier
  makes both tests above fail ("Expected order to be equal to {"invalidate",
  "notify"}, but {"notify", "invalidate"} differs at index 0", and a
  MockException "invocation failed with mock behavior Strict").

### Verify a log line through a mocked ILogger

**When you want this.** Logging is part of the behaviour: a cache that
swallows a Redis outage must say so in the log, or nobody will ever know the
cache is off.

**The shape.** `ILogger<T>.Log` is a generic method (`Log<TState>`); the state
type is internal to the logging extensions. TestMocks' type matcher
`It.IsAnyType` stands in for it, so one `Verify` matches "a warning, with this
exception type, whatever the message object".

**Code.**

```csharp
// Pattern
_logger.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
        It.IsAny<RedisConnectionException>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()),
    Times.Once());
```

```csharp
// Pattern
_logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
        It.IsAny<RedisTimeoutException>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()),
    Times.Once());
```

**Watch for.**
- `LogWarning(...)` and friends are extension methods; a mock cannot see them.
  Verify the interface method they all call, `Log`, as above.
- Assert the level and the exception type; leave the text to the code - a
  test that pins a log message's wording breaks on every edit of it.
- Where the log does not matter, pass `NullLogger<T>.Instance` (from the
  logging abstractions) instead of a mock.

## Less ceremony, and effects that arrive later

### Let AutoMockData build the class under test and its mocks

**When you want this.** A class has several interface dependencies and the
test needs a few anonymous values (a user id, a query, a summary). Writing
`new Mock<...>()` and `new ...()` for each is noise.

**The shape.** `[Theory, AutoMockData]` (TestMocks) generates every parameter:
values for the plain types, mocks for interfaces and abstract classes, and the
class under test built from them. `[Frozen]` on a mock parameter makes the
class under test receive that same mock, so the test can set it up and verify
it.

**Code.**

```csharp
// Pattern
[Theory, AutoMockData]
public async Task GetSummaryAsync_caches_what_the_database_computed(
    [Frozen] Mock<IReportCache> cache,
    [Frozen] Mock<IReportRepository> database,
    Guid userId,
    ReportQuery query,
    ReportSummary computed,
    CachedReportRepository sut)
{
    //Arrange
    //AutoMockData configures every member of a mock to return generated values, so a miss has
    //to be set up: unconfigured, the cache would "hit" with a made-up summary.
    cache.Setup(c => c.GetSummaryAsync(userId, query)).ReturnsAsync((ReportSummary)null);
    database.Setup(d => d.GetSummaryAsync(userId, query, It.IsAny<CancellationToken>())).ReturnsAsync(computed);

    //Act
    var summary = await sut.GetSummaryAsync(userId, query, TestContext.Current.CancellationToken);

    //Assert
    summary.Should().BeSameAs(computed);
    cache.Verify(c => c.SetSummaryAsync(userId, query, computed), Times.Once());
}
```

The usings it needs:

```csharp
// Pattern
using CodeBrix.TestMocks.AutoFixture.AutoMock.Data;
using CodeBrix.TestMocks.AutoFixture.Xunit3;
using CodeBrix.TestMocks.Mocking;
```

**Watch for.**
- Without `[Frozen]` the mock you configure and the mock the class received
  are different instances, and `Verify` says the call never happened (TestMocks
  AGENT-README, pitfall 3).
- `[AutoMockData]` turns on `ConfigureMembers`: an unconfigured member of a
  mock returns a generated value, not null. A test that needs "nothing there"
  (a cache miss) must set it up - the opposite of a hand-made loose mock.
- Generated values are arbitrary; assert relationships (what went in came
  out), never their content.
- A controller is a poor fit for auto-building: `ControllerBase` has many
  settable properties the fixture would try to fill. Build controllers by hand
  (see "Unit-test a controller action with mocked repositories" in
  BLUEPRINTS-Testing-ControllersHubsAndSeams.md).

### Wait in a test for something that happens on another thread

**When you want this.** The effect arrives later and elsewhere: a message
published on Redis is delivered by a background service on its own loop. A
`Task.Delay` guess makes the test slow or flaky.

**The shape.** A `TaskCompletionSource` is completed from the mock's callback.
The test awaits it with SilverAssertions' `CompleteWithinAsync(timeout)`, which
fails with a clear message when the time runs out and, for a
`TaskCompletionSource<T>`, hands the result on through `.Which`. Redis is the
real server here; the mocks stand where SignalR would be.

**Code.**

```csharp
// Pattern
/// <summary>Starts one instance's relay over a mocked hub whose user connections are <paramref name="userConnections"/>.</summary>
private async Task StartInstanceAsync(Mock<IChangesClient> userConnections)
{
    var hub = new Mock<IHubContext<ChangesHub, IChangesClient>>();
    hub.Setup(h => h.Clients.User(HubUserIdProvider.IdOf(UserId))).Returns(userConnections.Object);
    var relay = new RedisChangeRelay(await ConnectAsync(), hub.Object, _keyPrefix, NullLogger<RedisChangeRelay>.Instance);
    await relay.StartAsync(TestContext.Current.CancellationToken);
    _relays.Add(relay);
}
```

```csharp
// Pattern
[Fact]
public async Task NotifyAsync_reaches_the_users_connections_on_every_instance()
{
    //Arrange
    var onFirst = new TaskCompletionSource<DataChange>(TaskCreationOptions.RunContinuationsAsynchronously);
    var onSecond = new TaskCompletionSource<DataChange>(TaskCreationOptions.RunContinuationsAsynchronously);
    var firstConnections = new Mock<IChangesClient>();
    firstConnections.Setup(c => c.Changed(It.IsAny<DataChange>())).Callback<DataChange>(c => onFirst.TrySetResult(c))
        .Returns(Task.CompletedTask);
    var secondConnections = new Mock<IChangesClient>();
    secondConnections.Setup(c => c.Changed(It.IsAny<DataChange>())).Callback<DataChange>(c => onSecond.TrySetResult(c))
        .Returns(Task.CompletedTask);
    await StartInstanceAsync(firstConnections);
    await StartInstanceAsync(secondConnections);
    var notifier = await CreateNotifierAsync();
    var entryId = Guid.NewGuid();

    //Act
    await notifier.NotifyAsync(UserId, ChangedEntity.TimeEntry, ChangeKind.Created, entryId);

    //Assert
    var expected = new { Entity = ChangedEntity.TimeEntry, Kind = ChangeKind.Created, Id = entryId };
    (await onFirst.Should().CompleteWithinAsync(TimeSpan.FromSeconds(5))).Which.Should().BeEquivalentTo(expected);
    (await onSecond.Should().CompleteWithinAsync(TimeSpan.FromSeconds(5))).Which.Should().BeEquivalentTo(expected);
}
```

**Watch for.**
- `TaskCreationOptions.RunContinuationsAsynchronously` keeps the awaiting test
  code off the thread that completed the source (here, the relay's loop).
- `TrySetResult`, not `SetResult`: a second delivery would otherwise throw
  inside the relay, where the test never sees it.
- The test class owns what it started: `IAsyncLifetime.DisposeAsync` stops the
  relays and disposes the connections.

**See also.** "Test publish/subscribe delivery order on a real server" in
BLUEPRINTS-Testing-DocumentsCachesAndContent.md, the same relay checked for
order; "Start a throw-away Redis container for tests through CodeBrix.Docker"
there for the server.
