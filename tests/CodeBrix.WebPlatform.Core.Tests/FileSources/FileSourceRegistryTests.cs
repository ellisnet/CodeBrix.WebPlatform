using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.FileSources;
using CodeBrix.WebPlatform.Core.Mapping;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.Core.Tests.FileSources;

public class FileSourceRegistryTests
{
    private static FileSourceRegistry From(params WireFileSourceAttribute[] declarations)
        => FileSourceRegistry.FromDeclarations(declarations, "MyBackend");

    [Fact]
    public void FromAssembly_makes_one_source_per_line_of_the_assembly_ordered_by_name()
    {
        //Act
        var registry = FileSourceRegistry.FromAssembly(typeof(FileSourceRegistryTests).Assembly);

        //Assert
        registry.Sources.Select(s => s.Name).Should().Equal("memory", "private-files");
        var open = registry.Find("memory");
        open.Source.Should().BeOfType<MemoryFileSource>();
        open.Access.Should().Be(FileSourceAccess.AllowAnonymous);
        open.RequiresSignIn.Should().BeFalse();
        open.Policy.Should().BeNull();
        open.Path.Should().Be("/api/file-sources/memory");
        var closed = registry.Find("private-files");
        closed.RequiresSignIn.Should().BeTrue();
        closed.Policy.Should().Be("staff");
        closed.Source.Should().NotBeSameAs(open.Source);
    }

    [Fact]
    public void FromAssembly_of_an_assembly_without_lines_is_empty()
        => FileSourceRegistry.FromAssembly(typeof(FileSourceRegistry).Assembly).Sources.Should().BeEmpty();

    [Fact]
    public void FromAssembly_refuses_null()
    {
        //Act
        Action act = () => FileSourceRegistry.FromAssembly(null);

        //Assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Find_gives_null_for_a_name_that_is_not_registered()
    {
        //Arrange
        var registry = From(new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous));

        //Act
        var found = registry.Find("Memory");

        //Assert
        found.Should().BeNull();
        registry.Find(null).Should().BeNull();
    }

    [Fact]
    public async Task a_registered_source_opens_its_files_and_finds_them_by_the_default_lookup()
    {
        //Arrange
        var source = From(new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous)).Find("memory").Source;

        //Act
        var file = source.FindFile("folder/second.txt");
        await using var stream = await source.OpenReadAsync("hello.txt", TestContext.Current.CancellationToken);

        //Assert
        file.ETag.Should().Be("\"second\"");
        source.FindFile("FOLDER/second.txt").Should().BeNull();
        source.FindFile(null).Should().BeNull();
        stream.CanSeek.Should().BeTrue();
        stream.Length.Should().Be(MemoryFileSource.Hello.Length);
    }

    [Theory]
    [InlineData(typeof(NotAFileSource), "does not implement CodeBrix.WebPlatform.Core.FileSources.IFileSource")]
    [InlineData(typeof(AbstractFileSource), "must be a class that is not abstract")]
    [InlineData(typeof(IFileSource), "must be a class that is not abstract")]
    [InlineData(typeof(FolderFileSource), "no public constructor without parameters")]
    [InlineData(typeof(GenericFileSource<>), "must not be generic")]
    [InlineData(typeof(GenericFileSource<int>), "must not be generic")]
    [InlineData(null, "names no type")]
    public void a_type_the_platform_cannot_make_and_use_is_refused_with_what_to_do(Type type, string problem)
    {
        //Act
        Action act = () => From(new WireFileSourceAttribute(type, FileSourceAccess.AllowAnonymous) { Name = "art" });

        //Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("The file sources the backend MyBackend declares ([assembly: WireFileSource]) cannot be used:*" + problem + "*");
    }

    [Fact]
    public void a_constructor_that_fails_is_reported_with_its_exception()
    {
        //Act
        Action act = () => From(new WireFileSourceAttribute(typeof(FailingFileSource), FileSourceAccess.AllowAnonymous));

        //Assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain("FailingFileSource: its constructor failed (IOException: The art folder is missing.)");
        exception.InnerException.Should().BeOfType<IOException>();
    }

    [Theory]
    [InlineData("Art", "lowercase letters")]
    [InlineData("client", "reserved")]
    [InlineData("1art", "must start with a letter")]
    public void a_name_that_breaks_a_rule_is_refused(string name, string problem)
    {
        //Act
        Action act = () => From(new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous) { Name = name });

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*" + problem + "*");
    }

    [Fact]
    public void two_sources_of_one_name_are_refused()
    {
        //Act
        Action act = () => From(
            new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous),
            new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.Authorize));

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*two file sources are named 'memory'*");
    }

    [Theory]
    [InlineData(0, null, "not a FileSourceAccess value")]
    [InlineData(3, null, "not a FileSourceAccess value")]
    [InlineData(1, "staff", "Policy needs FileSourceAccess.Authorize")]
    [InlineData(2, " ", "Policy needs FileSourceAccess.Authorize and a policy name that is not blank")]
    public void who_may_call_must_be_declared_and_a_policy_only_with_authorize(int access, string policy, string problem)
    {
        //Act
        Action act = () => From(new WireFileSourceAttribute(typeof(MemoryFileSource), (FileSourceAccess)access) { Policy = policy });

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*" + problem + "*");
    }

    [Fact]
    public void every_problem_is_reported_at_once()
    {
        //Act
        Action act = () => From(
            new WireFileSourceAttribute(typeof(NotAFileSource), FileSourceAccess.AllowAnonymous),
            new WireFileSourceAttribute(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous) { Name = "Bad" },
            new WireFileSourceAttribute(typeof(FailingFileSource), FileSourceAccess.AllowAnonymous));

        //Assert
        var message = act.Should().Throw<InvalidOperationException>().Which.Message;
        message.Split('\n').Count(l => l.TrimStart().StartsWith("- ", StringComparison.Ordinal)).Should().Be(3);
    }

    [Fact]
    public void the_registry_refuses_two_sources_of_one_name_and_a_null_entry()
    {
        //Arrange
        var source = new RegisteredFileSource("art", new MemoryFileSource(), FileSourceAccess.AllowAnonymous);

        //Act
        Action twice = () => new FileSourceRegistry(new[] { source, source });
        Action withNull = () => new FileSourceRegistry(new RegisteredFileSource[] { null });

        //Assert
        twice.Should().Throw<ArgumentException>().WithMessage("*'art'*");
        withNull.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void a_registered_source_checks_its_name_access_and_policy()
    {
        //Arrange
        var source = new MemoryFileSource();

        //Act
        Action badName = () => new RegisteredFileSource("Art", source, FileSourceAccess.AllowAnonymous);
        Action noSource = () => new RegisteredFileSource("art", null, FileSourceAccess.AllowAnonymous);
        Action badAccess = () => new RegisteredFileSource("art", source, (FileSourceAccess)7);
        Action policyWithoutSignIn = () => new RegisteredFileSource("art", source, FileSourceAccess.AllowAnonymous, "staff");

        //Assert
        badName.Should().Throw<ArgumentException>().WithParameterName("name");
        noSource.Should().Throw<ArgumentNullException>();
        badAccess.Should().Throw<ArgumentException>().WithParameterName("access");
        policyWithoutSignIn.Should().Throw<ArgumentException>().WithParameterName("policy");
        new RegisteredFileSource("art", source, FileSourceAccess.Authorize, "staff").ToString().Should().Contain("policy staff");
    }
}
