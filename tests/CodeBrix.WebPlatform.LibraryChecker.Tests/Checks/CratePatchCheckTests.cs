using System;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.LibraryChecker.Checks;
using CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;
using CodeBrix.WebPlatform.LibraryChecker.Tests.PatchedCrates;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.Checks;

/// <summary>
/// The gate over the platform's hand-patched crates, with a crate and patches made up here.
/// </summary>
public class CratePatchCheckTests
{
    private static CheckResult Crate(PatchedCrateFixture repository)
        => CratePatchCheck.Run(repository.Layout).Single(r => r.Name.Contains("gizmo", StringComparison.Ordinal));

    /// <summary>Changes a vendored file as someone who also fixes the checksum file would.</summary>
    private static void ChangeByHand(PatchedCrateFixture repository, string relative, string text)
    {
        repository.Write(PatchedCrateFixture.Vendored + relative, text);
        var folder = repository.FullPath(PatchedCrateFixture.Vendored);
        var package = CrateChecksum(repository);
        File.WriteAllText(Path.Combine(folder, ".cargo-checksum.json"), WebSysPatch.ChecksumJson(folder, package));
    }

    private static string CrateChecksum(PatchedCrateFixture repository)
        => PatchedCrate.LoadAll(repository.Layout).Single().PackageChecksum;

    [Fact]
    public void Run_passes_for_a_crate_that_is_its_archive_and_for_one_with_patches()
    {
        //Arrange
        using var pristine = new PatchedCrateFixture().Made();
        using var patched = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch, PatchedCrateFixture.SecondPatch).Made();

        //Act
        var unmodified = CratePatchCheck.Run(pristine.Layout);
        var modified = CratePatchCheck.Run(patched.Layout);

        //Assert
        unmodified.Where(r => !r.Passed).Select(r => r.ToText()).Should().BeEmpty();
        unmodified[0].Notes.Should().Equal("gizmo 1.2.3: unmodified: no patches");
        modified.Where(r => !r.Passed).Select(r => r.ToText()).Should().BeEmpty();
        modified[0].Notes.Single().Should().Contain("2 patch(es): 0001-change.patch, 0002-change.patch; 1 files changed and 1 added");
        modified[1].Notes.Should().Equal("modified: gizmo, web-sys");
    }

    [Fact]
    public void Run_finds_the_crates_by_their_record_folders_alone()
    {
        //Arrange: a folder with notes only is a library's upgrade notes; web-sys has a rule of its own.
        using var repository = new PatchedCrateFixture().Made();
        repository.Write(PatchedCrateFixture.Rust + "vendoring/notes-only/UPGRADE-README.txt", "notes");
        repository.Write(PatchedCrateFixture.Rust + "vendoring/web-sys/web-sys-0.3.1.crate", "x");
        repository.Write(PatchedCrateFixture.Rust + "vendoring/lost/0001-a.patch", "x");

        //Act
        var results = CratePatchCheck.Run(repository.Layout);

        //Assert
        results.Should().HaveCount(3);
        results.Single(r => r.Name.Contains("lost", StringComparison.Ordinal)).Problems.Single().Should().Contain("vendoring/lost must hold exactly one lost-<version>.crate").And.EndWith("it holds none");
    }

    [Fact]
    public void Run_catches_a_vendored_file_changed_by_hand_also_with_its_checksum()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch).Made();
        ChangeByHand(repository, "src/lib.rs", repository.Read(PatchedCrateFixture.Vendored + "src/lib.rs") + "// by hand\n");
        ChangeByHand(repository, "README.md", "# another\n");
        ChangeByHand(repository, "src/extra.rs", "// by hand\n");

        //Act
        var result = Crate(repository);

        //Assert
        result.Passed.Should().BeFalse();
        result.Problems.Should().Contain(p => p.Contains("vendor/gizmo-1.2.3/src/lib.rs differs from the archive plus patches") && p.EndsWith("run `LibraryChecker patch-crates` (never edit the crate by hand)"));
        result.Problems.Should().Contain(p => p.Contains("vendor/gizmo-1.2.3/src/extra.rs is not in the archive and no patch adds it"));
        result.Problems.Should().Contain(p => p.StartsWith("README.md differs from the crates.io archive but does not begin with the change notice", StringComparison.Ordinal));
        result.Problems.Should().Contain(p => p.Contains(".cargo-checksum.json differs"));
    }

    [Fact]
    public void Run_catches_a_change_notice_in_an_unmodified_file()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().Made();
        ChangeByHand(repository, "README.md", "# gizmo\n");
        var files = PatchedCrateFixture.DefaultFiles();
        files["README.md"] = "modified by the CodeBrix.WebPlatform project\n";
        using var stated = new PatchedCrateFixture(files).Made();

        //Assert
        Crate(repository).Passed.Should().BeTrue("the text is the archive's");
        Crate(stated).Problems.Single().Should().Be("README.md is unmodified but holds a change notice; only a modified file may carry one");
    }

    [Fact]
    public void Run_reports_a_patch_that_does_not_apply()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().Made();
        repository.WithPatches(PatchedCrateFixture.SecondPatch, PatchedCrateFixture.SecondPatch);

        //Act
        var result = Crate(repository);

        //Assert
        result.Problems.Should().ContainSingle().Which.Should().Contain("0002-change.patch does not apply: The patch creates 'src/more.rs' but the file already exists");
    }

    [Fact]
    public void Run_reports_patches_that_were_not_taken_in()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().Made();
        repository.WithPatches(PatchedCrateFixture.Patch);

        //Act
        var results = CratePatchCheck.Run(repository.Layout);

        //Assert
        results[0].Problems.Should().Contain(p => p.Contains("src/lib.rs differs from the archive plus patches"));
        results[1].Problems.Single().Should().Contain("PATCHED-CRATES.txt is not current; run `LibraryChecker patch-crates`");
    }

    [Fact]
    public void Run_catches_a_changed_place_without_its_comment()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch.Replace("CodeBrix change:", "Changed:", StringComparison.Ordinal)).Made();

        //Act
        var result = Crate(repository);

        //Assert
        result.Problems.Should().ContainSingle().Which.Should().Be("0001-change.patch: the place it changes at src/lib.rs:2 has no comment that starts \"CodeBrix change:\"; every changed place carries one");
    }

    [Fact]
    public void Run_asks_for_notes_on_every_patch_and_on_no_other()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch).Made();
        repository.Notes("0001-something-else.patch");
        File.Delete(repository.FullPath(PatchedCrateFixture.Records + "UPGRADE-README.txt"));

        //Act
        var problems = Crate(repository).Problems;

        //Assert
        problems.Should().HaveCount(3);
        problems.Should().Contain(p => p.Contains("UPGRADE-README.txt is missing"));
        problems.Should().Contain(p => p.Contains("PATCH-NOTES.txt does not name 0001-change.patch"));
        problems.Should().Contain(p => p.Contains("PATCH-NOTES.txt names 0001-something-else.patch, which is not there"));
    }

    [Fact]
    public void Run_asks_that_the_lock_file_names_the_archives_version_and_checksum()
    {
        //Arrange
        using var version = new PatchedCrateFixture().Made();
        version.Write(PatchedCrateFixture.Rust + "platform-crates/Cargo.lock", PatchedCrateFixture.Lock("1.3.0", CrateChecksum(version)));
        using var checksum = new PatchedCrateFixture().Made();
        checksum.Write(PatchedCrateFixture.Rust + "platform-crates/Cargo.lock", PatchedCrateFixture.Lock("1.2.3", "abc"));

        //Assert
        Crate(version).Problems.Single().Should().Contain("Cargo.lock names gizmo 1.3.0, but").And.Contain("holds the archive of 1.2.3");
        Crate(checksum).Problems.Single().Should().Contain("records the checksum abc for gizmo 1.2.3");
    }

    [Fact]
    public void Run_holds_a_modified_crate_to_the_conditions_of_its_licence()
    {
        //Arrange
        var files = PatchedCrateFixture.DefaultFiles();
        files["Cargo.toml"] = files["Cargo.toml"].Replace("MIT OR Apache-2.0", "MIT", StringComparison.Ordinal);
        files["NOTICE"] = "Attribution.\n";
        files["src/lib.rs"] = "// Copyright (c) Someone\npub fn a() {}\n";
        const string patch = "--- a/src/lib.rs\n+++ b/src/lib.rs\n@@ -1,2 +1,2 @@\n-// Copyright (c) Someone\n+// CodeBrix change: shorter.\n pub fn a() {}\n";
        using var repository = new PatchedCrateFixture(files).WithPatches(patch).Made();
        using var unpatched = new PatchedCrateFixture(files).Made();

        //Act
        var problems = Crate(repository).Problems;

        //Assert
        problems.Should().HaveCount(3);
        problems.Should().Contain(p => p.Contains("declares \"MIT\", which does not offer Apache-2.0"));
        problems.Should().Contain(p => p.Contains("ships NOTICE: Apache-2.0 section 4(d)"));
        problems.Should().Contain(p => p.Contains("takes out a copyright or licence statement (src/lib.rs: // Copyright (c) Someone)"));
        Crate(unpatched).Passed.Should().BeTrue("the conditions are those of a modified crate");
    }

    [Fact]
    public void CheckList_asks_that_the_root_notices_name_exactly_the_modified_crates()
    {
        //Arrange
        using var unstated = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch).Made();
        unstated.RootNotices("web-sys");
        using var stale = new PatchedCrateFixture().Made();
        stale.RootNotices("web-sys", "gizmo");

        //Assert
        CratePatchCheck.CheckList(unstated.Layout).Problems.Single().Should().Contain("does not say that the platform's gizmo is modified").And.Contain("\"  gizmo:  MODIFIED.\"");
        CratePatchCheck.CheckList(stale.Layout).Problems.Single().Should().Contain("says that the platform's gizmo is modified, but it has no patch");
    }

    [Fact]
    public void CheckList_finds_a_change_of_ours_in_a_crate_without_records()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().Made();
        repository.Write(PatchedCrateFixture.Rust + "vendor/other-1.0.0/src/lib.rs", "// CodeBrix change: unrecorded.\npub fn other() {}\n");

        //Assert
        CratePatchCheck.CheckList(repository.Layout).Problems.Single().Should().Contain("Rust/vendor/other-1.0.0 carries a change of ours").And.Contain("records no patch for it");
    }
}
