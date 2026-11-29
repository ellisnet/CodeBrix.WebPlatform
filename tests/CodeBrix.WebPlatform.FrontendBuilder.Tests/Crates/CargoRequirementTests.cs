using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

public class CargoRequirementTests
{
    [Theory]
    [InlineData("1", "1.0.154", true)]
    [InlineData("1", "2.0.0", false)]
    [InlineData("^1", "1.0.0", true)]
    [InlineData("^1", "2.0.119", false)]
    [InlineData("0.3", "0.3.107", true)]
    [InlineData("0.3", "0.4.0", false)]
    [InlineData("^0.3.108", "0.3.107", false)]
    [InlineData("^0.2.37", "0.2.130", true)]
    [InlineData("0.0.3", "0.0.4", false)]
    [InlineData("=1.0.140", "1.0.154", false)]
    [InlineData("=1.0.140", "1.0.140", true)]
    [InlineData("=0.2.130", "0.2.130", true)]
    [InlineData("~2.1", "2.1.9", true)]
    [InlineData("~2.1", "2.2.0", false)]
    [InlineData(">=1.2, <2", "1.9.0", true)]
    [InlineData(">=1.2, <2", "2.0.0", false)]
    [InlineData("<=1.2", "1.2.7", true)]
    [InlineData(">1", "1.9.0", false)]
    [InlineData(">1", "2.0.0", true)]
    [InlineData("1.*", "1.4.0", true)]
    [InlineData("*", "9.9.9", true)]
    [InlineData("1", "1.1.0-beta.1", false)]
    [InlineData("^0.8.0-alpha.0", "0.8.0-alpha.0", true)]
    public void Matches_reads_a_requirement_as_cargo_does(string requirement, string version, bool expected)
        => CargoRequirement.Matches(requirement, version).Should().Be(expected);

    [Fact]
    public void Sort_puts_versions_in_cargos_order()
        => CargoRequirement.Sort(new[] { "3.0.10", "2.0.119", "2.0.9", "1.0.0-rc.1", "1.0.0" }).Should().Equal("1.0.0-rc.1", "1.0.0", "2.0.9", "2.0.119", "3.0.10");
}
