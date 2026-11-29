using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using CodeBrix.RustTools.Projects;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

/// <summary>
/// The second copies of provided crates in a resolution and the explanation of a conflict, on
/// made-up resolutions in the form of <c>cargo metadata</c> and <c>Cargo.lock</c>: the
/// developer's crate, the crates in between, the crate in conflict, the version asked for, the
/// versions provided and who provides them; and which second copies a frontend build can
/// compile at all (for the browser, or on the build machine through a build script or a proc
/// macro) - one only other platforms reach is no conflict. Crates are told apart by name and
/// version, never by the folders their files are in.
/// </summary>
public class CrateConflictsTests
{
    private const string Registry = "registry+https://github.com/rust-lang/crates.io-index";

    private static readonly CargoTargetPlatform Browser = new(CargoTargetPlatform.WebAssemblyTriple,
        "panic=\"abort\"\ntarget_arch=\"wasm32\"\ntarget_family=\"wasm\"\ntarget_os=\"unknown\"\ntarget_env=\"\"\ntarget_vendor=\"unknown\"\ntarget_pointer_width=\"32\"\ntarget_feature=\"bulk-memory\"\n");

    private static readonly CargoTargetPlatform LinuxMachine = new("x86_64-unknown-linux-gnu",
        "debug_assertions\npanic=\"unwind\"\ntarget_arch=\"x86_64\"\ntarget_family=\"unix\"\ntarget_os=\"linux\"\ntarget_env=\"gnu\"\ntarget_vendor=\"unknown\"\ntarget_pointer_width=\"64\"\ntarget_feature=\"sse2\"\nunix\n");

    private static readonly CargoTargetPlatform WindowsMachine = new("x86_64-pc-windows-msvc",
        "panic=\"unwind\"\ntarget_arch=\"x86_64\"\ntarget_family=\"windows\"\ntarget_os=\"windows\"\ntarget_env=\"msvc\"\ntarget_vendor=\"pc\"\ntarget_pointer_width=\"64\"\nwindows\n");

    private sealed record Dependency(string Name, string Requirement, string Kind = null, string Target = null);

    private sealed record Package(string Name, string Version, bool FromRegistry, params Dependency[] Dependencies)
    {
        public bool ProcMacro { get; init; }

        public string Id => (FromRegistry ? Registry : "path+file:///work/" + Name) + "#" + Name + "@" + Version;
    }

    private static Dependency D(string name, string requirement, string kind = null, string target = null) => new(name, requirement, kind, target);

    private static CargoMetadata Metadata(Package root, params Package[] others)
    {
        var all = new[] { root }.Concat(others).ToList();
        string IdOf(string name, string requirement)
            => all.Where(p => p.Name == name).OrderBy(p => CargoRequirement.Matches(requirement, p.Version) ? 0 : 1).ThenBy(p => p.FromRegistry ? 1 : 0).First().Id;
        var packages = all.Select(p => new Dictionary<string, object>
        {
            ["name"] = p.Name, ["version"] = p.Version, ["id"] = p.Id, ["license"] = null, ["license_file"] = null, ["description"] = null,
            ["source"] = p.FromRegistry ? Registry : null,
            ["dependencies"] = p.Dependencies.Select(d => new Dictionary<string, object>
            {
                ["name"] = d.Name, ["source"] = Registry, ["req"] = d.Requirement, ["kind"] = d.Kind, ["rename"] = null, ["optional"] = false,
                ["uses_default_features"] = true, ["features"] = Array.Empty<string>(), ["target"] = d.Target, ["registry"] = null,
            }).ToList(),
            ["targets"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["name"] = p.Name.Replace('-', '_'), ["kind"] = new[] { p.ProcMacro ? "proc-macro" : "lib" }, ["crate_types"] = new[] { p.ProcMacro ? "proc-macro" : "lib" },
                    ["src_path"] = "/work/" + p.Name + "/src/lib.rs", ["edition"] = "2021",
                },
            },
            ["features"] = new Dictionary<string, object>(), ["manifest_path"] = "/work/" + p.Name + "/Cargo.toml",
            ["metadata"] = null, ["publish"] = null, ["authors"] = Array.Empty<string>(), ["categories"] = Array.Empty<string>(),
            ["keywords"] = Array.Empty<string>(), ["readme"] = null, ["repository"] = null, ["homepage"] = null, ["documentation"] = null,
            ["edition"] = "2021", ["links"] = null, ["default_run"] = null, ["rust_version"] = null,
        }).ToList();
        var nodes = all.Select(p => new Dictionary<string, object>
        {
            ["id"] = p.Id,
            ["dependencies"] = p.Dependencies.Select(d => IdOf(d.Name, d.Requirement)).Distinct().ToList(),
            ["deps"] = p.Dependencies.GroupBy(d => IdOf(d.Name, d.Requirement)).Select(g => new Dictionary<string, object>
            {
                ["name"] = g.First().Name.Replace('-', '_'), ["pkg"] = g.Key,
                ["dep_kinds"] = g.Select(d => new Dictionary<string, object> { ["kind"] = d.Kind, ["target"] = d.Target }).ToList(),
            }).ToList(),
            ["features"] = Array.Empty<string>(),
        }).ToList();
        var json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["packages"] = packages,
            ["workspace_members"] = new[] { root.Id },
            ["workspace_default_members"] = new[] { root.Id },
            ["resolve"] = new Dictionary<string, object> { ["nodes"] = nodes, ["root"] = root.Id },
            ["target_directory"] = "/work/" + root.Name + "/target",
            ["version"] = 1,
            ["workspace_root"] = "/work/" + root.Name,
            ["metadata"] = null,
        });
        return CargoMetadata.Parse(json);
    }

    /// <summary>The lock file of the same resolution: registry packages with their source, path packages without.</summary>
    private static CargoLockFile LockFile(Package root, params Package[] others)
    {
        var text = new StringBuilder("version = 4\n");
        foreach (var package in new[] { root }.Concat(others))
        {
            text.Append("\n[[package]]\nname = \"").Append(package.Name).Append("\"\nversion = \"").Append(package.Version).Append("\"\n");
            if (package.FromRegistry)
            {
                text.Append("source = \"").Append(Registry).Append("\"\n");
            }
        }

        return CargoLockFile.Parse(text.ToString());
    }

    private static (IReadOnlyList<SecondCopy> Conflicts, IReadOnlyList<SecondCopy> Others, CrateReach Reach, CargoMetadata Metadata) Classify(CargoTargetPlatform machine, IReadOnlyDictionary<string, HashSet<string>> provided, Package root, params Package[] others)
    {
        var metadata = Metadata(root, others);
        var reach = CrateReach.Walk(metadata, Browser, machine);
        var (conflicts, rest) = CrateConflicts.Find(LockFile(root, others), metadata, provided, reach);
        return (conflicts, rest, reach, metadata);
    }

    [Fact]
    public void Explain_names_the_developers_crate_the_crate_between_and_the_versions()
    {
        //Arrange
        var provided = new Dictionary<string, HashSet<string>> { ["syn"] = new HashSet<string> { "2.0.119", "3.0.10" } };
        var (conflicts, _, reach, metadata) = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("fancy", "^1"), D("syn", "^2")),
            new Package("fancy", "1.2.0", true, D("helper", "^0.4")),
            new Package("helper", "0.4.1", true, D("syn", "^1")),
            new Package("syn", "1.0.109", true),
            new Package("syn", "2.0.119", false));

        //Act
        var explanations = CrateConflicts.Explain(metadata, conflicts, provided, new Dictionary<string, string>(), reach.Dependents);

        //Assert
        explanations.Should().ContainSingle().Which.Should().Be(
            "fancy 1.2.0, which the frontend names in its Cargo.toml, depends on helper 0.4.1, which asks for syn ^1, but the platform provides syn 2.0.119 and 3.0.10; cargo would fetch syn 1.0.109 from crates.io as a second copy.");
    }

    [Fact]
    public void Explain_names_the_frontends_own_requirement_and_the_bundle_that_provides_the_crate()
    {
        //Arrange
        var provided = new Dictionary<string, HashSet<string>> { ["lewton"] = new HashSet<string> { "0.10.2" } };
        var providerOf = new Dictionary<string, string> { ["lewton 0.10.2"] = "the crate bundle 'audio' of My.Audio 1.0" };
        var (conflicts, _, reach, metadata) = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("lewton", "=0.10.1")),
            new Package("lewton", "0.10.1", true));

        //Act
        var explanations = CrateConflicts.Explain(metadata, conflicts, provided, providerOf, reach.Dependents);
        var message = CrateConflicts.Message("/work/demo", explanations);

        //Assert
        explanations.Should().ContainSingle().Which.Should().Be(
            "the frontend's own Cargo.toml asks for lewton =0.10.1, but the crate bundle 'audio' of My.Audio 1.0 provides lewton 0.10.2; cargo would take lewton 0.10.1 from crates.io in place of it.");
        message.Should().Contain("/work/demo").And.Contain("What to do:").And.Contain("  - the frontend's own Cargo.toml asks for lewton =0.10.1");
    }

    [Fact]
    public void Find_finds_nothing_when_every_provided_crate_is_used_in_its_provided_version()
    {
        //Arrange
        var provided = new Dictionary<string, HashSet<string>> { ["wasm-bindgen"] = new HashSet<string> { "0.2.130" } };

        //Act: provided as a path package (the online resolution) and as a registry package of the vendor folder (the offline look).
        var online = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("textwrap", "0.16"), D("wasm-bindgen", "0.2")),
            new Package("textwrap", "0.16.4", true, D("wasm-bindgen", "^0.2.37")),
            new Package("wasm-bindgen", "0.2.130", false));
        var offline = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("textwrap", "0.16"), D("wasm-bindgen", "0.2")),
            new Package("textwrap", "0.16.4", true, D("wasm-bindgen", "^0.2.37")),
            new Package("wasm-bindgen", "0.2.130", true));

        //Assert
        online.Conflicts.Should().BeEmpty();
        online.Others.Should().BeEmpty();
        offline.Conflicts.Should().BeEmpty();
        offline.Others.Should().BeEmpty();
    }

    [Fact]
    public void Find_lets_a_second_copy_that_only_a_windows_dependency_of_a_browser_crate_reaches_pass_on_every_build_machine()
    {
        //Arrange: home 0.5.11 asks for windows-sys 0.59 under cfg(windows); the platform provides 0.52 and 0.61.
        var provided = new Dictionary<string, HashSet<string>> { ["windows-sys"] = new HashSet<string> { "0.52.0", "0.61.2" } };
        Package[] Others() => new[]
        {
            new Package("home", "0.5.11", true, D("windows-sys", "^0.59", target: "cfg(windows)")),
            new Package("windows-sys", "0.59.0", true),
        };

        //Act
        var onLinux = Classify(LinuxMachine, provided, new Package("demo", "0.1.0", false, D("home", "=0.5.11")), Others());
        var onWindows = Classify(WindowsMachine, provided, new Package("demo", "0.1.0", false, D("home", "=0.5.11")), Others());

        //Assert
        onLinux.Conflicts.Should().BeEmpty();
        onLinux.Others.Select(o => o.Name + " " + o.Version).Should().Equal("windows-sys 0.59.0");
        onWindows.Conflicts.Should().BeEmpty("home is compiled for the browser, where cfg(windows) never holds - whatever machine builds it");
        onWindows.Others.Should().ContainSingle();
    }

    [Fact]
    public void Find_counts_a_second_copy_a_build_dependency_or_a_proc_macro_brings_onto_the_build_machine()
    {
        //Arrange
        var provided = new Dictionary<string, HashSet<string>> { ["syn"] = new HashSet<string> { "2.0.119" }, ["windows-sys"] = new HashSet<string> { "0.61.2" } };

        //Act
        var buildScript = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("helper", "^1", kind: "build")),
            new Package("helper", "1.0.0", true, D("syn", "^1")),
            new Package("syn", "1.0.109", true));
        var procMacro = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("derive-new", "^0.5")),
            new Package("derive-new", "0.5.9", true, D("syn", "^1")) { ProcMacro = true },
            new Package("syn", "1.0.109", true));
        var windowsOnlyInProcMacroOnLinux = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("maker", "^1")),
            new Package("maker", "1.0.0", true, D("windows-sys", "^0.59", target: "cfg(windows)")) { ProcMacro = true },
            new Package("windows-sys", "0.59.0", true));
        var windowsOnlyInProcMacroOnWindows = Classify(WindowsMachine, provided,
            new Package("demo", "0.1.0", false, D("maker", "^1")),
            new Package("maker", "1.0.0", true, D("windows-sys", "^0.59", target: "cfg(windows)")) { ProcMacro = true },
            new Package("windows-sys", "0.59.0", true));

        //Assert
        buildScript.Conflicts.Select(c => c.Name + " " + c.Version).Should().Equal("syn 1.0.109");
        procMacro.Conflicts.Select(c => c.Name + " " + c.Version).Should().Equal("syn 1.0.109");
        windowsOnlyInProcMacroOnLinux.Conflicts.Should().BeEmpty();
        windowsOnlyInProcMacroOnLinux.Others.Should().ContainSingle();
        windowsOnlyInProcMacroOnWindows.Conflicts.Select(c => c.Name).Should().Equal(new[] { "windows-sys" }, "a proc macro runs on the build machine, so on Windows its cfg(windows) dependency is compiled");
    }

    [Fact]
    public void Find_matches_a_build_dependencys_condition_against_the_build_machine()
    {
        //Arrange: cargo matches a platform-specific BUILD dependency against the build machine.
        var provided = new Dictionary<string, HashSet<string>> { ["syn"] = new HashSet<string> { "2.0.119" } };
        Package[] Others() => new[] { new Package("helper", "1.0.0", true, D("syn", "^1")), new Package("syn", "1.0.109", true) };

        //Act
        var unixBuildDependencyOnLinux = Classify(LinuxMachine, provided, new Package("demo", "0.1.0", false, D("helper", "^1", kind: "build", target: "cfg(unix)")), Others());
        var unixBuildDependencyOnWindows = Classify(WindowsMachine, provided, new Package("demo", "0.1.0", false, D("helper", "^1", kind: "build", target: "cfg(unix)")), Others());

        //Assert
        unixBuildDependencyOnLinux.Conflicts.Should().ContainSingle();
        unixBuildDependencyOnWindows.Conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Find_counts_a_dependency_behind_a_condition_it_cannot_judge()
    {
        //Arrange: dx passes --cfg getrandom_backend="wasm_js" for the browser; such a name is unknown here.
        var provided = new Dictionary<string, HashSet<string>> { ["js-sys"] = new HashSet<string> { "0.3.84" } };

        //Act
        var result = Classify(LinuxMachine, provided,
            new Package("demo", "0.1.0", false, D("random", "^1")),
            new Package("random", "1.0.0", true, D("js-sys", "^0.3.70", target: "cfg(getrandom_backend = \"wasm_js\")")),
            new Package("js-sys", "0.3.70", true));

        //Assert
        result.Conflicts.Select(c => c.Name + " " + c.Version).Should().Equal("js-sys 0.3.70");
    }

    [Fact]
    public void Find_counts_a_second_copy_the_metadata_does_not_list_as_a_conflict()
    {
        //Arrange: a package of the lock file the metadata lacks is judged the strict way.
        var provided = new Dictionary<string, HashSet<string>> { ["syn"] = new HashSet<string> { "2.0.119" } };
        var root = new Package("demo", "0.1.0", false);
        var metadata = Metadata(root);
        var lockFile = LockFile(root, new Package("syn", "1.0.109", true));

        //Act
        var (conflicts, others) = CrateConflicts.Find(lockFile, metadata, provided, CrateReach.Walk(metadata, Browser, LinuxMachine));
        var explanations = CrateConflicts.Explain(metadata, conflicts, provided, new Dictionary<string, string>(), CrateReach.Walk(metadata, Browser, LinuxMachine).Dependents);

        //Assert
        conflicts.Should().ContainSingle();
        others.Should().BeEmpty();
        explanations.Should().ContainSingle().Which.Should().StartWith("syn 1.0.109 would come from crates.io, but the platform provides syn 2.0.119");
    }

    [Fact]
    public void DescribeOtherPlatformsOnly_says_that_the_copy_is_vendored_and_never_compiled_and_that_another_machine_works_it_out_again()
    {
        //Act
        var text = CrateConflicts.DescribeOtherPlatformsOnly(new[] { new SecondCopy("windows-sys", "0.59.0", null) }, "x86_64-unknown-linux-gnu");

        //Assert
        text.Should().Contain("windows-sys 0.59.0").And.Contain("wasm32-unknown-unknown").And.Contain("x86_64-unknown-linux-gnu")
            .And.Contain("never compiled into the frontend").And.Contain("another kind");
    }
}
