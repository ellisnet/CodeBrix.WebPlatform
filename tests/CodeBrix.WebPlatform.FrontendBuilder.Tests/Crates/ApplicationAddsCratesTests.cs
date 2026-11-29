using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

/// <summary>
/// <see cref="CrateMode.ApplicationAddsCrates"/> and the vendor folder, OFFLINE, with tiny
/// made-up crates the installed cargo really builds: a frontend whose crates are all provided
/// needs nothing fetched; a provided crate whose content changes under the same version is
/// compiled again (cargo would otherwise keep the old one); and so is the platform's patched
/// web-sys when the vendor folder is written afresh. Skipped without cargo. The cases that
/// fetch from crates.io are in ApplicationAddsCratesNetworkTests (opt-in).
/// </summary>
public class ApplicationAddsCratesTests
{
    private static byte[] Archive(string name, string version, string library)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var folder = name + "-" + version + "/";
            var manifest = $"[package]\nedition = \"2021\"\nname = \"{name}\"\nversion = \"{version}\"\n";
            Add(zip, folder + "Cargo.toml", manifest);
            Add(zip, folder + "src/lib.rs", library);
            Add(zip, folder + ".cargo-checksum.json", "{\"files\":{\"Cargo.toml\":\"" + Sha256(manifest) + "\",\"src/lib.rs\":\"" + Sha256(library) + "\"},\"package\":null}");
        }

        return memory.ToArray();
    }

    private static void WritePlatformArchive(TempFolder folder, byte[] archive)
    {
        var path = PlatformCrates.GetArchivePath(folder.Combine("build-program"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, archive);
    }

    private static async Task<string> CargoMustSucceed(string directory, params string[] arguments)
    {
        var run = await VendoredCrates.CargoAsync(directory, TestContext.Current.CancellationToken, arguments);
        run.Succeeded.Should().BeTrue("`cargo " + string.Join(" ", arguments) + "` should succeed, but said: " + run.Output);
        return run.Output;
    }

    private static (PlatformFrontendOptions Options, PlatformFrontend Frontend) Create(TempFolder folder, CrateMode mode)
    {
        folder.Write("frontend/Cargo.toml", "[package]\nname = \"adds-crates-offline\"\nversion = \"0.1.0\"\nedition = \"2021\"\n\n[dependencies]\nkeep = \"2\"\n");
        folder.Write("frontend/src/main.rs", "fn main() { println!(\"keep says {}\", keep::said()); }\n");
        var options = new PlatformFrontendOptions { FrontendDirectory = folder.Combine("frontend"), BackendAssemblyPath = Frontends.SampleBackendAssembly, CrateMode = mode };
        return (options, new PlatformFrontend(options, folder.Combine("build-program")) { CrateBundlesOverride = Array.Empty<CodeBrix.WebPlatform.Core.Crates.CrateBundle>() });
    }

    [Fact]
    public async Task a_frontend_whose_crates_are_all_provided_fetches_nothing_and_builds_offline()
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");

        //Arrange
        using var folder = new TempFolder();
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"first\" }\n"));
        var (options, frontend) = Create(folder, CrateMode.ApplicationAddsCrates);

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var lockBefore = File.ReadAllText(folder.Combine("frontend/Cargo.lock"));
        var output = await CargoMustSucceed(options.FrontendDirectory, "run", "--offline", "--quiet");

        //Assert
        result.AddedCrates.Should().BeEmpty();
        lockBefore.Should().Be(LockFileRules.AddMarker(PlatformCrates.LockFileText), "working out the added crates leaves the lock file as it was");
        File.Exists(Path.Combine(options.VendorDirectory, AddedCrates.RecordFileName)).Should().BeFalse();
        output.Should().Contain("keep says first");
    }

    [Theory]
    [InlineData(CrateMode.PlatformCratesOnly)]
    [InlineData(CrateMode.ApplicationAddsCrates)]
    public async Task a_provided_crate_whose_content_changed_under_the_same_version_is_compiled_again(CrateMode mode)
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");

        //Arrange
        using var folder = new TempFolder();
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"first\" }\n"));
        var (options, frontend) = Create(folder, mode);
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var first = await CargoMustSucceed(options.FrontendDirectory, "run", "--offline", "--quiet");
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"second\" }\n"));

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var second = await CargoMustSucceed(options.FrontendDirectory, "run", "--offline", "--quiet");

        //Assert
        first.Should().Contain("keep says first");
        result.VendorChanged.Should().BeTrue();
        result.RecompiledCrates.Should().Equal("keep");
        second.Should().Contain("keep says second", "cargo compiles the crate again although its name and version did not change");
    }

    [Fact]
    public async Task the_platforms_patched_web_sys_is_compiled_again_when_the_vendor_folder_is_written_afresh()
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");

        //Arrange: a frontend that compiled one web-sys, then lost its vendor folder (or never had
        //one: the earlier CrateMode.ApplicationAddsCrates fetched crates.io's copy).
        using var folder = new TempFolder();
        WritePlatformArchive(folder, Archive("web-sys", "0.3.999", "pub fn said() -> &'static str { \"first\" }\n"));
        folder.Write("frontend/Cargo.toml", "[package]\nname = \"patched-crate\"\nversion = \"0.1.0\"\nedition = \"2021\"\n\n[dependencies]\nweb-sys = \"0.3\"\n");
        folder.Write("frontend/src/main.rs", "fn main() { println!(\"web-sys says {}\", web_sys::said()); }\n");
        var options = new PlatformFrontendOptions { FrontendDirectory = folder.Combine("frontend"), BackendAssemblyPath = Frontends.SampleBackendAssembly, CrateMode = CrateMode.ApplicationAddsCrates };
        var frontend = new PlatformFrontend(options, folder.Combine("build-program")) { CrateBundlesOverride = Array.Empty<CodeBrix.WebPlatform.Core.Crates.CrateBundle>() };
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        File.Delete(folder.Combine("frontend/Cargo.lock")); //the platform's starting lock names the real web-sys
        var first = await CargoMustSucceed(options.FrontendDirectory, "run", "--offline", "--quiet");
        Directory.Delete(options.VendorDirectory, recursive: true);
        WritePlatformArchive(folder, Archive("web-sys", "0.3.999", "pub fn said() -> &'static str { \"second\" }\n"));

        //Act
        var result = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var second = await CargoMustSucceed(options.FrontendDirectory, "run", "--offline", "--quiet");

        //Assert
        first.Should().Contain("web-sys says first");
        result.RecompiledCrates.Should().Equal("web-sys");
        second.Should().Contain("web-sys says second", "there was no earlier vendor folder to compare with, so the patched crate is compiled again anyway");
    }

    /// <summary>A tiny crate in the vendor folder as an earlier materialize would have fetched it, listed in the record for the frontend.</summary>
    private static void PutAddedCrate(PlatformFrontendOptions options, string name, string version, string library)
    {
        var folder = Path.Combine(options.VendorDirectory, name + "-" + version);
        var manifest = $"[package]\nedition = \"2021\"\nname = \"{name}\"\nversion = \"{version}\"\n";
        Directory.CreateDirectory(Path.Combine(folder, "src"));
        File.WriteAllText(Path.Combine(folder, "Cargo.toml"), manifest);
        File.WriteAllText(Path.Combine(folder, "src", "lib.rs"), library);
        File.WriteAllText(Path.Combine(folder, ".cargo-checksum.json"), "{\"files\":{\"Cargo.toml\":\"" + Sha256(manifest) + "\",\"src/lib.rs\":\"" + Sha256(library) + "\"},\"package\":null}");
        var key = AddedCrates.FrontendKey(options.VendorDirectory, options.FrontendDirectory);
        File.AppendAllText(Path.Combine(options.VendorDirectory, AddedCrates.RecordFileName), "# record\n" + key + "\t" + name + "-" + version + "\n");
    }

    [Fact]
    public async Task a_frontend_reached_through_a_symbolic_link_keeps_the_crates_it_added_and_builds_offline()
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");
        using var folder = TempFolder.ThroughSymbolicLink();
        Assert.SkipWhen(folder == null, "this system does not let the test make a symbolic link.");

        //Arrange: materialized once; an earlier run added a crate from crates.io (here: put in by hand).
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"first\" }\n"));
        var (options, frontend) = Create(folder, CrateMode.ApplicationAddsCrates);
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        PutAddedCrate(options, "codebrix-test-extra", "0.1.0", "pub fn more() -> &'static str { \"more\" }\n");
        folder.Write("frontend/Cargo.toml", File.ReadAllText(folder.Combine("frontend/Cargo.toml")) + "codebrix-test-extra = \"0.1\"\n");
        folder.Write("frontend/src/main.rs", "fn main() { println!(\"keep says {} and {}\", keep::said(), codebrix_test_extra::more()); }\n");

        //Act
        var second = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var third = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var output = await CargoMustSucceed(options.FrontendDirectory, "run", "--offline", "--quiet");

        //Assert
        second.AddedCrates.Should().Equal("codebrix-test-extra 0.1.0");
        third.AddedCrates.Should().Equal("codebrix-test-extra 0.1.0");
        third.VendorChanged.Should().BeFalse();
        Directory.Exists(Path.Combine(folder.RealPath, "frontend", "platform", "vendor", "codebrix-test-extra-0.1.0")).Should().BeTrue("a crate the frontend uses is never taken out of the vendor folder");
        output.Should().Contain("keep says first and more");
    }

    [Fact]
    public async Task working_out_the_crates_a_frontend_adds_never_writes_its_lock_file_or_its_cargo_configuration()
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");

        //Arrange: materialized; its Cargo.lock does not yet name the frontend's own package, so
        //cargo would rewrite it in place.
        using var folder = new TempFolder();
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"first\" }\n"));
        var (options, frontend) = Create(folder, CrateMode.ApplicationAddsCrates);
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var lockBefore = File.ReadAllBytes(folder.Combine("frontend/Cargo.lock"));
        var configurationBefore = File.ReadAllBytes(options.CargoConfigurationFile);
        var writes = 0;
        using var watcher = new FileSystemWatcher(options.FrontendDirectory) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        void Count(object sender, FileSystemEventArgs e)
        {
            if (e.Name.EndsWith("Cargo.lock", StringComparison.Ordinal) || e.Name.EndsWith("config.toml", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref writes);
            }
        }

        watcher.Changed += Count;
        watcher.Created += Count;
        watcher.Renamed += (sender, e) => Count(sender, e);
        watcher.EnableRaisingEvents = true;
        var temporary = ResolutionCopy.FolderPrefix + Environment.ProcessId + "-*";
        var before = Directory.GetDirectories(Path.GetTempPath(), temporary).ToHashSet(StringComparer.Ordinal);

        //Act
        var outcome = await AddedCrates.ResolveAsync(new ProcessRunner(null), ApplicationPlan.Create(options)[0], options.VendorDirectory, new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        await Task.Delay(500, TestContext.Current.CancellationToken);

        //Assert
        outcome.Folders.Should().BeEmpty();
        writes.Should().Be(0, "the crates are worked out in a temporary copy, so a dx build running meanwhile is not disturbed");
        File.ReadAllBytes(folder.Combine("frontend/Cargo.lock")).Should().Equal(lockBefore);
        File.ReadAllBytes(options.CargoConfigurationFile).Should().Equal(configurationBefore);
        //Tests running beside this one may hold copies of their own meanwhile (in use).
        Directory.GetDirectories(Path.GetTempPath(), temporary).Where(d => !before.Contains(d) && !WorkFolders.IsInUse(d)).Should().BeEmpty("the temporary copy is removed");
    }

    [Theory]
    [InlineData("fancy = { git = \"https://example.invalid/fancy.git\" }\n", "a git dependency: fancy from https://example.invalid/fancy.git")]
    [InlineData("fancy = { version = \"1\", registry = \"company\" }\n", "a dependency on another registry: fancy from the registry 'company'")]
    [InlineData("fancy = { version = \"1\", registry-index = \"sparse+https://example.invalid/index/\" }\n", "a dependency on another registry: fancy from the registry at sparse+https://example.invalid/index/")]
    [InlineData("\n[patch.crates-io]\nkeep = { git = \"https://example.invalid/keep.git\" }\n", "a git dependency: keep from https://example.invalid/keep.git ([patch.crates-io]")]
    public async Task a_git_dependency_or_one_on_another_registry_is_refused_explicitly_before_anything_is_fetched(string added, string expected)
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");

        //Arrange
        using var folder = new TempFolder();
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"first\" }\n"));
        var (options, frontend) = Create(folder, CrateMode.ApplicationAddsCrates);
        folder.Write("frontend/Cargo.toml", File.ReadAllText(folder.Combine("frontend/Cargo.toml")) + added);

        //Act
        Func<Task> act = () => frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        var thrown = await act.Should().ThrowAsync<FrontendBuildException>();
        thrown.Which.Message.Should().Contain(expected);
        thrown.Which.Message.Should().Contain("crates.io only").And.Contain("OFFLINE").And.Contain("What to do:").And.Contain("nothing was fetched");
        File.Exists(Path.Combine(options.VendorDirectory, AddedCrates.RecordFileName)).Should().BeFalse();
    }

    [Fact]
    public async Task staging_folders_a_stopped_run_left_beside_the_vendor_folder_are_removed()
    {
        Assert.SkipUnless(VendoredCrates.CargoIsInstalled, "cargo is not installed on this machine.");

        //Arrange
        using var folder = new TempFolder();
        WritePlatformArchive(folder, Archive("keep", "2.0.0", "pub fn said() -> &'static str { \"first\" }\n"));
        var (options, frontend) = Create(folder, CrateMode.ApplicationAddsCrates);
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var platform = Path.GetDirectoryName(options.VendorDirectory);
        var ofEndedProcess = Directory.CreateDirectory(Path.Combine(platform, AddedCrates.StagingPrefix + int.MaxValue + "-" + Guid.NewGuid().ToString("N"))).FullName;
        var ofThisProcess = Directory.CreateDirectory(Path.Combine(platform, AddedCrates.StagingPrefix + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N"))).FullName;
        var earlierFormOld = Directory.CreateDirectory(Path.Combine(platform, AddedCrates.StagingPrefix + Guid.NewGuid().ToString("N"))).FullName;
        Directory.SetLastWriteTimeUtc(earlierFormOld, DateTime.UtcNow.AddHours(-2));
        var earlierFormNew = Directory.CreateDirectory(Path.Combine(platform, AddedCrates.StagingPrefix + Guid.NewGuid().ToString("N"))).FullName;

        //Act
        await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        Directory.Exists(ofEndedProcess).Should().BeFalse();
        Directory.Exists(ofThisProcess).Should().BeFalse("this process uses no such folder any more");
        Directory.Exists(earlierFormOld).Should().BeFalse();
        Directory.Exists(earlierFormNew).Should().BeTrue("a folder of the earlier form is only removed once it is an hour old");
    }

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static void Add(ZipArchive zip, string path, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
