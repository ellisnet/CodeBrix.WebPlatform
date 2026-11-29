using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

/// <summary>
/// The conditions of platform-specific dependencies, judged for one platform from what rustc
/// prints for it: true, false, or unknown (a name rustc neither prints nor owns, a target
/// feature flags can switch on, a condition that cannot be read) - and unknown counts as
/// "may apply".
/// </summary>
public class CargoTargetPlatformTests
{
    private static readonly CargoTargetPlatform Browser = new(CargoTargetPlatform.WebAssemblyTriple,
        "debug_assertions\npanic=\"abort\"\ntarget_abi=\"\"\ntarget_arch=\"wasm32\"\ntarget_endian=\"little\"\ntarget_env=\"\"\ntarget_family=\"wasm\"\ntarget_feature=\"bulk-memory\"\ntarget_has_atomic=\"32\"\ntarget_os=\"unknown\"\ntarget_pointer_width=\"32\"\ntarget_vendor=\"unknown\"\n");

    private static readonly CargoTargetPlatform Linux = new("x86_64-unknown-linux-gnu",
        "debug_assertions\npanic=\"unwind\"\ntarget_arch=\"x86_64\"\ntarget_env=\"gnu\"\ntarget_family=\"unix\"\ntarget_feature=\"sse2\"\ntarget_os=\"linux\"\ntarget_pointer_width=\"64\"\ntarget_vendor=\"unknown\"\nunix\n");

    [Theory]
    [InlineData(null, true)]
    [InlineData("cfg(windows)", false)]
    [InlineData("cfg(unix)", false)]
    [InlineData("cfg(target_os = \"windows\")", false)]
    [InlineData("cfg(target_arch = \"wasm32\")", true)]
    [InlineData("cfg(all(target_arch = \"wasm32\", target_os = \"unknown\"))", true)]
    [InlineData("cfg(not(target_arch = \"wasm32\"))", false)]
    [InlineData("cfg(any(windows, target_family = \"wasm\"))", true)]
    [InlineData("cfg(all())", true)]
    [InlineData("cfg(any())", false)]
    [InlineData("wasm32-unknown-unknown", true)]
    [InlineData("x86_64-pc-windows-msvc", false)]
    [InlineData("cfg(getrandom_backend = \"wasm_js\")", null)]
    [InlineData("cfg(not(web_sys_unstable_apis))", null)]
    [InlineData("cfg(all(windows, getrandom_backend = \"wasm_js\"))", false)]
    [InlineData("cfg(any(windows, getrandom_backend = \"wasm_js\"))", null)]
    [InlineData("cfg(target_feature = \"atomics\")", null)]
    [InlineData("cfg(target_feature = \"bulk-memory\")", true)]
    [InlineData("cfg(all(target_arch = \"wasm32\"", null)]
    [InlineData("cfg(true)", true)]
    public void Applies_judges_a_condition_for_the_browser(string condition, bool? expected)
    {
        //Act
        var result = Browser.Applies(condition);

        //Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("cfg(unix)", true)]
    [InlineData("cfg(windows)", false)]
    [InlineData("cfg(target_os = \"linux\")", true)]
    [InlineData("cfg(not(any(target_os = \"macos\", target_os = \"ios\")))", true)]
    [InlineData("x86_64-unknown-linux-gnu", true)]
    public void Applies_judges_a_condition_for_the_build_machine(string condition, bool? expected)
    {
        //Act
        var result = Linux.Applies(condition);

        //Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void MayApply_is_false_only_for_a_condition_that_surely_does_not_hold()
    {
        //Assert
        Browser.MayApply("cfg(windows)").Should().BeFalse();
        Browser.MayApply("cfg(getrandom_backend = \"wasm_js\")").Should().BeTrue();
        Browser.MayApply("cfg(garbled").Should().BeTrue();
    }
}
