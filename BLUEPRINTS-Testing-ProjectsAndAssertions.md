# CodeBrix.WebPlatform Blueprints: Testing: projects, assertions and xUnit idioms

These recipes cover the ground every .NET test in the samples stands on. The
first section sets up the test projects: one per library and one for the API,
xUnit v3 with SilverAssertions, the repository's global.json choosing
Microsoft.Testing.Platform so `dotnet test --solution` works the same in every
sample, a Tests folder in the solution, and the naming the samples follow for
files, classes and methods. A table compares what each sample in the family
tests, so you can find the one closest to what you are about to write.

The middle section is about SilverAssertions as the samples use it: values,
identity and null; collections in order or as a set; strings by fragment,
prefix, pattern or length; async code that must throw; and a JSON body pinned
member by member, which tests the wire contract rather than the C# model. The
last section is the xUnit v3 idioms: facts and inline-data theories, a class
fixture that shares one database or one host per test class, the test's
cancellation token passed to every call that waits, and the rule that a test
whose outside dependency is missing fails loudly instead of skipping.

Reach for this file when you create a test project, when you are choosing an
assertion, or when you want a new test to read like the ones beside it. For
hosting the backend and testing its endpoints, security and hubs, go to the
endpoints file; for the PostgreSQL container and the per-class databases, the
database containers file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Set up the backend's test projects](#set-up-the-backends-test-projects)
- [Run the tests on Microsoft.Testing.Platform from the repository's global.json](#run-the-tests-on-microsofttestingplatform-from-the-repositorys-globaljson)
- [Put the test projects in a Tests folder of the sample's solution](#put-the-test-projects-in-a-tests-folder-of-the-samples-solution)
- [Name test files, classes and methods the way the samples do](#name-test-files-classes-and-methods-the-way-the-samples-do)
- [Compare what each sample tests](#compare-what-each-sample-tests)
- [Assert equality, identity and null with Be, BeSameAs and BeNull](#assert-equality-identity-and-null-with-be-besameas-and-benull)
- [Assert collections: in order with Equal, as a set with BeEquivalentTo](#assert-collections-in-order-with-equal-as-a-set-with-beequivalentto)
- [Assert strings: Contain, StartWith, EndWith, MatchRegex and HaveLength](#assert-strings-contain-startwith-endwith-matchregex-and-havelength)
- [Assert that async code throws, and check its fields](#assert-that-async-code-throws-and-check-its-fields)
- [Pin a JSON body's member names and values without deserializing it](#pin-a-json-bodys-member-names-and-values-without-deserializing-it)
- [Write facts, and theories whose cases are inline data](#write-facts-and-theories-whose-cases-are-inline-data)
- [Share one database or one host per test class with a class fixture](#share-one-database-or-one-host-per-test-class-with-a-class-fixture)
- [Pass the test's cancellation token to every call that waits](#pass-the-tests-cancellation-token-to-every-call-that-waits)
- [Fail, never skip, when a test's outside dependency is missing](#fail-never-skip-when-a-tests-outside-dependency-is-missing)

## Related blueprints

- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - the real backend in a test host, every kind of endpoint, sign-in and the hubs
- [BLUEPRINTS-Testing-DatabaseContainers.md](BLUEPRINTS-Testing-DatabaseContainers.md) - the throw-away PostgreSQL container, one database per test class, repository tests
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - build-program tests, native frontend tests, in-page self-tests and browser checklists
- [BLUEPRINTS-Testing-MockingBasics.md](BLUEPRINTS-Testing-MockingBasics.md) - unit tests with mocks, beside the tests that run the real thing
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the solution and folder layout the test projects slot into
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## Setting up the test projects

### Set up the backend's test projects

**Also seen in.** the build program's test project (references the real backend
as well); `WorkSite.DataAccess.Tests.csproj` (the data library, CodeBrix.Docker,
xUnit v3 and SilverAssertions, without the ASP.NET Core test host); the test
projects of the samples in the add-in repositories

**When you want this.** Adding tests to a platform backend: one test project
per library and one for the API, all in the application's solution so
`dotnet test --solution` runs them.

**The shape.** Each test project sits under `backend/tests/` and references
the one project it tests. They use xUnit v3 (which makes a test project an
executable, hence `OutputType Exe`) and SilverAssertions for fluent
assertions; the database and API tests add CodeBrix.Docker (for a
throw-away PostgreSQL container) and the API tests add ASP.NET Core's
`Microsoft.AspNetCore.Mvc.Testing` (for `WebApplicationFactory`). Each
library's `InternalsVisibleTo.cs` opens its internals to its own test
project.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/WorkSite.Api.Tests.csproj -->
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <Nullable>disable</Nullable>
  <ImplicitUsings>disable</ImplicitUsings>
  <OutputType>Exe</OutputType>
  <IsPackable>false</IsPackable>
  <RootNamespace>WorkSite.Api.Tests</RootNamespace>
</PropertyGroup>

<ItemGroup>
  <ProjectReference Include="..\..\WorkSite.Api\WorkSite.Api.csproj" />
</ItemGroup>

<ItemGroup>
  <PackageReference Include="(the CodeBrix.Docker package)" Version="..." />
  <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="..." />
  <PackageReference Include="Microsoft.NET.Test.Sdk" Version="..." />
  <PackageReference Include="(the SilverAssertions package)" Version="..." />
  <PackageReference Include="xunit.runner.visualstudio" Version="...">
    <PrivateAssets>all</PrivateAssets>
    <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
  </PackageReference>
  <PackageReference Include="xunit.v3" Version="..." />
</ItemGroup>
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/InternalsVisibleTo.cs
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("WorkSite.DataAccess.Tests")]
```

**Watch for.**
- The tests follow one layout: `//Arrange`, `//Act`, `//Assert` comments,
  file names `<ClassUnderTest>Tests.cs`, method names in snake case
  (`MemberName_snake_case_description` or `snake_case_description`), and
  `TestContext.Current.CancellationToken` passed to every awaited call.
- The Core tests need nothing but the Core project: pure rules
  (`ClientColors`, `ReportPeriods`) are tested with `[Theory]` and
  `[InlineData]`, including edge cases such as a week across a year boundary
  and a leap-year February.
- The project file is the source of truth for the package identifiers and
  versions.
- Nothing is installed on the machine for the database tests but Docker
  itself: the CodeBrix.Docker library talks to the daemon over its socket or
  pipe. It needs a reachable LINUX daemon (Docker Desktop in Linux-container
  mode on Windows and macOS) and finds it through `DOCKER_HOST` or the
  platform default. It needs the `docker` CLI only for a few operations; of
  those the tests use only `PullAsync`, and that only when an anonymous pull
  is refused (CodeBrix.Docker AGENT-README, WHAT MUST BE PRESENT AT RUN TIME).
- Each database test project starts its OWN container (the two
  `PostgresServer` classes differ only in namespace and project label), so
  the two projects can run side by side.

**See also.** "Run the tests on Microsoft.Testing.Platform from the
repository's global.json"; "Name test files, classes and methods the way the
samples do"; "Find out whether Docker is there, and fail with a message that
says what to do" in BLUEPRINTS-Testing-DatabaseContainers.md.

### Run the tests on Microsoft.Testing.Platform from the repository's global.json

**Also seen in.** the global.json of CodeBrix.WebPlatform.GameEngine, .WebGpu,
.Audio and .Plotter (the same "test" section); every sample's
MAINTAINER-README.txt (`dotnet test --solution <Sample>.slnx`)

**When you want this.** You want `dotnet test` to run xUnit v3 tests through
Microsoft.Testing.Platform, with the same command in every sample.

**The shape.** The samples carry no global.json, runsettings or
xunit.runner.json of their own: the repository root's global.json applies to
everything below it, and its `test` section picks Microsoft.Testing.Platform as
the runner. With that runner the solution is named with `--solution`.

**Code.**

From `CodeBrix.WebPlatform/global.json`:

```json
    "test": {
        "runner": "Microsoft.Testing.Platform"
    }
```

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
The backend alone builds and tests with plain dotnet:

    dotnet build WorkSite.slnx
    dotnet test --solution WorkSite.slnx

The backend tests start a throw-away PostgreSQL container through
CodeBrix.Docker and fail (they do not skip) when Docker is not available.
```

**Watch for.**
- The same global.json also pins the SDK band (its `sdk` section); a sample
  copied out of the repository needs a global.json with both sections.
- No sample has a runner configuration file: parallelism, timeouts and
  culture are xUnit v3's defaults.

**See also.** "Set up the backend's test projects"; "Put the test projects in
a Tests folder of the sample's solution".

### Put the test projects in a Tests folder of the sample's solution

**Also seen in.** BrixInvaders.slnx and every other sample solution with tests

**When you want this.** `dotnet test --solution` should find every test project
of the sample, and an IDE should show them apart from the projects that ship.

**The shape.** The sample's .slnx has a `/Tests/` folder listing every test
project, including the build program's tests, which live beside the build
program (build/WorkSite.BuildFrontend.Tests) rather than under backend/tests.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/WorkSite/WorkSite.slnx -->
<Solution>
  <Folder Name="/Tests/">
    <Project Path="backend/tests/WorkSite.Api.Tests/WorkSite.Api.Tests.csproj" />
    <Project Path="backend/tests/WorkSite.Core.Tests/WorkSite.Core.Tests.csproj" />
    <Project Path="backend/tests/WorkSite.DataAccess.Tests/WorkSite.DataAccess.Tests.csproj" />
    <Project Path="build/WorkSite.BuildFrontend.Tests/WorkSite.BuildFrontend.Tests.csproj" />
  </Folder>
  <Project Path="backend/libs/WorkSite.Core/WorkSite.Core.csproj" />
  <Project Path="backend/libs/WorkSite.DataAccess/WorkSite.DataAccess.csproj" />
  <Project Path="backend/WorkSite.Api/WorkSite.Api.csproj" />
  <Folder Name="/Build/">
    <Project Path="build/WorkSite.BuildFrontend/WorkSite.BuildFrontend.csproj" />
```

**Watch for.** The build program's test project references the backend
project too (to map its contract), so building the Tests folder builds the
backend.

### Name test files, classes and methods the way the samples do

**Also seen in.** every sample test project

**When you want this.** You are writing the first tests of a project and want
names a reader can scan as sentences in the test runner's output.

**The shape.** One test class per file, named `<ClassUnderTest>Tests`, in a
folder that mirrors what it tests (WorkSite.Api.Tests has Endpoints/, Auth/,
Security/, Hosting/, Hubs/, Scenarios/ and Infrastructure/; the data-access
tests have Repositories/, Schema/, Seeding/). A method is named
`MemberName_snake_case_description` when it tests one member, or a plain
`snake_case_description` when it states a rule. Bodies are marked with
`//Arrange`, `//Act` and `//Assert` comments (no space after the slashes),
leaving out the parts a test does not have; a one-line rule is an
expression-bodied fact.

**Code.**

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
  - Tests are xUnit v3 with SilverAssertions; files named
    <ClassUnderTest>Tests.cs; methods MemberName_snake_case_description or
    snake_case_description.
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Core.Tests/Models/ClientColorsTests.cs
using SilverAssertions;
using WorkSite.Core.Models;
using Xunit;

namespace WorkSite.Core.Tests.Models;

public class ClientColorsTests
{
    [Fact]
    public void All_lists_the_ten_contract_colours()
        => ClientColors.All.Should().Equal("slate", "red", "orange", "amber", "green", "teal", "sky", "indigo", "violet", "pink");

    [Theory]
    [InlineData("teal", true)]
    [InlineData("Teal", false)]
    [InlineData("blue", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValid_accepts_only_listed_lower_case_colours(string color, bool expected)
        => ClientColors.IsValid(color).Should().Be(expected);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ClientsEndpointsTests.cs
    [Fact]
    public async Task get_by_id_answers_200_or_404()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var id = await TestUsers.CreateClientAsync(client, "Findable");

        //Act
        var found = await client.GetAsync("/api/clients/" + id);
        var missing = await client.GetAsync("/api/clients/" + Guid.NewGuid());

        //Assert
        found.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(found)).GetProperty("name").GetString().Should().Be("Findable");
        await missing.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }
```

**Watch for.**
- Endpoint tests start with the HTTP verb (`post_creates_...`,
  `get_by_id_answers_200_or_404`), hub tests with the hub method (`Estimate_...`,
  `Now_...`), repository tests with the method (`CreateAsync_...`): the runner's
  output then groups by what is being exercised.
- Scenario classes that walk a whole story end in `Scenario`
  (UserIsolationScenario, UserIsolationOverHttpScenario), not `Tests`.
- PlotterDemo, AudioDemo, SoundAndPicture and GraphicsDemo write explicit types
  (`AudioFile music = ...`); WorkSite and the game samples use `var`. Both
  build without warnings; follow the project you are in.

### Compare what each sample tests

**When you want this.** You want to find the sample whose tests look most like
what you are about to write.

**The shape.** One row per sample with .NET tests (ControlGallery's browser
tests are covered in the CodeBrix.WebPlatform.PlayTest blueprints). Each
sample lives in the repository named in the first column.

| Sample (repository) | Test projects | Host | Database | What is tested |
|---|---|---|---|---|
| WorkSite (WebPlatform) | Api.Tests, DataAccess.Tests, Core.Tests, BuildFrontend.Tests | WebApplicationFactory, in memory | PostgreSQL container per run, database per class | every REST action (shapes, validation, 404/409, paging, CSV), auth and cookies, refresh rotation, request marker, rate limits, security headers, static files and an unbuilt frontend, startup configuration, every hub (invoke, push, streams, Origin, sign-in), repositories, migrations, seeding, user isolation, pure rules, the build program and the contract map |
| SoundAndPicture (WebPlatform) | Assets.Tests | none | none | sound library names, content types, ETags, FLAC header facts (mono, seamless loop length) |
| BrixInvaders (GameEngine) | Api.Tests, Assets.Tests | Kestrel on a free port | none | file source vs the game crate's manifest, every file's stream and tag, hostile names, cancellation, concurrency; over HTTP: whole file, range, 416, Brotli with weak ETag, 304, 404 |
| GoddessTempleDiscovery (GameEngine) | Api.Tests, Journal.Tests, Assets.Tests | none | none | journal shelf with a clock function, record validator with hostile input, PDF content and fonts, SVG-to-PDF, art catalogue, file source |
| GameEngineDemo (GameEngine) | Assets.Tests | none | none | every name the frontend's Rust asks for is served, content types, strong ETags, licences beside packs |
| GraphicsDemo (WebGpu) | Assets.Tests | none | none | model files and their external files, models built in code, morph targets, Lottie, pictures, SVG documents, environments, fonts, captions |
| AudioDemo (Audio) | Assets.Tests | none | none | effect and track names, content types, magic bytes, ETags, missing-folder message |
| PlotterDemo (Plotter) | Station.Tests, Assets.Tests | none | none | deterministic weather readings, ranges, formula within tolerance; fonts by name, read once, licences |
| ApplicationSplitter (WebPlatform) | none | - | - | checked by building and in a browser |
| CardsAndDiceDemo (GameEngine) | none | - | - | an in-page walkthrough (?selftest) |

**Watch for.** Only WorkSite needs Docker for its tests; every other sample's
.NET tests run anywhere the SDK is installed.

## Assertions with SilverAssertions

### Assert equality, identity and null with Be, BeSameAs and BeNull

**Also seen in.** every sample; BeSameAs in PlotterDemo FontLibraryTests,
GoddessTempleDiscovery JournalShelfTests, BrixInvaders FindFile, GraphicsDemo
ModelLibraryTests

**When you want this.** Nearly every assertion in the samples: a value equals
what the contract says, an object is the one the cache handed out before, a
lookup found nothing.

**The shape.** `using SilverAssertions;` is the only using needed.
`x.Should().Be(expected)` for values (strings, numbers, enums, dates, Guids);
`BeTrue()` / `BeFalse()` for flags; `BeNull()` / `NotBeNull()`; `BeSameAs` when
the test is about the same instance (read once, cached). Records are compared
member by member with `Be`, not as whole objects.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/TimeEntryRepositoryTests.cs
    [Fact]
    public async Task CreateAsync_stores_the_entry_with_project_and_client_names()
    {
        //Arrange
        var user = await TestData.UserAsync(_database.DataSource);
        var client = await TestData.ClientAsync(_database.DataSource, user.Id, "Riverbend");
        var project = await TestData.ProjectAsync(_database.DataSource, user.Id, client.Id, "Reminders");

        //Act
        var entry = await TestData.EntryAsync(_database.DataSource, user.Id, project.Id, new DateOnly(2026, 11, 16), 3.75m,
            billable: false, description: "Templates");

        //Assert
        entry.ProjectId.Should().Be(project.Id);
        entry.ProjectName.Should().Be("Reminders");
        entry.ClientId.Should().Be(client.Id);
        entry.ClientName.Should().Be("Riverbend");
        entry.WorkDate.Should().Be(new DateOnly(2026, 11, 16));
        entry.Hours.Should().Be(3.75m);
        entry.IsBillable.Should().BeFalse();
        entry.Description.Should().Be("Templates");
        entry.UpdatedAt.Should().Be(entry.CreatedAt);
    }
```

```csharp
// From CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/tests/PlotterDemo.Assets.Tests/FontLibraryTests.cs
    [Fact]
    public void GetFont_reads_a_font_once_and_hands_out_the_same_file_again()
    {
        //Arrange
        FontFile first = Library.GetFont("roboto-regular.ttf");

        //Act
        FontFile second = Library.GetFont("ROBOTO-REGULAR.TTF");

        //Assert
        second.Should().BeSameAs(first);
        first.ETag.Should().StartWith("\"").And.EndWith("\"");
        first.ETag.Length.Should().Be(66);
    }
```

**Watch for.**
- GraphicsDemo also writes `ReferenceEquals(first, again).Should().BeTrue();`;
  `BeSameAs` says the same thing with a failure message that names both objects.
- `Be` on a decimal compares the value exactly (`7.5m`); the endpoint tests
  read JSON numbers with `GetDecimal()` so that a money or hours figure is
  compared without floating-point rounding.
- A chained `.And` keeps asserting on the same subject
  (`StartWith("\"").And.EndWith("\"")`).

### Assert collections: in order with Equal, as a set with BeEquivalentTo

**Also seen in.** every sample; BeInAscendingOrder(StringComparer.Ordinal) in
BrixInvaders and GameEngineDemo; OnlyHaveUniqueItems in BrixInvaders,
GoddessTempleDiscovery; ContainInOrder in WorkSite ContainerStepTests

**When you want this.** A list endpoint, a query, a name list or a set of
error fields must be checked.

**The shape.** Pick the assertion by what the contract promises:
- `Equal(...)` when ORDER is part of it (sorted lists, newest first, error
  fields the helper sorts);
- `BeEquivalentTo(...)` when only the SET matters (the property names of a JSON
  body, the files on disk);
- `OnlyContain(predicate)` for a rule every item keeps, chained with
  `.And.HaveCount(n)` when the count matters too;
- `ContainSingle().Which` to assert one item and then look inside it;
- `BeInAscendingOrder(...)` (with a key selector or a comparer) and
  `OnlyHaveUniqueItems()` for ordering and duplicate rules;
- `ContainInOrder(...)` for a subsequence (command-line arguments).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/TimeEntryRepositoryTests.cs
        //Assert
        firstPage.TotalCount.Should().Be(10);
        firstPage.TotalHours.Should().Be(15m);
        firstPage.Page.Should().Be(1);
        firstPage.PageSize.Should().Be(4);
        firstPage.Items.Select(e => e.WorkDate.Day).Should().Equal(10, 9, 8, 7);
        lastPage.Items.Select(e => e.WorkDate.Day).Should().Equal(2, 1);
        lastPage.TotalHours.Should().Be(15m);
        ranged.Items.Select(e => e.WorkDate.Day).Should().Equal(7, 6, 5, 4, 3);
        ranged.TotalHours.Should().Be(7.5m);
        clientOnly.Items.Should().OnlyContain(e => e.ClientId == clientA.Id).And.HaveCount(5);
        projectOnly.Items.Should().OnlyContain(e => e.ProjectId == projectB.Id).And.HaveCount(5);
        nonBillable.Items.Select(e => e.WorkDate.Day).Should().Equal(10, 9, 8, 7);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/ReportRepositoryTests.cs
        //Assert
        november.TotalHours.Should().Be(6.75m);
        smallClient.Rows.Should().ContainSingle().Which.Label.Should().Be("Pro bono");
        buildOnly.TotalHours.Should().Be(6.5m);
        buildOnly.EntryCount.Should().Be(2);
```

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/tests/BrixInvaders.Assets.Tests/BrixInvadersFileSourceTests.cs
    [Fact]
    public void FileNames_are_the_files_below_Kenney_and_Music_of_the_project_folder()
    {
        //Arrange
        var projectFolder = Path.Combine(SampleFolder.Path, "backend", "BrixInvaders.Assets");

        //Act
        var onDisk = new[] { "Kenney", "Music" }
            .SelectMany(top => Directory.GetFiles(Path.Combine(projectFolder, top), "*", SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(projectFolder, path).Replace(Path.DirectorySeparatorChar, '/'))
            .ToList();

        //Assert
        BrixInvadersFileSource.FileNames.Should().BeEquivalentTo(onDisk);
        BrixInvadersFileSource.FileNames.Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Fact]
    public void ListFiles_lists_every_name_once_in_ordinal_order()
    {
        //Act
        var names = Source.ListFiles().Select(f => f.Name).ToList();

        //Assert
        names.Should().Equal(BrixInvadersFileSource.FileNames);
        names.Should().OnlyHaveUniqueItems();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/Steps/ContainerStepTests.cs
    [Fact]
    public void ComposeArguments_always_name_our_compose_file_and_settings_file()
    {
        //Arrange
        var paths = new BuilderPaths(new WorkSiteLayout(Path.Combine(Path.GetTempPath(), "repo", "samples", "WorkSite")));
        var step = new ContainerStep(new ToolRunner(null), paths);

        //Act
        var arguments = step.ComposeArguments("up", "--detach");

        //Assert
        arguments.Should().ContainInOrder("compose", "--file", paths.ComposeFile, "--env-file", paths.EnvFile, "up", "--detach");
    }
```

**Watch for.**
- `BeEquivalentTo` ignores order; use it only where order does not matter
  (SilverAssertions AGENT-README, COMMON PITFALLS 7).
- `OnlyContain` passes on an EMPTY collection (SilverAssertions
  AGENT-README, COLLECTION ASSERTIONS); the samples chain `.And.HaveCount(5)` or assert the count first
  where an empty answer would be a bug. `ids.Skip(1).Should().OnlyContain(...)`
  in JournalShelfTests relies on the loop having added items.
- Ordinal order is stated (`StringComparer.Ordinal`) because the file sources
  list names in ordinal order on every platform.
- `ErrorFields()` (WorkSite's helper) sorts the field names ordinally, which is
  why validation tests can use `Equal` on them.

### Assert strings: Contain, StartWith, EndWith, MatchRegex and HaveLength

**Also seen in.** GoddessTempleDiscovery JournalShelfTests and JournalPdfBuilderTests
(MatchRegex), AudioDemo/SoundAndPicture/PlotterDemo (ETag StartWith/EndWith)

**When you want this.** A header, a cookie, a generated secret, an id or a
message has a format rather than one exact value.

**The shape.** `Contain` / `NotContain` for a fragment, `StartWith` /
`EndWith` for a prefix or suffix (a UTC timestamp ends with "Z"),
`MatchRegex` for a whole format (a 32-hex id, a 64-hex ETag), `HaveLength` for
generated secrets, `NotBeNullOrWhiteSpace` / `NotBeNullOrEmpty` for "something
is there", `BeEmpty()` for an empty body.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthCookieTests.cs
    [Fact]
    public async Task sign_in_sets_an_http_only_secure_strict_access_cookie_on_the_api_path()
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        await TestUsers.RegisterAsync(client);

        //Assert
        var access = Header(client, "ws_access");
        access.Should().Contain("path=/api;");
        access.Should().Contain("httponly");
        access.Should().Contain("secure");
        access.Should().Contain("samesite=strict");
        ExpiresIn(access).Should().BeCloseTo(TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(1));
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/EnvFileTests.cs
    [Fact]
    public void CreateFromExample_fills_every_empty_secret_and_keeps_the_rest()
    {
        //Act
        var text = EnvFile.CreateFromExample(Example, "/home/someone/.aspnet/https/worksite-dev.pfx");
        var values = EnvFile.Parse(text);

        //Assert
        text.Should().StartWith("# comment\n");
        values["WORKSITE_DB_PASSWORD"].Should().HaveLength(24);
        values["WORKSITE_JWT_SIGNING_KEY"].Should().HaveLength(48);
        values["WORKSITE_CERT_PASSWORD"].Should().HaveLength(24);
        values["WORKSITE_DEMO_PASSWORD"].Should().HaveLength(12);
        values["WORKSITE_CERT_FILE"].Should().Be("/home/someone/.aspnet/https/worksite-dev.pfx");
        values["WORKSITE_HTTPS_PORT"].Should().Be("8443");
        values["WORKSITE_DEMO_USERNAME"].Should().Be("demo");
        EnvFile.MissingKeys(values).Should().BeEmpty();
    }
```

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/GoddessTempleDiscovery/tests/GoddessTempleDiscovery.Api.Tests/JournalShelfTests.cs
    [Fact]
    public void Build_keeps_the_pdf_under_a_new_id_with_the_journals_file_name()
    {
        //Arrange
        var shelf = Shelf();

        //Act
        var (id, pdf) = shelf.Build(Record(), TestContext.Current.CancellationToken);

        //Assert
        id.Should().MatchRegex("^[0-9a-f]{32}$");
        shelf.Find(id).Should().BeSameAs(pdf);
        pdf.FileName.Should().Be("Goddess Temple Discovery - Field Journal 2026-11-28.pdf");
        System.Text.Encoding.ASCII.GetString(pdf.Bytes, 0, 5).Should().Be("%PDF-");
    }
```

**Watch for.**
- The cookie test lower-cases the Set-Cookie header and appends ";" in its
  helper so `Contain("path=/api;")` cannot match `path=/api/auth`.
- WorkSite's ClockHubTests write `Regex.IsMatch(...).Should().BeTrue()`;
  `MatchRegex` gives a failure message that shows the string, which the bare
  boolean does not.
- `WithMessage` on exceptions takes a wildcard pattern (`*` and `?`), not a
  regular expression (SoundAndPicture's `A_missing_folder_is_reported_with_what_to_do`
  in "Test an assets library against the real files copied beside the tests",
  BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

**See also.** "Assert that async code throws, and check its fields".

### Assert that async code throws, and check its fields

**Also seen in.** WorkSite hub tests (`ThrowAsync<HubTestException>`), BrixInvaders
(`ThrowAsync<OperationCanceledException>` for a cancelled token)

**When you want this.** A repository, a migrator or a hub call must fail with a
typed exception whose properties (a field name, a version) the API turns into
the error body.

**The shape.** A `Func<Task> act = () => ...;`, then
`await act.Should().ThrowAsync<T>()`. The awaited result's `.Which` is the
exception, so the one-liner is
`(await act.Should().ThrowAsync<T>()).Which.Field.Should().Be("...")`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/TimeEntryRepositoryTests.cs
    [Fact]
    public async Task CreateAsync_rejects_another_users_project()
    {
        //Arrange
        var owner = await TestData.UserAsync(_database.DataSource);
        var intruder = await TestData.UserAsync(_database.DataSource);
        var client = await TestData.ClientAsync(_database.DataSource, owner.Id);
        var project = await TestData.ProjectAsync(_database.DataSource, owner.Id, client.Id);

        //Act
        Func<Task> act = () => TestData.EntryAsync(_database.DataSource, intruder.Id, project.Id, new DateOnly(2026, 11, 2), 1m);

        //Assert
        (await act.Should().ThrowAsync<ReferenceNotFoundException>()).Which.Field.Should().Be("projectId");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Schema/DatabaseMigratorTests.cs
        //Act
        Func<Task> act = () => migrator.MigrateAsync(TestContext.Current.CancellationToken);

        //Assert
        var failure = await act.Should().ThrowAsync<MigrationFailedException>();
        failure.Which.Version.Should().Be(2);
        failure.Which.InnerException.Should().BeOfType<PostgresException>();
        (await migrator.GetCurrentVersionAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await TablesAsync(connectionString)).Should().NotContain("half_done");
```

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/tests/BrixInvaders.Assets.Tests/BrixInvadersFileSourceTests.cs
    [Fact]
    public async Task OpenReadAsync_throws_when_canceled()
    {
        //Arrange
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        //Act
        var act = async () => await Source.OpenReadAsync("Music/out-of-the-flood.ogg", canceled.Token);

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
```

**Watch for.**
- An async assertion that is not awaited passes silently (SilverAssertions
  AGENT-README, COMMON PITFALLS 4). Every `ThrowAsync` in the samples is awaited.
- `Throw<T>` exists only for `Action` and `Func<T>`; a `Func<Task>` offers
  `ThrowAsync<T>` (same pitfall).
- To test cancellation, cancel the source BEFORE the call
  (`await canceled.CancelAsync()`), as BrixInvaders does; the call must then
  throw at once rather than race a timer.

### Pin a JSON body's member names and values without deserializing it

**Also seen in.** every WorkSite endpoint and hub test; BrixInvaders
FileSourceServingTests (the file list)

**When you want this.** You test an endpoint's wire contract, not the C# model:
a renamed property, an extra field or a null where the frontend expects a value
must fail the test even if the model still round-trips.

**The shape.** Read the body into a `JsonElement` (WorkSite's
`ApiClient.JsonAsync`), assert the SET of member names with
`EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(...)`, then read
each value with `GetProperty(...).GetString()` / `GetDecimal()` /
`GetBoolean()` / `GetInt32()` and `ValueKind` for an explicit null. The samples
use no object-graph `BeEquivalentTo` against a C# object.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/ProjectsEndpointsTests.cs
    [Fact]
    public async Task post_creates_a_project_and_answers_201_with_the_contract_shape()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client, "Cedar");

        //Act
        var response = await client.PostAsync("/api/projects", new
        {
            clientId,
            name = "Portal",
            description = "Client portal",
            hourlyRate = 140.5m,
            isBillable = true,
        });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await ApiClient.JsonAsync(response);
        body.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            "id", "clientId", "clientName", "name", "description", "hourlyRate", "isBillable", "isArchived", "createdAt", "totalHours");
        body.GetProperty("clientId").GetString().Should().Be(clientId);
        body.GetProperty("clientName").GetString().Should().Be("Cedar");
        body.GetProperty("hourlyRate").GetDecimal().Should().Be(140.5m);
        body.GetProperty("isBillable").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task post_accepts_a_null_rate_and_defaults_billable_to_true()
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var clientId = await TestUsers.CreateClientAsync(client);

        //Act
        var response = await client.PostAsync("/api/projects", new { clientId, name = "No rate", hourlyRate = (decimal?)null });

        //Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await ApiClient.JsonAsync(response);
        body.GetProperty("hourlyRate").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("isBillable").GetBoolean().Should().BeTrue();
        body.GetProperty("description").GetString().Should().Be("");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ApiClient.cs
    /// <summary>Reads a response body as JSON.</summary>
    /// <param name="response">The response.</param>
    /// <returns>The root element.</returns>
    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
```

**Watch for.**
- `JsonAsync` clones the root element before the document is disposed; a
  `JsonElement` from a disposed `JsonDocument` cannot be read.
- Timestamps are asserted as text (`EndWith("Z")`), which is what the browser
  receives; dates without time are compared as `yyyy-MM-dd` strings.
- `TryGetProperty("passwordHash", out _).Should().BeFalse()` (AuthEndpointsTests)
  is the form for "this member must never appear".

## xUnit v3 idioms

### Write facts, and theories whose cases are inline data

**Also seen in.** every sample; theories over routes in WorkSite's security and
hub tests, over file names in BrixInvaders, over Lottie names in GraphicsDemo

**When you want this.** One rule with several inputs: dates around week and
year boundaries, hours just outside a range, every protected route.

**The shape.** `[Fact]` for one case, `[Theory]` with one `[InlineData]` per
case for many. A trailing comment on an `[InlineData]` line says why the case
is there. Attribute arguments must be constants, so a decimal case is written
as a double and cast inside the test; dates are written as strings and parsed.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Core.Tests/Models/ReportPeriodsTests.cs
    [Theory]
    [InlineData("2026-11-16", "2026-11-16")] //Monday
    [InlineData("2026-11-18", "2026-11-16")] //Wednesday
    [InlineData("2026-11-22", "2026-11-16")] //Sunday belongs to the week that started on Monday
    [InlineData("2026-03-01", "2026-02-23")] //across a month boundary
    [InlineData("2027-01-01", "2026-12-28")] //across a year boundary
    public void StartOfWeek_is_the_monday_on_or_before_the_date(string date, string monday)
        => ReportPeriods.StartOfWeek(DateOnly.Parse(date)).Should().Be(DateOnly.Parse(monday));
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/TimeEntriesEndpointsTests.cs
    [Theory]
    [InlineData(0, "hours")]
    [InlineData(-1, "hours")]
    [InlineData(24.01, "hours")]
    [InlineData(1.125, "hours")]
    public async Task post_rejects_hours_outside_the_contract(double hours, string field)
    {
        //Arrange
        using var client = _factory.CreateApiClient();
        await TestUsers.RegisterAsync(client);
        var projectId = await TestUsers.CreateProjectAsync(client, await TestUsers.CreateClientAsync(client));

        //Act
        var response = await client.PostAsync("/api/time-entries",
            new { projectId, workDate = "2026-11-16", hours = (decimal)hours });

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        problem.ErrorFields().Should().Equal(field);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthEndpointsTests.cs
    [Theory]
    [InlineData("ab")]
    [InlineData("thirty-three-characters-long-name")]
    [InlineData("bad!name")]
    [InlineData("名前名前")]
    public async Task register_rejects_usernames_outside_the_allowed_pattern(string username)
    {
        //Arrange
        using var client = _factory.CreateApiClient();

        //Act
        var response = await client.PostAsync("/api/auth/register", new
        {
            firstName = "A",
            lastName = "B",
            email = TestUsers.NewUsername() + "@example.com",
            username,
            password = TestUsers.Password,
        });

        //Assert
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        problem.ErrorFields().Should().Equal("username");
    }
```

**Watch for.**
- `[InlineData(null, false)]` is how the samples pass a null case
  (ClientColorsTests); the parameter must be a reference or nullable type.
- Non-ASCII cases (a username in another script) are written straight into the
  attribute; the files are UTF-8.
- The samples use no `MemberData`, `ClassData` or `TheoryData`: every case
  is a constant.
- A theory over routes (`[InlineData("GET", "/api/clients")]`) runs each route
  as its own test in the report, so one failing route does not hide the rest.

### Share one database or one host per test class with a class fixture

**Also seen in.** every WorkSite Api and DataAccess test class
(`IClassFixture<ApiFactory>`, `IClassFixture<DatabaseFixture>`); BrixInvaders
(`IClassFixture<RunningBackend>`)

**When you want this.** Setting up costs real time (a migrated database, a
started host) and the tests of one class can share it without stepping on each
other.

**The shape.** The fixture class implements xUnit v3's `IAsyncLifetime`
(`ValueTask InitializeAsync()` and `ValueTask DisposeAsync()`). The test class
declares `IClassFixture<TFixture>` and takes the fixture in its constructor;
xUnit builds one fixture per class, before the first test, and disposes it
after the last. The test class builds the object under test from the fixture in
its constructor - xUnit makes a NEW test-class instance for every test.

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

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.DataAccess.Tests/Repositories/SessionRepositoryTests.cs
public class SessionRepositoryTests : IClassFixture<DatabaseFixture>
{
    private readonly SessionRepository _sessions;
    private readonly DatabaseFixture _database;

    public SessionRepositoryTests(DatabaseFixture database)
    {
        _database = database;
        _sessions = new SessionRepository(database.DataSource);
    }
```

A WebApplicationFactory is already disposable; WorkSite's factory adds
`IAsyncLifetime` for its own set-up and overrides `DisposeAsync` to stop the
host first and then delete its temporary content root:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/WorkSiteApiFactory.cs
    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (ContentRoot != null && Directory.Exists(ContentRoot))
        {
            Directory.Delete(ContentRoot, recursive: true);
        }

        GC.SuppressFinalize(this);
    }
```

**Watch for.**
- Because the test class is new for every test, per-test state (an instance
  field such as JournalShelfTests' `_now`) is fresh each time; per-class state
  lives in the fixture.
- Test classes run in parallel with each other by default (xUnit v3); a class
  fixture is shared only inside its class, so WorkSite gives every class its
  own database and keeps tests in one class apart with unique users.
- The samples use no collection fixtures (`ICollectionFixture`,
  `[Collection]`); a resource shared by the whole run is a lazily started
  static cleaned up by an assembly fixture (see "Remove the test container
  when the run ends, and orphans from crashed runs" in
  BLUEPRINTS-Testing-DatabaseContainers.md).

**See also.** "Give each test class its own migrated database" in
BLUEPRINTS-Testing-DatabaseContainers.md; "Host the real backend in tests with
its own content root and a fake built frontend" in
BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md.

### Pass the test's cancellation token to every call that waits

**Also seen in.** every async test in every sample
(`TestContext.Current.CancellationToken`)

**When you want this.** Always, in xUnit v3: when a run is cancelled or a test
times out, the awaited HTTP call, file read or socket read stops at once
instead of holding the run.

**The shape.** xUnit v3's `TestContext.Current.CancellationToken` is passed
to every awaited API that takes a token - inside helpers too, so tests
themselves stay short. Where a helper needs its own deadline, it links a source
to the test's token, sets `CancelAfter`, and turns ITS timeout into a
`TimeoutException` while letting the test's own cancellation through.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/ApiClient.cs
    /// <summary>Sends a request with the jar's cookies and stores the cookies of the response.</summary>
    /// <param name="request">The request.</param>
    /// <param name="withRequestedWith">Whether to send X-Requested-With.</param>
    /// <returns>The response.</returns>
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
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/HubTestConnection.cs
    /// <summary>Waits for the next message the hub sends with a given name.</summary>
    /// <param name="target">The message name, such as <c>Tick</c>.</param>
    /// <param name="timeout">How long to wait.</param>
    /// <returns>The message's arguments.</returns>
    /// <exception cref="TimeoutException">No such message arrived in time.</exception>
    public async Task<JsonElement[]> NextAsync(string target, TimeSpan timeout)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            return await Channel(target).Reader.ReadAsync(limit.Token);
        }
        catch (OperationCanceledException) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"No '{target}' message arrived within {timeout.TotalSeconds:0.#} s.");
        }
    }
```

**Watch for.**
- xUnit v3's analyzers warn when a token-taking call in a test is given no
  token; passing `TestContext.Current.CancellationToken` everywhere keeps the
  build free of warnings.
- A test that must observe cancellation of the code under test makes its own
  cancelled source (BrixInvaders `OpenReadAsync_throws_when_canceled`) rather
  than using the test's token.

### Fail, never skip, when a test's outside dependency is missing

**Also seen in.** GoddessTempleDiscovery JournalPdfBuilderTests (an environment
variable that only ADDS an output, never skips)

**When you want this.** Tests need Docker (or another outside service). A
skipped test reads as green in a summary; a missing service should be loud.

**The shape.** The samples use no skipping at all (no `Skip`, `SkipUnless`,
`Assert.Skip`, `[Trait]` filters or `Explicit`). When Docker cannot be reached,
the lazy start throws an exception whose message says what is missing and how
to fix it, and every database test fails with that sentence. The one
environment-variable switch in the samples only writes a file for a developer
to look at; the test passes either way.

**Code.**

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/PostgresServer.cs
/// <summary>
/// The throw-away PostgreSQL server the tests run against: one <c>postgres:...</c> container per
/// test run, started through CodeBrix.Docker on first use and removed when the run ends
/// (see <see cref="PostgresServerLifetime"/>). When Docker cannot be reached every database test
/// fails with a "Docker not available" message; nothing is skipped.
/// </summary>
public static class PostgresServer
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Infrastructure/PostgresServer.cs
    private static Exception DockerNotAvailable(string detail, Exception inner)
        => new InvalidOperationException(
            $"Docker not available: {detail}. These tests run against a PostgreSQL container ({Image}) started " +
            "through CodeBrix.Docker; start the Docker daemon (and make sure this user may use it), then run them again.",
            inner);
```

```csharp
// From CodeBrix.WebPlatform.GameEngine/samples/GoddessTempleDiscovery/tests/GoddessTempleDiscovery.Journal.Tests/JournalPdfBuilderTests.cs
    [Fact]
    public void writes_the_journal_when_asked()
    {
        //Only with GODDESSTEMPLE_DUMP_JOURNAL=<file>: a look at the pages by eye
        var path = Environment.GetEnvironmentVariable("GODDESSTEMPLE_DUMP_JOURNAL");
        if (!string.IsNullOrWhiteSpace(path))
        {
            File.WriteAllBytes(path, Full.Value.Pdf.Bytes);
        }
    }
```

**Watch for.**
- The samples also use no `ITestOutputHelper` and no traits; diagnostics go
  into exception messages and "because" phrases, where the runner shows them
  on failure.
- WorkSite's MAINTAINER-README states the rule for readers: the backend tests
  "fail (they do not skip) when Docker is not available".

**See also.** "Find out whether Docker is there, and fail with a message that
says what to do" in BLUEPRINTS-Testing-DatabaseContainers.md (where the
message is raised).
