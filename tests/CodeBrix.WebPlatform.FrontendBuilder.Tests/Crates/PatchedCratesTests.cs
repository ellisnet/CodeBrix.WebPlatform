using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using CodeBrix.WebPlatform.Core.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

/// <summary>
/// The platform's crates that may differ from crates.io's under the same version, in the archive
/// the package really carries: a bundle may bring such a crate only as the platform's copy.
/// </summary>
public class PatchedCratesTests
{
    [Fact]
    public void PatchedCrateNames_are_crates_of_the_platform_and_name_web_sys()
    {
        //Arrange
        var platform = PlatformCrates.LockFileText;

        //Assert
        PlatformCrates.PatchedCrateNames.Should().Contain("web-sys");
        PlatformCrates.PatchedCrateNames.Should().Equal(PlatformCrates.PatchedCrateNames.OrderBy(n => n, StringComparer.Ordinal));
        PlatformCrates.PatchedCrateNames.Should().OnlyContain(n => platform.Contains($"name = \"{n}\"\n"));
    }

    [Theory]
    [InlineData("web-sys")]
    [InlineData("dioxus-web")]
    [InlineData("wasm-splitter")]
    public void a_bundle_may_bring_the_crate_only_as_the_platforms_copy(string crate)
    {
        //Arrange
        var archive = PlatformCrates.GetArchivePath();
        var asThePlatforms = Bundle(archive, crate, checksums => checksums);
        var otherContent = Bundle(archive, crate, checksums => checksums.Replace("\"src/lib.rs\":\"", "\"src/lib.rs\":\"0", StringComparison.Ordinal));

        //Act
        var merge = CrateBundleMerge.Check(archive, new[] { asThePlatforms });
        Action act = () => CrateBundleMerge.Check(archive, new[] { otherContent });

        //Assert
        merge.Outcomes.Single().AddedCrates.Should().BeEmpty();
        merge.Outcomes.Single().SharedCrates.Should().ContainSingle().Which.Should().StartWith(crate + " ");
        act.Should().Throw<FrontendBuildException>().WithMessage($"*Nothing was written*{crate} *: the crate bundle 'graphics' of My.Graphics 1.0 and the platform's crates*different content*");
    }

    /// <summary>A bundle of one of the platform's crates, its checksum file changed as given.</summary>
    private static CrateBundle Bundle(string platformArchive, string crate, Func<string, string> change)
    {
        using var memory = new MemoryStream();
        using (var platform = ZipFile.OpenRead(platformArchive))
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in new[] { "Cargo.toml", ".cargo-checksum.json" })
            {
                var entry = platform.Entries.Single(e =>
                {
                    var path = e.FullName.Replace('\\', '/').Split('/');
                    return path.Length == 2 && path[1] == name && path[0].StartsWith(crate + "-", StringComparison.Ordinal) && char.IsDigit(path[0][crate.Length + 1]);
                });
                using var reader = new StreamReader(entry.Open());
                using var writer = new StreamWriter(zip.CreateEntry(entry.FullName).Open());
                var text = reader.ReadToEnd();
                writer.Write(name == "Cargo.toml" ? text : change(text));
            }
        }

        var bytes = memory.ToArray();
        return new CrateBundle("graphics", "My.Graphics", "1.0", () => new MemoryStream(bytes, writable: false));
    }
}
