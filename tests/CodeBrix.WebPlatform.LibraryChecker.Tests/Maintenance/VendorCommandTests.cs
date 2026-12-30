using System;
using System.IO;
using CodeBrix.WebPlatform.LibraryChecker.Maintenance;
using CodeBrix.WebPlatform.LibraryChecker.Tests.PatchedCrates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.Maintenance;

/// <summary>
/// The offline part of the re-vendoring: making the hand-patched crates again.
/// </summary>
public class VendorCommandTests
{
    [Fact]
    public void PatchCrates_writes_the_crate_the_list_and_nothing_when_nothing_changed()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch);
        var output = new StringWriter();
        var command = new VendorCommand(repository.Layout, output);

        //Act
        var first = command.PatchCrates();
        var second = command.PatchCrates();

        //Assert
        first.Should().Equal("gizmo");
        second.Should().BeEmpty();
        repository.Read(PatchedCrateFixture.Vendored + "src/lib.rs").Should().Contain("pub fn new() {}");
        repository.Read(PatchedCrateFixture.Rust + "vendoring/PATCHED-CRATES.txt").Should().EndWith("never edit.\ngizmo\nweb-sys\n");
        output.ToString().Should().Contain("vendor/gizmo-1.2.3 written again").And.Contain("the vendored crate is already that");
    }

    [Fact]
    public void PatchCrates_takes_a_patch_back_out_when_its_file_is_gone()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch, PatchedCrateFixture.SecondPatch).Made();
        File.Delete(repository.FullPath(PatchedCrateFixture.Records + "0001-change.patch"));
        File.Delete(repository.FullPath(PatchedCrateFixture.Records + "0002-change.patch"));

        //Act
        repository.Made();

        //Assert
        repository.Read(PatchedCrateFixture.Vendored + "src/lib.rs").Should().Be(PatchedCrateFixture.DefaultFiles()["src/lib.rs"]);
        repository.Exists(PatchedCrateFixture.Vendored + "src/more.rs").Should().BeFalse();
        repository.Exists(PatchedCrateFixture.Vendored + "LICENSE-APACHE").Should().BeFalse();
        repository.Read(PatchedCrateFixture.Rust + "vendoring/PATCHED-CRATES.txt").Should().EndWith("never edit.\nweb-sys\n");
    }

    [Fact]
    public void PatchCrates_makes_cargo_forget_the_replaced_crate_in_the_repositorys_own_crate_folders()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch);
        const string fingerprints = PatchedCrateFixture.Rust + "codebrix-webplatform/target/debug/.fingerprint/";
        repository.Write(fingerprints + "gizmo-0123456789abcdef/lib-gizmo", "x");
        repository.Write(fingerprints + "other-0123456789abcdef/lib-other", "x");

        //Act
        repository.Made();

        //Assert
        repository.Exists(fingerprints + "gizmo-0123456789abcdef/lib-gizmo").Should().BeFalse();
        repository.Exists(fingerprints + "other-0123456789abcdef/lib-other").Should().BeTrue();
    }

    [Fact]
    public void PatchCrates_changes_nothing_when_a_patch_does_not_apply_or_the_version_moved()
    {
        //Arrange
        using var broken = new PatchedCrateFixture().Made();
        broken.WithPatches(PatchedCrateFixture.Patch, PatchedCrateFixture.Patch);
        using var moved = new PatchedCrateFixture().Made();
        moved.Write(PatchedCrateFixture.Rust + "platform-crates/Cargo.lock", PatchedCrateFixture.Lock("1.3.0", "abc"));
        Action patch = () => broken.Made();
        Action version = () => moved.Made();

        //Assert
        patch.Should().Throw<MaintenanceException>().WithMessage("*gizmo 1.2.3*0002-change.patch does not apply*");
        version.Should().Throw<MaintenanceException>().WithMessage("*names gizmo 1.3.0, but the archive in*is gizmo 1.2.3*UPGRADE-README.txt*");
        broken.Read(PatchedCrateFixture.Vendored + "src/lib.rs").Should().Be(PatchedCrateFixture.DefaultFiles()["src/lib.rs"]);
        broken.Read(PatchedCrateFixture.Rust + "vendoring/PATCHED-CRATES.txt").Should().EndWith("never edit.\nweb-sys\n");
    }

    [Fact]
    public void PatchArguments_give_cargo_each_patched_crate_by_path()
        => VendorCommand.PatchArguments(new[] { ("dioxus-web", "/tmp/x/dioxus-web-1.0.0"), ("other", "C:\\x") })
            .Should().Equal(
                "--config", "patch.crates-io.dioxus-web.path=\"/tmp/x/dioxus-web-1.0.0\"",
                "--config", "patch.crates-io.other.path=\"C:\\\\x\"");
}
