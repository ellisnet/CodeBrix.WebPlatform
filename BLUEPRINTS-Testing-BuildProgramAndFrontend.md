# CodeBrix.WebPlatform Blueprints: Testing: the build program, the frontend and the page

These recipes test everything around the backend. The first section is the
build program's own test project: it references the real backend, maps its
contract with BackendMapper and asserts on the map, scans the frontend's
hand-written Rust for facts that must only be generated, checks the options
and a real materialize against a throw-away folder, unit-tests the program's
own helpers, and guards the sample's rules - packages from nuget.org only, a
Compose file that keeps the database private - by reading the files.

The next sections move to the frontend and the page. Native tests run with
`cargo test` on the host, with no browser and no WebAssembly build: the
generated models' JSON shape, chart arithmetic kept in pure functions, and the
hub handling driven through the shared crate's fake hub. A backend assets
library is tested against the real files copied beside the tests, down to the
header of a sound file. In-page self-tests start from an address switch and
write PASS and FAIL lines a headless driver can read: waiting frame by frame,
recording every frame a canvas is handed, measuring a clock's smoothness,
recording what the clocks ask the sound provider for, letting the driver give
the first click, and proving that bundle splitting left the main file's text
formatting whole. The last section is the checks made in a real browser,
with stable ids to read, network logs and checklists - including the one for
what only eyes and ears can judge.

Reach for this file when you change the build program, when frontend logic
deserves a fast test, or when what matters can only be seen in a browser.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Prove in a unit test that the real backend's contract is fully declared](#prove-in-a-unit-test-that-the-real-backends-contract-is-fully-declared)
- [Guard that the frontend states no fact about the backend by hand](#guard-that-the-frontend-states-no-fact-about-the-backend-by-hand)
- [Test the build program's options and the platform steps against a throw-away folder](#test-the-build-programs-options-and-the-platform-steps-against-a-throw-away-folder)
- [Test the build program's tool runner and certificate step with throw-away files](#test-the-build-programs-tool-runner-and-certificate-step-with-throw-away-files)
- [Test the build program's own helpers as ordinary pure code](#test-the-build-programs-own-helpers-as-ordinary-pure-code)
- [Guard the application's own rules with ordinary tests](#guard-the-applications-own-rules-with-ordinary-tests)
- [Run the frontend's own tests natively with cargo](#run-the-frontends-own-tests-natively-with-cargo)
- [Test the generated contract's JSON shape natively](#test-the-generated-contracts-json-shape-natively)
- [Keep the chart arithmetic in pure functions with native tests](#keep-the-chart-arithmetic-in-pure-functions-with-native-tests)
- [Test hub handling natively with the fake hub](#test-hub-handling-natively-with-the-fake-hub)
- [Test an assets library against the real files copied beside the tests](#test-an-assets-library-against-the-real-files-copied-beside-the-tests)
- [Assert media properties from a file's header in a unit test](#assert-media-properties-from-a-files-header-in-a-unit-test)
- [Run an in-page self-test from an address switch and report PASS and FAIL lines](#run-an-in-page-self-test-from-an-address-switch-and-report-pass-and-fail-lines)
- [Wait for a condition frame by frame in a self-test](#wait-for-a-condition-frame-by-frame-in-a-self-test)
- [Record every frame a canvas is handed with a probe layer](#record-every-frame-a-canvas-is-handed-with-a-probe-layer)
- [Measure a clock's smoothness against the animation-frame timestamps](#measure-a-clocks-smoothness-against-the-animation-frame-timestamps)
- [Wrap the registered sound provider to record what the clocks ask for](#wrap-the-registered-sound-provider-to-record-what-the-clocks-ask-for)
- [Let a headless driver give the first click](#let-a-headless-driver-give-the-first-click)
- [Add a canvas to a running clock and check that it draws](#add-a-canvas-to-a-running-clock-and-check-that-it-draws)
- [Prove in the page that splitting left the main file's text formatting whole](#prove-in-the-page-that-splitting-left-the-main-files-text-formatting-whole)
- [Give a browser check stable ids to read](#give-a-browser-check-stable-ids-to-read)
- [Check a built and deployed site in a real browser before calling it done](#check-a-built-and-deployed-site-in-a-real-browser-before-calling-it-done)
- [Check a several-application site in a browser](#check-a-several-application-site-in-a-browser)
- [Verify the split in the browser's network log](#verify-the-split-in-the-browsers-network-log)
- [Keep a checklist of what only eyes and ears can judge](#keep-a-checklist-of-what-only-eyes-and-ears-can-judge)

## Related blueprints

- [BLUEPRINTS-Testing-ProjectsAndAssertions.md](BLUEPRINTS-Testing-ProjectsAndAssertions.md) - the test projects and the assertions the .NET tests here use
- [BLUEPRINTS-Testing-FrontendNativeAndInPage.md](BLUEPRINTS-Testing-FrontendNativeAndInPage.md) - more native and in-page testing techniques
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program and the FrontendBuilder calls these tests check
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the contract the map test proves is fully declared
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - the splitting the network-log and formatting checks verify
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - the several-application site the browser checklist walks
- [BLUEPRINTS-SoundAndPictureInStep.md](BLUEPRINTS-SoundAndPictureInStep.md) - the shared timeline the self-tests measure
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## Build-program tests

### Prove in a unit test that the real backend's contract is fully declared

**Also seen in.** the build-program test projects of the samples in the add-in
repositories

**When you want this.** Finding a contract gap (an undeclared nullable
string, a missing `[Authorize]`, a hub outside `/api`) in `dotnet test`,
before anyone runs the frontend build.

**The shape.** The build program's test project references the real backend
project, so `WorkSite.Api.dll` lands in the test output. The test maps it
with BackendMapper - with the build program's own type map - and asserts on
the map: the controllers, every route under `/api/`, the hubs and which need
sign-in, what is left out (`[WireIgnore]`), the file endpoint, and the
request marker and session refresh the backend declares.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSite.BuildFrontend.Tests.csproj -->
  <ItemGroup>
    <ProjectReference Include="..\WorkSite.BuildFrontend\WorkSite.BuildFrontend.csproj" />
    <!-- The real backend, so a test can prove that its contract is fully declared (WorkSiteFrontendTests). -->
    <ProjectReference Include="..\..\backend\WorkSite.Api\WorkSite.Api.csproj" />
  </ItemGroup>
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    private static string BackendAssembly => Path.Combine(AppContext.BaseDirectory, "WorkSite.Api.dll");

    private static BackendMap MapBackend() => BackendMapper.Map(new BackendMapOptions { AssemblyPath = BackendAssembly, Types = WorkSiteFrontend.CreateTypeMap() });

    private static BuilderPaths ArrangePaths(TempFolder folder) => new BuilderPaths(new WorkSiteLayout(Path.Combine(folder.Path, "samples", "WorkSite")));

    [Fact]
    public void MapBackend_finds_the_real_backends_contract_fully_declared()
    {
        //Act
        var map = MapBackend();

        //Assert
        map.AssemblyName.Should().Be("WorkSite.Api");
        map.Controllers.Select(c => c.Name).Should().Equal("Auth", "Clients", "Dashboard", "Meta", "Projects", "Reports", "TimeEntries");
        map.Controllers.SelectMany(c => c.Endpoints).Select(e => e.RouteTemplate).Where(r => !r.StartsWith("/api/", StringComparison.Ordinal)).Should().BeEmpty();
        map.Structs.Select(s => s.Name).Should().Contain("TimeEntry");
        map.Structs.Select(s => s.Name).Should().Contain("UserResponse");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public void MapBackend_finds_the_nine_hubs_under_the_api_path()
    {
        //Act
        var hubs = MapBackend().Hubs;

        //Assert
        hubs.Select(h => h.Name).Should().Equal("ActivityHub", "ChangesHub", "ClockHub", "EstimatorHub", "NotificationsHub",
            "ProjectFeedHub", "ReportProgressHub", "SessionHub", "TimerHub");
        hubs.Where(h => !h.Path.StartsWith("/api/hubs/", StringComparison.Ordinal)).Should().BeEmpty();
        hubs.Where(h => !h.RequiresSignIn).Select(h => h.Name).Should().Equal("ActivityHub", "ClockHub", "EstimatorHub");
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public void the_backend_declares_its_request_marker_and_its_session_refresh_for_the_frontend()
    {
        //Act
        var map = MapBackend();

        //Assert
        map.RequestMarker.Should().Be(WireRequestMarkerAttribute.GetValue(typeof(WorkSite.Api.Program).Assembly));
        map.SessionRefresh.ActionName.Should().Be("Refresh");
        map.SessionRefresh.RouteTemplate.Should().Be("/api/auth/refresh");
        map.SessionRefreshController.Name.Should().Be("Auth");
        map.SessionRefresh.Response.Struct.Name.Should().Be("UserResponse");
    }
```

A file action and an action open to visitors, checked on the map:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public void the_export_is_a_file_address_and_the_refresh_call_is_open()
    {
        //Act
        var map = MapBackend();
        var export = map.Controllers.Single(c => c.Name == "Reports").Endpoints.Single(e => e.ActionName == "Export");
        var refresh = map.Controllers.Single(c => c.Name == "Auth").Endpoints.Single(e => e.ActionName == "Refresh");

        //Assert
        export.IsFile.Should().BeTrue();
        export.RouteTemplate.Should().Be("/api/reports/export.csv");
        refresh.RequiresSignIn.Should().BeFalse();
    }
```

**Watch for.**
- `BackendMapper.Map` fails with every problem listed when the contract is
  not fully declared, so the first test already fails on any gap.
- The controller list is an exact `Equal`, so a new controller fails this
  test until it is added - a reminder to add its routes to the signed-out
  theory too (see "Test that every protected route answers an empty 401 when
  signed out" in BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md).
- Map the build or publish output (here the test's own output folder), never
  a lone copied assembly: the mapper needs the dependencies beside it
  (AGENT-README, COMMON PITFALLS).

**See also.** AGENT-README.txt, BACKENDMAPPER API REFERENCE.

### Guard that the frontend states no fact about the backend by hand

**When you want this.** The request marker, the session-refresh path and the
client set-up are generated from the backend. A test that scans the
frontend's hand-written Rust for those facts stops anyone from typing them
again, where they would drift.

**The shape.** The test finds the sample folder from its own output folder,
reads every `.rs` file under `frontend/src` except `src/generated`, and
asserts that none mentions `X-Requested-With`, `/api/auth/refresh`, or the
lower-level configure calls the one generated set-up call replaces.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public void the_frontend_states_no_fact_about_the_backend_by_hand()
    {
        //Arrange
        var layout = WorkSiteLayout.Find(AppContext.BaseDirectory);
        var sources = Directory.EnumerateFiles(Path.Combine(layout.Frontend, "src"), "*.rs", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(Path.Combine(layout.Frontend, "src", "generated"), StringComparison.Ordinal))
            .ToDictionary(f => Path.GetRelativePath(layout.Frontend, f), File.ReadAllText);

        //Assert
        sources.Should().NotBeEmpty();
        sources.Where(s => s.Value.Contains("X-Requested-With", StringComparison.Ordinal)).Select(s => s.Key).Should().BeEmpty("the generated configure_platform sends the declared marker");
        sources.Where(s => s.Value.Contains("/api/auth/refresh", StringComparison.Ordinal)).Select(s => s.Key).Should().BeEmpty("the session-refresh path is generated");
        sources.Where(s => s.Value.Contains("api::client::configure", StringComparison.Ordinal) || s.Value.Contains("signalr::configure", StringComparison.Ordinal)).Select(s => s.Key).Should().BeEmpty("the clients are set up by one generated call");
    }
```

**Watch for.** The frontend's one set-up call is the generated
`configure_platform(on_session_refreshed, on_session_ended)`, made in the
frontend's `main.rs`.

**See also.** "Prove in a unit test that the real backend's contract is fully
declared" (the same test class, mapping the backend these facts come from).

### Test the build program's options and the platform steps against a throw-away folder

**When you want this.** Checking that the build program points the
FrontendBuilder at the right folders, leaves tools to the packages, and that
materialize really writes what the frontend needs - in `dotnet test`, without
dx or a real frontend.

**The shape.** Tests build the options for a sample layout inside a
`TempFolder` and assert on each path and default. The prerequisite check runs
for real and must find dx, wasm-bindgen and Tailwind in the host-tools
package beside the test program. Materialize runs against the temp folder
with a minimal `Cargo.toml` and the test output's assemblies copied where the
backend assembly is expected (`BackendProjectPath = null`, so nothing is
built).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
        //Assert
        options.FrontendDirectory.Should().Be(paths.Layout.Frontend);
        options.BackendProjectPath.Should().Be(paths.ApiProject);
        options.BackendAssemblyPath.Should().Be(paths.ApiAssembly);
        options.DxPath.Should().BeNull("dx comes from the host-tools package");
        options.WasmBindgenPath.Should().BeNull();
        options.CrateMode.Should().Be(CrateMode.PlatformCratesOnly);
        options.VendorDirectory.Should().Be(Path.Combine(paths.Layout.Frontend, "platform", "vendor"));
        options.DxHomeDirectory.Should().Be(Path.Combine(paths.Layout.Frontend, "target", "dx-home"), "the platform's folder layout is fixed");
        options.TailwindOutputFile.Should().Be(Path.Combine(paths.Layout.Frontend, "assets", "generated", "tailwind.css"));
        options.ServeFeatures.Should().Equal("devtools");
        options.SharedCrateDirectory.Should().Be(Path.Combine(paths.Layout.Frontend, "platform", "codebrix-webplatform"));
        options.GeneratedClientDirectory.Should().Be(Path.Combine(paths.Layout.Frontend, "src", "generated"));
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public async Task the_build_program_finds_dx_wasm_bindgen_and_tailwind_in_the_host_tools_package()
    {
        //Arrange
        using var folder = new TempFolder();
        var frontend = new PlatformFrontend(WorkSiteFrontend.CreateOptions(ArrangePaths(folder), null));

        //Act
        var report = await frontend.CheckPrerequisitesAsync(TestContext.Current.CancellationToken);

        //Assert
        report[PrerequisiteKind.HostTools].Status.Should().Be(PrerequisiteStatus.Ok, report[PrerequisiteKind.HostTools].Message);
        report.HostTools.Source.Should().Be(HostToolsSource.Package);
        report[PrerequisiteKind.HostTools].Message.Should().Contain("package");
        report[PrerequisiteKind.Tailwind].Status.Should().Be(PrerequisiteStatus.Ok, report[PrerequisiteKind.Tailwind].Message);
        report[PrerequisiteKind.Tailwind].Message.Should().Contain(PackagedTailwind.GetPackageId(HostTools.CurrentRuntimeIdentifier));
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
        //Arrange
        using var folder = new TempFolder();
        var paths = ArrangePaths(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(paths.ApiAssembly));
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll"))
        {
            File.Copy(file, Path.Combine(Path.GetDirectoryName(paths.ApiAssembly), Path.GetFileName(file)));
        }

        folder.Write("samples/WorkSite/frontend/Cargo.toml", "[package]\nname = \"worksite-frontend\"\nversion = \"0.1.0\"\n");
        var options = WorkSiteFrontend.CreateOptions(paths, null);
        options.BackendProjectPath = null;
        var frontend = new PlatformFrontend(options);
```

What the materialize test then runs and asserts:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
        //Act
        var first = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var second = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        first.GeneratedFiles.Should().HaveCount(4);
        second.WasUpToDate.Should().BeTrue();
        Directory.EnumerateFiles(options.GeneratedClientDirectory).Select(Path.GetFileName).Order(StringComparer.Ordinal).Should().Equal(".gitignore", "api.rs", "hubs.rs", "mod.rs", "models.rs");
        File.ReadAllText(Path.Combine(options.GeneratedClientDirectory, RustClientGenerator.IgnoreFileName)).Should().Be(RustClientGenerator.IgnoreFileText, "the generated folder ignores itself in git");
        File.ReadAllText(Path.Combine(options.GeneratedClientDirectory, "hubs.rs")).Should().Contain("use codebrix_webplatform::signalr::{self as signalr,");
        File.ReadAllText(Path.Combine(options.GeneratedClientDirectory, "mod.rs")).Should()
            .Contain("pub const REQUEST_MARKER: &str = \"WorkSite\";")
            .And.Contain("pub const SESSION_REFRESH_PATH: &str = \"/api/auth/refresh\";")
            .And.Contain("pub fn configure_platform(on_session_refreshed: impl Fn(UserResponse) + 'static, on_session_ended: impl Fn() + 'static)");
        File.Exists(Path.Combine(options.SharedCrateDirectory, "src", "lib.rs")).Should().BeTrue();
        File.Exists(Path.Combine(options.SharedCrateDirectory, "src", "signalr", "mod.rs")).Should().BeTrue();
        first.VendorChanged.Should().BeTrue();
        Directory.EnumerateDirectories(options.VendorDirectory).Select(Path.GetFileName).Should()
            .Contain(name => name.StartsWith("dioxus-", StringComparison.Ordinal) && char.IsDigit(name["dioxus-".Length]), "the platform's crates include dioxus, whatever its version");
        File.ReadAllText(options.CargoConfigurationFile).Should().Contain("directory = \"platform/vendor\"");
```

**Watch for.**
- The host-tools package copies its programs beside the TEST program too,
  because the test project references the build program; that is what lets
  the prerequisite test pass.
- A second materialize with nothing changed reports `WasUpToDate`; the test
  runs it twice to prove that.
- The vendored-crates check looks for a `dioxus-<digit>...` folder, whatever
  the version, so the test keeps passing when the platform moves to a newer
  Dioxus; never pin a crate's version folder in a test.
- Setting only `BackendAssemblyPath` makes materialize read an assembly
  already built, which is what a test wants (AGENT-README, PlatformFrontendOptions).

### Test the build program's tool runner and certificate step with throw-away files

**When you want this.** The application's own build steps - the `.env`
reader and writer, the process runner, the certificate step, the folder
finder - are ordinary .NET code and deserve fast unit tests that need no
Docker and no frontend.

**The shape.** A small `TempFolder` helper makes and removes a throw-away
folder with `Write`, `Read` and `Exists`. Process tests run `dotnet` itself
(always present) and a program that does not exist. Certificate tests create
a self-signed certificate in the test, export it as a `.pfx`, and inspect it
- no development certificate on the machine is touched.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/Helpers/TempFolder.cs
/// <summary>
/// A throw-away folder under the system temporary folder, removed when disposed.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "worksite-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Write(string relativePath, string contents)
    {
        var full = System.IO.Path.Combine(Path, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full));
        File.WriteAllText(full, contents);
        return full;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/Steps/DevCertificateStepTests.cs
    private static string WriteCertificate(TempFolder folder, string password, out string thumbprint)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        var path = Path.Combine(folder.Path, "test.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, password));
        thumbprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        return path;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/ToolRunnerTests.cs
    [Fact]
    public async Task RunAsync_reports_a_program_that_does_not_exist()
    {
        //Arrange
        var runner = new ToolRunner(null);

        //Act
        var result = await runner.RunAsync("no-such-program-worksite-tests", new[] { "x" }, cancellationToken: TestContext.Current.CancellationToken);

        //Assert
        result.NotFound.Should().BeTrue();
        result.Succeeded.Should().BeFalse();
        result.ExitCode.Should().Be(-1);
    }
```

**Watch for.**
- `WorkSiteLayout.Find` is tested from a deep folder and from the
  repository root, with only the marker file written.
- The health wait is tested against port 1 with a two-second timeout: it
  must give up and return false.
- The `.env` parser tests cover CRLF line ends, surrounding spaces, quoted
  values and an `=` inside a value.

**See also.** "Test the build program's own helpers as ordinary pure code"
(the `.env` and path tests).

### Test the build program's own helpers as ordinary pure code

**Also seen in.** BuilderTests (`CombineNotices`), WorkSiteLayoutTests,
ToolRunnerTests, Steps/DevCertificateStepTests

**When you want this.** The build program has its own logic - a .env parser
and generator, path layout - that runs on developer machines and in Docker
set-up; it deserves the same tests as the backend.

**The shape.** Keep that logic in small static or path-only classes the tests
can call with strings and temp paths: no tools are run. Generated secrets are
checked for length, alphabet and difference between calls.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/EnvFileTests.cs
    [Fact]
    public void Parse_reads_key_value_lines_and_skips_comments_and_blanks()
    {
        //Act
        var values = EnvFile.Parse("# a comment\n\nA=1\r\n B = two words \nC=\"quoted value\"\nD='single'\nnot a pair\n=novalue\nE=a=b\n");

        //Assert
        values["A"].Should().Be("1");
        values["B"].Should().Be("two words");
        values["C"].Should().Be("quoted value");
        values["D"].Should().Be("single");
        values["E"].Should().Be("a=b");
        values.Should().HaveCount(5);
        EnvFile.Parse(null).Should().BeEmpty();
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/EnvFileTests.cs
    [Fact]
    public void CreateFromExample_makes_different_secrets_every_time()
    {
        //Act
        var first = EnvFile.Parse(EnvFile.CreateFromExample(Example, "x"));
        var second = EnvFile.Parse(EnvFile.CreateFromExample(Example, "x"));

        //Assert
        first["WORKSITE_JWT_SIGNING_KEY"].Should().NotBe(second["WORKSITE_JWT_SIGNING_KEY"]);
        first["WORKSITE_DB_PASSWORD"].Should().NotBe(first["WORKSITE_CERT_PASSWORD"]);
    }

    [Fact]
    public void RandomSecret_uses_only_letters_and_digits()
    {
        //Act
        var secret = EnvFile.RandomSecret(200);

        //Assert
        secret.Should().HaveLength(200);
        secret.All(char.IsAsciiLetterOrDigit).Should().BeTrue();
    }

    [Fact]
    public void MissingKeys_names_required_settings_that_are_absent_or_empty()
    {
        //Arrange
        var values = EnvFile.Parse("WORKSITE_DB_PASSWORD=x\nWORKSITE_JWT_SIGNING_KEY=\nWORKSITE_CERT_FILE=/a.pfx\n");

        //Assert
        EnvFile.MissingKeys(values).Should().BeEquivalentTo(new[] { "WORKSITE_JWT_SIGNING_KEY", "WORKSITE_CERT_PASSWORD" });
    }

    [Fact]
    public void Load_gives_nothing_for_a_missing_file()
        => EnvFile.Load("/no/such/folder/.env").Should().BeEmpty();
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/BuilderPathsTests.cs
    [Fact]
    public void the_paths_hang_off_the_WorkSite_folder()
    {
        //Arrange
        var root = Path.Combine(Path.GetTempPath(), "repo", "samples", "WorkSite");
        var paths = new BuilderPaths(new WorkSiteLayout(root));

        //Assert
        paths.BuiltFrontend.Should().Be(Path.Combine(root, "backend", "WorkSite.Api", "frontend-built"));
        paths.PublishDirectory.Should().Be(Path.Combine(root, "artifacts", "publish"));
        paths.ComposeFile.Should().Be(Path.Combine(root, "docker", "compose.yaml"));
        paths.EnvFile.Should().Be(Path.Combine(root, ".env"));
        paths.BuiltNoticesFile.Should().Be(Path.Combine(root, "backend", "WorkSite.Api", "frontend-built", "THIRD-PARTY-NOTICES.txt"));
    }

    [Fact]
    public void the_default_certificate_file_is_outside_the_repository()
    {
        //Assert
        BuilderPaths.DefaultCertificateFile.Should().EndWith(Path.Combine(".aspnet", "https", "worksite-dev.pfx"));
        BuilderPaths.DefaultCertificateFile.Should().NotContain("WorkSite" + Path.DirectorySeparatorChar);
    }
```

**Watch for.**
- A generated secret is checked for what it must be (length, letters and
  digits only, different every call, different from its neighbours), never
  for a value.
- The path tests build a layout from a made-up root under the temporary
  folder; nothing is written, so they need no clean-up.

**See also.** "Test the build program's tool runner and certificate step with
throw-away files"; "Assert strings: Contain, StartWith, EndWith, MatchRegex and
HaveLength" in BLUEPRINTS-Testing-ProjectsAndAssertions.md (the
`CreateFromExample` test).

### Guard the application's own rules with ordinary tests

**When you want this.** Rules that are easy to break by accident - packages
only from nuget.org, no vendored crates in the sample, the database never
published to the host, secrets only from the settings file, a pinned image
version - can be read from the files and checked on every test run.

**The shape.** Tests find the real sample folder from their output folder
and read the files themselves: no `nuget.config` or local feed folder at the
sample or repository root; no `vendor`, `vendoring` or `tools` folder in the
sample; the Compose file's `db` section has no `ports:`, every secret is a
`${...}` value, the web port is bound to `127.0.0.1`, and the PostgreSQL
image is not `latest`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteLayoutTests.cs
    [Fact]
    public void the_sample_takes_its_packages_from_nuget_org_only()
    {
        //Arrange
        var layout = WorkSiteLayout.Find(AppContext.BaseDirectory);

        //Assert
        foreach (var folder in new[] { layout.Root, layout.RepositoryRoot })
        {
            File.Exists(Path.Combine(folder, "nuget.config")).Should().BeFalse("WorkSite builds on the published packages only, with no local package feed");
            Directory.Exists(Path.Combine(folder, "temp-packages")).Should().BeFalse("WorkSite builds on the published packages only, with no local package feed");
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/Steps/ContainerStepTests.cs
    [Fact]
    public void the_compose_file_keeps_the_database_private_and_takes_its_secrets_from_the_settings_file()
    {
        //Arrange
        var layout = WorkSiteLayout.Find(AppContext.BaseDirectory);
        var compose = File.ReadAllText(new BuilderPaths(layout).ComposeFile);
        var database = compose.Substring(compose.IndexOf("  db:", StringComparison.Ordinal), compose.IndexOf("  web:", StringComparison.Ordinal) - compose.IndexOf("  db:", StringComparison.Ordinal));

        //Assert
        database.Should().NotContain("ports:");
        compose.Should().Contain("${WORKSITE_DB_PASSWORD").And.Contain("${WORKSITE_JWT_SIGNING_KEY").And.Contain("${WORKSITE_CERT_PASSWORD");
        compose.Should().Contain("127.0.0.1:");
        compose.Should().Contain("image: postgres:").And.NotContain("postgres:latest");
    }
```

**Watch for.**
- The reason goes into the assertion's message ("WorkSite builds on the
  published packages only..."), so a failure explains the rule.
- Text checks on the Compose file are crude but need no Docker and no YAML
  parser; they guard exactly the promises the MAINTAINER-README makes. The
  `db` section is cut out between `  db:` and `  web:` so that `ports:` is
  looked for in that service only.

**See also.** "Assert collections: in order with Equal, as a set with
BeEquivalentTo" in BLUEPRINTS-Testing-ProjectsAndAssertions.md (the same test
class checks that every Compose call names the sample's own files).

## Native tests of the frontend

### Run the frontend's own tests natively with cargo

**Also seen in.** every module with a `#[cfg(test)]` block under `src/`

**When you want this.** You want fast tests of a frontend's logic without a
browser, a WebAssembly build or a running backend.

**The shape.** The tests live beside the code in `#[cfg(test)] mod tests`
blocks and run with `cargo test --offline` in `frontend/`, after the build
program's `generate` command has materialized the frontend once. What makes
this possible is the code's organisation: `util/` holds pure functions with no
browser or Dioxus dependency; each `live/` module keeps its decisions in plain
functions and types; the generated models need only serde and the shared
crate's `Date`; and the shared crate's SignalR client, with its fake hub, runs
natively. Components stay thin and are not unit-tested.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/colors.rs
#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_contract_colour_has_its_own_classes() {
        for color in CLIENT_COLORS {
            assert!(
                badge_classes(color).split(' ').any(|c| c.starts_with("bg-") && c.contains(color)),
                "{color}"
            );
            assert!(dot_class(color).contains(color), "{color}");
            assert!(fill_class(color).contains(color), "{color}");
            assert!(selected_ring_class(color).contains(color), "{color}");
            assert_eq!(color_label(color).to_lowercase(), color);
        }
    }

    #[test]
    fn unknown_colours_fall_back() {
        assert_eq!(badge_classes("chartreuse"), badge_classes("slate"));
        assert_eq!(normalise("chartreuse"), DEFAULT_CLIENT_COLOR);
        assert_eq!(normalise("teal"), "teal");
        assert_eq!(fill_class(""), "fill-indigo-500");
    }
}
```

**Watch for.**
- `codebrix_webplatform::signalr::testing` exists in native builds only, not
  in the wasm32 build.
- Anything that calls `web_sys` (the `platform` module) panics outside a
  browser, and `browser::today()` has no date to give there (it answers
  1 January 1970), so both are kept out of the tested functions; they take the
  value instead (a `today: Date` parameter, an hour for the greeting).

**See also.** "Test hub handling natively with the fake hub"; "Test the
generated contract's JSON shape natively".

### Test the generated contract's JSON shape natively

**When you want this.** You want to know, without a browser, that the
generated Rust models read what the backend writes (camelCase names, a null
rate, a `DateOnly` as `yyyy-MM-dd`) and write what it expects.

**The shape.** Plain `#[test]` functions in the module that holds the helpers,
run with `cargo test` on the host: deserialize literal JSON into the generated
types and serialize request bodies back to literal JSON.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
    #[test]
    fn project_reads_a_null_rate() {
        let json = r#"{"id":"p1","clientId":"c1","clientName":"Acme","name":"Site","description":"","hourlyRate":null,"isBillable":true,"isArchived":false,"createdAt":"x","totalHours":0}"#;
        let project: Project = serde_json::from_str(json).unwrap();
        assert_eq!(project.hourly_rate, None);
    }

    #[test]
    fn time_entry_page_reads_and_counts_pages() {
        let json = r#"{"items":[{"id":"t1","projectId":"p1","projectName":"Site","clientId":"c1","clientName":"Acme","workDate":"2026-11-17","hours":1.5,"description":"","isBillable":true,"createdAt":"a","updatedAt":"b"}],"page":1,"pageSize":25,"totalCount":51,"totalHours":80.25}"#;
        let page: TimeEntryPage = serde_json::from_str(json).unwrap();
        assert_eq!(page.items.len(), 1);
        assert_eq!(page.items[0].work_date, Date::parse("2026-11-17").unwrap());
        assert_eq!(page.page_count(), 3);
        assert_eq!(TimeEntryPage { page_size: 0, ..page.clone() }.page_count(), 1);
        assert_eq!(TimeEntryPage { total_count: 0, ..page }.page_count(), 1);
    }
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
    #[test]
    fn requests_write_camel_case() {
        let body = ClientRequest {
            name: "Acme".into(),
            contact_name: "".into(),
            contact_email: "".into(),
            notes: "".into(),
            color: "teal".into(),
            is_archived: None,
        };
        let json = serde_json::to_string(&body).unwrap();
        assert_eq!(json, r#"{"name":"Acme","contactName":"","contactEmail":"","notes":"","color":"teal","isArchived":null}"#);

        let body = ProjectRequest {
            client_id: "c".into(),
            name: "P".into(),
            description: "".into(),
            hourly_rate: None,
            is_billable: true,
            is_archived: Some(false),
        };
        let json = serde_json::to_string(&body).unwrap();
        assert_eq!(json, r#"{"clientId":"c","name":"P","description":"","hourlyRate":null,"isBillable":true,"isArchived":false}"#);

        let body = TimeEntryRequest {
            project_id: "p".into(),
            work_date: Date::parse("2026-11-17").unwrap(),
            hours: 1.5,
            description: "d".into(),
            is_billable: false,
        };
        let json = serde_json::to_string(&body).unwrap();
        assert_eq!(json, r#"{"projectId":"p","workDate":"2026-11-17","hours":1.5,"description":"d","isBillable":false}"#);

        let json = serde_json::to_string(&ChangePasswordRequest { current_password: "a".into(), new_password: "b".into() }).unwrap();
        assert_eq!(json, r#"{"currentPassword":"a","newPassword":"b"}"#);
    }
```

**Watch for.** `Date` from the shared crate is the generated type for a .NET
`DateOnly`; compare it with `Date::parse("...")`.

### Keep the chart arithmetic in pure functions with native tests

**Also seen in.** `src/util/format.rs`, `src/util/dates.rs`, `src/util/validate.rs`

**When you want this.** A chart's axis maximum, bar lengths and which labels to
print are easy to get subtly wrong and easy to test without a browser.

**The shape.** `util/report.rs` holds `nice_axis_max` (an axis divisible into
four even steps), `bar_length` (proportional, with a visible minimum for any
positive value) and `show_axis_label` (thin the labels, keep the first and
last), each with `#[test]` functions run by `cargo test` on the host.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/report.rs
/// A "nice" axis maximum at or above `max`, divisible into four even steps
/// (1, 2, 2.5 or 5 times a power of ten per step). Never below 1.
pub fn nice_axis_max(max: f64) -> f64 {
    if !max.is_finite() || max <= 1.0 {
        return 1.0;
    }
    let raw_step = max / 4.0;
    let magnitude = 10f64.powf(raw_step.log10().floor());
    for factor in [1.0, 2.0, 2.5, 5.0, 10.0] {
        let step = factor * magnitude;
        if step * 4.0 >= max - 1e-9 {
            return step * 4.0;
        }
    }
    raw_step * 4.0
}

/// The height of a bar for `value` on an axis from 0 to `axis_max` drawn `full` units tall.
/// A positive value always gets at least a sliver so it stays visible.
pub fn bar_length(value: f64, axis_max: f64, full: f64) -> f64 {
    if value <= 0.0 || axis_max <= 0.0 {
        return 0.0;
    }
    let length = (value / axis_max).min(1.0) * full;
    length.max(full * 0.01)
}

/// Whether to print the label of bar `index` of `count` so that at most about `max_labels`
/// labels appear; the first and last bar are always labelled.
pub fn show_axis_label(index: usize, count: usize, max_labels: usize) -> bool {
    if count <= max_labels || max_labels < 2 {
        return true;
    }
    if index == 0 || index + 1 == count {
        return true;
    }
    let every = count.div_ceil(max_labels);
    index % every == 0 && count - 1 - index >= every / 2
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/report.rs
    #[test]
    fn nice_axis_max_rounds_up_to_even_quarters() {
        assert_eq!(nice_axis_max(0.0), 1.0);
        assert_eq!(nice_axis_max(0.5), 1.0);
        assert_eq!(nice_axis_max(3.0), 4.0);
        assert_eq!(nice_axis_max(4.0), 4.0);
        assert_eq!(nice_axis_max(7.5), 8.0);
        assert_eq!(nice_axis_max(9.0), 10.0);
        assert_eq!(nice_axis_max(10.0), 10.0);
        assert_eq!(nice_axis_max(11.0), 20.0);
        assert_eq!(nice_axis_max(37.0), 40.0);
        assert_eq!(nice_axis_max(160.0), 200.0);
        assert_eq!(nice_axis_max(f64::NAN), 1.0);
        for max in [1.1, 2.3, 5.9, 13.0, 47.0, 99.0, 151.0, 999.0] {
            let axis = nice_axis_max(max);
            assert!(axis >= max, "{max} -> {axis}");
            assert!(axis <= max * 2.5, "{max} -> {axis}");
        }
    }

    #[test]
    fn bar_length_is_proportional_with_a_visible_minimum() {
        assert_eq!(bar_length(5.0, 10.0, 100.0), 50.0);
        assert_eq!(bar_length(0.0, 10.0, 100.0), 0.0);
        assert_eq!(bar_length(20.0, 10.0, 100.0), 100.0);
        assert_eq!(bar_length(0.001, 10.0, 100.0), 1.0);
        assert_eq!(bar_length(5.0, 0.0, 100.0), 0.0);
    }

    #[test]
    fn axis_labels_thin_out_on_long_series() {
        assert!((0..14).all(|i| show_axis_label(i, 14, 14)));
        let shown: Vec<usize> = (0..31).filter(|&i| show_axis_label(i, 31, 8)).collect();
        assert_eq!(shown.first(), Some(&0));
        assert_eq!(shown.last(), Some(&30));
        assert!(shown.len() <= 10, "{shown:?}");
        // No label crowds the last one.
        assert!(shown.windows(2).all(|w| w[1] - w[0] >= 2), "{shown:?}");
    }
```

### Test hub handling natively with the fake hub

**Also seen in.** every module in `src/live/`

**When you want this.** You want to know, with plain `cargo test` and no
browser or server, that the page decodes what the hub sends, calls the hub
with the right arguments, reacts to reconnects and to the server's errors, and
cancels streams it drops.

**The shape.** `codebrix_webplatform::signalr::testing` (native builds only)
offers `FakeHub::install(&HUB)` (before connecting), `push(method, args)`,
`on_invoke`, `on_stream`, `on_stream_open`, `on_stream_error`,
`drop_connection()`, and what to look at: `sent()`, `cancelled_streams()`.
`settle()` runs the client until nothing more happens; `block_on` runs an
invoke or a stream's `next()`. Each live module keeps its decisions in plain
functions and types that take what a handler receives, and its tests drive
those through the real generated hub type.

**Code.**

Pushes and a dropped connection reaching the handler:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/changes.rs
    #[test]
    fn changed_messages_and_reconnects_reach_the_stamps() {
        let fake = FakeHub::install(&CHANGES_HUB);
        let hub = ChangesHub::connect();
        let stamps = Rc::new(RefCell::new(ChangeStamps::default()));
        let sink = stamps.clone();
        let _subscriptions = follow(&hub, move |note| sink.borrow_mut().apply(note));
        settle();

        fake.push("Changed", vec![json!({"entity": "TimeEntry", "kind": "Created", "id": "t1"})]);
        assert_eq!(*stamps.borrow(), after(&[ChangeNote::One(ChangedEntity::TimeEntry)]));

        fake.push("Changed", vec![json!({"entity": "Nonsense", "kind": "Created", "id": "x"})]);
        assert_eq!(*stamps.borrow(), after(&[ChangeNote::One(ChangedEntity::TimeEntry)]));

        fake.drop_connection();
        assert_eq!(
            *stamps.borrow(),
            after(&[ChangeNote::One(ChangedEntity::TimeEntry), ChangeNote::All])
        );
    }
```

An invoke answered by the fake, and a refusal with the server's wrapping:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/estimator.rs
    /// A stand-in for the backend's estimator, with its range checks and its error wrapping.
    fn install() -> FakeHub {
        let fake = FakeHub::install(&ESTIMATOR_HUB);
        fake.on_invoke("Estimate", |args| {
            let hours = arg::<f64>(args, 0).unwrap_or_default();
            let rate = arg::<f64>(args, 1).unwrap_or_default();
            if hours <= 0.0 || hours > 24.0 {
                return Err("An unexpected error occurred invoking 'Estimate' on the server. HubException: Hours must be more than 0 and at most 24.".to_string());
            }
            let amount = hours * rate;
            Ok(json!({"hours": hours, "rate": rate, "amount": amount, "weeklyAmount": amount * 5.0}))
        });
        fake
    }

    #[test]
    fn numbers_are_read_the_way_people_type_them() {
        assert_eq!(parse_number(" 7.5 "), Some(7.5));
        assert_eq!(parse_number("7,5"), Some(7.5));
        assert_eq!(parse_number("90"), Some(90.0));
        assert_eq!(parse_number(""), None);
        assert_eq!(parse_number("seven"), None);
        assert_eq!(parse_number("inf"), None);
    }

    #[test]
    fn the_estimate_comes_back_from_the_hub() {
        let _fake = install();
        let hub = EstimatorHub::connect();
        let answer = block_on(estimate(&hub, "7.5", "90")).expect("in range");
        assert_eq!(answer.amount, 675.0);
        assert_eq!(answer.weekly_amount, 3375.0);
        assert_eq!(describe(&answer), "7.5 hours at $90.00 an hour is $675.00 a day, or $3,375.00 for a five-day week.");
    }

    #[test]
    fn out_of_range_input_shows_the_servers_sentence() {
        let _fake = install();
        let hub = EstimatorHub::connect();
        assert_eq!(block_on(estimate(&hub, "30", "90")), Err("Hours must be more than 0 and at most 24.".to_string()));
    }

    #[test]
    fn text_that_is_not_a_number_never_reaches_the_server() {
        let fake = install();
        let hub = EstimatorHub::connect();
        assert_eq!(block_on(estimate(&hub, "lots", "90")), Err("Enter the hours as a number, such as 7.5.".to_string()));
        assert_eq!(block_on(estimate(&hub, "8", "")), Err("Enter the hourly rate as a number, such as 90.".to_string()));
        assert!(fake.sent().is_empty());
    }
```

A stream answered step by step, a stream that fails, and a stream dropped
part-way:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/report_progress.rs
    #[test]
    fn following_the_stream_reports_every_step_then_finishes() {
        let fake = FakeHub::install(&REPORT_PROGRESS_HUB);
        fake.on_stream("Generate", |_| {
            (1..=10).map(|i| json!({"percent": i * 10, "stage": format!("Step {i}"), "isComplete": i == 10})).collect()
        });
        let hub = ReportProgressHub::connect();
        let from = Date::parse("2026-11-01").unwrap();
        let to = Date::parse("2026-11-30").unwrap();
        let seen = Rc::new(RefCell::new(Vec::new()));
        let sink = seen.clone();
        let last = block_on(follow(hub.generate(from, to), move |run| sink.borrow_mut().push(run.percent())));
        assert_eq!(last, ReportRun::Finished);
        assert_eq!(*seen.borrow(), vec![10, 20, 30, 40, 50, 60, 70, 80, 90, 100]);
        assert_eq!(fake.sent(), vec![("Generate".to_string(), vec![json!("2026-11-01"), json!("2026-11-30")])]);
    }

    #[test]
    fn a_refused_range_shows_the_servers_sentence() {
        let fake = FakeHub::install(&REPORT_PROGRESS_HUB);
        fake.on_stream_error(
            "Generate",
            |_| Vec::new(),
            "An unexpected error occurred invoking 'Generate' on the server. HubException: The end date must be on or after the start date.",
        );
        let hub = ReportProgressHub::connect();
        let day = Date::parse("2026-11-30").unwrap();
        let last = block_on(follow(hub.generate(day, day.add_days(-1)), |_| {}));
        assert_eq!(last, ReportRun::Failed("The end date must be on or after the start date.".into()));
    }

    #[test]
    fn dropping_a_run_part_way_cancels_it_on_the_server() {
        let fake = FakeHub::install(&REPORT_PROGRESS_HUB);
        fake.on_stream_open("Generate", |_| vec![json!({"percent": 10, "stage": "Collecting time entries", "isComplete": false})]);
        let hub = ReportProgressHub::connect();
        let day = Date::parse("2026-11-30").unwrap();
        let mut stream = hub.generate(day, day);
        let first = block_on(stream.next());
        assert_eq!(ReportRun::started().next(first).percent(), 10);
        drop(stream);
        codebrix_webplatform::signalr::testing::settle();
        assert_eq!(fake.cancelled_streams(), 1);
    }
```

**Watch for.**
- The fake's errors are written the way the server writes a `HubException`
  ("An unexpected error occurred invoking 'X' on the server. HubException:
  ..."); `HubError::message()` returns only the sentence after it.
- Everything is per thread; each test installs its own fake.

**See also.** AGENT-README.txt "TESTING WITH THE FAKE HUB".

## Backend asset libraries

### Test an assets library against the real files copied beside the tests

**Also seen in.** the assets test projects of AudioDemo, PlotterDemo, GraphicsDemo
and GameEngineDemo in the add-in repositories (the same arrangement)

**When you want this.** The backend's file library must find exactly the
files that ship, answer the right content types and entity tags, and refuse
everything else - tested against the real files, not fakes.

**The shape.** The test project references the assets project, so the files
are copied beside the test assembly exactly as beside the backend, and the
library's parameterless constructor finds them. xunit v3 with
SilverAssertions; tests are named as sentences, with Arrange / Act / Assert
comments.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/tests/SoundAndPicture.Assets.Tests/SoundAndPicture.Assets.Tests.csproj -->
  <ItemGroup>
    <!-- The library and, through its project, the sound files copied beside the test assembly (Sounds/). -->
    <ProjectReference Include="..\..\backend\SoundAndPicture.Assets\SoundAndPicture.Assets.csproj" />
  </ItemGroup>

  <!-- The test packages at the versions of the repository's own test projects. -->
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="..." />
    <PackageReference Include="xunit.runner.visualstudio" Version="...">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="xunit.v3" Version="..." />
    <PackageReference Include="SilverAssertions..." Version="..." />
  </ItemGroup>
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/tests/SoundAndPicture.Assets.Tests/SoundLibraryTests.cs
public class SoundLibraryTests
{
    private static readonly SoundLibrary Library = new SoundLibrary();

    [Fact]
    public void EffectNames_lists_every_short_sound_by_its_lower_case_file_name()
        => Library.EffectNames.Should().Equal("chime.flac", "hit.flac", "hum.flac", "tick.flac");

    [Fact]
    public void TrackNames_lists_every_track_by_its_lower_case_file_name()
        => Library.TrackNames.Should().Equal("music.ogg");
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/tests/SoundAndPicture.Assets.Tests/SoundLibraryTests.cs
    [Fact]
    public void GetEffect_and_GetTrack_answer_null_for_a_name_that_is_not_a_sound_of_their_set()
    {
        //Arrange
        string[] names = { "no-such-sound.flac", "SOUND-FILES.txt", "music.ogg", "../tracks/music.ogg", null };

        //Act
        bool any = false;
        foreach (string name in names) any |= Library.GetEffect(name) != null;
        any |= Library.GetTrack("hit.flac") != null;

        //Assert
        any.Should().BeFalse();
    }

    [Fact]
    public void Entity_tags_differ_between_files_and_stay_the_same_for_one_file()
    {
        //Arrange
        SoundLibrary another = new SoundLibrary();

        //Act
        string first = Library.GetEffect("hit.flac").ETag;
        string again = another.GetEffect("hit.flac").ETag;
        string other = Library.GetEffect("chime.flac").ETag;

        //Assert
        again.Should().Be(first);
        other.Should().NotBe(first);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/tests/SoundAndPicture.Assets.Tests/SoundLibraryTests.cs
    [Fact]
    public void A_missing_folder_is_reported_with_what_to_do()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), "soundandpicture-no-such-folder-" + Guid.NewGuid().ToString("N"));

        //Act
        Action act = () => _ = new SoundLibrary(folder);

        //Assert
        act.Should().Throw<DirectoryNotFoundException>().WithMessage("*SoundAndPicture.Assets project copies Sounds/*");
    }
```

**Watch for.**
- Include path-like and wrong-set names among the refused names
  (`../tracks/music.ogg`, a text file in the folder, a track asked for as an
  effect, null).
- An entity tag must be stable for the same bytes and differ between files;
  test both.
- The solution's tests run with `dotnet test --solution SoundAndPicture.slnx`.

### Assert media properties from a file's header in a unit test

**When you want this.** The frontend relies on properties of the media files -
mono effects, a sample rate, exact lengths, a loop that has no seam - and a
replaced file must not break them silently.

**The shape.** A small private reader parses the FLAC STREAMINFO block (the
first metadata block after the `fLaC` marker) for sample rate, channels and
total samples - no media library. One test checks every effect against the
lengths its recipe gives; another checks that the looping sound holds whole
periods of every frequency in it, so it loops without a seam.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/tests/SoundAndPicture.Assets.Tests/SoundLibraryTests.cs
    [Fact]
    public void Every_effect_is_mono_48_kHz_and_as_long_as_its_recipe_says()
    {
        //Arrange
        string[] names = { "hit.flac", "chime.flac", "tick.flac", "hum.flac" };

        //Act
        List<string> found = new List<string>();
        foreach (string name in names)
        {
            (int rate, int channels, long samples) = ReadFlacStreamInfo(Library.GetEffect(name).Path);
            found.Add(name + " " + rate + " " + channels + " " + samples);
        }

        //Assert
        found.Should().Equal("hit.flac 48000 1 14400", "chime.flac 48000 1 57600", "tick.flac 48000 1 1920", "hum.flac 48000 1 96000");
    }

    [Fact]
    public void The_moving_sound_holds_whole_periods_of_every_part_so_it_loops_without_a_seam()
    {
        //Arrange
        (int rate, _, long samples) = ReadFlacStreamInfo(Library.GetEffect("hum.flac").Path);
        double seconds = samples / (double)rate;
        // The recipe's frequencies: the 2 Hz swell and the harmonics of 110 Hz.
        double[] frequencies = { 2.0, 110.0, 220.0, 330.0, 440.0, 550.0 };

        //Act
        List<double> fractions = new List<double>();
        foreach (double frequency in frequencies)
        {
            double periods = frequency * seconds;
            fractions.Add(Math.Abs(periods - Math.Round(periods)));
        }

        //Assert
        seconds.Should().Be(2.0);
        fractions.Should().OnlyContain(f => f < 1e-9);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/tests/SoundAndPicture.Assets.Tests/SoundLibraryTests.cs
    /// <summary>
    /// The sample rate, the channel count and the total number of samples of a FLAC file, from its STREAMINFO block
    /// (the first metadata block after the "fLaC" marker: 2 + 2 bytes of block sizes, 3 + 3 bytes of frame sizes, then
    /// 20 bits of sample rate, 3 bits of channels minus one, 5 bits of bits per sample minus one and 36 bits of total
    /// samples).
    /// </summary>
    private static (int Rate, int Channels, long Samples) ReadFlacStreamInfo(string path)
    {
        byte[] head = new byte[4 + 4 + 34];
        using (FileStream stream = File.OpenRead(path))
        {
            stream.ReadExactly(head);
        }

        System.Text.Encoding.ASCII.GetString(head, 0, 4).Should().Be("fLaC");
        (head[4] & 0x7F).Should().Be(0);
        int at = 8 + 10;
        long bits = 0;
        for (int i = 0; i < 8; i++) bits = (bits << 8) | head[at + i];
        int rate = (int)((bits >> 44) & 0xFFFFF);
        int channels = (int)((bits >> 41) & 0x7) + 1;
        long samples = bits & 0xFFFFFFFFFL;
        return (rate, channels, samples);
    }
```

**See also.** "Record how every generated media file was made, beside the
files" in BLUEPRINTS-FilesAndFileSources.md.

## In-page self-tests

### Run an in-page self-test from an address switch and report PASS and FAIL lines

**Also seen in.** AudioDemo's self-test (CodeBrix.WebPlatform.Audio,
`selftest/`).

**When you want this.** What the application does in a real browser (timing,
devices, sound) cannot be checked by unit tests, and you want every check to
run without a person, with a result a driver can read back.

**The shape.** A self-test page that starts by itself when the address
carries `?selftest` (read once at start-up), or from a button. Each check is
an async function returning `Result<String, String>` - Ok(details) for PASS,
Err(details) for FAIL, always with what was measured. A report writes one
`PASS name: ...` or `FAIL name: ...` line to the page and the console, and
ends by setting the page title to `DONE n passed, m failed`. A guard keeps a
second start from running it twice.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
/// What a check reports: Ok(details) for PASS, Err(details) for FAIL.
pub type Outcome = Result<String, String>;
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
/// True when the address asks for the self-test.
pub fn requested() -> bool {
    web::query_flag("selftest")
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
struct Report {
    lines: Signal<Vec<String>>,
    passed: usize,
    failed: usize,
}

impl Report {
    fn line(&mut self, text: String) {
        web::console_log(&text);
        self.lines.write().push(text);
    }

    fn check(&mut self, name: &str, outcome: Outcome) {
        match outcome {
            Ok(detail) => {
                self.passed += 1;
                self.line(format!("PASS {name}: {detail}"));
            }
            Err(detail) => {
                self.failed += 1;
                self.line(format!("FAIL {name}: {detail}"));
            }
        }
    }

    fn finish(&mut self, note: &str) {
        let summary = format!("DONE {} passed, {} failed{note}", self.passed, self.failed);
        web::set_title(&summary);
        self.line(summary);
    }
}

/// Ok when `condition`, with `detail`; else Err with it.
pub fn verdict(condition: bool, detail: String) -> Outcome {
    if condition {
        Ok(detail)
    } else {
        Err(detail)
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
async fn run_check<F: Future<Output = Outcome>>(report: &mut Report, name: &str, check: F) {
    web::console_log(&format!("RUNNING {name}"));
    let outcome = check.await;
    report.check(name, outcome);
    web::sleep_ms(200.0).await;
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
    let running = use_hook(|| Rc::new(Cell::new(false)));
    let start = {
        let (site, probes, follower, handed, running) = (site.clone(), probes.clone(), follower.clone(), handed.clone(), running.clone());
        move || {
            let Some(engine) = site.engine.clone() else {
                return;
            };
            if running.replace(true) {
                return;
            }
            let Some(audio) = timeline::audio_provider() else {
                return;
            };
            let ctx = Ctx {
                site: site.clone(),
                engine,
                probes: probes.clone(),
                follower: follower.clone(),
                fresh,
                positional,
                handed: handed.clone(),
                recorder: Rc::new(RecordingProvider::new(audio)),
                click: web::query_flag("click"),
                placed: RefCell::new(None),
            };
            spawn(run(ctx, lines));
        }
    };
    let auto = start.clone();
    use_hook(move || {
        if requested() {
            auto();
        }
    });
```

**Watch for.**
- The address switches the sample reads: `/self-test?selftest` (checks with
  sound), `/self-test?selftest&click` (audio may not start by itself: the
  page checks what it shows before the first click, then asks its driver for
  a real click), `/graphics-only?selftest` (checks without an engine).
- The failure lines are coloured red with a Tailwind class; every line is
  also on the console, which is what a headless driver reads.
- A check that cannot go on (no canvas drew within 15 s: no WebGPU) finishes
  the run early with a note in the summary rather than reporting a cascade of
  failures.

**See also.** "Wait for a condition frame by frame in a self-test"; "Let a
headless driver give the first click"; "Keep a checklist of what only eyes and
ears can judge" (what the self-test cannot measure).

### Wait for a condition frame by frame in a self-test

**When you want this.** A self-test step must wait until something has
happened (a canvas drew, the audio started, the music is playing), but not
forever.

**The shape.** A helper that checks the condition every animation frame until
a deadline on `performance.now()` and returns whether it held; and one that
waits a given number of frames.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
/// Waits until `condition` holds (checked every animation frame), at most `seconds`; true when it held.
pub async fn wait_for(seconds: f64, mut condition: impl FnMut() -> bool) -> bool {
    let until = web::now_ms() + seconds * 1000.0;
    while web::now_ms() < until {
        if condition() {
            return true;
        }
        web::next_frame().await;
    }
    condition()
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
/// Waits `n` animation frames.
pub async fn frames(n: u32) {
    for _ in 0..n {
        web::next_frame().await;
    }
}
```

**Watch for.**
- A condition that never holds returns false at the deadline; report that
  as a FAIL with what was seen, not as a hang.

### Record every frame a canvas is handed with a probe layer

**When you want this.** A self-test must measure what the canvas host did
frame by frame - the clock's time, the frame's timeline, when the frame was
drawn - and compare canvases that share a clock.

**The shape.** A `Probe` of shared cells (recorded frames, a recording switch,
a compare switch, the layer report, the last frame seen) and a `ProbeScene`
that, in its read step, builds a `ProbeFrame` from the canvas frame and
pushes it while recording. With compare on, it also reads the analysis
through the frame and the engine's own for the same timeline time, so a check
can compare them. The scene draws a moving bar so the canvas is seen to move.
The self-test page puts four probe canvases on two clocks.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/probe.rs
/// One frame as a probe layer saw it.
#[derive(Clone, Debug)]
pub struct ProbeFrame {
    /// The frame's number on its clock.
    pub number: u64,
    /// The clock's time.
    pub time: f64,
    /// The frame's timeline.
    pub timeline: Option<FrameTimeline>,
    /// performance.now() when the layer drew it.
    pub wall: f64,
    /// The analysis through the frame, and the engine's own for the frame's timeline time (when asked for).
    pub analyses: Option<(Option<AudioAnalysis>, Option<AudioAnalysis>)>,
}

/// A probe: what it recorded, and its switches.
#[derive(Clone, Default)]
pub struct Probe {
    /// The recorded frames (while recording).
    pub frames: Rc<RefCell<Vec<ProbeFrame>>>,
    /// Recording on.
    pub recording: Rc<Cell<bool>>,
    /// Compare the analysis through the frame with the engine's in every frame recorded.
    pub compare: Rc<Cell<bool>>,
    /// The layer's frames and errors.
    pub report: LayerReport,
    /// The last frame seen, recorded or not.
    pub last: Rc<RefCell<Option<ProbeFrame>>>,
}

impl PartialEq for Probe {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.frames, &other.frames)
    }
}

impl Probe {
    /// Starts recording afresh.
    pub fn start(&self) {
        self.frames.borrow_mut().clear();
        self.recording.set(true);
    }

    /// Stops recording; the frames recorded.
    pub fn stop(&self) -> Vec<ProbeFrame> {
        self.recording.set(false);
        self.compare.set(false);
        std::mem::take(&mut *self.frames.borrow_mut())
    }

    /// The frames recorded so far (recording goes on).
    pub fn snapshot(&self) -> Vec<ProbeFrame> {
        self.frames.borrow().clone()
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/probe.rs
impl Scene for ProbeScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        let mut seen = ProbeFrame { number: frame.info.number, time: frame.info.time, timeline: frame.timeline, wall: web::now_ms(), analyses: None };
        if self.probe.recording.get() && self.probe.compare.get() {
            let request = AnalysisRequest { waveform_samples: COMPARE_WAVEFORM, spectrum_bands: COMPARE_BANDS, ..AnalysisRequest::default() };
            let through_frame = frame.audio_analysis(&request);
            let from_engine = match (self.engine.as_ref(), frame.timeline) {
                (Some(engine), Some(t)) => engine.analysis(t.time, None, COMPARE_WAVEFORM, COMPARE_BANDS).map(AudioAnalysis::from),
                _ => None,
            };
            seen.analyses = Some((through_frame, from_engine));
        }
        if self.probe.recording.get() {
            self.probe.frames.borrow_mut().push(seen.clone());
        }
        *self.probe.last.borrow_mut() = Some(seen);
    }
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
        Pictures {
            div { class: "mt-4 grid grid-cols-2 gap-2 md:grid-cols-4",
                ProbeCanvas { clock: site.clock.clone(), probe: probes.c1.clone(), id: "probe-controller-1" }
                ProbeCanvas { clock: site.clock.clone(), probe: probes.c2.clone(), id: "probe-controller-2" }
                ProbeCanvas { clock: follower.clone(), probe: probes.f1.clone(), id: "probe-follower-1" }
                ProbeCanvas { clock: follower.clone(), probe: probes.f2.clone(), id: "probe-follower-2" }
                if let Some(clock) = fresh() {
                    ProbeCanvas { clock, probe: probes.x.clone(), id: "probe-fresh" }
                }
            }
```

**Watch for.**
- `stop()` hands back the frames and turns recording and comparing off, so
  every check starts from a clean probe.
- Two canvases of one clock must show the same time for the same frame
  number; the checks count frames in common and frames that differ.

**See also.** "Measure a clock's smoothness against the animation-frame
timestamps".

### Measure a clock's smoothness against the animation-frame timestamps

**When you want this.** You want numbers, not impressions, for how evenly a
clock advances: each frame's clock step against the step between the
browser's animation-frame timestamps.

**The shape.** The application's frame loop notes every animation-frame
timestamp in a bounded thread-local queue. For a moment a probe recorded
(`performance.now()` when the layer drew), `stamp_for` finds the timestamp of
the frame it fell in. For consecutive recorded frames, the clock's step and
the timestamps' step are paired, and a `spread` helper gives the median, the
95th percentile and the largest error in milliseconds.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/probe.rs
thread_local! {
    /// The timestamps of the last animation frames of the application's frame loop.
    static STAMPS: RefCell<VecDeque<f64>> = const { RefCell::new(VecDeque::new()) };
}

/// Notes an animation frame's timestamp (the application's frame loop calls it every frame).
pub fn note_frame(timestamp: f64) {
    STAMPS.with(|s| {
        let mut s = s.borrow_mut();
        s.push_back(timestamp);
        if s.len() > 6000 {
            s.pop_front();
        }
    });
}

/// The timestamp of the animation frame a moment `wall` (performance time, milliseconds) fell in: every
/// requestAnimationFrame callback of one frame gets that frame's timestamp, and runs after it, before the next.
pub fn stamp_for(wall: f64) -> Option<f64> {
    STAMPS.with(|s| s.borrow().iter().rev().find(|t| **t <= wall).copied())
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
/// The median, the 95th percentile and the largest of the absolute values, in milliseconds (values in seconds).
pub fn spread(values: &[f64]) -> (f64, f64, f64) {
    if values.is_empty() {
        return (f64::NAN, f64::NAN, f64::NAN);
    }
    let mut v: Vec<f64> = values.iter().map(|x| x.abs() * 1000.0).collect();
    v.sort_by(f64::total_cmp);
    (v[v.len() / 2], v[(v.len() * 95 / 100).min(v.len() - 1)], v[v.len() - 1])
}

/// For each pair of consecutive frames: the clock's step, and the step of the animation-frame timestamps (seconds).
fn steps(frames: &[ProbeFrame]) -> Vec<(f64, f64, f64)> {
    frames
        .windows(2)
        .filter_map(|pair| {
            let a = stamp_for(pair[0].wall)?;
            let b = stamp_for(pair[1].wall)?;
            (b > a).then(|| (pair[1].time - pair[0].time, (b - a) / 1000.0, pair[1].wall))
        })
        .collect()
}
```

The frame loop notes each timestamp:

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
            let timestamp = web::next_frame().await;
            selftest::note_frame(timestamp);
```

**Watch for.**
- Every `requestAnimationFrame` callback of one frame gets that frame's
  timestamp and runs after it, before the next - which is why the latest
  timestamp at or before a moment is that moment's frame.
- On a following clock multiply the frame step by the engine's rate before
  comparing.

### Wrap the registered sound provider to record what the clocks ask for

**When you want this.** A self-test must see every sound start a canvas clock
asks for - the name, the timeline time it was asked to start at, and when it
was asked - to prove that cues are asked once, exactly, and ahead of time.

**The shape.** A `RecordingProvider` implements the platform's
`AudioProvider` trait around the provider it wraps (the engine's): it records
each `play` (with the clock provider's `now()` at the moment of asking) and
each `stop`, then passes the call on; analysis is passed through. The
self-test registers it in the engine's place with
`timeline::register_audio_provider` for its run, and registers the inner
provider again at the end.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/probe.rs
/// One start a canvas clock asked the sound provider for.
#[derive(Clone, Debug)]
pub struct Play {
    /// The sound's name.
    pub name: String,
    /// The timeline time it was asked to start at.
    pub at: f64,
    /// The timeline's time when it was asked (the clock provider's now()).
    pub asked_at: f64,
    /// What the engine answered.
    pub id: Option<SoundId>,
}

/// A sound provider that records every start and stop, then hands it to the provider it wraps (the engine's). The
/// application registers it in the engine's place for the self-test only.
pub struct RecordingProvider {
    inner: Rc<dyn AudioProvider>,
    plays: RefCell<Vec<Play>>,
    stops: RefCell<Vec<(SoundId, f64)>>,
}

impl RecordingProvider {
    /// Wraps `inner`.
    pub fn new(inner: Rc<dyn AudioProvider>) -> RecordingProvider {
        RecordingProvider { inner, plays: RefCell::new(Vec::new()), stops: RefCell::new(Vec::new()) }
    }

    /// The provider it wraps.
    pub fn inner(&self) -> Rc<dyn AudioProvider> {
        self.inner.clone()
    }

    /// The starts recorded so far.
    pub fn plays(&self) -> Vec<Play> {
        self.plays.borrow().clone()
    }

    /// The stops recorded so far.
    pub fn stops(&self) -> Vec<(SoundId, f64)> {
        self.stops.borrow().clone()
    }
}

impl AudioProvider for RecordingProvider {
    fn play(&self, name: &str, at: f64) -> Option<SoundId> {
        let asked_at = timeline::clock_provider().map_or(f64::NAN, |c| c.now());
        let id = self.inner.play(name, at);
        self.plays.borrow_mut().push(Play { name: name.to_string(), at, asked_at, id });
        id
    }

    fn stop(&self, sound: SoundId, at: f64) {
        self.stops.borrow_mut().push((sound, at));
        self.inner.stop(sound, at);
    }

    fn analysis(&self, at: f64, request: &AnalysisRequest) -> Option<AudioAnalysis> {
        self.inner.analysis(at, request)
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
    // The recording sound provider, around the engine's, for the rest of the run.
    timeline::register_audio_provider(ctx.recorder.clone());
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
    timeline::register_audio_provider(ctx.recorder.inner());
```

**Watch for.**
- A provider is called in the middle of its caller's work: it does what it
  is asked and returns. The platform's registry never holds its borrow while
  a provider's code runs, so a provider may itself look providers up (as
  this one does with `clock_provider()`).
- Registering replaces whatever is registered; keep the original to put it
  back.

**See also.** AGENT-README.txt, `codebrix_webplatform::timeline` (THE
REGISTRY).

### Let a headless driver give the first click

**When you want this.** A self-test must check the state before the first
user action (no audio yet) and then a REAL user action, in a headless browser
- without evaluating any script in the page.

**The shape.** With `&click` in the address, the check records frames for a
moment, reads the page's own status line from the DOM by element id, then
writes `ACTION click` to the console. The driver - which reads the title, the
console and the DOM over the DevTools protocol - answers with
`Input.dispatchMouseEvent`. The check waits for the audio to start and then
measures that the clock did not jump across the start.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
/// The text of an element of the page (DOM read, no script).
fn element_text(id: &str) -> String {
    web::window().document().and_then(|d| d.get_element_by_id(id)).and_then(|e| e.text_content()).unwrap_or_default()
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
    if ctx.click {
        let status = engine.status();
        let said = element_text("audio-state");
        probe.start();
        web::sleep_ms(1500.0).await;
        let before = probe.snapshot();
        if status != AudioStatus::NotStarted {
            problems.push(format!("status before the click {status:?}"));
        }
        if !said.contains("NOT started") {
            problems.push(format!("the page did not say audio has not started: \"{said}\""));
        }
        let advanced = before.last().zip(before.first()).map_or(0.0, |(l, f)| (l.time - f.time) / ((l.wall - f.wall) / 1000.0));
        let not_started = before.iter().all(|f| f.timeline.is_some_and(|t| t.state == TimelineState::NotStarted && t.controlling));
        if !(0.97..1.03).contains(&advanced) || !not_started {
            problems.push(format!("before the click the clock ran at {advanced:.3} x frame time (timeline NotStarted in every frame: {not_started})"));
        }
        details.push(format!("before the click: status {status:?}, the page said \"{said}\", the controlling clock ran at {advanced:.3} x real time on frame time over {} frames, timeline NotStarted", before.len()));
        // A stream placed on the timeline (track time = timeline time) BEFORE the first click; the next check reads it.
        match crate::sounds::open_on_timeline(engine, "self-test placed", 0.0) {
            Ok(stream) => *ctx.placed.borrow_mut() = Some(stream),
            Err(error) => problems.push(format!("the stream before the click could not be opened: {error}")),
        }
        web::console_log("ACTION click");
        if !wait_for(15.0, || engine.audio_started()).await {
            probe.stop();
            return Err(format!("audio never started after the click: {:?}", engine.status()));
        }
```

**Watch for.**
- Headless Chrome with real WebGPU on Linux needs
  `--enable-unsafe-webgpu --enable-features=Vulkan --use-angle=vulkan`
  (without the last the device is lost at once), plus
  `--autoplay-policy=no-user-gesture-required` for the run where sound starts
  by itself (MAINTAINER-README.txt, A RUN WITHOUT A SCREEN).
- Without `&click`, the check expects the audio to start by itself and fails
  with a hint about the autoplay switch.

### Add a canvas to a running clock and check that it draws

**When you want this.** Canvases come and go while a clock runs (a page
section shown later, a view toggled), and each new one must draw on the
shared clock at once - with or without an engine.

**The shape.** The self-test component holds a `Signal<bool>` that shows or
hides a probe canvas on the same clock. The run sets it, waits until the new
probe has drawn a number of frames, hides it, and later shows it again and
checks again. The same pattern shows the positional view only for the
positional check.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
/// The checks of the graphics-only page (no engine made): run by the page itself with `?selftest`.
#[component]
pub fn GraphicsOnlySelfTest(clock: CanvasClock, seen: Rc<RefCell<Seen>>) -> Element {
    let probes = use_hook(|| (Probe::default(), Probe::default(), Probe::default()));
    let lines = use_signal(Vec::<String>::new);
    let later = use_signal(|| false);
    let (p1, p2, p3) = probes.clone();
    let check_clock = clock.clone();
    use_hook(move || {
        spawn(run_graphics_only(check_clock, (p1, p2, p3), later, seen.clone(), lines));
    });
    rsx! {
        div { class: "mt-4 grid grid-cols-2 gap-2",
            ProbeCanvas { clock: clock.clone(), probe: probes.0.clone(), id: "probe-plain-1" }
            ProbeCanvas { clock: clock.clone(), probe: probes.1.clone(), id: "probe-plain-2" }
            if later() {
                ProbeCanvas { clock: clock.clone(), probe: probes.2.clone(), id: "probe-plain-later" }
            }
        }
        div { id: "self-test-lines", class: "mt-4 space-y-1",
            for line in lines() {
                p { class: if line.starts_with("FAIL") { "font-mono text-xs text-red-400" } else { READOUT }, "{line}" }
            }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
    later.set(true);
    let early = wait_for(3.0, || *p3.report.frames.borrow() > 30).await;
    report.check("a canvas added early draws", verdict(early, format!("a canvas on the clock, made {:.1} s after the page: {} frames drawn", web::now_ms() / 1000.0, p3.report.frames.borrow())));
    later.set(false);
```

### Prove in the page that splitting left the main file's text formatting whole

**When you want this.** Bundle splitting moves code AND data out of the main
file into pieces. The smallest constants - the byte template each `format!`
stores - can be kept by the linker as the tail of a longer constant that
belongs to a piece; if the splitter takes it away, formatting in the main file
gives an empty string (and the platform's REST client, which builds its
addresses with such a template, fails). You want the page itself to show
whether that happened.

**The shape.** A `selfcheck` module in the main file holds probes: each formats
known values (through `black_box`, so it happens at run time) and compares
with the text it must give. `App` runs them once on its first render, before
any piece has arrived, and keeps the result in a `OnceLock`; the layout (never
split) shows the count of failures in the footer as a `data-failed`
attribute; a Diagnostics page runs them again and adds probes of its own whose
templates END like the main file's, which is the arrangement that would be
damaged. A difference between "at start" and "now" shows data a piece brought
back.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/selfcheck.rs
/// Runs the probes of the main file now. The values go through `black_box` so that the compiler
/// formats them when the application runs, not when it is built.
#[inline(never)]
pub fn run() -> Vec<Probe> {
    let a = black_box(String::from("ab"));
    let b = black_box("/cd");
    let c = black_box("ef");
    let n = black_box(42_i32);
    let mut pushed = a.clone();
    pushed.push_str(b);
    vec![
        // The form the platform's REST client builds every address with (origin, then path).
        Probe { expression: r#"format!("{}{}", a, b)"#, expected: "ab/cd", actual: format!("{}{}", a, b) },
        Probe { expression: r#"format!("{}", a)"#, expected: "ab", actual: format!("{}", a) },
        Probe { expression: r#"format!("{}{}{}", a, b, c)"#, expected: "ab/cdef", actual: format!("{}{}{}", a, b, c) },
        Probe { expression: r#"format!("{}|{}", a, b)"#, expected: "ab|/cd", actual: format!("{}|{}", a, b) },
        Probe { expression: r#"format!("{} {}", a, b)"#, expected: "ab /cd", actual: format!("{} {}", a, b) },
        Probe { expression: "n.to_string()", expected: "42", actual: n.to_string() },
        // No template at all: the comparison that must always hold.
        Probe { expression: "a.clone() + push_str(b)", expected: "ab/cd", actual: pushed },
    ]
}

static AT_START: OnceLock<Vec<Probe>> = OnceLock::new();

/// What the probes gave the first time this was called. `App` calls it on its first render, so
/// that is the state of the main file before any piece has been downloaded.
pub fn at_start() -> &'static [Probe] {
    AT_START.get_or_init(run)
}
```

The output is shown with a helper that does not itself use `format!`:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/selfcheck.rs
/// A text between double quotes, put together without `format!` so that it shows what a probe
/// gave even when formatting itself is what is broken. An empty text shows as `""`.
pub fn quoted(text: &str) -> String {
    let mut out = String::with_capacity(text.len() + 2);
    out.push('"');
    out.push_str(text);
    out.push('"');
    out
}
```

The run at start, in the root component:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/main.rs
    // The formatting self-check, run once before any piece of the application is downloaded.
    use_hook(|| selfcheck::at_start().len());
```

The page's own probes, which live in its piece:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/diagnostics.rs
/// The probes that live in this page's piece.
#[inline(never)]
fn page_probes() -> Vec<Probe> {
    let a = black_box(String::from("ab"));
    let b = black_box("/cd");
    let c = black_box("ef");
    vec![
        Probe { expression: r#"format!("order-{}{}", a, b)"#, expected: "order-ab/cd", actual: format!("order-{}{}", a, b) },
        Probe { expression: r#"format!("quote:{}{}{}", a, b, c)"#, expected: "quote:ab/cdef", actual: format!("quote:{}{}{}", a, b, c) },
        Probe { expression: r#"format!("customer #{} {}", a, b)"#, expected: "customer #ab /cd", actual: format!("customer #{} {}", a, b) },
    ]
}
```

The footer's result, readable by a browser check on every page:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
                    p {
                        id: "format-check",
                        "data-failed": failed_at_start as i64,
                        class: if failed_at_start == 0 { "flex items-center gap-1.5" } else { "flex items-center gap-1.5 font-semibold text-red-700" },
                        Icon { name: if failed_at_start == 0 { IconName::Check } else { IconName::Alert }, class: if failed_at_start == 0 { "size-4 text-emerald-700" } else { "size-4 text-red-700" } }
                        if failed_at_start == 0 { "Formatting self-check passed at start." } else { "Formatting self-check FAILED at start: see Diagnostics." }
                    }
```

**Watch for.**
- The probes must run in the MAIN file: call them from `App` and the layout,
  never only from a page (a page is a piece).
- The words shown for the result are chosen, not formatted: formatting is what
  is being checked.
- The checklist reads `#format-check[data-failed]` on every page and, on the
  Diagnostics page (also opened as a deep link), `#selfcheck-main`'s
  `data-failed-at-start` and `data-failed-now` and `#selfcheck-page`'s
  `data-failed`; every value must be 0.

**See also.** MAINTAINER-README.txt of the sample, CHECKING IN A BROWSER;
"Give a browser check stable ids to read".

## Checking in a browser

### Give a browser check stable ids to read

**Also seen in.** every page of all three ApplicationSplitter frontends (`id="page-title"`)

**When you want this.** The site is checked by driving a browser over its
debugging protocol and reading the page text, not screenshots. The check
needs fixed hooks: which page is open, what a number says, whether a step
passed.

**The shape.** Every page's heading carries `id="page-title"` (the shared
`PageHeader` component puts it there); numbers a check reads get an id through
an optional prop; results are written as `data-*` attributes with plain
numbers.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/ui.rs
/// The title row of a page: the heading (`id="page-title"`), a line under it, and actions on
/// the right.
#[component]
pub fn PageHeader(title: String, description: Option<String>, children: Element) -> Element {
    rsx! {
        PageTitle { title: title.clone() }
        div { class: "flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between",
            div { class: "min-w-0",
                h1 { id: "page-title", class: "text-2xl font-bold tracking-tight text-gray-900 sm:text-3xl", "{title}" }
                if let Some(description) = description {
                    p { class: "mt-1 max-w-2xl text-sm text-gray-600", "{description}" }
                }
            }
            div { class: "flex shrink-0 flex-wrap items-center gap-2", {children} }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/ui.rs
/// One headline number: a label, the value, and how it moved.
#[component]
pub fn Stat(
    label: String,
    value: String,
    /// An id for the value, for the numbers a test reads.
    value_id: Option<String>,
    change: String,
    #[props(default = true)] up: bool,
    icon: IconName,
) -> Element {
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/diagnostics.rs
                    table {
                        id: "selfcheck-main",
                        "data-failed-at-start": failed_at_start as i64,
                        "data-failed-now": failed_now as i64,
                        class: TABLE,
```

**Watch for.**
- An `Option<String>` prop passed to `id:` writes no attribute when it is
  `None` (`p { id: value_id, ... }` in `Stat`).
- The sample keeps the browser-driving client outside the repository and
  starts headless Chrome with its own scratch profile; stop the browser by the
  process you started, never by a name search (MAINTAINER-README.txt,
  CHECKING IN A BROWSER).

### Check a built and deployed site in a real browser before calling it done

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
(the headless-browser client it describes)

**When you want this.** After `run`, before trusting a change that touches
serving, headers, fonts or the offline page: the automated tests use a fake
built frontend, so a short check against the real containers (or a backend
started from a publish folder) catches what only the real site shows.

**The shape.** A checklist in the maintainer file: pages and deep links,
the not-found page, signing in with the demo account, the hubs' negotiate
calls, a console free of exceptions and Content-Security-Policy violations,
the typeface, the caching and compression headers, the offline file, and no
horizontal overflow on a narrow screen. It is driven from a small client
kept outside the repository; no screenshots.

**Code.**

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
  - the headers: dx-hashed files Cache-Control "public, max-age=31536000,
    immutable", index.html and the pages no-cache; Content-Encoding br, or
    gzip when only gzip is asked for - /THIRD-PARTY-NOTICES.txt (text/plain;
    charset=utf-8) included;
  - THE OFFLINE FILE: with the app open on the sign-in page, put an
    app-offline.html into wwwroot/ of a backend started from a publish
    folder (create the folder): every page answers 503 with that file, and
    signing in shows "WorkSite is down for maintenance..." (the sign-in
    page's err.is_offline()); delete the file and signing in works again,
    with no restart;
  - no horizontal overflow at 360 px.
```

**Watch for.**
- The 401 answers of `/api/auth/me` and `/api/auth/refresh` before signing
  in are expected in the console; anything else is a finding.
- The offline file goes into `wwwroot/` (the developer's folder), never into
  `frontend-built/`; the backend serves it without a restart (AGENT-README,
  THE OFFLINE FILE).

**See also.** "Check a several-application site in a browser" (the same kind
of checklist for a site of several frontend applications).

### Check a several-application site in a browser

**When you want this.** Before shipping a site with several frontend
applications (one of them split), you want to confirm by hand or with a
script that each application, the links between them, the lazy loading and
the backend's answers behave.

**The shape.** Build and start the site with the build program's `run`
command (backend at http://localhost:5210/), then drive a headless browser
over its debugging protocol and read page text, the console, the network log
and computed styles. The sample keeps no such script in the repository; the
checklist lives in its MAINTAINER-README.txt.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
                case "run":
                    await BuildAsync(frontend, root, null, configuration, stop.Token);
                    return Run("dotnet", $"run --project \"{BackendProject(root)}\" --configuration Release --no-launch-profile --urls http://localhost:5210", root);
```

What the sample's checklist asks (from its MAINTAINER-README.txt, CHECKING IN
A BROWSER):
- each application loads at its address (`/`, `/sales`, `/admin`) with its
  own pages, and a deep link typed directly loads that page;
- the links between applications load the other application;
- REST calls work from every application, and the POST carries the
  `X-Requested-With` marker;
- the console shows no errors and no Content-Security-Policy violations;
- in the split application the network log shows the main `.wasm`, the shared
  chunks a piece uses and that piece only; later pages fetch only their own
  piece and chunks not fetched yet; a second visit fetches nothing; in the
  unsplit application there is one `.wasm` and no pieces;
- `.wasm`, `.js` and `.css` arrive with `Content-Encoding: br` (or gzip when
  Brotli is not accepted); `/sales/index.html.br` answers 404;
- `/codebrix-frontends.toml` and `/.gitignore` answer 404; an unknown `/api`
  address answers 404 with the platform's problem body;
- hashed files (`-dxh<hex>`) have `Cache-Control: public, max-age=31536000,
  immutable`; every `index.html`, every fallback page and the notices have
  `no-cache`;
- the offline file: creating `wwwroot/app-offline.html` (no restart) makes
  every page of every application answer 503 with that page and
  `Cache-Control: no-store`, every `/api` request and the hub 503 with the
  problem body (code "offline"); deleting it restores the site;
- a published backend (`dotnet publish ... -o <folder>`, started from that
  folder) serves the three applications as `run` does;
- the themes hold whatever the browser's setting, with no horizontal overflow
  at 360 px.

**Watch for.**
- Start the browser with its own scratch profile folder and stop it by the
  process you started, never by a name search.

**See also.** AGENT-README.txt, THE OFFLINE FILE and COMPRESSION; "Verify
the split in the browser's network log" (the network-log part in detail);
"Give a browser check stable ids to read".

### Verify the split in the browser's network log

**When you want this.** After a split build you want to see that the
browser downloads what the design says: the main file and the first page's
piece on arrival, each other page's piece on first visit, nothing on a second
visit, and a hand-split piece when it is first used.

**The shape.** Start the built site (`run`), drive a browser with its own
scratch profile, and read the network log. The sample's checklist:

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  - in sales, the network log shows the lazy loading: the first page
    requests the main .wasm, the shared chunks its piece uses
    (chunk_<n>_split-dxh....wasm: the code and data that several pieces
    use, held once; how many there are depends on the platform version and
    its SharedChunkThreshold - see CODE SPLITTING in the root AGENT-README)
    and ITS OWN route piece (module_..._route...) only; opening another page
    for the first time requests that page's piece and only the chunks not
    requested yet (each is fetched once per page load); a second visit
    requests nothing new; a deep link requests the main .wasm, the chunks of
    the page it opens and its piece. An application whose pieces share
    nothing has an empty chunk, which is never requested. The parts split
    by hand (with the lower-level forms of CODE SPLITTING) request their
    pieces when they are first used;
```

and for the application that is not split:

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  - in admin, there is one .wasm file and no pieces;
```

Each hand-split part has a visible trigger and a stable id to read: the
Reports page's `#run-forecast` button (the `forecast` piece), the Orders
page's `#details-<number>` buttons (`order_details`) and the Customers page's
`#toggle-insights` (`lazy`).

**Watch for.**
- Do this against `build` / `run`, never `serve` (which does not split).
- The piece names to look for: `module_<n>_route<Name>...` for a page,
  `module_<n>_forecast`, `module_<n>_order_details` and
  `module_<n>_lazy_LazyAccountInsights` for the hand-split parts (the file
  names follow AGENT-README.txt, CODE SPLITTING, THE FILE NAMES; dx adds
  `-dxh<hash>`), `chunk_<n>_split...` for shared chunks, `__wasm_split-dxh...js`
  for the loader.
- In the same session, check the formatting self-check and that the
  console shows no Content-Security-Policy violation.

**See also.** "Prove in the page that splitting left the main file's text
formatting whole"; "Check a several-application site in a browser";
AGENT-README.txt, CODE SPLITTING.

### Keep a checklist of what only eyes and ears can judge

**When you want this.** A self-test measures timing, but whether the picture
and the sound FEEL together needs a person; the checks a person must make
should be written down with the sample.

**The shape.** A section of the maintainer file lists, page by page, what to
watch and listen for (with headphones for positional sound), including the
state before the first click.

**Code.**

From `CodeBrix.WebPlatform/samples/SoundAndPicture/MAINTAINER-README.txt`:

```text
The self-test measures the timing; these need a person (with headphones for
the positional page):

  - One timeline: the dial and the beat lamp keep time with the music's kick;
    pause stops both at once; a seek moves both; at 0.5x the music is an
    octave lower and the dial turns at half speed, at 2x an octave higher.
  - Visualizer: the bars and the disc feel locked to the music (they move on
    the kick, twice a second from 0:10), and follow a seek at once.
  - Sounds at points: each thud is heard as the ball touches the floor, each
    chime as a shape appears; after a seek back the hits come again with the
    ball.
  - Positional: the hum moves with the orange disc - from the right when it
    is to the right of the camera, louder when it is near; turning the camera
    turns the sound.
  - Before the first click: the pictures move, nothing sounds, the layout
    says audio has not started; the click starts the sound without the
    pictures jumping.
```
