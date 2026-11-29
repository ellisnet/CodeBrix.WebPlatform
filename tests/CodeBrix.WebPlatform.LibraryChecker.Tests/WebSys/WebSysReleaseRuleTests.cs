using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.LibraryChecker.Tests.Helpers;
using CodeBrix.WebPlatform.LibraryChecker.WebSys;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.WebSys;

/// <summary>
/// The release rule on small made-up crates in the shape of web-sys's generated source: each
/// rule that keeps a line, and the additive cases that pass.
/// </summary>
public class WebSysReleaseRuleTests
{
    private const string Header = "#![allow(unused_imports)]\n#![allow(clippy::all)]\nuse super::*;\nuse wasm_bindgen::prelude::*;\n";

    private const string StableEvent = Header
        + "#[wasm_bindgen]\nextern \"C\" {\n"
        + "    #[wasm_bindgen(extends = \"::js_sys::Object\", js_name = \"Event\", typescript_type = \"Event\")]\n"
        + "    #[derive(Debug, Clone, PartialEq, Eq)]\n"
        + "    #[doc = \"The `Event` class.\"]\n"
        + "    pub type Event;\n"
        + "    #[wasm_bindgen(method, js_class = \"Event\", js_name = \"preventDefault\")]\n"
        + "    pub fn prevent_default(this: &Event);\n"
        + "}\n";

    private static IReadOnlyList<WebSysDecision> Decide(TempFolder folder, string mouseEvent, params (string Path, string Text)[] more)
    {
        folder.Write("web-sys/src/lib.rs", "#![no_std]\nmod features;\n#[allow(unused_imports)]\npub use features::*;\npub use js_sys;\npub use wasm_bindgen;\n");
        folder.Write("web-sys/src/features/mod.rs", "#[cfg(feature = \"Event\")]\n#[allow(non_snake_case)]\nmod gen_Event;\n#[cfg(feature = \"Event\")]\n#[allow(unused_imports)]\npub use gen_Event::*;\n");
        folder.Write("web-sys/src/features/gen_Event.rs", StableEvent);
        folder.Write("web-sys/src/features/gen_MouseEvent.rs", mouseEvent);
        foreach (var (path, text) in more)
        {
            folder.Write("web-sys/" + path, text);
        }

        folder.Write("js-sys/src/lib.rs", "#[wasm_bindgen]\nextern \"C\" {\n    #[wasm_bindgen(typescript_type = \"object\")]\n    pub type Object;\n    #[wasm_bindgen(method, js_name = hasOwnProperty)]\n    pub fn has_own_property(this: &Object, property: &JsValue) -> bool;\n}\n");
        folder.Write("wasm-bindgen/src/lib.rs", "impl JsValue {\n    pub fn is_null(&self) -> bool {\n        false\n    }\n}\n");
        return WebSysReleaseRule.Decide(System.IO.Path.Combine(folder.Path, "web-sys"), JsSysMethodTable.Load(System.IO.Path.Combine(folder.Path, "js-sys"), System.IO.Path.Combine(folder.Path, "wasm-bindgen")));
    }

    private static string MouseEvent(params string[] members)
        => Header + "#[wasm_bindgen]\nextern \"C\" {\n"
            + "    #[wasm_bindgen(extends = Event, extends = \"::js_sys::Object\", js_name = \"MouseEvent\")]\n"
            + "    #[derive(Debug, Clone, PartialEq, Eq)]\n"
            + "    pub type MouseEvent;\n"
            + string.Concat(members)
            + "}\n";

    private static string Member(string attributes, string declaration, bool unstable = true)
        => (unstable ? "    #[cfg(web_sys_unstable_apis)]\n" : string.Empty)
            + "    #[wasm_bindgen(" + attributes + ")]\n"
            + "    #[doc = \"*This API is unstable and requires `--cfg=web_sys_unstable_apis` to be activated, as\"]\n"
            + "    " + declaration + "\n";

    [Fact]
    public void a_new_member_of_a_stable_type_is_released()
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var decisions = Decide(folder, MouseEvent(Member("method, getter, js_class = \"MouseEvent\", js_name = \"pressure\"", "pub fn pressure(this: &MouseEvent) -> f64;")));

        //Assert
        decisions.Should().ContainSingle();
        decisions[0].Released.Should().BeTrue();
        decisions[0].Description.Should().Be("MouseEvent::pressure");
        decisions[0].Feature.Should().Be("MouseEvent");
    }

    [Fact]
    public void a_member_with_a_cfg_not_twin_is_kept_as_REPLACES()
    {
        //Arrange
        using var folder = new TempFolder();
        var stable = "    #[cfg(not(web_sys_unstable_apis))]\n" + Member("method, getter, js_class = \"MouseEvent\", js_name = \"screenX\"", "pub fn screen_x(this: &MouseEvent) -> i32;", unstable: false);
        var unstable = Member("method, getter, js_class = \"MouseEvent\", js_name = \"screenX\"", "pub fn screen_x(this: &MouseEvent) -> f64;");

        //Act
        var decisions = Decide(folder, MouseEvent(stable, unstable));

        //Assert
        decisions.Should().ContainSingle();
        decisions[0].Rule.Should().Be("REPLACES");
    }

    [Fact]
    public void another_name_for_a_member_the_switch_replaces_is_kept_as_REPLACES()
    {
        //Arrange
        using var folder = new TempFolder();
        var stable = "    #[cfg(not(web_sys_unstable_apis))]\n" + Member("catch, method, js_class = \"MouseEvent\", js_name = \"mark\"", "pub fn mark_with_start(this: &MouseEvent, start: &str) -> Result<(), JsValue>;", unstable: false);
        var unstable = Member("catch, method, js_class = \"MouseEvent\", js_name = \"mark\"", "pub fn mark_with_str(this: &MouseEvent, start: &str) -> Result<JsValue, JsValue>;");

        //Act
        var decisions = Decide(folder, MouseEvent(stable, unstable));

        //Assert
        decisions.Single().Rule.Should().Be("REPLACES");
        decisions.Single().Reason.Should().Contain("MouseEvent.mark (call)");
    }

    [Fact]
    public void a_member_named_like_a_stable_member_is_kept_as_COLLIDES()
    {
        //Arrange
        using var folder = new TempFolder();
        var stable = Member("method, js_class = \"MouseEvent\"", "pub fn layer(this: &MouseEvent) -> i32;", unstable: false);
        var unstable = Member("method, js_class = \"MouseEvent\", js_name = \"layerNew\"", "pub fn layer(this: &MouseEvent) -> f64;");

        //Act
        var decisions = Decide(folder, MouseEvent(stable, unstable));

        //Assert
        decisions.Single().Rule.Should().Be("COLLIDES");
    }

    [Theory]
    [InlineData("prevent_default", "Event::prevent_default")]
    [InlineData("has_own_property", "js_sys::Object::has_own_property")]
    [InlineData("is_null", "JsValue::is_null")]
    [InlineData("to_string", "to_string")]
    [InlineData("dyn_into", "dyn_into")]
    public void a_method_that_would_hide_what_a_stable_type_reaches_today_is_kept_as_SHADOWS(string name, string hidden)
    {
        //Arrange
        using var folder = new TempFolder();

        //Act
        var decisions = Decide(folder, MouseEvent(Member($"method, js_class = \"MouseEvent\", js_name = \"x{name}\"", $"pub fn {name}(this: &MouseEvent);")));

        //Assert
        decisions.Single().Rule.Should().Be("SHADOWS");
        decisions.Single().Reason.Should().Contain(hidden);
    }

    [Fact]
    public void a_method_named_like_a_trait_item_on_a_NEW_type_is_released()
    {
        //Arrange
        using var folder = new TempFolder();
        var newType = Header + "#[cfg(web_sys_unstable_apis)]\n#[wasm_bindgen]\nextern \"C\" {\n"
            + "    #[wasm_bindgen(extends = \"::js_sys::Object\", js_name = \"AudioData\")]\n"
            + "    pub type AudioData;\n"
            + Member("method, js_class = \"AudioData\", js_name = \"clone\"", "pub fn clone(this: &AudioData) -> AudioData;")
            + "}\n";

        //Act
        var decisions = Decide(folder, MouseEvent(), ("src/features/gen_AudioData.rs", newType));

        //Assert
        decisions.Should().HaveCount(2);
        decisions.Should().OnlyContain(d => d.Released);
    }

    [Fact]
    public void a_new_type_named_like_a_prelude_name_is_kept_as_GLOB()
    {
        //Arrange
        using var folder = new TempFolder();
        var newType = Header + "#[cfg(web_sys_unstable_apis)]\n#[wasm_bindgen]\nextern \"C\" {\n"
            + "    #[wasm_bindgen(extends = \"::js_sys::Object\", js_name = \"Closure\")]\n"
            + "    pub type Closure;\n"
            + "}\n";

        //Act
        var decisions = Decide(folder, MouseEvent(), ("src/features/gen_Closure.rs", newType));

        //Assert
        decisions.Single().Rule.Should().Be("GLOB");
    }

    [Fact]
    public void what_uses_a_type_that_stays_hidden_is_kept_as_DEPENDS_and_what_is_inside_it_as_INSIDE()
    {
        //Arrange
        using var folder = new TempFolder();
        var hiddenType = Header + "#[cfg(web_sys_unstable_apis)]\n#[wasm_bindgen]\nextern \"C\" {\n"
            + "    #[wasm_bindgen(extends = \"::js_sys::Object\", js_name = \"Option\")]\n"
            + "    pub type Option;\n"
            + "}\n";
        var user = Member("method, getter, js_class = \"MouseEvent\", js_name = \"region\"", "pub fn region(this: &MouseEvent) -> Option;");
        var inner = Header + "#[cfg(web_sys_unstable_apis)]\nimpl Option {\n    #[cfg(web_sys_unstable_apis)]\n    pub fn new() -> Self {\n        loop {}\n    }\n}\n";

        //Act
        var decisions = Decide(folder, MouseEvent(user), ("src/features/gen_Option.rs", hiddenType), ("src/features/gen_OptionImpl.rs", inner));

        //Assert
        decisions.Single(d => d.Description == "type Option" || d.Description.StartsWith("extern block", StringComparison.Ordinal)).Rule.Should().Be("GLOB");
        decisions.Single(d => d.Description == "MouseEvent::region").Rule.Should().Be("DEPENDS");
        decisions.Single(d => d.Description == "impl Option").Rule.Should().Be("DEPENDS");
        decisions.Single(d => d.Description == "Option::new").Rule.Should().Be("INSIDE");
    }

    [Fact]
    public void a_hidden_use_or_module_declaration_is_kept_as_UNREAD()
    {
        //Arrange: a glob import into a stable file, and a whole file of declarations.
        using var folder = new TempFolder();
        var withImport = Header + "#[cfg(web_sys_unstable_apis)]\nuse super::extras::*;\n" + "#[wasm_bindgen]\nextern \"C\" {\n    #[wasm_bindgen(extends = \"::js_sys::Object\", js_name = \"Plain\")]\n    pub type Plain;\n}\n";
        var features = "#[cfg(feature = \"Event\")]\n#[allow(non_snake_case)]\nmod gen_Event;\n#[cfg(feature = \"Event\")]\n#[allow(unused_imports)]\npub use gen_Event::*;\n"
            + "#[cfg(web_sys_unstable_apis)]\nmod gen_Extra;\n";

        //Act
        var decisions = Decide(folder, MouseEvent(), ("src/features/gen_Plain.rs", withImport), ("src/features/mod.rs", features));

        //Assert
        decisions.Single(d => d.File == "src/features/gen_Plain.rs").Rule.Should().Be("UNREAD");
        decisions.Single(d => d.File == "src/features/gen_Plain.rs").Reason.Should().Contain("use declaration");
        decisions.Single(d => d.File == "src/features/mod.rs").Rule.Should().Be("UNREAD");
        decisions.Single(d => d.File == "src/features/mod.rs").Reason.Should().Contain("module declaration");
    }

    [Fact]
    public void a_new_namespace_is_released_with_its_own_private_imports_but_a_hidden_import_into_a_stable_one_is_not()
    {
        //Arrange: as web-sys's WebGPU flag namespaces (gpu_buffer_usage ...).
        using var folder = new TempFolder();
        var fresh = Header + "#[cfg(web_sys_unstable_apis)]\npub mod gpu_flags {\n    #![allow(unused_imports)]\n    #![allow(clippy::all)]\n    use super::super::*;\n    use wasm_bindgen::prelude::*;\n"
            + "    #[cfg(web_sys_unstable_apis)]\n    #[doc = \"The `GPUFlags.MAP_READ` const.\"]\n    pub const MAP_READ: u32 = 1u64 as u32;\n}\n";
        var stable = Header + "pub mod css_parts {\n    #![allow(unused_imports)]\n    use super::super::*;\n    #[cfg(web_sys_unstable_apis)]\n    use wasm_bindgen::prelude::*;\n    pub const ONE: u32 = 1u64 as u32;\n}\n";

        //Act
        var decisions = Decide(folder, MouseEvent(), ("src/features/gen_gpu_flags.rs", fresh), ("src/features/gen_css_parts.rs", stable));

        //Assert
        decisions.Where(d => d.File == "src/features/gen_gpu_flags.rs").Should().HaveCount(2).And.OnlyContain(d => d.Released);
        decisions.Single(d => d.File == "src/features/gen_css_parts.rs").Rule.Should().Be("UNREAD");
    }

    [Fact]
    public void every_line_of_a_file_the_parser_cannot_read_is_kept_as_UNREAD()
    {
        //Arrange
        using var folder = new TempFolder();
        var broken = Header + "#[cfg(web_sys_unstable_apis)]\n#[wasm_bindgen]\nextern \"C\" {\n  pub type Odd;\n}\n";

        //Act
        var decisions = Decide(folder, MouseEvent(), ("src/features/gen_Odd.rs", broken));

        //Assert
        decisions.Single().Rule.Should().Be("UNREAD");
        decisions.Single().File.Should().Be("src/features/gen_Odd.rs");
    }

    [Fact]
    public void a_dictionary_made_new_with_its_impl_blocks_is_released_whole()
    {
        //Arrange
        using var folder = new TempFolder();
        var dictionary = Header + "#[cfg(web_sys_unstable_apis)]\n#[wasm_bindgen]\nextern \"C\" {\n"
            + "    #[wasm_bindgen(extends = \"::js_sys::Object\", js_name = \"WakeOptions\")]\n"
            + "    pub type WakeOptions;\n"
            + "    #[cfg(web_sys_unstable_apis)]\n    #[wasm_bindgen(method, getter = \"kind\")]\n    pub fn get_kind(\n        this: &WakeOptions,\n    ) -> Option<::js_sys::JsString>;\n"
            + "}\n"
            + "#[cfg(web_sys_unstable_apis)]\nimpl WakeOptions {\n"
            + "    pub fn new() -> Self {\n        #[allow(unused_mut)]\n        let mut ret: Self = ::wasm_bindgen::JsCast::unchecked_into(::js_sys::Object::new());\n        ret\n    }\n"
            + "}\n"
            + "#[cfg(web_sys_unstable_apis)]\nimpl Default for WakeOptions {\n    fn default() -> Self {\n        Self::new()\n    }\n}\n";

        //Act
        var decisions = Decide(folder, MouseEvent(), ("src/features/gen_WakeOptions.rs", dictionary));

        //Assert
        decisions.Should().HaveCount(4);
        decisions.Should().OnlyContain(d => d.Released);
        decisions.Select(d => d.Description).Should().Contain("impl Default for WakeOptions");
    }
}
