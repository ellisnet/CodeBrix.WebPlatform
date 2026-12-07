# CodeBrix.WebPlatform Blueprints: Redis caching

These recipes put a Redis cache in front of a platform backend's database
through the CodeBrix.Redis library. They begin with the connection: the
Redis connection string and the cache's expiry and key prefix as ordinary
settings, optional so the backend runs without a cache, and one connection
multiplexer registered for the whole backend. Then cache-aside per user: a
decorator that implements the repository's own interface so no controller
changes, one Redis hash per user with one field per query so a user's cached
data can be forgotten in a single delete, and values stored as JSON with the
expiry set in the same transaction.

The last recipes are about keeping the cache honest and harmless: clearing a
user's cached data at the one place every change already passes, before the
user's other tabs are told to reload, and catching exactly the library's
transport failures so a Redis outage makes the site slower, never broken.
Publish/subscribe between backend instances, the other half of running
several instances, is in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md.

Reach for this file when one query is worth caching, or when you need to
know what a cache must not get wrong. The examples cache a summary report of
the WorkSite kind. Blocks introduced by `// Pattern` show a technique no
application in this repository demonstrates; they are illustrative and name
no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Add the Redis connection string and the cache's settings to the backend's settings](#add-the-redis-connection-string-and-the-caches-settings-to-the-backends-settings)
- [Register one connection multiplexer for the whole backend](#register-one-connection-multiplexer-for-the-whole-backend)
- [Put a cache in front of a repository without the controller knowing](#put-a-cache-in-front-of-a-repository-without-the-controller-knowing)
- [Design cache keys per user: one hash per user, one field per query](#design-cache-keys-per-user-one-hash-per-user-one-field-per-query)
- [Store a cached value as JSON and set its expiry in the same transaction](#store-a-cached-value-as-json-and-set-its-expiry-in-the-same-transaction)
- [Clear a user's cached data at the one place every change already passes](#clear-a-users-cached-data-at-the-one-place-every-change-already-passes)
- [Keep the site working when Redis is not](#keep-the-site-working-when-redis-is-not)

## Related blueprints

- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - the repository the cache sits in front of
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the settings classes the cache's settings join
- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - the change notices, and Redis publish/subscribe between instances
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - testing the cache against a throw-away Redis server
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - running Redis beside the backend in Docker Compose
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - Redis beyond a cache and publish/subscribe: distributed locks, streams as a work queue and server-side scripts

---

## Connecting to Redis

### Add the Redis connection string and the cache's settings to the backend's settings

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs`
(the settings class these blocks extend)

**When you want this.** The backend gets a Redis cache. Its address, how long
a cached item lives and the prefix of its keys are settings like any other:
read once, checked once at start-up, named after the environment variable
that sets them.

**The shape.** The connection string sits beside the database's, under
`ConnectionStrings` (`ConnectionStrings__Redis`), and is optional: without it
the backend runs with no cache. A `Cache` section holds the expiry and the
key prefix, with defaults in property initializers and in
`appsettings.json`. `Validate()` lists what is wrong, as it does for every
other section.

**Code.**

```csharp
// Pattern
/// <summary>The report cache (configuration section <c>Cache</c>).</summary>
public sealed class CacheSettings
{
    /// <summary>
    /// How long a cached report lives, in minutes (<c>Cache__ReportMinutes</c>, default 10). Every
    /// change to a user's data removes that user's cached reports at once; the expiry is the bound
    /// on anything a missed removal would leave behind.
    /// </summary>
    public int ReportMinutes { get; set; } = 10;

    /// <summary>
    /// The prefix of every key the application writes (<c>Cache__KeyPrefix</c>, default
    /// <c>worksite:</c>), so several applications, or test runs, can share one Redis database.
    /// </summary>
    public string KeyPrefix { get; set; } = "worksite:";
}
```

```csharp
// Pattern
/// <summary>The configuration key of the Redis connection string.</summary>
public const string RedisConnectionStringName = "Redis";
```

```csharp
// Pattern
/// <summary>
/// The Redis connection string (<c>ConnectionStrings__Redis</c>, optional), for example
/// <c>cache:6379</c>. Without it the application runs with no report cache.
/// </summary>
public string RedisConnectionString { get; set; }

/// <summary>The report cache.</summary>
public CacheSettings Cache { get; set; } = new();
```

```csharp
// Pattern
var settings = new WorkSiteSettings
{
    ConnectionString = configuration.GetConnectionString(ConnectionStringName),
    RedisConnectionString = configuration.GetConnectionString(RedisConnectionStringName),
};
configuration.GetSection("Cache").Bind(settings.Cache);
```

```csharp
// Pattern
if (Cache.ReportMinutes < 1)
{
    problems.Add("Cache__ReportMinutes must be at least 1.");
}

if (string.IsNullOrWhiteSpace(Cache.KeyPrefix))
{
    problems.Add("Cache__KeyPrefix must not be empty.");
}
```

```jsonc
// Pattern
  "Cache": {
    "ReportMinutes": 10,
    "KeyPrefix": "worksite:"
  },
```

(The block above is a fragment of the backend's `appsettings.json`, which .NET
reads with comments allowed; no secret goes there - the Redis address comes
from the environment.)

**Watch for.**
- The sample reads its settings lazily, after every configuration source has
  been added (`AddSingleton(provider => WorkSiteSettings.Load(...))`), so test
  hosts can set `ConnectionStrings:Redis` and `Cache:KeyPrefix` with
  `UseSetting`. Keep the cache's settings in that one object.
- A Redis connection string can carry a password (`host:6379,password=...`);
  treat it as a secret, like the database's.

**See also.** "Give each configuration section a small class with defaults
and the variable name in its docs" and "Fail start-up with one message that
lists every configuration problem" in BLUEPRINTS-BackendDataAndServices.md;
"Run Redis beside the backend in Docker Compose" in
BLUEPRINTS-DockerDeployment.md.

### Register one connection multiplexer for the whole backend

**When you want this.** Any backend that talks to Redis. The connection
multiplexer owns the sockets and pipelines every command of every request over
them; it is expensive to create and meant to be shared. One per application,
as a singleton, is the rule the library's documentation puts first.

**The shape.** A registration extension (`AddWorkSiteCaching`, called from
`AddWorkSite`) adds `IConnectionMultiplexer` as a singleton built from the
settings: a client name for Redis's CLIENT LIST, `AbortOnConnectFail = false`
so a cache outage cannot stop the site from starting, and the host's
`ILoggerFactory` for the library's connection logging. It is created only when
something asks for it, so a backend without a Redis connection string never
connects.

**Code.**

```csharp
// Pattern
/// <summary>Registers Redis and the report cache.</summary>
public static class WorkSiteCaching
{
    /// <summary>The name the backend's connections carry in Redis's CLIENT LIST.</summary>
    public const string ClientName = "worksite-api";

    /// <summary>
    /// Adds ONE connection multiplexer for the whole application (when a Redis connection string
    /// is configured), the report cache, and the report repository behind the cache.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddWorkSiteCaching(this IServiceCollection services)
    {
        //A singleton: the multiplexer owns the sockets and is shared by every request. It is only
        //created when something asks for it, so an application without Redis never connects.
        services.AddSingleton<IConnectionMultiplexer>(provider =>
        {
            var settings = provider.GetRequiredService<WorkSiteSettings>();
            var options = ConfigurationOptions.Parse(settings.RedisConnectionString);
            options.ClientName = ClientName;
            //Keep retrying instead of failing the start-up: a cache outage must not stop the site.
            options.AbortOnConnectFail = false;
            options.LoggerFactory = provider.GetRequiredService<ILoggerFactory>();
            return ConnectionMultiplexer.Connect(options);
        });

        services.AddSingleton<IReportCache>(provider =>
        {
            var settings = provider.GetRequiredService<WorkSiteSettings>();
            if (string.IsNullOrWhiteSpace(settings.RedisConnectionString))
            {
                return new NoReportCache();
            }

            return new RedisReportCache(provider.GetRequiredService<IConnectionMultiplexer>(), settings.Cache,
                provider.GetRequiredService<ILogger<RedisReportCache>>());
        });
```

```csharp
// Pattern
services.AddWorkSiteCaching();
services.AddSingleton<SchemaVersionReader>();
```

The cache used when Redis is not configured:

```csharp
// Pattern
/// <summary>The cache used when no Redis connection string is configured: every read misses.</summary>
public sealed class NoReportCache : IReportCache
{
    /// <inheritdoc />
    public Task<ReportSummary> GetSummaryAsync(Guid userId, ReportQuery query) => Task.FromResult<ReportSummary>(null);

    /// <inheritdoc />
    public Task SetSummaryAsync(Guid userId, ReportQuery query, ReportSummary summary) => Task.CompletedTask;

    /// <inheritdoc />
    public Task InvalidateAsync(Guid userId) => Task.CompletedTask;
}
```

**Watch for.**
- Never a multiplexer per request or per operation: that exhausts connections
  under load and shows up as timeouts. `GetDatabase()` and `GetSubscriber()`
  are the cheap calls - make them per operation, do not cache them in fields
  for speed.
- The container disposes the singleton multiplexer when the host stops; the
  application does not.
- Leave `AllowAdmin` off in the application's connection string; it unlocks
  the destructive server commands.
- Referencing the library installs its analyzers into the project (rules
  SER300-SER308); a misused transaction is a compile error (SER305). Build
  with the current .NET SDK the library's AGENT-README names, or the
  analyzers silently do not load.

**See also.** The CodeBrix.Redis library's AGENT-README, CONNECTING,
REGISTERING THE MULTIPLEXER IN A HOSTED APPLICATION and COMMON PITFALLS TO
AVOID.

## Cache-aside per user

### Put a cache in front of a repository without the controller knowing

**When you want this.** One query is worth caching (here the summary report,
recomputed from every time entry in the range). The controller should not
change, and the export - which must always be current - should not be cached
at all.

**The shape.** `CachedReportRepository` implements the same `IReportRepository`
the controller asks for and wraps the database one: a summary is read from the
cache, and on a miss computed and then cached (cache-aside). The registration
puts the database repository under its own type and gives the controller the
wrapper.

**Code.**

```csharp
// Pattern
/// <summary>
/// Cache-aside in front of the report repository: a summary is read from the cache, and on a
/// miss computed by the database and then cached. The export is never cached - a download is
/// always the current rows. The controller does not know the cache exists.
/// </summary>
public sealed class CachedReportRepository : IReportRepository
{
    private readonly IReportRepository _inner;
    private readonly IReportCache _cache;

    /// <summary>Creates the repository.</summary>
    /// <param name="inner">The repository that computes the reports.</param>
    /// <param name="cache">Where computed summaries are kept.</param>
    public CachedReportRepository(IReportRepository inner, IReportCache cache)
    {
        _inner = inner;
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<ReportSummary> GetSummaryAsync(Guid userId, ReportQuery query, CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetSummaryAsync(userId, query);
        if (cached != null)
        {
            return cached;
        }

        var summary = await _inner.GetSummaryAsync(userId, query, cancellationToken);
        await _cache.SetSummaryAsync(userId, query, summary);
        return summary;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ExportRow>> GetExportRowsAsync(Guid userId, DateOnly from, DateOnly to, Guid? clientId,
        Guid? projectId, CancellationToken cancellationToken = default)
        => _inner.GetExportRowsAsync(userId, from, to, clientId, projectId, cancellationToken);
}
```

```csharp
// Pattern
//The controllers ask for IReportRepository and get the cached one; the database one is
//registered under its own type for the decorator to wrap.
services.AddSingleton<ReportRepository>();
services.AddSingleton<IReportRepository>(provider =>
    new CachedReportRepository(provider.GetRequiredService<ReportRepository>(), provider.GetRequiredService<IReportCache>()));
```

The cache's interface - small enough to mock, and with no Redis type in it:

```csharp
// Pattern
/// <summary>
/// Remembers computed summary reports per user. A cache never fails a request: when the store
/// cannot be reached a read is a miss and a write does nothing.
/// </summary>
public interface IReportCache
{
    /// <summary>A cached summary for exactly this user and query.</summary>
    /// <param name="userId">The owner.</param>
    /// <param name="query">The range, grouping and filters.</param>
    /// <returns>The summary, or null on a miss.</returns>
    Task<ReportSummary> GetSummaryAsync(Guid userId, ReportQuery query);

    /// <summary>Caches a summary for this user and query.</summary>
    /// <param name="userId">The owner.</param>
    /// <param name="query">The range, grouping and filters.</param>
    /// <param name="summary">The computed summary.</param>
    /// <returns>A task that completes when the summary is stored.</returns>
    Task SetSummaryAsync(Guid userId, ReportQuery query, ReportSummary summary);

    /// <summary>Forgets every cached report of a user (their data changed).</summary>
    /// <param name="userId">The user.</param>
    /// <returns>A task that completes when the reports are forgotten.</returns>
    Task InvalidateAsync(Guid userId);
}
```

**Watch for.**
- Replace the plain registration
  (`AddSingleton<IReportRepository, ReportRepository>()`) rather than adding
  to it; with two registrations of the interface the last one wins, and a
  test of the cached path would quietly run uncached.
- The cache methods take no `CancellationToken`: the CodeBrix.Redis
  library's commands do not take one. The database call keeps the request's
  token.
- Cache-aside has a known race: a request that read the database just before a
  change can write the old summary into the cache just after the change cleared
  it. The expiry bounds how long that can last; keep it short for data users
  edit and look at in quick succession.

**See also.** "Test the cache against a real Redis server with a key prefix
per test" in BLUEPRINTS-Testing-DocumentsCachesAndContent.md.

### Design cache keys per user: one hash per user, one field per query

**When you want this.** Cached data belongs to one user, and "this user's data
changed" must forget all of it at once - every range, grouping and filter the
user has looked at - without scanning the key space.

**The shape.** One Redis hash per user, `reports:{userId}`, with one field per
distinct query (every part of the query, in a fixed order). Forgetting a user's
reports is one `KeyDelete`; the user id is in the key itself, so no query can
read another user's entry. The application-wide prefix is added by the
library's key-prefixing view of the database (`WithKeyPrefix`), not by the key
functions.

**Code.**

```csharp
// Pattern
/// <summary>
/// The report cache's key design: ONE hash per user, <c>reports:{userId}</c>, holding one field
/// per distinct query. Forgetting a user's reports is then a single delete, and no user's key
/// can ever be read for another (the user id is in the key, not only in the query). The
/// application-wide prefix is added by the database view (<c>WithKeyPrefix</c>), not here.
/// </summary>
public static class ReportCacheKeys
{
    /// <summary>The hash that holds every cached report of a user.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The key, without the application prefix.</returns>
    public static string User(Guid userId) => "reports:" + userId.ToString("N");

    /// <summary>The field of one query inside the user's hash: every part of the query, in a fixed order.</summary>
    /// <param name="query">The query.</param>
    /// <returns>The field name.</returns>
    public static string Field(ReportQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return string.Join('|',
            query.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            query.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            query.GroupBy.ToString().ToLowerInvariant(),
            query.ClientId?.ToString("N") ?? "-",
            query.ProjectId?.ToString("N") ?? "-");
    }
}
```

```csharp
// Pattern
/// <summary>The application's view of the database: every key it names gets the prefix.</summary>
private IDatabase Database => _redis.GetDatabase().WithKeyPrefix(_keyPrefix);
```

```csharp
// Pattern
[Fact]
public void Field_names_every_part_of_the_query()
{
    //Arrange
    var clientId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    var query = new ReportQuery
    {
        From = new DateOnly(2026, 10, 1),
        To = new DateOnly(2026, 10, 31),
        GroupBy = ReportGroupBy.Week,
        ClientId = clientId,
    };

    //Act
    var field = ReportCacheKeys.Field(query);

    //Assert
    field.Should().Be("2026-10-01|2026-10-31|week|11111111222233334444555555555555|-");
}
```

**Watch for.**
- Every part of the query must be in the field, or two different reports share
  one entry. A new filter on the query means a new part in `Field` - and the
  key tests say so.
- Format dates and ids with the invariant culture and fixed formats; a key
  built with the server's culture changes when the culture does.
- `WithKeyPrefix` returns a view; it is cheap, so build it per operation from
  `GetDatabase()`. Keys read or written through it never show the prefix to
  your code; keys read outside it (a test using the raw multiplexer) must add
  it.
- A whole hash expires at once: frequent misses for one user keep extending
  the life of that user's older fields. Correctness does not depend on the
  expiry (every change clears the hash); memory does, which the server's
  `maxmemory` policy bounds (see "Run Redis beside the backend in Docker
  Compose" in BLUEPRINTS-DockerDeployment.md).

### Store a cached value as JSON and set its expiry in the same transaction

**When you want this.** A cache entry must never exist without its expiry: if
the process stops between "write the value" and "set the expiry", a key with
no expiry stays forever.

**The shape.** A transaction (`CreateTransaction`, MULTI/EXEC) queues
`HashSetAsync` and `KeyExpireAsync` and sends them together; Redis applies
both or neither. The value is JSON (`System.Text.Json`, web defaults, the same
camelCase the API answers with). Reads go back through `HashGetAsync` and a
missing value is `RedisValue.Null`, tested with `IsNullOrEmpty` - not `null`.

**Code.**

```csharp
// Pattern
private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
```

```csharp
// Pattern
/// <inheritdoc />
public async Task<ReportSummary> GetSummaryAsync(Guid userId, ReportQuery query)
{
    try
    {
        var cached = await Database.HashGetAsync(ReportCacheKeys.User(userId), ReportCacheKeys.Field(query));
        return cached.IsNullOrEmpty ? null : JsonSerializer.Deserialize<ReportSummary>((string)cached, Json);
    }
    catch (Exception e) when (e is RedisConnectionException or RedisTimeoutException or JsonException)
    {
        _logger.LogWarning(e, "The report cache could not be read; computing the report instead.");
        return null;
    }
}

/// <inheritdoc />
public async Task SetSummaryAsync(Guid userId, ReportQuery query, ReportSummary summary)
{
    ArgumentNullException.ThrowIfNull(summary);
    var key = ReportCacheKeys.User(userId);
    try
    {
        //One MULTI/EXEC: the hash never exists without its expiry.
        var transaction = Database.CreateTransaction();
        var set = transaction.HashSetAsync(key, ReportCacheKeys.Field(query), JsonSerializer.Serialize(summary, Json));
        var expire = transaction.KeyExpireAsync(key, _expiry);
        if (await transaction.ExecuteAsync())
        {
            await Task.WhenAll(set, expire);
        }
    }
    catch (Exception e) when (e is RedisConnectionException or RedisTimeoutException)
    {
        _logger.LogWarning(e, "The report cache could not be written; the report was still returned.");
    }
}
```

**Watch for.**
- Capture the queued tasks, call `ExecuteAsync`, THEN await them. Awaiting a
  queued command before `Execute` deadlocks; the library's analyzer reports it
  as error SER305.
- A transaction with no condition is still worth it here for atomicity; where
  atomicity does not matter, a batch (`CreateBatch`) saves the MULTI/EXEC.
- Casting a `RedisValue` to `string` is implicit; to a number it is explicit
  and throws on a missing value - cast to a nullable type instead.
- A cached entry that no longer deserializes (a changed model, a hand-edited
  value) is treated as a miss, not an error: catch `JsonException` on the read.

**See also.** The CodeBrix.Redis library's AGENT-README (SER305 and the
analyzers).

## Invalidation and outages

### Clear a user's cached data at the one place every change already passes

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs`,
`ProjectsController.cs`, `TimeEntriesController.cs` and `Hubs/TimerHub.cs`
(each calls the change notifier after a change)

**When you want this.** Cached data must be forgotten whenever what it is built
from changes. A summary report is built from time entries, but also shows
project names and rates and client names and colours - so a change to any of
the three must clear it, from every controller and hub that can make one.

**The shape.** In the sample, every create, update and delete of a client,
project or time entry - REST or the timer hub's Stop - already calls the
change notifier (`ChangeNotifier`, in `Hubs/ChangeNotifier.cs`) once, after
the change is stored. Give the notifier the report cache: it clears the
user's cached reports there, and only then tells the user's tabs. Nothing in
the controllers changes.

**Code.**

```csharp
// Pattern
/// <summary>
/// Passes on a change to a user's data: first it forgets the user's cached reports, then it tells
/// the user's connections. The order matters - a tab that hears "your data changed" asks again at
/// once, and must not be answered from the cache.
/// </summary>
public sealed class ChangeNotifier
{
    private readonly IHubContext<ChangesHub, IChangesClient> _hub;
    private readonly IReportCache _reports;

    /// <summary>Creates the notifier.</summary>
    /// <param name="hub">The hub's connections.</param>
    /// <param name="reports">The report cache to clear.</param>
    public ChangeNotifier(IHubContext<ChangesHub, IChangesClient> hub, IReportCache reports)
    {
        _hub = hub;
        _reports = reports;
    }

    /// <summary>Clears the user's cached reports, then sends a data-changed notice to every connection of the user.</summary>
    /// <param name="userId">The user whose data changed.</param>
    /// <param name="entity">The kind of record.</param>
    /// <param name="kind">What happened to it.</param>
    /// <param name="id">The record's id.</param>
    /// <returns>A task that completes when the notice is sent.</returns>
    public async Task NotifyAsync(Guid userId, ChangedEntity entity, ChangeKind kind, Guid id)
    {
        await _reports.InvalidateAsync(userId);
        await _hub.Clients.User(HubUserIdProvider.IdOf(userId)).Changed(new DataChange { Entity = entity, Kind = kind, Id = id });
    }
}
```

The frontend side needs nothing new. The reports page already loads its
summary again when the changes hub reports a change to any kind of item a
summary is built from:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/changes.rs
/// Totals worked out from the entries, by client and project (the dashboard, the reports).
pub const SUMMARIES: &[ChangedEntity] = &[ChangedEntity::TimeEntry, ChangedEntity::Project, ChangedEntity::Client];
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
    let mut summary = use_resource(move || {
        let _ = summaries();
        let request = filter().map(|f| f.summary_query());
        async move {
            match request {
                Ok(request) => Some(api::reports::summary(&request).await),
                Err(_) => None,
            }
        }
    });
```

**Watch for.**
- Clear first, notify second. The other order lets the page's reload reach
  the cache before the clear and show the old summary until the next change.
- Prove the wiring end to end: cache a summary, record time over REST, check
  the user's key is gone, fetch again; and check that one user's change
  leaves another user's cached reports alone.
- A change made by something that does not call the notifier (a database
  script, another program) is not seen; the expiry is the only bound then.
- After a lost connection the frontend reloads everything it shows
  (`on_reconnected` gives `ChangeNote::All` in `live/changes.rs`); the cache
  needs nothing for that, because it was cleared on the server when the
  change happened.
- With several backend instances, each instance's hub reaches only its own
  connections; relay the change notices between instances (see "Relay change
  notices between backend instances with Redis publish/subscribe" in
  BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md). The cache itself is shared, so clearing it on
  one instance clears it for all.

**See also.** "Tell a user's other tabs that their data changed, from the REST
controllers" and "Reload the data a page shows when it changed somewhere
else" in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md (the notifier and the page's reload this
recipe builds on).

### Keep the site working when Redis is not

**When you want this.** Redis is a cache here, not the store of record. If it
is down, slow or restarting, every request must still be answered - from the
database, more slowly - and the outage must show in the log.

**The shape.** The multiplexer is created with `AbortOnConnectFail = false`
(start-up does not fail, and it keeps reconnecting). Each cache operation
catches exactly the library's transport failures, logs them and carries on:
a read becomes a miss, a write is skipped, a failed invalidation is logged as
an error because it can leave reports stale until they expire.

**Code.**

```csharp
// Pattern
/// <inheritdoc />
public async Task InvalidateAsync(Guid userId)
{
    try
    {
        await Database.KeyDeleteAsync(ReportCacheKeys.User(userId));
    }
    catch (Exception e) when (e is RedisConnectionException or RedisTimeoutException)
    {
        //The reports stay cached until they expire; say so loudly.
        _logger.LogError(e, "The report cache of user {UserId} could not be cleared; reports may be stale for up to {Minutes} minutes.",
            userId, _expiry.TotalMinutes);
    }
}
```

```csharp
// Pattern
[Fact]
public async Task InvalidateAsync_logs_an_error_instead_of_failing_the_change()
{
    //Arrange
    _database.Setup(d => d.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
        .ThrowsAsync(new RedisTimeoutException(CommandFlags.None, "Timeout awaiting response.", CommandStatus.Sent));
    var sut = CreateCache();

    //Act
    var act = () => sut.InvalidateAsync(UserId);

    //Assert
    await act.Should().NotThrowAsync();
    _logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<RedisTimeoutException>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()),
        Times.Once());
}
```

**Watch for.**
- `catch (RedisException)` does NOT catch a timeout: `RedisTimeoutException`
  derives from `TimeoutException`, and `RedisCommandException` from
  `Exception`. Name the types you mean (the CodeBrix.Redis library's
  AGENT-README, THE ERROR MODEL).
- Do not catch `RedisCommandException` or `RedisServerException` here: they
  mean the code sent a wrong command, which a test should see.
- Log the whole `RedisTimeoutException`; its message carries queue depths and
  thread-pool counts, usually the real cause.

**See also.** "Store a cached value as JSON and set its expiry in the same
transaction" (the read and write that catch the same failures).
