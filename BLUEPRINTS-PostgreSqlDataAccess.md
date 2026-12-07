# CodeBrix.WebPlatform Blueprints: PostgreSQL data access

These recipes cover a platform backend's PostgreSQL database through the
CodeBrix.PostgresClient library, one recipe per way of using it. They begin
with the data source - one per application, owning the pool, the type
mappings and the logging - and a pooled connection opened per call. Then the
repositories: one interface per aggregate, every query scoped to the
signed-in user, the owner matched again in every join and subquery, and a
schema whose composite foreign keys keep one user's rows from ever pointing
at another's.

The middle of the file is the library's mapper used for real: named
parameters from an anonymous object or a dictionary, rows mapped to classes
by column name, zero-or-one rows, single values, aggregate rows read without
a class, paging with totals, dashboard figures in one statement; inserts that
return the stored row, updates that tell "not found" apart, a check and a
change made one statement so concurrent requests cannot both win, and
transactions. Recipes on values come next - NULL on purpose, UTC instants and
calendar dates, bytea, names unique ignoring case - then errors caught by
SQLSTATE and constraint name and translated into errors the API can answer
with. The last section versions the schema with embedded SQL scripts applied
at start-up: creating the database, advisory locks so several instances can
start at once, adding the next script, seeding deterministic demo data once,
and reporting the schema version from the health probe.

Reach for this file whenever the backend reads or writes its database. Every
block comes from the WorkSite sample's data library and API; the library's
own AGENT-README is named where it documents a rule.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Build one data source for the application and log through it](#build-one-data-source-for-the-application-and-log-through-it)
- [Open a pooled connection per call and give it back promptly](#open-a-pooled-connection-per-call-and-give-it-back-promptly)
- [Change a connection string with PgSqlConnectionStringBuilder](#change-a-connection-string-with-pgsqlconnectionstringbuilder)
- [Write repositories over one data source, every query scoped to the user](#write-repositories-over-one-data-source-every-query-scoped-to-the-user)
- [Keep the owner filter in joins, subqueries and LEFT JOIN conditions](#keep-the-owner-filter-in-joins-subqueries-and-left-join-conditions)
- [Make the schema itself keep each user's rows apart](#make-the-schema-itself-keep-each-users-rows-apart)
- [Pass query values as named parameters from an anonymous object](#pass-query-values-as-named-parameters-from-an-anonymous-object)
- [Map rows to classes by column name](#map-rows-to-classes-by-column-name)
- [Read zero or one row, and choose between Single and First](#read-zero-or-one-row-and-choose-between-single-and-first)
- [Read one value with ExecuteScalarAsync](#read-one-value-with-executescalarasync)
- [Read an aggregate row without a class](#read-an-aggregate-row-without-a-class)
- [Build the parameters as a dictionary when the WHERE clause is built at run time](#build-the-parameters-as-a-dictionary-when-the-where-clause-is-built-at-run-time)
- [Query a filtered page and its totals with optional filters](#query-a-filtered-page-and-its-totals-with-optional-filters)
- [Compute dashboard figures in one statement with FILTER](#compute-dashboard-figures-in-one-statement-with-filter)
- [Insert a row and get the stored row back](#insert-a-row-and-get-the-stored-row-back)
- [Update a row and tell "updated" from "not found"](#update-a-row-and-tell-updated-from-not-found)
- [Make a check-and-change safe under concurrency in one statement](#make-a-check-and-change-safe-under-concurrency-in-one-statement)
- [Run several statements in one transaction](#run-several-statements-in-one-transaction)
- [Pass and read NULL deliberately](#pass-and-read-null-deliberately)
- [Store instants as UTC and days as dates](#store-instants-as-utc-and-days-as-dates)
- [Store binary values as bytea and look them up by value](#store-binary-values-as-bytea-and-look-them-up-by-value)
- [Make names unique and searchable ignoring case](#make-names-unique-and-searchable-ignoring-case)
- [Catch a server error by its SQLSTATE and constraint name](#catch-a-server-error-by-its-sqlstate-and-constraint-name)
- [Turn constraint violations into errors the API can answer with](#turn-constraint-violations-into-errors-the-api-can-answer-with)
- [Version the database schema with embedded SQL scripts applied at start-up](#version-the-database-schema-with-embedded-sql-scripts-applied-at-start-up)
- [Create the application database from the maintenance database](#create-the-application-database-from-the-maintenance-database)
- [Run a whole SQL script as one command with no time limit](#run-a-whole-sql-script-as-one-command-with-no-time-limit)
- [Let several instances start at once with PostgreSQL advisory locks](#let-several-instances-start-at-once-with-postgresql-advisory-locks)
- [Add the next schema script](#add-the-next-schema-script)
- [Migrate the database and seed demo data before serving requests](#migrate-the-database-and-seed-demo-data-before-serving-requests)
- [Seed deterministic demo data once](#seed-deterministic-demo-data-once)
- [Report the schema version from the health probe](#report-the-schema-version-from-the-health-probe)

## Related blueprints

- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - how the data library sits beside the wire library and the API, and the settings it is built from
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - a Redis cache in front of a repository from this file
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the sessions table in use, and authorization on every record
- [BLUEPRINTS-Testing-DatabaseContainers.md](BLUEPRINTS-Testing-DatabaseContainers.md) - throw-away PostgreSQL containers, migrated databases per test class, and isolation tests
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - the database container beside the backend
- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - the actions that answer with these rows
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - optimistic concurrency, json and array column types, other transaction levels, bulk loading, LISTEN and NOTIFY, and other database topics no sample shows yet

---

## Connecting through the data source

### Build one data source for the application and log through it

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests` (the API
tests build the same singleton through the real start-up)

**When you want this.** Every backend that uses the CodeBrix.PostgresClient
library. The data source owns the connection pool, the type mappings and
the logging; the library's AGENT-README calls it the recommended entry point
and says to create ONE per connection string for the application's lifetime.

**The shape.** A singleton factory reads the validated settings, makes a
`PgSqlDataSourceBuilder` from the connection string, hands it the
application's `ILoggerFactory`, and builds the `PgSqlDataSource`. Every
repository is a singleton that takes the data source in its constructor
and opens a connection per call. A test or a tool with no logging needs
only `PgSqlDataSource.Create(connectionString)`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs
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
```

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

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (DataSource != null)
        {
            await DataSource.DisposeAsync();
        }
    }
}
```

From `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "PgSql": "Warning"
    }
  },
```

**Watch for.**
- Cache the data source, never an open `PgSqlConnection` (AGENT-README,
  COMMON PITFALLS): a singleton repository holding a connection would share
  one connection across concurrent requests.
- The library logs under the categories `PgSql.Connection`, `PgSql.Command`,
  `PgSql.Transaction`, `PgSql.Exception` and others; the one `PgSql` key in
  `appsettings.json` sets all of them. The connection string is never passed
  to the logger, so the password cannot leak into logs (AGENT-README,
  LOGGING).
- `EnableParameterLogging` is not called: parameter values (password
  hashes, emails) stay out of the logs. Keep it off in production.
- The factory runs lazily, after every configuration source is in, so a test
  host's settings reach the connection string (see "Read the settings after
  every configuration source is in" in BLUEPRINTS-BackendDataAndServices.md).
- Dispose a data source you create yourself (`DatabaseFixture` does); the
  host disposes the singleton.
- All SQL lives in the data-access library; the API project only registers
  it. Classes that only the server sees (the user with its password hash,
  session rows, repository inputs and filters) stay there or in the API
  project; what crosses the wire is in WorkSite.Core (the sample's
  MAINTAINER-README.txt, THE RULE FOR WHERE A CLASS LIVES).
- The repositories are singletons because they keep no per-request state;
  every method takes the user id and a cancellation token. The controllers
  and hubs take the interfaces.

**See also.** The CodeBrix.PostgresClient library's AGENT-README, CORE API
REFERENCE (PgSqlDataSource, PgSqlDataSourceBuilder) and PERFORMANCE TIPS 1.

### Open a pooled connection per call and give it back promptly

**Also seen in.** every repository in `WorkSite.DataAccess/Repositories`

**When you want this.** Every repository method. Opening from the pool is
cheap; holding a connection is not.

**The shape.** `await using var connection = await
_dataSource.OpenConnectionAsync(cancellationToken);` at the top of the
method; the connection goes back to the pool when the method ends. When the
method makes a SECOND call that opens its own connection (create, then read
the row back through `GetAsync`), the first connection is scoped to a block,
`await using (...) { ... }`, so it is returned before the second is taken.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
    /// <inheritdoc />
    public async Task<Client> GetAsync(Guid userId, Guid clientId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Client>(
            Select + "WHERE c.user_id = @userId AND c.id = @clientId",
            new { userId, clientId }, cancellationToken: cancellationToken);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
    /// <inheritdoc />
    public async Task<Client> CreateAsync(Guid userId, ClientInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var clientId = Guid.CreateVersion7();
        await using (var connection = await _dataSource.OpenConnectionAsync(cancellationToken))
        {
            try
            {
                await connection.ExecuteAsync(
                    "INSERT INTO clients (id, user_id, name, contact_name, contact_email, notes, color, is_archived, created_at) " +
                    "VALUES (@clientId, @userId, @name, @contactName, @contactEmail, @notes, @color, @isArchived, @createdAt)",
                    new
                    {
                        clientId,
                        userId,
                        name = input.Name,
                        contactName = input.ContactName ?? string.Empty,
                        contactEmail = input.ContactEmail ?? string.Empty,
                        notes = input.Notes ?? string.Empty,
                        color = input.Color,
                        isArchived = input.IsArchived,
                        createdAt = DateTime.UtcNow,
                    },
                    cancellationToken: cancellationToken);
            }
            catch (PostgresException e) when (UniqueViolations.Translate(e) != null)
            {
                throw UniqueViolations.Translate(e);
            }
        }

        return await GetAsync(userId, clientId, cancellationToken);
    }
```

**Watch for.**
- A connection runs one command at a time. The repositories `await` each
  call before the next, and buffered results (`QueryAsync<T>` materializes
  every row before it returns) leave no reader open; never share one
  connection across parallel tasks (AGENT-README, COMMON PITFALLS).
- The block form matters under load: with the plain `await using var`, the
  read-back would hold two pooled connections at once for each create.
- The mapper's methods also accept a CLOSED connection and open and close it
  for the call; the sample always opens through the data source so the pool,
  logging and settings are the data source's.
- Several calls on one opened connection are normal: `DashboardRepository`
  runs five queries on one connection, one after another.

### Change a connection string with PgSqlConnectionStringBuilder

**Also seen in.** `PostgresServer.ForDatabaseAsync` in both test projects

**When you want this.** Deriving one connection string from another: the
same server with another database, the same database without pooling, or
reading which database a string names.

**The shape.** `new PgSqlConnectionStringBuilder(connectionString)` parses
it; its typed properties (`Database`, `Pooling`) are read and set; its
`ConnectionString` gives the new text. No string surgery on `;`-separated
pairs.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    /// <summary>The name of the application database, from the connection string.</summary>
    public string DatabaseName => new PgSqlConnectionStringBuilder(_connectionString).Database;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    private static string WithoutPooling(string connectionString)
        => new PgSqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs
    /// <summary>A connection string for a database on the test server; the database is not created.</summary>
    /// <param name="database">The database name.</param>
    /// <returns>The connection string.</returns>
    public static async Task<string> ForDatabaseAsync(string database)
    {
        var builder = new PgSqlConnectionStringBuilder(await GetServerConnectionStringAsync()) { Database = database };
        return builder.ConnectionString;
    }
```

**Watch for.**
- `Pooling = false` is for connections whose END matters: the migrator's
  advisory lock is a session lock, and it must really end when the
  connection is closed, not live on in a pooled physical connection.
- A connection opened with `new PgSqlConnection(connectionString)` still
  uses an internal pool keyed by the string, but none of a data source's
  type mappings or logging (AGENT-README, PgSqlConnection); the migrator
  and test helpers use it for one-off work, the repositories use the data
  source.

## Repositories and per-user isolation

### Write repositories over one data source, every query scoped to the user

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs`
(builds the `PgSqlDataSource` and registers the repositories as singletons)

**When you want this.** The data access of a multi-user backend. Each user
must only ever see and change their own rows, and the controllers should talk
to an interface a test can replace.

**The shape.** One interface per aggregate (`IClientRepository`) with every
method taking the owning `userId`; a sealed PostgreSQL implementation that
takes the shared `PgSqlDataSource`, opens a pooled connection per call, and
puts `user_id = @userId` in every WHERE clause. Reads use a shared `Select`
constant with computed totals; `Get` returns null for "not found or someone
else's", so the API cannot tell (and cannot reveal) the difference. New ids
are `Guid.CreateVersion7()` (time-ordered).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
public sealed class ClientRepository : IClientRepository
{
    private const string Select =
        "SELECT c.id, c.name, c.contact_name, c.contact_email, c.notes, c.color, c.is_archived, c.created_at, " +
        "(SELECT count(*) FROM projects p WHERE p.client_id = c.id AND p.user_id = c.user_id) AS project_count, " +
        "(SELECT coalesce(sum(te.hours), 0) FROM time_entries te JOIN projects p ON p.id = te.project_id " +
        " WHERE p.client_id = c.id AND te.user_id = c.user_id) AS total_hours " +
        "FROM clients c ";

    private readonly PgSqlDataSource _dataSource;

    /// <summary>Creates the repository.</summary>
    /// <param name="dataSource">The application database.</param>
    public ClientRepository(PgSqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Client>> ListAsync(Guid userId, bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var clients = await connection.QueryAsync<Client>(
            Select + "WHERE c.user_id = @userId AND (@includeArchived OR NOT c.is_archived) " +
            "ORDER BY lower(c.name), c.id",
            new { userId, includeArchived }, cancellationToken: cancellationToken);
        return clients.ToList();
    }

    /// <inheritdoc />
    public async Task<Client> GetAsync(Guid userId, Guid clientId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Client>(
            Select + "WHERE c.user_id = @userId AND c.id = @clientId",
            new { userId, clientId }, cancellationToken: cancellationToken);
    }
```

**Watch for.**
- The query helpers build the Core class straight from the columns: the
  PostgreSQL client matches columns to properties ignoring case and
  underscores, so `contact_name` fills `ContactName` and `project_count`
  fills `ProjectCount` with no aliases (CodeBrix.PostgresClient
  AGENT-README, RESULT MAPPING). Aliases are still needed for joined names
  (`c.name AS client_name`).
- Orders always end with the id (`ORDER BY lower(c.name), c.id`), so equal
  names come back in a stable order.
- An optional uuid filter needs a type: `@clientId::uuid IS NULL OR
  p.client_id = @clientId::uuid` (ProjectRepository); likewise a nullable
  `decimal` is passed as `@hourlyRate::numeric`.
- Create and update return the row read back through `GetAsync`, so the
  answer carries the computed totals.

### Keep the owner filter in joins, subqueries and LEFT JOIN conditions

**When you want this.** The queries that are easiest to get wrong in a
multi-user database: aggregates in subqueries, joins across three tables,
and LEFT JOINs that must keep rows that have no data.

**The shape.** Every join and correlated subquery matches the owner as well
as the key (`p.user_id = c.user_id`, `te.user_id = c.user_id`), so a row of
one user can never be counted under another's even if ids were ever shared.
In a LEFT JOIN over generated rows (one per day), the owner test goes in
the JOIN's ON clause, not the WHERE clause: in WHERE it would remove the
days with no entries.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
    private const string Select =
        "SELECT c.id, c.name, c.contact_name, c.contact_email, c.notes, c.color, c.is_archived, c.created_at, " +
        "(SELECT count(*) FROM projects p WHERE p.client_id = c.id AND p.user_id = c.user_id) AS project_count, " +
        "(SELECT coalesce(sum(te.hours), 0) FROM time_entries te JOIN projects p ON p.id = te.project_id " +
        " WHERE p.client_id = c.id AND te.user_id = c.user_id) AS total_hours " +
        "FROM clients c ";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/DashboardRepository.cs
        var counts = (IDictionary<string, object>)(await connection.QueryAsync(
            "SELECT " +
            "(SELECT count(*)::integer FROM projects p JOIN clients c ON c.id = p.client_id AND c.user_id = p.user_id " +
            "  WHERE p.user_id = @userId AND NOT p.is_archived AND NOT c.is_archived) AS active_project_count, " +
            "(SELECT count(*)::integer FROM clients c WHERE c.user_id = @userId AND NOT c.is_archived) AS active_client_count",
            new { userId }, cancellationToken: cancellationToken)).Single();

        var daily = await connection.QueryAsync<DailyHours>(
            "SELECT d.day::date AS date, " +
            "coalesce(sum(te.hours), 0) AS hours, " +
            "coalesce(sum(te.hours) FILTER (WHERE te.is_billable), 0) AS billable_hours " +
            "FROM generate_series(@dailyStart::date, @today::date, interval '1 day') AS d(day) " +
            "LEFT JOIN time_entries te ON te.user_id = @userId AND te.work_date = d.day::date " +
            "GROUP BY d.day ORDER BY d.day",
            new { userId, dailyStart, today }, cancellationToken: cancellationToken);
```

**Watch for.**
- The one shared `From` constant of `TimeEntryRepository` is reused by the
  report and dashboard repositories, so the owner-matching joins are
  written once.
- A table with no owner column of its own (`sessions` has one; `schema_version`
  is global) is either not user data or must be reached through an owner.
- The data-layer scenario test calls every repository method as another
  user (see "Prove user isolation with a scenario test at both layers" in
  BLUEPRINTS-Testing-DatabaseContainers.md).

**See also.** "Write repositories over one data source, every query scoped to
the user"; "Make the schema itself keep each user's rows apart".

### Make the schema itself keep each user's rows apart

**When you want this.** A WHERE clause can be forgotten. When child rows carry
the owning user as well as their parent's id, a composite foreign key makes
it impossible for one user's project or time entry to point at another
user's rows, whatever the code does.

**The shape.** Every table below `users` has a `user_id`. Parents declare
`UNIQUE (id, user_id)`; children reference `(parent_id, user_id)`. Unique
names are unique per owner and case-insensitive through an index on
`lower(name)`. CHECK constraints repeat the value rules.

**Code.**

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
CREATE TABLE projects (
    id           uuid          PRIMARY KEY,
    user_id      uuid          NOT NULL,
    client_id    uuid          NOT NULL,
    name         varchar(120)  NOT NULL,
    description  text          NOT NULL DEFAULT '',
    hourly_rate  numeric(10,2),
    is_billable  boolean       NOT NULL DEFAULT true,
    is_archived  boolean       NOT NULL DEFAULT false,
    created_at   timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT ck_projects_hourly_rate CHECK (hourly_rate IS NULL OR (hourly_rate >= 0 AND hourly_rate <= 10000)),
    CONSTRAINT fk_projects_client FOREIGN KEY (client_id, user_id) REFERENCES clients (id, user_id),
    CONSTRAINT ux_projects_id_user UNIQUE (id, user_id)
);

CREATE UNIQUE INDEX ux_projects_client_name ON projects (client_id, lower(name));
CREATE INDEX ix_projects_user_id ON projects (user_id);
```

The repositories join on both columns too:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
    /// <summary>The joins every time-entry query uses; each join also matches the owning user.</summary>
    internal const string From =
        "FROM time_entries te " +
        "JOIN projects p ON p.id = te.project_id AND p.user_id = te.user_id " +
        "JOIN clients c ON c.id = p.client_id AND c.user_id = p.user_id ";
```

**Watch for.**
- The constraint names matter: the repositories translate violations by
  name (see the next recipe), so name every constraint and index.
- The isolation is proved end to end by a scenario test at both layers (see
  "Prove user isolation with a scenario test at both layers" in
  BLUEPRINTS-Testing-DatabaseContainers.md).

## Reading

### Pass query values as named parameters from an anonymous object

**Also seen in.** every repository

**When you want this.** Every statement with a value in it. Values never go
into the SQL text.

**The shape.** The SQL names each value `@name`; the second argument of the
mapper call is an anonymous object whose property names match (the match
ignores case). A C# local with the same name can be passed as is (`new {
userId, clientId }`); other values are renamed in the object (`name =
input.Name`). Optional arguments after it are the transaction and the
cancellation token; when there is no transaction the token is passed by
name.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
                rows = await connection.ExecuteAsync(
                    "UPDATE clients SET name = @name, contact_name = @contactName, contact_email = @contactEmail, " +
                    "notes = @notes, color = @color, is_archived = @isArchived " +
                    "WHERE id = @clientId AND user_id = @userId",
                    new
                    {
                        clientId,
                        userId,
                        name = input.Name,
                        contactName = input.ContactName ?? string.Empty,
                        contactEmail = input.ContactEmail ?? string.Empty,
                        notes = input.Notes ?? string.Empty,
                        color = input.Color,
                        isArchived = input.IsArchived,
                    },
                    cancellationToken: cancellationToken);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
    /// <inheritdoc />
    public async Task<IReadOnlyList<Client>> ListAsync(Guid userId, bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var clients = await connection.QueryAsync<Client>(
            Select + "WHERE c.user_id = @userId AND (@includeArchived OR NOT c.is_archived) " +
            "ORDER BY lower(c.name), c.id",
            new { userId, includeArchived }, cancellationToken: cancellationToken);
        return clients.ToList();
    }
```

**Watch for.**
- The mapper recognises ONLY `@name`; `:name` is not bound by it
  (AGENT-README, PGSQLMAPPER).
- Properties the SQL does not use are skipped, so one object can serve
  several statements; `DeleteAsync` passes the same `new { userId, clientId
  }` to its DELETE and to its EXISTS check.
- A `bool` parameter can stand in a WHERE clause on its own:
  `(@includeArchived OR NOT c.is_archived)` lists everything or only active
  rows with one fixed SQL string.
- `cancellationToken: cancellationToken` by name, because the parameter
  before it (the transaction) is skipped.
- Enum values bind as their underlying integer through the mapper; the
  sample never passes an enum - `ReportRepository` switches on it to pick a
  fixed SQL string instead.

### Map rows to classes by column name

**Also seen in.** every `QueryAsync<T>` call in the repositories

**When you want this.** Reading rows into the classes the API returns, with
no mapping code.

**The shape.** `QueryAsync<T>`, `QuerySingleOrDefaultAsync<T>` and friends
build a `T` per row: a public parameterless constructor and writable public
properties. Columns bind to properties ignoring case AND underscores, so
`project_id` fills `ProjectId` and `created_at` fills `CreatedAt` with no
alias. Aliases are written only where the column's own name is not the
property's: a joined table's `name` becomes `project_name` or
`client_name`, a computed value gets the property's name.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
    /// <summary>The joins every time-entry query uses; each join also matches the owning user.</summary>
    internal const string From =
        "FROM time_entries te " +
        "JOIN projects p ON p.id = te.project_id AND p.user_id = te.user_id " +
        "JOIN clients c ON c.id = p.client_id AND c.user_id = p.user_id ";

    /// <summary>The columns of <see cref="TimeEntry"/>.</summary>
    internal const string Columns =
        "te.id, te.project_id, p.name AS project_name, p.client_id, c.name AS client_name, te.work_date, te.hours, " +
        "te.description, te.is_billable, te.created_at, te.updated_at ";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/TimeEntry.cs
/// <summary>Hours worked on one project on one day.</summary>
[WireRequired]
public sealed class TimeEntry
{
    /// <summary>The entry's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The project the hours were worked on.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>The project's name.</summary>
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>The project's client.</summary>
    public Guid ClientId { get; set; }

    /// <summary>The client's name.</summary>
    public string ClientName { get; set; } = string.Empty;

    /// <summary>The day the work was done.</summary>
    public DateOnly WorkDate { get; set; }

    /// <summary>The hours worked, more than 0 and at most 24, two decimals.</summary>
    public decimal Hours { get; set; }

    /// <summary>What was done, or "".</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Whether the hours are billable.</summary>
    public bool IsBillable { get; set; }

    /// <summary>When the entry was created (UTC).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When the entry was last changed (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
```

**Watch for.**
- The classes the rows land in are often the wire classes of the Core
  library (`TimeEntry` carries `[WireRequired]` for the generated client);
  the mapper does not care, it needs only the public setters.
- Width changes are converted: `ClientRepository`'s `count(*)` (a `bigint`)
  fills the `int ProjectCount` property (AGENT-README, RESULT MAPPING).
- `date` columns fill `DateOnly` properties (`WorkDate`); `numeric` fills
  `decimal`; `uuid` fills `Guid`; `timestamptz` fills `DateTime` with
  `Kind` Utc.
- A column with no matching property is ignored silently, and so is a
  property with no matching column: a misspelt alias leaves the property at
  its default instead of failing. The repository tests read every property
  back to catch that.
- A NULL column leaves the property at its default; use a nullable property
  (`decimal?`) where NULL means something (see "Pass and read NULL
  deliberately").

### Read zero or one row, and choose between Single and First

**Also seen in.** `SessionRepository.GetAsync`, every `GetAsync`

**When you want this.** A "get by id" that returns null when there is no
such row (or it is someone else's), and a lookup that may match more than one
row but should return the best one.

**The shape.** `QuerySingleOrDefaultAsync<T>` returns null for no row and
THROWS for more than one: right for a lookup by primary key, where two rows
would be a bug. `QueryFirstOrDefaultAsync<T>` returns the first of any
number of rows: right with an `ORDER BY ... LIMIT 1` that decides which one
wins. The non-OrDefault forms throw on an empty result; use them only when
"no row" cannot happen (an INSERT ... RETURNING).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/UserRepository.cs
    /// <inheritdoc />
    public async Task<User> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<User>(
            "SELECT " + Columns + " FROM users WHERE id = @userId",
            new { userId }, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public async Task<User> FindByIdentifierAsync(string identifier, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return null;
        }

        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<User>(
            "SELECT " + Columns + " FROM users " +
            "WHERE lower(username) = lower(@identifier) OR lower(email) = lower(@identifier) " +
            "ORDER BY (lower(username) = lower(@identifier)) DESC LIMIT 1",
            new { identifier = identifier.Trim() }, cancellationToken: cancellationToken);
    }
```

**Watch for.**
- `FindByIdentifierAsync` accepts a username OR an email. Both are unique on
  their own, but the identifier can match one user's username and another
  user's email, so two rows can match; the ORDER BY puts the username match first and `LIMIT 1`
  keeps one.
- A blank identifier returns null before any connection is opened.

### Read one value with ExecuteScalarAsync

**Also seen in.** `UserRepository.UsernameExistsAsync`, `SessionRepository.IsLiveAsync`

**When you want this.** "Does it exist?", "what is the version?", "what is
the id?" - one value, no class.

**The shape.** `ExecuteScalarAsync<T>` returns the first column of the first
row converted to `T`, and `default(T)` when there is no row or the value is
NULL. `SELECT EXISTS (...)` always returns one boolean row. For "the id or
nothing", ask for a nullable type (`Guid?`) so "no row" is `null`, not
`Guid.Empty`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/SessionRepository.cs
    /// <inheritdoc />
    public async Task<bool> IsLiveAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM sessions WHERE id = @sessionId AND user_id = @userId " +
            "AND revoked_at IS NULL AND expires_at > @now)",
            new { sessionId, userId, now = DateTime.UtcNow }, cancellationToken: cancellationToken);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
        var existing = await connection.ExecuteScalarAsync<Guid?>(
            "SELECT id FROM users WHERE lower(username) = lower(@username)",
            new { username = request.Username }, transaction, cancellationToken);
        if (existing.HasValue)
        {
            return new DemoSeedResult { Created = false, UserId = existing.Value };
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/SchemaVersionReader.cs
    /// <summary>The highest applied schema version; 0 when none has been applied.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The version.</returns>
    public async Task<int> GetCurrentVersionAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(
            "SELECT CASE WHEN to_regclass('schema_version') IS NULL THEN 0 " +
            "ELSE (SELECT coalesce(max(version), 0) FROM schema_version) END",
            cancellationToken: cancellationToken);
    }
```

**Watch for.**
- `coalesce(max(version), 0)` makes the empty table answer 0 instead of
  NULL; `to_regclass('schema_version') IS NULL` makes a database with no
  table at all answer 0 too, in the same statement.
- The time a check is made against is a parameter (`@now`), taken from
  `DateTime.UtcNow` in .NET, rather than the server's `now()`: the tests and
  the server agree on one clock.

### Read an aggregate row without a class

**Also seen in.** `DashboardRepository.GetAsync`, `TimeEntryRepository.QueryAsync`

**When you want this.** Totals and counts that go into several properties of
a bigger answer, where a class just for the row would be clutter.

**The shape.** The non-generic `QueryAsync` returns `dynamic` rows; each is an
`ExpandoObject`, which is an `IDictionary<string, object>` keyed by the
exact column names. Cast the single row to the dictionary and cast each
value to the .NET type its PostgreSQL type maps to.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ReportRepository.cs
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var totals = (IDictionary<string, object>)(await connection.QueryAsync(
            "SELECT coalesce(sum(te.hours), 0) AS total_hours, " +
            "coalesce(sum(te.hours) FILTER (WHERE te.is_billable), 0) AS billable_hours, " +
            "coalesce(sum(te.hours) FILTER (WHERE NOT te.is_billable), 0) AS non_billable_hours, " +
            "coalesce(round(sum(te.hours * p.hourly_rate) FILTER (WHERE te.is_billable), 2), 0) AS total_amount, " +
            "count(*)::integer AS entry_count " +
            TimeEntryRepository.From + whereClause,
            parameters, cancellationToken: cancellationToken)).Single();
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ReportRepository.cs
        return new ReportSummary
        {
            From = query.From,
            To = query.To,
            GroupBy = query.GroupBy.ToString().ToLowerInvariant(),
            TotalHours = (decimal)totals["total_hours"],
            BillableHours = (decimal)totals["billable_hours"],
            NonBillableHours = (decimal)totals["non_billable_hours"],
            TotalAmount = (decimal)totals["total_amount"],
            EntryCount = (int)totals["entry_count"],
            Rows = rows,
        };
```

**Watch for.**
- A dynamic row's values are NOT converted to your types: `count(*)` is
  `bigint` (a `long`), so the SQL casts it (`count(*)::integer`) before C#
  casts it to `int`; `sum(numeric)` is `decimal`.
- `sum(...)` over no rows is NULL, which a dynamic row gives as `null`;
  `coalesce(..., 0)` keeps the `(decimal)` cast from failing.
- The keys are the column names exactly as written in the SQL (aliases), so
  alias every computed column.

### Build the parameters as a dictionary when the WHERE clause is built at run time

**Also seen in.** `samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs`
(`QueryAsync`, with paging around it: see "Query a filtered page and its
totals with optional filters")

**When you want this.** A search or report with optional filters, where the
set of parameters depends on which filters are set.

**The shape.** A list of fixed SQL fragments and a
`Dictionary<string, object>` grow together, one entry per filter that is
set; the fragments are joined with AND. The dictionary is the mapper's
parameter argument in place of an anonymous object, and the same dictionary
serves two queries (totals and rows) because unused keys are skipped.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ReportRepository.cs
    private static (string WhereClause, Dictionary<string, object> Parameters) BuildFilter(Guid userId, DateOnly from,
        DateOnly to, Guid? clientId, Guid? projectId)
    {
        var parameters = new Dictionary<string, object>
        {
            ["userId"] = userId,
            ["from"] = from,
            ["to"] = to,
        };
        var where = new List<string> { "te.user_id = @userId", "te.work_date BETWEEN @from AND @to" };
        if (clientId.HasValue)
        {
            where.Add("p.client_id = @clientId");
            parameters["clientId"] = clientId.Value;
        }

        if (projectId.HasValue)
        {
            where.Add("te.project_id = @projectId");
            parameters["projectId"] = projectId.Value;
        }

        return ("WHERE " + string.Join(" AND ", where) + " ", parameters);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
        parameters["limit"] = pageSize;
        parameters["offset"] = (long)(page - 1) * pageSize;
        var items = await connection.QueryAsync<TimeEntry>(
            "SELECT " + Columns + From + whereClause +
            "ORDER BY te.work_date DESC, te.created_at DESC, te.id DESC LIMIT @limit OFFSET @offset",
            parameters, cancellationToken: cancellationToken);
```

**Watch for.**
- Only fixed strings ever reach the SQL; user input reaches only the
  dictionary.
- An OFFSET is computed as `long` (`(long)(page - 1) * pageSize`) so a huge
  page number cannot overflow `int` before PostgreSQL sees it.
- The keys are the names without `@`.

### Query a filtered page and its totals with optional filters

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs`
(the list action that turns the query string into the filter)

**When you want this.** A list page with optional filters, paging and totals
over the whole filtered set (not just the page).

**The shape.** The WHERE clause is built from a list of fixed SQL fragments,
one per filter that is set, and the parameters go into a dictionary - no
user text is ever concatenated into SQL. One query reads the count and the
sum as a dynamic row; the second reads the page with `LIMIT`/`OFFSET`. Page
and page size are clamped.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
        filter ??= new TimeEntryFilter();
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var parameters = new Dictionary<string, object> { ["userId"] = userId };
        var where = new List<string> { "te.user_id = @userId" };
        if (filter.From.HasValue)
        {
            where.Add("te.work_date >= @from");
            parameters["from"] = filter.From.Value;
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
        var whereClause = "WHERE " + string.Join(" AND ", where) + " ";

        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var totals = (IDictionary<string, object>)(await connection.QueryAsync(
            "SELECT count(*)::integer AS total_count, coalesce(sum(te.hours), 0) AS total_hours " + From + whereClause,
            parameters, cancellationToken: cancellationToken)).Single();

        parameters["limit"] = pageSize;
        parameters["offset"] = (long)(page - 1) * pageSize;
        var items = await connection.QueryAsync<TimeEntry>(
            "SELECT " + Columns + From + whereClause +
            "ORDER BY te.work_date DESC, te.created_at DESC, te.id DESC LIMIT @limit OFFSET @offset",
            parameters, cancellationToken: cancellationToken);

        return new TimeEntryPage
        {
            Items = items.ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = (int)totals["total_count"],
            TotalHours = (decimal)totals["total_hours"],
        };
```

**Watch for.**
- `count(*)` is `bigint` in PostgreSQL; cast it (`::integer`) when you read
  the dynamic row and cast to `int` in C#.
- The filter class lives in DataAccess (it is server-only); the API turns the
  query string into it.
- The report repository builds its filter the same way
  (`ReportRepository.BuildFilter`) and picks one of five grouping queries
  with a `switch` on the enum - fixed SQL strings again.

### Compute dashboard figures in one statement with FILTER

**Also seen in.** `samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ReportRepository.cs`
(the same `FILTER` measures for report rows)

**When you want this.** A dashboard of several sums over different periods,
and a chart that needs a row for every day - including days with no data.

**The shape.** One aggregate query with `sum(...) FILTER (WHERE ...)` per
figure, over a date range that covers all of them; the result is a dynamic
row read by column name. `generate_series` produces one row per day and a
LEFT JOIN fills the hours, so empty days come back as zero. The period
boundaries come from Core's `ReportPeriods`, and "today" is a parameter, so
tests choose it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/DashboardRepository.cs
        var daily = await connection.QueryAsync<DailyHours>(
            "SELECT d.day::date AS date, " +
            "coalesce(sum(te.hours), 0) AS hours, " +
            "coalesce(sum(te.hours) FILTER (WHERE te.is_billable), 0) AS billable_hours " +
            "FROM generate_series(@dailyStart::date, @today::date, interval '1 day') AS d(day) " +
            "LEFT JOIN time_entries te ON te.user_id = @userId AND te.work_date = d.day::date " +
            "GROUP BY d.day ORDER BY d.day",
            new { userId, dailyStart, today }, cancellationToken: cancellationToken);
```

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/DashboardRepository.cs
        var totals = (IDictionary<string, object>)(await connection.QueryAsync(
            "SELECT " +
            "coalesce(sum(te.hours) FILTER (WHERE te.work_date = @today), 0) AS hours_today, " +
            "coalesce(sum(te.hours) FILTER (WHERE te.work_date BETWEEN @weekStart AND @weekEnd), 0) AS hours_this_week, " +
            // ...
            "coalesce(round(sum(te.hours * p.hourly_rate) FILTER " +
            "  (WHERE te.work_date BETWEEN @monthStart AND @monthEnd AND te.is_billable), 2), 0) AS amount_this_month " +
            "FROM time_entries te JOIN projects p ON p.id = te.project_id AND p.user_id = te.user_id " +
            "WHERE te.user_id = @userId AND te.work_date BETWEEN @minDate AND @maxDate",
            new
            {
                // ...
            },
            cancellationToken: cancellationToken)).Single();
```

**Watch for.**
- Amounts count only billable hours on projects with a rate and are rounded
  to cents in SQL (`round(..., 2)`); a project with no rate adds nothing.
- The sizes of the lists (`DailyDays`, `TopProjectCount`,
  `RecentEntryCount`) are public constants on the repository, so the tests
  use the same numbers.

## Writing

### Insert a row and get the stored row back

**Also seen in.** `SessionRepository.CreateAsync`; `ClientRepository`,
`ProjectRepository` and `TimeEntryRepository` (insert, then read back)

**When you want this.** Creating a row and answering with it, including what
the database decided (defaults, the key, computed values).

**The shape.** Keys are made in .NET with `Guid.CreateVersion7()` (time
ordered) and passed as a
parameter, so the code knows the key before the INSERT runs. When the table
alone has every column the answer needs, `INSERT ... RETURNING <columns>`
with `QuerySingleAsync<T>` gives the stored row in the same round trip. When
the answer has computed columns from other tables (a client's project count
and hours), the repository inserts with `ExecuteAsync` and then reads the
row through its own `GetAsync`, so a created row and a read row are built by
the same SELECT.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/UserRepository.cs
    /// <inheritdoc />
    public async Task<User> CreateAsync(NewUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            return await connection.QuerySingleAsync<User>(
                "INSERT INTO users (id, first_name, last_name, email, username, password_hash, is_demo, created_at) " +
                "VALUES (@id, @firstName, @lastName, @email, @username, @passwordHash, @isDemo, @createdAt) " +
                "RETURNING " + Columns,
                new
                {
                    id = Guid.CreateVersion7(),
                    firstName = user.FirstName,
                    lastName = user.LastName,
                    email = user.Email,
                    username = user.Username,
                    passwordHash = user.PasswordHash,
                    isDemo = user.IsDemo,
                    createdAt = DateTime.UtcNow,
                },
                cancellationToken: cancellationToken);
        }
        catch (PostgresException e) when (UniqueViolations.Translate(e) != null)
        {
            throw UniqueViolations.Translate(e);
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ProjectRepository.cs
    /// <inheritdoc />
    public async Task<Project> CreateAsync(Guid userId, ProjectInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var projectId = Guid.CreateVersion7();
        await using (var connection = await _dataSource.OpenConnectionAsync(cancellationToken))
        {
            try
            {
                await connection.ExecuteAsync(
                    "INSERT INTO projects (id, user_id, client_id, name, description, hourly_rate, is_billable, is_archived, created_at) " +
                    "VALUES (@projectId, @userId, @clientId, @name, @description, @hourlyRate::numeric, @isBillable, @isArchived, @createdAt)",
                    new
                    {
                        projectId,
                        userId,
                        clientId = input.ClientId,
                        name = input.Name,
                        description = input.Description ?? string.Empty,
                        hourlyRate = input.HourlyRate,
                        isBillable = input.IsBillable,
                        isArchived = input.IsArchived,
                        createdAt = DateTime.UtcNow,
                    },
                    cancellationToken: cancellationToken);
            }
            catch (PostgresException e) when (Translate(e) != null)
            {
                throw Translate(e);
            }
        }

        return await GetAsync(userId, projectId, cancellationToken);
    }
```

**Watch for.**
- `created_at` has a database default (`DEFAULT now()`), but the sample
  passes `DateTime.UtcNow` anyway: the time comes from one clock, and the
  seeder can pass a time in the past.
- The unique-violation `catch` wraps only the INSERT; the read-back is
  outside it.
- `ExecuteAsync` returns the number of rows affected; an INSERT of one row
  returns 1, and the sample does not need to look.

### Update a row and tell "updated" from "not found"

**Also seen in.** `ClientRepository.UpdateAsync`, `ProjectRepository.UpdateAsync`

**When you want this.** A PUT or a change that must report 404 when the row
does not exist or belongs to someone else.

**The shape.** The UPDATE's WHERE clause names the row AND its owner;
`ExecuteAsync` returns how many rows it changed. 0 means "not found or not
yours", and the method returns null (or false) without a second query. When
the caller needs the updated row, either read it back (time entries: the
answer has joined names) or use `UPDATE ... RETURNING` with
`QuerySingleOrDefaultAsync<T>`, which is null when nothing matched.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
    /// <inheritdoc />
    public async Task<TimeEntry> UpdateAsync(Guid userId, Guid entryId, TimeEntryInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        int rows;
        await using (var connection = await _dataSource.OpenConnectionAsync(cancellationToken))
        {
            try
            {
                rows = await connection.ExecuteAsync(
                    "UPDATE time_entries SET project_id = @projectId, work_date = @workDate, hours = @hours, " +
                    "description = @description, is_billable = @isBillable, updated_at = @now " +
                    "WHERE id = @entryId AND user_id = @userId",
                    new
                    {
                        entryId,
                        userId,
                        projectId = input.ProjectId,
                        workDate = input.WorkDate,
                        hours = input.Hours,
                        description = input.Description ?? string.Empty,
                        isBillable = input.IsBillable,
                        now = DateTime.UtcNow,
                    },
                    cancellationToken: cancellationToken);
            }
            catch (PostgresException e) when (IsProjectReferenceViolation(e))
            {
                throw new ReferenceNotFoundException("projectId", e);
            }
        }

        return rows == 0 ? null : await GetAsync(userId, entryId, cancellationToken);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/UserRepository.cs
    /// <inheritdoc />
    public async Task<User> UpdateProfileAsync(Guid userId, string firstName, string lastName, string email,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            return await connection.QuerySingleOrDefaultAsync<User>(
                "UPDATE users SET first_name = @firstName, last_name = @lastName, email = @email " +
                "WHERE id = @userId RETURNING " + Columns,
                new { userId, firstName, lastName, email }, cancellationToken: cancellationToken);
        }
        catch (PostgresException e) when (UniqueViolations.Translate(e) != null)
        {
            throw UniqueViolations.Translate(e);
        }
    }

    /// <inheritdoc />
    public async Task<bool> UpdatePasswordHashAsync(Guid userId, string passwordHash,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            "UPDATE users SET password_hash = @passwordHash WHERE id = @userId",
            new { userId, passwordHash }, cancellationToken: cancellationToken);
        return rows == 1;
    }
```

**Watch for.**
- `updated_at = @now` is set by the UPDATE itself; `created_at` is never in
  the SET list. The repository test waits a moment and checks that
  `UpdatedAt` moved and `CreatedAt` did not.
- The sample has no optimistic concurrency check (no row version compared
  on update): the last PUT wins. See "Make a check-and-change safe under
  concurrency in one statement" for the races it does guard.

### Make a check-and-change safe under concurrency in one statement

**Also seen in.** `samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs`
and `ProjectRepository.cs` (the guarded deletes)

**When you want this.** Two requests may race to change the same row - two
tabs refreshing with one token, two sign-outs - and only one may succeed, or
the first value written must be kept.

**The shape.** Put the condition in the UPDATE's WHERE clause instead of
reading first and writing second, so the check and the change are one
statement and a second request cannot slip in between them.
The affected-row count (or the RETURNING row) says who won. `coalesce(column,
@now)` keeps a value already set rather than overwriting it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/SessionRepository.cs
    /// <inheritdoc />
    public async Task<bool> RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            "UPDATE sessions SET revoked_at = @now WHERE id = @sessionId AND revoked_at IS NULL",
            new { sessionId, now = DateTime.UtcNow }, cancellationToken: cancellationToken);
        return rows == 1;
    }

    /// <inheritdoc />
    public async Task<bool> RevokeByRefreshTokenHashAsync(byte[] refreshTokenHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refreshTokenHash);
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.ExecuteAsync(
            "UPDATE sessions SET revoked_at = @now " +
            "WHERE (refresh_token_hash = @refreshTokenHash OR previous_refresh_token_hash = @refreshTokenHash) " +
            "AND revoked_at IS NULL",
            new { refreshTokenHash, now = DateTime.UtcNow }, cancellationToken: cancellationToken);
        return rows > 0;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/SessionRepository.cs
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        //One statement, so two refreshes racing with the same token cannot both succeed.
        var rotated = await connection.QuerySingleOrDefaultAsync<Session>(
            "UPDATE sessions SET previous_refresh_token_hash = refresh_token_hash, " +
            "refresh_token_hash = @newHash, last_refreshed_at = @now, expires_at = @newExpiresAt " +
            "WHERE refresh_token_hash = @presentedHash AND revoked_at IS NULL AND expires_at > @now " +
            "RETURNING " + Columns,
            new { presentedHash, newHash, now, newExpiresAt = ToUtc(newExpiresAt) },
            cancellationToken: cancellationToken);
        if (rotated != null)
        {
            return new RefreshResult(RefreshOutcome.Rotated, rotated);
        }

        var replaced = await connection.QuerySingleOrDefaultAsync<Session>(
            "UPDATE sessions SET revoked_at = coalesce(revoked_at, @now) " +
            "WHERE previous_refresh_token_hash = @presentedHash RETURNING " + Columns,
            new { presentedHash, now }, cancellationToken: cancellationToken);
        return replaced != null
            ? new RefreshResult(RefreshOutcome.Reused, replaced)
            : new RefreshResult(RefreshOutcome.Invalid, null);
    }
```

**Watch for.**
- `AND revoked_at IS NULL` makes revoking idempotent and truthful: the
  first call returns true, every later one false (a repository test calls it
  twice).
- The rotation's comment says why it is one statement: "two refreshes racing
  with the same token cannot both succeed".
- The delete guards in `ClientRepository`/`ProjectRepository` use the same
  idea (`AND NOT EXISTS (...)` in the DELETE) and also catch the
  foreign-key violation for a child inserted between the check and the
  delete (see "Turn constraint violations into errors the API can answer
  with").

**See also.** "Rotate the refresh token in one UPDATE and catch a reused
token" in BLUEPRINTS-SecurityAndAuth.md (the whole rotation and what the
outcomes mean).

### Run several statements in one transaction

**Also seen in.** `DatabaseMigrator.ApplyAsync` (one transaction per script)

**When you want this.** Work that must happen completely or not at all:
creating an account with its clients, projects and entries, or applying a
schema script and recording that it was applied.

**The shape.** Open a connection, `await using var transaction = await
connection.BeginTransactionAsync(cancellationToken)`, pass the transaction
as the mapper's third argument on EVERY call, then `CommitAsync`. An early
`return` (or an exception) disposes the transaction without a commit, which
rolls it back. A `PgSqlCommand` takes the transaction in its constructor.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        //Two instances starting together must not both seed.
        await connection.ExecuteAsync("SELECT pg_advisory_xact_lock(@key)", new { key = SeedLockKey }, transaction,
            cancellationToken);

        var existing = await connection.ExecuteScalarAsync<Guid?>(
            "SELECT id FROM users WHERE lower(username) = lower(@username)",
            new { username = request.Username }, transaction, cancellationToken);
        if (existing.HasValue)
        {
            return new DemoSeedResult { Created = false, UserId = existing.Value };
        }

        var now = DateTime.UtcNow;
        var start = request.Today.AddDays(-(HistoryDays - 1));
        var userId = Guid.CreateVersion7();
        await connection.ExecuteAsync(
            "INSERT INTO users (id, first_name, last_name, email, username, password_hash, is_demo, created_at) " +
            "VALUES (@userId, @firstName, @lastName, @email, @username, @passwordHash, true, @createdAt)",
            new
            {
                userId,
                firstName = request.FirstName,
                lastName = request.LastName,
                email = request.Email,
                username = request.Username,
                passwordHash = request.PasswordHash,
                createdAt = Earlier(AtUtc(start.AddDays(-7), 9), now),
            },
            transaction, cancellationToken);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
        foreach (var entry in GenerateEntries(start, request.Today, projects))
        {
            await connection.ExecuteAsync(
                "INSERT INTO time_entries (id, user_id, project_id, work_date, hours, description, is_billable, created_at, updated_at) " +
                "VALUES (@entryId, @userId, @projectId, @workDate, @hours, @description, @isBillable, @createdAt, @createdAt)",
                new
                {
                    entryId = Guid.CreateVersion7(),
                    userId,
                    projectId = entry.ProjectId,
                    workDate = entry.WorkDate,
                    hours = entry.Hours,
                    description = entry.Description,
                    isBillable = entry.Billable,
                    createdAt = Earlier(AtUtc(entry.WorkDate, 16).AddMinutes(entry.Sequence * 7), now),
                },
                transaction, cancellationToken);
            result.EntryCount++;
            result.TotalHours += entry.Hours;
        }

        await transaction.CommitAsync(cancellationToken);
        return result;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    private async Task ApplyAsync(PgSqlConnection connection, MigrationScript script, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Applying schema script {Version:0000}_{Name} to {Database}.",
            script.Version, script.Name, DatabaseName);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await using (var command = new PgSqlCommand(script.Sql, connection, transaction))
            {
                command.CommandTimeout = 0;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await connection.ExecuteAsync(
                "INSERT INTO schema_version (version, name, applied_at) VALUES (@version, @name, @appliedAt)",
                new { version = script.Version, name = script.Name, appliedAt = DateTime.UtcNow },
                transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _logger.LogError(e, "Schema script {Version:0000}_{Name} failed and was rolled back.", script.Version, script.Name);
            throw new MigrationFailedException(script.Version, script.Name, e);
        }
    }
```

**Watch for.**
- With the transaction passed positionally, the token follows positionally
  too: `(sql, param, transaction, cancellationToken)`.
- The seeder's "already exists" path returns without committing; nothing
  was written, so the rollback on dispose costs nothing - and the advisory
  lock taken inside the transaction is released with it.
- The migrator rolls back explicitly with `CancellationToken.None`, so a
  cancelled start-up still rolls back, and rethrows as
  `MigrationFailedException` with the database error inside. A cancellation
  itself is not caught (`when (e is not OperationCanceledException)`).
- The isolation level is the default (Read Committed); the sample never
  passes another, and never uses savepoints.
- Many rows in one transaction are still one INSERT per row here (the
  seeder's whole generated history). The AGENT-README's PERFORMANCE TIPS name
  binary COPY (`BeginBinaryImport`) and `PgSqlBatch` for real bulk loads;
  the sample does not use them.

## Values and types

### Pass and read NULL deliberately

**Also seen in.** `ExportRow`, `Project.HourlyRate`, `Session.RevokedAt`

**When you want this.** Optional values: an optional filter, a rate that may
be absent, a time that is set later.

**The shape.** A `null` property in the parameter object binds SQL NULL. A
NULL parameter has no type for PostgreSQL to infer, so where the SQL cannot
tell the type from its context, it casts: `@clientId::uuid IS NULL OR ...`,
`@hourlyRate::numeric`. Text columns the application treats as "empty, not
missing" are `NOT NULL DEFAULT ''` and the repository writes `?? string.Empty`.
On the way back, a NULL column fills a nullable property (`decimal?`,
`DateTime?`) with null; SQL decides NULL explicitly where it matters
(`CASE ... END` with no ELSE).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ProjectRepository.cs
    /// <inheritdoc />
    public async Task<IReadOnlyList<Project>> ListAsync(Guid userId, Guid? clientId, bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var projects = await connection.QueryAsync<Project>(
            Select + "WHERE p.user_id = @userId " +
            "AND (@clientId::uuid IS NULL OR p.client_id = @clientId::uuid) " +
            "AND (@includeArchived OR (NOT p.is_archived AND NOT c.is_archived)) " +
            "ORDER BY lower(c.name), c.id, lower(p.name), p.id",
            new { userId, clientId, includeArchived }, cancellationToken: cancellationToken);
        return projects.ToList();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/UserRepository.cs
    /// <inheritdoc />
    public async Task<bool> UsernameExistsAsync(string username, Guid? exceptUserId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM users WHERE lower(username) = lower(@username) " +
            "AND (@exceptUserId::uuid IS NULL OR id <> @exceptUserId::uuid))",
            new { username, exceptUserId }, cancellationToken: cancellationToken);
    }
```

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
CREATE TABLE projects (
    id           uuid          PRIMARY KEY,
    user_id      uuid          NOT NULL,
    client_id    uuid          NOT NULL,
    name         varchar(120)  NOT NULL,
    description  text          NOT NULL DEFAULT '',
    hourly_rate  numeric(10,2),
    is_billable  boolean       NOT NULL DEFAULT true,
    is_archived  boolean       NOT NULL DEFAULT false,
    created_at   timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT ck_projects_hourly_rate CHECK (hourly_rate IS NULL OR (hourly_rate >= 0 AND hourly_rate <= 10000)),
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ReportRepository.cs
    /// <inheritdoc />
    public async Task<IReadOnlyList<ExportRow>> GetExportRowsAsync(Guid userId, DateOnly from, DateOnly to,
        Guid? clientId, Guid? projectId, CancellationToken cancellationToken = default)
    {
        var (whereClause, parameters) = BuildFilter(userId, from, to, clientId, projectId);
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ExportRow>(
            "SELECT te.work_date, c.name AS client_name, p.name AS project_name, te.hours, te.is_billable, p.hourly_rate, " +
            "CASE WHEN te.is_billable AND p.hourly_rate IS NOT NULL THEN round(te.hours * p.hourly_rate, 2) END AS amount, " +
            "te.description " +
            TimeEntryRepository.From + whereClause +
            "ORDER BY te.work_date, lower(c.name), lower(p.name), te.created_at, te.id",
            parameters, cancellationToken: cancellationToken);
        return rows.ToList();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Models/ExportRow.cs
    /// <summary>The project's hourly rate, or null.</summary>
    public decimal? HourlyRate { get; set; }

    /// <summary>Hours times rate for billable hours with a rate; otherwise null.</summary>
    public decimal? Amount { get; set; }
```

**Watch for.**
- The mapper turns `null` into SQL NULL itself; a hand-made
  `PgSqlParameter` with a null `Value` throws instead (use `DBNull.Value`)
  (AGENT-README, COMMON PITFALLS).
- Cast with the parameter's own type in BOTH places it appears
  (`@clientId::uuid IS NULL OR p.client_id = @clientId::uuid`).
- The tests pin the conventions: missing optional text is stored as `""`,
  a missing rate as NULL (see "Assert what the database stored: empty text,
  NULLs and UTC times" in BLUEPRINTS-Testing-DatabaseContainers.md).

### Store instants as UTC and days as dates

**Also seen in.** `SessionRepository.ToUtc`, `DemoDataSeeder.AtUtc`

**When you want this.** Any time value: when something happened (an
instant) and which day work was done (a calendar date).

**The shape.** Instants are `timestamptz` columns and `DateTime` values with
`Kind` Utc - `DateTime.UtcNow`, or a value converted with a small `ToUtc`
helper when a caller hands one in. Days are `date` columns and `DateOnly`
values, with no time and no zone. "Today" is a parameter computed by the
caller, so the same query answers for any day and tests pick the date.
Where PostgreSQL needs to know a parameter is a date (inside
`generate_series`), the SQL casts it (`@today::date`).

**Code.**

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
CREATE TABLE time_entries (
    id           uuid          PRIMARY KEY,
    user_id      uuid          NOT NULL,
    project_id   uuid          NOT NULL,
    work_date    date          NOT NULL,
    hours        numeric(5,2)  NOT NULL,
    description  varchar(500)  NOT NULL DEFAULT '',
    is_billable  boolean       NOT NULL,
    created_at   timestamptz   NOT NULL DEFAULT now(),
    updated_at   timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT ck_time_entries_hours CHECK (hours > 0 AND hours <= 24),
    CONSTRAINT fk_time_entries_project FOREIGN KEY (project_id, user_id) REFERENCES projects (id, user_id)
);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/SessionRepository.cs
    private static DateTime ToUtc(DateTime value)
        => value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/DashboardRepository.cs
        var daily = await connection.QueryAsync<DailyHours>(
            "SELECT d.day::date AS date, " +
            "coalesce(sum(te.hours), 0) AS hours, " +
            "coalesce(sum(te.hours) FILTER (WHERE te.is_billable), 0) AS billable_hours " +
            "FROM generate_series(@dailyStart::date, @today::date, interval '1 day') AS d(day) " +
            "LEFT JOIN time_entries te ON te.user_id = @userId AND te.work_date = d.day::date " +
            "GROUP BY d.day ORDER BY d.day",
            new { userId, dailyStart, today }, cancellationToken: cancellationToken);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
    private static DateTime AtUtc(DateOnly day, int hour)
        => day.ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Utc);

    private static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;
```

**Watch for.**
- A `DateTime` with Kind Local or Unspecified is written as `timestamp
  WITHOUT time zone`; into a `timestamptz` column the SERVER then converts it
  with the session time zone and the instant shifts (AGENT-README, COMMON
  PITFALLS). That is why `ToUtc` exists and every write uses UTC.
- Read back, `timestamptz` arrives with Kind Utc; a repository test asserts
  `user.CreatedAt.Kind` is `DateTimeKind.Utc`.
- Group and format dates in SQL when the answer is text keys
  (`to_char(date_trunc('week', te.work_date), 'YYYY-MM-DD')`); turn a key
  into a display label in .NET with the invariant culture
  (`ReportRepository.MonthLabel`).
- `date_trunc('week', ...)` starts weeks on Monday, matching Core's
  `ReportPeriods.StartOfWeek`.

### Store binary values as bytea and look them up by value

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Auth/RefreshTokens.cs`
(makes the hashes)

**When you want this.** Hashes, keys, small blobs: values that are bytes, not
text, and that you search by.

**The shape.** A `bytea` column and a `byte[]` property; the mapper binds a
`byte[]` parameter as `bytea` and reads the column back into `byte[]`. A
unique index on the column makes the lookup by value fast and unique; a
PARTIAL index (`WHERE ... IS NOT NULL`) indexes an optional column only
where it has a value.

**Code.**

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
-- One row per sign-in. Only SHA-256 hashes of refresh tokens are stored, never the tokens.
CREATE TABLE sessions (
    id                           uuid        PRIMARY KEY,
    user_id                      uuid        NOT NULL REFERENCES users (id),
    refresh_token_hash           bytea       NOT NULL,
    previous_refresh_token_hash  bytea,
    created_at                   timestamptz NOT NULL DEFAULT now(),
    last_refreshed_at            timestamptz,
    expires_at                   timestamptz NOT NULL,
    revoked_at                   timestamptz
);

CREATE UNIQUE INDEX ux_sessions_refresh_token_hash ON sessions (refresh_token_hash);
CREATE INDEX ix_sessions_previous_refresh_token_hash ON sessions (previous_refresh_token_hash)
    WHERE previous_refresh_token_hash IS NOT NULL;
CREATE INDEX ix_sessions_user_id ON sessions (user_id);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Models/Session.cs
    /// <summary>SHA-256 hash of the current refresh token.</summary>
    public byte[] RefreshTokenHash { get; set; }

    /// <summary>SHA-256 hash of the refresh token the current one replaced, if any.</summary>
    public byte[] PreviousRefreshTokenHash { get; set; }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/SessionRepository.cs
    /// <inheritdoc />
    public async Task<Session> CreateAsync(Guid userId, byte[] refreshTokenHash, DateTime expiresAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refreshTokenHash);
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<Session>(
            "INSERT INTO sessions (id, user_id, refresh_token_hash, created_at, expires_at) " +
            "VALUES (@id, @userId, @refreshTokenHash, @createdAt, @expiresAt) RETURNING " + Columns,
            new
            {
                id = Guid.CreateVersion7(),
                userId,
                refreshTokenHash,
                createdAt = DateTime.UtcNow,
                expiresAt = ToUtc(expiresAt),
            },
            cancellationToken: cancellationToken);
    }
```

**Watch for.**
- `byte[]` is a sequence, but the mapper does NOT expand it into an IN-list
  (strings and byte arrays are excluded; AGENT-README, PGSQLMAPPER).
- Compare byte arrays in tests by content (`Should().Equal(hash)`), not by
  reference.
- The repository takes the hash; hashing the token is the caller's job, so
  the data library never sees a token.

### Make names unique and searchable ignoring case

**Also seen in.** `ClientRepository` (client names per user), `ProjectRepository`
(project names per client)

**When you want this.** Usernames, emails and names that people type: "Ada"
and "ada" must be the same name, both for uniqueness and for lookup.

**The shape.** A unique EXPRESSION index on `lower(column)` (with the owner's
id in front when the name is unique per owner). Lookups compare
`lower(column) = lower(@value)`, which the index serves. "Is this name
taken by anyone else?" takes the current user's id to leave out, as an
optional uuid parameter. Lists order by `lower(name)` and then the id, so the
order is stable.

**Code.**

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
CREATE UNIQUE INDEX ux_users_email ON users (lower(email));
CREATE UNIQUE INDEX ux_users_username ON users (lower(username));
```

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
CREATE UNIQUE INDEX ux_clients_user_name ON clients (user_id, lower(name));
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/UserRepository.cs
    /// <inheritdoc />
    public async Task<User> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<User>(
            "SELECT " + Columns + " FROM users WHERE lower(username) = lower(@username)",
            new { username }, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> UsernameExistsAsync(string username, Guid? exceptUserId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM users WHERE lower(username) = lower(@username) " +
            "AND (@exceptUserId::uuid IS NULL OR id <> @exceptUserId::uuid))",
            new { username, exceptUserId }, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> EmailExistsAsync(string email, Guid? exceptUserId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM users WHERE lower(email) = lower(@email) " +
            "AND (@exceptUserId::uuid IS NULL OR id <> @exceptUserId::uuid))",
            new { email, exceptUserId }, cancellationToken: cancellationToken);
    }
```

**Watch for.**
- The stored value keeps the case the user typed; only comparisons ignore
  it.
- The EXISTS checks are for friendly validation messages; the unique index
  is what actually prevents duplicates under concurrency, and its violation
  is translated by index name (see "Turn constraint violations into errors
  the API can answer with").
- Tests check both directions: a name taken in another case is refused, the
  same name for another user is allowed.

## Errors

### Catch a server error by its SQLSTATE and constraint name

**Also seen in.** `samples/WorkSite/backend/libs/WorkSite.DataAccess/Errors/UniqueViolations.cs`
(the translation table: see "Turn constraint violations into errors the API
can answer with")

**When you want this.** Reacting to one specific database error - a
duplicate, a missing reference, an object that already exists - and letting
every other error through.

**The shape.** Errors the server reports arrive as `PostgresException`, with
`SqlState` (compare with the `PostgresErrorCodes` constants such as
`UniqueViolation` and `ForeignKeyViolation`) and `ConstraintName` (the index
or constraint, by the name the schema gave it). An exception filter (`catch
(PostgresException e) when (...)`) catches only the cases the code can
answer; anything else keeps propagating with its stack intact.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/TimeEntryRepository.cs
    private static bool IsProjectReferenceViolation(PostgresException exception)
        => exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
           && exception.ConstraintName == "fk_time_entries_project";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
        try
        {
            await connection.ExecuteAsync("CREATE DATABASE " + QuoteIdentifier(database), cancellationToken: cancellationToken);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.DuplicateDatabase
                                          || (e.SqlState == PostgresErrorCodes.UniqueViolation
                                              && e.ConstraintName == "pg_database_datname_index"))
        {
            //Another instance created it between the check and the CREATE. PostgreSQL reports a
            //simultaneous CREATE as a unique violation on the catalog rather than as 42P04.
            return false;
        }

        _logger.LogInformation("Created database {Database}.", database);
        return true;
```

**Watch for.**
- Name every constraint and unique index in the schema script
  (`fk_time_entries_project`, `ux_users_email`): the default names
  PostgreSQL makes up are not something to match in code.
- The comment in the migrator says why both codes are caught: two simultaneous
  `CREATE DATABASE` statements do not both fail with `DuplicateDatabase`;
  the loser gets a unique violation on the catalog index
  `pg_database_datname_index`, so both are caught.
- `PostgresException.Detail` is empty unless the connection string sets
  `Include Error Detail=true` (it can contain row data); the sample never
  sets it and needs only `SqlState` and `ConstraintName`.

### Turn constraint violations into errors the API can answer with

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Controllers/ProjectsController.cs`
(answers these with the platform's problem bodies)

**When you want this.** Let the database decide uniqueness and references
(it is the only place that can, under concurrency) but give the API a typed
error naming the field, so it can answer with a validation problem for that
field instead of a 500.

**The shape.** `UniqueViolations.Translate` maps a unique violation on a
known index to `DuplicateValueException(field)`; a foreign-key violation on a
known constraint becomes `ReferenceNotFoundException(field)`. Field names are
camelCase, as they are on the wire. The repository catches only the
violations it can translate (`catch ... when (Translate(e) != null)`), so
anything else stays an error. Deletes that would orphan rows return a
`DeleteOutcome` instead of throwing.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Errors/UniqueViolations.cs
internal static class UniqueViolations
{
    private static readonly Dictionary<string, string> FieldsByIndex = new(StringComparer.Ordinal)
    {
        ["ux_users_email"] = "email",
        ["ux_users_username"] = "username",
        ["ux_clients_user_name"] = "name",
        ["ux_projects_client_name"] = "name",
    };

    /// <summary>
    /// Returns a <see cref="DuplicateValueException"/> for a unique violation on one of the known
    /// indexes, or null for any other error.
    /// </summary>
    /// <param name="exception">The server error.</param>
    /// <returns>The translated exception, or null.</returns>
    public static DuplicateValueException Translate(PostgresException exception)
    {
        if (exception.SqlState != PostgresErrorCodes.UniqueViolation || exception.ConstraintName == null)
        {
            return null;
        }

        return FieldsByIndex.TryGetValue(exception.ConstraintName, out var field)
            ? new DuplicateValueException(field, exception)
            : null;
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ProjectRepository.cs
    private static Exception Translate(PostgresException exception)
    {
        var duplicate = UniqueViolations.Translate(exception);
        if (duplicate != null)
        {
            return duplicate;
        }

        if (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == "fk_projects_client")
        {
            return new ReferenceNotFoundException("clientId", exception);
        }

        return null;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/ClientRepository.cs
    public async Task<DeleteOutcome> DeleteAsync(Guid userId, Guid clientId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        int rows;
        try
        {
            rows = await connection.ExecuteAsync(
                "DELETE FROM clients c WHERE c.id = @clientId AND c.user_id = @userId " +
                "AND NOT EXISTS (SELECT 1 FROM projects p WHERE p.client_id = c.id)",
                new { userId, clientId }, cancellationToken: cancellationToken);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return DeleteOutcome.InUse;
        }

        if (rows == 1)
        {
            return DeleteOutcome.Deleted;
        }

        var exists = await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM clients WHERE id = @clientId AND user_id = @userId)",
            new { userId, clientId }, cancellationToken: cancellationToken);
        return exists ? DeleteOutcome.InUse : DeleteOutcome.NotFound;
    }
```

**Watch for.**
- Because of the composite foreign key, pointing a project at ANOTHER user's
  client is a foreign-key violation, reported as "clientId does not refer to
  one of the user's records" - the same as a client that does not exist.
- The delete guards with `NOT EXISTS` and also catches the foreign-key
  violation, for a child inserted between the check and the delete.

## Schema, migrations and seeding

### Version the database schema with embedded SQL scripts applied at start-up

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Startup/DatabaseInitializer.cs`
(calls `MigrateAsync` before requests are served)

**When you want this.** The backend owns its database. Each change to the
schema is a numbered SQL file; every start brings the database up to the
newest one, so a fresh container, a test database and a long-lived server
all end in the same state - without a migration tool.

**The shape.** `Migrations/NNNN_name.sql` files are embedded resources with a
fixed logical name. `MigrationScript.LoadEmbedded` reads them in version
order. `DatabaseMigrator.MigrateAsync` creates the application database if it
does not exist (through the server's maintenance database), takes an
advisory lock, creates a `schema_version` table, and applies each newer
script in its own transaction, recording version, name and time. A failing
script is rolled back and reported with `MigrationFailedException`.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/WorkSite.DataAccess.csproj -->
  <ItemGroup>
    <EmbeddedResource Include="Migrations\*.sql" LogicalName="WorkSite.DataAccess.Migrations.%(Filename)%(Extension)" />
  </ItemGroup>
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/MigrationScript.cs
    public static IReadOnlyList<MigrationScript> LoadEmbedded()
    {
        var assembly = typeof(MigrationScript).Assembly;
        var scripts = new List<MigrationScript>();
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                || !resourceName.EndsWith(".sql", StringComparison.Ordinal))
            {
                continue;
            }

            var fileName = resourceName.Substring(ResourcePrefix.Length);
            scripts.Add(new MigrationScript(ParseVersion(fileName), ParseName(fileName), ReadResource(assembly, resourceName)));
        }

        return scripts.OrderBy(s => s.Version).ToList();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    public async Task<MigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
    {
        var created = await EnsureDatabaseExistsAsync(cancellationToken);

        await using var connection = new PgSqlConnection(WithoutPooling(_connectionString));
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync("SELECT pg_advisory_lock(@key)", new { key = AdvisoryLockKey },
            cancellationToken: cancellationToken);
        try
        {
            await connection.ExecuteAsync(
                "CREATE TABLE IF NOT EXISTS schema_version (" +
                "version integer PRIMARY KEY, " +
                "name text NOT NULL, " +
                "applied_at timestamptz NOT NULL DEFAULT now())",
                cancellationToken: cancellationToken);

            var previous = await ReadVersionAsync(connection, cancellationToken);
            var applied = new List<MigrationScript>();
            foreach (var script in _scripts.Where(s => s.Version > previous))
            {
                await ApplyAsync(connection, script, cancellationToken);
                applied.Add(script);
            }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await using (var command = new PgSqlCommand(script.Sql, connection, transaction))
            {
                command.CommandTimeout = 0;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await connection.ExecuteAsync(
                "INSERT INTO schema_version (version, name, applied_at) VALUES (@version, @name, @appliedAt)",
                new { version = script.Version, name = script.Name, appliedAt = DateTime.UtcNow },
                transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _logger.LogError(e, "Schema script {Version:0000}_{Name} failed and was rolled back.", script.Version, script.Name);
            throw new MigrationFailedException(script.Version, script.Name, e);
        }
```

**Watch for.**
- Scripts only ever ADD to the schema; never edit one that has been applied.
- The migrator uses an unpooled connection for its lock, so the advisory
  lock really ends with the connection.
- The application database name comes from the connection string; Compose
  creates only `postgres`, and the migrator creates `worksite` on first
  start. Two instances racing to `CREATE DATABASE` are handled: PostgreSQL
  reports the loser as a unique violation on `pg_database_datname_index`
  rather than as duplicate-database, and both are caught.
- A second constructor takes the scripts as a list, so tests can apply
  scripts of their own (see "Test schema migrations against a throw-away
  database" in BLUEPRINTS-Testing-DatabaseContainers.md, and "Add the next schema
  script").
- `SchemaVersionReader` reads the applied version for the health probe,
  returning 0 when no table exists yet.

### Create the application database from the maintenance database

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Infrastructure/PostgresServer.cs`
(each test class names a new database and lets the migrator create it)

**When you want this.** The database server exists (a fresh container, a
test server, a managed service) but the application's database does not.
The application should create it on first start, so no deployment step has
to.

**The shape.** Read the database name from the application's connection
string, connect to the SAME server's maintenance database (`postgres`) with
pooling off, check `pg_database`, and run `CREATE DATABASE` with the name
quoted as an identifier. A database name cannot be a bound parameter, so the
name is quoted by a small helper that doubles embedded double quotes. The
result says whether it was created, for the log.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    private async Task<bool> EnsureDatabaseExistsAsync(CancellationToken cancellationToken)
    {
        var builder = new PgSqlConnectionStringBuilder(_connectionString);
        var database = builder.Database;
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("The WorkSite connection string must name a database (Database=...).");
        }

        builder.Database = _maintenanceDatabase;
        builder.Pooling = false;
        await using var connection = new PgSqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        var exists = await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @database)",
            new { database }, cancellationToken: cancellationToken);
        if (exists)
        {
            return false;
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    /// <summary>Quotes a PostgreSQL identifier, doubling any embedded double quotes.</summary>
    /// <param name="identifier">The identifier.</param>
    /// <returns>The quoted identifier.</returns>
    internal static string QuoteIdentifier(string identifier)
        => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
```

**Watch for.**
- The connecting user needs the right to create databases on the server.
  In the Compose deployment it is the image's own superuser
  (`POSTGRES_USER: worksite`); in the tests it is `postgres`.
- This step runs on its own unpooled connection to the maintenance
  database, before the migration takes its lock and opens any transaction
  on the application database.
- The connection string must name a database; an empty `Database=` is
  refused with a clear message rather than migrating the maintenance
  database.
- The tests rely on this: each test class asks for a new database NAME and
  lets the migrator (or the backend's own start-up) create it.

### Run a whole SQL script as one command with no time limit

**When you want this.** Executing a file of several statements (a schema
script) where the statements and their number are not known in advance.

**The shape.** A `PgSqlCommand` with the script as its text, on the open
connection and inside the transaction, `CommandTimeout = 0` (no limit:
creating an index on a big table may take long), executed with
`ExecuteNonQueryAsync`. Named-parameter mode (the default) lets one command
hold several `;`-separated statements.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await using (var command = new PgSqlCommand(script.Sql, connection, transaction))
            {
                command.CommandTimeout = 0;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
```

**Watch for.**
- The default command timeout is 30 seconds (AGENT-README, CONNECTION
  STRINGS); a migration should not die at 30 seconds.
- A positional-parameter command (`$1`) may hold only ONE statement; a
  script with no parameters at all is fine as named-mode text.
- The test of a broken script ("CREATE TABLE half_done ...; SELECT 1 / 0;")
  proves the table created before the failure is gone: the whole script ran
  in the one transaction.

### Let several instances start at once with PostgreSQL advisory locks

**When you want this.** Start-up work that must happen exactly once even when
two instances of the backend start together: applying schema scripts,
seeding demo data.

**The shape.** Each job has its own 64-bit key (here the ASCII of "WorkSite"
and "WorkDemo"). The migrator holds a session-level lock
(`pg_advisory_lock` / `pg_advisory_unlock` in `finally`); the seeder takes a
transaction-level lock (`pg_advisory_xact_lock`), released by the commit or
rollback, then checks whether its work is already done.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
    /// <summary>The advisory lock key every WorkSite migrator takes ("WorkSite" in ASCII).</summary>
    public const long AdvisoryLockKey = 0x576F726B53697465;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        //Two instances starting together must not both seed.
        await connection.ExecuteAsync("SELECT pg_advisory_xact_lock(@key)", new { key = SeedLockKey }, transaction,
            cancellationToken);

        var existing = await connection.ExecuteScalarAsync<Guid?>(
            "SELECT id FROM users WHERE lower(username) = lower(@username)",
            new { username = request.Username }, transaction, cancellationToken);
        if (existing.HasValue)
        {
            return new DemoSeedResult { Created = false, UserId = existing.Value };
        }
```

**Watch for.**
- Release a session-level lock with `CancellationToken.None`, as the
  migrator's `finally` does, so a cancelled start-up does not leave it held.
- The migrator's test starts four migrators together and checks that each
  script was applied once (see "Test schema migrations against a throw-away
  database" in BLUEPRINTS-Testing-DatabaseContainers.md). The seeder's lock has no concurrency test of its own; its
  tests check that a second run creates nothing.

### Add the next schema script

**When you want this.** The schema changes: a new column, table or index for
a feature.

**The shape.** Add `Migrations/0002_<name>.sql` to the data library. The
project file embeds every `Migrations\*.sql` under a fixed logical name, so
nothing else is registered; `LoadEmbedded` finds it by prefix, reads the
version from the digits before the first `_` and the name from the rest,
and the migrator applies it on the next start of every instance, once,
recording `(version, name, applied_at)` in `schema_version`.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/WorkSite.DataAccess.csproj -->
  <ItemGroup>
    <EmbeddedResource Include="Migrations\*.sql" LogicalName="WorkSite.DataAccess.Migrations.%(Filename)%(Extension)" />
  </ItemGroup>
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/MigrationScript.cs
    /// <summary>
    /// Reads every embedded <c>Migrations/NNNN_name.sql</c> script of this assembly, ordered by version.
    /// </summary>
    /// <returns>The built-in scripts, oldest first.</returns>
    public static IReadOnlyList<MigrationScript> LoadEmbedded()
    {
        var assembly = typeof(MigrationScript).Assembly;
        var scripts = new List<MigrationScript>();
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                || !resourceName.EndsWith(".sql", StringComparison.Ordinal))
            {
                continue;
            }

            var fileName = resourceName.Substring(ResourcePrefix.Length);
            scripts.Add(new MigrationScript(ParseVersion(fileName), ParseName(fileName), ReadResource(assembly, resourceName)));
        }

        return scripts.OrderBy(s => s.Version).ToList();
    }

    /// <summary>Reads the version number from a file name such as <c>0001_initial.sql</c>.</summary>
    /// <param name="fileName">The script's file name.</param>
    /// <returns>The version number.</returns>
    internal static int ParseVersion(string fileName)
    {
        var underscore = fileName.IndexOf('_');
        if (underscore <= 0
            || !int.TryParse(fileName.AsSpan(0, underscore), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            throw new InvalidOperationException(
                $"The migration script '{fileName}' is not named NNNN_name.sql.");
        }

        return version;
    }

    /// <summary>Reads the name part from a file name such as <c>0001_initial.sql</c>.</summary>
    /// <param name="fileName">The script's file name.</param>
    /// <returns>The name, without the version and extension.</returns>
    internal static string ParseName(string fileName)
    {
        var underscore = fileName.IndexOf('_');
        var withoutVersion = fileName.Substring(underscore + 1);
        return withoutVersion.EndsWith(".sql", StringComparison.Ordinal)
            ? withoutVersion.Substring(0, withoutVersion.Length - 4)
            : withoutVersion;
    }
```

The migrator test shows what a second script looks like and how an upgrade
is checked:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Schema/DatabaseMigratorTests.cs
    private static readonly MigrationScript AddNickname = new(2, "add_nickname",
        "ALTER TABLE users ADD COLUMN nickname text NOT NULL DEFAULT '';");
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Schema/DatabaseMigratorTests.cs
    [Fact]
    public async Task MigrateAsync_upgrades_an_older_version_and_keeps_its_data()
    {
        //Arrange
        var connectionString = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("mig"));
        var initial = MigrationScript.LoadEmbedded().Where(s => s.Version == 1).ToList();
        await new DatabaseMigrator(connectionString, initial).MigrateAsync(TestContext.Current.CancellationToken);
        await ExecuteAsync(connectionString,
            "INSERT INTO users (id, first_name, last_name, email, username, password_hash) " +
            "VALUES (gen_random_uuid(), 'Ada', 'Lovelace', 'ada@example.com', 'ada', 'hash')");

        //Act
        var result = await new DatabaseMigrator(connectionString, [.. initial, AddNickname])
            .MigrateAsync(TestContext.Current.CancellationToken);

        //Assert
        result.PreviousVersion.Should().Be(1);
        result.CurrentVersion.Should().Be(2);
        result.AppliedScripts.Should().ContainSingle().Which.Name.Should().Be("add_nickname");
        (await ScalarAsync<string>(connectionString, "SELECT first_name FROM users WHERE username = 'ada'")).Should().Be("Ada");
        (await ScalarAsync<string>(connectionString, "SELECT nickname FROM users WHERE username = 'ada'")).Should().Be("");
    }
```

**Watch for.**
- Never edit `0001_initial.sql` once a database has recorded version 1: the
  migrator compares only version numbers, so the change would never run
  there.
- Write each script to succeed on the schema the previous version left
  (`ADD COLUMN ... NOT NULL DEFAULT ''` keeps existing rows valid); the
  whole script is one transaction, so a failure leaves no half-done change.
- Two scripts with the same version are refused when the migrator is
  constructed; a file not named `NNNN_name.sql` stops `LoadEmbedded` with a
  message naming the file.
- The migrator itself is in "Version the database schema with embedded SQL
  scripts applied at start-up".
- After adding a script, the health probe's `databaseVersion` rises; the
  API test that pins it (`databaseVersion` is 1) must move with it.
- The `LogicalName` must match `MigrationScript`'s resource prefix
  (`WorkSite.DataAccess.Migrations.`): rename the library and both change
  together.

### Migrate the database and seed demo data before serving requests

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/DemoAccountTests.cs`

**When you want this.** The schema must be current before the first request,
and an optional demo account should exist on a fresh database without ever
overwriting an account a real user created under the same name.

**The shape.** A static initializer, awaited from Program.cs between `Build()`
and the pipeline, runs the data library's migrator and logs what it did. When
the demo account is enabled it hashes the configured password with the same
`IPasswordHasher<User>` the sign-in uses and asks the seeder to create the
account and its data once. The outcome - seeded now, already there, or the
name belongs to an ordinary account - goes into a singleton the API reads
later.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/DatabaseInitializer.cs
/// <summary>Runs at startup, before requests are served: migrates the database, then seeds the demo account.</summary>
public static class DatabaseInitializer
{
    /// <summary>Migrates the database and, when enabled, seeds the demo account.</summary>
    /// <param name="services">The application services.</param>
    /// <param name="cancellationToken">Cancels startup.</param>
    /// <returns>A task that completes when the database is ready.</returns>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var settings = services.GetRequiredService<WorkSiteSettings>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("WorkSite.Startup");

        var migrator = new DatabaseMigrator(settings.ConnectionString,
            services.GetRequiredService<ILoggerFactory>().CreateLogger<DatabaseMigrator>());
        var migration = await migrator.MigrateAsync(cancellationToken);
        if (migration.DatabaseCreated)
        {
            logger.LogInformation("Created database {Database}.", migrator.DatabaseName);
        }

        logger.LogInformation(
            migration.AppliedScripts.Count == 0
                ? "Database schema already current at version {Version} ({Applied} scripts applied)."
                : "Database schema now at version {Version} ({Applied} scripts applied).",
            migration.CurrentVersion, migration.AppliedScripts.Count);

        var demo = services.GetRequiredService<DemoAccountState>();
        if (!settings.Demo.Enabled)
        {
            logger.LogInformation("The demo account is disabled.");
            return;
        }

        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        var seeder = new DemoDataSeeder(services.GetRequiredService<PgSqlDataSource>());
        var seed = await seeder.SeedAsync(new DemoSeedRequest
        {
            Username = settings.Demo.Username,
            PasswordHash = hasher.HashPassword(null, settings.Demo.Password),
            Today = DateOnly.FromDateTime(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime),
        }, cancellationToken);

        if (seed.Created)
        {
            logger.LogInformation(
                "Seeded the demo account {Username}: {Clients} clients, {Projects} projects, {Entries} time entries.",
                settings.Demo.Username, seed.ClientCount, seed.ProjectCount, seed.EntryCount);
            demo.Enabled = true;
        }
        else
        {
            var existing = await services.GetRequiredService<IUserRepository>()
                .FindByUsernameAsync(settings.Demo.Username, cancellationToken);
            demo.Enabled = existing is { IsDemo: true };
            if (demo.Enabled)
            {
                logger.LogInformation("The demo account {Username} already exists; it was left unchanged.",
                    settings.Demo.Username);
            }
            else
            {
                logger.LogWarning(
                    "The username {Username} belongs to an ordinary account, so the demo account is not offered.",
                    settings.Demo.Username);
            }
        }

        demo.Username = settings.Demo.Username;
    }
}
```

**Watch for.**
- Demo data is created once, when the database is first set up; a restart
  leaves an existing demo account unchanged.
- If the configured demo username belongs to an ordinary account, the demo is
  not offered and a warning is logged; the account is never touched.
- The step takes the host's stopping token, so a stop during a slow migration
  cancels it.
- The seed's `Today` is read from the registered `TimeProvider`, the clock
  the controllers read too, so the seeded history and the dashboard's "today"
  agree, and a test that registers a fixed clock gets seeded data around its
  own date.

**See also.** "Version the database schema with embedded SQL scripts applied
at start-up" and "Seed deterministic demo data once" (the migrator and the
seeder this step calls); "Hand a start-up finding to the API through a
singleton" in BLUEPRINTS-BackendDataAndServices.md.

### Seed deterministic demo data once

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Startup/DatabaseInitializer.cs`
(runs it after the migration when `Demo:Enabled` is set)

**When you want this.** A demo account with realistic history, so the site
has something to show on first start - created only when it does not exist,
the same every time, and never touching anyone's real data.

**The shape.** The seeder takes the data source and a request (username,
password hash, and "today", the date the history ends on). In one
transaction, under an advisory lock, it returns early if the user exists;
otherwise it inserts the user, clients and projects from a static table, and
generates about four months of entries from a `Random` with a fixed seed.
The result counts what was created.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
/// <summary>
/// Creates the demo account: a user with a handful of clients, several projects each, and about
/// four months of time entries generated backwards from a given date.
/// </summary>
/// <remarks>
/// The history is deterministic: the same "today" always produces the same entries. Work happens
/// mostly on weekdays, with varied hours, notes and a mix of billable and non-billable time. The
/// seeder runs only when no user with the demo username exists, and never changes existing data.
/// </remarks>
public sealed class DemoDataSeeder
{
    /// <summary>How many days of history are generated, ending on the requested date.</summary>
    public const int HistoryDays = 120;

    /// <summary>The fixed seed of the random generator, so every run produces the same history.</summary>
    public const int RandomSeed = 20260412;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Seeding/DemoDataSeeder.cs
    /// <summary>A random number of quarter hours between the bounds, inclusive, as hours.</summary>
    private static decimal Quarters(Random random, int minQuarters, int maxQuarters)
        => random.Next(minQuarters, maxQuarters + 1) * 0.25m;

    private static DateTime AtUtc(DateOnly day, int hour)
        => day.ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Utc);

    private static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;
```

**Watch for.**
- Creation times are clamped with `Earlier(..., now)`, so no row is created
  "in the future" when "today" is later than the clock.
- The seeder takes a password HASH; the API hashes the configured demo
  password with ASP.NET Core Identity's hasher before calling it.
- The demo password comes from configuration (`Demo__Password`, from `.env`
  in Compose); it is never in the repository.
- The client names, notes and tasks are sample content; what to copy is the
  shape (static table, fixed seed, one transaction, early return).

### Report the schema version from the health probe

**When you want this.** A health check that proves the database answers -
not just that the process is up - and tells an operator which schema
version a deployment runs.

**The shape.** A small `SchemaVersionReader` over the data source runs one
statement that answers 0 when the `schema_version` table does not exist
yet and the highest version otherwise. The anonymous health action returns
200 with `{ status: "ok", databaseVersion }`, or logs the failure and
returns 503 with `status: "unavailable"`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/SchemaVersionReader.cs
/// <summary>Reads the applied schema version of the application database.</summary>
public sealed class SchemaVersionReader
{
    private readonly PgSqlDataSource _dataSource;

    /// <summary>Creates the reader.</summary>
    /// <param name="dataSource">The application database.</param>
    public SchemaVersionReader(PgSqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    /// <summary>The highest applied schema version; 0 when none has been applied.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The version.</returns>
    public async Task<int> GetCurrentVersionAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(
            "SELECT CASE WHEN to_regclass('schema_version') IS NULL THEN 0 " +
            "ELSE (SELECT coalesce(max(version), 0) FROM schema_version) END",
            cancellationToken: cancellationToken);
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/HealthController.cs
/// <summary>
/// Health check: whether the database answers, and its schema version. The build program's <c>run</c> waits on it before
/// it prints the site's address.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/health")]
[WireIgnore]
public sealed class HealthController : WorkSiteControllerBase
{
    private readonly SchemaVersionReader _schemaVersion;
    private readonly ILogger<HealthController> _logger;

    /// <summary>Creates the controller.</summary>
    /// <param name="schemaVersion">Reads the schema version.</param>
    /// <param name="logger">Where database failures are logged.</param>
    public HealthController(SchemaVersionReader schemaVersion, ILogger<HealthController> logger)
    {
        _schemaVersion = schemaVersion;
        _logger = logger;
    }

    /// <summary>Reports whether the database answers, and its schema version.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 <c>{ status: "ok", databaseVersion }</c>; 503 when the database does not answer.</returns>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        try
        {
            var version = await _schemaVersion.GetCurrentVersionAsync(cancellationToken);
            return Ok(new HealthResponse { Status = "ok", DatabaseVersion = version });
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogError(e, "The health check could not reach the database.");
            return StatusCode(503, new HealthResponse { Status = "unavailable", DatabaseVersion = 0 });
        }
    }
}
```

The API test that pins the answer:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/PublicEndpointsTests.cs
    [Fact]
    public async Task health_reports_ok_and_the_schema_version()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync("/api/health");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ApiClient.JsonAsync(response);
        body.GetProperty("status").GetString().Should().Be("ok");
        body.GetProperty("databaseVersion").GetInt32().Should().Be(1);
    }
```

**Watch for.**
- `OperationCanceledException` (the client went away) is not turned into a
  503.
- The reader is registered as a singleton beside the repositories
  (`services.AddSingleton<SchemaVersionReader>()`).
- The database error is logged, never returned: the 503 body says only
  "unavailable".

**See also.** "Wait for the deployed site with a probe that trusts exactly
one certificate" in BLUEPRINTS-DockerDeployment.md (a deployment script
that polls this action).
