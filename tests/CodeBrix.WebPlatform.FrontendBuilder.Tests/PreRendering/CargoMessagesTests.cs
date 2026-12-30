using CodeBrix.WebPlatform.FrontendBuilder.PreRendering;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.PreRendering;

public class CargoMessagesTests
{
    private const string Output = """
           Compiling site v0.1.0 (/site)
        {"reason":"compiler-artifact","target":{"kind":["lib"],"name":"serde"},"executable":null}
        {"reason":"compiler-message","target":{"name":"site"},"message":{"level":"warning","rendered":"warning: unused\n --> src/main.rs:1:1\n\n","spans":[{}]}}
        {"reason":"compiler-message","target":{"name":"site"},"message":{"level":"warning","rendered":"warning: unused\n --> src/main.rs:1:1\n\n","spans":[{}]}}
        {"reason":"compiler-message","target":{"name":"site"},"message":{"level":"warning","rendered":"warning: 1 warning emitted\n\n","spans":[]}}
        {"reason":"compiler-message","target":{"name":"site"},"message":{"level":"error","rendered":"error[E0433]: missing\n","spans":[{}]}}
        {"reason":"compiler-message","target":{"name":"site"},"message":{"level":"note","rendered":"note: x\n","spans":[]}}
        {"reason":"compiler-artifact","target":{"kind":["bin"],"name":"site"},"executable":"/site/target/codebrix-prerender/site"}
        {"reason":"build-finished","success":true}
        {a build script's own line}
        {"another":"object"}
        error: could not compile `site`
        """;

    [Fact]
    public void Read_takes_cargos_messages_from_among_the_other_lines()
    {
        //Act
        var messages = CargoMessages.Read(Output);

        //Assert
        messages.Warnings.Should().Equal("warning: unused\n --> src/main.rs:1:1");
        messages.Errors.Should().Equal("error[E0433]: missing");
        messages.Programs.Keys.Should().Equal("site");
        messages.Programs["site"].Should().Be("/site/target/codebrix-prerender/site");
        messages.OtherOutput.Split('\n').Should().Equal("   Compiling site v0.1.0 (/site)", "{a build script's own line}", "{\"another\":\"object\"}", "error: could not compile `site`");
    }

    [Fact]
    public void Read_of_nothing_is_empty()
        => CargoMessages.Read(null).Programs.Should().BeEmpty();
}
