using System;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.LibraryChecker.Checks;
using CodeBrix.WebPlatform.LibraryChecker.Tests.Helpers;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.WebSys;

/// <summary>
/// The web-sys patch: the checksum file it writes, the change notice it puts at the top of every
/// file it modifies, the independent "only removed lines and the notice" proof, and what the rule
/// decides for the platform's own web-sys archive.
/// </summary>
public class WebSysPatchTests
{
    private static readonly string Notice = WebSysPatch.ChangeNotice("0.3.107");

    private static RepositoryLayout Layout()
    {
        var layout = RepositoryLayout.Find(AppContext.BaseDirectory);
        layout.Should().NotBeNull("the test project sits under the repository's tests folder");
        return layout;
    }

    [Fact]
    public void ChecksumJson_writes_what_cargo_vendor_writes()
    {
        //Arrange
        var crate = Directory.EnumerateDirectories(Layout().PlatformVendor, "memchr-*").OrderBy(d => d, StringComparer.Ordinal).Last();
        var written = File.ReadAllText(Path.Combine(crate, ".cargo-checksum.json"));
        var package = System.Text.Json.JsonDocument.Parse(written).RootElement.GetProperty("package").GetString();

        //Act
        var json = WebSysPatch.ChecksumJson(crate, package);

        //Assert
        json.Should().Be(written);
    }

    [Fact]
    public void OnlyUnstableLinesRemoved_accepts_removed_lines_with_the_notice_and_refuses_anything_else()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("a/src/lib.rs", "extern \"C\" {\n    #[cfg(web_sys_unstable_apis)]\n    pub fn one();\n    #[cfg(not(web_sys_unstable_apis))]\n    pub fn two();\n}\n");
        folder.Write("b/src/lib.rs", Notice + "extern \"C\" {\n    pub fn one();\n    #[cfg(not(web_sys_unstable_apis))]\n    pub fn two();\n}\n");
        folder.Write("b/.cargo-checksum.json", "{}");
        folder.Write("c/src/lib.rs", Notice + "extern \"C\" {\n    pub fn one();\n    pub fn two();\n}\n");

        //Act
        var good = WebSysPatch.OnlyUnstableLinesRemoved(Path.Combine(folder.Path, "a"), Path.Combine(folder.Path, "b"), Notice, out var removed, out var noticed);
        var bad = WebSysPatch.OnlyUnstableLinesRemoved(Path.Combine(folder.Path, "a"), Path.Combine(folder.Path, "c"), Notice, out _, out _);

        //Assert
        good.Should().BeEmpty();
        removed.Should().Be(1);
        noticed.Should().Be(1);
        bad.Should().ContainSingle().Which.Should().Contain("src/lib.rs:4");
    }

    [Fact]
    public void OnlyUnstableLinesRemoved_reports_extra_lines_in_a_file_after_a_problem_in_another_file()
    {
        //Arrange: one.rs differs by more than a removed line; two.rs has a line the archive lacks.
        using var folder = new TempFolder();
        folder.Write("a/src/one.rs", "pub fn one();\n");
        folder.Write("a/src/two.rs", "pub fn two();");
        folder.Write("b/src/one.rs", Notice + "pub fn changed();\n");
        folder.Write("b/src/two.rs", Notice + "pub fn two();\npub fn added();");

        //Act
        var problems = WebSysPatch.OnlyUnstableLinesRemoved(Path.Combine(folder.Path, "a"), Path.Combine(folder.Path, "b"), Notice, out _, out _);

        //Assert
        problems.Should().HaveCount(2);
        problems.Should().Contain(p => p.StartsWith("src/two.rs has lines the crates.io archive does not have", StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyUnstableLinesRemoved_requires_the_notice_in_every_modified_file_and_refuses_it_anywhere_else()
    {
        //Arrange: no-notice.rs lost a line but has no notice; idle.rs has the notice but lost no
        //line; moved.rs has the notice below its first line; noted.rs is unmodified but its
        //crates.io text already holds the notice; README.md is a changed file that is not Rust.
        using var folder = new TempFolder();
        const string gated = "#![allow(unused_imports)]\n#[cfg(web_sys_unstable_apis)]\npub fn one();\n";
        const string released = "#![allow(unused_imports)]\npub fn one();\n";
        foreach (var name in new[] { "no-notice", "idle", "moved" })
        {
            folder.Write($"a/src/{name}.rs", gated);
        }

        folder.Write("a/src/noted.rs", Notice + "pub fn two();\n");
        folder.Write("a/README.md", "web-sys\n");
        folder.Write("b/src/no-notice.rs", released);
        folder.Write("b/src/idle.rs", Notice + gated);
        folder.Write("b/src/moved.rs", "#![allow(unused_imports)]\n" + Notice + "pub fn one();\n");
        folder.Write("b/src/noted.rs", Notice + "pub fn two();\n");
        folder.Write("b/README.md", "web-sys, changed\n");

        //Act
        var problems = WebSysPatch.OnlyUnstableLinesRemoved(Path.Combine(folder.Path, "a"), Path.Combine(folder.Path, "b"), Notice, out var removed, out var noticed);

        //Assert
        problems.Should().HaveCount(5);
        problems.Should().Contain(p => p.StartsWith("src/no-notice.rs differs from the crates.io archive but does not begin with the change notice", StringComparison.Ordinal));
        problems.Should().Contain(p => p.StartsWith("src/idle.rs carries the change notice but lost no", StringComparison.Ordinal));
        problems.Should().Contain(p => p.StartsWith("src/moved.rs differs from the crates.io archive but does not begin with the change notice", StringComparison.Ordinal));
        problems.Should().Contain(p => p.StartsWith("src/noted.rs is unmodified but holds the change notice's text", StringComparison.Ordinal));
        problems.Should().Contain(p => p.StartsWith("README.md differs from the crates.io archive, but the patch changes Rust source only", StringComparison.Ordinal));
        removed.Should().Be(0);
        noticed.Should().Be(0);
    }

    [Fact]
    public void ChangeNotice_is_plain_line_comments_that_name_the_change_and_where_it_is_recorded()
    {
        //Arrange
        var lines = Notice.Split('\n');

        //Act
        var body = string.Join(" ", lines);

        //Assert
        Notice.Should().EndWith("\n");
        lines[^1].Should().BeEmpty();
        lines[..^1].Should().OnlyContain(l => l.StartsWith("// ", StringComparison.Ordinal) && l.Length <= 100);
        lines.Should().NotContain(l => l.StartsWith("///", StringComparison.Ordinal) || l.StartsWith("//!", StringComparison.Ordinal));
        body.Should().Contain("web-sys 0.3.107").And.Contain("CodeBrix.WebPlatform project").And.Contain("`#[cfg(web_sys_unstable_apis)]` were removed")
            .And.Contain("RELEASE-RECORD.txt").And.Contain("section 4(b)");
    }

    [Theory]
    [InlineData("#![allow(unused_imports)]\nuse super::*;\n", "", "#![allow(unused_imports)]\nuse super::*;\n")]
    [InlineData("//! Inner docs.\n#![doc = \"x\"]\npub fn one() {}\n", "", "//! Inner docs.\n#![doc = \"x\"]\npub fn one() {}\n")]
    [InlineData("\uFEFF#![allow(unused_imports)]\n", "\uFEFF", "#![allow(unused_imports)]\n")]
    [InlineData("#!/usr/bin/env run-cargo-script\nfn main() {}\n", "#!/usr/bin/env run-cargo-script\n", "fn main() {}\n")]
    [InlineData("#! [allow(unused_imports)]\nuse super::*;\n", "", "#! [allow(unused_imports)]\nuse super::*;\n")]
    public void InsertNotice_puts_the_notice_first_but_after_a_byte_order_mark_or_a_shebang_line(string text, string before, string after)
    {
        //Arrange
        var expected = before + Notice + after;

        //Act
        var noticed = WebSysPatch.InsertNotice(text, Notice);
        var found = WebSysPatch.TryRemoveNotice(noticed, Notice, out var without);

        //Assert
        noticed.Should().Be(expected);
        found.Should().BeTrue();
        without.Should().Be(text);
        WebSysPatch.TryRemoveNotice(text, Notice, out var unchanged).Should().BeFalse();
        unchanged.Should().Be(text);
    }

    [Fact]
    public void InsertNotice_follows_the_files_line_ends()
    {
        //Arrange
        const string text = "#![allow(unused_imports)]\r\nuse super::*;\r\n";

        //Act
        var noticed = WebSysPatch.InsertNotice(text, Notice);

        //Assert
        noticed.Should().Be(Notice.Replace("\n", "\r\n", StringComparison.Ordinal) + text);
        WebSysPatch.TryRemoveNotice(noticed, Notice, out var without).Should().BeTrue();
        without.Should().Be(text);
    }

    [Fact]
    public void LicenceConditions_require_the_apache_text_in_the_crate_and_refuse_an_archive_with_a_notice_file()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("pristine/LICENSE-APACHE", "Apache License\n");
        folder.Write("pristine/NOTICE", "Attribution.\n");
        folder.Write("good/LICENSE-APACHE", "Apache License\n");
        folder.Write("bad/LICENSE-MIT", "MIT\n");
        folder.Write("clean/LICENSE-APACHE", "Apache License\n");
        var layout = Layout();

        //Act
        var withNotice = WebSysPatchCheck.LicenceConditions(Path.Combine(folder.Path, "pristine"), Path.Combine(folder.Path, "good"), layout).ToList();
        var withoutLicence = WebSysPatchCheck.LicenceConditions(Path.Combine(folder.Path, "clean"), Path.Combine(folder.Path, "bad"), layout).ToList();
        var fine = WebSysPatchCheck.LicenceConditions(Path.Combine(folder.Path, "clean"), Path.Combine(folder.Path, "good"), layout).ToList();

        //Assert
        withNotice.Should().ContainSingle().Which.Should().Contain("ships NOTICE").And.Contain("4(d)");
        withoutLicence.Should().ContainSingle().Which.Should().Contain("has no LICENSE-APACHE").And.Contain("4(a)");
        fine.Should().BeEmpty();
    }

    [Theory]
    [InlineData("    pub fn client_x(this: &MouseEvent) -> f64;\n", "client_x")]
    [InlineData("    pub fn client_x_as_float(this: &MouseEvent) -> f64;\n", "client_x_as_float")]
    public void ReplacingFormsKept_refuses_a_removed_line_of_a_twin_by_rust_name_or_javascript_name(string unstableDeclaration, string name)
    {
        //Arrange: the stable form and its twin (same Rust name, or another name binding clientX),
        //the twin's attribute over several lines as web-sys writes long ones; a plain new member too.
        using var folder = new TempFolder();
        var pristine = "extern \"C\" {\n"
            + "    #[cfg(not(web_sys_unstable_apis))]\n    #[wasm_bindgen(method, getter, js_class = \"MouseEvent\", js_name = \"clientX\")]\n    pub fn client_x(this: &MouseEvent) -> i32;\n"
            + "    #[cfg(web_sys_unstable_apis)]\n    #[wasm_bindgen(\n        method,\n        getter,\n        js_class = \"MouseEvent\",\n        js_name = \"clientX\"\n    )]\n    #[doc = \"[MDN](x)\"]\n" + unstableDeclaration
            + "    #[cfg(web_sys_unstable_apis)]\n    #[wasm_bindgen(method, getter, js_class = \"MouseEvent\", js_name = \"region\")]\n    pub fn region(this: &MouseEvent) -> u32;\n"
            + "}\n";
        folder.Write("a/src/features/gen_MouseEvent.rs", pristine);
        var lines = pristine.Split('\n').ToList();
        folder.Write("kept/src/features/gen_MouseEvent.rs", Notice + string.Join("\n", lines.Where((_, i) => i != 13)));
        folder.Write("released/src/features/gen_MouseEvent.rs", Notice + string.Join("\n", lines.Where((_, i) => i != 4 && i != 13)));

        //Act
        var good = WebSysPatch.ReplacingFormsKept(Path.Combine(folder.Path, "a"), Path.Combine(folder.Path, "kept"), Notice, out var checkedLines);
        var bad = WebSysPatch.ReplacingFormsKept(Path.Combine(folder.Path, "a"), Path.Combine(folder.Path, "released"), Notice, out _);

        //Assert
        lines[4].Trim().Should().Be(RustItem.UnstableLine);
        lines[13].Trim().Should().Be(RustItem.UnstableLine);
        good.Should().BeEmpty("only the plain new member's line was removed");
        checkedLines.Should().Be(1);
        bad.Should().ContainSingle().Which.Should().Contain("src/features/gen_MouseEvent.rs:5").And.Contain(name).And.Contain("MouseEvent.clientX");
    }

    [Fact]
    public void the_platforms_web_sys_keeps_every_twin_of_a_replaced_form_by_a_check_that_does_not_use_the_rule()
    {
        //Arrange
        var layout = Layout();
        var (archive, problem) = WebSysPatchCheck.FindArchive(layout);
        archive.Should().NotBeNull(problem);
        using var folder = new TempFolder();
        var pristine = PatchCheck.ExtractCrate(archive, Path.Combine(folder.Path, "pristine"));
        var vendored = Directory.EnumerateDirectories(layout.PlatformVendor, WebSysPatch.CrateName + "-*").Single(d => char.IsDigit(Path.GetFileName(d)[WebSysPatch.CrateName.Length + 1]));

        //Act
        var problems = WebSysPatch.ReplacingFormsKept(pristine, vendored, Notice, out var checkedLines);

        //Assert
        problems.Should().BeEmpty();
        checkedLines.Should().BeGreaterThan(0);
    }

    [Fact]
    public void the_platforms_web_sys_carries_the_notice_in_exactly_the_files_that_lost_a_line()
    {
        //Arrange
        var layout = Layout();
        var (archive, problem) = WebSysPatchCheck.FindArchive(layout);
        archive.Should().NotBeNull(problem);
        using var folder = new TempFolder();
        var pristine = PatchCheck.ExtractCrate(archive, Path.Combine(folder.Path, "pristine"));
        var vendored = Directory.EnumerateDirectories(layout.PlatformVendor, WebSysPatch.CrateName + "-*").Single(d => char.IsDigit(Path.GetFileName(d)[WebSysPatch.CrateName.Length + 1]));
        var notice = WebSysPatch.ChangeNotice(Path.GetFileName(vendored).Substring(WebSysPatch.CrateName.Length + 1));
        var startingWithIt = Directory.EnumerateFiles(vendored, "*.rs", SearchOption.AllDirectories).Count(f => File.ReadAllText(f).StartsWith(notice, StringComparison.Ordinal));

        //Act
        var problems = WebSysPatch.OnlyUnstableLinesRemoved(pristine, vendored, notice, out var removed, out var noticed);

        //Assert
        problems.Should().BeEmpty();
        removed.Should().BeGreaterThan(0);
        noticed.Should().BeGreaterThan(0).And.Be(startingWithIt);
        WebSysPatchCheck.LicenceConditions(pristine, vendored, layout).Should().BeEmpty();
    }

    [Fact]
    public void the_platforms_web_sys_releases_rumble_and_wake_lock_and_keeps_every_replacing_form()
    {
        //Arrange
        var layout = Layout();
        var (archive, problem) = WebSysPatchCheck.FindArchive(layout);
        archive.Should().NotBeNull(problem);
        var (jsSys, wasmBindgen) = WebSysPatchCheck.BindingCrates(layout);
        using var folder = new TempFolder();

        //Act
        var result = WebSysPatch.Build(archive, jsSys, wasmBindgen, folder.Path);

        //Assert
        var released = result.Decisions.Where(d => d.Released).Select(d => d.Description).ToHashSet(StringComparer.Ordinal);
        released.Should().Contain(new[]
        {
            "Gamepad::vibration_actuator", "GamepadHapticActuator::play_effect", "GamepadHapticActuator::reset",
            "Navigator::wake_lock", "WakeLock::request", "WakeLockSentinel::release",
        });
        var kept = result.Decisions.Where(d => !d.Released).ToList();
        kept.Should().OnlyContain(d => d.Rule == "REPLACES");
        kept.Select(d => d.Feature).Distinct().OrderBy(f => f, StringComparer.Ordinal).Should().Equal(
            "CanvasRenderingContext2d", "Element", "Geolocation", "HtmlElement", "MouseEvent", "OffscreenCanvasRenderingContext2d", "Performance");
        File.ReadAllText(Path.Combine(result.Folder, "src", "features", "gen_MouseEvent.rs")).Should().Contain("#[cfg(not(web_sys_unstable_apis))]");
        File.ReadAllText(Path.Combine(result.Folder, "src", "features", "gen_Gamepad.rs")).Should().StartWith(result.Notice + "#![allow(unused_imports)]\n");
        File.ReadAllText(Path.Combine(result.Folder, "src", "features", "gen_AbortController.rs")).Should().NotContain("NOTICE OF CHANGE");
        result.ModifiedFileCount.Should().Be(result.Decisions.Where(d => d.Released).Select(d => d.File).Distinct(StringComparer.Ordinal).Count());
        result.RecordText.Should().Contain(result.Notice);
        result.FeaturesText.Split('\n').Should().Contain(new[] { "GamepadHapticActuator", "WakeLock", "Gamepad", "Navigator" });
    }
}
