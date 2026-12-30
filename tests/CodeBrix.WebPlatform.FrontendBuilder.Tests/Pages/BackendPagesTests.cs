using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Pages;

/// <summary>
/// The page-list program for real: started, as a build starts it, from beside this test program,
/// against built sample backends.
/// </summary>
public class BackendPagesTests
{
    private static Task<BackendPages> Ask(string assembly, string behaviour = null, TextWriter output = null, TimeSpan? timeLimit = null, string workingDirectory = null, CancellationToken? cancellationToken = null)
        => BackendPages.AskAsync(new ProcessRunner(output), AppContext.BaseDirectory, assembly, workingDirectory ?? Path.GetDirectoryName(assembly), timeLimit ?? TimeSpan.FromMinutes(2),
            behaviour == null ? null : PagesBackend.Behaving(behaviour), cancellationToken ?? TestContext.Current.CancellationToken);

    private static async Task<string> FailureOf(string behaviour, TimeSpan? timeLimit = null)
    {
        Func<Task> act = () => Ask(PagesBackend.Assembly, behaviour, timeLimit: timeLimit);
        return (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message;
    }

    private static List<string> AnswerFolders() => Directory.GetDirectories(Path.GetTempPath(), $"{PageListProgram.WorkFolderPrefix}{Environment.ProcessId}-*").ToList();

    [Fact]
    public async Task AskAsync_gives_the_pages_of_the_backend_and_of_the_library_it_uses_exactly_as_they_were_returned()
    {
        //Arrange
        using var folder = new TempFolder();
        var output = new StringWriter();

        //Act
        using var pages = await Ask(PagesBackend.Assembly, output: output, workingDirectory: folder.Path);

        //Assert
        pages.Answer.Classes.Should().Equal(PagesBackend.PagesClass, PagesBackend.LibraryPagesClass);
        pages.Answer.PassedOver.Should().Equal("CodeBrix.WebPlatform.PageList.Tests.SampleBackend.PagesBase is passed over: it is abstract");
        pages.Answer.ReadPages().Should().Equal(
            new ReturnedPage("/words/one", new DateTimeOffset(2026, 3, 4, 5, 6, 7, 89, TimeSpan.FromHours(-7))),
            new ReturnedPage("/words/caf%C3%A9%20au%20lait"),
            new ReturnedPage(null),
            new ReturnedPage("/line\nbreak\t\"quoted\" \0 𒀭", DateTimeOffset.MaxValue),
            new ReturnedPage(string.Empty),
            new ReturnedPage("/sources/first"),
            new ReturnedPage("/sources/second"));
        pages.Answer.ReadPages().First().LastChanged.Value.Offset.Should().Be(TimeSpan.FromHours(-7));
        var lines = output.ToString().Split(Environment.NewLine);
        lines.Should().Contain("    /words/from-the-console", "what the class writes is shown, and is no page");
        lines.Should().Contain("    base: " + PagesBackend.Folder + Path.DirectorySeparatorChar);
        lines.Should().Contain("    current: " + folder.RealPath);
        lines.Should().Contain("    entry: CodeBrix.WebPlatform.PageList.Tests.SampleBackend");
        output.ToString().Should().NotContain("THE BACKEND WAS STARTED");
    }

    [Fact]
    public async Task AskAsync_gives_nothing_for_a_backend_without_a_class()
    {
        //Act
        using var pages = await Ask(PagesBackend.WithoutPagesAssembly);

        //Assert
        pages.Answer.IsComplete.Should().BeTrue();
        pages.Answer.Classes.Should().BeEmpty();
        pages.Answer.PassedOver.Should().BeEmpty();
        pages.Answer.ReadPages().Should().BeEmpty();
    }

    [Fact]
    public async Task AskAsync_gives_a_long_list_and_removes_its_folder_when_disposed()
    {
        //Act
        List<string> folders;
        using (var pages = await Ask(PagesBackend.Assembly, "many"))
        {
            folders = AnswerFolders();
            pages.Answer.ReadPages().Count(p => p.Address.StartsWith("/words/", StringComparison.Ordinal)).Should().Be(60000);
        }

        //Assert
        folders.Should().NotBeEmpty();
        //Another class of tests may be asking at the same time, in this process too: its folder goes when it is done.
        var remaining = Stopwatch.StartNew();
        while (AnswerFolders().Intersect(folders).Any() && remaining.Elapsed < TimeSpan.FromMinutes(1))
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        AnswerFolders().Should().NotContain(folders);
    }

    [Theory]
    [InlineData("throw", " failed in ListPages:|    System.InvalidOperationException: The database is not there.|    System.TimeoutException: Nobody answered.|SitePages.ListPages()")]
    [InlineData("late", " failed while its pages were read:|    System.FormatException: The second word cannot be read.")]
    [InlineData("constructor", " could not be made: its constructor failed:|    System.IO.FileNotFoundException: The words are not there.")]
    [InlineData("null", "ListPages of the class ")]
    public async Task AskAsync_stops_with_the_failure_of_the_class_and_not_with_the_programs_own(string behaviour, string expected)
    {
        //Act
        var message = await FailureOf(behaviour);

        //Assert
        message.Should().StartWith("The site's pages could not be listed. ").And.Contain(PagesBackend.PagesClass);
        foreach (var part in expected.Split('|'))
        {
            message.Should().Contain(part);
        }

        message.Should().NotContain("CodeBrix.WebPlatform.PageList.PageLister").And.NotContain("System.Reflection");
    }

    [Fact]
    public async Task AskAsync_says_so_when_the_class_ends_the_process()
    {
        //Act
        var message = await FailureOf("exit");

        //Assert
        message.Should().Contain("ended before it was done (exit code 3), in the class " + PagesBackend.PagesClass).And.EndWith("    Good bye.");
    }

    [Fact]
    public async Task AskAsync_stops_a_class_that_never_ends_and_names_it()
    {
        //Act
        var watch = Stopwatch.StartNew();
        var message = await FailureOf("hang", TimeSpan.FromSeconds(4));

        //Assert
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(60));
        message.Should().StartWith($"Listing the site's pages took longer than 00:00:04 and was stopped; it was in the class {PagesBackend.PagesClass}.").And.Contain("PlatformFrontendOptions.SitePagesTimeLimit");
    }

    [Fact]
    public async Task AskAsync_ends_as_cancelled_when_the_build_is()
    {
        //Arrange
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(1));

        //Act
        Func<Task> act = () => Ask(PagesBackend.Assembly, "hang", cancellationToken: source.Token);

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task AskAsync_says_what_to_do_when_something_is_missing()
    {
        //Arrange
        using var folder = new TempFolder();
        var library = folder.Write("backend/Library.dll", string.Empty);
        var runner = new ProcessRunner(null);

        //Act
        Func<Task> noBackend = () => Ask(folder.Combine("backend/Missing.dll"));
        Func<Task> noConfiguration = () => Ask(library);
        Func<Task> noProgram = () => BackendPages.AskAsync(runner, folder.Path, library, folder.Path, TimeSpan.FromMinutes(1), null, TestContext.Current.CancellationToken);

        //Assert
        (await noBackend.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("Missing.dll' does not exist. Build the backend first, or name its project in PlatformFrontendOptions.BackendProjectPath");
        (await noConfiguration.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("Library.runtimeconfig.json' does not exist, so 'Library.dll' is not a program that can be started.");
        (await noProgram.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("The page-list program is not beside the build program").And.Contain(PageListProgram.FolderName);
    }

    [Fact]
    public async Task AskAsync_shows_what_the_dotnet_host_says_of_a_backend_it_cannot_start()
    {
        //Arrange
        using var folder = new TempFolder();
        var assembly = folder.Write("Future.dll", string.Empty);
        folder.Write("Future.runtimeconfig.json", """{"runtimeOptions":{"tfm":"net99.0","framework":{"name":"Microsoft.NETCore.App","version":"99.0.0"}}}""");

        //Act
        Func<Task> act = () => Ask(assembly);

        //Assert
        (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message.Should().Contain("The backend must be able to start on this machine, with the .NET runtime it is built for").And.Contain("99.0.0");
    }

    /// <summary>
    /// The dependency file is what makes .NET settle the versions of the assemblies as for the
    /// running backend: without it, a backend that brings a newer version of an assembly .NET has
    /// itself could not be loaded.
    /// </summary>
    [Fact]
    public void GetArguments_starts_the_program_with_the_backends_runtime_configuration_and_dependency_file()
        => PageListProgram.GetArguments(AppContext.BaseDirectory, PagesBackend.Assembly, "pages.bin").Should().Equal(
            "exec",
            "--runtimeconfig", Path.ChangeExtension(PagesBackend.Assembly, ".runtimeconfig.json"),
            "--depsfile", Path.ChangeExtension(PagesBackend.Assembly, ".deps.json"),
            PageListProgram.GetPath(AppContext.BaseDirectory), PagesBackend.Assembly, "pages.bin");

    [Fact]
    public async Task AskAsync_works_for_a_backend_built_without_a_dependency_file()
    {
        //Arrange
        using var folder = new TempFolder();
        foreach (var file in Directory.EnumerateFiles(PagesBackend.Folder).Where(f => !f.EndsWith(".deps.json", StringComparison.Ordinal)))
        {
            File.Copy(file, folder.Combine(Path.GetFileName(file)));
        }

        //Act
        using var pages = await Ask(folder.Combine(Path.GetFileName(PagesBackend.Assembly)));

        //Assert
        pages.Answer.Classes.Should().Equal(PagesBackend.PagesClass, PagesBackend.LibraryPagesClass);
    }
}
