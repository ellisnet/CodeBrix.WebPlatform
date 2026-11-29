using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates;

/// <summary>
/// The watcher dx serve runs beside it in CrateMode.ApplicationAddsCrates: a change of the
/// frontend's Cargo.toml's CONTENT works the added crates out again, once; nothing else does; a
/// refusal is said and the serve goes on.
/// </summary>
public class AddedCratesWatcherTests
{
    private const string Manifest = "[package]\nname = \"watched\"\nversion = \"0.1.0\"\nedition = \"2021\"\n";

    private static (AddedCratesWatcher Watcher, ConcurrentQueue<string> Said, Func<int> Refreshes) Start(TempFolder folder, Func<Task<string>> refresh, TimeSpan delay)
    {
        var said = new ConcurrentQueue<string>();
        var count = 0;
        var watcher = AddedCratesWatcher.Start(folder.Combine("frontend"), _ =>
        {
            Interlocked.Increment(ref count);
            return refresh();
        }, said.Enqueue, delay, TestContext.Current.CancellationToken);
        return (watcher, said, () => Volatile.Read(ref count));
    }

    [Fact]
    public async Task CheckNowAsync_does_nothing_while_the_content_is_the_one_the_crates_were_worked_out_for()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("frontend/Cargo.toml", Manifest);
        var (watcher, said, refreshes) = Start(folder, () => Task.FromResult("done."), TimeSpan.FromHours(1));
        using var _ = watcher;
        File.SetLastWriteTimeUtc(folder.Combine("frontend/Cargo.toml"), DateTime.UtcNow.AddMinutes(1));

        //Act
        await watcher.CheckNowAsync();

        //Assert
        refreshes().Should().Be(0);
        said.Should().BeEmpty();
    }

    [Fact]
    public async Task CheckNowAsync_works_the_crates_out_again_once_after_the_content_changed()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("frontend/Cargo.toml", Manifest);
        var (watcher, said, refreshes) = Start(folder, () => Task.FromResult("the vendor folder was brought in step."), TimeSpan.FromHours(1));
        using var _ = watcher;
        folder.Write("frontend/Cargo.toml", Manifest + "\n[dependencies]\ntextwrap = \"0.16\"\n");

        //Act
        await watcher.CheckNowAsync();
        await watcher.CheckNowAsync();

        //Assert
        refreshes().Should().Be(1);
        said.Should().Contain("  the vendor folder was brought in step.");
    }

    [Fact]
    public async Task CheckNowAsync_says_a_refusal_and_does_not_throw()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("frontend/Cargo.toml", Manifest);
        var (watcher, said, _) = Start(folder, () => throw new FrontendBuildException("The frontend asks for serde_json =1.0.140, but the platform provides another."), TimeSpan.FromHours(1));
        using var __ = watcher;
        folder.Write("frontend/Cargo.toml", Manifest + "\n[dependencies]\nserde_json = \"=1.0.140\"\n");

        //Act
        await watcher.CheckNowAsync();

        //Assert
        said.Should().Contain("  The frontend asks for serde_json =1.0.140, but the platform provides another.");
        said.Should().Contain(l => l.Contains("dx serve goes on", StringComparison.Ordinal));
    }

    [Fact]
    public async Task a_saved_change_of_the_manifest_is_noticed_without_being_asked()
    {
        //Arrange
        using var folder = new TempFolder();
        folder.Write("frontend/Cargo.toml", Manifest);
        var refreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var (watcher, _, refreshes) = Start(folder, () =>
        {
            refreshed.TrySetResult();
            return Task.FromResult("done.");
        }, TimeSpan.FromMilliseconds(100));
        using var __ = watcher;

        //Act
        folder.Write("frontend/Cargo.toml", Manifest + "\n[dependencies]\ntextwrap = \"0.16\"\n");
        var finished = await Task.WhenAny(refreshed.Task, Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken));
        await watcher.Latest;

        //Assert
        finished.Should().Be(refreshed.Task, "the watcher notices the saved file by itself");
        refreshes().Should().Be(1);
    }
}
