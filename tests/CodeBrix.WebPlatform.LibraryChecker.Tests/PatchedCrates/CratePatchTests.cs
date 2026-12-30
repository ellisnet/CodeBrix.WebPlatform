using System;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.PatchedCrates;

/// <summary>
/// Making a crate from its archive and numbered patches, with a crate and patches made up here.
/// </summary>
public class CratePatchTests
{
    private static PatchedCrate Load(PatchedCrateFixture repository)
        => PatchedCrate.Load(repository.FullPath(PatchedCrateFixture.Records).TrimEnd('/'), "the records");

    private static CratePatchResult Build(PatchedCrateFixture repository) => CratePatch.Build(Load(repository), repository.FullPath("out"));

    private static string Message(Action act) => act.Should().Throw<InvalidDataException>().Which.Message;

    [Fact]
    public void Build_without_patches_gives_the_archive_as_cargo_vendor_writes_it()
    {
        //Arrange
        using var repository = new PatchedCrateFixture();

        //Act
        var result = Build(repository);

        //Assert
        Path.GetFileName(result.Folder).Should().Be("gizmo-1.2.3");
        Directory.EnumerateFiles(result.Folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(result.Folder, f).Replace('\\', '/'))
            .OrderBy(f => f, StringComparer.Ordinal).Should().Equal(".cargo-checksum.json", "Cargo.toml", "README.md", "src/lib.rs");
        repository.Read("out/gizmo-1.2.3/src/lib.rs").Should().Be(PatchedCrateFixture.DefaultFiles()["src/lib.rs"]);
        result.ModifiedFiles.Should().BeEmpty();
        result.LicenceAdded.Should().BeFalse();
    }

    [Fact]
    public void Build_applies_the_patches_in_order_and_adds_the_notices_the_licence_text_and_the_checksums()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch, PatchedCrateFixture.SecondPatch);
        var crate = Load(repository);

        //Act
        var result = CratePatch.Build(crate, repository.FullPath("out"));

        //Assert
        var lib = repository.Read("out/gizmo-1.2.3/src/lib.rs");
        var more = repository.Read("out/gizmo-1.2.3/src/more.rs");
        lib.Should().Be(CratePatch.ChangeNotice(crate, "src/lib.rs", added: false) + "#![no_std]\n// CodeBrix change: another name.\npub fn new() {}\npub fn kept() {}\n");
        lib.Should().StartWith("// ====").And.Contain("this file is MODIFIED from the\n// crates.io release of gizmo 1.2.3 by the CodeBrix.WebPlatform project");
        more.Should().Contain("this file is ADDED to the").And.EndWith("pub fn more() {}\n");
        repository.Read("out/gizmo-1.2.3/README.md").Should().Be("# gizmo\n");
        repository.Read("out/gizmo-1.2.3/LICENSE-APACHE").Should().Be(PatchedCrateFixture.ApacheText);
        repository.Read("out/gizmo-1.2.3/.cargo-checksum.json").Should().Contain($"\"package\":\"{crate.PackageChecksum}\"").And.Contain("\"src/more.rs\":").And.Contain("\"LICENSE-APACHE\":");
        result.ModifiedFiles.Should().Equal("src/lib.rs");
        result.AddedFiles.Should().Equal("src/more.rs");
        result.LicenceAdded.Should().BeTrue();
    }

    [Fact]
    public void Build_keeps_the_licence_text_of_an_archive_that_has_one()
    {
        //Arrange
        var files = PatchedCrateFixture.DefaultFiles();
        files["LICENSE-APACHE"] = PatchedCrateFixture.ApacheText + "upstream's own\n";
        using var repository = new PatchedCrateFixture(files).WithPatches(PatchedCrateFixture.Patch);

        //Act
        var result = Build(repository);

        //Assert
        result.LicenceAdded.Should().BeFalse();
        repository.Read("out/gizmo-1.2.3/LICENSE-APACHE").Should().EndWith("upstream's own\n");
    }

    [Fact]
    public void Build_writes_the_notice_in_the_comment_form_of_the_file()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(
            "--- a/Cargo.toml\n+++ b/Cargo.toml\n@@ -4 +4,3 @@\n license = \"MIT OR Apache-2.0\"\n+# CodeBrix change: a feature.\n+[features]\n--- a/README.md\n+++ b/README.md\n@@ -1 +1,2 @@\n # gizmo\n+<!-- CodeBrix change: a line. -->\n");

        //Act
        Build(repository);

        //Assert
        repository.Read("out/gizmo-1.2.3/Cargo.toml").Should().StartWith("# ====").And.Contain("\n# NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b))").And.EndWith("[features]\n");
        repository.Read("out/gizmo-1.2.3/README.md").Should().StartWith("<!--\nNOTICE OF CHANGE").And.Contain("\n-->\n# gizmo\n");
    }

    [Theory]
    [InlineData("--- a/src/lib.rs\n+++ b/src/lib.rs\n@@ -1,2 +1,2 @@\n #![no_std]\n-pub fn never_there() {}\n+pub fn new() {}\n", "0001-change.patch does not apply: A hunk of 'src/lib.rs' does not match the file at line 2")]
    [InlineData("--- a/src/none.rs\n+++ b/src/none.rs\n@@ -1 +1 @@\n-a\n+b\n", "0001-change.patch does not apply: The patch changes 'src/none.rs' but the file does not exist")]
    [InlineData("--- a/../x.rs\n+++ b/../x.rs\n@@ -0,0 +1 @@\n+b\n", "'../x.rs' is not a path inside the crate")]
    [InlineData("--- a/.cargo-checksum.json\n+++ b/.cargo-checksum.json\n@@ -0,0 +1 @@\n+{}\n", "'.cargo-checksum.json' is generated and never patched")]
    [InlineData("--- a/src/x.js\n+++ b/src/x.js\n@@ -0,0 +1 @@\n+// CodeBrix change: x\n", "no comment form is known for this kind of file")]
    [InlineData("nothing at all\n", "it changes nothing")]
    public void Build_stops_on_a_patch_it_cannot_take(string patch, string expected)
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(patch);

        //Assert
        Message(() => Build(repository)).Should().Contain(expected);
    }

    [Fact]
    public void Build_stops_when_neither_the_archive_nor_the_records_carry_the_licence_text()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch);
        File.Delete(repository.FullPath(PatchedCrateFixture.Records + "LICENSE-APACHE"));

        //Assert
        Message(() => Build(repository)).Should().Contain("carries no Apache-2.0 text").And.Contain("record folder as LICENSE-APACHE");
    }

    [Theory]
    [InlineData("0002-change.patch", "must start with 0001-")]
    [InlineData("0001_change.patch", "are named NNNN-short-name.patch")]
    [InlineData("0001-Change.patch", "are named NNNN-short-name.patch")]
    public void Load_refuses_a_patch_file_that_is_not_numbered_in_order(string fileName, string expected)
    {
        //Arrange
        using var repository = new PatchedCrateFixture();
        repository.Write(PatchedCrateFixture.Records + fileName, PatchedCrateFixture.Patch);

        //Assert
        Message(() => Load(repository)).Should().Contain(fileName).And.Contain(expected);
    }

    [Fact]
    public void Load_refuses_an_archive_that_is_not_the_recorded_one_and_a_second_archive()
    {
        //Arrange
        using var changed = new PatchedCrateFixture();
        changed.Write(PatchedCrateFixture.Records + "gizmo-1.2.3.crate.sha256", new string('0', 64) + "  gizmo-1.2.3.crate\n");
        using var two = new PatchedCrateFixture();
        two.Write(PatchedCrateFixture.Records + "gizmo-1.2.4.crate", "x");

        //Assert
        Message(() => Load(changed)).Should().Contain("has checksum").And.Contain("records " + new string('0', 64));
        Message(() => Load(two)).Should().Contain("must hold exactly one gizmo-<version>.crate and no other archive");
    }

    [Theory]
    [InlineData("+// CodeBrix change: why.\n+pub fn new() {}\n", true)]
    [InlineData("+/// CodeBrix change: why.\n+pub fn new() {}\n", true)]
    [InlineData("+pub fn new() {} // CodeBrix change: why.\n", true)]
    [InlineData("+pub fn new() {}\n", false)]
    [InlineData("+// A CodeBrix change: not at the comment's start.\n", false)]
    [InlineData("+let text = \"CodeBrix change:\";\n", false)]
    public void UnmarkedPlaces_asks_for_a_comment_that_starts_with_the_marker(string added, bool marked)
    {
        //Arrange
        using var repository = new PatchedCrateFixture();
        repository.Write("crate/src/lib.rs", "x\n");
        var patch = $"--- a/src/lib.rs\n+++ b/src/lib.rs\n@@ -1,2 +1,{1 + added.Count(c => c == '\n')} @@\n #![no_std]\n-pub fn old() {{}}\n{added}";

        //Act
        var places = CratePatch.UnmarkedPlaces(patch, repository.FullPath("crate"));

        //Assert
        places.Should().Equal(marked ? Array.Empty<string>() : new[] { "src/lib.rs:2" });
    }

    [Fact]
    public void UnmarkedPlaces_accepts_the_comment_of_an_earlier_patch_beside_the_place_and_a_removed_file()
    {
        //Arrange
        using var repository = new PatchedCrateFixture();
        repository.Write("crate/src/lib.rs", "x\n");
        const string patch = "--- a/src/lib.rs\n+++ b/src/lib.rs\n@@ -1,2 +1,2 @@\n // CodeBrix change: why.\n-a\n+b\n--- a/src/gone.rs\n+++ b/src/gone.rs\n@@ -1 +0,0 @@\n-a\n";

        //Assert
        CratePatch.UnmarkedPlaces(patch, repository.FullPath("crate")).Should().BeEmpty();
    }

    [Fact]
    public void RemovedLicenceStatements_names_a_statement_taken_out_but_not_one_that_stays()
    {
        //Arrange
        const string removed = "--- a/x.rs\n+++ b/x.rs\n@@ -1,2 +1 @@\n-// Copyright (c) Someone\n x\n";
        const string moved = "--- a/x.rs\n+++ b/x.rs\n@@ -1,2 +1,3 @@\n-// Copyright (c) Someone\n+// CodeBrix change: a line before.\n+// Copyright (c) Someone\n x\n";

        //Assert
        CratePatch.RemovedLicenceStatements(removed).Should().Equal("x.rs: // Copyright (c) Someone");
        CratePatch.RemovedLicenceStatements(moved).Should().BeEmpty();
    }
}
