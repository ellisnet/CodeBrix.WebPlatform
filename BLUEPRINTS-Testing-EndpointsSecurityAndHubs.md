# CodeBrix.WebPlatform Blueprints: Testing: endpoints, security and hubs

These recipes test a platform backend through its real pipeline. The first
section hosts it: a `WebApplicationFactory` with a content root of its own and
a small fake built frontend, or the backend started with Kestrel on a free
port; small factory subclasses for the Production environment, the demo
account, tight rate limits or no frontend at all; a client that keeps its own
cookie jar and sends the request marker the way the browser does; a few
helpers that create test data over HTTP; and a test clock the host puts in
place of the system clock, so the server's date is the same in every run.

The next sections take each kind of endpoint in turn - the platform's error
body asserted in one helper, creates, validation, malformed bodies, not-found
and conflict, lists with paging and totals, an action that depends on today's
date, and a CSV download - then how the backend serves the built frontend, and
the security rules: the empty 401 for every protected route, cookie
attributes, a sign-in failure that gives nothing away, session revocation and
refresh-token rotation, the request marker, rate limits and the security
headers. The hub section connects over the test server's own WebSocket
client, with no SignalR client package, to test invocations, pushes, streams,
the Origin and sign-in rules, and announcements that reach only their owner.
The last section hands time and randomness to the code under test.

Reach for this file when you add an action, a hub or a security rule to a
backend and want a test that goes through everything a browser's request goes
through. Most recipes come from the WorkSite sample's API tests.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Host the real backend in tests with its own content root and a fake built frontend](#host-the-real-backend-in-tests-with-its-own-content-root-and-a-fake-built-frontend)
- [Choose between the in-memory test server and a real Kestrel port](#choose-between-the-in-memory-test-server-and-a-real-kestrel-port)
- [Vary the backend's configuration per test class with small factory subclasses](#vary-the-backends-configuration-per-test-class-with-small-factory-subclasses)
- [Talk to the API in tests the way the browser does](#talk-to-the-api-in-tests-the-way-the-browser-does)
- [Create test data through the API with a small vocabulary of helpers](#create-test-data-through-the-api-with-a-small-vocabulary-of-helpers)
- [Fix the server's date in tests with a clock the test host supplies](#fix-the-servers-date-in-tests-with-a-clock-the-test-host-supplies)
- [Assert the platform's error body in one helper](#assert-the-platforms-error-body-in-one-helper)
- [Test a create action: 201, Location, contract shape and normalised input](#test-a-create-action-201-location-contract-shape-and-normalised-input)
- [Test validation: the field list of the standard error body](#test-validation-the-field-list-of-the-standard-error-body)
- [Test a malformed or wrong-type request body](#test-a-malformed-or-wrong-type-request-body)
- [Test not-found and conflict answers for every verb](#test-not-found-and-conflict-answers-for-every-verb)
- [Test a list action's order, filters, paging and totals](#test-a-list-actions-order-filters-paging-and-totals)
- [Test an action that depends on today's date by letting the caller pass the date](#test-an-action-that-depends-on-todays-date-by-letting-the-caller-pass-the-date)
- [Test a CSV download: content type, file name and exact lines](#test-a-csv-download-content-type-file-name-and-exact-lines)
- [Test how the backend serves the built frontend](#test-how-the-backend-serves-the-built-frontend)
- [Test that the API works before the frontend is built](#test-that-the-api-works-before-the-frontend-is-built)
- [Test that every protected route answers an empty 401 when signed out](#test-that-every-protected-route-answers-an-empty-401-when-signed-out)
- [Test sign-in cookies: path, flags and lifetime](#test-sign-in-cookies-path-flags-and-lifetime)
- [Test that a failed sign-in does not say which part was wrong](#test-that-a-failed-sign-in-does-not-say-which-part-was-wrong)
- [Test session revocation and refresh-token rotation with several clients](#test-session-revocation-and-refresh-token-rotation-with-several-clients)
- [Check that tokens and passwords never leave the server](#check-that-tokens-and-passwords-never-leave-the-server)
- [Test the request marker: missing, wrong, and that a refused request changed nothing](#test-the-request-marker-missing-wrong-and-that-a-refused-request-changed-nothing)
- [Test rate limits with a factory that lowers them](#test-rate-limits-with-a-factory-that-lowers-them)
- [Test the security headers on every kind of response](#test-the-security-headers-on-every-kind-of-response)
- [Test SignalR hubs over the test server's WebSocket without a client package](#test-signalr-hubs-over-the-test-servers-websocket-without-a-client-package)
- [Test the hubs' Origin and sign-in rules](#test-the-hubs-origin-and-sign-in-rules)
- [Test which hubs need a session at the negotiate request](#test-which-hubs-need-a-session-at-the-negotiate-request)
- [Test a hub method's refusal as the sentence the user will see](#test-a-hub-methods-refusal-as-the-sentence-the-user-will-see)
- [Test that a REST action is announced on a hub, and only to its owner](#test-that-a-rest-action-is-announced-on-a-hub-and-only-to-its-owner)
- [Send from the server side in a test through the hub context, and resend until heard](#send-from-the-server-side-in-a-test-through-the-hub-context-and-resend-until-heard)
- [Test a hub's bookkeeping classes without a connection](#test-a-hubs-bookkeeping-classes-without-a-connection)
- [Hand time and randomness to the code under test](#hand-time-and-randomness-to-the-code-under-test)
- [Build hub messages in public static methods tests can call](#build-hub-messages-in-public-static-methods-tests-can-call)

## Related blueprints

- [BLUEPRINTS-Testing-ProjectsAndAssertions.md](BLUEPRINTS-Testing-ProjectsAndAssertions.md) - the test projects, the assertions and the xUnit idioms these tests use
- [BLUEPRINTS-Testing-DatabaseContainers.md](BLUEPRINTS-Testing-DatabaseContainers.md) - the PostgreSQL container and the database each factory gets
- [BLUEPRINTS-Testing-ControllersHubsAndSeams.md](BLUEPRINTS-Testing-ControllersHubsAndSeams.md) - controllers and hubs unit-tested with mocks instead of a host
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the actions and the standard error body these tests pin
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - sessions, the request marker, rate limits and the headers under test
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - the hubs and their clients the hub tests exercise
- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - the pushed messages, groups, streams and background senders under test
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## Hosting the real backend in a test

### Host the real backend in tests with its own content root and a fake built frontend

**Also seen in.** the AGENT-README's note on a test host that serves a fake
built frontend (THE BUILT FRONTEND FOLDER AND wwwroot/)

**When you want this.** Integration tests of the whole pipeline - routing,
authentication, the platform's error bodies, security headers and the
serving of the built frontend - without building the Rust frontend first.

**The shape.** A `WebApplicationFactory<Program>` subclass that is also an
xUnit class fixture. On initialisation it creates a temporary content root,
copies the backend's `appsettings.json` into it, writes a tiny fake built
frontend into `frontend-built/` (an `index.html`, a `.wasm` file, a
stylesheet and the frontend manifest), gets a fresh database, and adds the
settings the backend needs. `ConfigureWebHost` sets the environment, the
content root and every setting, and puts the test clock in place of the
system clock.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <inheritdoc />
    public virtual async ValueTask InitializeAsync()
    {
        ContentRoot = Directory.CreateTempSubdirectory("worksite-contentroot-").FullName;
        // The backend's settings come from the content root, as in the project folder.
        File.Copy(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), Path.Combine(ContentRoot, "appsettings.json"));
        if (WithFrontendFiles)
        {
            Directory.CreateDirectory(BuiltFrontendDirectory);
            await File.WriteAllTextAsync(Path.Combine(BuiltFrontendDirectory, "index.html"),
                "<!doctype html><html><head><title>WorkSite</title></head><body><div id=\"main\"></div></body></html>",
                TestContext.Current.CancellationToken);
            await File.WriteAllBytesAsync(Path.Combine(BuiltFrontendDirectory, "app.wasm"), [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00],
                TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(BuiltFrontendDirectory, "styles.css"), "body { margin: 0; }",
                TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(BuiltFrontendDirectory, FrontendManifest.FileName), BuiltManifest,
                TestContext.Current.CancellationToken);
        }

        if (WithValidConfiguration)
        {
            ConnectionString = await PostgresServer.ForDatabaseAsync(PostgresServer.NewDatabaseName("api"));
            _settings.TryAdd("ConnectionStrings:WorkSite", ConnectionString);
            _settings.TryAdd("Jwt:SigningKey", "test-signing-key-" + Guid.NewGuid().ToString("N"));
            _settings.TryAdd("RateLimiting:AuthPermitLimit", "100000");
        }

        Configure();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <inheritdoc />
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

The manifest is kept as literal text on purpose:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <summary>
    /// The frontend manifest the frontend build writes into frontend-built/ for WorkSite's one application
    /// (the default one, at the site root): exactly the text of the platform's
    /// FrontendManifestWriter.Create(FrontendApplicationSet.SingleDefault). It is kept as written
    /// text on purpose: the backend reads the manifest strictly, so if the build ever writes
    /// something else, these tests stop at start-up instead of passing with a stale fake.
    /// </summary>
    public const string BuiltManifest =
        "# Written by CodeBrix.WebPlatform.FrontendBuilder when the frontend is built: the frontend\n"
        + "# applications in this folder, for the backend that serves them.\n"
        + "# Build output: never edit it and do not commit it; every build writes it anew.\n"
        + "written-by = \"CodeBrix.WebPlatform.FrontendBuilder\"\n"
        + "format = 1\n"
        + "\n"
        + "[[application]]\n"
        + "name = \"app\"\n"
        + "default = true\n"
        + "folder = \"\"\n";
```

**For several applications.** The comment names the call whose text the
manifest is: `FrontendManifestWriter.Create(FrontendApplicationSet...)`. For a
split site, the set would hold every application (`FrontendApplicationSet
.FromNames`, a null or empty entry for the root one), each named application's
fake site would go into `frontend-built/<name>/`, and tests would check, per
application, that `/<name>/deep/link` answers its `index.html`, that a hashed
file gets the immutable Cache-Control, and - with every application named -
that `/elsewhere` is 404. No sample has such a test host yet; the
several-application sample is checked in a browser instead (see "Check a
several-application site in a browser" in
BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

**Watch for.**
- The backend reads the manifest strictly: anything the build would not have
  written is refused at start-up.
- `UseWebRoot` does not place a built frontend: the backend looks in
  `frontend-built/` of its CONTENT ROOT, so the test host needs a content
  root of its own (AGENT-README).
- Settings are read from the content root, so copy `appsettings.json` there.
- The client's base address is `https://localhost`, because the session
  cookies are `Secure`.
- Rate limits are lifted (`AuthPermitLimit` 100000) in the standard factory
  so many sign-ins in one class do not trip them; a dedicated factory puts
  them back for the rate-limit tests.

### Choose between the in-memory test server and a real Kestrel port

**Also seen in.** BrixInvaders.Api.Tests (Kestrel)

**When you want this.** You want to call the backend over HTTP from a test and
must decide how to host it.

**The shape.** Two ways appear in the samples:
- WorkSite: `WebApplicationFactory<Program>` (Microsoft.AspNetCore.Mvc.Testing)
  runs the real pipeline on an in-memory test server. Its clients are made
  with cookies and redirects OFF and an https base address, so the test sees
  every Set-Cookie and every redirect, and Secure cookies are sent back. The
  test server also offers a WebSocket client, which the hub tests use.
- BrixInvaders: the backend's own `Program.CreateApplication(args)` is started
  with Kestrel on `http://127.0.0.1:0` (a free port) and an empty content
  root, and a plain `HttpClient` with automatic decompression OFF reads the
  answers exactly as sent - what a test of Brotli bodies and byte ranges needs.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
/// <summary>
/// The real WorkSite pipeline over a fresh database on the test PostgreSQL server. Each test
/// class that uses a factory as its class fixture gets its own database and its own content
/// root: a temporary folder holding the backend's appsettings.json and, as the frontend build
/// leaves it, the built frontend in frontend-built/. The backend's clock is a <see cref="TestClock"/>,
/// so its UTC date is <see cref="TestClock.Today"/>.
/// </summary>
public class WorkSiteApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>The base address of every client: https, because the cookies are Secure.</summary>
    public static readonly Uri BaseAddress = new("https://localhost");
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <summary>A browser-like client with its own cookie jar.</summary>
    /// <returns>The client.</returns>
    public ApiClient CreateApiClient()
        => new(CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = BaseAddress,
            HandleCookies = false,
            AllowAutoRedirect = false,
        }));
```

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/tests/BrixInvaders.Api.Tests/RunningBackend.cs
/// <summary>
/// The sample's backend, made by <see cref="Program.CreateApplication"/> and started with Kestrel on a free loopback
/// port (a real server, as in a normal run), with an empty content root (no frontend built) and an HTTP client that
/// decodes nothing, so that the tests see the answers as they are sent.
/// </summary>
public sealed class RunningBackend : IAsyncLifetime
{
    private WebApplication _app;
    private DirectoryInfo _contentRoot;

    /// <summary>The client, its base address the backend's.</summary>
    public HttpClient Client { get; private set; }

    /// <summary>The folder the backend serves the game's files from (beside the test assembly).</summary>
    public static string FilesFolder => Path.Combine(AppContext.BaseDirectory, "BrixInvaders.Assets");

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _contentRoot = Directory.CreateTempSubdirectory("brixinvaders-api-tests-");
        _app = Program.CreateApplication(new[]
        {
            "--urls", "http://127.0.0.1:0",
            "--contentRoot", _contentRoot.FullName,
            "--Logging:LogLevel:Default", "Warning",
        });
        await _app.StartAsync(TestContext.Current.CancellationToken);
        Client = new HttpClient(new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.None })
        {
            BaseAddress = new Uri(_app.Urls.First()),
        };
    }
```

**Watch for.**
- WebApplicationFactory needs the backend's `Program` class to be reachable
  from the test assembly; Kestrel hosting needs a factory method
  (`CreateApplication`) that builds the app without running it.
- Both set logging to Warning so test output is not flooded.
- An empty content root means "no frontend built": the BrixInvaders backend
  still serves its API and file sources, as its MAINTAINER-README says.

**See also.** "Host the real backend in tests with its own content root and a
fake built frontend"; "Start the real backend on a free port in a test and
check what it sends" in the CodeBrix.WebPlatform.GameEngine blueprints
(BLUEPRINTS-TestingGames-RulesAndBackendTests.md; the BrixInvaders side in
full).

### Vary the backend's configuration per test class with small factory subclasses

**When you want this.** Some tests need the Production environment, the demo
account, tight rate limits, no built frontend, or a deliberately broken
configuration. Each is a different host, so each is a different fixture.

**The shape.** The base factory exposes virtual hooks
(`EnvironmentName`, `WithFrontendFiles`, `WithValidConfiguration`,
`Configure`) and a `Set(key, value)` method. Each variant is a tiny sealed
subclass; a test class picks one with `IClassFixture<...>`. A misconfigured
factory clears the required settings and is started inside the test, which
asserts on the start-up failure text.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ProductionApiFactory.cs
/// <summary>A factory in the Production environment with a custom Content-Security-Policy.</summary>
public sealed class ProductionApiFactory : WorkSiteApiFactory
{
    /// <summary>The policy the factory configures.</summary>
    public const string ContentSecurityPolicy = "default-src 'self'; img-src 'self' https://images.example";

    /// <inheritdoc />
    protected override string EnvironmentName => "Production";

    /// <inheritdoc />
    protected override void Configure() => Set("Security:ContentSecurityPolicy", ContentSecurityPolicy);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/EmptyWebRootApiFactory.cs
/// <summary>A factory with no built frontend (no frontend-built/), as before the frontend has been built.</summary>
public sealed class EmptyWebRootApiFactory : WorkSiteApiFactory
{
    /// <inheritdoc />
    protected override bool WithFrontendFiles => false;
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
- The configuration tests assert the exact sentences the backend gives
  (`ConnectionStrings__WorkSite is required`, `Jwt__SigningKey must be at
  least 32 bytes long.`), written with the `__` form an operator sets in an
  environment variable.
- The empty-frontend factory proves the API works before the frontend is
  built, and that page routes answer 404 without an `index.html`.

### Talk to the API in tests the way the browser does

**When you want this.** Tests that sign in, keep the session and call the API
should meet the same rules the browser does: cookies sent only to their
path, the request marker on state-changing requests, camelCase JSON.

**The shape.** `ApiClient` wraps the test server's `HttpClient` (created with
`HandleCookies = false` and no redirects) and keeps its own cookie jar,
honouring each cookie's path and expiry. It reads the request marker from
the backend's assembly attribute, so it never types the value, and adds it to
POST, PUT and DELETE unless a test says not to. Bodies are serialised with
`JsonSerializerOptions.Web` (camelCase).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ApiClient.cs
    /// <summary>The backend's declared request marker, which the frontend sends in X-Requested-With.</summary>
    private static readonly string RequestMarker = WireRequestMarkerAttribute.GetValue(typeof(Program).Assembly);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ApiClient.cs
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, bool withRequestedWith = false)
    {
        if (withRequestedWith)
        {
            request.Headers.Add(WireRequestMarkerAttribute.HeaderName, RequestMarker);
        }

        var path = request.RequestUri.IsAbsoluteUri ? request.RequestUri.AbsolutePath : "/" + request.RequestUri.OriginalString.TrimStart('/');
        var cookies = _cookies.Where(c => path.StartsWith(c.Value.Path, StringComparison.Ordinal))
            .Select(c => c.Key + "=" + c.Value.Value).ToList();
        if (cookies.Count > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", cookies));
        }

        var response = await _http.SendAsync(request, TestContext.Current.CancellationToken);
        LastSetCookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : [];
        foreach (var header in LastSetCookies)
        {
            Store(header);
        }

        return response;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <summary>A browser-like client with its own cookie jar.</summary>
    /// <returns>The client.</returns>
    public ApiClient CreateApiClient()
        => new(CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = BaseAddress,
            HandleCookies = false,
            AllowAutoRedirect = false,
        }));
```

**Watch for.**
- Keeping the jar in the test makes cookie paths testable: the refresh
  cookie (path `/api/auth`) must never reach other routes, and a test reads
  `LastSetCookies` to check `HttpOnly`, `Secure`, `SameSite=Strict` and
  expiry.
- `TestUsers` registers a user (which signs the client in) and creates
  clients, projects and entries over HTTP, each with a unique name.

### Create test data through the API with a small vocabulary of helpers

**Also seen in.** WorkSite.DataAccess.Tests/Infrastructure/TestData.cs (the same
vocabulary through the repositories); ReportsEndpointsTests' and
ReportRepositoryTests' private `SampleAsync` (one named data set per class)

**When you want this.** Most endpoint tests need a signed-in user who owns a
client, a project and some entries before the request under test.

**The shape.** A static class of helpers that each send one real request,
assert it succeeded, and return the new id; every name defaults to a unique
one. A test reads as a story: register, create a client, create a project,
then act. Because every test registers its own user, tests in one class share
one database without seeing each other's rows.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/TestUsers.cs
/// <summary>Registers users and creates their data over HTTP.</summary>
public static class TestUsers
{
    /// <summary>The password every test user gets.</summary>
    public const string Password = "correct horse battery";

    /// <summary>A unique username.</summary>
    /// <param name="prefix">The start of the name.</param>
    /// <returns>The username.</returns>
    public static string NewUsername(string prefix = "user") => prefix + "_" + Guid.NewGuid().ToString("N")[..8];

    /// <summary>Registers a new user, leaving the client signed in.</summary>
    /// <param name="client">The client.</param>
    /// <param name="username">The username, or null for a unique one.</param>
    /// <returns>The User body.</returns>
    public static async Task<JsonElement> RegisterAsync(ApiClient client, string username = null)
    {
        username ??= NewUsername();
        var response = await client.PostAsync("/api/auth/register", new
        {
            firstName = "Test",
            lastName = "Person",
            email = username + "@example.com",
            username,
            password = Password,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await ApiClient.JsonAsync(response);
    }

    /// <summary>Creates a client and returns its id.</summary>
    /// <param name="client">A signed-in client.</param>
    /// <param name="name">The name, or null for a unique one.</param>
    /// <param name="color">The colour.</param>
    /// <returns>The new client's id.</returns>
    public static async Task<string> CreateClientAsync(ApiClient client, string name = null, string color = "teal")
    {
        var response = await client.PostAsync("/api/clients", new
        {
            name = name ?? "Client " + Guid.NewGuid().ToString("N")[..6],
            contactName = "",
            contactEmail = "",
            notes = "",
            color,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await ApiClient.JsonAsync(response)).GetProperty("id").GetString();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ReportsEndpointsTests.cs
    private static async Task<(string ClientId, string ProjectId)> SampleAsync(ApiClient client)
    {
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client, "Report Co", "indigo");
        var projectId = await TestUsers.CreateProjectAsync(client, clientId, "Report work", hourlyRate: 150m);
        await TestUsers.CreateEntryAsync(client, projectId, "2026-10-30", 4m, "Design, review");
        await TestUsers.CreateEntryAsync(client, projectId, "2026-11-02", 2m, "=SUM(A1)", isBillable: false);
        await TestUsers.CreateEntryAsync(client, projectId, "2026-11-09", 0.5m, "Said \"hello\"");
        return (clientId, projectId);
    }
```

**Watch for.**
- The helpers assert `Created` themselves, so a broken create fails at the
  line that set the data up, not later in a confusing place.
- Data that a test's assertions depend on is set up in the test (or a named
  `SampleAsync` whose doc comment lists the rows); unique defaults are only
  for data the test does not look at.
- Several `ApiClient`s in one test are several browsers (a laptop and a phone,
  a writer and a bystander, an attacker replaying a cookie).

### Fix the server's date in tests with a clock the test host supplies

**Also seen in.** `ChangesHubTests` (an entry dated `TestClock.Today`);
`DashboardEndpointsTests` (the `today` fallback)

**When you want this.** The backend works out "today" for itself - the current
month of a report, the latest work date it accepts, the dashboard's fallback
day, the demo account's history - and a test must know that date exactly,
whenever the run happens and even if it crosses midnight.

**The shape.** The backend registers ONE `TimeProvider` (`TimeProvider.System`,
added with `TryAddSingleton`), and the controllers, the hubs and the demo seed
take it by injection and read `GetUtcNow()` from it - none of them reads
`DateTime.UtcNow`. The API test project's `TestClock` derives from
`TimeProvider`: it starts at midday UTC on a fixed `TestClock.Today` and runs
at the wall clock's pace. `WorkSiteApiFactory` removes the registered clock in
`ConfigureTestServices` and adds its own `TestClock`, so every test host has
the same server date, and tests name dates relative to `TestClock.Today`.

**Code.**

The one registration, in the backend:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/WorkSiteHubs.cs
    public static IServiceCollection AddWorkSiteHubs(this IServiceCollection services)
    {
        services.AddSignalR();
        // The one clock the hubs, the controllers and the demo seed read "now" from; the tests put a known one in its place.
        services.TryAddSingleton(TimeProvider.System);
```

A controller reads "today" from it, here for a report's default range:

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

The test clock:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/TestClock.cs
/// <summary>
/// The clock the backend reads "now" from in the tests: the <see cref="TimeProvider"/> the factories
/// put in place of <see cref="TimeProvider.System"/>. It starts at midday UTC on <see cref="Today"/>
/// and runs at the wall clock's pace, so the server's UTC date is <see cref="Today"/> for the whole
/// run (twelve hours before it could change) while the hubs' tickers and timers still see time pass.
/// A test names dates relative to <see cref="Today"/> and gets exactly the server's answer, whenever
/// the run happens and even when it crosses midnight on the wall clock.
/// </summary>
/// <remarks>
/// Only the code that takes a <see cref="TimeProvider"/> reads this clock: the controllers' "today",
/// the hubs and the demo seed. Sign-in does not: access tokens, refresh sessions and cookie expiry
/// stay on the wall clock, because the token handler, the session store and the browser check them against it.
/// </remarks>
public sealed class TestClock : TimeProvider
{
    /// <summary>The server's UTC date in every test host.</summary>
    public static readonly DateOnly Today = new(2026, 12, 16);

    private readonly DateTimeOffset _start = new(Today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
    private readonly long _startedAt = TimeProvider.System.GetTimestamp();

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _start + TimeProvider.System.GetElapsedTime(_startedAt);
}
```

The factory holds one clock and puts it in place of the system clock:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <summary>The clock this factory's backend reads "now" from, in place of the system clock.</summary>
    public TestClock Clock { get; } = new();
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
```

Tests name dates from `TestClock.Today` - a rule relative to today, and a
default range of "the current month":

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/TimeEntriesEndpointsTests.cs
    [Fact]
    public async Task post_accepts_twenty_four_hours_and_a_date_one_day_ahead()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var projectId = await TestUsers.CreateProjectAsync(client, await TestUsers.CreateClientAsync(client));
        var tomorrow = TestClock.Today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        //Act
        var response = await client.PostAsync("/api/time-entries", new { projectId, workDate = tomorrow, hours = 24m });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ReportsEndpointsTests.cs
    [Fact]
    public async Task summary_defaults_to_the_current_month_grouped_by_client()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var first = new DateOnly(TestClock.Today.Year, TestClock.Today.Month, 1);

        //Act
        var body = await ApiClient.JsonAsync(await client.GetAsync("/api/reports/summary"));

        //Assert
        body.GetProperty("from").GetString().Should().Be(first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        body.GetProperty("to").GetString().Should().Be(first.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        body.GetProperty("groupBy").GetString().Should().Be("client");
        body.GetProperty("rows").GetArrayLength().Should().Be(0);
    }
```

**Watch for.**
- Starting at midday leaves twelve hours before the server's date could
  change during a run; running at the wall clock's pace keeps the hubs'
  tickers and timers moving, so the hub tests still see time pass.
- Only code that takes the `TimeProvider` reads the test clock. Sign-in does
  not: access tokens, refresh sessions and cookie expiry stay on the wall
  clock, because the token handler, the session store and the browser check
  them against it (the class's remarks). A cookie test therefore measures
  lifetimes from `DateTimeOffset.UtcNow`.
- `ConfigureTestServices` runs after the application's own registrations, so
  `RemoveAll<TimeProvider>()` followed by `AddSingleton` leaves the test
  clock as the only one. The factory's `Clock` property is the same instance
  the backend reads.
- Data with fixed dates (`"2026-11-16"`) needs no clock at all. Reach for
  `TestClock.Today` only where the server's own date is part of the answer:
  a default range, a fallback, a "not in the future" rule. Never compute an
  expected date in the test from `DateTime.UtcNow` - the server would not be
  reading that clock.
- The data-access tests have no host and no `TestClock`: there the
  repositories take "today" as an argument (see "Give each test class its own
  migrated database" in BLUEPRINTS-Testing-DatabaseContainers.md).

**See also.** "Test an action that depends on today's date by letting the
caller pass the date"; "Hand time and randomness to the code under test";
"Host the real backend in tests with its own content root and a fake built
frontend" (the rest of the factory); "Read the clock through TimeProvider and
stop it in a test" in BLUEPRINTS-Testing-ControllersHubsAndSeams.md (a clock
that stands still, for unit tests without a host).

## Testing each kind of endpoint

### Assert the platform's error body in one helper

**When you want this.** Every error answer of a platform backend is the
platform's ApiProblem (`application/problem+json` with `status`, `code`,
`title` and, for validation, `errors` by field), except the empty 401 for "not
signed in". Tests should check that shape the same way everywhere.

**The shape.** Extension methods on `HttpResponseMessage` and `JsonElement`:
`ShouldBeProblemAsync(status, code)` checks status, content type and body
and returns the body; `ErrorFields()` lists the fields in `errors`, sorted;
`ShouldBeEmptyUnauthorizedAsync()` checks the empty 401. The two helpers that
assert are marked with SilverAssertions' `[CustomAssertion]`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ProblemAssertions.cs
    [CustomAssertion]
    public static async Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var body = await ApiClient.JsonAsync(response);
        body.GetProperty("status").GetInt32().Should().Be((int)status);
        body.GetProperty("code").GetString().Should().Be(code);
        body.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        return body;
    }

    /// <summary>The field names in a problem's <c>errors</c>.</summary>
    /// <param name="problem">The body.</param>
    /// <returns>The names, sorted.</returns>
    public static string[] ErrorFields(this JsonElement problem)
        => problem.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray()
            : [];
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ProjectsEndpointsTests.cs
    [Theory]
    [InlineData(-1)]
    [InlineData(10000.01)]
    [InlineData(12.345)]
    public async Task post_rejects_a_rate_outside_the_contract(double rate)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client);

        //Act
        var response = await client.PostAsync("/api/projects", new { clientId, name = "Rated", hourlyRate = (decimal)rate });

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        problem.ErrorFields().Should().Equal("hourlyRate");
    }
```

**Watch for.**
- The codes the WorkSite tests see include `validation_failed`,
  `not_found`, `missing_request_header`, `forbidden_origin` and
  `rate_limited`; the error field names are camelCase, as on the wire.
- `[CustomAssertion]` tells SilverAssertions to skip the method when it works
  out the subject's name for a failure message; without it, a failure names
  the helper's own variables instead of the response under test
  (SilverAssertions AGENT-README, CustomAssertionAttribute). Mark every
  assertion helper of your own the same way; `ErrorFields()` only reads, so it
  needs no mark.

**See also.** "Test validation: the field list of the standard error body"
(the helpers in use).

### Test a create action: 201, Location, contract shape and normalised input

**Also seen in.** ProjectsEndpointsTests and TimeEntriesEndpointsTests (`post_creates_...`)

**When you want this.** A POST creates a record and answers it.

**The shape.** Assert the status, the Location header pointing at the new
record's GET address, the exact set of member names, the values as sent, the
values the server fills in (defaults, trimmed text, zero totals), and what a
missing optional member becomes.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ClientsEndpointsTests.cs
    [Fact]
    public async Task post_creates_a_client_and_answers_201_with_the_contract_shape()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.PostAsync("/api/clients", new
        {
            name = "  Harbor Light  ",
            contactName = "Maya Chen",
            contactEmail = "maya@example.com",
            notes = "Invoices monthly.",
            color = "amber",
        });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await ApiClient.JsonAsync(response);
        response.Headers.Location.ToString().Should().Be("/api/clients/" + body.GetProperty("id").GetString());
        body.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            "id", "name", "contactName", "contactEmail", "notes", "color", "isArchived", "createdAt", "projectCount", "totalHours");
        body.GetProperty("name").GetString().Should().Be("Harbor Light");
        body.GetProperty("color").GetString().Should().Be("amber");
        body.GetProperty("isArchived").GetBoolean().Should().BeFalse();
        body.GetProperty("projectCount").GetInt32().Should().Be(0);
        body.GetProperty("totalHours").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task post_treats_missing_optional_text_as_empty_strings()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.PostAsync("/api/clients", new { name = "Minimal", color = "slate" });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await ApiClient.JsonAsync(response);
        body.GetProperty("contactName").GetString().Should().Be("");
        body.GetProperty("contactEmail").GetString().Should().Be("");
        body.GetProperty("notes").GetString().Should().Be("");
    }
```

### Test validation: the field list of the standard error body

**Also seen in.** every WorkSite endpoint class; GoddessTempleDiscovery
FieldJournalValidatorTests (the same field paths, tested on the validator
without a host)

**When you want this.** An action validates its body or query and answers 400
with the platform's error body, whose `errors` names each bad field.

**The shape.** Send exactly one bad thing per case where you can (a theory),
and several at once where the point is that ALL are reported. Assert through
the shared helper - status, `application/problem+json`, the `code`
(`validation_failed`) - then assert the sorted field names. Malformed values
(a date in the wrong format, text where a number belongs) are validation
failures too, not 500s.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/TimeEntriesEndpointsTests.cs
    [Fact]
    public async Task post_rejects_a_date_two_days_ahead_a_long_description_and_missing_fields()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var projectId = await TestUsers.CreateProjectAsync(client, await TestUsers.CreateClientAsync(client));
        var later = TestClock.Today.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        //Act
        var future = await client.PostAsync("/api/time-entries",
            new { projectId, workDate = later, hours = 1m, description = new string('d', 501) });
        var empty = await client.PostAsync("/api/time-entries", new { });

        //Assert
        (await future.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed"))
            .ErrorFields().Should().Equal("description", "workDate");
        (await empty.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed"))
            .ErrorFields().Should().Equal("hours", "projectId", "workDate");
    }

    [Fact]
    public async Task post_rejects_a_malformed_date_or_number_as_validation_failed()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var projectId = await TestUsers.CreateProjectAsync(client, await TestUsers.CreateClientAsync(client));

        //Act
        var badDate = await client.PostAsync("/api/time-entries", new { projectId, workDate = "16/11/2026", hours = 1m });
        var badHours = await client.PostAsync("/api/time-entries", new { projectId, workDate = "2026-11-16", hours = "lots" });

        //Assert
        (await badDate.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal("workDate");
        (await badHours.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal("hours");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthEndpointsTests.cs
    [Fact]
    public async Task register_validates_every_field()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.PostAsync("/api/auth/register", new
        {
            firstName = "",
            lastName = new string('x', 101),
            email = "not-an-email",
            username = "a b",
            password = "12345",
        });

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        problem.GetProperty("title").GetString().Should().Be("One or more fields are invalid.");
        problem.ErrorFields().Should().Equal("email", "firstName", "lastName", "password", "username");
        problem.FirstError("email").Should().Be("Enter a valid email address.");
        problem.FirstError("password").Should().Contain("at least 6");
        client.Cookie("ws_access").Should().BeNull();
    }
```

**Watch for.**
- `new { }` as a body proves the REQUIRED fields are named.
- The field names are the camelCase wire names, as the frontend shows them
  next to its inputs.
- The title is asserted once (`"One or more fields are invalid."`) and the
  first message of a field where the wording matters to the user
  (`FirstError`).

**See also.** "Assert the platform's error body in one helper" (the helper
itself); "Fix the server's date in tests with a clock the test host supplies"
(why `TestClock.Today.AddDays(2)` is always two days after the server's date).

### Test a malformed or wrong-type request body

**When you want this.** A client sends a form post or broken JSON to a JSON
action: the answer must still be the standard error body, never an HTML page
or an exception.

**The shape.** Send the raw body with a chosen content type (`PostRawAsync`).
A non-JSON content type answers 415 with `application/problem+json`; broken
JSON answers 400 `validation_failed` with at least one field.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/AuthenticationRequiredTests.cs
    [Fact]
    public async Task a_non_json_body_answers_415_with_the_contract_body()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.PostRawAsync("/api/clients", "name=x", "application/x-www-form-urlencoded");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        response.Content.Headers.ContentType.MediaType.Should().Be("application/problem+json");
        (await ApiClient.JsonAsync(response)).GetProperty("status").GetInt32().Should().Be(415);
    }

    [Fact]
    public async Task malformed_json_answers_400_validation_failed()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.PostRawAsync("/api/clients", "{ \"name\": ", "application/json");

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        problem.ErrorFields().Should().NotBeEmpty();
    }
```

### Test not-found and conflict answers for every verb

**Also seen in.** ClientsEndpointsTests, TimeEntriesEndpointsTests
(`get_put_and_delete_by_id`)

**When you want this.** A record can be missing (an unknown id, one already
deleted) or blocked (a name taken, children still attached), and each verb must
answer with the right code.

**The shape.** One test per rule, acting with GET, PUT and DELETE against the
same unknown address and asserting `not_found` for each; a delete that would
orphan rows answers 409 `conflict` whose title tells the user what to do
instead; deleting twice answers 204 then 404.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ProjectsEndpointsTests.cs
    [Fact]
    public async Task get_put_and_delete_answer_404_for_an_unknown_project()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client);
        var unknown = "/api/projects/" + Guid.NewGuid();

        //Act
        var get = await client.GetAsync(unknown);
        var put = await client.PutAsync(unknown, new { clientId, name = "X" });
        var delete = await client.DeleteAsync(unknown);

        //Assert
        await get.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await put.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await delete.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task delete_answers_409_while_time_entries_remain_and_204_otherwise()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client);
        var used = await TestUsers.CreateProjectAsync(client, clientId);
        var unused = await TestUsers.CreateProjectAsync(client, clientId);
        await TestUsers.CreateEntryAsync(client, used, "2026-11-03", 1m);

        //Act
        var blocked = await client.DeleteAsync("/api/projects/" + used);
        var deleted = await client.DeleteAsync("/api/projects/" + unused);

        //Assert
        var problem = await blocked.ShouldBeProblemAsync(HttpStatusCode.Conflict, "conflict");
        problem.GetProperty("title").GetString().Should().Contain("Archive it instead.");
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ClientsEndpointsTests.cs
    [Fact]
    public async Task delete_answers_204_then_404_and_409_while_projects_remain()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var empty = await TestUsers.CreateClientAsync(client);
        var busy = await TestUsers.CreateClientAsync(client);
        await TestUsers.CreateProjectAsync(client, busy);

        //Act
        var deleted = await client.DeleteAsync("/api/clients/" + empty);
        var again = await client.DeleteAsync("/api/clients/" + empty);
        var blocked = await client.DeleteAsync("/api/clients/" + busy);

        //Assert
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await again.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        var problem = await blocked.ShouldBeProblemAsync(HttpStatusCode.Conflict, "conflict");
        problem.GetProperty("title").GetString().Should().Contain("Archive it instead.");
    }
```

**Watch for.** Conflicts on names are case-insensitive in WorkSite
(`"duplicate co"` against `"Duplicate Co"`, `"WEBSITE"` against `"Website"`);
the tests send the other case on purpose.

### Test a list action's order, filters, paging and totals

**Also seen in.** ClientsEndpointsTests and ProjectsEndpointsTests (order and the
archived filter); TimeEntryRepositoryTests (the same rules one layer down)

**When you want this.** A GET returns a page of a filtered, ordered set with
totals over the whole set.

**The shape.** Create a small known set (a loop over days), then ask for a
page, the defaults, a filtered set and another filter in one test, asserting
the order of the returned keys with `Equal`, the paging numbers, and that the
totals cover the whole filtered set rather than the page. A theory sends each
bad filter and asserts the one field it names.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/TimeEntriesEndpointsTests.cs
    [Fact]
    public async Task get_pages_filters_and_totals_the_whole_filtered_set()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientA = await TestUsers.CreateClientAsync(client);
        var clientB = await TestUsers.CreateClientAsync(client);
        var projectA = await TestUsers.CreateProjectAsync(client, clientA);
        var projectB = await TestUsers.CreateProjectAsync(client, clientB);
        for (var day = 1; day <= 9; day++)
        {
            await TestUsers.CreateEntryAsync(client, day <= 5 ? projectA : projectB, $"2026-10-0{day}", 2m, isBillable: day % 3 != 0);
        }

        //Act
        var page = await ApiClient.JsonAsync(await client.GetAsync("/api/time-entries?page=2&pageSize=4"));
        var defaults = await ApiClient.JsonAsync(await client.GetAsync("/api/time-entries"));
        var filtered = await ApiClient.JsonAsync(await client.GetAsync(
            $"/api/time-entries?from=2026-10-02&to=2026-10-08&clientId={clientA}&billable=true"));
        var byProject = await ApiClient.JsonAsync(await client.GetAsync($"/api/time-entries?projectId={projectB}&billable=false"));

        //Assert
        page.GetProperty("page").GetInt32().Should().Be(2);
        page.GetProperty("pageSize").GetInt32().Should().Be(4);
        page.GetProperty("totalCount").GetInt32().Should().Be(9);
        page.GetProperty("totalHours").GetDecimal().Should().Be(18m);
        page.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("workDate").GetString())
            .Should().Equal("2026-10-05", "2026-10-04", "2026-10-03", "2026-10-02");
        defaults.GetProperty("page").GetInt32().Should().Be(1);
        defaults.GetProperty("pageSize").GetInt32().Should().Be(25);
        filtered.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("workDate").GetString())
            .Should().Equal("2026-10-05", "2026-10-04", "2026-10-02");
        filtered.GetProperty("totalHours").GetDecimal().Should().Be(6m);
        byProject.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("workDate").GetString())
            .Should().Equal("2026-10-09", "2026-10-06");
    }

    [Theory]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("page=0", "page")]
    [InlineData("from=2026-10-09&to=2026-10-01", "to")]
    [InlineData("from=yesterday", "from")]
    [InlineData("billable=maybe", "billable")]
    [InlineData("clientId=not-a-guid", "clientId")]
    public async Task get_rejects_invalid_filters(string query, string field)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.GetAsync("/api/time-entries?" + query);

        //Assert
        (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal(field);
    }
```

**Watch for.** A filter that names another user's client is not a test here -
it is in the user-isolation scenario ("Prove user isolation with a scenario
test at both layers" in BLUEPRINTS-Testing-DatabaseContainers.md).

### Test an action that depends on today's date by letting the caller pass the date

**When you want this.** An answer depends on "today" (this week, this month,
the last fourteen days), and a test must pin it.

**The shape.** The action takes an optional `today` query parameter - which
the frontend fills with the browser's local date - and falls back to the
server's UTC date, read from the application's registered `TimeProvider`. A
test passes a fixed date and asserts exact figures; one more test leaves it
out and asserts the fallback against `TestClock.Today`, the date the test
host's clock gives the server; one sends a malformed date.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/DashboardController.cs
    /// <summary>The dashboard as seen on <paramref name="today"/>.</summary>
    /// <param name="today">The browser's local date; the server's UTC date when absent.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the dashboard.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(Dashboard), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] DateOnly? today, CancellationToken cancellationToken)
        => Ok(await _dashboard.GetAsync(CurrentUserId, today ?? DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime), cancellationToken));
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/DashboardEndpointsTests.cs
    [Fact]
    public async Task get_returns_the_contract_shape_for_the_given_day()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client, "Amber Co", "amber");
        var projectId = await TestUsers.CreateProjectAsync(client, clientId, "Build", hourlyRate: 100m);
        await TestUsers.CreateEntryAsync(client, projectId, "2026-11-16", 3m);                    //Monday this week
        await TestUsers.CreateEntryAsync(client, projectId, "2026-11-18", 2.5m);                  //today
        await TestUsers.CreateEntryAsync(client, projectId, "2026-11-12", 4m, isBillable: false); //last week

        //Act
        var response = await client.GetAsync("/api/dashboard?today=2026-11-18");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ApiClient.JsonAsync(response);
        body.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("hoursToday", "hoursThisWeek", "hoursLastWeek",
            "hoursThisMonth", "billableHoursThisMonth", "amountThisMonth", "activeProjectCount", "activeClientCount",
            "dailyHours", "topProjects", "recentEntries");
        body.GetProperty("hoursToday").GetDecimal().Should().Be(2.5m);
        body.GetProperty("hoursThisWeek").GetDecimal().Should().Be(5.5m);
        body.GetProperty("hoursLastWeek").GetDecimal().Should().Be(4m);
        body.GetProperty("hoursThisMonth").GetDecimal().Should().Be(9.5m);
        body.GetProperty("billableHoursThisMonth").GetDecimal().Should().Be(5.5m);
        body.GetProperty("amountThisMonth").GetDecimal().Should().Be(550m);
        body.GetProperty("activeProjectCount").GetInt32().Should().Be(1);
        body.GetProperty("activeClientCount").GetInt32().Should().Be(1);
        var daily = body.GetProperty("dailyHours").EnumerateArray().ToList();
        daily.Should().HaveCount(14);
        daily[0].GetProperty("date").GetString().Should().Be("2026-11-05");
        daily[13].GetProperty("date").GetString().Should().Be("2026-11-18");
        daily[13].GetProperty("billableHours").GetDecimal().Should().Be(2.5m);
        var top = body.GetProperty("topProjects")[0];
        top.GetProperty("projectId").GetString().Should().Be(projectId);
        top.GetProperty("projectName").GetString().Should().Be("Build");
        top.GetProperty("clientName").GetString().Should().Be("Amber Co");
        top.GetProperty("color").GetString().Should().Be("amber");
        top.GetProperty("hours").GetDecimal().Should().Be(9.5m);
        body.GetProperty("recentEntries").EnumerateArray().Select(e => e.GetProperty("workDate").GetString())
            .Should().Equal("2026-11-18", "2026-11-16", "2026-11-12");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/DashboardEndpointsTests.cs
    [Fact]
    public async Task get_without_today_uses_the_servers_utc_date()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var body = await ApiClient.JsonAsync(await client.GetAsync("/api/dashboard"));

        //Assert
        body.GetProperty("dailyHours")[13].GetProperty("date").GetString()
            .Should().Be(TestClock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
```

**Watch for.**
- The fallback test expects exactly `TestClock.Today`: the test host puts its
  own clock in place of the system clock, so the server's UTC date is the
  same in every run, whenever it happens. Never compute the expected date
  with `DateTime.UtcNow` in the test - the server and the test could read
  two different days.
- The fixed-date tests are the ones that carry the arithmetic (this week,
  last week, the fourteen days ending today); the fallback test only checks
  which day the server chose.
- A malformed `today` (`?today=tomorrow`) is a validation failure on the
  `today` field, not a 500.

**See also.** "Fix the server's date in tests with a clock the test host
supplies" (the clock and how the factory installs it); "Hand time and
randomness to the code under test".

### Test a CSV download: content type, file name and exact lines

**When you want this.** An action returns a file the browser saves (a CSV
export) and the bytes are the contract.

**The shape.** Assert the media type, the whole Content-Disposition value
(attachment and file name), and the body line by line, with data chosen to hit
every escaping rule: a comma inside a description, a double quote, and text
that a spreadsheet would run as a formula. An empty range still returns the
header line.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ReportsEndpointsTests.cs
    [Fact]
    public async Task export_returns_a_csv_attachment_with_the_contract_columns()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await SampleAsync(client);

        //Act
        var response = await client.GetAsync("/api/reports/export.csv?from=2026-10-01&to=2026-11-30");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType.MediaType.Should().Be("text/csv");
        response.Content.Headers.ContentDisposition.ToString()
            .Should().Be("attachment; filename=\"worksite-time-2026-10-01-to-2026-11-30.csv\"");
        var csv = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var lines = csv.Split("\r\n");
        lines[0].Should().Be("Date,Client,Project,Hours,Billable,Rate,Amount,Description");
        lines[1].Should().Be("2026-10-30,Report Co,Report work,4.00,Yes,150.00,600.00,\"Design, review\"");
        lines[2].Should().Be("2026-11-02,Report Co,Report work,2.00,No,150.00,,'=SUM(A1)");
        lines[3].Should().Be("2026-11-09,Report Co,Report work,0.50,Yes,150.00,75.00,\"Said \"\"hello\"\"\"");
        lines[4].Should().Be("");
    }

    [Fact]
    public async Task export_answers_no_store_so_one_users_records_are_never_cached()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await SampleAsync(client);

        //Act
        var response = await client.GetAsync("/api/reports/export.csv?from=2026-10-01&to=2026-11-30");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl.ToString().Should().Be("no-store");
    }
```

**Watch for.**
- Lines end with "\r\n", and the file ends with one, so splitting gives an
  empty last element (`lines[4].Should().Be("")`).
- `'=SUM(A1)` shows the formula guard: a leading `'` keeps a spreadsheet from
  evaluating text that starts with `=`.
- The amount column is empty for a non-billable entry rather than 0.00.
- The second test pins `Cache-Control: no-store`: the export is one user's
  records, and the Backend library sets no global no-store on `/api` answers,
  so the action sets the header itself and the test keeps it there
  (AGENT-README, the pitfall "Leaving private data cacheable").

## Serving the built frontend

### Test how the backend serves the built frontend

**When you want this.** Proving that deep links reach the single-page app,
that `.wasm` gets its content type, that a missing asset is a real 404 (not
the app's `index.html`), and that unknown API routes answer the platform's
404 body rather than HTML.

**The shape.** Against the fake built frontend of the test factory: page
routes (`/`, `/features`, `/app/clients`) answer `text/html` with the
`index.html`; `/app.wasm` answers `application/wasm`; `/assets/missing.js`
answers 404; `/api/...` routes that do not exist answer `not_found` problem
bodies for every method.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hosting/StaticFilesTests.cs
    [Theory]
    [InlineData("/")]
    [InlineData("/features")]
    [InlineData("/sign-in")]
    [InlineData("/app")]
    [InlineData("/app/clients")]
    [InlineData("/app/reports")]
    public async Task app_routes_are_served_index_html(string path)
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync(path);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType.MediaType.Should().Be("text/html");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("<div id=\"main\">");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hosting/StaticFilesTests.cs
    [Theory]
    [InlineData("/api/no-such-route")]
    [InlineData("/api")]
    [InlineData("/api/clients/not-a-guid")]
    [InlineData("/api/app/clients")]
    [InlineData("/api/reports/export.pdf")]
    public async Task unknown_api_routes_are_404_with_the_contract_body(string path)
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync(path);

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        problem.GetRawText().Should().NotContain("<html");
    }
```

**Watch for.** A route whose id does not match its constraint
(`/api/clients/not-a-guid`) is an unknown route too, answered with the same
body.

### Test that the API works before the frontend is built

**Also seen in.** StaticFilesTests (with a fake built frontend); BrixInvaders
RunningBackend (an empty content root)

**When you want this.** A developer runs the backend from a fresh clone, or
the backend tests run on a machine with no Rust: the API must work, and app
routes must not pretend to be a page.

**The shape.** A factory subclass turns off the fake built frontend. The test
registers and lists over the API, then asks for an app route and expects 404.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/EmptyWebRootApiFactory.cs
namespace WorkSite.Api.Tests.Infrastructure;

/// <summary>A factory with no built frontend (no frontend-built/), as before the frontend has been built.</summary>
public sealed class EmptyWebRootApiFactory : WorkSiteApiFactory
{
    /// <inheritdoc />
    protected override bool WithFrontendFiles => false;
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hosting/EmptyWebRootTests.cs
    [Fact]
    public async Task the_api_works_before_the_frontend_is_built()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var health = await client.GetAsync("/api/health");
        await TestUsers.RegisterAsync(client);
        var clients = await client.GetAsync("/api/clients");

        //Assert
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        clients.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task app_routes_are_404_without_an_index_html()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync("/app/clients");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
```

**See also.** "Test how the backend serves the built frontend" (index.html
for app routes, application/wasm, 404 for a missing file, the API's own 404).

## Security

### Test that every protected route answers an empty 401 when signed out

**Also seen in.** HubAuthenticationTests (the same rule for hubs, at negotiate)

**When you want this.** Every action that needs a session must refuse a
visitor the same way - and a new action must not be forgotten.

**The shape.** One theory with one `[InlineData(method, path)]` per protected
route, a placeholder id for routes with one, an empty JSON body for POST and
PUT, and the request marker sent (so the 401 is about the session, not the
marker). A helper asserts 401 and an EMPTY body: the platform answers a missing
session without the error body, which the frontend's session refresh relies on.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/AuthenticationRequiredTests.cs
public class AuthenticationRequiredTests : IClassFixture<ApiFactory>
{
    private const string AnyId = "01234567-89ab-cdef-0123-456789abcdef";

    private readonly ApiFactory _factory;

    public AuthenticationRequiredTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("PUT", "/api/auth/profile")]
    [InlineData("POST", "/api/auth/change-password")]
    [InlineData("GET", "/api/clients")]
    [InlineData("POST", "/api/clients")]
    [InlineData("GET", "/api/clients/" + AnyId)]
    [InlineData("PUT", "/api/clients/" + AnyId)]
    [InlineData("DELETE", "/api/clients/" + AnyId)]
    [InlineData("GET", "/api/projects")]
    [InlineData("POST", "/api/projects")]
    [InlineData("GET", "/api/projects/" + AnyId)]
    [InlineData("PUT", "/api/projects/" + AnyId)]
    [InlineData("DELETE", "/api/projects/" + AnyId)]
    [InlineData("GET", "/api/time-entries")]
    [InlineData("POST", "/api/time-entries")]
    [InlineData("GET", "/api/time-entries/" + AnyId)]
    [InlineData("PUT", "/api/time-entries/" + AnyId)]
    [InlineData("DELETE", "/api/time-entries/" + AnyId)]
    [InlineData("GET", "/api/dashboard")]
    [InlineData("GET", "/api/reports/summary")]
    [InlineData("GET", "/api/reports/export.csv")]
    public async Task authenticated_routes_answer_an_empty_401_when_signed_out(string method, string path)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        //Act
        var response = await client.SendAsync(request, withRequestedWith: true);

        //Assert
        await response.ShouldBeEmptyUnauthorizedAsync();
    }
```

**Watch for.** The list is kept by hand. WorkSite's build-program tests map the
real backend's controllers (`MapBackend_finds_the_real_backends_contract_fully_declared`),
so a new controller changes that test too - a reminder to add its routes here.
Every signed-in route in one theory is a cheap guard against a forgotten
`[Authorize]`.

**See also.** "Prove in a unit test that the real backend's contract is fully
declared" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md; "Test which hubs
need a session at the negotiate request" (the same rule for hubs).

### Test sign-in cookies: path, flags and lifetime

**When you want this.** The session lives in cookies the page cannot read, and
their attributes ARE the security: HttpOnly, Secure, SameSite=Strict, the
narrowest path, the right lifetime, and expiry on sign-out.

**The shape.** The browser-like client records the last response's Set-Cookie
headers (`LastSetCookies`); a helper picks one cookie's header, and another
reads its `expires=` into a TimeSpan from now. Assertions check each attribute
and the lifetime within a minute; after logout both cookies are expired on
their own paths.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthCookieTests.cs
    [Fact]
    public async Task logout_expires_both_cookies_on_their_paths()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        await client.PostAsync("/api/auth/logout");

        //Assert
        var access = Header(client, "ws_access");
        var refresh = Header(client, "ws_refresh");
        access.Should().Contain("path=/api;");
        refresh.Should().Contain("path=/api/auth;");
        ExpiresIn(access).Should().BeLessThan(TimeSpan.Zero);
        ExpiresIn(refresh).Should().BeLessThan(TimeSpan.Zero);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthCookieTests.cs
    private static string Header(ApiClient client, string name)
        => client.LastSetCookies.Single(h => h.StartsWith(name + "=", StringComparison.Ordinal)).ToLowerInvariant() + ";";

    private static TimeSpan ExpiresIn(string header)
    {
        var part = header.Split(';').Select(p => p.Trim()).Single(p => p.StartsWith("expires=", StringComparison.Ordinal));
        return DateTimeOffset.Parse(part.Substring(8)) - DateTimeOffset.UtcNow;
    }
```

**Watch for.**
- The client is made with `HandleCookies = false`; with the handler's own
  cookie container the test could not see or replace cookies.
- The lifetimes are measured from `DateTimeOffset.UtcNow`, not from the test
  host's `TestClock`: cookie expiry stays on the wall clock, because the
  browser checks it against the wall clock.

**See also.** "Check that tokens and passwords never leave the server" (the
refresh token is not stored in the database); "Talk to the API in tests the
way the browser does" (the cookie jar).

### Test that a failed sign-in does not say which part was wrong

**When you want this.** A wrong password and an unknown user must look the
same from outside, or an attacker can list the accounts.

**The shape.** Send both, assert the same status, code and title, no `errors`
member, and no cookie set.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthEndpointsTests.cs
    [Fact]
    public async Task login_with_a_wrong_password_or_unknown_user_gives_the_same_401()
    {
        //Arrange
        using var registration = _factory.CreateApiClient();
        var user = await TestUsers.RegisterAsync(registration);
        using var client = _factory.CreateApiClient();

        //Act
        var wrongPassword = await client.PostAsync("/api/auth/login",
            new { identifier = user.GetProperty("username").GetString(), password = "wrong password" });
        var unknownUser = await client.PostAsync("/api/auth/login",
            new { identifier = TestUsers.NewUsername("nobody"), password = TestUsers.Password });

        //Assert
        var first = await wrongPassword.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        var second = await unknownUser.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        first.GetProperty("title").GetString().Should().Be("The username or password is incorrect.");
        second.GetProperty("title").GetString().Should().Be(first.GetProperty("title").GetString());
        first.TryGetProperty("errors", out _).Should().BeFalse();
        client.Cookie("ws_access").Should().BeNull();
    }
```

### Test session revocation and refresh-token rotation with several clients

**Also seen in.** SessionHubTests (the other pages of a revoked session are told);
SessionRepositoryTests (the rotation outcomes one layer down)

**When you want this.** Sessions can be ended (logout, a password change) and
refresh tokens rotate; a replayed old token must end the whole session.

**The shape.** Each `ApiClient` is one browser. Copy a cookie from one to
another with `Cookie` and `SetCookie` to play a second device or an attacker.
Assert what each side can still do: `/api/auth/me` and `/api/auth/refresh`
answer an empty 401 once the session is gone.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthEndpointsTests.cs
    [Fact]
    public async Task change_password_keeps_this_session_and_revokes_every_other_one()
    {
        //Arrange
        using var laptop = _factory.CreateApiClient();
        var user = await TestUsers.RegisterAsync(laptop);
        var username = user.GetProperty("username").GetString();
        using var phone = _factory.CreateApiClient();
        (await phone.PostAsync("/api/auth/login", new { identifier = username, password = TestUsers.Password }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        //Act
        var response = await laptop.PostAsync("/api/auth/change-password",
            new { currentPassword = TestUsers.Password, newPassword = "a whole new password" });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await laptop.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        await (await phone.GetAsync("/api/auth/me")).ShouldBeEmptyUnauthorizedAsync();
        await (await phone.PostAsync("/api/auth/refresh")).ShouldBeEmptyUnauthorizedAsync();
        using var fresh = _factory.CreateApiClient();
        (await fresh.PostAsync("/api/auth/login", new { identifier = username, password = TestUsers.Password }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fresh.PostAsync("/api/auth/login", new { identifier = username, password = "a whole new password" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/RefreshTokenTests.cs
    [Fact]
    public async Task reusing_a_replaced_refresh_token_revokes_the_whole_session()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var stolen = client.Cookie("ws_refresh");
        (await client.PostAsync("/api/auth/refresh")).StatusCode.Should().Be(HttpStatusCode.OK);
        using var attacker = _factory.CreateApiClient();
        attacker.SetCookie("ws_refresh", stolen, "/api/auth");

        //Act
        var reuse = await attacker.PostAsync("/api/auth/refresh");

        //Assert
        await reuse.ShouldBeEmptyUnauthorizedAsync();
        await (await client.GetAsync("/api/auth/me")).ShouldBeEmptyUnauthorizedAsync();
        await (await client.PostAsync("/api/auth/refresh")).ShouldBeEmptyUnauthorizedAsync();
    }

    [Fact]
    public async Task the_refresh_cookie_is_never_sent_outside_the_auth_routes()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        client.SetCookie("ws_access", "", "/nowhere");

        //Act
        var response = await client.GetAsync("/api/clients");

        //Assert
        await response.ShouldBeEmptyUnauthorizedAsync();
    }
```

**Watch for.** `the_refresh_cookie_is_never_sent_outside_the_auth_routes`
works because the client sends a cookie only to its path, as a browser does:
the refresh cookie lives on `/api/auth`, so `/api/clients` sees no session.

### Check that tokens and passwords never leave the server

**When you want this.** Tests that look for leaks directly: the refresh
token in its cookie must not appear in the database (only its hash is
stored), and the demo password must not appear in any answer.

**The shape.** The factory exposes its database's connection string, so a
test can query the table behind the API with the PostgreSQL client; other
tests read a response as raw text and assert the secret is absent.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthCookieTests.cs
    [Fact]
    public async Task the_refresh_cookie_is_not_a_stored_value()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var token = client.Cookie("ws_refresh");

        //Act
        await using var connection = new PgSqlConnection(_factory.ConnectionString);
        var stored = await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM sessions WHERE encode(refresh_token_hash, 'escape') LIKE '%' || @token || '%'",
            new { token }, cancellationToken: TestContext.Current.CancellationToken);

        //Assert
        stored.Should().Be(0);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/DemoAccountTests.cs
        //Assert
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        text.Should().NotContain(DemoApiFactory.Password);
```

**Watch for.** The cookie tests in the same class pin each cookie's
attributes: the access cookie on path `/api`, the refresh cookie on
`/api/auth`, both `HttpOnly`, `Secure` and `SameSite=Strict`, with their
lifetimes.

### Test the request marker: missing, wrong, and that a refused request changed nothing

**When you want this.** State-changing API requests must carry the backend's
declared request marker in X-Requested-With; you want proof of the rule, of
the declared value, and that a refused request had no effect.

**The shape.** A theory sends every state-changing verb (POST, PUT, DELETE
and PATCH) without the marker and expects 400 `missing_request_header`. Read
the declared value with
`WireRequestMarkerAttribute.GetValue(typeof(Program).Assembly)` (the client
sends that, never a typed copy); send a wrong value; send a create without
the marker and then list to prove nothing was created; show a GET needs none,
and that a page address outside `/api` is not under the rule.

**Code.**

One theory over every state-changing verb, each answering the platform's error
body with no `errors` member:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/RequestedWithTests.cs
    [Theory]
    [InlineData("POST", "/api/auth/login")]
    [InlineData("POST", "/api/auth/register")]
    [InlineData("POST", "/api/auth/logout")]
    [InlineData("POST", "/api/clients")]
    [InlineData("PUT", "/api/clients/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/time-entries/00000000-0000-0000-0000-000000000001")]
    [InlineData("PATCH", "/api/clients")]
    public async Task state_changing_requests_without_the_header_answer_400(string method, string path)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "missing_request_header");
        problem.TryGetProperty("errors", out _).Should().BeFalse();
    }
```

The declared value, a wrong value, a refused request that changed nothing, and
a GET without the marker:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/RequestedWithTests.cs
    [Fact]
    public void the_demanded_value_is_the_marker_the_backend_declares_for_its_frontend()
    {
        //Act
        var declared = WireRequestMarkerAttribute.GetValue(typeof(Program).Assembly);

        //Assert
        declared.Should().Be("WorkSite");
        WireRequestMarkerAttribute.HeaderName.Should().Be("X-Requested-With");
    }

    [Fact]
    public async Task a_wrong_header_value_is_refused_too()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");

        //Act
        var response = await client.SendAsync(request);

        //Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "missing_request_header");
    }

    [Fact]
    public async Task a_refused_request_changes_nothing()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        await client.PostAsync("/api/clients", new { name = "Sneaky", color = "red" }, withRequestedWith: false);

        //Assert
        (await ApiClient.JsonAsync(await client.GetAsync("/api/clients"))).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task get_requests_need_no_header()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.GetAsync("/api/clients");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
```

And the rule's edge: a page address is not under it.

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/RequestedWithTests.cs
    [Fact]
    public async Task the_header_rule_does_not_apply_outside_the_api()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/app/clients"));

        //Assert
        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }
}
```

**Watch for.**
- A wrong marker value (`XMLHttpRequest`) is refused like a missing one, with
  the same `missing_request_header` code.
- The rule does not apply outside `/api`, and GET requests need no header.
- The test reads the declared value from the backend's assembly, so renaming
  the marker in one place cannot leave the tests behind.

**See also.** "Talk to the API in tests the way the browser does" (the client
that adds the marker to POST, PUT and DELETE); "Test the hubs' Origin and
sign-in rules" (the negotiate call needs the marker too).

### Test rate limits with a factory that lowers them

**When you want this.** Sign-in, register and refresh are rate limited; a test
must reach the limit quickly and prove other routes are not limited.

**The shape.** A factory subclass sets a tiny limit through configuration (the
standard factory sets it very high so ordinary tests never meet it). The test
spends the allowance, then asserts 429 with code `rate_limited`, no `errors`
member, and a Retry-After header.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/RateLimitedApiFactory.cs
namespace WorkSite.Api.Tests.Infrastructure;

/// <summary>A factory whose sign-in, register and refresh routes allow three requests a minute.</summary>
public sealed class RateLimitedApiFactory : WorkSiteApiFactory
{
    /// <summary>Requests allowed per route and window.</summary>
    public const int PermitLimit = 3;

    /// <inheritdoc />
    protected override void Configure()
    {
        Set("RateLimiting:AuthPermitLimit", PermitLimit.ToString());
        Set("RateLimiting:AuthWindowSeconds", "60");
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/RateLimitingTests.cs
    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/auth/register")]
    [InlineData("/api/auth/refresh")]
    public async Task requests_over_the_limit_answer_429_with_the_contract_body(string path)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        for (var i = 0; i < RateLimitedApiFactory.PermitLimit; i++)
        {
            var allowed = await client.PostAsync(path, new { });
            allowed.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        //Act
        var response = await client.PostAsync(path, new { });

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        problem.TryGetProperty("errors", out _).Should().BeFalse();
        response.Headers.RetryAfter.Should().NotBeNull();
    }

    [Fact]
    public async Task other_routes_are_not_limited()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        for (var i = 0; i < RateLimitedApiFactory.PermitLimit * 3; i++)
        {
            await client.GetAsync("/api/health");
        }

        //Act
        var response = await client.GetAsync("/api/health");

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
```

**Watch for.** The limit is per route and window, and the test class shares
one factory: each theory case uses a different route, so the cases do not
spend each other's allowance.

### Test the security headers on every kind of response

**Also seen in.** ProductionHeadersTests (HSTS and a configured policy)

**When you want this.** The security headers must be on API answers, error
answers, the page and static files alike, and HSTS only in Production.

**The shape.** A theory over an API route, a protected route, an unknown API
route, the root page, an app route, a static file and a missing file asserts
each header; a refused request carries them too. A helper reads a header from
either the response or the content headers. Development sends no HSTS; the
Production factory proves it is sent - but only for a real-looking host name,
because HSTS is never sent for localhost.

**Code.**

The policy the tests expect is spelled out once in the test class:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/SecurityHeadersTests.cs
    private const string DefaultPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/SecurityHeadersTests.cs
    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/auth/me")]
    [InlineData("/api/no-such-route")]
    [InlineData("/")]
    [InlineData("/app/time")]
    [InlineData("/styles.css")]
    [InlineData("/missing.png")]
    public async Task every_response_carries_the_security_headers(string path)
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync(path);

        //Assert
        Header(response, "X-Content-Type-Options").Should().Be("nosniff");
        Header(response, "X-Frame-Options").Should().Be("DENY");
        Header(response, "Referrer-Policy").Should().Be("no-referrer");
        Header(response, "Content-Security-Policy").Should().Be(DefaultPolicy);
    }

```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/SecurityHeadersTests.cs
    [Fact]
    public async Task error_responses_carry_them_too()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.PostAsync("/api/clients", new { }, withRequestedWith: false);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Header(response, "X-Frame-Options").Should().Be("DENY");
    }

    [Fact]
    public async Task development_sends_no_hsts()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync("/api/health");

        //Assert
        response.Headers.Contains("Strict-Transport-Security").Should().BeFalse();
    }

    internal static string Header(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out var values) ? values.Single()
            : response.Content.Headers.TryGetValues(name, out var contentValues) ? contentValues.Single() : null;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/ProductionHeadersTests.cs
    [Fact]
    public async Task production_sends_hsts_on_https()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        //HSTS is never sent for localhost, so ask for a real-looking host name.
        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://worksite.example/api/health"));

        //Assert
        SecurityHeadersTests.Header(response, "Strict-Transport-Security").Should().StartWith("max-age=");
    }

    [Fact]
    public async Task the_content_security_policy_comes_from_configuration()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.GetAsync("/api/health");

        //Assert
        SecurityHeadersTests.Header(response, "Content-Security-Policy").Should().Be(ProductionApiFactory.ContentSecurityPolicy);
    }
```

**Watch for.**
- The policy the test expects is WorkSite's own: its `appsettings.json` and
  the backend's settings class hand it to the platform's options. It allows
  `'wasm-unsafe-eval'`, which lets the browser compile the WebAssembly, and
  forbids inline styles (`style-src 'self'`), which is why WorkSite's pages
  use no inline style attributes. A deployment can replace it from
  configuration (`Security:ContentSecurityPolicy`), as the Production factory
  does.
- The missing file (`/missing.png`) and the unknown API route are in the
  theory on purpose: a 404 must carry the headers as well.

**See also.** "Vary the backend's configuration per test class with small
factory subclasses" (the Production factory); "Test the request marker:
missing, wrong, and that a refused request changed nothing".

## Hubs

### Test SignalR hubs over the test server's WebSocket without a client package

**When you want this.** Hub tests that go through the real pipeline - the
Origin check, cookie authentication, the hub - exactly as a browser
connects, without referencing a SignalR client package.

**The shape.** `HubTestConnection` opens the test server's WebSocket client
with an `Origin` header and the signed-in client's cookies for the hub's
path, sends the JSON protocol handshake, and runs a read loop that splits
frames on the record separator (`\u001e`) and dispatches by message type:
invocations (1) go to a channel per message name, stream items (2) to a
list per stream, completions (3) to a waiting task. The test API is
`InvokeAsync`, `NextAsync(name, timeout)`, `StaysSilentAsync`,
`StartStreamAsync`, `ItemsOf`, `CompletionOfAsync` and `CancelStreamAsync`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/HubTestConnection.cs
    public static async Task<HubTestConnection> ConnectAsync(WorkSiteApiFactory factory, string path, ApiClient signedInAs = null,
        string origin = "https://localhost")
    {
        var client = factory.Server.CreateWebSocketClient();
        var cookies = signedInAs?.CookieHeader(path);
        client.ConfigureRequest = request =>
        {
            if (origin != null)
            {
                request.Headers.Origin = origin;
            }

            if (cookies != null)
            {
                request.Headers.Cookie = cookies;
            }
        };
        var socket = await client.ConnectAsync(new Uri("wss://localhost" + path), TestContext.Current.CancellationToken);
        var connection = new HubTestConnection(socket);
        try
        {
            await connection.SendTextAsync("{\"protocol\":\"json\",\"version\":1}");
            var answer = await connection._handshake.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            if (answer.TryGetProperty("error", out var error))
            {
                throw new HubTestException(error.GetString());
            }
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        return connection;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/HubTestConnection.cs
    public async Task<JsonElement> InvokeAsync(string target, params object[] arguments)
    {
        var id = Interlocked.Increment(ref _nextId).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _completions[id] = completion;
        await SendAsync(new { type = 1, invocationId = id, target, arguments });
        return await completion.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
    }
```

A test with two tabs of one user, one invocation and two pushed messages:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/TimerHubTests.cs
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var projectId = await NewProjectAsync(client, "Site build");
        await using var firstTab = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/timer", client);
        await using var secondTab = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/timer", client);

        //Act
        var state = await firstTab.InvokeAsync("Start", projectId, "  Laying foundations  ");
        var seenElsewhere = await secondTab.NextAsync("TimerChanged", TimeSpan.FromSeconds(5));
        var tick = await secondTab.NextAsync("Tick", TimeSpan.FromSeconds(5));
```

A streamed method, then its items:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ReportProgressHubTests.cs
        //Act
        var stream = await connection.StartStreamAsync("Generate", "2026-11-01", "2026-11-30");
        await connection.CompletionOfAsync(stream);

        //Assert
        var items = connection.ItemsOf(stream);
        items.Select(i => i.GetProperty("percent").GetInt32()).Should().Equal(10, 20, 30, 40, 50, 60, 70, 80, 90, 100);
```

**Watch for.**
- SignalR answers the handshake just BEFORE it adds the connection to the
  hub's connections, so a broadcast sent at that moment may miss it; a hub
  method called after `ConnectAsync` returns is always handled after the
  adding (the class's own comment).
- A hub error arrives wrapped as "... HubException: the message";
  `Sentence` keeps what follows the marker, as the frontend's SignalR client
  does, so tests assert the sentence a page would show.
- Message arguments are checked as JSON (`GetProperty("isRunning")`), which
  pins the camelCase names and the enum representation the frontend
  receives: the changes hub sends `"Client"`/`"Created"` as strings, the
  notifications hub its kind as a number.
- Logic that does not need a connection is tested directly: the clock hub's
  `WorldClock.At(instant)` is a static function the test calls with a fixed
  summer instant to check the three cities' times and offsets.

**See also.** "Test hub handling natively with the fake hub" in
BLUEPRINTS-Testing-BuildProgramAndFrontend.md (the frontend side: the
generated hub types against the shared crate's fake hub); "Test a hub's
bookkeeping classes without a connection".

### Test the hubs' Origin and sign-in rules

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/SessionHubTests.cs
(a signed-out session tells the other pages of the same session)

**When you want this.** Proving the two protections every platform hub relies
on: requests below `/api/hubs` from another origin are refused (a browser
does not apply the same-origin policy to WebSockets), and signed-in hubs
refuse visitors and ended sessions.

**The shape.** The negotiate call (`POST <hub>/negotiate?negotiateVersion=1`)
is an ordinary HTTP request, so most cases are `[Theory]` rows over hub
paths and origins checked with `ShouldBeProblemAsync`. The WebSocket
handshake from a foreign origin, or a visitor's handshake to a signed-in hub,
is checked with `HubTestConnection`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/HubOriginTests.cs
    [Theory]
    [InlineData("/api/hubs/clock", "https://evil.example")]
    [InlineData("/api/hubs/clock", "http://localhost")]
    [InlineData("/api/hubs/clock", "https://localhost:444")]
    [InlineData("/api/hubs/clock", null)]
    [InlineData("/api/hubs/timer", "https://evil.example")]
    [InlineData("/api/hubs/timer", null)]
    [InlineData("/api/hubs/session", "null")]
    public async Task every_hub_refuses_a_connection_that_does_not_come_from_the_site(string hubPath, string origin)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.SendAsync(Negotiate(hubPath, origin), withRequestedWith: true);

        //Assert
        await ProblemAssertions.ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "forbidden_origin");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/HubOriginTests.cs
    [Fact]
    public async Task the_negotiate_call_also_needs_the_requested_with_header()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.SendAsync(Negotiate("/api/hubs/clock", "https://localhost"));

        //Assert
        await ProblemAssertions.ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "missing_request_header");
    }
```

**Watch for.**
- A different scheme (`http://localhost`), a different port, no Origin at
  all and the literal `"null"` origin are all refused.
- A signed-in hub answers a visitor's negotiate with an EMPTY 401, like the
  REST API.
- `HubAuthenticationTests` replays a signed-out session's cookies on a fresh
  client to prove the hub checks that the session is still live, not just
  that the token is well formed.

**See also.** "Test which hubs need a session at the negotiate request" (the
sign-in rules in full).

### Test which hubs need a session at the negotiate request

**Also seen in.** HubOriginTests (the Origin rules)

**When you want this.** Hubs that need a session must refuse a visitor before
any socket opens, and accept the session cookies a browser sends.

**The shape.** A plain HTTP POST to `<hub>/negotiate?negotiateVersion=1` with
an Origin header is the first request a SignalR client makes; a theory over the
signed-in hubs asserts an empty 401 for a visitor and 200 with cookies. Cookies
saved before a logout are refused after it. A WebSocket handshake as a visitor
fails outright.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/HubAuthenticationTests.cs
    private static HttpRequestMessage Negotiate(string hubPath)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, hubPath + "/negotiate?negotiateVersion=1");
        request.Headers.Add("Origin", "https://localhost");
        return request;
    }

    [Theory]
    [InlineData("/api/hubs/timer")]
    [InlineData("/api/hubs/changes")]
    [InlineData("/api/hubs/notifications")]
    [InlineData("/api/hubs/report-progress")]
    [InlineData("/api/hubs/project-feed")]
    [InlineData("/api/hubs/session")]
    public async Task a_signed_in_hub_answers_an_empty_401_to_a_visitor(string hubPath)
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.SendAsync(Negotiate(hubPath), withRequestedWith: true);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/api/hubs/timer")]
    [InlineData("/api/hubs/changes")]
    [InlineData("/api/hubs/notifications")]
    [InlineData("/api/hubs/report-progress")]
    [InlineData("/api/hubs/project-feed")]
    [InlineData("/api/hubs/session")]
    public async Task a_signed_in_hub_accepts_the_session_cookies(string hubPath)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);

        //Act
        var response = await client.SendAsync(Negotiate(hubPath), withRequestedWith: true);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/HubAuthenticationTests.cs
    [Fact]
    public async Task a_signed_in_hub_stops_accepting_a_session_that_has_signed_out()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var cookies = client.CookieHeader("/api/hubs/timer");
        (await client.PostAsync("/api/auth/logout")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var request = Negotiate("/api/hubs/timer");
        request.Headers.Add("Cookie", cookies);
        using var anonymous = _factory.CreateApiClient();

        //Act
        var response = await anonymous.SendAsync(request, withRequestedWith: true);

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
```

**Watch for.** The refused WebSocket handshake surfaces from the test server's
WebSocket client as an `InvalidOperationException`, not as a
`HubTestException`; the test asserts that type.

**See also.** "Test SignalR hubs over the test server's WebSocket without
a client package" (HubTestConnection itself); "Test the hubs' Origin and
sign-in rules".

### Test a hub method's refusal as the sentence the user will see

**Also seen in.** TimerHubTests, ProjectFeedHubTests, ReportProgressHubTests

**When you want this.** A hub method refuses bad input with a HubException
whose message the frontend shows as it is.

**The shape.** Invoke through the test connection inside a `Func<Task>`,
assert `ThrowAsync<HubTestException>()` and compare `.Which.Message` with the
exact sentence. The test connection strips SignalR's "An unexpected error
occurred invoking ..." wrapper the same way the frontend's client does, so the
test sees what the user sees.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/EstimatorHubTests.cs
    [Fact]
    public async Task Estimate_multiplies_hours_by_rate()
    {
        //Arrange
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/estimator");

        //Act
        var estimate = await connection.InvokeAsync("Estimate", 7.5m, 120m);

        //Assert
        estimate.GetProperty("hours").GetDecimal().Should().Be(7.5m);
        estimate.GetProperty("rate").GetDecimal().Should().Be(120m);
        estimate.GetProperty("amount").GetDecimal().Should().Be(900m);
        estimate.GetProperty("weeklyAmount").GetDecimal().Should().Be(4500m);
    }

    [Theory]
    [InlineData(0, 100, "Hours must be more than 0 and at most 24.")]
    [InlineData(24.5, 100, "Hours must be more than 0 and at most 24.")]
    [InlineData(8, -1, "The rate must be between 0 and 10,000.")]
    [InlineData(8, 10001, "The rate must be between 0 and 10,000.")]
    public async Task Estimate_answers_out_of_range_input_with_a_sentence_fit_to_show(double hours, double rate, string expected)
    {
        //Arrange
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/estimator");

        //Act
        Func<Task> act = () => connection.InvokeAsync("Estimate", hours, rate);

        //Assert
        (await act.Should().ThrowAsync<HubTestException>()).Which.Message.Should().Be(expected);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/HubTestConnection.cs
    /// <summary>
    /// SignalR wraps a <c>HubException</c>'s message as "An unexpected error occurred invoking
    /// 'X' on the server. HubException: the message". The frontend's SignalR client keeps what
    /// follows the marker, and so does this.
    /// </summary>
    internal static string Sentence(string error)
    {
        const string marker = " HubException: ";
        var at = error == null ? -1 : error.IndexOf(marker, StringComparison.Ordinal);
        return at < 0 ? error : error.Substring(at + marker.Length).Trim();
    }
```

**Watch for.** The theory passes doubles (`7.5`, `24.5`) because attribute
arguments must be constants; the hub receives them as JSON numbers, which is
all the wire carries.

**See also.** "Assert that a hub method refuses with a message fit to show" in
BLUEPRINTS-Testing-ControllersHubsAndSeams.md (the same rule in a unit test
with mocks); "Test hub handling natively with the fake hub" in
BLUEPRINTS-Testing-BuildProgramAndFrontend.md (the page side of the same
sentence).

### Test that a REST action is announced on a hub, and only to its owner

**Also seen in.** SessionHubTests (logout ends the other pages of the session)

**When you want this.** Changes made over REST are pushed to the user's open
pages; another user and a refused change must hear nothing.

**The shape.** Connect a hub connection with the user's cookies, act over REST
with the same client, and wait for the next message by name with a timeout.
For the negative cases, `StaysSilentAsync(name, period)` returns true when no
such message arrives in the period.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ChangesHubTests.cs
    [Fact]
    public async Task creating_changing_and_deleting_a_client_tells_the_users_connections()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/changes", client);

        //Act
        var clientId = await TestUsers.CreateClientAsync(client, "Notice Co");
        var created = await connection.NextAsync("Changed", TimeSpan.FromSeconds(5));
        await client.PutAsync("/api/clients/" + clientId, new { name = "Notice Co 2", contactName = "", contactEmail = "", notes = "", color = "teal" });
        var updated = await connection.NextAsync("Changed", TimeSpan.FromSeconds(5));
        (await client.DeleteAsync("/api/clients/" + clientId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var deleted = await connection.NextAsync("Changed", TimeSpan.FromSeconds(5));

        //Assert
        created[0].GetProperty("entity").GetString().Should().Be("Client");
        created[0].GetProperty("kind").GetString().Should().Be("Created");
        created[0].GetProperty("id").GetString().Should().Be(clientId);
        updated[0].GetProperty("kind").GetString().Should().Be("Updated");
        deleted[0].GetProperty("kind").GetString().Should().Be("Deleted");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ChangesHubTests.cs
    [Fact]
    public async Task one_users_changes_are_not_announced_to_another_user()
    {
        //Arrange
        using var writer = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(writer);
        using var bystander = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(bystander);
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/changes", bystander);

        //Act
        await TestUsers.CreateClientAsync(writer);

        //Assert
        (await connection.StaysSilentAsync("Changed", TimeSpan.FromSeconds(1.5))).Should().BeTrue();
    }

    [Fact]
    public async Task a_refused_change_is_not_announced()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/changes", client);

        //Act
        var response = await client.PostAsync("/api/clients", new { name = "", contactName = "", contactEmail = "", notes = "", color = "teal" });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await connection.StaysSilentAsync("Changed", TimeSpan.FromSeconds(1.5))).Should().BeTrue();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/HubTestConnection.cs
    /// <summary>True when no message with a given name arrives within a period.</summary>
    /// <param name="target">The message name.</param>
    /// <param name="period">How long to watch.</param>
    /// <returns>Whether the period passed in silence.</returns>
    public async Task<bool> StaysSilentAsync(string target, TimeSpan period)
    {
        try
        {
            await NextAsync(target, period);
            return false;
        }
        catch (TimeoutException)
        {
            return true;
        }
    }
```

**Watch for.** A silence test costs its whole period (1.5 s here) every run;
keep the period short and the number of such tests small.

### Send from the server side in a test through the hub context, and resend until heard

**Also seen in.** ProjectFeedHubTests (a group send)

**When you want this.** The message under test is normally sent by a
background ticker on its own schedule; the test wants to send one now and
check what arrives.

**The shape.** Take the typed `IHubContext<THub, TClient>` from the factory's
`Services` and send through `Clients.All` or `Clients.Group(...)`. The message
values come from the same public static builder the ticker uses
(`NotificationTicker.Reminder`, `ProjectFeedTicker.Invent`). For an all-clients
send, the test repeats the send until its connection hears it, skipping the
ticker's own messages, because the server answers the handshake just before
it adds the connection.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/NotificationsHubTests.cs
    [Fact]
    public async Task a_reminder_reaches_a_signed_in_connection_with_its_kind_as_a_number()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/notifications", client);
        var hub = _factory.Services.GetRequiredService<IHubContext<NotificationsHub, INotificationsClient>>();
        var sent = NotificationTicker.Reminder(1, new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero));

        //Act
        var received = await NotifyUntilHeardAsync(hub, connection, sent);

        //Assert
        received[0].GetProperty("id").GetString().Should().Be(sent.Id.ToString());
        received[0].GetProperty("kind").GetInt32().Should().Be((int)NotificationKind.Warning);
        received[0].GetProperty("message").GetString().Should().Be("The Northwind invoice is due on Friday.");
        received[0].GetProperty("sentAt").GetString().Should().StartWith("2026-11-18T10:00:00");
    }

    [Fact]
    public void Reminder_cycles_through_the_made_up_reminders()
    {
        //Arrange
        var at = new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

        //Act
        var reminders = Enumerable.Range(0, 12).Select(i => NotificationTicker.Reminder(i, at)).ToList();

        //Assert
        reminders.Select(r => r.Message).Distinct().Count().Should().Be(6);
        reminders[0].Message.Should().Be(reminders[6].Message);
        reminders.Select(r => r.Id).Distinct().Count().Should().Be(12);
        reminders.Select(r => r.Kind).Distinct().Should().BeEquivalentTo(new[] { NotificationKind.Info, NotificationKind.Warning, NotificationKind.Success });
        NotificationTicker.Reminder(-1, at).Message.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// Sends a notification to all connections until the test connection hears it (for up to 5 s),
    /// and returns the arguments of the message that carries it. SignalR answers the handshake just
    /// before it adds the connection to the hub's connections, and this hub has no method whose
    /// answer would prove the adding, so a single send can reach nobody - on a slow machine it
    /// always did. A reminder of the app's own ticker that arrives meanwhile is passed over.
    /// </summary>
    private static async Task<JsonElement[]> NotifyUntilHeardAsync(IHubContext<NotificationsHub, INotificationsClient> hub,
        HubTestConnection connection, Notification sent)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (true)
        {
            await hub.Clients.All.Notify(sent);
            try
            {
                while (true)
                {
                    var received = await connection.NextAsync("Notify", TimeSpan.FromMilliseconds(200));
                    if (received[0].GetProperty("id").GetString() == sent.Id.ToString())
                    {
                        return received;
                    }
                }
            }
            catch (TimeoutException) when (DateTime.UtcNow < deadline)
            {
                //Not heard yet: send again.
            }
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ProjectFeedHubTests.cs
    private Task SendAsync(string projectId, string projectName)
    {
        var hub = _factory.Services.GetRequiredService<IHubContext<ProjectFeedHub, IProjectFeedClient>>();
        var id = Guid.Parse(projectId);
        return hub.Clients.Group(ProjectFeedGroups.GroupOf(id))
            .Activity(ProjectFeedTicker.Invent(id, projectName, new Random(3), new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task a_connection_hears_only_the_feeds_it_joined_and_stops_when_it_leaves()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client);
        var joined = await TestUsers.CreateProjectAsync(client, clientId, "Joined");
        var ignored = await TestUsers.CreateProjectAsync(client, clientId, "Ignored");
        await using var connection = await HubTestConnection.ConnectAsync(_factory, "/api/hubs/project-feed", client);
        await connection.InvokeAsync("Join", joined);

        //Act
        await SendAsync(ignored, "Ignored");
        await SendAsync(joined, "Joined");
        var heard = await connection.NextAsync("Activity", TimeSpan.FromSeconds(5));
        await connection.InvokeAsync("Leave", joined);
        await SendAsync(joined, "Joined");

        //Assert
        heard[0].GetProperty("projectId").GetString().Should().Be(joined);
        heard[0].GetProperty("projectName").GetString().Should().Be("Joined");
        heard[0].GetProperty("person").GetString().Should().NotBeNullOrEmpty();
        heard[0].GetProperty("text").GetString().Should().StartWith("logged ");
        (await connection.StaysSilentAsync("Activity", TimeSpan.FromSeconds(1.5))).Should().BeTrue();
    }
```

**Watch for.** ProjectFeedHubTests needs no resend loop: its connection calls
`Join` first, and a hub method call made after the handshake is always handled
after the connection was added (HubTestConnection.ConnectAsync's doc comment).

**See also.** "Build hub messages in public static methods tests can call".

### Test a hub's bookkeeping classes without a connection

**Also seen in.** ClockHubTests (`WorldClock.At`), ActivityHubTests
(`ActivityFeed`)

**When you want this.** A hub keeps state about connections (who is in which
session, who listens to which group): the rules are easier to prove on the
plain class than through sockets.

**The shape.** The hub's helper classes are public and need nothing from
SignalR; a `[Fact]` builds one, feeds it connection ids and Guids, and asserts
the answers. These facts sit in the same test class as the connection tests of
that hub.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/SessionHubTests.cs
    [Fact]
    public void OfSession_and_OfUserExcept_pick_the_right_connections()
    {
        //Arrange
        var connections = new SessionConnections();
        var user = Guid.NewGuid();
        var laptop = Guid.NewGuid();
        var phone = Guid.NewGuid();
        connections.Add("laptop-1", user, laptop);
        connections.Add("laptop-2", user, laptop);
        connections.Add("phone-1", user, phone);
        connections.Add("stranger", Guid.NewGuid(), Guid.NewGuid());

        //Act
        connections.Remove("laptop-2");

        //Assert
        connections.OfSession(laptop).Should().Equal("laptop-1");
        connections.OfUserExcept(user, laptop).Should().Equal("phone-1");
        connections.OfUserExcept(user, Guid.NewGuid()).Should().BeEquivalentTo(new[] { "laptop-1", "phone-1" });
    }

    [Fact]
    public void IdOf_writes_a_user_id_the_way_signalr_addresses_users()
    {
        //Arrange
        var userId = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

        //Assert
        HubUserIdProvider.IdOf(userId).Should().Be("0f8fad5b-d9cb-469f-a165-70867728950e");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ProjectFeedHubTests.cs
    [Fact]
    public void Listened_names_each_project_that_still_has_a_listener()
    {
        //Arrange
        var groups = new ProjectFeedGroups();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        groups.Join("a", first, "First");
        groups.Join("b", first, "First");
        groups.Join("b", second, "Second");

        //Act
        groups.Leave("a", first);
        var afterLeave = groups.Listened().OrderBy(p => p.ProjectName).ToList();
        groups.Disconnected("b");

        //Assert
        afterLeave.Select(p => p.ProjectName).Should().Equal("First", "Second");
        groups.Listened().Should().BeEmpty();
        ProjectFeedGroups.GroupOf(first).Should().Be("project:" + first.ToString("N"));
    }
```

## Time and randomness

### Hand time and randomness to the code under test

**Also seen in.** GoddessTempleDiscovery JournalShelf (`Func<DateTimeOffset>`
clock); WorkSite `WorldClock.At(DateTimeOffset)`,
`NotificationTicker.Reminder(i, at)`, `ProjectFeedTicker.Invent(..., Random,
DateTimeOffset)`, DemoDataSeeder (`Today` in the request); the dashboard's
`today` parameter; PlotterDemo WeatherStation (readings as a function of their
number)

**When you want this.** A class takes its starting values from the clock and
moves them at random; a test needs exact figures and repeatable runs.

**The shape.** Two constructors: the one the service container uses takes
`TimeProvider` (registered by the backend) and makes its own `Random`; the
other takes the instant and the `Random` directly, and the tests call it with
a fixed date and a seeded `Random`. Every value then follows from the inputs,
so a test can assert an exact number and a loop of two hundred steps is the
same every run.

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
        _random = random;
        var minutes = (int)now.TimeOfDay.TotalMinutes;
        _hours = Math.Round(120m + (minutes * 1.85m), 2);
        _entries = 60 + (minutes * 2 / 3);
        _people = 40 + (minutes % 37);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ActivityHubTests.cs
    [Fact]
    public void Advance_never_takes_hours_or_entries_back()
    {
        //Arrange
        var feed = new ActivityFeed(new DateTimeOffset(2026, 11, 18, 9, 30, 0, TimeSpan.Zero), new Random(7));
        var previous = feed.Current;

        //Act + Assert
        for (var i = 0; i < 200; i++)
        {
            var next = feed.Advance();
            next.HoursLoggedToday.Should().BeGreaterThan(previous.HoursLoggedToday);
            next.EntriesToday.Should().BeGreaterThan(previous.EntriesToday);
            next.PeopleTrackingNow.Should().BeInRange(12, 180);
            previous = next;
        }
    }

    [Fact]
    public void Current_does_not_move_the_figures()
    {
        //Arrange
        var feed = new ActivityFeed(new DateTimeOffset(2026, 11, 18, 9, 30, 0, TimeSpan.Zero), new Random(7));

        //Assert
        feed.Current.HoursLoggedToday.Should().Be(feed.Current.HoursLoggedToday);
        feed.Current.EntriesToday.Should().Be(60 + (570 * 2 / 3));
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Hubs/ProjectFeedHubTests.cs
    [Fact]
    public void Invent_makes_up_quarter_hours_for_a_named_person()
    {
        //Arrange
        var projectId = Guid.NewGuid();

        //Act
        var activity = ProjectFeedTicker.Invent(projectId, "Site build", new Random(11), new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero));

        //Assert
        activity.ProjectId.Should().Be(projectId);
        activity.ProjectName.Should().Be("Site build");
        activity.Hours.Should().BeInRange(0.25m, 4m);
        (activity.Hours % 0.25m).Should().Be(0m);
        activity.Text.Should().Be(FormattableString.Invariant($"logged {activity.Hours:0.##} h"));
        activity.At.Should().Be(new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc));
    }
```

The clock-function form, where a test moves time by changing a field:

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/GoddessTempleDiscovery/backend/GoddessTempleDiscovery.Api/Journal/JournalShelf.cs
    /// <summary>Makes the shelf (the clock is the system's).</summary>
    public JournalShelf()
        : this(() => DateTimeOffset.UtcNow)
    {
    }

    /// <summary>Makes the shelf with a clock of its own (for tests).</summary>
    /// <param name="now">The clock.</param>
    public JournalShelf(Func<DateTimeOffset> now)
    {
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }
```

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/GoddessTempleDiscovery/tests/GoddessTempleDiscovery.Api.Tests/JournalShelfTests.cs
    [Fact]
    public void Find_gives_nothing_for_an_unknown_id_or_after_the_journal_is_given_up()
    {
        //Arrange
        var shelf = Shelf();
        var (id, _) = shelf.Build(Record(), TestContext.Current.CancellationToken);

        //Act
        _now += JournalShelf.KeptFor;

        //Assert
        shelf.Find(id).Should().BeNull();
        shelf.Find("no-such-id").Should().BeNull();
        shelf.Find(null).Should().BeNull();
    }
```

**Watch for.**
- `feed.Current.EntriesToday.Should().Be(60 + (570 * 2 / 3))` restates the
  formula with the test's instant (09:30 is 570 minutes); a test that must not
  restate the code asserts relations instead (never goes back, stays in range).
- Inside one class the seam is the second constructor or a function. Across
  the whole backend in the API tests, the seam is the registered
  `TimeProvider` itself: the test host replaces it with WorkSite's
  `TestClock`, which fixes the server's date but still runs at real speed. At
  the API level, an optional `today` parameter lets the caller name the date
  outright.

**See also.** "Fix the server's date in tests with a clock the test host
supplies"; "Test an action that depends on today's date by letting the caller
pass the date"; "Test a stateful service by handing it a clock you move by
hand" in the CodeBrix.WebPlatform.GameEngine blueprints
(BLUEPRINTS-TestingGames-RulesAndBackendTests.md).

### Build hub messages in public static methods tests can call

**Also seen in.** `backend/tests/WorkSite.Api.Tests/Hubs/NotificationsHubTests.cs`,
`ProjectFeedHubTests.cs`, `ActivityHubTests.cs` (the tests that call these
methods)

**When you want this.** A background sender's message content (which
reminder, what made-up activity) should be testable without starting the
sender or waiting for it.

**The shape.** The sender's message builder is a public static method that
takes everything it needs - a number, a `Random`, an instant. A shared-state
class has a second constructor that takes the instant and the `Random`
instead of reading the clock.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/NotificationTicker.cs
    /// <summary>The reminder with a given number (the reminders repeat).</summary>
    /// <param name="number">Any number.</param>
    /// <param name="sentAt">When it is sent.</param>
    /// <returns>The reminder.</returns>
    public static Notification Reminder(int number, DateTimeOffset sentAt)
    {
        var (kind, message) = Reminders[(int)((uint)number % (uint)Reminders.Length)];
        return new Notification { Id = Guid.CreateVersion7(), Kind = kind, Message = message, SentAt = sentAt.UtcDateTime };
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Hubs/ProjectFeedTicker.cs
    /// <summary>A made-up piece of activity on a project.</summary>
    /// <param name="projectId">The project.</param>
    /// <param name="projectName">The project's name.</param>
    /// <param name="random">The source of the made-up values.</param>
    /// <param name="at">When it happened.</param>
    /// <returns>The activity.</returns>
    public static ProjectActivity Invent(Guid projectId, string projectName, Random random, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(random);
        var hours = random.Next(1, 17) * 0.25m;
        return new ProjectActivity
        {
            ProjectId = projectId,
            ProjectName = projectName,
            Person = People[random.Next(People.Length)],
            Text = FormattableString.Invariant($"logged {hours:0.##} h"),
            Hours = hours,
            At = at.UtcDateTime,
        };
    }
```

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
        _random = random;
        var minutes = (int)now.TimeOfDay.TotalMinutes;
        _hours = Math.Round(120m + (minutes * 1.85m), 2);
        _entries = 60 + (minutes * 2 / 3);
        _people = 40 + (minutes % 37);
    }
```

**Watch for.** The constructor the service container calls takes the
application's registered `TimeProvider`, not `DateTimeOffset.UtcNow`, so in
the API tests even the feed's starting values follow the test host's clock.

**See also.** "Hand time and randomness to the code under test" (the tests
that use these seams); "Send from the server side in a test through the hub
context, and resend until heard" (a test that sends a built message).
