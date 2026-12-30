using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.PreRendering;

/// <summary>
/// The prerendering step for a site with a root application and the application "sales", with
/// stand-ins in the place of cargo, dx, the frontends' programs and the backend; the real ones are
/// in <see cref="PlatformFrontendDxBuildTests"/> and <see cref="PreRenderBackendTests"/>.
/// </summary>
public class PreRenderStepTests
{
    /// <summary>A backend that notes when it is started and stopped.</summary>
    private sealed class Backend : IPreRenderBackend
    {
        private readonly World _world;
        private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Backend(World world)
        {
            _world = world;
        }

        public string Address => "http://127.0.0.1:5";

        public Task Ended => _ended.Task;

        public bool Answers { get; set; } = true;

        public string LastOutput => "    the backend's last words";

        public Task<bool> AnswersAsync(CancellationToken cancellationToken) => Task.FromResult(Answers);

        public void End() => _ended.TrySetResult();

        public ValueTask DisposeAsync()
        {
            _world.Note("backend stopped");
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>The site and its stand-ins.</summary>
    private sealed class World : IDisposable
    {
        private readonly TempFolder _folder = new();
        private readonly List<string> _events = new();
        private int _running;

        public World()
        {
            var options = new PlatformFrontendOptions { PreRender = true };
            foreach (var name in new[] { "app", "sales" })
            {
                options.Applications.Add(new FrontendApplicationOptions { Name = name == "app" ? null : name, FrontendDirectory = _folder.Combine(name) });
                _folder.Write($"{name}/target/debug/{name}-frontend", "program");
                _folder.Write($"{name}/dx/index.html", "index of " + name);
                _folder.Write((name == "app" ? "built/" : "built/sales/") + "index.html", "index of " + name);
            }

            Plans = ApplicationPlan.Create(options);
            TheBackend = new Backend(this);
        }

        public IReadOnlyList<ApplicationPlan> Plans { get; }

        public Backend TheBackend { get; }

        public List<string> Output { get; } = new();

        public string Built => _folder.Combine("built");

        /// <summary>What the program answers for an address of the site: a code, or null for a page that is drawn.</summary>
        public Func<string, string> Outcome { get; set; } = _ => null;

        public Func<string, CancellationToken, Task> WhileDrawing { get; set; } = (_, _) => Task.CompletedTask;

        public ProcessResult Cargo { get; set; }

        public ProcessResult Dx { get; set; } = new();

        public ProcessResult Started { get; set; } = new() { ExitCode = 2, Output = "This program is a frontend compiled for the machine that builds the site. --page is missing." };

        public Exception BackendFailure { get; set; }

        public int PagesAtOnce { get; set; } = 4;

        public int MostAtOnce { get; private set; }

        public List<(string Program, IReadOnlyList<string> Arguments, string Directory, IReadOnlyDictionary<string, string> Environment)> Runs { get; } = new();

        /// <summary>What happened, in order; the drawing of all pages of an application is one entry.</summary>
        public IReadOnlyList<string> Events
        {
            get
            {
                lock (_events)
                {
                    return _events.ToArray();
                }
            }
        }

        public void Note(string what)
        {
            lock (_events)
            {
                if (_events.LastOrDefault() != what)
                {
                    _events.Add(what);
                }
            }
        }

        public PreRenderApplication Application(string name, params string[] addresses)
        {
            var plan = Plans.Single(p => p.Application.Name == name);
            return new PreRenderApplication(plan, name + "-frontend", _folder.Combine(name + "/dx"), addresses.Select(a => new FrontendPage(plan.Application, a, true, true, null)).ToArray(), new[] { "warning: known" });
        }

        public Task<PreRenderStep> Prepare(params PreRenderApplication[] applications) => Prepare(TestContext.Current.CancellationToken, applications);

        public Task<PreRenderStep> Prepare(CancellationToken token, params PreRenderApplication[] applications)
            => PreRenderStep.PrepareAsync(applications, new PreRenderTools
            {
                Run = Run,
                StartBackend = _ =>
                {
                    Note("backend started");
                    return BackendFailure == null ? Task.FromResult<IPreRenderBackend>(TheBackend) : Task.FromException<IPreRenderBackend>(BackendFailure);
                },
                DxPath = "dx",
                DxEnvironment = _ => new Dictionary<string, string> { ["DX"] = "1" },
                PagesAtOnce = PagesAtOnce,
                PageTimeLimit = TimeSpan.FromSeconds(7),
                Say = line =>
                {
                    lock (Output)
                    {
                        Output.Add(line);
                    }
                },
            }, token);

        public async Task<IReadOnlyDictionary<ApplicationPlan, FrontendPreRenderingResult>> Build(params PreRenderApplication[] applications)
        {
            using var step = await Prepare(applications);
            return Write(step, applications);
        }

        public IReadOnlyDictionary<ApplicationPlan, FrontendPreRenderingResult> Write(PreRenderStep step, params PreRenderApplication[] applications)
            => step.Write(Built, Plans.Where(p => applications.All(a => a.Plan != p)), FrontendCompression.BrotliAndGzip, new HashSet<string> { ".html", ".txt" }, TestContext.Current.CancellationToken);

        public string Place(string path) => _folder.Combine(path);

        public string Document(string name, string addressInApplication) => Path.Combine(Built, PreRenderedPages.GetFile(Plans.Single(p => p.Application.Name == name).Application, addressInApplication));

        public string[] WorkFolders() => new[] { "app", "sales" }.SelectMany(n => Directory.GetDirectories(_folder.Combine(n + "/target"), PreRenderStep.WorkFolderPrefix + "*")).ToArray();

        public void Dispose() => _folder.Dispose();

        private async Task<ProcessResult> Run(string program, IReadOnlyList<string> arguments, string directory, IReadOnlyDictionary<string, string> environment, CancellationToken token)
        {
            lock (Runs)
            {
                Runs.Add((program, arguments, directory, environment));
            }

            if (program == "cargo")
            {
                Note("cargo " + Path.GetFileName(directory));
                var name = Path.GetFileName(directory);
                return Cargo ?? new ProcessResult
                {
                    Output = JsonSerializer.Serialize(new { reason = "compiler-artifact", target = new { name = name + "-frontend" }, executable = Path.Combine(directory, "target", "debug", name + "-frontend") }) + "\n"
                        + string.Join('\n', new[] { "warning: known", "warning: only here" }.Select(w => JsonSerializer.Serialize(new { reason = "compiler-message", message = new { level = "warning", rendered = w + "\n", spans = new[] { 1 } } }))),
                };
            }

            if (program == "dx")
            {
                Note("dx " + arguments[1]);
                return Dx;
            }

            if (arguments.Count == 0)
            {
                Note("asked what it is");
                return Started;
            }

            var given = arguments.Chunk(2).ToDictionary(p => p[0], p => p[1]);
            var address = given.GetValueOrDefault("--base-path") + (given["--page"] == "/" && given.ContainsKey("--base-path") ? string.Empty : given["--page"]);
            Note("pages");
            var running = Interlocked.Increment(ref _running);
            lock (_events)
            {
                MostAtOnce = Math.Max(MostAtOnce, running);
            }

            try
            {
                await WhileDrawing(address, token);
                token.ThrowIfCancellationRequested();
                var code = Outcome(address);
                if (code == "crash")
                {
                    return new ProcessResult { ExitCode = 134, Output = "stack overflow" };
                }

                if (code == null)
                {
                    await File.WriteAllTextAsync(given["--document"], File.ReadAllText(given["--index-html"]) + " with " + address + new string('.', 200), token);
                }

                var outcome = code == null ? "prerendered" : code.StartsWith('!') ? "failed" : "skipped";
                var reasons = code == null ? Array.Empty<object>() : new object[] { new { code = code.TrimStart('!'), text = $"The page {address} has {code.TrimStart('!')}." } };
                await File.WriteAllTextAsync(given["--report"], JsonSerializer.Serialize(new { format = 1, outcome, page = address, reasons, documentBytes = 100, nodes = 1, answers = 0, answersBytes = 0 }), token);
                return new ProcessResult();
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }
    }

    private static async Task<string> FailureOf(Func<Task> act) => (await act.Should().ThrowAsync<FrontendBuildException>()).Which.Message;

    [Fact]
    public async Task the_frontends_are_compiled_before_the_backend_is_started_once_for_all_of_them()
    {
        //Arrange
        using var world = new World();

        //Act
        await world.Build(world.Application("app", "/"), world.Application("sales", "/sales"));

        //Assert
        world.Events.Should().Equal("cargo app", "dx assets", "asked what it is", "cargo sales", "dx assets", "asked what it is", "backend started", "pages", "backend stopped");
    }

    [Fact]
    public async Task the_programs_are_run_as_their_contract_says()
    {
        //Arrange
        using var world = new World();

        //Act
        await world.Build(world.Application("app", "/a%20b"), world.Application("sales", "/sales", "/sales/orders/7"));

        //Assert
        var cargo = world.Runs.Where(r => r.Program == "cargo").ToList();
        string.Join(' ', cargo[0].Arguments).Should().StartWith("build --offline --locked --bin app-frontend --features codebrix-webplatform/prerender --profile codebrix-prerender --config profile.codebrix-prerender.inherits=\"release\" ")
            .And.Contain("--config profile.codebrix-prerender.panic=\"unwind\"").And.Contain("--config profile.codebrix-prerender.strip=\"none\"").And.EndWith("--message-format=json");
        cargo.Select(c => c.Directory).Should().Equal(world.Place("app"), world.Place("sales"));
        cargo.Select(c => c.Environment["DIOXUS_ASSET_ROOT"]).Should().Equal(null, "sales");
        var dx = world.Runs.First(r => r.Program == "dx");
        dx.Arguments.Take(2).Should().Equal("tools", "assets");
        dx.Arguments[2].Should().NotBe(world.Place("app/target/debug/app-frontend"), "dx changes the program, and cargo's own stays as it is");
        dx.Environment["DX"].Should().Be("1");
        var pages = world.Runs.Where(r => r.Arguments.FirstOrDefault() == "--page").ToList();
        pages.Should().HaveCount(3);
        pages.Select(p => p.Environment["CODEBRIX_WEBPLATFORM_PRERENDER_BACKEND"]).Distinct().Should().Equal("http://127.0.0.1:5");
        var root = string.Join(' ', pages[0].Arguments);
        root.Should().StartWith($"--page /a%20b --index-html {world.Place("app/dx/index.html")} --document ").And.EndWith("--limit-seconds 7");
        pages.Skip(1).Select(p => string.Join(' ', p.Arguments.Take(4))).Should().BeEquivalentTo("--page / --base-path /sales", "--page /orders/7 --base-path /sales");
    }

    [Fact]
    public async Task the_documents_go_where_the_backend_looks_for_them_with_their_copies_and_the_list()
    {
        //Arrange
        using var world = new World();
        world.Outcome = a => a == "/b" ? "html" : null;

        //Act
        var results = await world.Build(world.Application("app", "/", "/b", "/c"), world.Application("sales", "/sales", "/sales/orders/7"));

        //Assert
        File.ReadAllText(world.Document("app", "/")).Should().StartWith("index of app with /.");
        File.ReadAllText(world.Document("sales", "/orders/7")).Should().StartWith("index of sales with /sales/orders/7.");
        File.Exists(world.Document("app", "/b")).Should().BeFalse();
        new[] { ".br", ".gz" }.All(s => File.Exists(world.Document("app", "/c") + s) && File.Exists(world.Document("sales", "/") + s)).Should().BeTrue();
        File.ReadAllText(Path.Combine(world.Built, "_codebrix-prerendered/pages.txt")).Should().Be("/\n/c\n");
        File.ReadAllText(Path.Combine(world.Built, "sales/_codebrix-prerendered/pages.txt")).Should().Be("/sales\n/sales/orders/7\n");
        Directory.GetFiles(Path.Combine(world.Built, "_codebrix-prerendered")).Should().HaveCount(7, "two documents, their copies and the list, which has none");
        var app = results[world.Plans[0]];
        app.Pages.Should().Equal("/", "/c");
        app.SkippedPages.Select(p => p.ToString()).Should().Equal("/b (html)");
        app.SkippedPages[0].Reasons.Should().Equal(new FrontendSkipReason("html", "The page /b has html."));
        app.DocumentBytes.Should().Be(200);
        app.ListFile.Should().Be(Path.Combine(world.Built, "_codebrix-prerendered", "pages.txt"));
        app.Compression.Files.Should().HaveCount(2);
        world.WorkFolders().Should().BeEmpty();
    }

    [Fact]
    public async Task nothing_is_written_into_the_built_frontend_before_its_applications_are_there()
    {
        //Arrange
        using var world = new World();
        var application = world.Application("app", "/");

        //Act
        using var step = await world.Prepare(application);
        var before = Directory.Exists(Path.Combine(world.Built, PreRenderedPages.FolderName));
        world.Write(step, application);

        //Assert
        before.Should().BeFalse();
        File.Exists(world.Document("app", "/")).Should().BeTrue();
        world.Events.Last().Should().Be("backend stopped");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task as_many_pages_are_drawn_at_once_as_asked_and_no_more(int atOnce)
    {
        //Arrange
        using var world = new World { PagesAtOnce = atOnce };
        var waiting = 0;
        var together = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        world.WhileDrawing = async (_, token) =>
        {
            if (Interlocked.Increment(ref waiting) >= atOnce)
            {
                together.TrySetResult();
            }

            await together.Task.WaitAsync(token);
        };

        //Act
        var results = await world.Build(world.Application("app", Enumerable.Range(0, 20).Select(i => "/p/" + i).ToArray()));

        //Assert
        world.MostAtOnce.Should().Be(atOnce);
        results[world.Plans[0]].Pages.Should().Equal(Enumerable.Range(0, 20).Select(i => "/p/" + i), "the order is the list's, whichever is done first");
    }

    [Fact]
    public async Task an_application_without_pages_is_not_compiled_and_no_backend_is_started()
    {
        //Arrange
        using var world = new World();

        //Act
        var results = await world.Build(world.Application("app"));

        //Assert
        world.Events.Should().BeEmpty();
        results[world.Plans[0]].Pages.Should().BeEmpty();
        results[world.Plans[0]].ListFile.Should().BeNull();
        world.Output.Should().Contain("No page of the root application is to be prerendered.");
    }

    /// <summary>
    /// What is there after every kind of build: a build of one application passes only that one,
    /// and the plans it is not to touch are those with the setting on.
    /// </summary>
    [Fact]
    public async Task the_pages_of_applications_that_are_no_longer_prerendered_are_removed_and_no_others()
    {
        //Arrange
        using var world = new World();
        await world.Build(world.Application("app", "/"), world.Application("sales", "/sales"));

        //Act
        world.Output.Clear();
        var alone = world.Application("app", "/");
        using (var step = await world.Prepare(alone))
        {
            step.Write(world.Built, Array.Empty<ApplicationPlan>(), FrontendCompression.None, Array.Empty<string>(), TestContext.Current.CancellationToken);
        }

        var both = File.Exists(world.Document("app", "/")) && File.Exists(world.Document("sales", "/"));
        using (var debug = await world.Prepare())
        {
            debug.Write(world.Built, world.Plans, FrontendCompression.None, Array.Empty<string>(), TestContext.Current.CancellationToken);
        }

        //Assert
        both.Should().BeTrue("a build of one application leaves the other's pages");
        Directory.GetDirectories(world.Built, PreRenderedPages.FolderName, SearchOption.AllDirectories).Should().BeEmpty();
        File.Exists(Path.Combine(world.Built, "sales/index.html")).Should().BeTrue();
        world.Output.Should().Contain("Removed the prerendered pages an earlier build left of the root application.").And.Contain("Removed the prerendered pages an earlier build left of the frontend application 'sales'.");
    }

    [Fact]
    public async Task a_warning_the_browsers_build_has_not_given_is_reported()
    {
        //Arrange
        using var world = new World();

        //Act
        using var step = await world.Prepare(world.Application("app", "/"));

        //Assert
        step.WarningsOf(world.Plans[0]).Should().Equal("warning: only here");
        step.WarningsOf(world.Plans[1]).Should().BeEmpty();
        world.Output.Should().Contain("    warning: only here").And.NotContain("    warning: known");
    }

    [Fact]
    public async Task a_frontend_that_does_not_compile_for_this_machine_stops_the_build_before_the_backend_is_started()
    {
        //Arrange
        using var world = new World();
        world.Cargo = new ProcessResult { ExitCode = 101, Output = JsonSerializer.Serialize(new { reason = "compiler-message", message = new { level = "error", rendered = "error[E0433]: no `engine`\n --> src/main.rs:3:1\n" } }) + "\nerror: could not compile" };

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", "/")));

        //Assert
        message.Should().StartWith("The pages of the root application cannot be prerendered: it compiles for the browser, but not for this machine.").And.Contain("#[cfg(target_arch = \"wasm32\")]").And.Contain("    error[E0433]: no `engine`").And.Contain("switch PreRender off");
        world.Events.Should().Equal("cargo app");
        world.WorkFolders().Should().BeEmpty();
    }

    [Fact]
    public async Task what_cargo_itself_says_is_shown_when_no_code_is_wrong()
    {
        //Arrange
        using var world = new World();
        world.Cargo = new ProcessResult { ExitCode = 101, Output = "error: the lock file needs to be updated but --locked was passed" };

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", "/")));

        //Assert
        message.Should().Contain("    error: the lock file needs to be updated");
    }

    [Theory]
    [InlineData(101, "thread 'main' panicked at js-sys: cannot call wasm-bindgen imported functions on non-wasm targets")]
    [InlineData(0, "")]
    [InlineData(2, "usage: something else")]
    public async Task an_application_that_starts_dioxus_itself_stops_the_build_with_the_line_to_write(int exitCode, string output)
    {
        //Arrange
        using var world = new World { Started = new ProcessResult { ExitCode = exitCode, Output = output } };

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("sales", "/sales")));

        //Assert
        message.Should().Contain("`codebrix_webplatform::launch(App);` in place of `dioxus::launch(App);`").And.Contain(Path.Combine(world.Place("sales"), "src", "main.rs")).And.Contain(output.Length == 0 ? "(nothing; exit code 0)" : output);
        world.Events.Should().NotContain("backend started");
    }

    [Fact]
    public async Task dx_that_cannot_fill_in_the_assets_stops_the_build()
    {
        //Arrange
        using var world = new World { Dx = new ProcessResult { ExitCode = 1, Output = "no symbols" } };

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", "/")));

        //Assert
        message.Should().Contain("dx could not fill the addresses of the assets").And.Contain("    no symbols");
    }

    [Fact]
    public async Task a_backend_that_does_not_start_stops_the_build()
    {
        //Arrange
        using var world = new World { BackendFailure = new FrontendBuildException("It ended.") };

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", "/")));

        //Assert
        message.Should().Be("It ended.");
        world.Events.Should().NotContain("pages");
        world.WorkFolders().Should().BeEmpty();
    }

    [Fact]
    public async Task what_would_be_the_same_for_every_page_stops_the_build_and_is_said_once()
    {
        //Arrange
        using var world = new World { PagesAtOnce = 2 };
        world.Outcome = a => a == "/p/3" ? "!index_html" : null;

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", Enumerable.Range(0, 500).Select(i => "/p/" + i).ToArray())));

        //Assert
        message.Should().Be("The pages of the root application cannot be prerendered, not one of them: The page /p/3 has index_html." + Environment.NewLine + "The built frontend was not changed. To build without prerendered pages, switch PreRender off for the application.");
        world.Runs.Count(r => r.Arguments.FirstOrDefault() == "--page").Should().BeLessThan(100, "the other pages are not drawn any more");
        world.Events.Last().Should().Be("backend stopped");
        world.WorkFolders().Should().BeEmpty();
    }

    [Fact]
    public async Task a_backend_that_ends_while_pages_are_drawn_stops_the_build_at_once()
    {
        //Arrange
        using var world = new World();
        world.WhileDrawing = async (address, token) =>
        {
            if (address == "/p/2")
            {
                world.TheBackend.End();
            }

            await Task.Delay(Timeout.Infinite, token);
        };

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", "/p/1", "/p/2", "/p/3")));

        //Assert
        message.Should().Contain("The backend ended while the pages of the root application were being prerendered").And.Contain("The built frontend was not changed.").And.Contain("    the backend's last words");
        world.Events.Last().Should().Be("backend stopped");
    }

    [Fact]
    public async Task a_backend_that_no_longer_answers_stops_the_build_although_every_page_only_says_that_its_request_failed()
    {
        //Arrange
        using var world = new World();
        world.TheBackend.Answers = false;
        world.Outcome = _ => "request_failed";

        //Act
        var message = await FailureOf(() => world.Prepare(world.Application("app", "/")));

        //Assert
        message.Should().Contain("The backend stopped answering while the pages of the root application");
    }

    [Fact]
    public async Task a_cancelled_build_stops_the_backend_and_removes_its_folders()
    {
        //Arrange
        using var world = new World();
        using var stop = new CancellationTokenSource();
        world.WhileDrawing = async (_, token) =>
        {
            await stop.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
        };

        //Act
        Func<Task> act = () => world.Prepare(stop.Token, world.Application("app", "/", "/b"));

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        world.Events.Last().Should().Be("backend stopped");
        world.WorkFolders().Should().BeEmpty();
    }

    [Fact]
    public async Task a_program_that_breaks_off_costs_only_its_page()
    {
        //Arrange
        using var world = new World();
        world.Outcome = a => a == "/deep" ? "crash" : null;

        //Act
        var results = await world.Build(world.Application("app", "/", "/deep"));

        //Assert
        var skipped = results[world.Plans[0]].SkippedPages.Single();
        skipped.ToString().Should().Be("/deep (ended)");
        skipped.Reasons[0].Text.Should().Contain("exit code 134").And.Contain("    stack overflow");
    }

    [Fact]
    public async Task skipped_pages_are_reported_by_kind_a_few_of_each_in_words()
    {
        //Arrange
        using var world = new World();
        world.Outcome = a => a.StartsWith("/lost/", StringComparison.Ordinal) ? "not_found" : a == "/styled" ? "inline_style" : null;

        //Act
        await world.Build(world.Application("app", Enumerable.Range(1, 1000).Select(i => "/lost/" + i).Prepend("/styled").Prepend("/").ToArray()));

        //Assert
        world.Output.Single(l => l.StartsWith("Prerendered ", StringComparison.Ordinal)).Should().StartWith("Prerendered 1 of 1002 pages of the root application in ").And.EndWith(" s: 100 bytes of HTML.");
        world.Output.SkipWhile(l => !l.StartsWith("Warning: 1001", StringComparison.Ordinal)).TakeWhile(l => !l.StartsWith("Compressed", StringComparison.Ordinal)).Should().Equal(
            "Warning: 1001 pages are not prerendered. They are served as without prerendering; this changes nothing in a sitemap:",
            "  1 inline_style:",
            "    The page /styled has inline_style.",
            "  1000 not_found:",
            "    The page /lost/1 has not_found.",
            "    The page /lost/2 has not_found.",
            "    The page /lost/3 has not_found.",
            "    ... and 997 more.");
    }

    [Theory]
    [InlineData("request_failed", "a database or another service it needs is not running")]
    [InlineData("never_at_rest", "does not answer the pages' requests in time")]
    [InlineData("password_field", "what every page of the application has in common")]
    [InlineData("panic", "what every page of the application has in common")]
    public async Task when_every_page_fails_in_the_same_way_the_build_says_what_it_most_likely_means_and_succeeds(string code, string meaning)
    {
        //Arrange
        using var world = new World();
        world.Outcome = _ => code;

        //Act
        var results = await world.Build(world.Application("app", "/", "/b"));

        //Assert
        world.Output.Single(l => l.Contains("NOT ONE page", StringComparison.Ordinal)).Should().Contain($"({code})").And.Contain(meaning);
        results[world.Plans[0]].Pages.Should().BeEmpty();
        Directory.Exists(Path.Combine(world.Built, PreRenderedPages.FolderName)).Should().BeFalse();
    }
}
