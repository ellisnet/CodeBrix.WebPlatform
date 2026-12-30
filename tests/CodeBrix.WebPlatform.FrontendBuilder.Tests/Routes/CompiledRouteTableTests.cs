using System;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.FrontendBuilder.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers.RouteTableBytes;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Routes;

public class CompiledRouteTableTests
{
    private static readonly byte[] Module = WasmFiles.Module(1, new[] { 5 });

    private static string Write(TempFolder folder, byte[] file)
    {
        var path = CompiledRouteTable.GetPath(folder.Combine("target"), "my-site");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, file);
        return path;
    }

    [Fact]
    public void GetPath_is_where_cargo_leaves_the_release_build_dx_makes()
        => CompiledRouteTable.GetPath(Path.Combine("site", "target"), "my-site").Should().Be(Path.Combine("site", "target", "wasm32-unknown-unknown", "wasm-release", "my-site.wasm"));

    [Fact]
    public void Read_reads_the_table_from_cargos_output()
    {
        //Arrange
        using var folder = new TempFolder();
        var path = Write(folder, WasmFiles.WithCustomSections(Module, ("__wasm_bindgen_unstable", new byte[10]), (SiteMapSection.Name, Table("site::Route", new[] { Page("/"), Page("/about") }))));

        //Act
        var table = CompiledRouteTable.Read(path, "the frontend");

        //Assert
        table.Routes.Select(r => r.Text).Should().Equal("/", "/about");
    }

    [Fact]
    public void Read_gives_nothing_for_a_frontend_whose_route_enum_does_not_derive_it()
    {
        //Arrange
        using var folder = new TempFolder();

        //Assert
        CompiledRouteTable.Read(Write(folder, Module), "the frontend").Should().BeNull();
    }

    [Fact]
    public void Read_names_the_frontend_and_the_file_in_a_refusal()
    {
        //Arrange
        using var folder = new TempFolder();
        var path = Write(folder, WasmFiles.WithCustomSections(Module, (SiteMapSection.Name, new byte[] { 1, 2, 3 })));

        //Act
        Action damaged = () => CompiledRouteTable.Read(path, "the frontend application 'sales'");
        Action missing = () => CompiledRouteTable.Read(folder.Combine("target/none.wasm"), "the frontend");

        //Assert
        damaged.Should().Throw<FrontendBuildException>().WithMessage($"The route table of the frontend application 'sales', in '{path}', cannot be used: it is damaged*");
        missing.Should().Throw<FrontendBuildException>().WithMessage("*cargo's output is not at*CARGO_TARGET_DIR*");
    }

    [Fact]
    public void RemoveFromSite_changes_only_the_files_that_hold_the_table()
    {
        //Arrange
        using var folder = new TempFolder();
        Directory.CreateDirectory(folder.Combine("site/assets"));
        File.WriteAllBytes(folder.Combine("site/assets/main.wasm"), WasmFiles.WithCustomSections(Module, (SiteMapSection.Name, Table("site::Route", new[] { Page("/") }))));
        File.WriteAllBytes(folder.Combine("site/assets/piece.wasm"), Module);
        folder.Write("site/assets/own.wasm", "not a WebAssembly file");
        folder.Write("site/index.html", "<html></html>");
        var stamp = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(folder.Combine("site/assets/piece.wasm"), stamp);

        //Act
        var changed = CompiledRouteTable.RemoveFromSite(folder.Combine("site"));
        var again = CompiledRouteTable.RemoveFromSite(folder.Combine("site"));

        //Assert
        changed.Should().Equal(folder.Combine("site/assets/main.wasm"));
        again.Should().BeEmpty();
        File.ReadAllBytes(folder.Combine("site/assets/main.wasm")).Should().Equal(Module);
        File.GetLastWriteTimeUtc(folder.Combine("site/assets/piece.wasm")).Should().Be(stamp);
        File.ReadAllText(folder.Combine("site/assets/own.wasm")).Should().Be("not a WebAssembly file");
    }
}
