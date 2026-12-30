using System;
using System.IO;
using CodeBrix.WebPlatform.LibraryChecker.Checks;
using CodeBrix.WebPlatform.LibraryChecker.PatchedCrates;
using CodeBrix.WebPlatform.LibraryChecker.Tests.PatchedCrates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.Checks;

/// <summary>
/// What the platform crates' notices say of the crates changed by hand-written patches.
/// </summary>
public class NoticesCheckTests
{
    private const string Header = "Top.\n\n" + NoticesCheck.HandPatchedPlaceholder + "\n\nBottom.\n";

    [Fact]
    public void PlatformHeader_says_that_every_other_crate_is_unmodified_when_none_is_patched()
        => NoticesCheck.PlatformHeader(Header, Array.Empty<PatchedCrate>())
            .Should().Be("Top.\n\nEvery other crate is exactly as crates.io published it.\n\nBottom.\n");

    [Fact]
    public void PlatformHeader_states_the_change_the_licence_and_where_the_changes_are_recorded()
    {
        //Arrange
        using var repository = new PatchedCrateFixture().WithPatches(PatchedCrateFixture.Patch, PatchedCrateFixture.SecondPatch);

        //Act
        var text = NoticesCheck.PlatformHeader(Header, PatchedCrate.LoadAll(repository.Layout));
        var flat = text.Replace('\n', ' ');

        //Assert
        flat.Should().Contain("gizmo is MODIFIED. The platform's copy is the crates.io release 1.2.3, changed by the CodeBrix.WebPlatform project");
        flat.Should().Contain("Files changed: src/lib.rs; added: src/more.rs.");
        flat.Should().Contain("gizmo is used under the Apache License 2.0").And.Contain("the license text was put into the crate (LICENSE-APACHE)");
        flat.Should().Contain("Rust/vendoring/gizmo;").And.Contain("Every other crate is exactly as crates.io published it.");
        text.Split('\n').Should().OnlyContain(l => l.Length <= 78);
    }

    [Fact]
    public void PlatformHeader_refuses_a_header_without_the_place_for_the_statement()
    {
        //Arrange
        Action act = () => NoticesCheck.PlatformHeader("Top.\n", Array.Empty<PatchedCrate>());

        //Assert
        act.Should().Throw<InvalidDataException>().WithMessage("*" + NoticesCheck.HandPatchedPlaceholder + "*");
    }
}
