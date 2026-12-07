# CodeBrix.WebPlatform Blueprints: Testing: database containers

These recipes run a backend's tests against a real PostgreSQL server that the
test run starts and removes itself, through the CodeBrix.Docker library, with
nothing to set up on the machine but Docker. The first section builds that
server step by step: find out whether Docker is there and fail with a message
that says what to do (never skip), pull the image only when it is missing,
create a container with labels, a free port and a health check over TCP, wait
until it is healthy and takes a connection, and remove it when the run ends -
along with containers left behind by runs that were killed.

The second section gives every test class a database of its own on that
server: a class fixture that migrates a fresh database for the data-access
tests, and an API factory that only names a new database and lets the
backend's own start-up create it, so every run also exercises the start-up
path the deployment uses. The last section tests the data layer itself:
querying the database directly, pinning what was stored, a repository's
refusals, schema migrations with a broken script and several instances at
once, a scenario that proves one user never sees another's data, and demo data
that comes out the same on every machine.

Reach for this file when your tests need a real database, when a database
test run is slow or leaves containers behind, or when you want proof that SQL
does what the repository promises.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Find out whether Docker is there, and fail with a message that says what to do](#find-out-whether-docker-is-there-and-fail-with-a-message-that-says-what-to-do)
- [Pull the image only when it is missing](#pull-the-image-only-when-it-is-missing)
- [Create a throw-away PostgreSQL container with labels, a free port and a TCP health check](#create-a-throw-away-postgresql-container-with-labels-a-free-port-and-a-tcp-health-check)
- [Wait until the test server is healthy, then until it takes a connection](#wait-until-the-test-server-is-healthy-then-until-it-takes-a-connection)
- [Remove the test container when the run ends, and orphans from crashed runs](#remove-the-test-container-when-the-run-ends-and-orphans-from-crashed-runs)
- [Give each test class its own migrated database](#give-each-test-class-its-own-migrated-database)
- [Point each API test class at its own database and let start-up create it](#point-each-api-test-class-at-its-own-database-and-let-start-up-create-it)
- [Test that start-up refuses a missing connection string](#test-that-start-up-refuses-a-missing-connection-string)
- [Query the test database directly to check what the code did](#query-the-test-database-directly-to-check-what-the-code-did)
- [Assert what the database stored: empty text, NULLs and UTC times](#assert-what-the-database-stored-empty-text-nulls-and-utc-times)
- [Test a repository's refusals against the real database](#test-a-repositorys-refusals-against-the-real-database)
- [Test schema migrations against a throw-away database](#test-schema-migrations-against-a-throw-away-database)
- [Prove user isolation with a scenario test at both layers](#prove-user-isolation-with-a-scenario-test-at-both-layers)
- [Test deterministic demo data by seeding two databases](#test-deterministic-demo-data-by-seeding-two-databases)

## Related blueprints

- [BLUEPRINTS-Testing-ProjectsAndAssertions.md](BLUEPRINTS-Testing-ProjectsAndAssertions.md) - the test projects, the class fixture and the fail-never-skip rule
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - the API factory these databases are handed to
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - a throw-away Redis container started the same way
- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - the repositories and the migrator under test
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - the Compose database the test container is kept apart from
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## A throw-away PostgreSQL server for the test run

### Find out whether Docker is there, and fail with a message that says what to do

**When you want this.** Database tests on a machine where Docker is not
running. They must fail - loudly, once per test, with the fix in the
message - not skip (a skipped suite looks green).

**The shape.** `DockerClient.Create()` resolves the daemon's endpoint;
`client.System.PingAsync` returns false (it never throws for a Docker-side
or transport problem) when nothing answers. Either failure becomes one
`InvalidOperationException` that names the image, the library and the
remedy. The start is wrapped in a `Lazy<Task<string>>`, so every test that
asks for the server gets the same task - and the same failure.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    private static readonly Lazy<Task<string>> Started = new(() => Task.Run(StartAsync), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly object StopLock = new();
    private static string _containerId;
    private static bool _stopped;

    /// <summary>A connection string for the server's maintenance database; starts the container on first use.</summary>
    /// <returns>The connection string.</returns>
    public static Task<string> GetServerConnectionStringAsync() => Started.Value;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    private static async Task<string> StartAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var cancellationToken = cts.Token;

        DockerClient client;
        try
        {
            client = DockerClient.Create();
        }
        catch (Exception e)
        {
            throw DockerNotAvailable(e.Message, e);
        }

        using (client)
        {
            if (!await client.System.PingAsync(cancellationToken))
            {
                throw DockerNotAvailable($"the daemon at '{client.Endpoint}' did not answer", null);
            }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    private static Exception DockerNotAvailable(string detail, Exception inner)
        => new InvalidOperationException(
            $"Docker not available: {detail}. These tests run against a PostgreSQL container ({Image}) started " +
            "through CodeBrix.Docker; start the Docker daemon (and make sure this user may use it), then run them again.",
            inner);
```

**Watch for.**
- `client.Endpoint` is the endpoint string the client resolved; putting it
  in the message tells the developer WHICH daemon did not answer.
- The whole start runs under a five-minute token of its own, so a hung
  daemon or a slow pull fails the run instead of hanging it.
- `Task.Run(StartAsync)` inside the `Lazy` keeps the start off whatever
  synchronization context first asked for it.
- The MAINTAINER-README states the rule: the backend tests "fail (they do not
  skip) when Docker is not available".

### Pull the image only when it is missing

**When you want this.** The first test run on a machine downloads the
PostgreSQL image; later runs start at once.

**The shape.** `client.Images.InspectAsync(image)` succeeds when the image is
local and throws `DockerImageNotFoundException` when it is not; only then is
`client.Images.PullAsync(image, progress: null, token)` called. The image
reference is one constant, pinned to a major version.

**Code.**

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    /// <summary>The PostgreSQL image.</summary>
    public const string Image = "postgres:...";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
            await RemoveOrphansAsync(client, cancellationToken);
            try
            {
                await client.Images.InspectAsync(Image, cancellationToken);
            }
            catch (DockerImageNotFoundException)
            {
                await client.Images.PullAsync(Image, progress: null, cancellationToken);
            }
```

**Watch for.**
- `Containers.CreateAsync` NEVER pulls: it throws
  `DockerImageNotFoundException` for an image that is not local
  (CodeBrix.Docker AGENT-README, LIFECYCLE). Pull first, as here.
- Keep the test image the same as the Compose `db` image (both pin the same
  PostgreSQL major version here; the file holds the exact tag), so the tests
  run against the server the deployment runs.

### Create a throw-away PostgreSQL container with labels, a free port and a TCP health check

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/PostgresServer.cs`
(the same class, with its own project label)

**When you want this.** A PostgreSQL server for one test run that nothing
else can collide with: its own name, its own port, its own password, and
labels to find it again.

**The shape.** A `ContainerSpec`: the image; a unique name (process id plus a
GUID, cut to 48 characters); `Command` overriding the server's settings for
speed and many connections; `Env` with a random password; `Labels` naming
the run, project, process and machine; one `PortBinding` publishing 5432 on
a free local port; and a `HealthcheckSpec` running `pg_isready` over TCP
every second. `CreateAsync` returns the id, which is stored for clean-up
BEFORE the container starts.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
            var password = Guid.NewGuid().ToString("N");
            var hostPort = FreeTcpPort();
            var id = await client.Containers.CreateAsync(new ContainerSpec
            {
                Image = Image,
                Name = $"worksite-tests-{Environment.ProcessId}-{Guid.NewGuid():N}"[..48],
                Command = ["postgres", "-c", "max_connections=300", "-c", "fsync=off", "-c", "synchronous_commit=off"],
                Env = { "POSTGRES_PASSWORD=" + password },
                Labels =
                {
                    [RunLabel] = "1",
                    [ProjectLabel] = ProjectName,
                    [PidLabel] = Environment.ProcessId.ToString(),
                    [HostLabel] = Environment.MachineName,
                },
                PortBindings = { new PortBinding(5432, hostPort) },
                Healthcheck = new HealthcheckSpec
                {
                    //Over TCP: the image's first-start init server listens on the Unix socket only.
                    Test = ["CMD-SHELL", "pg_isready -h 127.0.0.1 -p 5432 -U postgres"],
                    Interval = TimeSpan.FromSeconds(1),
                    Timeout = TimeSpan.FromSeconds(5),
                    Retries = 120,
                },
            }, cancellationToken);
            lock (StopLock)
            {
                _containerId = id;
            }

            AppDomain.CurrentDomain.ProcessExit += (_, _) => Stop();
            await client.Containers.StartAsync(id, cancellationToken);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    private static int FreeTcpPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }
```

**Watch for.**
- `fsync=off` and `synchronous_commit=off` trade durability for speed; right
  for a server that is thrown away, never for real data.
- `max_connections=300` because every test class has its own database and
  its own pool.
- The health check goes over TCP on purpose (the comment): during its first
  start the image runs an init server on the Unix socket only, so a socket
  check would report healthy too early.
- A `PortBinding` with a `HostPort` publishes the port; without one it is
  only exposed (CodeBrix.Docker AGENT-README, THE CONTAINER
  SPECIFICATION).
- The free port is found by binding port 0 on loopback and closing the
  listener; another process could take it in between, which the sample
  accepts.
- The test container is separate from the Compose database: the tests never
  touch the developer's data.

### Wait until the test server is healthy, then until it takes a connection

**When you want this.** Tests must not start before PostgreSQL accepts
connections, and a server that never gets there must fail with its own
logs in the message.

**The shape.** `client.Diagnostics.WaitForHealthyAsync(id, timeout, token)`
polls the container's health state; on failure the container's last 40 log
lines (`Containers.GetLogsAsync(id, tail: 40)`, stdout and stderr
`Combined`) go into the exception. Then the connection string is built and
an unpooled connection is opened in a loop until it works or a minute has
passed: healthy means `pg_isready` answered, a real open proves the
password and the database.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
            await client.Containers.StartAsync(id, cancellationToken);
            try
            {
                await client.Diagnostics.WaitForHealthyAsync(id, TimeSpan.FromMinutes(2), cancellationToken);
            }
            catch (Exception e)
            {
                var logs = await client.Containers.GetLogsAsync(id, tail: 40, cancellationToken: cancellationToken);
                throw new InvalidOperationException(
                    $"The PostgreSQL test container did not become healthy: {e.Message}{Environment.NewLine}{logs.Combined}", e);
            }

            var connectionString =
                $"Host=127.0.0.1;Port={hostPort};Username=postgres;Password={password};Database=postgres;" +
                "SSL Mode=Disable;Timeout=30;Command Timeout=60";
            await WaitUntilConnectableAsync(connectionString, cancellationToken);
            return connectionString;
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    private static async Task WaitUntilConnectableAsync(string connectionString, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (true)
        {
            try
            {
                await using var connection = new PgSqlConnection(connectionString + ";Pooling=false");
                await connection.OpenAsync(cancellationToken);
                return;
            }
            catch (Exception) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(500, cancellationToken);
            }
        }
    }
```

**Watch for.**
- `WaitForHealthyAsync` fails fast, not just on timeout: it throws at once
  when the container has no health check, or when it is no longer running
  (CodeBrix.Docker AGENT-README,
  WaitForHealthyAsync). The sample's catch-all turns each into
  a message with the logs.
- The connection string asks for `SSL Mode=Disable` (a local test server),
  a 30-second open `Timeout` and a 60-second `Command Timeout`.
- `;Pooling=false` on the probe keeps failed attempts out of the pool that
  the tests will use.
- The `when (DateTime.UtcNow < deadline)` filter lets the last failure
  propagate with its own exception once the minute is up.

### Remove the test container when the run ends, and orphans from crashed runs

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/`
(`TestAssemblySetup.cs`, `PostgresServerLifetime.cs` and `PostgresServer.cs`:
the same three files)

**When you want this.** No PostgreSQL containers left running after the
tests - after a normal end, after Ctrl+C, and after a run that was killed and
never cleaned up. The same arrangement suits any expensive resource that
serves every test class of a run and must go when the run ends, even if no
test used it.

**The shape.** Three layers. (1) An xUnit v3 ASSEMBLY fixture whose
`DisposeAsync` calls `PostgresServer.Stop()` when the run ends; it starts
nothing. (2) `AppDomain.ProcessExit` calls the same `Stop()`, which is safe
to call twice. (3) On the next start, containers carrying this project's
labels are listed with `ListAsync(all: true, labelFilters)` and removed when
their labels name THIS machine and a process id that is no longer alive.
Removal is `RemoveAsync(id, force: true, removeVolumes: true)`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/TestAssemblySetup.cs
using WorkSite.DataAccess.Tests.Infrastructure;
using Xunit;

[assembly: AssemblyFixture(typeof(PostgresServerLifetime))]
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServerLifetime.cs
/// <summary>Assembly fixture that removes the PostgreSQL test container when the run ends. Starts nothing.</summary>
public sealed class PostgresServerLifetime : IAsyncDisposable
{
    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        PostgresServer.Stop();
        return ValueTask.CompletedTask;
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    /// <summary>Removes the container, if this process started one. Safe to call more than once.</summary>
    public static void Stop()
    {
        string id;
        lock (StopLock)
        {
            if (_stopped || _containerId == null)
            {
                return;
            }

            _stopped = true;
            id = _containerId;
        }

        using var client = DockerClient.Create();
        client.Containers.RemoveAsync(id, force: true, removeVolumes: true).GetAwaiter().GetResult();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    /// <summary>Removes test containers left behind by earlier runs whose process has gone.</summary>
    private static async Task RemoveOrphansAsync(DockerClient client, CancellationToken cancellationToken)
    {
        var containers = await client.Containers.ListAsync(all: true,
            new Dictionary<string, string> { [RunLabel] = "1", [ProjectLabel] = ProjectName }, cancellationToken);
        foreach (var container in containers)
        {
            if (container.Labels == null
                || !container.Labels.TryGetValue(HostLabel, out var host) || host != Environment.MachineName
                || !container.Labels.TryGetValue(PidLabel, out var pidText) || !int.TryParse(pidText, out var pid)
                || IsProcessAlive(pid))
            {
                continue;
            }

            await client.Containers.RemoveAsync(container.Id, force: true, removeVolumes: true, cancellationToken);
        }
    }

    private static bool IsProcessAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
```

**Watch for.**
- The databases created inside the container are never dropped one by one;
  removing the container (with `removeVolumes: true`) removes them all.
- The machine-name and process-id checks are what make two test runs side
  by side safe: neither removes the other's live container.
- `Stop()` is synchronous (`GetAwaiter().GetResult()`) because `ProcessExit`
  handlers cannot await.
- `ListAsync(all: true, ...)` includes stopped containers; the default lists
  running ones only (CodeBrix.Docker AGENT-README, QUERY).
- `Stop()` does nothing when the container never started, so a run in which
  no test asked for the server removes nothing. The start itself is lazy: a
  thread-safe `Lazy<Task<string>>` makes parallel test classes wait for the
  same start (see "Find out whether Docker is there, and fail with a message
  that says what to do").
- The assembly fixture is xUnit v3's `[assembly: AssemblyFixture(...)]`: one
  instance for the whole run, disposed once at its end. A resource that only
  one test class shares is a class fixture instead (see "Share one database
  or one host per test class with a class fixture" in
  BLUEPRINTS-Testing-ProjectsAndAssertions.md).

## One database per test class

### Give each test class its own migrated database

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
(each factory asks for its own database the same way)

**When you want this.** Tests that write rows must not see each other's data,
but creating a database per TEST is slow. One database per test class, plus
unique names inside it, keeps them apart and fast.

**The shape.** `DatabaseFixture` is an xUnit class fixture
(`IAsyncLifetime`): it asks the server for a uniquely named database, runs the
real `DatabaseMigrator` on it (which creates it), and exposes a
`PgSqlDataSource`. `TestData` creates rows through the real repositories,
with unique usernames and names, so tests in one class can share the
database.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/DatabaseFixture.cs
/// <summary>Class fixture: a fresh, fully migrated database for one test class.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    /// <summary>The connection string of this class's database.</summary>
    public string ConnectionString { get; private set; }

    /// <summary>A data source for this class's database.</summary>
    public PgSqlDataSource DataSource { get; private set; }

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        ConnectionString = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("dal"));
        await new DatabaseMigrator(ConnectionString).MigrateAsync(TestContext.Current.CancellationToken);
        DataSource = PgSqlDataSource.Create(ConnectionString);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/TestData.cs
    public static Task<User> UserAsync(PgSqlDataSource dataSource, string prefix = "user")
    {
        var name = prefix + "_" + Unique();
        return new UserRepository(dataSource).CreateAsync(new NewUser
        {
            FirstName = "Test",
            LastName = "User",
            Email = name + "@example.com",
            Username = name,
            PasswordHash = "not-a-real-hash",
        }, TestContext.Current.CancellationToken);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/ProjectRepositoryTests.cs
    [Fact]
    public async Task CreateAsync_rejects_another_users_client()
    {
        //Arrange
        var owner = await TestData.UserAsync(_database.DataSource);
        var intruder = await TestData.UserAsync(_database.DataSource);
        var client = await TestData.ClientAsync(_database.DataSource, owner.Id);

        //Act
        Func<Task> act = () => TestData.ProjectAsync(_database.DataSource, intruder.Id, client.Id);

        //Assert
        (await act.Should().ThrowAsync<ReferenceNotFoundException>()).Which.Field.Should().Be("clientId");
    }
```

**Watch for.**
- Because the fixture runs the real migrator, every test run also proves the
  schema scripts apply to an empty database.
- Dates in data tests are fixed (`new DateOnly(2026, 11, 10)`) and passed to
  the repositories as "today", so dashboard and report tests do not depend
  on the clock.

**See also.** "Share one database or one host per test class with a class
fixture" in BLUEPRINTS-Testing-ProjectsAndAssertions.md (the xUnit side of the
fixture); "Point each API test class at its own database and let start-up
create it".

### Point each API test class at its own database and let start-up create it

**When you want this.** Endpoint tests through the real pipeline that write
rows, without seeing another test class's rows.

**The shape.** The `WebApplicationFactory` subclass asks the shared test
server for a connection string to a NEW database name, and hands it to the
host as `ConnectionStrings:WorkSite` (with a signing key and a rate limit
out of the way). It does not create the database: the backend's own
`Program.Main` runs the migrator on start, which creates and migrates it -
so every API test run also exercises the start-up path the container uses.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
        if (WithValidConfiguration)
        {
            ConnectionString = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("api"));
            _settings.TryAdd("ConnectionStrings:WorkSite", ConnectionString);
            _settings.TryAdd("Jwt:SigningKey", "test-signing-key-" + Guid.NewGuid().ToString("N"));
            _settings.TryAdd("RateLimiting:AuthPermitLimit", "100000");
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseContentRoot(ContentRoot);
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Warning");
        builder.UseSetting("Logging:LogLevel:PgSql", "Warning");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
```

The last lines put the test clock in place of the system clock (see "Fix the
server's date in tests with a clock the test host supplies" in
BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md).

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/DemoApiFactory.cs
/// <summary>A factory with the demo account enabled.</summary>
public sealed class DemoApiFactory : WorkSiteApiFactory
{
    /// <summary>The demo username.</summary>
    public const string Username = "demo";

    /// <summary>The demo password the factory configures.</summary>
    public const string Password = "demo-password-for-tests";

    /// <inheritdoc />
    protected override void Configure()
    {
        Set("Demo:Enabled", "true");
        Set("Demo:Username", Username);
        Set("Demo:Password", Password);
    }
}
```

**Watch for.**
- `TryAdd` lets a subclass's `Configure()` override a value the base sets;
  `Set` with `""` clears an inherited one (the misconfiguration factory).
- Configuration keys use `:` in tests and `__` in environment variables;
  both reach the same settings.
- The `PgSql` log category is set to Warning in tests too, so test output is
  not flooded with connection events.
- A factory with the demo account on also runs the seeder at start-up; its
  test signs in as the demo user.

**See also.** "Host the real backend in tests with its own content root and a
fake built frontend" and "Vary the backend's configuration per test class with
small factory subclasses" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md;
"Give each test class its own migrated database" (the same idea one layer
down).

### Test that start-up refuses a missing connection string

**When you want this.** Proving that a deployment without its database
setting fails at once with the variable's name, not later with a
connection error.

**The shape.** A factory subclass that skips the database and clears the
required settings; the test creates a client (which starts the host),
expects an exception, and searches its full text for the sentences the
settings check writes. The settings are checked before the database is
touched, so these tests need no PostgreSQL at all.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hosting/ConfigurationTests.cs
    [Fact]
    public async Task startup_fails_clearly_without_a_connection_string_or_signing_key()
    {
        //Act
        var message = await StartupFailureAsync(new Dictionary<string, string>());

        //Assert
        message.Should().Contain("ConnectionStrings__WorkSite is required");
        message.Should().Contain("Jwt__SigningKey is required");
    }

    [Fact]
    public async Task startup_fails_clearly_with_a_short_signing_key()
    {
        //Arrange
        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:WorkSite"] = "Host=127.0.0.1;Database=never_used",
            ["Jwt:SigningKey"] = "too-short",
        };

        //Act
        var message = await StartupFailureAsync(settings);

        //Assert
        message.Should().Contain("Jwt__SigningKey must be at least 32 bytes long.");
        message.Should().NotContain("ConnectionStrings__WorkSite");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hosting/ConfigurationTests.cs
    /// <summary>Starts the application with exactly these settings and returns the failure text.</summary>
    private static async Task<string> StartupFailureAsync(IReadOnlyDictionary<string, string> settings)
    {
        await using var factory = new MisconfiguredApiFactory(settings);
        await factory.InitializeAsync();
        Action start = () => factory.CreateClient();

        var failure = start.Should().Throw<Exception>().Which;
        return failure.ToString();
    }
```

**Watch for.**
- A connection string that names an unreachable host
  (`Host=127.0.0.1;Database=never_used`) is enough to get past the "required"
  check; the test fails on the next problem before any connection is tried.
- `failure.ToString()` includes inner exceptions, where the host's start-up
  error ends up.

**See also.** "Vary the backend's configuration per test class with small
factory subclasses" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md (the
misconfigured factory among the others).

## Testing the data layer against the real database

### Query the test database directly to check what the code did

**When you want this.** A test that must look past the repository: which
tables exist, what a migration recorded, what a column holds.

**The shape.** Three tiny helpers in the test class, each opening a fresh
`PgSqlConnection` from the connection string and running one mapper call:
`QueryAsync<string>` for a list of names, `ExecuteScalarAsync<T>` for one
value, `ExecuteAsync` for setting up data the repository would not write.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Schema/DatabaseMigratorTests.cs
    private static async Task<List<string>> TablesAsync(string connectionString)
    {
        await using var connection = new PgSqlConnection(connectionString);
        var tables = await connection.QueryAsync<string>(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'",
            cancellationToken: TestContext.Current.CancellationToken);
        return tables.ToList();
    }

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new PgSqlConnection(connectionString);
        return await connection.ExecuteScalarAsync<T>(sql, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new PgSqlConnection(connectionString);
        await connection.ExecuteAsync(sql, cancellationToken: TestContext.Current.CancellationToken);
    }
```

**Watch for.**
- `QueryAsync<string>` maps the FIRST column of each row for simple types;
  no class is needed.
- `count(*)` read through `ExecuteScalarAsync<long>`: it is `bigint`.
- `TestContext.Current.CancellationToken` goes into every awaited call (the
  sample's test convention).

### Assert what the database stored: empty text, NULLs and UTC times

**Also seen in.** `ClientRepositoryTests`, `ProjectRepositoryTests`,
`UserRepositoryTests`, `TimeEntryRepositoryTests`

**When you want this.** Pinning the storage conventions so a later change to
a repository cannot quietly turn "" into NULL, drop a UTC kind, or touch
`created_at` on update.

**The shape.** Repository tests write through the real repository into the
class's migrated database and read back: missing optional text comes back
as `""`, a missing rate as `null`, `CreatedAt.Kind` as Utc, and an update
moves `UpdatedAt` but not `CreatedAt` (with a short delay so the clock
moves).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/ClientRepositoryTests.cs
    [Fact]
    public async Task CreateAsync_stores_missing_optional_text_as_empty()
    {
        //Arrange
        var user = await TestData.UserAsync(_database.DataSource);

        //Act
        var client = await _clients.CreateAsync(user.Id, new ClientInput
        {
            Name = "Bare",
            ContactName = null,
            ContactEmail = null,
            Notes = null,
            Color = "slate",
        }, TestContext.Current.CancellationToken);

        //Assert
        client.ContactName.Should().Be("");
        client.ContactEmail.Should().Be("");
        client.Notes.Should().Be("");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/ProjectRepositoryTests.cs
    [Fact]
    public async Task CreateAsync_stores_a_missing_rate_as_null()
    {
        //Arrange
        var user = await TestData.UserAsync(_database.DataSource);
        var client = await TestData.ClientAsync(_database.DataSource, user.Id);

        //Act
        var project = await TestData.ProjectAsync(_database.DataSource, user.Id, client.Id, rate: null, billable: false);

        //Assert
        project.HourlyRate.Should().BeNull();
        project.IsBillable.Should().BeFalse();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/UserRepositoryTests.cs
    [Fact]
    public async Task CreateAsync_returns_the_stored_user()
    {
        //Arrange
        var name = "ada_" + TestData.Unique();

        //Act
        var user = await _users.CreateAsync(new NewUser
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = name + "@example.com",
            Username = name,
            PasswordHash = "hash",
        }, TestContext.Current.CancellationToken);

        //Assert
        user.Id.Should().NotBe(Guid.Empty);
        user.FirstName.Should().Be("Ada");
        user.Username.Should().Be(name);
        user.PasswordHash.Should().Be("hash");
        user.EmailVerified.Should().BeFalse();
        user.IsDemo.Should().BeFalse();
        user.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        (await _users.GetByIdAsync(user.Id, TestContext.Current.CancellationToken)).Email.Should().Be(name + "@example.com");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/TimeEntryRepositoryTests.cs
    [Fact]
    public async Task UpdateAsync_replaces_the_values_and_moves_updated_at()
    {
        //Arrange
        var user = await TestData.UserAsync(_database.DataSource);
        var client = await TestData.ClientAsync(_database.DataSource, user.Id);
        var project = await TestData.ProjectAsync(_database.DataSource, user.Id, client.Id);
        var other = await TestData.ProjectAsync(_database.DataSource, user.Id, client.Id, "Other");
        var entry = await TestData.EntryAsync(_database.DataSource, user.Id, project.Id, new DateOnly(2026, 9, 1), 1m);
        await Task.Delay(20, TestContext.Current.CancellationToken);

        //Act
        var updated = await _entries.UpdateAsync(user.Id, entry.Id, new TimeEntryInput
        {
            ProjectId = other.Id,
            WorkDate = new DateOnly(2026, 9, 2),
            Hours = 8m,
            Description = "Changed",
            IsBillable = false,
        }, TestContext.Current.CancellationToken);

        //Assert
        updated.ProjectId.Should().Be(other.Id);
        updated.ProjectName.Should().Be("Other");
        updated.WorkDate.Should().Be(new DateOnly(2026, 9, 2));
        updated.Hours.Should().Be(8m);
        updated.Description.Should().Be("Changed");
        updated.IsBillable.Should().BeFalse();
        updated.CreatedAt.Should().Be(entry.CreatedAt);
        updated.UpdatedAt.Should().BeAfter(entry.UpdatedAt);
    }
```

**Watch for.**
- Unique names (`"ada_" + TestData.Unique()`) let the tests of one class
  share one database without colliding.
- Work dates are fixed (`new DateOnly(2026, 9, 1)`): they are data, not "now".
- A time the test computed itself and the database stored is compared with
  a tolerance (`BeCloseTo(newExpiry, TimeSpan.FromSeconds(1))` in
  `SessionRepositoryTests`); two values that both came back from the
  database are compared exactly (`CreatedAt` above).

### Test a repository's refusals against the real database

**Also seen in.** ClientRepositoryTests, ProjectRepositoryTests, UserRepositoryTests
(`DuplicateValueException` with its field), TimeEntryRepositoryTests
(`ReferenceNotFoundException`)

**When you want this.** The data layer enforces ownership, expiry and
revocation in SQL; only the real database proves the SQL.

**The shape.** Each test class gets its own migrated database (DatabaseFixture);
each test makes its own users with unique names, sets up every case the rule
must refuse (another user, revoked, expired, unknown) and asserts each answer
in one test, with the cancellation token taken once into a local.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/SessionRepositoryTests.cs
    [Fact]
    public async Task IsLiveAsync_is_false_for_another_user_a_revoked_or_an_expired_session()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var user = await TestData.UserAsync(_database.DataSource);
        var other = await TestData.UserAsync(_database.DataSource);
        var revoked = await _sessions.CreateAsync(user.Id, NewHash(), DateTime.UtcNow.AddDays(1), token);
        await _sessions.RevokeAsync(revoked.Id, token);
        var expired = await _sessions.CreateAsync(user.Id, NewHash(), DateTime.UtcNow.AddMinutes(-1), token);
        var live = await _sessions.CreateAsync(user.Id, NewHash(), DateTime.UtcNow.AddDays(1), token);

        //Act
        var asOtherUser = await _sessions.IsLiveAsync(live.Id, other.Id, token);
        var whenRevoked = await _sessions.IsLiveAsync(revoked.Id, user.Id, token);
        var whenExpired = await _sessions.IsLiveAsync(expired.Id, user.Id, token);
        var whenUnknown = await _sessions.IsLiveAsync(Guid.NewGuid(), user.Id, token);

        //Assert
        asOtherUser.Should().BeFalse();
        whenRevoked.Should().BeFalse();
        whenExpired.Should().BeFalse();
        whenUnknown.Should().BeFalse();
    }
```

**Watch for.**
- Rows that expire are written with an expiry in the past
  (`DateTime.UtcNow.AddMinutes(-1)`) rather than by waiting.
- A test that needs `UpdatedAt` to move waits 20 ms before the update
  (`Task.Delay(20, ...)` in TimeEntryRepositoryTests), so the two timestamps
  cannot be equal.
- The session store compares expiry with `DateTime.UtcNow` itself, so the
  test's expiry times are wall-clock times too.

**See also.** "Give each test class its own migrated database"; "Assert what
the database stored: empty text, NULLs and UTC times"; "Prove user isolation
with a scenario test at both layers".

### Test schema migrations against a throw-away database

**When you want this.** Proving that the migrator creates a database, leaves a
current one alone, upgrades an old one without losing data, rolls back a
broken script, and is safe when several instances start at once.

**The shape.** Each test takes a NEW database name. The migrator's second
constructor takes the script list, so a test applies only the embedded
version 1, inserts data, then migrates with an extra script of its own - or
with a deliberately broken one.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Schema/DatabaseMigratorTests.cs
    private static readonly MigrationScript AddNickname = new(2, "add_nickname",
        "ALTER TABLE users ADD COLUMN nickname text NOT NULL DEFAULT '';");

    private static readonly MigrationScript Broken = new(2, "broken",
        "CREATE TABLE half_done (id integer PRIMARY KEY);\nSELECT 1 / 0;");
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Schema/DatabaseMigratorTests.cs
    [Fact]
    public async Task MigrateAsync_rolls_back_a_failing_script_and_keeps_the_recorded_version()
    {
        //Arrange
        var connectionString = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("mig"));
        var initial = MigrationScript.LoadEmbedded().Where(s => s.Version == 1).ToList();
        await new DatabaseMigrator(connectionString, initial).MigrateAsync(TestContext.Current.CancellationToken);
        var migrator = new DatabaseMigrator(connectionString, [.. initial, Broken]);

        //Act
        Func<Task> act = () => migrator.MigrateAsync(TestContext.Current.CancellationToken);

        //Assert
        var failure = await act.Should().ThrowAsync<MigrationFailedException>();
        failure.Which.Version.Should().Be(2);
        failure.Which.InnerException.Should().BeOfType<PostgresException>();
        (await migrator.GetCurrentVersionAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await TablesAsync(connectionString)).Should().NotContain("half_done");
    }

    [Fact]
    public async Task MigrateAsync_applies_each_script_once_when_instances_start_together()
    {
        //Arrange
        var connectionString = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("mig"));
        var migrators = Enumerable.Range(0, 4).Select(_ => new DatabaseMigrator(connectionString)).ToList();

        //Act
        var results = await Task.WhenAll(migrators.Select(m => m.MigrateAsync(TestContext.Current.CancellationToken)));

        //Assert
        results.Sum(r => r.AppliedScripts.Count).Should().Be(MigrationScript.LoadEmbedded().Count);
        results.Should().OnlyContain(r => r.CurrentVersion == migrators[0].LatestVersion);
        (await ScalarAsync<long>(connectionString, "SELECT count(*) FROM schema_version"))
            .Should().Be(MigrationScript.LoadEmbedded().Count);
    }
```

**Watch for.**
- The broken script creates a table BEFORE it fails; the test checks the
  table is gone, which proves the whole script ran in one transaction.
- The file-name parsing (`ParseVersion`, `ParseName`) is internal and tested
  directly, including a name without a version.

**See also.** "Query the test database directly to check what the code did"
(the `TablesAsync` and `ScalarAsync` helpers these tests use).

### Prove user isolation with a scenario test at both layers

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Scenarios/UserIsolationOverHttpScenario.cs

**When you want this.** The most important promise of a multi-user backend -
one user never sees or changes another's data - deserves a test that walks
every read and write path, at the repository layer and again over HTTP.

**The shape.** A scenario class sets up two users with a client, a project
and an entry each. At the data layer it calls every repository method as
user B with user A's ids and checks for nulls, empty lists, `NotFound` and
unchanged rows. Over HTTP it does the same through the API and checks that
each answer is a 404 with the platform's error body, that lists and reports
are empty, and that referencing A's client or project is a validation error
on that field.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Scenarios/UserIsolationScenario.cs
        //Act
        var clientUpdate = await new ClientRepository(ds).UpdateAsync(b.UserId, a.ClientId,
            new ClientInput { Name = "Hijacked", Color = "red" }, token);
        var projectUpdate = await new ProjectRepository(ds).UpdateAsync(b.UserId, a.ProjectId,
            new ProjectInput { ClientId = b.ClientId, Name = "Hijacked" }, token);
        var entryUpdate = await new TimeEntryRepository(ds).UpdateAsync(b.UserId, a.EntryId,
            new TimeEntryInput { ProjectId = b.ProjectId, WorkDate = Day, Hours = 1m }, token);
        var entryDelete = await new TimeEntryRepository(ds).DeleteAsync(b.UserId, a.EntryId, token);
        var projectDelete = await new ProjectRepository(ds).DeleteAsync(b.UserId, a.ProjectId, token);
        var clientDelete = await new ClientRepository(ds).DeleteAsync(b.UserId, a.ClientId, token);

        //Assert
        clientUpdate.Should().BeNull();
        projectUpdate.Should().BeNull();
        entryUpdate.Should().BeNull();
        entryDelete.Should().BeFalse();
        projectDelete.Should().Be(DeleteOutcome.NotFound);
        clientDelete.Should().Be(DeleteOutcome.NotFound);
        (await new ClientRepository(ds).GetAsync(a.UserId, a.ClientId, token)).Name.Should().Be("A's client");
        (await new TimeEntryRepository(ds).GetAsync(a.UserId, a.EntryId, token)).Hours.Should().Be(5m);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Scenarios/UserIsolationOverHttpScenario.cs
        //Act
        var project = await bob.PostAsync("/api/projects", new { clientId, name = "Sneaky" });
        var move = await bob.PutAsync("/api/projects/" + bobsProject, new { clientId, name = "Sneaky" });
        var entry = await bob.PostAsync("/api/time-entries", new { projectId, workDate = "2026-11-02", hours = 1m });

        //Assert
        (await project.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal("clientId");
        (await move.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal("clientId");
        (await entry.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal("projectId");
```

**Watch for.** "Not yours" and "does not exist" give the same answer (404),
so the API never confirms that someone else's id exists.

### Test deterministic demo data by seeding two databases

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/DemoAccountTests.cs
(the demo account signing in through the API)

**When you want this.** Proving that generated sample data is the same on
every machine and run, and that it looks plausible - without pinning every
row.

**The shape.** One test seeds the class's database and a second, fresh
database with the same request (same "today") and compares the entries as
sorted tuples. Another checks ranges and shares - weekday share, billable
share, hours per day, number of distinct descriptions - rather than exact
numbers.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Seeding/DemoDataSeederTests.cs
    [Fact]
    public async Task SeedAsync_generates_the_same_history_for_the_same_date()
    {
        //Arrange
        var otherDatabase = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("seed"));
        await new DatabaseMigrator(otherDatabase).MigrateAsync(TestContext.Current.CancellationToken);
        await using var otherSource = PgSqlDataSource.Create(otherDatabase);
        var username = "demo_" + TestData.Unique();

        //Act
        var first = await new DemoDataSeeder(_database.DataSource).SeedAsync(Request(username), TestContext.Current.CancellationToken);
        var second = await new DemoDataSeeder(otherSource).SeedAsync(Request(username), TestContext.Current.CancellationToken);

        //Assert
        second.EntryCount.Should().Be(first.EntryCount);
        second.TotalHours.Should().Be(first.TotalHours);
        var firstDays = (await AllEntriesAsync(first.UserId)).Select(e => (e.WorkDate, e.Hours, e.Description)).OrderBy(x => x).ToList();
        var secondDays = (await AllEntriesAsync(second.UserId, otherSource)).Select(e => (e.WorkDate, e.Hours, e.Description)).OrderBy(x => x).ToList();
        secondDays.Should().Equal(firstDays);
    }
```

**Watch for.** The demo test through the API (`DemoApiFactory`) also checks
that `/api/meta` offers the demo account WITHOUT its password anywhere in the
response text.
