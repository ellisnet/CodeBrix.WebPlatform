# CodeBrix.WebPlatform Blueprints: Testing: documents, caches, content and budgets

These recipes test what a CodeBrix.WebPlatform backend produces and what an
application ships, rather than one class's logic. The first group reads
generated downloads back - a zip archive end to end and its builder on its
own, a PDF's page count, metadata, fonts and bookmarks, a workbook's sheets,
types, styles and formulas - and proves that every download needs sign-in and
holds only the user's own data. The second runs a report cache against a real
Redis server: a throw-away container started through CodeBrix.Docker, the
cache's commands and expiry with a key prefix per test, caching end to end
through the real pipeline, and publish/subscribe delivery order.

The rest are guards that run as ordinary unit tests over files: embedded
content compared with its source folder, required texts found by walking the
contract classes, links and keys checked against the frontend's own Rust
source, wording rules applied to every content string and string literal, a
stated fact recomputed by the calculator a tool shares with the test, theme
tokens held equal to a Rust palette, every scene held to the model files it
names, stills and fonts checked against their lists and licenses, GPU packages
kept out of the backend, and budgets for what a scene and a page may download,
with a browser run that shows which pieces are really fetched. Reach for this
file when you add a generated document, put a cache behind an action, or want
a test to fail the moment content, assets or download size drift from what the
code expects.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Test a zip download end to end and a zip builder on its own](#test-a-zip-download-end-to-end-and-a-zip-builder-on-its-own)
- [Test a generated PDF: page count, metadata, fonts and bookmarks](#test-a-generated-pdf-page-count-metadata-fonts-and-bookmarks)
- [Test a workbook download by reading it back with FreePPlus](#test-a-workbook-download-by-reading-it-back-with-freepplus)
- [Prove every generated download needs sign-in and holds only the user's own data](#prove-every-generated-download-needs-sign-in-and-holds-only-the-users-own-data)
- [Start a throw-away Redis container for tests through CodeBrix.Docker](#start-a-throw-away-redis-container-for-tests-through-codebrixdocker)
- [Test the cache against a real Redis server with a key prefix per test](#test-the-cache-against-a-real-redis-server-with-a-key-prefix-per-test)
- [Test caching end to end through the real pipeline](#test-caching-end-to-end-through-the-real-pipeline)
- [Test publish/subscribe delivery order on a real server](#test-publishsubscribe-delivery-order-on-a-real-server)
- [Prove the embedded content is the source folder, and that a typo fails](#prove-the-embedded-content-is-the-source-folder-and-that-a-typo-fails)
- [Check that every required text is present by walking the contract classes](#check-that-every-required-text-is-present-by-walking-the-contract-classes)
- [Check the content's links and keys against the frontend's own Rust source](#check-the-contents-links-and-keys-against-the-frontends-own-rust-source)
- [Apply wording rules to every content string and every string literal of the frontends](#apply-wording-rules-to-every-content-string-and-every-string-literal-of-the-frontends)
- [Compute a stated fact from the data with one calculator a tool and a test share](#compute-a-stated-fact-from-the-data-with-one-calculator-a-tool-and-a-test-share)
- [Test that the theme tokens and the Rust palette agree](#test-that-the-theme-tokens-and-the-rust-palette-agree)
- [Test every scene of the catalogue against the model files it names](#test-every-scene-of-the-catalogue-against-the-model-files-it-names)
- [Test that every scene has its stills and that each list and its folder agree](#test-that-every-scene-has-its-stills-and-that-each-list-and-its-folder-agree)
- [Test the page fonts: every face the theme names exists and every folder carries its license](#test-the-page-fonts-every-face-the-theme-names-exists-and-every-folder-carries-its-license)
- [Keep GPU packages out of the backend with a test](#keep-gpu-packages-out-of-the-backend-with-a-test)
- [Keep each scene within size, instance and triangle budgets in a test](#keep-each-scene-within-size-instance-and-triangle-budgets-in-a-test)
- [Guard the light page and the loader table with source tests](#guard-the-light-page-and-the-loader-table-with-source-tests)
- [Check in a browser which pieces a page downloads, with and without WebGPU](#check-in-a-browser-which-pieces-a-page-downloads-with-and-without-webgpu)

## Related blueprints

- [BLUEPRINTS-BackendGeneratedDocuments.md](BLUEPRINTS-BackendGeneratedDocuments.md) - building the zip, PDF and workbook downloads these tests read back
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - the Redis cache, its keys and expiry
- [BLUEPRINTS-Testing-MockingBasics.md](BLUEPRINTS-Testing-MockingBasics.md) - what the cache does when Redis fails, tested with mocks
- [BLUEPRINTS-Testing-DatabaseContainers.md](BLUEPRINTS-Testing-DatabaseContainers.md) - the PostgreSQL test container the Redis one mirrors
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - the download budgets of built applications
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - the lazily loaded pieces the budget and browser checks guard
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## Generated documents

### Test a zip download end to end and a zip builder on its own

**When you want this.** Every archive action: the test reads the archive back
and checks names and contents, so a change to the CSV or to the entry names is
caught.

**The shape.** An endpoint test signs a user up, creates its data over HTTP
(with `TestUsers`-style helpers like those of WorkSite's API tests), fetches
the archive and reads it sequentially with CodeBrix.Compression's
`ZipInputStream`. A unit test calls the builder directly, writing into a test
stream that behaves like a response body (cannot seek, refuses synchronous
writes). To see the real headers of a streamed answer the request is sent with
`HttpCompletionOption.ResponseHeadersRead`; with HttpClient's default the body
is read into memory first and `ContentLength` is then the buffered length.
`ShouldBePrivateAttachmentAsync` is a helper of the test project: it checks the
200 status, the content type, the attachment's file name and
`Cache-Control: no-store`, and returns the body's bytes (see "Keep one user's
generated file out of every cache" in BLUEPRINTS-SecurityAndAuth.md).

**Code.**

A small reader the document tests share:

```csharp
// Pattern
public static List<(string Name, string Text, bool Unicode)> ReadZip(byte[] zip)
{
    var entries = new List<(string, string, bool)>();
    using var input = new ZipInputStream(new MemoryStream(zip));
    ZipEntry entry;
    while ((entry = input.GetNextEntry()) != null)
    {
        using var text = new MemoryStream();
        input.CopyTo(text);
        entries.Add((entry.Name, Encoding.UTF8.GetString(text.ToArray()), entry.IsUnicodeText));
    }

    return entries;
}
```

```csharp
// Pattern
public async Task streamed_zip_is_the_same_archive_sent_without_a_length()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await SampleAsync(client);
    var built = DownloadAssertions.ReadZip(await (await client.GetAsync("/api/reports/export.zip?" + Range))
        .Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));

    using var raw = _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = WorkSiteApiFactory.BaseAddress,
        HandleCookies = false,
    });
    var path = "/api/reports/export-streamed.zip?" + Range;
    using var request = new HttpRequestMessage(HttpMethod.Get, path);
    request.Headers.Add("Cookie", client.CookieHeader("/api/reports/export-streamed.zip"));

    //Act
    // Headers first, as a browser reads them: HttpClient's default would buffer the body and count it.
    using var response = await raw.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

    //Assert
    response.Content.Headers.ContentLength.Should().BeNull();
    var zip = await response.ShouldBePrivateAttachmentAsync("application/zip", "worksite-report-2026-10-01-to-2026-11-30.zip");
    DownloadAssertions.ReadZip(zip).Should().Equal(built);
}
```

```csharp
// Pattern
/// <summary>A write-only stream that cannot seek and refuses synchronous writes, like a response body.</summary>
private sealed class ForwardOnlyStream : Stream
{
    private readonly MemoryStream _inner = new();

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public byte[] ToArray() => _inner.ToArray();

    public override void Flush() => throw new InvalidOperationException("Synchronous operations are disallowed.");
    public override Task FlushAsync(System.Threading.CancellationToken cancellationToken) => Task.CompletedTask;
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Synchronous operations are disallowed.");
    // ... WriteAsync overloads copy into the inner MemoryStream
}
```

**See also.** "Stream a zip archive into the response as it is made" and
"Build a zip archive in memory with the CodeBrix.Compression library" in
BLUEPRINTS-BackendGeneratedDocuments.md.

### Test a generated PDF: page count, metadata, fonts and bookmarks

**When you want this.** Every PDF builder. The PDF libraries offer no text
extraction (CodeBrix.PdfDocuments AGENT-README) and page content is
compressed, but the structure of the file is enough to catch most regressions.

**The shape.** Check the `%PDF-` signature; open the bytes with CodeBrix.PdfDocuments'
`PdfReader.Open(stream, PdfDocumentOpenMode.Import)` (read-only) and check
`PageCount` and `Info`; scan the file's `/BaseFont` entries to see which fonts
it embeds; for a CodeBrix.PdfDocCreate document, render the composed document
in the test and read `renderer.PageCount` and `renderer.PdfDocument.Outlines`.

**Code.**

```csharp
// Pattern
/// <summary>The font names a PDF embeds (its <c>/BaseFont</c> entries, subset tag removed).</summary>
/// <param name="pdf">The PDF's bytes.</param>
/// <returns>The distinct names.</returns>
public static List<string> PdfFontNames(byte[] pdf)
    => Regex.Matches(Encoding.Latin1.GetString(pdf), @"/BaseFont\s*/(?:[A-Z]{6}\+)?([^\s/\[\]<>()]+)")
        .Select(m => m.Groups[1].Value).Distinct().Order(StringComparer.Ordinal).ToList();
```

```csharp
// Pattern
public async Task timesheet_is_a_one_page_pdf_set_in_the_embedded_font()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await SampleAsync(client);

    //Act
    var response = await client.GetAsync("/api/reports/timesheet.pdf?" + Range);

    //Assert
    var pdf = await response.ShouldBePrivateAttachmentAsync("application/pdf", "worksite-timesheet-2026-10-01-to-2026-11-30.pdf");
    Encoding.ASCII.GetString(pdf, 0, 5).Should().Be("%PDF-");
    using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
    document.PageCount.Should().Be(1);
    document.Info.Title.Should().Be("Timesheet 2026-10-01 to 2026-11-30");
    document.Info.Author.Should().Be("Test Person");
    DownloadAssertions.PdfFontNames(pdf).Should().Equal("Roboto#20Regular", "Roboto,Bold");
}
```

```csharp
// Pattern
public void ReportPdf_breaks_a_long_entries_table_across_pages_and_outlines_the_headings()
{
    //Arrange
    var (summary, rows) = Sample(120);
    ReportFonts.Use();
    var renderer = new PdfDocumentRenderer(unicode: true) { Document = ReportPdf.Compose(summary, rows, "Ada Lovelace") };

    //Act
    renderer.RenderDocument();

    //Assert
    renderer.PageCount.Should().BeGreaterThan(1);
    renderer.PdfDocument.Outlines.Select(o => o.Title).Should().Equal("Time report");
    renderer.PdfDocument.Outlines[0].Outlines.Select(o => o.Title).Should().Equal("Totals by client", "Entries");
}
```

**Watch for.** Font object dictionaries are not compressed, so the `/BaseFont`
scan works on the saved bytes; page CONTENT is compressed by default
(`CompressContentStreams`), so searching the bytes for page text does not work.
`PageCount` on a fresh renderer throws: lay the document out first.

### Test a workbook download by reading it back with FreePPlus

**When you want this.** Every workbook action: open the answer as a package and
check sheets, heads, types, styles, widths and formulas.

**The shape.** `new ExcelPackage(new MemoryStream(bytes))`; sheets by name;
`Text` for what Excel shows, `GetValue<T>()` for typed values, `Value` for the
raw stored value, `Style` for formats; `Calculate()` before reading a formula's
result. The third row's description was typed as `=SUM(A1)`: the test proves it
reads back as that text, with no formula behind it.

**Code.**

```csharp
// Pattern
public async Task workbook_has_typed_cells_styled_heads_and_a_summary_formula()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await SampleAsync(client);

    //Act
    var response = await client.GetAsync("/api/reports/export.xlsx?" + Range);

    //Assert
    var xlsx = await response.ShouldBePrivateAttachmentAsync(
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "worksite-report-2026-10-01-to-2026-11-30.xlsx");
    using var package = new ExcelPackage(new MemoryStream(xlsx));
    package.Workbook.Worksheets.Select(s => s.Name).Should().Equal("Summary", "Entries");
    package.Workbook.Properties.Title.Should().Be("Time report 2026-10-01 to 2026-11-30");

    var entries = package.Workbook.Worksheets["Entries"];
    Enumerable.Range(1, 8).Select(c => entries.Cells[1, c].Text).Should()
        .Equal("Date", "Client", "Project", "Hours", "Billable", "Rate", "Amount", "Description");
    entries.Cells[1, 1].Style.Font.Bold.Should().BeTrue();
    entries.Cells[1, 1].Style.Fill.PatternType.Should().Be(ExcelFillStyle.Solid);
    entries.Cells[2, 1].GetValue<DateTime>().Should().Be(new DateTime(2026, 10, 30));
    entries.Cells[2, 1].Style.Numberformat.Format.Should().Be("yyyy-mm-dd");
    entries.Cells[2, 1].Text.Should().Be("2026-10-30");
    entries.Cells[2, 4].GetValue<decimal>().Should().Be(4m);
    entries.Cells[2, 5].Value.Should().Be(true);
    entries.Cells[2, 7].GetValue<decimal>().Should().Be(600m);
    entries.Cells[3, 7].Value.Should().BeNull();
    entries.Cells[3, 8].Value.Should().Be("=SUM(A1)");
    entries.Cells[3, 8].Formula.Should().BeEmpty();
    entries.AutoFilterAddress.Address.Should().Be("A1:H4");
    entries.Column(1).Width.Should().Be(12);
    entries.Column(8).Width.Should().BeInRange(20, 60);
    // ... the Summary sheet: see "Total a sheet with formulas Excel recalculates"
}
```

**Watch for.** A stored date reads back from `Value` as its serial number, not
a `DateTime`.

**See also.** "Build an Excel workbook with typed cells and number formats
using the FreePPlus library" and "Total a sheet with formulas Excel
recalculates" in BLUEPRINTS-BackendGeneratedDocuments.md; "Keep text that looks like a formula
as text in a workbook" in BLUEPRINTS-SecurityAndAuth.md.

### Prove every generated download needs sign-in and holds only the user's own data

**When you want this.** Each new download action: a signed-out request must get
the empty 401, and another user must never see the first user's rows.

**The shape.** Add the new addresses to the theory of routes that need sign-in
(WorkSite keeps one in `Security/AuthenticationRequiredTests.cs`); add one
isolation test that fetches the files as a second user; and assert in the build
program's tests that the backend mapper sees each action as a file that needs
sign-in.

**Code.**

The new rows of the sign-in theory:

```csharp
// Pattern
[InlineData("GET", "/api/reports/export.csv")]
[InlineData("GET", "/api/reports/export.zip")]
[InlineData("GET", "/api/reports/export-streamed.zip")]
[InlineData("GET", "/api/reports/timesheet.pdf")]
[InlineData("GET", "/api/reports/report.pdf")]
[InlineData("GET", "/api/reports/export.xlsx")]
```

```csharp
// Pattern
public async Task another_users_documents_hold_none_of_this_users_entries()
{
    //Arrange
    using var owner = _factory.CreateApiClient();
    await SampleAsync(owner);
    using var other = _factory.CreateApiClient();
    await TestUsers.RegisterAsync(other);

    //Act
    var zip = await (await other.GetAsync("/api/reports/export.zip?" + Range)).Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
    var xlsx = await (await other.GetAsync("/api/reports/export.xlsx?" + Range)).Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

    //Assert
    DownloadAssertions.ReadZip(zip)[0].Text.Should().Be("Date,Client,Project,Hours,Billable,Rate,Amount,Description\r\n");
    using var package = new ExcelPackage(new MemoryStream(xlsx));
    package.Workbook.Worksheets["Entries"].Cells[2, 1].Value.Should().BeNull();
}
```

```csharp
// Pattern
public void the_generated_report_documents_are_file_addresses_that_need_sign_in()
{
    //Act
    var endpoints = MapBackend().Controllers.Single(c => c.Name == "ReportDocuments").Endpoints;

    //Assert
    endpoints.Select(e => (e.ActionName, e.RouteTemplate)).Should().BeEquivalentTo(new[]
    {
        ("ExportZip", "/api/reports/export.zip"),
        ("StreamedZip", "/api/reports/export-streamed.zip"),
        ("Timesheet", "/api/reports/timesheet.pdf"),
        ("PrintableReport", "/api/reports/report.pdf"),
        ("Workbook", "/api/reports/export.xlsx"),
    });
    endpoints.Should().OnlyContain(e => e.IsFile && e.RequiresSignIn);
}
```

**See also.** "Test that every protected route answers an empty 401 when signed
out" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md.

## A Redis cache against a real server

### Start a throw-away Redis container for tests through CodeBrix.Docker

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/PostgresServer.cs (the same arrangement for PostgreSQL)

**When you want this.** Tests that need a real Redis server, on any developer
machine with Docker, with nothing installed and nothing left behind.

**The shape.** A static `RedisServer` mirrors WorkSite's `PostgresServer`:
started lazily, once per test run, on a free host port; labelled with the
process id and machine so a later run can remove containers an earlier,
crashed run left; healthy before use; removed by an assembly fixture when the
run ends. It fails - never skips - with a "Docker not available" message when
the daemon cannot be reached.

**Code.**

```csharp
// Pattern
public static class RedisServer
{
    /// <summary>The Redis image.</summary>
    public const string Image = "redis:alpine";

    private const string RunLabel = "worksite.tests";
    private const string PidLabel = "worksite.tests.pid";
    private const string HostLabel = "worksite.tests.host";
    private const string ProjectLabel = "worksite.tests.project";
    private const string ProjectName = "WorkSite.Api.Tests.Redis";

    private static readonly Lazy<Task<string>> Started = new(() => Task.Run(StartAsync), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly object StopLock = new();
    private static string _containerId;
    private static bool _stopped;

    /// <summary>A connection string for the server; starts the container on first use.</summary>
    /// <returns>The connection string (<c>127.0.0.1:port</c>).</returns>
    public static Task<string> GetConnectionStringAsync() => Started.Value;

    /// <summary>A key prefix no other test uses, so tests can share the one server without clearing it.</summary>
    /// <param name="testName">A short name for the test class.</param>
    /// <returns>The prefix, ending in a colon.</returns>
    public static string NewKeyPrefix(string testName) => $"test:{testName}:{Guid.NewGuid():N}:";
```

The container and its health check:

```csharp
// Pattern
var hostPort = FreeTcpPort();
var id = await client.Containers.CreateAsync(new ContainerSpec
{
    Image = Image,
    Name = $"worksite-redis-tests-{Environment.ProcessId}-{Guid.NewGuid():N}"[..48],
    //A pure cache: nothing is written to disk.
    Command = ["redis-server", "--save", "", "--appendonly", "no"],
    Labels =
    {
        [RunLabel] = "1",
        [ProjectLabel] = ProjectName,
        [PidLabel] = Environment.ProcessId.ToString(),
        [HostLabel] = Environment.MachineName,
    },
    PortBindings = { new PortBinding(6379, hostPort) },
    //The image has no health check of its own.
    Healthcheck = new HealthcheckSpec
    {
        Test = ["CMD", "redis-cli", "ping"],
        Interval = TimeSpan.FromSeconds(1),
        Timeout = TimeSpan.FromSeconds(5),
        Retries = 60,
    },
}, cancellationToken);
```

Waiting until a client can really connect:

```csharp
// Pattern
private static async Task WaitUntilConnectableAsync(string connectionString, CancellationToken cancellationToken)
{
    var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
    while (true)
    {
        try
        {
            await using var redis = await ConnectionMultiplexer.ConnectAsync(connectionString);
            await redis.GetDatabase().PingAsync();
            return;
        }
        catch (RedisConnectionException) when (DateTime.UtcNow < deadline)
        {
            await Task.Delay(500, cancellationToken);
        }
    }
}
```

Removed when the run ends:

```csharp
// Pattern
[assembly: AssemblyFixture(typeof(PostgresServerLifetime))]
[assembly: AssemblyFixture(typeof(RedisServerLifetime))]
```

```csharp
// Pattern
/// <summary>Assembly fixture that removes the Redis test container when the run ends. Starts nothing.</summary>
public sealed class RedisServerLifetime : IAsyncDisposable
{
    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        RedisServer.Stop();
        return ValueTask.CompletedTask;
    }
}
```

**Watch for.**
- Use a project label of its own (`WorkSite.Api.Tests.Redis`): the orphan
  sweep filters by it, so the Redis sweep never removes a live PostgreSQL test
  container and the other way round.
- CodeBrix.Docker's `CreateAsync` does not pull a missing image: inspect, and
  pull on `DockerImageNotFoundException`, as `PostgresServer` does.
- The official Redis alpine images have no bash; a `CMD-SHELL` check would go
  through `/bin/sh`, while the `CMD` form runs `redis-cli` directly.
- One server for the whole run, shared by every test: give each test (or test
  class) its own key prefix instead of flushing the database, so tests can run
  in parallel.
- The fixture starts nothing; tests that never ask for Redis never start the
  container, so unit tests elsewhere stay Docker-free.

**See also.** CodeBrix.Docker AGENT-README, THE CONTAINER SPECIFICATION and
COMMON PITFALLS TO AVOID; "Create a throw-away PostgreSQL container with
labels, a free port and a TCP health check" and "Remove the test container
when the run ends, and orphans from crashed runs" in
BLUEPRINTS-Testing-DatabaseContainers.md, the PostgreSQL original of this
arrangement.

### Test the cache against a real Redis server with a key prefix per test

**When you want this.** Prove what a mock cannot: the commands are valid, the
round trip through JSON loses nothing, the expiry is really set, and clearing
one user leaves the others.

**The shape.** The test class connects its own multiplexer to the shared test
server in `InitializeAsync` and disposes it in `DisposeAsync`. Its settings
carry a key prefix no other test uses. Assertions read Redis directly through
the raw multiplexer (adding the prefix themselves) where the shape of the
stored data is the point.

**Code.**

```csharp
// Pattern
/// <summary>The report cache against a real Redis server (a container started through CodeBrix.Docker).</summary>
public class RedisReportCacheTests : IAsyncLifetime
{
    private readonly CacheSettings _settings = new() { ReportMinutes = 5, KeyPrefix = RedisServer.NewKeyPrefix("cache") };
    private ConnectionMultiplexer _redis;
    private RedisReportCache _cache;

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        _redis = await ConnectionMultiplexer.ConnectAsync(await RedisServer.GetConnectionStringAsync());
        _cache = new RedisReportCache(_redis, _settings, NullLogger<RedisReportCache>.Instance);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _redis.DisposeAsync();
        GC.SuppressFinalize(this);
    }
```

```csharp
// Pattern
[Fact]
public async Task SetSummaryAsync_writes_one_prefixed_hash_per_user_with_the_configured_expiry()
{
    //Arrange
    var userId = Guid.NewGuid();
    var key = _settings.KeyPrefix + ReportCacheKeys.User(userId);

    //Act
    await _cache.SetSummaryAsync(userId, October(ReportGroupBy.Client), Summary());
    await _cache.SetSummaryAsync(userId, October(ReportGroupBy.Project), Summary());

    //Assert
    var db = _redis.GetDatabase();
    (await db.KeyTypeAsync(key)).Should().Be(RedisType.Hash);
    (await db.HashLengthAsync(key)).Should().Be(2);
    var ttl = await db.KeyTimeToLiveAsync(key);
    ttl.Should().NotBeNull();
    ttl.Value.Should().BeCloseTo(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(10));
}

[Fact]
public async Task InvalidateAsync_forgets_only_that_users_reports()
{
    //Arrange
    var changed = Guid.NewGuid();
    var other = Guid.NewGuid();
    await _cache.SetSummaryAsync(changed, October(), Summary());
    await _cache.SetSummaryAsync(other, October(), Summary());

    //Act
    await _cache.InvalidateAsync(changed);

    //Assert
    (await _cache.GetSummaryAsync(changed, October())).Should().BeNull();
    (await _cache.GetSummaryAsync(other, October())).Should().NotBeNull();
}
```

```csharp
// Pattern
[Fact]
public async Task GetSummaryAsync_treats_an_unreadable_entry_as_a_miss()
{
    //Arrange
    var userId = Guid.NewGuid();
    await _redis.GetDatabase().HashSetAsync(_settings.KeyPrefix + ReportCacheKeys.User(userId),
        ReportCacheKeys.Field(October()), "{ not json");

    //Act
    var cached = await _cache.GetSummaryAsync(userId, October());

    //Assert
    cached.Should().BeNull();
}
```

**Watch for.**
- A fresh `Guid` user per test keeps tests apart even within one prefix.
- `KeyTimeToLiveAsync` returns `TimeSpan?` - null when the key has no expiry,
  which is exactly the failure the transaction prevents; assert `NotBeNull`
  first.
- These tests take the server's word for time: a TTL is read back, not waited
  out. Waiting for real expiry makes a slow test that proves Redis, not your
  code.

**See also.** "Store a cached value as JSON and set its expiry in the same
transaction" and "Design cache keys per user: one hash per user, one field per
query" in BLUEPRINTS-RedisCaching.md; "Mock a library's interface to produce a
failure on cue" in BLUEPRINTS-Testing-MockingBasics.md for the failures a real
server cannot be made to show.

### Test caching end to end through the real pipeline

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs (the factory this extends)

**When you want this.** Prove the whole arrangement: the controller really gets
the cached repository, a second request is really answered from Redis, and a
change made over REST really clears the user's cache.

**The shape.** A factory subclass sets the Redis connection string and its own
key prefix before the host starts; it gets its own database on the test
PostgreSQL server as every factory does. Tests reach the backend's own
multiplexer through `factory.Services`. To prove a hit, a test changes the
cached copy behind the backend's back - only an answer from the cache can
return it.

**Code.**

```csharp
// Pattern
/// <summary>
/// The standard factory with the report cache switched on: the real pipeline over its own
/// database on the test PostgreSQL server and its own key prefix on the test Redis server.
/// </summary>
public sealed class RedisApiFactory : WorkSiteApiFactory
{
    /// <summary>The prefix of every key this factory's backend writes.</summary>
    public string KeyPrefix { get; } = RedisServer.NewKeyPrefix("api");

    /// <inheritdoc />
    public override async ValueTask InitializeAsync()
    {
        Set("ConnectionStrings:Redis", await RedisServer.GetConnectionStringAsync());
        Set("Cache:KeyPrefix", KeyPrefix);
        await base.InitializeAsync();
    }
}
```

```csharp
// Pattern
/// <summary>The backend's own multiplexer, viewed with the backend's key prefix.</summary>
private IDatabase Redis => _factory.Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();

private string UserKey(Guid userId) => _factory.KeyPrefix + ReportCacheKeys.User(userId);
```

```csharp
// Pattern
[Fact]
public async Task a_second_summary_is_answered_from_the_cache()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    var userId = (await TestUsers.RegisterAsync(client)).GetProperty("id").GetGuid();
    await client.GetAsync(October);
    //Change the cached copy behind the backend's back: only a cache hit can return it.
    await Redis.HashSetAsync(UserKey(userId), "2026-10-01|2026-10-31|client|-|-",
        "{\"from\":\"2026-10-01\",\"to\":\"2026-10-31\",\"groupBy\":\"client\",\"totalHours\":999,\"rows\":[]}");

    //Act
    var body = await ApiClient.JsonAsync(await client.GetAsync(October));

    //Assert
    body.GetProperty("totalHours").GetDecimal().Should().Be(999m);
}

[Fact]
public async Task recording_time_clears_the_cache_so_the_next_summary_includes_it()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    var userId = (await TestUsers.RegisterAsync(client)).GetProperty("id").GetGuid();
    var clientId = await TestUsers.CreateClientAsync(client);
    var projectId = await TestUsers.CreateProjectAsync(client, clientId);
    var before = await ApiClient.JsonAsync(await client.GetAsync(October));

    //Act
    await TestUsers.CreateEntryAsync(client, projectId, "2026-10-15", 2.5m);
    var cleared = !await Redis.KeyExistsAsync(UserKey(userId));
    var after = await ApiClient.JsonAsync(await client.GetAsync(October));

    //Assert
    before.GetProperty("totalHours").GetDecimal().Should().Be(0m);
    cleared.Should().BeTrue();
    after.GetProperty("totalHours").GetDecimal().Should().Be(2.5m);
}
```

**Watch for.**
- The base factory adds its own settings with `TryAdd`, so values a subclass
  `Set`s before calling `base.InitializeAsync()` win.
- The other factories set no Redis connection string, so every other endpoint
  and hub test keeps running without a cache (and without the Redis
  container) - the optional-cache design is what makes that free.

**See also.** "Vary the backend's configuration per test class with small
factory subclasses" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md; "Put a
cache in front of a repository without the controller knowing" in
BLUEPRINTS-RedisCaching.md.

### Test publish/subscribe delivery order on a real server

**When you want this.** The relay promises that notices arrive in the order
they were published. Only a real server and a real subscription can show it.

**The shape.** Start one relay over a mocked hub, publish a run of notices with
known ids, collect the ids the mock receives, wait until all have arrived, and
compare with `Equal` (order matters).

**Code.**

```csharp
// Pattern
[Fact]
public async Task notices_are_delivered_in_the_order_they_were_published()
{
    //Arrange
    var received = new List<Guid>();
    var allReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var connections = new Mock<IChangesClient>();
    connections.Setup(c => c.Changed(It.IsAny<DataChange>()))
        .Callback<DataChange>(change =>
        {
            lock (received)
            {
                received.Add(change.Id);
                if (received.Count == 20)
                {
                    allReceived.TrySetResult();
                }
            }
        })
        .Returns(Task.CompletedTask);
    await StartInstanceAsync(connections);
    var notifier = await CreateNotifierAsync();
    var sent = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToList();

    //Act
    foreach (var id in sent)
    {
        await notifier.NotifyAsync(UserId, ChangedEntity.Client, ChangeKind.Updated, id);
    }

    //Assert
    await allReceived.Should().CompleteWithinAsync(TimeSpan.FromSeconds(10));
    received.Should().Equal(sent);
}
```

```csharp
// Pattern
private async Task<RedisChangeNotifier> CreateNotifierAsync()
    => new(await ConnectAsync(), new NoReportCache(), _keyPrefix);
```

**Watch for.**
- Each test class gets its own key prefix, so its channel is its own; two test
  classes running in parallel do not hear each other.
- The no-op cache (`NoReportCache`) is the right collaborator here - a real
  class with no behaviour, simpler than a mock.

**See also.** "Wait in a test for something that happens on another thread" in
BLUEPRINTS-Testing-MockingBasics.md, which defines `StartInstanceAsync`;
"Relay change notices between backend instances with Redis publish/subscribe"
in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md.

## Content held to its source and to the frontends

### Prove the embedded content is the source folder, and that a typo fails

**When you want this.** The backend serves what was embedded at build time; the
editor changes the files on disk. A test that compares the two catches a file
that was added but not embedded (a wrong glob) or a stale build, and a second
test proves the strict reading really refuses a misspelt field.

**The shape.** The library has a second factory, `LoadFolder`, that reads the
same layout from a folder on disk - for tools and tests. The test project finds
the application's folder by walking up from its own output folder to the
solution file, loads the source folder, and compares path and text of every
file with the embedded set (line endings normalised).

**Code.**

```csharp
// Pattern
/// <summary>Content from a folder laid out as Content/ is (for tools and tests that read the source files).</summary>
public static ContentLibrary LoadFolder(string folder)
{
    List<ContentFile> files = Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories)
        .Select(f => new ContentFile(Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllText(f)))
        .OrderBy(f => f.Path, StringComparer.Ordinal)
        .ToList();
    return new ContentLibrary(files);
}
```

```csharp
// Pattern
public class ContentLibraryTests
{
    [Fact]
    public void LoadEmbedded_reads_every_file_of_the_content_folder()
    {
        //Arrange
        ContentLibrary folder = ContentLibrary.LoadFolder(ApplicationFolder.ContentFolder);

        //Act
        List<string> embedded = ContentLibrary.Embedded.Files.Select(f => f.Path + "\n" + f.Text).ToList();
        List<string> source = folder.Files.Select(f => f.Path + "\n" + f.Text.Replace("\r\n", "\n")).ToList();

        //Assert
        embedded.Should().Equal(source);
    }

    [Fact]
    public void LoadFolder_refuses_an_unknown_field()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), "content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "site.json"), "{\"names\": {}, \"colour\": \"blue\"}");

        //Act
        Action load = () => ContentLibrary.LoadFolder(folder);

        //Assert
        load.Should().Throw<ContentException>().WithMessage("*site.json*");
        Directory.Delete(folder, true);
    }
}
```

`ApplicationFolder.ContentFolder` is the content project's `Content/` folder,
found from the folder that holds the solution file (the same walk up from
`AppContext.BaseDirectory` the build program uses).

**Watch for.** Commit the content files with LF line endings (a `.gitattributes`
rule) or keep the `\r\n` normalisation, or the comparison fails on a Windows
checkout.

**See also.** "Keep every visitor-visible word in JSON files embedded in a
content library" and "Read the content files strictly and fail on the first
bad one" in BLUEPRINTS-BackendDataAndServices.md, the library these tests
check.

### Check that every required text is present by walking the contract classes

**When you want this.** A content file can be valid JSON with every field
spelled right and still leave a required string empty - an empty caption, a
missing label. The contract attributes already say what is required, so a test
can check the whole content against them instead of listing fields by hand.

**The shape.** A recursive walker over an object graph: every public string
property that is not `[WireOptional]` (on the property or its class) must be
non-blank; every string in a list must be non-blank; nested objects and list
items are walked; a missing nested object that is not optional is a problem.
Problems are collected as "where: Type.Property is empty" lines and asserted
empty once, so one run lists them all.

**Code.**

```csharp
// Pattern
private static void Required(object value, string where, List<string> problems)
{
    if (value == null) return;
    Type type = value.GetType();
    bool classOptional = type.GetCustomAttribute<WireOptionalAttribute>() != null;
    foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
    {
        object member = property.GetValue(value);
        bool optional = classOptional || property.GetCustomAttribute<WireOptionalAttribute>() != null;
        if (property.PropertyType == typeof(string))
        {
            if (!optional && string.IsNullOrWhiteSpace((string)member)) problems.Add(where + ": " + type.Name + "." + property.Name + " is empty");
        }
        else if (member is IEnumerable list)
        {
            int index = 0;
            foreach (object item in list)
            {
                if (item is string text && string.IsNullOrWhiteSpace(text)) problems.Add(where + ": " + type.Name + "." + property.Name + "[" + index + "] is empty");
                else if (item != null && !item.GetType().IsValueType && item is not string) Required(item, where, problems);
                index++;
            }
        }
        else if (member != null && property.PropertyType.IsClass)
        {
            Required(member, where, problems);
        }
        else if (member == null && property.PropertyType.IsClass && !optional)
        {
            problems.Add(where + ": " + type.Name + "." + property.Name + " is missing");
        }
    }
}

[Fact]
public void every_required_text_is_present()
{
    //Arrange
    List<string> problems = new List<string>();

    //Act
    Required(ContentLibrary.Embedded.Site, "site.json", problems);
    foreach (ContentPage page in ContentLibrary.Embedded.Pages) Required(page, "page '" + page.Slug + "'", problems);

    //Assert
    string.Join("\n", problems).Should().BeEmpty();
}
```

**Watch for.** A field that is legitimately empty for one item (the Home page's
slug is "") needs an exception in the walker, not `[WireOptional]` on the class:
the attribute also changes the generated Rust type to an `Option`. Rules that
depend on the kind of a section (a figure needs a caption, an index row needs an
address) go in a second test that switches on the kind.

### Check the content's links and keys against the frontend's own Rust source

**When you want this.** Content names things the frontend owns: internal links
must be routes of the frontend's router, and a key such as an illustration name
must be one the frontend can draw. Without a check, a renamed route or a typo
in a key ships a dead link or an empty figure.

**The shape.** The test project reads the frontend's source files as text: the
`#[route("...")]` attributes of the routes file, and the string list of a
`pub const` key array. A link resolves when it matches a route pattern segment
by segment (a `:name` segment takes any one non-empty segment) or is the
address of another frontend application. A small walker over every string
value of every content file (file, JSON path and the key it sits under) finds
the links and keys to check.

**Code.**

```csharp
// Pattern
internal static class SiteSource
{
    /// <summary>The addresses of the other frontend applications a page may link to.</summary>
    public static readonly string[] OtherApplications = { "/park", "/studio" };

    /// <summary>Every address pattern of the site's router, without the catch-all.</summary>
    public static IReadOnlyList<string> SiteRoutes()
    {
        string text = File.ReadAllText(ApplicationFolder.Path("frontends", "site", "src", "routes.rs"));
        return Regex.Matches(text, "#\\[route\\(\"([^\"]*)\"\\)\\]").Select(m => m.Groups[1].Value).Where(r => !r.Contains(":..")).ToList();
    }

    /// <summary>True when an address is one of the site's routes or another application.</summary>
    public static bool Resolves(string href)
    {
        if (OtherApplications.Contains(href)) return true;
        string[] parts = href.Split('/');
        return SiteRoutes().Any(pattern =>
        {
            string[] segments = pattern.Split('/');
            return segments.Length == parts.Length && segments.Zip(parts).All(p => p.First.StartsWith(':') ? p.Second.Length > 0 : p.First == p.Second);
        });
    }

    /// <summary>The picture keys the frontend can draw: the list PICTURE_KEYS in the shared crate.</summary>
    public static IReadOnlyList<string> PictureKeys()
    {
        string text = File.ReadAllText(ApplicationFolder.Path("frontends", "shared", "src", "pictures.rs"));
        Match list = Regex.Match(text, @"pub const PICTURE_KEYS: \[&str; \d+\] = \[(?<keys>[^\]]*)\]", RegexOptions.Singleline);
        return Regex.Matches(list.Groups["keys"].Value, "\"([a-z0-9-]+)\"").Select(m => m.Groups[1].Value).ToList();
    }
}
```

```csharp
// Pattern
[Fact]
public void every_internal_link_resolves_to_a_real_route()
{
    //Arrange
    List<ContentStrings.Value> hrefs = ContentStrings.All(ContentLibrary.Embedded).Where(v => v.Key == "href").ToList();

    //Act
    List<string> broken = hrefs
        .Where(h => !SiteSource.Resolves(h.Text) || (!SiteSource.OtherApplications.Contains(h.Text) && ContentLibrary.Embedded.FindPage(h.Text) == null))
        .Select(h => h.File + " " + h.Path + ": " + h.Text)
        .ToList();

    //Assert
    hrefs.Should().NotBeEmpty();
    string.Join("\n", broken).Should().BeEmpty();
}

[Fact]
public void every_page_has_a_route_of_its_own() =>
    ContentLibrary.Embedded.Pages.Select(p => "/" + p.Slug).Where(r => !SiteSource.Resolves(r)).Should().BeEmpty();
```

`ContentStrings.All` parses each `ContentFile`'s text with `JsonDocument` and
walks it, recording every string with its file, its JSON path
(`$.sections[2].items[0].href`) and the property name it sits under.

**Watch for.** Reading Rust with a regular expression ties the test to the
source's layout: keep the key list a single `pub const` array and the routes as
plain `#[route("...")]` lines, and assert the lists are not empty, so a layout
change fails loudly instead of checking nothing.

### Apply wording rules to every content string and every string literal of the frontends

**When you want this.** The site has wording rules - a name always written one
way, words that are never used. Most words live in the content, but buttons,
labels and alternative text are literals in the frontends' Rust. One rule set
applied to both catches a slip wherever it was made.

**The shape.** A `WordingRules.Problems(text)` function returns the problems of
one piece of text (whole-word, case-insensitive matches against the word lists,
plus any spelling rule for a name). One test runs it over every string value of
every content file; another over every string literal of every hand-written
Rust file of every frontend and of the shared crate - skipping `src/generated/`,
comments and character literals. The literal reader is a small scanner that
decodes escapes and records file and line.

**Code.**

```csharp
// Pattern
internal static class RustStrings
{
    /// <summary>One literal: its file, its line and its text with escapes decoded.</summary>
    public sealed record Literal(string File, int Line, string Text);

    /// <summary>The hand-written Rust files whose literals are read.</summary>
    public static IEnumerable<string> SourceFiles()
    {
        foreach (string frontend in new[] { "site", "park", "studio" })
        {
            string src = ApplicationFolder.Path("frontends", frontend, "src");
            if (!Directory.Exists(src)) continue;
            foreach (string file in Directory.EnumerateFiles(src, "*.rs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (Path.GetRelativePath(src, file).Replace('\\', '/').StartsWith("generated/", StringComparison.Ordinal)) continue;
                yield return file;
            }
        }

        foreach (string file in Directory.EnumerateFiles(ApplicationFolder.Path("frontends", "shared", "src"), "*.rs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)) yield return file;
    }

    /// <summary>Every literal of every source file.</summary>
    public static IEnumerable<Literal> All() => SourceFiles().SelectMany(f => Read(f, File.ReadAllText(f)));

    // Read(file, source): walk the text once; skip // and /* */ comments and 'c' character
    // literals; for "..." and r#"..."# literals decode the escapes and record (file, line, text).
}
```

```csharp
// Pattern
public class WordingTests
{
    [Fact]
    public void every_content_string_keeps_the_wording_rules()
    {
        //Act
        List<string> problems = ContentStrings.All(ContentLibrary.Embedded)
            .SelectMany(v => WordingRules.Problems(v.Text).Select(p => v.File + " " + v.Path + ": " + p))
            .ToList();

        //Assert
        string.Join("\n", problems).Should().BeEmpty();
    }

    [Fact]
    public void every_string_literal_of_the_frontends_keeps_the_wording_rules()
    {
        //Arrange
        List<RustStrings.Literal> literals = RustStrings.All().ToList();

        //Act
        List<string> problems = literals
            .SelectMany(l => WordingRules.Problems(l.Text).Select(p => Path.GetRelativePath(ApplicationFolder.Root, l.File) + ":" + l.Line + ": " + p))
            .ToList();

        //Assert
        literals.Count.Should().BeGreaterThan(100, "the reader finds the frontends' literals");
        string.Join("\n", problems).Should().BeEmpty();
    }
}
```

**Watch for.** Every literal counts as possibly visible, so class lists, ids and
paths are checked too; keep the word lists to words no class name or path would
hold. Text a page builds from pieces at run time is only checked piece by
piece, and text that arrives from the backend is checked in the content files.
A quick script for editors can read the same word lists from the test's source
file, so the test stays the one definition.

### Compute a stated fact from the data with one calculator a tool and a test share

**Also seen in.** `CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/tests/ControlGallery.PlayTests/ControlGallery.PlayTests.csproj` (`Compile Include` with `LinkBase`, sharing source files for a different purpose)

**When you want this.** The content states facts that follow from data - how
long a ride takes, its top speed - and the data changes. A tool computes the
facts and writes them into the content; a test recomputes them and fails while
the content differs, telling the reader the exact command that fixes it.

**The shape.** The calculator is a folder of plain C# files inside the tool's
project. The test project compiles the same files with `Compile Include ...
LinkBase` (no copy, no extra assembly) and references the API project for the
data the calculator reads. The tool's `--write` updates only the lines it owns
in the content files.

**Code.**

```xml
<!-- Pattern -->
<ItemGroup>
  <!-- The ONE calculator of the stated facts, shared with tools/Facts (which writes the copy). -->
  <Compile Include="..\..\tools\Facts\Calculator\*.cs" LinkBase="Facts" />
</ItemGroup>
```

```csharp
// Pattern
public class StatedFactsTests
{
    private static readonly SceneLibrary Library = new SceneLibrary();

    public static IEnumerable<object[]> Rides => SceneIndex.All.Where(s => s.Kind == "ride").Select(s => new object[] { s.Id });

    [Theory]
    [MemberData(nameof(Rides))]
    public void Every_rides_stated_duration_is_what_its_scene_measures(string id)
    {
        //Arrange
        SceneDescription scene = SceneIndex.Describe(Library, id);
        string file = Path.Combine(ApplicationFolder.Path("backend", "Example.Content", "Content", "rides"), id + ".json");

        //Act
        LapMeasure measure = TrackTimes.Measure(scene);
        string stated = StatedFacts.ReadDuration(file);

        //Assert
        const string fix = "the copy follows the scene: run 'dotnet run --project tools/Facts -- --write'";
        stated.Should().Be(FactWords.Duration(measure.LapSeconds), fix);
    }
}
```

**Watch for.** When the calculator reproduces a frontend's own rule (the speed a
"x1" setting means), add a test that reads that constant from the frontend's
Rust source, so the two cannot drift apart.

### Test that the theme tokens and the Rust palette agree

**When you want this.** The palette is written twice - CSS tokens declared
once for the pages in a Tailwind theme, Rust constants (often in linear form
too) for GPU drawing code - and an edit to one must fail a test until the
other matches. Two copies drift unless a test holds them equal.

**The shape.** A test in the build program's test project reads both files as
text, extracts `--color-<name>: #RRGGBB;` from the theme and the constant lines
from `palette.rs` with regular expressions, and checks that the names are the
same set and every hex matches. A second test recomputes each constant's sRGB
channels from its hex and its linear channels from the sRGB transfer function.
A third checks that the `ALL` list names every constant once, in order. No
Rust is compiled: the test reads source.

**Code.**

```csharp
// Pattern
public class PaletteTests
{
    private static readonly Regex ThemeColour = new Regex(@"--color-([a-z0-9-]+):\s*#([0-9A-Fa-f]{6});", RegexOptions.Compiled);

    private static readonly Regex RustColour = new Regex(
        @"pub const ([A-Z0-9_]+): Colour = Colour \{ name: ""([a-z0-9-]+)"", group: Group::(\w+), hex: ""#([0-9A-F]{6})"", srgb: \[(\d+), (\d+), (\d+)\], linear: \[([0-9.]+), ([0-9.]+), ([0-9.]+)\] \};",
        RegexOptions.Compiled);

    private static string Theme => File.ReadAllText(ApplicationFolder.Path("frontends", "shared", "theme.css"));

    private static string Palette => File.ReadAllText(ApplicationFolder.Path("frontends", "shared", "src", "palette.rs"));

    [Fact]
    public void The_rust_palette_has_exactly_the_theme_colours_with_the_same_values()
    {
        //Arrange
        var theme = ThemeColour.Matches(Theme).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.ToUpperInvariant());
        var rust = RustColour.Matches(Palette).ToDictionary(m => m.Groups[2].Value, m => m.Groups[4].Value);

        //Act
        var themeNames = theme.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var rustNames = rust.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

        //Assert
        theme.Should().NotBeEmpty();
        rustNames.Should().Equal(themeNames);
        foreach (var name in themeNames)
        {
            rust[name].Should().Be(theme[name], "the colour " + name);
        }
    }

    [Fact]
    public void Every_rust_colour_carries_its_own_srgb_channels_and_linear_values()
    {
        foreach (Match match in RustColour.Matches(Palette))
        {
            //Arrange
            var hex = match.Groups[4].Value;
            var expected = new[] { Convert.ToInt32(hex.Substring(0, 2), 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16) };

            for (var channel = 0; channel < 3; channel++)
            {
                //Act
                var srgb = int.Parse(match.Groups[5 + channel].Value, CultureInfo.InvariantCulture);
                var linear = double.Parse(match.Groups[8 + channel].Value, CultureInfo.InvariantCulture);

                //Assert
                srgb.Should().Be(expected[channel]);
                Math.Abs(linear - ToLinear(expected[channel])).Should().BeLessThan(1e-6);
            }
        }
    }

    private static double ToLinear(int value)
    {
        var c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
```

**Watch for.**
- The regular expression fixes the constant's layout (one line per colour,
  fields in a fixed order) - the test's expression is its specification. Keep
  the source in that shape or the test sees nothing - hence the assertion that
  the theme list is not empty, so a reformat fails instead of comparing two
  empty sets.
- `ApplicationFolder.Path` here is a small helper of the test project that
  finds the application's root folder; the build program's test project is a
  natural home because it already reads the frontends' files.
- If another tool keeps its own copy of the palette (a model generator's JSON,
  say), add a third comparison in the same class.

**See also.** "Keep the palette in Rust beside the theme tokens, with linear
values for GPU code" in BLUEPRINTS-StylingAndTheming.md, the two copies this
test holds equal.

## Models, stills, fonts and packages

### Test every scene of the catalogue against the model files it names

**When you want this.** The backend never opens a model file, so nothing at run
time checks that a scene plays a clip its model has, hides a node that exists,
or names a file that is served. The test project is where the model files are
read and every scene is held to them.

**The shape.** A theory over `SceneIndex.All`. For each scene: every model's
address is a file the model library serves; every placement names a model of
the scene, has instances, plays only clips its model has; every group and
vehicle a feature names exists. The facts of a model (clip names, node names,
whether a material blends, triangles, bounds) are read once per file by a
`ModelFacts` helper in the test project, using a strict glTF reader - a test
dependency only. The same reader in strict mode is a theory of its own over
every `.gltf` file of the models folder.

**Code.**

```csharp
// Pattern
public class SceneTests
{
    private static readonly SceneLibrary Library = new SceneLibrary();

    public static IEnumerable<object[]> Scenes => SceneIndex.All.Select(s => new object[] { s.Id });

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Every_scene_names_only_what_exists(string id)
    {
        //Act
        SceneDescription scene = SceneIndex.Describe(Library, id);

        //Assert
        scene.Id.Should().Be(id);
        Dictionary<string, SceneModel> models = scene.Models.ToDictionary(m => m.Name);
        ModelFileLibrary files = new ModelFileLibrary();
        foreach (SceneModel model in scene.Models)
        {
            files.Get(model.File.Split('/').Skip(1).ToArray()).Should().NotBeNull(model.Name + "'s file " + model.File + " is served");
        }

        foreach (ScenePlacement placement in scene.Placements)
        {
            models.Should().ContainKey(placement.Model);
            placement.Instances.Should().NotBeEmpty();
            IReadOnlyList<string> clips = ModelFacts.Of(models[placement.Model].File).Clips;
            placement.Clips.Where(c => !clips.Contains(c.Name)).Select(c => c.Name).Should().BeEmpty(placement.Id + " plays only clips " + placement.Model + " has");
        }
    }
}
```

```csharp
// Pattern
internal static class ModelFacts
{
    private static readonly ConcurrentDictionary<string, Lazy<Facts>> Read = new ConcurrentDictionary<string, Lazy<Facts>>(StringComparer.Ordinal);

    /// <summary>The facts of the model at an address ("models/set/file.gltf"), read once.</summary>
    public static Facts Of(string address) => Read.GetOrAdd(address, a => new Lazy<Facts>(() => Load(a))).Value;

    private static Facts Load(string address)
    {
        ModelRoot root = ModelRoot.Load(PathOf(address), ValidationMode.Strict);
        List<string> clips = root.LogicalAnimations.Select(a => a.Name).ToList();
        bool blended = root.LogicalMaterials.Any(m => m.Alpha == AlphaMode.BLEND);
        long triangles = root.LogicalNodes.Where(n => n.Mesh != null).SelectMany(n => n.Mesh.Primitives).Sum(p => (long)p.GetTriangleIndices().Count());
        List<string> nodes = root.LogicalNodes.Where(n => n.Name != null).Select(n => n.Name).ToList();
        return new Facts(clips, blended, triangles, nodes);
    }

    internal sealed record Facts(IReadOnlyList<string> Clips, bool HasBlendedParts, long Triangles, IReadOnlyList<string> Nodes);
}
```

`ModelRoot`, `ValidationMode` and `AlphaMode` come from the CodeBrix.Graphics3D.Gltf2
library, referenced by the test project only.

**Watch for.** The test project references the API project, because the
catalogue and its recipes live in the API's controllers folder. Keep the glTF
reader out of the backend: it is a check, and the browser does the reading.

**See also.** "Keep each scene within size, instance and triangle budgets in a
test", which reuses `ModelFacts`; "Prove a model file's external files and
clips exist by reading its JSON chunk" in the CodeBrix.WebPlatform.WebGpu
blueprints.

### Test that every scene has its stills and that each list and its folder agree

**When you want this.** Stills are made by a separate tool and installed by
hand. A test makes sure each scene has them, that nothing in a folder is
unlisted (or listed and missing), that the bytes are really pictures, and that
they stay within a size the carousel can afford.

**The shape.** Three tests. One walks the catalogue's scenes of the kinds that
need stills and asserts at least a minimum count, non-empty captions and
alternative text, positive sizes and a byte cap - with an explicit "awaiting"
list for scenes whose stills are still to come, which fails when a listed scene
gets its stills so the list cannot go stale. One compares each list with the
embedded files of its folder and sniffs each file's magic bytes. One compares
the folder on disk with what was embedded.

**Code.**

```csharp
// Pattern
public class StillTests
{
    private static readonly SceneLibrary Library = new SceneLibrary();

    /// <summary>Scenes whose stills are still to be rendered; a scene leaves the list when its stills are committed.</summary>
    public static readonly string[] ScenesAwaitingStills = { };

    public const int FewestStills = 3;

    public const int LargestStillBytes = 300 * 1024;

    [Fact]
    public void Every_scene_has_its_stills_or_is_listed_as_awaiting_them()
    {
        foreach (string id in SceneIndex.All.Where(s => s.Kind == "ride" || s.Kind == "map").Select(s => s.Id))
        {
            //Act
            IReadOnlyList<StillFile> stills = Library.Stills.Get(id);

            //Assert
            if (ScenesAwaitingStills.Contains(id))
            {
                stills.Should().BeNull("the scene '" + id + "' has stills now: take it off ScenesAwaitingStills");
                continue;
            }

            stills.Should().NotBeNull("the scene '" + id + "' needs its stills");
            stills.Count.Should().BeGreaterThanOrEqualTo(FewestStills);
            stills.Should().OnlyContain(s => s.Caption.Length > 0 && s.Alt.Length > 0 && s.Width > 0 && s.Height > 0 && s.Bytes.Length <= LargestStillBytes);
        }
    }

    [Fact]
    public void The_embedded_stills_and_each_list_agree()
    {
        foreach (string id in Library.Stills.Ids)
        {
            //Arrange
            HashSet<string> files = Library.Stills.ResourcePaths
                .Where(p => p.StartsWith(id + "/", StringComparison.Ordinal) && !p.EndsWith("/" + StillLibrary.ListFile, StringComparison.Ordinal))
                .Select(p => p.Substring(id.Length + 1))
                .ToHashSet();

            //Act
            List<string> listed = Library.Stills.Get(id).Select(s => s.File).ToList();

            //Assert
            listed.Should().OnlyHaveUniqueItems();
            files.Should().BeEquivalentTo(listed);
            Library.Stills.Get(id).Should().OnlyContain(s => IsPicture(s.Bytes, s.File));
        }
    }

    private static bool IsPicture(byte[] bytes, string file)
    {
        bool webp = bytes.Length > 12 && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P';
        bool jpeg = bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        return file.EndsWith(".webp", StringComparison.Ordinal) ? webp : jpeg;
    }
}
```

**Watch for.** The third test - the folder on disk against the embedded set -
catches a file type the `EmbeddedResource` glob does not take (a `.png` added
beside `.webp` files when only `.webp` is embedded).

### Test the page fonts: every face the theme names exists and every folder carries its license

**When you want this.** Several frontends share one stylesheet that names its
font files by fixed URL, and the backend may carry static font instances of its
own for GPU text. Tests keep the URLs pointing at real files, the folders
limited to the families the theme uses, a license beside every family, and a
family whose license reserves its name served unmodified.

**The shape.** The test project reads the shared theme stylesheet and collects
its `url("/assets/fonts/...")` values with a regular expression, then checks
each against the frontend's asset folder; compares the set of family folders
with the families the theme names; walks every font folder (the original
sources, the page fonts, the backend's static instances) for a license file and
at least one font; and compares the reserved-name family's served files with
the original sources byte for byte.

**Code.**

```csharp
// Pattern
public class FontTests
{
    [Fact]
    public void Every_font_the_theme_names_is_in_the_site_font_folder()
    {
        //Arrange
        string theme = File.ReadAllText(ApplicationFolder.Path("frontends", "shared", "theme.css"));
        List<string> urls = Regex.Matches(theme, @"url\(""(/assets/fonts/[^""]+)""\)").Select(m => m.Groups[1].Value).ToList();

        //Act
        List<string> missing = urls.Where(u => !File.Exists(ApplicationFolder.Path("frontends", "site", u.TrimStart('/')))).ToList();

        //Assert
        urls.Should().NotBeEmpty();
        missing.Should().BeEmpty();
    }

    [Fact]
    public void Every_font_folder_carries_the_family_license()
    {
        foreach (string root in new[] { ApplicationFolder.Path("fonts", "originals"), ApplicationFolder.Path("frontends", "site", "assets", "fonts"), ApplicationFolder.Path("backend", "Example.Assets", "Fonts") })
        {
            foreach (string folder in Directory.GetDirectories(root))
            {
                File.Exists(Path.Combine(folder, "OFL.txt")).Should().BeTrue(folder + " carries OFL.txt");
                Directory.EnumerateFiles(folder).Any(f => f.EndsWith(".ttf", StringComparison.Ordinal) || f.EndsWith(".woff2", StringComparison.Ordinal)).Should().BeTrue(folder + " holds fonts");
            }
        }
    }

    [Fact]
    public void The_reserved_font_name_family_is_served_unmodified()
    {
        //Arrange
        string source = ApplicationFolder.Path("fonts", "originals", "displayface");
        string served = ApplicationFolder.Path("frontends", "site", "assets", "fonts", "displayface");

        //Assert
        File.ReadAllText(Path.Combine(source, "OFL.txt")).Should().Contain("Reserved Font Name");
        File.ReadAllBytes(Path.Combine(served, "DisplayFace.ttf")).Should().Equal(File.ReadAllBytes(Path.Combine(source, "DisplayFace[wght].ttf")));
    }
}
```

**Watch for.** A family with a Reserved Font Name may not be modified under its
name: serve the original file, and give any subset or static instance you make
of it (for the GPU text, say) a new family name in its name table, recording in
the notices what was derived from what.

**See also.** "Serve the application's own typeface from a fixed-name asset
folder" in BLUEPRINTS-StylingAndTheming.md, the serving side of these fonts.

### Keep GPU packages out of the backend with a test

**When you want this.** The backend serves model files without reading them;
only the frontends draw. A WebGPU package referenced by a backend or test
project would be dead weight at best and an architectural drift at worst. A
test makes the rule visible and enforced.

**The shape.** Two facts over every project and source file under the backend
and tests folders (skipping `bin/` and `obj/`): no `<PackageReference>` or
`<ProjectReference>` line names a `CodeBrix.WebPlatform.WebGpu` package, and no
`using` line names its namespace. The test file itself is skipped by name.

**Code.**

```csharp
// Pattern
public class NoGpuInTheBackendTests
{
    private static readonly Regex WebGpu = new Regex(@"CodeBrix\.WebPlatform\.WebGpu", RegexOptions.CultureInvariant);

    [Fact]
    public void No_backend_or_test_project_references_a_WebGpu_package()
    {
        //Act
        List<string> offenders = Files("*.csproj")
            .Where(file => WebGpu.IsMatch(string.Join("\n", File.ReadAllLines(file).Where(l => l.Contains("<PackageReference", StringComparison.Ordinal) || l.Contains("<ProjectReference", StringComparison.Ordinal)))))
            .ToList();

        //Assert
        offenders.Should().BeEmpty("the backend serves model files and needs no WebGPU code");
    }

    [Fact]
    public void No_backend_or_test_source_uses_a_WebGpu_namespace()
    {
        //Act
        List<string> offenders = Files("*.cs")
            .Where(file => !file.EndsWith(nameof(NoGpuInTheBackendTests) + ".cs", StringComparison.Ordinal))
            .Where(file => File.ReadAllLines(file).Any(l => l.TrimStart().StartsWith("using", StringComparison.Ordinal) && WebGpu.IsMatch(l)))
            .ToList();

        //Assert
        offenders.Should().BeEmpty("the backend serves model files and needs no WebGPU code");
    }

    private static IEnumerable<string> Files(string pattern)
    {
        string separator = Path.DirectorySeparatorChar.ToString();
        foreach (string top in new[] { "backend", "tests" })
        {
            foreach (string file in Directory.EnumerateFiles(ApplicationFolder.Path(top), pattern, SearchOption.AllDirectories))
            {
                if (file.Contains(separator + "bin" + separator, StringComparison.Ordinal) || file.Contains(separator + "obj" + separator, StringComparison.Ordinal)) continue;
                yield return file;
            }
        }
    }
}
```

**Watch for.** The build program does reference the WebGpu packages - for their
crate bundles - so it lives under `build/`, outside the folders the test walks.
Say the same rule in a comment in the assets project file, where someone would
add the reference.

## Budgets and what a page downloads

### Keep each scene within size, instance and triangle budgets in a test

**When you want this.** A 3D page has a download it can afford and a frame rate
it must hold. Once you have measured what a scene can carry on a reference
machine, a budget test stops the next model or the next row of trees from
quietly crossing it.

**The shape.** Budgets are constants on the test class, with a comment saying
what they were measured against. Per scene: the bytes of its own model files
(each `.gltf` and every file it names), raw and as they travel - compressed with
Brotli in the test, as the backend compresses file answers; the instance counts
of each role that costs per frame; and the triangles it places (instances times
each model's triangles, from the model facts). Each theory row writes its
numbers to the test output, so a run doubles as a report.

**Code.**

```csharp
// Pattern
public class SceneBudgetTests
{
    /// <summary>A scene's own model files, uncompressed.</summary>
    public const long SceneFilesBudgetBytes = 10L * 1024 * 1024;

    /// <summary>A scene's own model files as they travel (Brotli).</summary>
    public const long SceneFilesCompressedBudgetBytes = 3L * 1024 * 1024;

    /// <summary>The triangles one scene places, before culling.</summary>
    public const long TriangleBudget = 4_000_000;

    private static readonly SceneLibrary Library = new SceneLibrary();

    public static IEnumerable<object[]> Scenes => SceneIndex.All.Select(s => new object[] { s.Id });

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Every_scene_stays_within_its_size_budget(string id)
    {
        //Arrange
        SceneDescription scene = SceneIndex.Describe(Library, id);
        List<string> files = scene.Models.SelectMany(m => FilesOf(m.File)).Distinct().ToList();

        //Act
        long raw = files.Sum(f => new FileInfo(f).Length);
        long compressed = files.Sum(f => Brotli(File.ReadAllBytes(f)));
        TestContext.Current.TestOutputHelper?.WriteLine($"{id}: {files.Count} files, {raw} bytes ({compressed} Brotli)");

        //Assert
        raw.Should().BeLessThanOrEqualTo(SceneFilesBudgetBytes);
        compressed.Should().BeLessThanOrEqualTo(SceneFilesCompressedBudgetBytes);
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Every_scene_keeps_to_the_triangle_budget(string id)
    {
        //Act
        SceneDescription scene = SceneIndex.Describe(Library, id);
        Dictionary<string, SceneModel> models = scene.Models.ToDictionary(m => m.Name);
        long triangles = scene.Placements.Sum(p => ModelFacts.Of(models[p.Model].File).Triangles * p.Instances.Count);

        //Assert
        triangles.Should().BeLessThanOrEqualTo(TriangleBudget);
    }

    /// <summary>A model's .gltf and every file it names (buffers and images), as full paths.</summary>
    internal static IEnumerable<string> FilesOf(string address)
    {
        string gltf = ModelFacts.PathOf(address);
        yield return gltf;
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(gltf));
        foreach (string list in new[] { "buffers", "images" })
        {
            if (!document.RootElement.TryGetProperty(list, out JsonElement items)) continue;
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.TryGetProperty("uri", out JsonElement uri) && !uri.GetString().StartsWith("data:", StringComparison.Ordinal))
                {
                    yield return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(gltf), Uri.UnescapeDataString(uri.GetString())));
                }
            }
        }
    }

    private static long Brotli(byte[] bytes)
    {
        using MemoryStream output = new MemoryStream();
        using (BrotliStream brotli = new BrotliStream(output, CompressionLevel.Fastest, true)) brotli.Write(bytes);
        return output.Length;
    }
}
```

**Watch for.** Count a shared bundle (files every scene of a page loads once) apart
from each scene's own files, with a budget of its own, or every scene pays for
it. Frame-time budgets cannot be tested here; they are what the instance and
triangle numbers were measured against, in a real browser, and the comment on
each constant should say so.

**See also.** "Test every scene of the catalogue against the model files it
names", which defines `ModelFacts`; "Hold each application's downloads to
budgets in a test" in BLUEPRINTS-DeploymentAndSize.md, the same idea for the
built WebAssembly and scripts.

### Guard the light page and the loader table with source tests

**When you want this.** One page of an engine application must stay light (an
index of items shown as still pictures), and every catalogued item must have a
loader of its own. Both are easy to break with one line - an import of the
loader on the light page, an item added to the catalogue but not to the loader
table - and neither breaks the build.

**The shape.** Two plain tests read the frontend's source files as text:

- the light page's source names none of the loader modules, the lazy
  component or the engine module;
- the loader table contains a `"<id>" => Some(&` line for every id in the
  catalogue (the test reads the catalogue's ids from its source too).

Together with the first-download budget (which refuses an engine piece by
file name), they hold the split in place from the source side and from the
built side.

**Code.**

```csharp
// Pattern
[Fact]
public void The_light_page_never_names_the_engine_or_an_item_piece()
{
    //Arrange
    string page = File.ReadAllText(Studio("pages", "index.rs"));

    //Act
    var named = new[] { "engine_loader", "film_loaders", "LazyEngine", "crate::engine" }.Where(name => page.Contains(name, StringComparison.Ordinal)).ToList();

    //Assert
    named.Should().BeEmpty("the page shows still pictures and downloads no engine code");
}

[Fact]
public void Every_catalogued_item_has_a_loader_of_its_own_piece()
{
    //Arrange
    string loaders = File.ReadAllText(Studio("film_loaders.rs"));

    //Act
    var missing = Previews().Where(id => !loaders.Contains("\"" + id + "\" => Some(&", StringComparison.Ordinal)).ToList();

    //Assert
    missing.Should().BeEmpty("film_loaders.rs has a loader for every item in the catalogue");
}
```

**Watch for.**
- A source test checks names, not reachability: it catches the common
  mistake cheaply; the budget test on the built files is the proof.
- Keep the names the test looks for distinctive (`engine_loader`, `LazyEngine`),
  so the test cannot pass by accident.

**See also.** "Hold each application's downloads to budgets in a test" in
BLUEPRINTS-DeploymentAndSize.md; BLUEPRINTS-CodeSplittingAndLazyLoading.md for
the lazily loaded pieces and their loaders that these tests guard.

### Check in a browser which pieces a page downloads, with and without WebGPU

**When you want this.** The budgets prove what is in each file; they do not
prove what a browser asks for. You want to see that a browser without WebGPU
(or with reduced motion) requests no GPU piece at all, and that a page with
WebGPU requests only its own engine and item pieces.

**The shape.** Drive the served site in a real browser, listen to its
requests, keep the URLs that end in `.wasm`, and reduce each to its file name.
Run once with the GPU and once without, and compare against the piece names
(the `extern` names in the loaders). On a slowed network with the cache off,
the same run can read the loading overlay's `data-stage` over time. With the
PlayTest library this is the page's `Request` event and a second application
launched with WebGPU switched off.

**Code.**

```csharp
// Pattern
[Fact]
public async Task A_browser_without_WebGPU_downloads_no_GPU_piece()
{
    //Arrange
    await using var app = await PlayTestApplication.LaunchAsync<MyApp.Api.Program>(
        new PlayTestOptions { WebGpu = PlayTestWebGpu.Unavailable });
    var page = await app.NewPageAsync();
    var wasm = new List<string>();
    page.Request += (_, request) =>
    {
        if (request.Url.EndsWith(".wasm", StringComparison.Ordinal)) wasm.Add(request.Url.Substring(request.Url.LastIndexOf('/') + 1));
    };

    //Act
    await page.GotoAsync("/");
    await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

    //Assert
    wasm.Should().NotContain(name => name.Contains("gpu_view", StringComparison.Ordinal));
}
```

**Watch for.**
- Wait long enough for the idle prefetch to have happened (a few seconds after
  the first page settles); a check that ends at the first paint proves less
  than it seems.
- Check reduced motion the same way: the GPU piece must not be requested
  either.
- A GPU-less run must still show the fallback (the stills, the still picture);
  assert on it in the same test.

**See also.** "Guard the light page and the loader table with source tests",
the source-side check of the same split; "Verify the split in the browser's
network log" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md; the CodeBrix.WebPlatform.PlayTest
AGENT-README.txt, sections NETWORK: OBSERVATION, INTERCEPTION, WEBSOCKETS,
CONSOLE and WEBGPU.
