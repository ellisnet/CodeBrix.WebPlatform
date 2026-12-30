using CodeBrix.WebPlatform.Backend.Internal;
using CodeBrix.WebPlatform.Backend.Tests.Helpers;
using Microsoft.Extensions.FileProviders;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Backend.Tests.Internal;

public class ReadableFileProviderTests
{
    [Fact]
    public void GetFileInfo_finds_only_files_that_have_something_to_read()
    {
        //Arrange
        using var root = new TempWebRoot();
        root.WriteBuilt("page.html", "x");
        root.WriteBuilt("empty.html", string.Empty);
        root.WriteBuilt("folder/other.html", "x");
        using var physical = new PhysicalFileProvider(root.BuiltPath);

        //Act
        var provider = new ReadableFileProvider(physical);

        //Assert
        provider.GetFileInfo("/page.html").Exists.Should().BeTrue();
        provider.GetFileInfo("/empty.html").Exists.Should().BeFalse();
        provider.GetFileInfo("/folder").Exists.Should().BeFalse();
        provider.GetFileInfo("/missing.html").Exists.Should().BeFalse();
        provider.GetFileInfo(null).Exists.Should().BeFalse();
        provider.GetDirectoryContents("/folder").Exists.Should().BeTrue();
    }
}
