using CodeBrix.WebPlatform.Core.Mapping;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.Mapping;

public class WireFileAttributeTests
{
    [Fact]
    public void a_file_cannot_be_sought_by_default()
    {
        //Act
        var attribute = new WireFileAttribute();

        //Assert
        attribute.CanSeek.Should().BeFalse();
    }

    [Fact]
    public void can_seek_can_be_named()
    {
        //Act
        var attribute = new WireFileAttribute { CanSeek = true };

        //Assert
        attribute.CanSeek.Should().BeTrue();
    }
}
