using System;
using System.IO;
using System.Linq;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;
using static CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers.RouteTableBytes;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Routes;

public class SiteMapSectionTests
{
    /// <summary>
    /// What the derive itself writes for a route enum with nests, redirects, child routers, areas
    /// and markings: the same text as in the shared crate's own test (src/sitemap/tests.rs), which
    /// compares it with what the compiler wrote.
    /// </summary>
    private const string WrittenByTheDerive = """
        4342534d0100150400003300636f6465627269785f776562706c6174666f726d3a3a736974656d61703a3a74657374733a3a6e65737465643a3a526f
        7574650700010400626c6f67030001000000000202006964030001000000000105007072696e7400000204007061727400000105006e6f7465730100
        04000002000204006e6f74650000010300616c6c0000010400626c6f67010001050061626f757400000105006d6f766564000001040073686f700100
        04000004000204006974656d000001000000000107006163636f756e74010001040068656c7000000107006163636f756e7400000304007265737400
        000203006f6e650000010000000001000d002f73686f702f6163636f756e7401000b002f626c6f672f61626f75740d000100000c00526f7574653a3a
        41626f75740b002f626c6f672f61626f75740200000b00526f7574653a3a4c6973740d002f626c6f672f6f6c642f3a69640100000b00526f7574653a
        3a4c69737405002f626c6f670100000b00526f7574653a3a506f737409002f626c6f672f3a69640100000c00526f7574653a3a5072696e740f002f62
        6c6f672f3a69642f7072696e740100000b00526f7574653a3a506172740f002f626c6f672f3a69642f3a706172740300000c00526f7574653a3a4e6f
        7465730b002f626c6f672f6e6f7465734342534d01008f0000003800636f6465627269785f776562706c6174666f726d3a3a736974656d61703a3a74
        657374733a3a6e65737465643a3a4e6f746573526f75746502000204006e6f74650000010300616c6c000000000000020001000014004e6f74657352
        6f7574653a3a416c6c4e6f74657304002f616c6c01000010004e6f746573526f7574653a3a4e6f746506002f3a6e6f74650200000c00526f7574653a
        3a4d6f76656406002f73746172740102010c00526f7574653a3a4d6f76656406002f6d6f7665640300000b00526f7574653a3a53686f7005002f7368
        6f704342534d0100fc0000003700636f6465627269785f776562706c6174666f726d3a3a736974656d61703a3a74657374733a3a6e65737465643a3a
        53686f70526f75746504000204006974656d000001000000000107006163636f756e74010001040068656c7000000107006163636f756e7400000100
        08002f6163636f756e7400000400010000130053686f70526f7574653a3a53686f70486f6d6501002f010100160053686f70526f7574653a3a416363
        6f756e7448656c700d002f6163636f756e742f68656c70010000120053686f70526f7574653a3a4163636f756e7408002f6163636f756e740100000f
        0053686f70526f7574653a3a4974656d06002f3a6974656d0100000b00526f7574653a3a486f6d6501002f0100000a00526f7574653a3a4f6e650500
        2f3a6f6e650100000f00526f7574653a3a4e6f74466f756e6408002f3a2e2e72657374
        """;

    private static InvalidDataException Refusal(byte[] section)
    {
        Action act = () => SiteMapSection.Read(section);
        return act.Should().Throw<InvalidDataException>().Which;
    }

    private static string Describe(FrontendRoute route)
        => $"{route.Text} {route.Name} {(route.IsRedirect ? "redirect" : route.Robots)}{(route.IsListed ? " listed" : string.Empty)}{(route.IsPreRendered ? " prerendered" : string.Empty)}";

    [Fact]
    public void Read_reads_what_the_derive_writes()
    {
        //Arrange
        var section = Convert.FromHexString(string.Concat(WrittenByTheDerive.Where(char.IsAsciiHexDigit)));

        //Act
        var table = SiteMapSection.Read(section);

        //Assert
        table.SignedInAreas.Select(a => a.Text).Should().Equal("/shop/account");
        table.PreRenderOffAreas.Select(a => a.Text).Should().Equal("/blog/about");
        table.Routes.Select(Describe).Should().Equal(
            "/blog/about Route::About None listed",
            "/blog/old/:id Route::List redirect",
            "/blog Route::List None listed prerendered",
            "/blog/:id Route::Post None listed prerendered",
            "/blog/:id/print Route::Print None listed prerendered",
            "/blog/:id/:part Route::Part None listed prerendered",
            "/blog/notes/all NotesRoute::AllNotes None listed prerendered",
            "/blog/notes/:note NotesRoute::Note None listed prerendered",
            "/start Route::Moved redirect",
            "/moved Route::Moved None",
            "/shop ShopRoute::ShopHome None listed prerendered",
            "/shop/account/help ShopRoute::AccountHelp AllowPage listed",
            "/shop/account ShopRoute::Account DisallowArea",
            "/shop/:item ShopRoute::Item None listed prerendered",
            "/ Route::Home None listed prerendered",
            "/:one Route::One None listed prerendered",
            "/:..rest Route::NotFound None");
    }

    [Fact]
    public void Read_puts_a_child_routers_routes_and_areas_below_its_address()
    {
        //Arrange
        var child = Table("site::Shop", new[] { Page("/"), Page("/account"), Page("/account/help", marking: 1), new Endpoint(2, "/old") }, signedIn: new[] { "/account" }, off: new[] { "/" });
        var root = Table("site::Route", new[] { Page("/"), new Endpoint(3, "/shop", Child: child), Page("/about") },
            siteMap: new[] { "/", "/shop/", "/shop/account", "/shop/account/help", "/about" });

        //Act
        var table = SiteMapSection.Read(child.Concat(root).ToArray());

        //Assert
        table.Routes.Select(r => r.Text).Should().Equal("/", "/shop", "/shop/account", "/shop/account/help", "/shop/old", "/about");
        table.SignedInAreas.Single().Text.Should().Be("/shop/account");
        table.PreRenderOffAreas.Single().Text.Should().Be("/shop");
        table.Routes.Single(r => r.Text == "/shop/account/help").Robots.Should().Be(FrontendRobotsRule.AllowPage);
        table.Routes.Single(r => r.Text == "/shop/old").IsRedirect.Should().BeTrue();
    }

    [Fact]
    public void Read_takes_an_include_of_a_child_router_whose_area_is_the_parents()
    {
        //Arrange
        var child = Table("site::Shop", new[] { Page("/help", marking: 1) });
        var root = Table("site::Route", new[] { new Endpoint(3, "/shop", Child: child) }, signedIn: new[] { "/shop" }, siteMap: new[] { "/shop/help" });

        //Act
        var table = SiteMapSection.Read(root.Concat(child).ToArray());

        //Assert
        table.Routes.Single().IsListed.Should().BeTrue();
    }

    [Fact]
    public void Read_refuses_a_table_of_another_format_and_says_what_to_do()
        => Refusal(Table("site::Route", new[] { Page("/") }, format: 2)).Message
            .Should().Contain("written in format 2, and this release of the platform reads format 1").And.Contain("PlatformFrontend.MaterializeAsync");

    [Fact]
    public void Read_refuses_a_damaged_section_wherever_it_is_cut()
    {
        //Arrange
        var whole = Table("site::Route", new[] { Page("/"), Page("/a/:b", marking: 2, off: true) }, signedIn: new[] { "/a" });

        //Assert
        for (var length = 1; length < whole.Length; length++)
        {
            Refusal(whole.Take(length).ToArray()).Message.Should().Contain("it is damaged (").And.Contain("Remove the frontend's target folder");
        }

        Refusal(whole.Append((byte)7).ToArray()).Message.Should().Contain("it is damaged (");
        Refusal(Array.Empty<byte>()).Message.Should().Be("it is empty.");
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(1, 9)]
    public void Read_refuses_a_kind_or_a_marking_that_does_not_exist(byte kind, byte marking)
        => Refusal(Table("site::Route", new[] { new Endpoint(kind, "/", marking) }, siteMap: new[] { "/" })).Message.Should().Contain("does not exist");

    [Fact]
    public void Read_refuses_two_route_enums_that_do_not_belong_together()
        => Refusal(Table("site::Route", new[] { Page("/") }).Concat(Table("other::Route", new[] { Page("/") })).ToArray()).Message
            .Should().Contain("2 route enums derive Sitemap").And.Contain("site::Route, other::Route").And.Contain("leave the derive on the enum its Router component names");

    [Fact]
    public void Read_refuses_routes_that_are_not_the_routers_own()
    {
        //Act
        var missing = Refusal(Table("site::Route", new[] { Page("/") }, siteMap: new[] { "/", "/empty" }));
        var extra = Refusal(Table("site::Route", new[] { Page("/"), Page("/a") }, siteMap: new[] { "/" }));

        //Assert
        missing.Message.Should().Contain("the router has '/empty' and no variant of the enum writes it").And.Contain("#[nest(..)]");
        extra.Message.Should().Contain("the enum writes '/a' and the router does not have it");
    }

    [Fact]
    public void Read_reports_every_mistake_in_the_markings_at_once_with_the_enum_named()
    {
        //Act
        var refusal = Refusal(Table("site::Route", new[] { Page("/"), Page("/help", marking: 1) }, signedIn: new[] { "/shop/basket" }));

        //Assert
        refusal.Message.Should().Contain("the markings of the route enum site::Route have mistakes.")
            .And.Contain("  - #[sitemap(signed_in(\"/shop/basket\"))] matches no route")
            .And.Contain("  - The route '/help'").And.Contain("is marked #[sitemap(include)]");
    }
}
