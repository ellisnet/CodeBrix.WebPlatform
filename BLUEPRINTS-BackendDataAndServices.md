# CodeBrix.WebPlatform Blueprints: Backend data and services

These recipes cover the .NET libraries that sit behind a platform backend's
API, and the services in between. They start with how the backend is cut
into projects: a wire library that holds every class crossing to the
frontend and the small domain rules both sides of the wire must agree on, a
data library that holds all SQL and the classes only the server sees, and
the API project that references both. Then come the settings: one small
class per configuration section, each property naming the environment
variable that sets it, read lazily so a test host's values reach it, and
checked once at start-up with every problem listed in one message - and a
singleton that hands something decided at start-up to the actions that run
later.

The rest are smaller services the API leans on: local times worked out for
named time zones on a machine that may have no time-zone data, CSV a
spreadsheet cannot run as a formula, and a content library that keeps every
word a visitor reads in JSON files embedded in a class library, read strictly
so a misspelt field fails a test instead of losing a paragraph.

Reach for this file when you are laying out a new backend, adding a setting,
or deciding where a class or a rule belongs. The database itself has its own
file, BLUEPRINTS-PostgreSqlDataAccess.md, and the cache in front of it is in
BLUEPRINTS-RedisCaching.md. Blocks introduced by `// Pattern` show a
technique no application in this repository demonstrates; they are
illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Split the backend into a wire library, a data library and the API](#split-the-backend-into-a-wire-library-a-data-library-and-the-api)
- [Keep small shared domain rules in the wire library](#keep-small-shared-domain-rules-in-the-wire-library)
- [Give each configuration section a small class with defaults and the variable name in its docs](#give-each-configuration-section-a-small-class-with-defaults-and-the-variable-name-in-its-docs)
- [Read the settings after every configuration source is in](#read-the-settings-after-every-configuration-source-is-in)
- [Fail start-up with one message that lists every configuration problem](#fail-start-up-with-one-message-that-lists-every-configuration-problem)
- [Hand a start-up finding to the API through a singleton](#hand-a-start-up-finding-to-the-api-through-a-singleton)
- [Work out a city's local time, with a fallback when the machine has no time-zone data](#work-out-a-citys-local-time-with-a-fallback-when-the-machine-has-no-time-zone-data)
- [Write CSV that a spreadsheet cannot run as a formula](#write-csv-that-a-spreadsheet-cannot-run-as-a-formula)
- [Keep every visitor-visible word in JSON files embedded in a content library](#keep-every-visitor-visible-word-in-json-files-embedded-in-a-content-library)
- [Read the content files strictly and fail on the first bad one](#read-the-content-files-strictly-and-fail-on-the-first-bad-one)

## Related blueprints

- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - the data library: the data source, repositories, migrations and seeding
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - a cache in front of a repository, with its own settings beside these
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the contract attributes the wire library's classes carry, and the generated client
- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - the actions that serve the content library and the CSV download
- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - Program.cs, where the settings check and the start-up work run
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the security settings and the private downloads
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - tests of the content files and the generated downloads
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - background work beyond timers held in memory (a queue, a scheduled job), logging beyond start-up messages, and other backend topics no sample shows yet

---

## Laying out the backend libraries

### Split the backend into a wire library, a data library and the API

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api` (the API project that
references both)

**When you want this.** Any backend bigger than a demo. The generated Rust
client describes every class that crosses the wire, so those classes should
live where nothing server-only can leak into them; SQL and the classes only
the server sees (a user with its password hash, sessions, repository inputs)
belong somewhere the frontend's contract never reaches.

**The shape.** `backend/libs/<App>.Core` holds the model, request and
response classes, and the hubs' message classes and client interfaces; it
references only CodeBrix.WebPlatform.Core (for the contract attributes).
`backend/libs/<App>.DataAccess` holds all SQL, the versioned schema, demo
data and the server-only classes; it references Core and the PostgreSQL
client. The API project references both and is the only one with a web
framework.

**Code.**

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
THE RULE FOR WHERE A CLASS LIVES: anything that crosses the wire to the
frontend belongs in WorkSite.Core; anything only the server sees (the user
with its password hash, sessions, repository inputs and filters, all SQL)
stays in WorkSite.DataAccess or WorkSite.Api.
```

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/WorkSite.Core.csproj -->
<PropertyGroup>
  <TargetFramework>...</TargetFramework>
  <Nullable>disable</Nullable>
  <ImplicitUsings>disable</ImplicitUsings>
  <RootNamespace>WorkSite.Core</RootNamespace>
  <IsPackable>false</IsPackable>
</PropertyGroup>

<ItemGroup>
  <!-- The published package; the same version as the other CodeBrix.WebPlatform packages of WorkSite. -->
  <PackageReference Include="(the CodeBrix.WebPlatform.Core package)" Version="..." />
</ItemGroup>
```

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/WorkSite.DataAccess.csproj -->
<ItemGroup>
  <EmbeddedResource Include="Migrations\*.sql" LogicalName="WorkSite.DataAccess.Migrations.%(Filename)%(Extension)" />
</ItemGroup>

<ItemGroup>
  <ProjectReference Include="..\WorkSite.Core\WorkSite.Core.csproj" />
</ItemGroup>

<ItemGroup>
  <PackageReference Include="(the CodeBrix.PostgresClient package)" Version="..." />
</ItemGroup>
```

The server-only user class sits in DataAccess and carries what must never be
sent; the wire's `UserResponse` in Core is the same user "without anything
secret":

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Models/User.cs
    /// <summary>The ASP.NET Core Identity password hash; never the password.</summary>
    public string PasswordHash { get; set; } = string.Empty;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/UserResponse.cs
/// <summary>The contract's <c>User</c>: a user without anything secret.</summary>
[WireRequired]
public sealed class UserResponse
{
```

**Watch for.**
- Core needs no web framework: CodeBrix.WebPlatform.Core has no web
  framework dependency (AGENT-README.txt, THE PLATFORM RULES), so the
  contract library stays plain .NET.
- The project files are the source of truth for the exact packages they
  reference; the blocks above show only the shape.
- Each library has an `InternalsVisibleTo.cs` naming its own test project, so
  internal helpers (`MigrationScript.ParseVersion`,
  `ReportRepository.MonthLabel`, `DatabaseMigrator.QuoteIdentifier`) can be
  tested without being public.
- WorkSite targets .NET with nullable reference types and implicit usings
  off; the contract's nullability is said with `[WireRequired]` /
  `[WireOptional]`, not with `?` on reference types.

### Keep small shared domain rules in the wire library

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Validation/InputRules.cs`
(the API's validation calls `ClientColors.IsValid`)

**When you want this.** A rule that the API's validation, the SQL and the
tests must agree on - a fixed list of allowed values, calendar arithmetic -
should be written once, in plain .NET, where every backend project can call
it and a fast unit test can pin it.

**The shape.** Static classes in Core: `ClientColors` lists the allowed badge
colours (Tailwind colour names) and checks one; `ReportPeriods` does the
week and month arithmetic the dashboard and reports share. The schema
repeats the colour list as a CHECK constraint, so the database refuses what
the API would.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/ClientColors.cs
/// <summary>The badge colour families a client can have (Tailwind CSS colour names).</summary>
public static class ClientColors
{
    /// <summary>The colour used when none is chosen.</summary>
    public const string Default = "slate";

    /// <summary>Every allowed colour, in the order a picker shows them.</summary>
    public static IReadOnlyList<string> All { get; } =
        ["slate", "red", "orange", "amber", "green", "teal", "sky", "indigo", "violet", "pink"];

    /// <summary>Whether <paramref name="color"/> is one of <see cref="All"/> (exact, lower case).</summary>
    /// <param name="color">The colour to check.</param>
    /// <returns>True for an allowed colour.</returns>
    public static bool IsValid(string color)
        => color != null && All.Contains(color, StringComparer.Ordinal);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/ReportPeriods.cs
/// <summary>Calendar arithmetic shared by the dashboard and reports. Weeks start on Monday.</summary>
public static class ReportPeriods
{
    /// <summary>The Monday of the week containing <paramref name="date"/>.</summary>
    /// <param name="date">Any day.</param>
    /// <returns>That week's Monday.</returns>
    public static DateOnly StartOfWeek(DateOnly date)
        => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
```

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
    CONSTRAINT ck_clients_color CHECK (color IN
        ('slate', 'red', 'orange', 'amber', 'green', 'teal', 'sky', 'indigo', 'violet', 'pink')),
```

**Watch for.**
- The colour names are used as Tailwind class fragments by the frontend; the
  stylesheet only contains classes Tailwind finds written out in the
  sources, which is a frontend concern (see BLUEPRINTS-StylingAndTheming.md).
- `ReportPeriods` uses Monday-start weeks; PostgreSQL's `date_trunc('week',
  ...)` in the report SQL starts weeks on Monday too, so both agree.

## Settings checked once at start-up

### Give each configuration section a small class with defaults and the variable name in its docs

**Also seen in.** `samples/WorkSite/.env.example` and `samples/WorkSite/docker/compose.yaml`

**When you want this.** You want appsettings.json to hold only safe defaults,
secrets to arrive as environment variables, and a reader of the code to see,
on each property, which variable sets it and what its default is.

**The shape.** One class per section (`Jwt`, `Auth`, `Demo`, `RateLimiting`,
`Security`), each property with its default in the initializer and an XML
comment naming the `Section__Key` variable. The root settings class holds one
instance of each. appsettings.json repeats the non-secret defaults and never
holds a secret; the container sets the secrets.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/AuthSettings.cs
/// <summary>Sign-in lifetimes and password rules (configuration section <c>Auth</c>).</summary>
public sealed class AuthSettings
{
    /// <summary>How long an access token is valid (<c>Auth__AccessTokenMinutes</c>, default 15).</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>How long a refresh token is valid (<c>Auth__RefreshTokenDays</c>, default 14).</summary>
    public int RefreshTokenDays { get; set; } = 14;

    /// <summary>The shortest password accepted (<c>Auth__MinimumPasswordLength</c>, default 6).</summary>
    public int MinimumPasswordLength { get; set; } = 6;

    /// <summary>The longest password accepted.</summary>
    public int MaximumPasswordLength { get; set; } = 200;
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/DemoSettings.cs
/// <summary>The optional demo account (configuration section <c>Demo</c>).</summary>
public sealed class DemoSettings
{
    /// <summary>Whether the demo account is seeded at startup (<c>Demo__Enabled</c>, default false).</summary>
    public bool Enabled { get; set; }

    /// <summary>The demo account's username (<c>Demo__Username</c>, default demo).</summary>
    public string Username { get; set; } = "demo";

    /// <summary>The demo account's password (<c>Demo__Password</c>, required when enabled). Never sent to clients.</summary>
    public string Password { get; set; }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
/// <summary>
/// Every WorkSite setting, read from configuration (environment variables use a double
/// underscore as the section separator) and checked once at startup.
/// </summary>
public sealed class WorkSiteSettings
{
    /// <summary>The configuration key of the database connection string.</summary>
    public const string ConnectionStringName = "WorkSite";

    /// <summary>The PostgreSQL connection string (<c>ConnectionStrings__WorkSite</c>, required).</summary>
    public string ConnectionString { get; set; }

    /// <summary>Access token signing.</summary>
    public JwtSettings Jwt { get; set; } = new();

    /// <summary>Sign-in lifetimes and password rules.</summary>
    public AuthSettings Auth { get; set; } = new();

    /// <summary>The optional demo account.</summary>
    public DemoSettings Demo { get; set; } = new();

    /// <summary>Response security settings.</summary>
    public SecuritySettings Security { get; set; } = new();

    /// <summary>Limits on the sign-in, register and refresh routes.</summary>
    public RateLimitSettings RateLimiting { get; set; } = new();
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
  "AllowedHosts": "*",
  "Jwt": {
    "Issuer": "WorkSite"
  },
  "Auth": {
    "AccessTokenMinutes": 15,
    "RefreshTokenDays": 14,
    "MinimumPasswordLength": 6
  },
  "Demo": {
    "Enabled": false,
    "Username": "demo"
  },
  "RateLimiting": {
    "AuthPermitLimit": 10,
    "AuthWindowSeconds": 60
  },
  "Security": {
    "ContentSecurityPolicy": "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'"
  }
}
```

The secrets and per-deployment values come from the container's environment:

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_URLS: https://+:8443
      ASPNETCORE_Kestrel__Certificates__Default__Path: /https/worksite-dev.pfx
      ASPNETCORE_Kestrel__Certificates__Default__Password: ${WORKSITE_CERT_PASSWORD:?set WORKSITE_CERT_PASSWORD in .env}
      ConnectionStrings__WorkSite: Host=db;Port=5432;Database=worksite;Username=worksite;Password=${WORKSITE_DB_PASSWORD};SSL Mode=Disable
      Jwt__SigningKey: ${WORKSITE_JWT_SIGNING_KEY:?set WORKSITE_JWT_SIGNING_KEY in .env}
      Demo__Enabled: ${WORKSITE_DEMO_ENABLED:-false}
      Demo__Username: ${WORKSITE_DEMO_USERNAME:-demo}
      Demo__Password: ${WORKSITE_DEMO_PASSWORD:-}
```

**Watch for.**
- No password, key or connection string is in appsettings.json. The sample's
  rule is that secrets live in `samples/WorkSite/.env`, which git ignores.
- The `"PgSql": "Warning"` logging level quiets the PostgreSQL client's own
  log category, which the data source is given through
  `UseLoggerFactory` (see "Build one data source for the application and log
  through it" in BLUEPRINTS-PostgreSqlDataAccess.md).
- The demo password is a setting that is never sent to a client (its XML
  comment says so; the meta action sends only the username).

### Read the settings after every configuration source is in

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs`
(sets configuration values per test host)

**When you want this.** A test host (`WebApplicationFactory<Program>`) or a
hosting environment adds configuration sources after your services method has
run. Settings read eagerly inside the services method would miss them.

**The shape.** The settings are registered as a singleton built by a factory
delegate. Nothing reads `IConfiguration` until the first resolve, which
Program.cs triggers right after `Build()`; every other service that needs a
setting takes `WorkSiteSettings` in its constructor.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs
        //Read lazily, after every configuration source (including test hosts) has been added.
        services.AddSingleton(provider => WorkSiteSettings.Load(provider.GetRequiredService<IConfiguration>()));
```

The same rule reaches the rate limiter, which reads its numbers per request
from the container rather than capturing them while registering:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/RateLimitPolicies.cs
    private static RateLimitPartition<string> Partition(HttpContext context, string policy)
    {
        var settings = context.RequestServices.GetRequiredService<WorkSiteSettings>().RateLimiting;
        var address = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(policy + "|" + address, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = settings.AuthPermitLimit,
            Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }
```

**Watch for.** A `PlatformBackendOptions` value that comes from these settings
goes in through the options pattern (`Configure<WorkSiteSettings>`), which is
also resolved late. See "Set the Content-Security-Policy from the
application's own settings" in BLUEPRINTS-SecurityAndAuth.md.

### Fail start-up with one message that lists every configuration problem

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hosting/ConfigurationTests.cs`
(start-up fails clearly without a connection string or signing key, with a
short key, with a demo account that has no password)

**When you want this.** The backend cannot run without some values (a
connection string, a signing secret) and others must be in range. You want the
operator to see every problem at once, worded as what to set, before any
request is served - not one exception per restart and not a failure on the
first request that happens to need the value.

**The shape.** One settings class binds each configuration section into its
own small settings class, fills a default where a blank value is not allowed,
and asks `Validate()` for a list of sentences. A non-empty list becomes one
exception whose message joins them. Program.cs resolves the settings singleton
right after `Build()`, logs the message as critical and rethrows.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
    /// <summary>Reads and checks the settings.</summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="WorkSiteConfigurationException">A required value is missing or a value is invalid.</exception>
    public static WorkSiteSettings Load(IConfiguration configuration)
    {
        var settings = new WorkSiteSettings
        {
            ConnectionString = configuration.GetConnectionString(ConnectionStringName),
        };
        configuration.GetSection("Jwt").Bind(settings.Jwt);
        configuration.GetSection("Auth").Bind(settings.Auth);
        configuration.GetSection("Demo").Bind(settings.Demo);
        configuration.GetSection("Security").Bind(settings.Security);
        configuration.GetSection("RateLimiting").Bind(settings.RateLimiting);
        if (string.IsNullOrWhiteSpace(settings.Security.ContentSecurityPolicy))
        {
            settings.Security.ContentSecurityPolicy = SecuritySettings.DefaultContentSecurityPolicy;
        }

        var problems = settings.Validate();
        if (problems.Count > 0)
        {
            throw new WorkSiteConfigurationException(problems);
        }

        return settings;
    }
```

`Validate()` collects a sentence per problem, each naming the environment
variable to set:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
    /// <summary>Lists what is wrong with these settings.</summary>
    /// <returns>One sentence per problem; empty when the settings are usable.</returns>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            problems.Add("ConnectionStrings__WorkSite is required: the PostgreSQL connection string, " +
                         "for example Host=db;Database=worksite;Username=worksite;Password=...");
        }

        if (string.IsNullOrWhiteSpace(Jwt.SigningKey))
        {
            problems.Add("Jwt__SigningKey is required: a random secret of at least 32 bytes used to sign access tokens.");
        }
        else if (Encoding.UTF8.GetByteCount(Jwt.SigningKey) < 32)
        {
            problems.Add("Jwt__SigningKey must be at least 32 bytes long.");
        }

        if (string.IsNullOrWhiteSpace(Jwt.Issuer))
        {
            problems.Add("Jwt__Issuer must not be empty.");
        }
```

The rest of the method checks the lifetimes, the password length range, the
demo account (only when enabled) and the rate limits the same way, and returns
the list.

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteConfigurationException.cs
/// <summary>The configuration is missing or has invalid values; the application cannot start.</summary>
public sealed class WorkSiteConfigurationException : Exception
{
    /// <summary>Creates the exception from a list of problems.</summary>
    /// <param name="problems">One sentence per problem.</param>
    public WorkSiteConfigurationException(IReadOnlyList<string> problems)
        : base("WorkSite cannot start because of its configuration:" + Environment.NewLine
               + "  - " + string.Join(Environment.NewLine + "  - ", problems))
    {
        Problems = problems;
    }

    /// <summary>One sentence per problem.</summary>
    public IReadOnlyList<string> Problems { get; }
}
```

**Watch for.**
- The messages name the environment-variable form (`Jwt__SigningKey`), which
  is how a container is configured; the double underscore is the section
  separator.
- `Validate()` is public and returns the list, so it can be tested without
  starting a host.
- The signing key is checked by its UTF-8 byte count (at least 32 bytes), the
  size HMAC-SHA256 needs.

**See also.** "Keep Program.cs to one services call, a settings check and one
pipeline call" in BLUEPRINTS-AppStructureAndStartup.md; "Read the settings
after every configuration source is in".

### Hand a start-up finding to the API through a singleton

**When you want this.** Something decided once at start-up (here: whether the
demo account exists and its name) must be visible to an action that runs much
later, without the action redoing the work.

**The shape.** A plain mutable class registered as a singleton. The start-up
step writes it; a controller takes it in its constructor and reads it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/DemoAccountState.cs
namespace WorkSite.Api.Startup;

/// <summary>Whether the demo account exists and can be offered on the sign-in page.</summary>
public sealed class DemoAccountState
{
    /// <summary>True once the demo account has been seeded (now or on an earlier start).</summary>
    public bool Enabled { get; set; }

    /// <summary>The demo username.</summary>
    public string Username { get; set; } = string.Empty;
}
```

The registration is one line in `AddWorkSite`
(`services.AddSingleton<DemoAccountState>();`), and the reader is the meta
action:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/MetaController.cs
    private readonly DemoAccountState _demo;

    /// <summary>Creates the controller.</summary>
    /// <param name="demo">Whether the demo account was seeded.</param>
    public MetaController(DemoAccountState demo)
    {
        _demo = demo;
    }

    /// <summary>The application name, version and demo account; never the demo password.</summary>
    /// <returns>200 with the facts.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(MetaResponse), StatusCodes.Status200OK)]
    public IActionResult Get() => Ok(new MetaResponse
    {
        Name = "WorkSite",
        Version = Version,
        DemoAccount = new DemoAccountResponse
        {
            Enabled = _demo.Enabled,
            Username = _demo.Enabled ? _demo.Username : string.Empty,
        },
    });
```

**Watch for.** The singleton is written before `app.RunAsync()`, so no request
can see it half-written.

**See also.** "Answer anonymous facts about the application, its version
included" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md; "Migrate the
database and
seed demo data before serving requests" in BLUEPRINTS-PostgreSqlDataAccess.md
(the step that writes it).

## Small services behind the API

### Work out a city's local time, with a fallback when the machine has no time-zone data

**When you want this.** The server sends local times for named zones, and it
may run in a slim container without the time-zone database.

**The shape.** A static helper resolves each IANA zone id once (lazily). When
the zone cannot be found, it creates a custom zone at the city's standard
offset, so the clock still runs, without daylight saving. Each tick converts
one UTC instant for every city.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorldClock.cs
/// <summary>Works out the local time in the cities the public pages show.</summary>
public static class WorldClock
{
    private static readonly (string City, string ZoneId, int StandardOffsetMinutes)[] Cities =
    [
        ("Paris", "Europe/Paris", 60),
        ("New York", "America/New_York", -300),
        ("Los Angeles", "America/Los_Angeles", -480),
    ];

    private static readonly Lazy<IReadOnlyList<(string City, TimeZoneInfo Zone)>> Zones = new(() =>
        Cities.Select(c => (c.City, Find(c.ZoneId, c.StandardOffsetMinutes))).ToList());

    /// <summary>The local time in each city at an instant.</summary>
    /// <param name="utcNow">The instant.</param>
    /// <returns>The tick to send.</returns>
    public static ClockTick At(DateTimeOffset utcNow)
    {
        var cities = new List<CityTime>();
        foreach (var (city, zone) in Zones.Value)
        {
            var local = TimeZoneInfo.ConvertTime(utcNow, zone);
            cities.Add(new CityTime
            {
                City = city,
                TimeZone = zone.Id,
                Date = DateOnly.FromDateTime(local.DateTime),
                Time = local.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                UtcOffsetMinutes = (int)local.Offset.TotalMinutes,
                IsDaylightSaving = zone.IsDaylightSavingTime(local),
            });
        }

        return new ClockTick { UtcNow = utcNow.UtcDateTime, Cities = cities };
    }

    /// <summary>
    /// The system's time zone; on a machine without time-zone data, a fixed zone at the city's
    /// standard offset (so the clock still runs, without daylight saving).
    /// </summary>
    private static TimeZoneInfo Find(string zoneId, int standardOffsetMinutes)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.CreateCustomTimeZone(zoneId, TimeSpan.FromMinutes(standardOffsetMinutes), zoneId, zoneId);
        }
    }
}
```

**Watch for.** The server sends the time as text (`HH:mm:ss`, invariant
culture) and the date as a `DateOnly`, so the frontend shows them without any
time-zone work of its own.

### Write CSV that a spreadsheet cannot run as a formula

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs`
(the `[WireFile]` action that answers it)

**When you want this.** A user downloads their data as CSV and opens it in a
spreadsheet. Text the user typed must not be run as a formula, numbers must not
depend on the server's culture, and the file must follow RFC 4180.

**The shape.** A static class owns the column list, the download's file name
and the writer. Text fields that start with `=`, `+`, `-`, `@`, a tab or a
carriage return get an apostrophe in front; a field holding a comma, quote or
line break is quoted with its quotes doubled; numbers and dates use the
invariant culture; lines end with CRLF.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/CsvExport.cs
/// <summary>
/// Writes the time export as RFC 4180 CSV: a header row, CRLF line ends, fields quoted when they
/// hold a comma, quote or line break. Text that a spreadsheet would run as a formula (starting
/// with = + - @ or a tab) is prefixed with an apostrophe.
/// </summary>
public static class CsvExport
{
    /// <summary>The header row's columns.</summary>
    public static readonly string[] Columns = ["Date", "Client", "Project", "Hours", "Billable", "Rate", "Amount", "Description"];

    /// <summary>The download's file name.</summary>
    /// <param name="from">The first date of the export.</param>
    /// <param name="to">The last date of the export.</param>
    /// <returns>The file name.</returns>
    public static string FileName(DateOnly from, DateOnly to)
        => $"worksite-time-{from:yyyy-MM-dd}-to-{to:yyyy-MM-dd}.csv";

    /// <summary>Builds the CSV text.</summary>
    /// <param name="rows">The rows, in output order.</param>
    /// <returns>The CSV.</returns>
    public static string Build(IReadOnlyList<ExportRow> rows)
    {
        var builder = new StringBuilder();
        builder.Append(string.Join(",", Columns)).Append("\r\n");
        foreach (var row in rows)
        {
            builder.Append(row.WorkDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(Text(row.ClientName)).Append(',')
                .Append(Text(row.ProjectName)).Append(',')
                .Append(Number(row.Hours)).Append(',')
                .Append(row.IsBillable ? "Yes" : "No").Append(',')
                .Append(row.HourlyRate.HasValue ? Number(row.HourlyRate.Value) : string.Empty).Append(',')
                .Append(row.Amount.HasValue ? Number(row.Amount.Value) : string.Empty).Append(',')
                .Append(Text(row.Description)).Append("\r\n");
        }

        return builder.ToString();
    }

    /// <summary>A text field, made safe for spreadsheets and quoted when needed.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The field.</returns>
    internal static string Text(string value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
        {
            text = "'" + text;
        }

        return text.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : text;
    }

    private static string Number(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
```

**Watch for.** The file name carries the date range
(`worksite-time-<from>-to-<to>.csv`); the action puts it in
`Content-Disposition: attachment` and answers with `Cache-Control: no-store`,
because the file holds one user's records.

**See also.** "Export the signed-in user's data as a CSV download" in
BLUEPRINTS-BackendGeneratedDocuments.md; "Keep one user's generated
file out of every cache" and "Keep text that looks like a formula as text in
a workbook" in BLUEPRINTS-SecurityAndAuth.md.

## Site content kept as files in a content library

### Keep every visitor-visible word in JSON files embedded in a content library

**When you want this.** The pages of a site change their words far more often
than their layout. Keeping every word in data files means an editor changes a
file, the backend is rebuilt and restarted, and no page code changes. The
frontends still get typed models, because the content classes are contract
classes the generated client mirrors.

**The shape.** A plain class library beside the API project holds three
things: a `Content/` folder of JSON files, embedded in the assembly under their
path below `Content/`; a `Model/` folder of contract classes marked
`[WireRequired]`, with `[WireOptional]` on what may be absent; and one
`ContentLibrary` that reads every file once and answers lookups. The library
references only the Core package, for the contract attributes; the API
project references the library and answers with its classes.

**Code.**

```xml
<!-- Pattern -->
<ItemGroup>
  <!-- The contract attributes of the classes in Model/. The project file is the
       source of truth for the exact package and version. -->
  <PackageReference Include="CodeBrix.WebPlatform.Core" Version="$(WebPlatformPackageVersion)" />
</ItemGroup>

<ItemGroup>
  <!-- Every content file, embedded under its path below Content/ ("pages/welcome.json"). -->
  <EmbeddedResource Include="Content\**\*.json" LogicalName="Content/%(RecursiveDir)%(Filename)%(Extension)" />
  <None Include="CONTENT-FORMAT.txt" />
</ItemGroup>
```

The content classes are ordinary contract classes. Lists start empty, so a
list is always present on the wire; a string the editor may leave out is
`[WireOptional]` and arrives in Rust as an `Option`. An enum read by name
carries `JsonStringEnumConverter`.

```csharp
// Pattern
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using CodeBrix.WebPlatform.Core.Mapping;

namespace Example.Content.Model;

/// <summary>One page of the site.</summary>
[WireRequired]
public sealed class ContentPage
{
    /// <summary>The page's address without the leading slash ("" for Home; may hold a slash).</summary>
    public string Slug { get; set; }

    /// <summary>The page's title.</summary>
    public string Title { get; set; }

    /// <summary>The line above the heading.</summary>
    [WireOptional]
    public string Eyebrow { get; set; }

    /// <summary>The sections, in order.</summary>
    public List<ContentSection> Sections { get; set; } = new List<ContentSection>();

    /// <summary>The date of a dated entry.</summary>
    public DateOnly? Date { get; set; }
}

/// <summary>What a section is; each kind has its own layouts on the site.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SectionKind
{
    /// <summary>Paragraphs.</summary>
    Prose,

    /// <summary>A list of items.</summary>
    List,

    /// <summary>Label and value pairs.</summary>
    Facts,
}
```

The library is made once for the process, from the embedded files, and never
changes afterwards. Each top-level folder of `Content/` is one kind of file.

```csharp
// Pattern
public sealed class ContentLibrary
{
    private const string ResourcePrefix = "Content/";

    private static readonly Lazy<ContentLibrary> embedded = new Lazy<ContentLibrary>(LoadEmbedded);

    private readonly Dictionary<string, ContentPage> pagesBySlug = new Dictionary<string, ContentPage>(StringComparer.Ordinal);
    private readonly List<ContentPage> pages = new List<ContentPage>();

    private ContentLibrary(IReadOnlyList<ContentFile> files)
    {
        Files = files;
        foreach (ContentFile file in files)
        {
            switch (file.Folder)
            {
                case "":
                    if (file.Path != "site.json") throw new ContentException("Unknown content file " + file.Path + ".");
                    Site = Read<SiteContent>(file);
                    break;
                case "pages":
                case "articles":
                    ContentPage page = Read<ContentPage>(file);
                    page.Slug ??= "";
                    if (!pagesBySlug.TryAdd(page.Slug, page)) throw new ContentException(file.Path + ": the slug '" + page.Slug + "' is used twice.");
                    pages.Add(page);
                    break;
                default:
                    throw new ContentException("Unknown content folder in " + file.Path + ".");
            }
        }

        if (Site == null) throw new ContentException("site.json is missing.");
    }

    /// <summary>The embedded content, read on first use and kept.</summary>
    public static ContentLibrary Embedded => embedded.Value;

    /// <summary>Every file as it was read (for the content tests).</summary>
    public IReadOnlyList<ContentFile> Files { get; }

    /// <summary>The frame every page shares.</summary>
    public SiteContent Site { get; }

    /// <summary>Every page.</summary>
    public IReadOnlyList<ContentPage> Pages => pages;

    /// <summary>The content embedded in this assembly.</summary>
    public static ContentLibrary LoadEmbedded()
    {
        Assembly assembly = typeof(ContentLibrary).Assembly;
        List<ContentFile> files = new List<ContentFile>();
        foreach (string resource in assembly.GetManifestResourceNames().OrderBy(n => n, StringComparer.Ordinal))
        {
            if (!resource.StartsWith(ResourcePrefix, StringComparison.Ordinal)) continue;
            using Stream stream = assembly.GetManifestResourceStream(resource);
            using StreamReader reader = new StreamReader(stream);
            files.Add(new ContentFile(resource.Substring(ResourcePrefix.Length).Replace('\\', '/'), reader.ReadToEnd()));
        }

        return new ContentLibrary(files);
    }

    /// <summary>A page by its slug, with or without slashes at either end; null when there is none.</summary>
    public ContentPage FindPage(string slug)
    {
        string key = (slug ?? "").Trim().Trim('/');
        return pagesBySlug.TryGetValue(key, out ContentPage page) ? page : null;
    }
}
```

`ContentFile` is a small record of a path below `Content/` and its text, with
a `Folder` property that is the first segment of the path ("" for a file at
the top). `Read<T>` is the next recipe.

**Watch for.** The content is read once: an edit reaches visitors only after the
backend is rebuilt and restarted. Keep a README beside the files that documents
them as a format - each file, each field, which section kinds use which
fields, and the actions that serve them - because the editor works from it.

**See also.** "Read the content files strictly and fail on the first bad one";
"Serve the content through declared actions, with a slug as a query value" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md.

### Read the content files strictly and fail on the first bad one

**When you want this.** A content file is edited by hand. A misspelt field name
would otherwise be dropped in silence and the page would simply lose a
paragraph. Reading strictly turns every such slip into an error that names the
file, the first time the library is made - which the content tests do on every
run.

**The shape.** One shared `JsonSerializerOptions` refuses unknown members,
comments and trailing commas. Every read goes through one helper that turns a
`JsonException` (or an empty file) into the library's own exception, with the
file's path first in the message.

**Code.**

```csharp
// Pattern
/// <summary>How the content files are read: camelCase names, no unknown field, no comments.</summary>
public static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    AllowTrailingCommas = false,
};

private static T Read<T>(ContentFile file)
{
    try
    {
        T value = JsonSerializer.Deserialize<T>(file.Text, ReadOptions);
        if (value == null) throw new ContentException(file.Path + " holds nothing.");
        return value;
    }
    catch (JsonException e)
    {
        throw new ContentException(file.Path + " cannot be read: " + e.Message, e);
    }
}
```

```csharp
// Pattern
/// <summary>A content file that cannot be read, or content that is missing or inconsistent.</summary>
public sealed class ContentException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What is wrong, naming the file.</param>
    /// <param name="inner">The error that caused it, if any.</param>
    public ContentException(string message, Exception inner = null) : base(message, inner)
    {
    }
}
```

Beyond the shape of each file, the constructor refuses what no single file can
show: a file in an unknown folder, a slug used twice, a required file that is
missing (previous recipe).

**Watch for.** The library is made lazily, so a bad file in a running backend
surfaces on the first content request, not at start-up. The tests are what make
it fail early: any test that touches `ContentLibrary.Embedded` fails while one
file is wrong.
