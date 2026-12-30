using System;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Routes;

public class WasmCustomSectionsTests
{
    private static readonly byte[] Module = WasmFiles.Module(2, new[] { 3, 300 }, dataBytes: 200);

    private static byte[] Read(byte[] file, string name)
    {
        using var stream = new MemoryStream(file);
        return WasmCustomSections.Read(stream, name);
    }

    [Fact]
    public void Read_gives_the_content_of_the_section_of_that_name()
        => Read(WasmFiles.WithCustomSections(Module, ("other", new byte[] { 9 }), ("mine", new byte[] { 1, 2, 3 }), ("last", new byte[] { 8 })), "mine").Should().Equal(1, 2, 3);

    [Fact]
    public void Read_joins_several_sections_of_that_name()
        => Read(WasmFiles.WithCustomSections(Module, ("mine", new byte[] { 1 }), ("other", new byte[] { 9 }), ("mine", new byte[] { 2, 3 })), "mine").Should().Equal(1, 2, 3);

    [Fact]
    public void Read_gives_nothing_for_a_file_without_the_section()
    {
        Read(Module, "mine").Should().BeNull();
        Read(WasmFiles.WithCustomSections(Module, ("mint", new byte[] { 1 }), ("mine too", new byte[] { 1 })), "mine").Should().BeNull();
    }

    [Fact]
    public void Read_tells_an_empty_section_from_none()
        => Read(WasmFiles.WithCustomSections(Module, ("mine", Array.Empty<byte>())), "mine").Should().NotBeNull().And.BeEmpty();

    [Fact]
    public void Remove_takes_out_the_sections_of_that_name_and_keeps_every_other_byte()
    {
        //Arrange
        var other = ("other", new byte[] { 9 });
        using var file = new MemoryStream(WasmFiles.WithCustomSections(Module, ("mine", new byte[] { 1 }), other, ("mine", new byte[300]), other));
        using var without = new MemoryStream(Module);

        //Act
        var result = WasmCustomSections.Remove(file, "mine");

        //Assert
        result.Should().Equal(WasmFiles.WithCustomSections(Module, other, other));
        WasmCustomSections.Remove(without, "mine").Should().BeNull();
    }

    [Fact]
    public void Read_refuses_what_is_no_webassembly_file()
    {
        //Act
        Action text = () => Read("<html></html>"u8.ToArray(), "mine");
        Action empty = () => Read(Array.Empty<byte>(), "mine");

        //Assert
        text.Should().Throw<InvalidDataException>().WithMessage("*not a WebAssembly file of version 1*");
        empty.Should().Throw<InvalidDataException>().WithMessage("*not a WebAssembly file of version 1*");
    }

    [Fact]
    public void Read_refuses_a_file_that_is_cut_off()
    {
        //Arrange
        var file = WasmFiles.WithCustomSections(Module, ("mine", new byte[40]));

        //Act
        Action act = () => Read(file.Take(file.Length - 10).ToArray(), "mine");

        //Assert
        act.Should().Throw<InvalidDataException>().WithMessage("*runs past the end of the file*");
    }

    [Fact]
    public void Read_refuses_a_name_longer_than_its_section()
    {
        //Act
        Action act = () => Read(Module.Concat(new byte[] { 0, 2, 50, 1 }).Concat(new byte[60]).ToArray(), "mine");

        //Assert
        act.Should().Throw<InvalidDataException>().WithMessage("*name of a custom section*");
    }
}
