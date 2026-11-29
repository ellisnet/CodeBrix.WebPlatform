using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

/// <summary>
/// <see cref="CrateMode.ApplicationAddsCrates"/> with the REAL platform crates and REAL crates
/// from crates.io: a developer's crates sit beside the platform's and the bundles' crates when
/// they do not conflict (no warning, no extra step), a crate added while dx serve runs is fetched
/// without touching the frontend's cargo configuration, and a conflict - the frontend's own, or
/// one that comes with a crate it names - is refused with an explanation. OPT-IN, because it needs
/// the network (crates.io) and cargo: it runs only with CODEBRIX_WEBPLATFORM_NETWORK_TESTS=1.
/// The crates.io crates are chosen to be stable over time, but crates.io moves: a release of one
/// of them can change what is fetched (the assertions name only what the cases are about).
/// </summary>
public class ApplicationAddsCratesNetworkTests
{
    private const string Switch = "CODEBRIX_WEBPLATFORM_NETWORK_TESTS";

    private static bool Enabled => Environment.GetEnvironmentVariable(Switch) == "1";

    private static void SkipUnlessEnabled()
    {
        Assert.SkipUnless(Enabled, $"needs the network (crates.io) and cargo: set {Switch}=1 to run it.");
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");
    }

    private static string Archive => PlatformCrates.GetArchivePath(AppContext.BaseDirectory);

    private static IReadOnlyDictionary<string, HashSet<string>> PlatformVersions(PlatformFrontendOptions options)
        => PlatformCrates.ReadVendoredCrates(options.VendorDirectory);

    private static (PlatformFrontendOptions Options, PlatformFrontend Frontend) Create(TempFolder folder, string dependencies, string library, params CrateBundle[] bundles)
    {
        // As every platform frontend, it names the shared crate (by path; the cargo configuration
        // gives its two package names to that copy, and cargo warns about a patch it does not use).
        folder.Write("frontend/Cargo.toml", "[package]\nname = \"adds-crates-frontend\"\nversion = \"0.1.0\"\nedition = \"2021\"\n\n[dependencies]\ncodebrix-webplatform = { path = \"platform/codebrix-webplatform\" }\n" + dependencies);
        folder.Write("frontend/src/lib.rs", "pub use codebrix_webplatform::dates::Date;\n" + library);
        var options = new PlatformFrontendOptions
        {
            FrontendDirectory = folder.Combine("frontend"),
            BackendAssemblyPath = Frontends.SampleBackendAssembly,
            CrateMode = CrateMode.ApplicationAddsCrates,
            GenerateMissingStylesheet = false,
        };
        return (options, new PlatformFrontend(options, AppContext.BaseDirectory) { CrateBundlesOverride = bundles });
    }

    private static async Task<string> CargoCheckMustSucceed(string directory)
    {
        var run = await VendoredCrates.CargoAsync(directory, TestContext.Current.CancellationToken, "check", "--offline", "--locked");
        if (!run.Succeeded)
        {
            // The first offline build after a materialize may complete the lock file with the
            // crates the frontend adds; --locked then refuses, so build once without it.
            run = await VendoredCrates.CargoAsync(directory, TestContext.Current.CancellationToken, "check", "--offline");
        }

        run.Succeeded.Should().BeTrue("the frontend should build offline from the vendor folder, but cargo said: " + run.Output);
        return run.Output;
    }

    [Fact]
    public async Task a_harmless_crate_with_dependencies_of_its_own_is_added_beside_the_platforms_crates_and_builds_offline_without_a_warning()
    {
        SkipUnlessEnabled();

        //Arrange
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, "textwrap = \"0.16\"\n", "pub fn lines(text: &str) -> usize { textwrap::wrap(text, 10).len() }\n");

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var output = await CargoCheckMustSucceed(options.FrontendDirectory);
        var again = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        result.AddedCrates.Should().Contain(c => c.StartsWith("textwrap 0.16.", StringComparison.Ordinal));
        result.AddedCrates.Count.Should().BeGreaterThan(1, "textwrap brings dependencies of its own");
        var provided = AddedCrates.Provided(options.VendorDirectory);
        result.AddedCrates.Select(c => c.Split(' ')[0]).Should().NotContain(provided.Keys, "a crate the platform provides is never added again");
        Warnings(output).Should().BeEmpty();
        again.AddedCrates.Should().Equal(result.AddedCrates);
        again.VendorChanged.Should().BeFalse("nothing is fetched when the vendor folder already serves the frontend");
        var lockFile = File.ReadAllText(folder.Combine("frontend/Cargo.lock"));
        lockFile.Should().Contain("name = \"textwrap\"");
        lockFile.Should().NotContain("[[patch.unused]]");
        File.ReadAllText(options.CargoConfigurationFile).Should().Contain("offline = true");
    }

    [Fact]
    public async Task an_added_crate_that_depends_on_a_platform_crate_compatibly_uses_the_platforms_copy()
    {
        SkipUnlessEnabled();

        //Arrange
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, "console_error_panic_hook = \"0.1.7\"\nserde_json = \"1\"\n",
            "pub fn set_up() { std::panic::set_hook(Box::new(console_error_panic_hook::hook)); }\npub fn text() -> String { serde_json::json!({ \"a\": 1 }).to_string() }\n");

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var output = await CargoCheckMustSucceed(options.FrontendDirectory);

        //Assert
        result.AddedCrates.Should().Equal("console_error_panic_hook 0.1.7");
        Warnings(output).Should().BeEmpty();
        var versions = PlatformVersions(options);
        var lockFile = File.ReadAllText(folder.Combine("frontend/Cargo.lock"));
        lockFile.Should().Contain("name = \"wasm-bindgen\"\nversion = \"" + versions["wasm-bindgen"].Single() + "\"");
        lockFile.Split("name = \"wasm-bindgen\"\n").Length.Should().Be(2, "cargo uses the platform's one copy");
    }

    [Fact]
    public async Task added_crates_mix_with_the_crates_of_two_registered_bundles()
    {
        SkipUnlessEnabled();

        //Arrange
        using var folder = new TempFolder();
        var one = Bundle("one", "My.AddIn.One", "1.0",
            ("codebrix-test-addin-one", "0.1.0", "serde = { version = \"1\", features = [\"derive\"] }\n", "#[derive(serde::Serialize)]\npub struct Point { pub x: i32 }\n"));
        var two = Bundle("two", "My.AddIn.Two", "1.0",
            ("codebrix-test-addin-two", "0.1.0", "js-sys = \"0.3\"\ncodebrix-test-addin-one = \"=0.1.0\"\n", "pub fn origin() -> codebrix_test_addin_one::Point { codebrix_test_addin_one::Point { x: 0 } }\npub fn array() -> js_sys::Array { js_sys::Array::new() }\n"));
        var (options, frontend) = Create(folder,
            "codebrix-test-addin-one = \"=0.1.0\"\ncodebrix-test-addin-two = \"=0.1.0\"\nconsole_error_panic_hook = \"0.1.7\"\ntextwrap = \"0.16\"\n",
            "pub fn x() -> i32 { codebrix_test_addin_two::origin().x + codebrix_test_addin_one::Point { x: 1 }.x }\npub fn set_up() { std::panic::set_hook(Box::new(console_error_panic_hook::hook)); }\npub fn lines(text: &str) -> usize { textwrap::wrap(text, 10).len() }\n",
            one, two);

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var output = await CargoCheckMustSucceed(options.FrontendDirectory);

        //Assert
        result.CrateBundles.Select(b => b.Name).Should().Equal("one", "two");
        result.AddedCrates.Should().Contain("console_error_panic_hook 0.1.7");
        result.AddedCrates.Should().Contain(c => c.StartsWith("textwrap 0.16.", StringComparison.Ordinal));
        result.AddedCrates.Should().NotContain(c => c.StartsWith("codebrix-test-addin", StringComparison.Ordinal));
        Warnings(output).Should().BeEmpty();
        Directory.Exists(Path.Combine(options.VendorDirectory, "codebrix-test-addin-one-0.1.0")).Should().BeTrue();
    }

    [Fact]
    public async Task a_direct_conflict_is_refused_naming_the_crate_the_version_wanted_and_the_version_provided()
    {
        SkipUnlessEnabled();

        //Arrange
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, "serde_json = \"=1.0.140\"\n", "pub fn text() -> String { serde_json::json!({ \"a\": 1 }).to_string() }\n");

        //Act
        Func<Task> act = () => frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        var thrown = await act.Should().ThrowAsync<FrontendBuildException>();
        var provided = PlatformVersions(options)["serde_json"].Single();
        thrown.Which.Message.Should().Contain("the frontend's own Cargo.toml asks for serde_json =1.0.140, but the platform provides serde_json " + provided);
        thrown.Which.Message.Should().Contain("What to do:");
        File.Exists(Path.Combine(options.VendorDirectory, AddedCrates.RecordFileName)).Should().BeFalse("nothing was added");
        File.ReadAllText(options.CargoConfigurationFile).Should().Contain("offline = true", "the build's configuration is written back");
    }

    [Fact]
    public async Task an_indirect_conflict_is_refused_naming_the_developers_crate_the_crate_in_conflict_and_both_versions()
    {
        SkipUnlessEnabled();

        //Arrange
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, "derive-new = \"0.5\"\n", "#[derive(derive_new::new)]\npub struct Point { pub x: i32 }\n");

        //Act
        Func<Task> act = () => frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        var thrown = await act.Should().ThrowAsync<FrontendBuildException>();
        var syn = string.Join(" and ", CargoRequirement.Sort(PlatformVersions(options)["syn"]));
        thrown.Which.Message.Should().Contain("derive-new 0.5.");
        thrown.Which.Message.Should().Contain(", which the frontend names in its Cargo.toml, asks for syn ^1, but the platform provides syn " + syn);
        thrown.Which.Message.Should().Contain("as a second copy");
        var lockAfter = File.ReadAllText(folder.Combine("frontend/Cargo.lock"));
        lockAfter.Should().NotContain("derive-new", "the frontend's Cargo.lock is left as it was");
    }

    [Fact]
    public async Task a_crate_added_while_dx_serve_runs_is_fetched_without_replacing_the_frontends_cargo_configuration()
    {
        SkipUnlessEnabled();

        //Arrange: materialized; then, as during a serve, the developer adds a crate and saves.
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, string.Empty, string.Empty);
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var configuration = File.ReadAllText(options.CargoConfigurationFile);
        var writes = 0;
        using var watcher = new FileSystemWatcher(Path.GetDirectoryName(options.CargoConfigurationFile)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        watcher.Changed += (_, _) => Interlocked.Increment(ref writes);
        watcher.Created += (_, _) => Interlocked.Increment(ref writes);
        watcher.Renamed += (_, _) => Interlocked.Increment(ref writes);
        watcher.EnableRaisingEvents = true;
        folder.Write("frontend/Cargo.toml", File.ReadAllText(folder.Combine("frontend/Cargo.toml")) + "textwrap = \"0.16\"\n");
        folder.Write("frontend/src/lib.rs", "pub use codebrix_webplatform::dates::Date;\npub fn lines(text: &str) -> usize { textwrap::wrap(text, 10).len() }\n");
        var plan = ApplicationPlan.Create(options)[0];

        //Act
        var said = await frontend.RefreshAddedCratesWhileServingAsync(plan, TestContext.Current.CancellationToken);
        var output = await CargoCheckMustSucceed(options.FrontendDirectory);
        await Task.Delay(500, TestContext.Current.CancellationToken);

        //Assert
        said.Should().StartWith("the vendor folder was brought in step");
        Directory.EnumerateDirectories(options.VendorDirectory, "textwrap-0.16.*").Should().NotBeEmpty();
        File.ReadAllText(options.CargoConfigurationFile).Should().Be(configuration);
        writes.Should().Be(0, "the frontend's cargo configuration is never replaced while the crates are worked out, so a dx build meanwhile is not disturbed");
        Warnings(output).Should().BeEmpty();
    }

    [Fact]
    public async Task a_conflict_that_comes_with_a_crate_behind_a_feature_of_the_frontend_is_refused_too()
    {
        SkipUnlessEnabled();

        //Arrange: derive-new 0.5 (which needs syn 1) only behind the frontend's own feature.
        using var folder = new TempFolder();
        var (_, frontend) = Create(folder, "textwrap = \"0.16\"\nderive-new = { version = \"0.5\", optional = true }\n\n[features]\nextras = [\"dep:derive-new\"]\n",
            "pub fn lines(text: &str) -> usize { textwrap::wrap(text, 10).len() }\n");

        //Act
        Func<Task> act = () => frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        var thrown = await act.Should().ThrowAsync<FrontendBuildException>();
        thrown.Which.Message.Should().Contain("derive-new 0.5.");
        thrown.Which.Message.Should().Contain("asks for syn ^1");
        Directory.EnumerateDirectories(folder.Combine("frontend/platform/vendor"), "syn-1.*").Should().BeEmpty("a second copy of a provided crate is never put into the vendor folder");
        Directory.EnumerateDirectories(folder.Combine("frontend/platform/vendor"), "derive-new-*").Should().BeEmpty();
    }

    [Fact]
    public async Task a_crate_the_frontend_adds_only_behind_a_feature_is_fetched_and_builds_offline_with_and_without_the_feature()
    {
        SkipUnlessEnabled();

        //Arrange
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, "textwrap = { version = \"0.16\", optional = true }\n\n[features]\nextras = [\"dep:textwrap\"]\n",
            "#[cfg(feature = \"extras\")]\npub fn lines(text: &str) -> usize { textwrap::wrap(text, 10).len() }\n");

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var plain = await CargoCheckMustSucceed(options.FrontendDirectory);
        var withFeature = await VendoredCrates.CargoAsync(options.FrontendDirectory, TestContext.Current.CancellationToken, "check", "--offline", "--features", "extras");
        var again = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        result.AddedCrates.Should().Contain(c => c.StartsWith("textwrap 0.16.", StringComparison.Ordinal));
        Warnings(plain).Should().BeEmpty();
        withFeature.Succeeded.Should().BeTrue("the crate behind the feature is in the vendor folder, but cargo said: " + withFeature.Output);
        again.AddedCrates.Should().Equal(result.AddedCrates, "the offline look also counts the crates behind the frontend's features, so they are kept");
    }

    [Fact]
    public async Task a_frontend_reached_through_a_symbolic_link_keeps_the_crates_it_adds_from_one_materialize_to_the_next()
    {
        SkipUnlessEnabled();
        using var folder = TempFolder.ThroughSymbolicLink();
        Assert.SkipWhen(folder == null, "this system does not let the test make a symbolic link.");

        //Arrange
        var (options, frontend) = Create(folder, "textwrap = \"0.16\"\n", "pub fn lines(text: &str) -> usize { textwrap::wrap(text, 10).len() }\n");

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var again = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var output = await CargoCheckMustSucceed(options.FrontendDirectory);

        //Assert
        result.AddedCrates.Should().Contain(c => c.StartsWith("textwrap 0.16.", StringComparison.Ordinal));
        again.AddedCrates.Should().Equal(result.AddedCrates);
        again.VendorChanged.Should().BeFalse("the crates the frontend adds are recognised in the vendor folder however the folder is reached");
        Warnings(output).Should().BeEmpty();
    }

    [Fact]
    public async Task a_second_copy_of_a_provided_crate_that_only_other_platforms_reach_is_vendored_and_does_not_block()
    {
        SkipUnlessEnabled();

        //Arrange: anstyle-query 1.1.4 needs windows-sys 0.60 under cfg(windows); the platform provides other versions.
        using var folder = new TempFolder();
        var output = new StringWriter();
        var (options, _) = Create(folder, "anstyle-query = \"=1.1.4\"\n", "pub fn colour() -> bool { anstyle_query::clicolor().unwrap_or(false) }\n");
        options.Output = output;
        var frontend = new PlatformFrontend(options, AppContext.BaseDirectory) { CrateBundlesOverride = Array.Empty<CrateBundle>() };

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var check = await CargoCheckMustSucceed(options.FrontendDirectory);
        var browser = await VendoredCrates.CargoAsync(options.FrontendDirectory, TestContext.Current.CancellationToken, "check", "--offline", "--target", "wasm32-unknown-unknown");
        var again = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        AddedCrates.Provided(options.VendorDirectory)["windows-sys"].Should().NotContain("0.60.2", "the case needs a version the platform does not provide");
        browser.Succeeded.Should().BeTrue("the frontend should check for the browser offline, but cargo said: " + browser.Output);
        Directory.EnumerateDirectories(folder.Combine("frontend/target"), "windows-sys-*", SearchOption.AllDirectories).Should().BeEmpty("no windows-sys is ever compiled for this frontend (nor for a build script on this machine)");
        result.AddedCrates.Should().Contain("anstyle-query 1.1.4").And.Contain("windows-sys 0.60.2");
        output.ToString().Should().Contain("windows-sys 0.60.2").And.Contain("also come with the frontend's crates").And.Contain("never compiled into the frontend");
        Warnings(check).Should().BeEmpty();
        again.AddedCrates.Should().Equal(result.AddedCrates);
        again.VendorChanged.Should().BeFalse();
    }

    [Fact]
    public async Task a_second_copy_a_build_dependency_brings_onto_the_build_machine_is_refused_but_one_only_windows_needs_is_not()
    {
        SkipUnlessEnabled();

        //Arrange: derive-new 0.5 (a proc macro on syn 1) as a BUILD dependency, and as a Windows-only dependency.
        using var buildFolder = new TempFolder();
        var (_, build) = Create(buildFolder, "\n[build-dependencies]\nderive-new = \"0.5\"\n", string.Empty);
        using var windowsFolder = new TempFolder();
        var (windowsOptions, windows) = Create(windowsFolder, "\n[target.'cfg(windows)'.dependencies]\nderive-new = \"0.5\"\n", string.Empty);

        //Act
        Func<Task> act = () => build.MaterializeAsync(TestContext.Current.CancellationToken);
        var result = await windows.MaterializeAsync(TestContext.Current.CancellationToken);
        var check = await CargoCheckMustSucceed(windowsOptions.FrontendDirectory);

        //Assert
        var thrown = await act.Should().ThrowAsync<FrontendBuildException>();
        thrown.Which.Message.Should().Contain("asks for syn ^1").And.Contain("on this machine for a build script or a proc macro");
        result.AddedCrates.Should().Contain(c => c.StartsWith("syn 1.", StringComparison.Ordinal), "a crate only Windows reaches is vendored, so that the offline build resolves");
        Warnings(check).Should().BeEmpty();
    }

    [Fact]
    public async Task resolving_against_crates_io_never_writes_the_frontends_lock_file()
    {
        SkipUnlessEnabled();

        //Arrange: materialized; then, as during a serve, the developer adds a crate.
        using var folder = new TempFolder();
        var (options, frontend) = Create(folder, string.Empty, string.Empty);
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var lockFile = folder.Combine("frontend/Cargo.lock");
        var lockBefore = File.ReadAllBytes(lockFile);
        var writes = 0;
        using var watcher = new FileSystemWatcher(options.FrontendDirectory, "Cargo.lock") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        watcher.Changed += (_, _) => Interlocked.Increment(ref writes);
        watcher.Created += (_, _) => Interlocked.Increment(ref writes);
        watcher.Renamed += (_, _) => Interlocked.Increment(ref writes);
        watcher.EnableRaisingEvents = true;
        folder.Write("frontend/Cargo.toml", File.ReadAllText(folder.Combine("frontend/Cargo.toml")) + "textwrap = \"0.16\"\n");
        var plan = ApplicationPlan.Create(options)[0];

        //Act
        var said = await frontend.RefreshAddedCratesWhileServingAsync(plan, TestContext.Current.CancellationToken);
        await Task.Delay(500, TestContext.Current.CancellationToken);

        //Assert
        said.Should().StartWith("the vendor folder was brought in step");
        writes.Should().Be(0, "a dx build running meanwhile reads and writes the lock file; the crates are worked out in a temporary copy");
        File.ReadAllBytes(lockFile).Should().Equal(lockBefore);
    }

    /// <summary>cargo's and rustc's warning lines (a crate may be NAMED "warnings").</summary>
    private static IReadOnlyList<string> Warnings(string output)
        => output.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("warning:", StringComparison.Ordinal) || l.StartsWith("warning[", StringComparison.Ordinal)).ToList();

    private static CrateBundle Bundle(string name, string package, string version, params (string Name, string Version, string Dependencies, string Library)[] crates)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var crate in crates)
            {
                var folder = crate.Name + "-" + crate.Version + "/";
                var manifest = $"[package]\nedition = \"2021\"\nname = \"{crate.Name}\"\nversion = \"{crate.Version}\"\n\n[dependencies]\n{crate.Dependencies}";
                Add(zip, folder + "Cargo.toml", manifest);
                Add(zip, folder + "src/lib.rs", crate.Library);
                Add(zip, folder + ".cargo-checksum.json", "{\"files\":{\"Cargo.toml\":\"" + Sha256(manifest) + "\",\"src/lib.rs\":\"" + Sha256(crate.Library) + "\"},\"package\":null}");
            }
        }

        var bytes = memory.ToArray();
        return new CrateBundle(name, package, version, () => new MemoryStream(bytes, writable: false));
    }

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static void Add(ZipArchive zip, string path, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
