using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.LibGit2;
using CodeBrix.RustTools;
using CodeBrix.RustTools.Projects;
using CodeBrix.RustTools.Toolchain;
using CodeBrix.WebPlatform.BackendMapper;
using CodeBrix.WebPlatform.BackendMapper.Model;
using CodeBrix.WebPlatform.BackendMapper.Rust;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.Crates;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.Core.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;
using CodeBrix.WebPlatform.FrontendBuilder.PreRendering;
using CodeBrix.WebPlatform.FrontendBuilder.Prerequisites;
using CodeBrix.WebPlatform.FrontendBuilder.Routes;
using CodeBrix.WebPlatform.FrontendBuilder.Settings;
using CodeBrix.WebPlatform.FrontendBuilder.SharedCrate;
using CodeBrix.WebPlatform.FrontendBuilder.SiteFiles;
using CodeBrix.WebPlatform.FrontendBuilder.Sizes;
using CodeBrix.WebPlatform.FrontendBuilder.Stylesheet;
using CodeBrix.WebPlatform.FrontendBuilder.Tools;
using CodeBrix.WebPlatform.WasmShrink;

namespace CodeBrix.WebPlatform.FrontendBuilder;

/// <summary>
/// Builds a platform application's frontend: one frontend application, or several that share
/// the backend (<see cref="PlatformFrontendOptions.Applications"/>). A build program creates one
/// with the application's <see cref="PlatformFrontendOptions"/> and calls, in this order:
/// <list type="number">
/// <item><see cref="CheckPrerequisitesAsync"/> - what is missing on this machine, and how to fix it;</item>
/// <item><see cref="MaterializeAsync"/> - writes the client code generated from the backend, the
/// shared Rust crate and the crates into every frontend, after which plain
/// <c>cargo check/test/build</c> works there;</item>
/// <item><see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> - the servable
/// site of every application (or <see cref="BuildAsync(string, FrontendConfiguration, string, CancellationToken)"/>
/// for one), copied into the backend project's <c>frontend-built</c> folder, or
/// <see cref="ServeAsync(string, CancellationToken)"/> - <c>dx serve</c> with hot reload for one.</item>
/// </list>
/// The folder layout of a frontend is fixed (see <see cref="PlatformFrontendOptions"/>), and every
/// folder the build owns holds a <c>.gitignore</c> the build writes, so that git ignores the
/// build's output without a rule of the developer's.
/// A package that brings Rust crates of its own is registered by the build program before
/// <see cref="MaterializeAsync"/> (<see cref="CrateBundles.Register(CrateBundle)"/>, usually
/// through a call the package offers). Nothing is ever installed. Every failure is a
/// <see cref="FrontendBuildException"/> whose message says what to do.
/// </summary>
public sealed class PlatformFrontend
{
    /// <summary>The text in dx's output that says wasm-opt ran and failed.</summary>
    internal const string ShrinkFailureText = "wasm-opt failed";

    private static readonly string[] WasmOptArguments =
    {
        "--enable-reference-types", "--enable-bulk-memory", "--enable-mutable-globals",
        "--enable-nontrapping-float-to-int", "--enable-threads",
    };

    private readonly ProcessRunner _runner;
    private readonly string _toolsBaseDirectory;
    private readonly IReadOnlyList<ApplicationPlan> _plans;
    private readonly SiteSettings _settings;
    private readonly SiteFeatures _releaseFeatures;
    private bool _saidSettingsNotes;

    /// <summary>
    /// Creates the builder for a platform application's frontend.
    /// </summary>
    /// <param name="options">The frontend application or applications and how to build them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">No frontend folder is named; both
    /// <see cref="PlatformFrontendOptions.FrontendDirectory"/> and
    /// <see cref="PlatformFrontendOptions.Applications"/> are used; an application's name breaks
    /// a rule or is used twice; more than one application has no name; or two applications name
    /// the same folder. The message says which.</exception>
    public PlatformFrontend(PlatformFrontendOptions options)
        : this(options, AppContext.BaseDirectory)
    {
    }

    internal PlatformFrontend(PlatformFrontendOptions options, string toolsBaseDirectory)
        : this(options, toolsBaseDirectory, ProjectFileSettings.Read(Assembly.GetEntryAssembly()))
    {
    }

    internal PlatformFrontend(PlatformFrontendOptions options, string toolsBaseDirectory, ProjectFileSettings projectFile)
    {
        ArgumentNullException.ThrowIfNull(options);
        _settings = SiteSettings.Create(options, projectFile);
        _releaseFeatures = new SiteFeatures(_settings);
        _plans = ApplicationPlan.Create(options, _settings);
        RouteTableFeatures = plan => _releaseFeatures.NeedingRouteTable(plan).Count > 0;
        Applications = new FrontendApplicationSet(_plans.Select(p => p.Application));
        Options = options;
        _toolsBaseDirectory = toolsBaseDirectory;
        _runner = new ProcessRunner(options.Output);
    }

    /// <summary>The crate bundles to use instead of the registered ones; tests set it.</summary>
    internal IReadOnlyList<CrateBundle> CrateBundlesOverride { get; set; }

    /// <summary>
    /// Whether a feature of a release build that needs an application's route table is on for it:
    /// what the settings say (<see cref="SiteFeatures.NeedingRouteTable"/>); tests set another
    /// answer. Asked by <see cref="NeedsRouteTable"/> only.
    /// </summary>
    internal Func<ApplicationPlan, bool> RouteTableFeatures { get; set; }

    /// <summary>
    /// The pages of the site as the last build made the list: THE ONE PLACE the sitemap and
    /// prerendering take their pages from. <see cref="SitePageList.None"/> before a build and
    /// after one that does neither, every debug build among them.
    /// </summary>
    internal SitePageList SitePages { get; private set; } = SitePageList.None;

    /// <summary>The options this builder was created with.</summary>
    public PlatformFrontendOptions Options { get; }

    /// <summary>
    /// The frontend applications this builder builds, in the order of the options: one, or the
    /// entries of <see cref="PlatformFrontendOptions.Applications"/>.
    /// </summary>
    public FrontendApplicationSet Applications { get; }

    /// <summary>The frontend folder (the first application's), as a full path.</summary>
    public string FrontendDirectory => _plans[0].FrontendDirectory;

    /// <summary>
    /// The folder dx is told to keep its own data in (its <c>DX_HOME</c>), for the first
    /// application: <c>target/dx-home</c> in its frontend folder (every application has its own).
    /// </summary>
    public string DxHomeDirectory => _plans[0].DxHomeDirectory;

    /// <summary>
    /// The build-owned folder that holds the libgit2 library for dx, under the name dx asks the
    /// loader for: <c>libgit2</c> in <see cref="DxHomeDirectory"/>. It is refreshed from the
    /// CodeBrix.LibGit2 package's file whenever dx is started.
    /// </summary>
    public string Libgit2Directory => Path.Combine(DxHomeDirectory, "libgit2");

    /// <summary>The frontend folder of an application, as a full path.</summary>
    /// <param name="applicationName">The application's name; <c>null</c> or empty for the one without a name.</param>
    /// <returns>The folder.</returns>
    /// <exception cref="FrontendBuildException">There is no application of that name.</exception>
    public string GetFrontendDirectory(string applicationName) => FindPlan(applicationName, forServe: false).FrontendDirectory;

    /// <summary>
    /// The arguments <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> runs <c>dx</c> with. A release build passes
    /// <c>--debug-symbols false</c>: dx keeps debug symbols by default, also in a release build,
    /// and then tells wasm-opt to keep them too, which leaves the file about a quarter larger.
    /// Use these when building the same frontend somewhere else (in a container, for example).
    /// </summary>
    /// <param name="configuration">The kind of build.</param>
    /// <returns>The arguments, starting with <c>build</c>.</returns>
    public static IReadOnlyList<string> GetDxBuildArguments(FrontendConfiguration configuration)
        => GetDxBuildArguments(configuration, null, false);

    /// <summary>
    /// The arguments <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> runs <c>dx</c> with for one application: those of
    /// <see cref="GetDxBuildArguments(FrontendConfiguration)"/>, then <c>--base-path &lt;name&gt;</c>
    /// for an application that has a name (its site is served below that name), then
    /// <c>--wasm-split</c> when the application is built with bundle splitting.
    /// </summary>
    /// <param name="configuration">The kind of build.</param>
    /// <param name="applicationName">The application's name; <c>null</c>, empty or "app" for the
    /// root application (the one at the site root).</param>
    /// <param name="wasmSplit">Whether the bundle is split (<see cref="PlatformFrontendOptions.WasmSplit"/>).</param>
    /// <returns>The arguments, starting with <c>build</c>.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    public static IReadOnlyList<string> GetDxBuildArguments(FrontendConfiguration configuration, string applicationName, bool wasmSplit)
        => GetDxBuildArguments(configuration, applicationName, wasmSplit, false);

    /// <summary>
    /// The arguments <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> runs <c>dx</c> with for one application, as
    /// <see cref="GetDxBuildArguments(FrontendConfiguration, string, bool)"/>, for a build that
    /// keeps the function names or not (<see cref="PlatformFrontendOptions.KeepFunctionNames"/>):
    /// with names, a release build passes <c>--debug-symbols true</c> instead of
    /// <c>--debug-symbols false</c>, and every build ends with <c>--keep-names</c>.
    /// </summary>
    /// <param name="configuration">The kind of build.</param>
    /// <param name="applicationName">The application's name; <c>null</c>, empty or "app" for the
    /// root application.</param>
    /// <param name="wasmSplit">Whether the bundle is split.</param>
    /// <param name="keepFunctionNames">Whether the shipped WebAssembly keeps its function names.</param>
    /// <returns>The arguments, starting with <c>build</c>.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    public static IReadOnlyList<string> GetDxBuildArguments(FrontendConfiguration configuration, string applicationName, bool wasmSplit, bool keepFunctionNames)
        => GetDxBuildArguments(configuration, applicationName, wasmSplit, keepFunctionNames, false);

    /// <summary>
    /// The arguments <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> runs <c>dx</c> with for one application, as
    /// <see cref="GetDxBuildArguments(FrontendConfiguration, string, bool, bool)"/>, for an
    /// application whose pages are prerendered or not (<see cref="PlatformFrontendOptions.PreRender"/>):
    /// a release build of one that is ends with <c>--features codebrix-webplatform/prerender</c>,
    /// the part of the platform's shared crate that attaches the application to its pages. The
    /// features the application's own Cargo.toml has on by default stay on. In a debug build it changes nothing.
    /// </summary>
    /// <param name="configuration">The kind of build.</param>
    /// <param name="applicationName">The application's name; <c>null</c>, empty or "app" for the
    /// root application.</param>
    /// <param name="wasmSplit">Whether the bundle is split.</param>
    /// <param name="keepFunctionNames">Whether the shipped WebAssembly keeps its function names.</param>
    /// <param name="preRender">Whether the application's pages are prerendered.</param>
    /// <returns>The arguments, starting with <c>build</c>.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    public static IReadOnlyList<string> GetDxBuildArguments(FrontendConfiguration configuration, string applicationName, bool wasmSplit, bool keepFunctionNames, bool preRender)
    {
        var application = string.Equals(applicationName, FrontendApplication.DefaultName, StringComparison.Ordinal)
            ? FrontendApplication.Default
            : FrontendApplication.FromName(applicationName);
        var arguments = configuration == FrontendConfiguration.Release
            ? new List<string> { "build", "--platform", "web", "--release", "--debug-symbols", keepFunctionNames ? "true" : "false" }
            : new List<string> { "build", "--platform", "web" };
        if (!application.IsDefault)
        {
            arguments.Add("--base-path");
            arguments.Add(application.BasePath);
        }

        if (wasmSplit)
        {
            arguments.Add("--wasm-split");
        }

        if (keepFunctionNames)
        {
            arguments.Add("--keep-names");
        }

        if (preRender && configuration == FrontendConfiguration.Release)
        {
            arguments.Add("--features");
            arguments.Add(NativeFrontend.Feature);
        }

        return arguments;
    }

    /// <summary>
    /// Checks everything a build needs on this machine - Rust and its WebAssembly target, the
    /// standalone Tailwind program from the Styling package beside the build program
    /// (<see cref="PackagedTailwind"/>; started once with <c>--help</c>), wasm-opt, the dx and
    /// wasm-bindgen programs, and the libgit2 library dx needs to start (from the CodeBrix.LibGit2 package; dx is started once, with
    /// <c>--version</c>, to prove it) - and says, for each, whether it is in place and what to
    /// do when it is not. Installs nothing and never throws for something missing.
    /// </summary>
    /// <param name="cancellationToken">Stops the probes.</param>
    /// <returns>One finding per <see cref="PrerequisiteKind"/>.</returns>
    public async Task<PrerequisiteReport> CheckPrerequisitesAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<PrerequisiteItem>();

        string rustVersion = null;
        try
        {
            var toolchain = await new RustToolchainDetector().DetectAsync(Directory.Exists(FrontendDirectory) ? FrontendDirectory : null, cancellationToken).ConfigureAwait(false);
            rustVersion = PrerequisiteRules.VersionText(toolchain.Rustc?.Version);
            items.Add(PrerequisiteRules.EvaluateRust(toolchain));
        }
        catch (RustToolsException exception)
        {
            items.Add(new PrerequisiteItem(PrerequisiteKind.Rust, PrerequisiteStatus.Missing, "The Rust toolchain could not be examined: " + exception.Message));
        }

        var tailwindProblem = PackagedTailwind.TryLocate(_toolsBaseDirectory, HostTools.CurrentRuntimeIdentifier, out var tailwind);
        string tailwindVersion = null;
        string tailwindFailure = null;
        if (tailwind != null)
        {
            var probe = await _runner.RunAsync(tailwind.Path, new[] { "--help" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            tailwindVersion = probe.NotFound ? null : FrontendRequirements.ParseTailwindVersion(probe.Output);
            tailwindFailure = tailwindVersion == null ? OutputText.Tail(probe.Output, 5) : null;
        }

        items.Add(PrerequisiteRules.EvaluateTailwind(tailwind, tailwindProblem, tailwindVersion, tailwindFailure));

        var wasmOpt = await FindWasmOptAsync(cancellationToken).ConfigureAwait(false);
        items.Add(PrerequisiteRules.DescribeWasmOpt(wasmOpt, HostTools.CurrentRuntimeIdentifier));

        HostTools tools;
        string problem;
        try
        {
            problem = HostToolsLocator.TryLocate(_toolsBaseDirectory, HostTools.CurrentRuntimeIdentifier, Options.DxPath, Options.WasmBindgenPath, out tools);
        }
        catch (FrontendBuildException exception)
        {
            tools = null;
            problem = exception.Message;
        }

        items.Add(PrerequisiteRules.DescribeHostTools(tools, problem));

        string dxVersion = null;
        if (tools == null)
        {
            items.Add(PrerequisiteRules.DescribeLibgit2(null, "not checked: dx was not found.", null));
        }
        else
        {
            var libgit2Problem = PrepareLibgit2(tools, out var supply);
            if (libgit2Problem != null)
            {
                items.Add(PrerequisiteRules.DescribeLibgit2(null, libgit2Problem, null));
            }
            else
            {
                var environment = new Dictionary<string, string>(StringComparer.Ordinal);
                supply.ApplyTo(environment);
                var run = await _runner.RunAsync(tools.DxPath, new[] { "--version" }, environment: environment, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                dxVersion = run.Succeeded ? OutputText.FirstLine(run.Output) : null;
                items.Add(PrerequisiteRules.DescribeLibgit2(supply, null, run.Succeeded ? null : OutputText.Tail(run.Output, 5)));
            }
        }

        return new PrerequisiteReport(PrerequisiteRules.Ordered(items), rustVersion, tailwindVersion, wasmOpt, tools, dxVersion, tailwindVersion == null ? null : tailwind);
    }

    /// <summary>
    /// Runs <see cref="CheckPrerequisitesAsync"/> and refuses, before anything is started, when
    /// something the step needs is missing - Rust (or its WebAssembly target, or a version older
    /// than the minimum), the packaged Tailwind, dx and wasm-bindgen, the libgit2 library, and
    /// wasm-opt when it will be run - with the check's own message for each.
    /// </summary>
    /// <param name="what">What is refused, as the message's subject.</param>
    /// <param name="needsWasmOpt">Whether the step runs wasm-opt.</param>
    /// <param name="cancellationToken">Stops the probes.</param>
    private async Task RequirePrerequisitesAsync(string what, bool needsWasmOpt, CancellationToken cancellationToken)
    {
        var report = await CheckPrerequisitesAsync(cancellationToken).ConfigureAwait(false);
        var blocking = PrerequisiteRules.Blocking(report.Items, needsWasmOpt);
        if (blocking.Count > 0)
        {
            throw new FrontendBuildException(PrerequisiteRules.Refusal(what, blocking));
        }
    }

    /// <summary>
    /// Finds the dx and wasm-bindgen programs: in the host-tools package's folder beside the
    /// build program (<see cref="HostTools.FolderName"/>) when it exists, otherwise at
    /// <see cref="PlatformFrontendOptions.DxPath"/> and <see cref="PlatformFrontendOptions.WasmBindgenPath"/>.
    /// On Linux and macOS they are given the execute permission when they lack it.
    /// </summary>
    /// <returns>The two programs.</returns>
    /// <exception cref="FrontendBuildException">They were not found; the message names the
    /// host-tools package to add for this machine.</exception>
    public HostTools FindHostTools()
    {
        var problem = HostToolsLocator.TryLocate(_toolsBaseDirectory, HostTools.CurrentRuntimeIdentifier, Options.DxPath, Options.WasmBindgenPath, out var tools);
        if (problem != null)
        {
            throw new FrontendBuildException(problem);
        }

        return tools;
    }

    /// <summary>
    /// Writes everything the frontend needs and does not write itself, so that plain
    /// <c>cargo check/test/build</c> (and an editor) work in the frontend folder afterwards:
    /// builds the backend in Release when <see cref="PlatformFrontendOptions.BackendProjectPath"/>
    /// is set, maps it with BackendMapper, writes the generated client code into
    /// <c>src/generated</c>, the shared Rust crate into <c>platform/codebrix-webplatform</c>,
    /// the crates into <see cref="PlatformFrontendOptions.VendorDirectory"/> (<c>platform/vendor</c>, in
    /// both crate modes; unpacked only when an archive changed; for
    /// <see cref="CrateMode.ApplicationAddsCrates"/> with the crates each frontend adds from
    /// crates.io beside them, a conflict with a provided crate refused), and
    /// the cargo configuration into <c>.cargo/config.toml</c>. A frontend without a
    /// <c>Cargo.lock</c> gets the platform's as its starting point. With several applications
    /// (<see cref="PlatformFrontendOptions.Applications"/>) the backend is built and mapped once
    /// and every application's frontend folder gets the same generated code and shared crate;
    /// they share the one vendor folder. Files that already have the right content are not
    /// touched, so cargo does not rebuild for nothing. Last, when a frontend uses Tailwind and
    /// its generated stylesheet (<c>assets/generated/tailwind.css</c>) is missing, the packaged
    /// Tailwind program (<see cref="PackagedTailwind"/>) writes it once (see
    /// <see cref="PlatformFrontendOptions.GenerateMissingStylesheet"/>); a missing packaged
    /// program is reported in the result, never thrown.
    /// <para>
    /// Every folder the library owns gets its own <c>.gitignore</c> (a header saying what wrote
    /// it, then the rule <c>*</c>) whenever it is missing or differs, whatever else is up to date:
    /// <c>src/generated</c>, <c>platform/codebrix-webplatform</c>, the vendor folder, <c>.cargo</c>,
    /// <c>target</c> (before Tailwind runs, which then does not scan it) and <c>assets/generated</c>
    /// (when it exists or the frontend has a <c>tailwind.css</c>). Writing one does not count as a
    /// change in the result. Nothing is ever written into a folder the developer owns.
    /// </para>
    /// <para>
    /// The crates are the platform's own plus those of every registered crate bundle
    /// (<see cref="CrateBundles"/>). One copy of a crate is written however many bundles carry
    /// it. The rule is strict: a crate of the same name and version must have the same content
    /// wherever it comes from, and a bundle must not bring a version of a crate that the
    /// platform or another bundle carries in a different version; otherwise nothing is written
    /// and the exception names each such crate, the versions and the packages. For
    /// <see cref="CrateMode.ApplicationAddsCrates"/> the same holds, and the crates the frontend
    /// adds sit beside them.
    /// </para>
    /// </summary>
    /// <param name="cancellationToken">Stops the backend build.</param>
    /// <returns>The map of the backend and the files that changed, for the first application;
    /// <see cref="MaterializeResult.Applications"/> has one result per application.</returns>
    /// <exception cref="FrontendBuildException">A frontend folder or the backend is missing,
    /// the backend does not build, its contract is not fully declared (the message lists every
    /// problem; the inner exception is BackendMapper's), an output folder or the cargo
    /// configuration holds files this library did not write, the platform's crates are not
    /// beside the build program, the registered crate bundles break the strict rule, in
    /// <see cref="CrateMode.ApplicationAddsCrates"/> a frontend's crates conflict with the
    /// provided ones (the message explains each conflict) or cannot be worked out, or a
    /// frontend's <c>Dioxus.toml</c> sets <c>tailwind_input</c> / <c>tailwind_output</c> to
    /// another path than the fixed one (checked first, before anything is written).</exception>
    public async Task<MaterializeResult> MaterializeAsync(CancellationToken cancellationToken = default)
    {
        foreach (var plan in _plans)
        {
            RequireFrontend(plan);
            RequireFixedStylesheetPaths(plan, "Nothing was written.");
        }

        var assembly = await PrepareBackendAsync("Building the backend to read its REST endpoints and hubs ...", cancellationToken).ConfigureAwait(false);

        BackendMap map;
        IReadOnlyList<GeneratedFile> files;
        try
        {
            map = CodeBrix.WebPlatform.BackendMapper.BackendMapper.Map(new BackendMapOptions { AssemblyPath = assembly, Types = Options.Types });
            files = RustClientGenerator.Generate(map, Options.ClientOptions);
            _runner.Say($"  mapped {map.Controllers.Sum(c => c.Endpoints.Count)} endpoints in {map.Controllers.Count} controllers, {map.Hubs.Count} hubs, {map.Structs.Count} contract classes and {map.Enums.Count} enums.");
        }
        catch (BackendMapException exception)
        {
            throw new FrontendBuildException("The client code could not be generated from the backend. " + exception.Message, exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new FrontendBuildException(exception.Message, exception);
        }

        var (vendorChanged, bundles, changedCrates) = MaterializeVendor();
        var written = new List<(ApplicationPlan Plan, IReadOnlyList<string> Generated, IReadOnlyList<string> Shared, bool ConfigurationWritten, bool LockWritten)>();
        foreach (var plan in _plans)
        {
            IReadOnlyList<string> generated;
            IReadOnlyList<string> shared;
            try
            {
                generated = RustClientGenerator.WriteTo(plan.GeneratedClientDirectory, files);
                shared = SharedRustCrate.ExtractTo(plan.SharedCrateDirectory);
            }
            catch (InvalidOperationException exception)
            {
                throw new FrontendBuildException(exception.Message, exception);
            }

            var (configurationWritten, lockWritten) = MaterializeCargoFiles(plan);
            written.Add((plan, generated, shared, configurationWritten, lockWritten));
        }

        var added = Options.CrateMode == CrateMode.ApplicationAddsCrates
            ? await AddCratesAsync(_plans, bundles, cancellationToken).ConfigureAwait(false)
            : (Changed: false, Folders: (IReadOnlyDictionary<ApplicationPlan, IReadOnlyList<string>>)new Dictionary<ApplicationPlan, IReadOnlyList<string>>());
        vendorChanged |= added.Changed;
        var vendored = PlatformCrates.ReadVendoredCrates(Options.VendorDirectory);
        var results = new List<MaterializeResult>();
        foreach (var (plan, generated, shared, configurationWritten, lockWritten) in written)
        {
            var lockFile = await KeepLockFileInStepAsync(plan, lockWritten ? null : vendored, cancellationToken).ConfigureAwait(false);
            var forgotten = CompiledCrates.Forget(plan.TargetDirectory, changedCrates);
            EnsureFrontendIgnoreFiles(plan);
            var (stylesheet, stylesheetMessage) = await EnsureStylesheetAsync(plan, cancellationToken).ConfigureAwait(false);
            var result = new MaterializeResult(map, generated, shared, vendorChanged, configurationWritten, lockWritten, stylesheet, stylesheetMessage)
            {
                ApplicationName = plan.Application.Name,
                CrateBundles = bundles,
                LockFileMarked = lockFile.Marked,
                LockFileRepairs = lockFile.Repairs,
                StaleLockFileEntries = lockFile.Stale,
                LockFileUpdateCommand = lockFile.Command,
                LockFileWarning = lockFile.Warning,
                AddedCrates = added.Folders.TryGetValue(plan, out var folders) ? AddedCrates.Describe(Options.VendorDirectory, folders) : Array.Empty<string>(),
                RecompiledCrates = forgotten > 0 ? changedCrates : Array.Empty<string>(),
            };
            results.Add(result);
            var subject = plan.IsOneOfSeveral ? plan.Subject + ": " : string.Empty;
            _runner.Say(result.WasUpToDate
                ? $"  {subject}the generated client code, the shared crate and the crates were already up to date."
                : $"  {subject}wrote {generated.Count} generated file(s) and {shared.Count} shared-crate file(s)"
                    + (vendorChanged ? ", the crates" : string.Empty)
                    + (result.AddedCrates.Count > 0 ? $" (with {result.AddedCrates.Count} crate(s) the frontend adds from crates.io)" : string.Empty)
                    + (configurationWritten ? ", the cargo configuration" : string.Empty)
                    + (lockWritten ? ", a starting Cargo.lock" : string.Empty)
                    + (lockFile.Repairs.Count > 0 ? ", Cargo.lock brought in step (" + string.Join(", ", lockFile.Repairs) + ")" : string.Empty)
                    + (stylesheet == StylesheetOutcome.Generated ? ", the Tailwind stylesheet" : string.Empty)
                    + ".");
            if (result.RecompiledCrates.Count > 0)
            {
                _runner.Say($"  {subject}the content of {string.Join(", ", result.RecompiledCrates)} may differ from what this frontend compiled before under the same version: cargo compiles {(result.RecompiledCrates.Count == 1 ? "it" : "them")} again on the next build.");
            }

            if (result.StylesheetMissing)
            {
                _runner.Say("  " + stylesheetMessage);
            }

            if (lockFile.Warning.Length > 0)
            {
                _runner.Say("  WARNING: " + lockFile.Warning);
            }
        }

        foreach (var result in results)
        {
            result.Applications = results;
        }

        return results[0];
    }

    /// <summary>
    /// Writes the generated Tailwind stylesheet of the first application when it uses Tailwind
    /// and the file is missing (see <see cref="EnsureStylesheetAsync(ApplicationPlan, CancellationToken)"/>).
    /// </summary>
    internal Task<(StylesheetOutcome Outcome, string Message)> EnsureStylesheetAsync(CancellationToken cancellationToken)
        => EnsureStylesheetAsync(_plans[0], cancellationToken);

    /// <summary>
    /// Writes the generated Tailwind stylesheet when the frontend uses Tailwind and the file is
    /// missing, by starting the packaged Tailwind program once in the frontend folder. Never
    /// throws for a missing or failing Tailwind: the outcome says what happened.
    /// </summary>
    internal async Task<(StylesheetOutcome Outcome, string Message)> EnsureStylesheetAsync(ApplicationPlan plan, CancellationToken cancellationToken)
    {
        var input = plan.TailwindInputFile;
        var output = plan.TailwindOutputFile;
        var decided = StylesheetRules.Decide(Options.GenerateMissingStylesheet, File.Exists(input), File.Exists(output));
        if (decided != null)
        {
            return (decided.Value, StylesheetRules.Describe(decided.Value, input, output));
        }

        var problem = PackagedTailwind.TryLocate(_toolsBaseDirectory, HostTools.CurrentRuntimeIdentifier, out var tailwind);
        if (problem != null)
        {
            return (StylesheetOutcome.SkippedTailwindNotAvailable, StylesheetRules.NotGenerated(output, problem));
        }

        _runner.Say($"  generating the missing Tailwind stylesheet{(plan.IsOneOfSeveral ? " of " + plan.Subject : string.Empty)} ...");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var run = await _runner.RunAsync(tailwind.Path, new[] { "-i", input, "-o", output }, plan.FrontendDirectory, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!run.Succeeded || !File.Exists(output))
        {
            var reason = "the Tailwind program failed:" + Environment.NewLine + OutputText.Tail(run.Output, 20);
            return (StylesheetOutcome.SkippedTailwindFailed, StylesheetRules.NotGenerated(output, reason));
        }

        return (StylesheetOutcome.Generated, StylesheetRules.Describe(StylesheetOutcome.Generated, input, output));
    }

    /// <summary>
    /// Checks the registered crate bundles against the platform's crates and makes the one vendor
    /// folder hold all of them (in both crate modes), and says which crates' content changed
    /// under the same version.
    /// </summary>
    private (bool VendorChanged, IReadOnlyList<CrateBundleOutcome> Bundles, IReadOnlyList<string> ChangedCrates) MaterializeVendor()
    {
        var vendor = Options.VendorDirectory;
        var registered = CrateBundlesOverride ?? CrateBundles.Registered;
        var archive = PlatformCrates.GetArchivePath(_toolsBaseDirectory);
        var merge = CrateBundleMerge.Check(archive, registered);
        if (!File.Exists(Path.Combine(vendor, PlatformCrates.StampFileName)))
        {
            _runner.Say(registered.Count == 0
                ? "  writing the platform's crates into the frontend ..."
                : "  writing the platform's crates and the registered crate bundles into the frontend ...");
        }

        var changed = PlatformCrates.ExtractTo(merge, vendor, out var changedCrates);
        return (changed, merge.Outcomes, changedCrates);
    }

    /// <summary>
    /// <see cref="CrateMode.ApplicationAddsCrates"/>: works out, for each of the given
    /// applications, the crates its frontend adds from crates.io (see <see cref="AddedCrates"/>)
    /// and puts them into the vendor folder beside the provided crates.
    /// </summary>
    /// <exception cref="FrontendBuildException">A frontend's crates conflict with the provided
    /// ones (the message explains each conflict), or cannot be worked out.</exception>
    private async Task<(bool Changed, IReadOnlyDictionary<ApplicationPlan, IReadOnlyList<string>> Folders)> AddCratesAsync(IReadOnlyList<ApplicationPlan> plans, IReadOnlyList<CrateBundleOutcome> bundles, CancellationToken cancellationToken)
    {
        var providerOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var bundle in bundles)
        {
            foreach (var crate in bundle.AddedCrates)
            {
                providerOf[crate] = $"the crate bundle '{bundle.Name}' of {bundle.Origin}";
            }
        }

        var resolved = new List<(string Frontend, AddedCratesOutcome Outcome)>();
        var folders = new Dictionary<ApplicationPlan, IReadOnlyList<string>>();
        try
        {
            foreach (var plan in plans)
            {
                var outcome = await AddedCrates.ResolveAsync(_runner, plan, Options.VendorDirectory, providerOf, cancellationToken).ConfigureAwait(false);
                resolved.Add((AddedCrates.FrontendKey(Options.VendorDirectory, plan.FrontendDirectory), outcome));
                folders[plan] = outcome.Folders;
            }
        }
        catch
        {
            foreach (var (_, outcome) in resolved)
            {
                AddedCrates.Discard(outcome);
            }

            throw;
        }

        return (AddedCrates.Merge(Options.VendorDirectory, resolved), folders);
    }

    /// <summary>
    /// Before dx, in <see cref="CrateMode.ApplicationAddsCrates"/>: brings the added crates in
    /// step with the frontends' crates again (a crate added to a Cargo.toml since the last
    /// materialize is fetched; nothing is fetched when the vendor folder already serves them).
    /// </summary>
    private async Task RefreshAddedCratesAsync(IReadOnlyList<ApplicationPlan> plans, CancellationToken cancellationToken)
    {
        if (Options.CrateMode != CrateMode.ApplicationAddsCrates || !File.Exists(Path.Combine(Options.VendorDirectory, PlatformCrates.StampFileName)))
        {
            return;
        }

        var registered = CrateBundlesOverride ?? CrateBundles.Registered;
        var bundles = CrateBundleMerge.Check(PlatformCrates.GetArchivePath(_toolsBaseDirectory), registered).Outcomes;
        await AddCratesAsync(plans, bundles, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>How long a frontend's Cargo.toml must stay unchanged, while dx serve runs, before the crates it adds are worked out again.</summary>
    internal static readonly TimeSpan AddedCratesWatchDelay = TimeSpan.FromMilliseconds(750);

    /// <summary>
    /// While dx serve runs, in <see cref="CrateMode.ApplicationAddsCrates"/>: the frontend's
    /// Cargo.toml changed, so the crates it adds are worked out again (fetched into the vendor
    /// folder; a conflict throws, with the explanation). The frontend's cargo configuration is
    /// never replaced meanwhile (see <see cref="AddedCrates"/>), so dx's own builds are not
    /// disturbed.
    /// </summary>
    /// <returns>A sentence about what was done.</returns>
    internal async Task<string> RefreshAddedCratesWhileServingAsync(ApplicationPlan plan, CancellationToken cancellationToken)
    {
        var registered = CrateBundlesOverride ?? CrateBundles.Registered;
        var bundles = CrateBundleMerge.Check(PlatformCrates.GetArchivePath(_toolsBaseDirectory), registered).Outcomes;
        var (changed, folders) = await AddCratesAsync(new[] { plan }, bundles, cancellationToken).ConfigureAwait(false);
        var added = folders.TryGetValue(plan, out var list) ? AddedCrates.Describe(Options.VendorDirectory, list) : Array.Empty<string>();
        return (changed ? "the vendor folder was brought in step" : "nothing new was needed")
            + $" ({added.Count} crate(s) the frontend adds from crates.io); dx builds with them on its next rebuild (save a source file to start one).";
    }

    /// <summary>The cargo configuration of one frontend, and a starting Cargo.lock when it has none.</summary>
    private (bool ConfigurationWritten, bool LockWritten) MaterializeCargoFiles(ApplicationPlan plan)
    {
        var configuration = CargoConfiguration.Create(Options.CrateMode, CargoConfiguration.VendorPath(plan.FrontendDirectory, Options.VendorDirectory));
        var configurationWritten = CargoConfiguration.Write(plan.CargoConfigurationFile, configuration);

        var lockFile = Path.Combine(plan.FrontendDirectory, LockFileRules.FileName);
        var lockWritten = false;
        if (!File.Exists(lockFile))
        {
            File.WriteAllText(lockFile, LockFileRules.AddMarker(PlatformCrates.LockFileText), new UTF8Encoding(false));
            lockWritten = true;
        }

        return (configurationWritten, lockWritten);
    }

    /// <summary>
    /// Compares a frontend's Cargo.lock with the vendor folder (both crate modes build offline
    /// from it; in <see cref="CrateMode.ApplicationAddsCrates"/> it also holds the crates the
    /// frontend adds). Entries that name a version of a crate the folder
    /// holds only in other versions are STALE. A lock file with the marker line has exactly those
    /// entries updated by cargo (<c>cargo update --offline -p ...</c> in the frontend folder, after
    /// the vendor folder and the cargo configuration are written); one without the marker is
    /// never changed, and the outcome carries the warning with the command to run. A starting
    /// lock file written in the same run is not compared (<paramref name="vendored"/> is null):
    /// it is the platform's own, in step with the platform's crates, and the strict rule keeps
    /// every bundle from bringing another version of one of them.
    /// </summary>
    /// <exception cref="FrontendBuildException">The update failed; the file is as it was.</exception>
    private async Task<LockFileOutcome> KeepLockFileInStepAsync(ApplicationPlan plan, IReadOnlyDictionary<string, HashSet<string>> vendored, CancellationToken cancellationToken)
    {
        var path = Path.Combine(plan.FrontendDirectory, LockFileRules.FileName);
        if (!File.Exists(path))
        {
            return LockFileOutcome.None;
        }

        var original = File.ReadAllBytes(path);
        var text = Encoding.UTF8.GetString(original);
        var marked = LockFileRules.HasMarker(text);
        if (vendored == null)
        {
            return new LockFileOutcome(marked);
        }

        var locked = LockFileRules.ReadCratesIoPackages(text);
        var stale = LockFileRules.FindStale(locked, vendored);
        if (stale.Count == 0)
        {
            return new LockFileOutcome(marked);
        }

        var command = LockFileRules.UpdateCommand(stale, locked);
        if (!marked)
        {
            return new LockFileOutcome(false)
            {
                Stale = stale.Select(c => c.ToString()).ToList(),
                Command = command,
                Warning = LockFileRules.StaleMessage(plan.FrontendDirectory, stale, locked, vendored, marked: false),
            };
        }

        _runner.Say($"  bringing the Cargo.lock of '{plan.FrontendDirectory}' in step with the crates: {command} ...");
        var run = await _runner.RunAsync("cargo", LockFileRules.UpdateArguments(stale, locked), plan.FrontendDirectory, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        string problem = null;
        IReadOnlyList<LockFileRepair> repairs = Array.Empty<LockFileRepair>();
        if (run.NotFound)
        {
            problem = "cargo was not found on PATH. Install Rust (CheckPrerequisitesAsync says how) and materialize again.";
        }
        else if (!run.Succeeded)
        {
            problem = $"`{command}` failed in that folder:" + Environment.NewLine + OutputText.Tail(run.Output, 12) + Environment.NewLine
                + "Most often the frontend's Cargo.toml asks for a version the vendor folder does not hold (an exact \"=x.y.z\" requirement, or one the platform has moved past); change it to a version the folder holds and materialize again.";
        }
        else
        {
            var updated = File.ReadAllText(path, Encoding.UTF8);
            if (!LockFileRules.HasMarker(updated) && LockFileRules.HasCargoHeader(updated))
            {
                // cargo keeps a comment on the third line; should a later cargo drop it, it is put back.
                updated = LockFileRules.AddMarker(updated);
                File.WriteAllText(path, updated, new UTF8Encoding(false));
            }

            var after = LockFileRules.ReadCratesIoPackages(updated);
            var left = LockFileRules.FindStale(after, vendored);
            if (left.Count > 0 || !LockFileRules.HasMarker(updated))
            {
                problem = left.Count > 0
                    ? $"`{command}` left entries the vendor folder does not hold: {string.Join(", ", left)}."
                    : "cargo removed the marker line and it could not be put back.";
            }
            else
            {
                repairs = LockFileRules.DescribeRepairs(stale, locked, after);
            }
        }

        if (problem != null)
        {
            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
            {
                File.WriteAllBytes(path, original);
            }

            throw new FrontendBuildException(
                $"The {LockFileRules.FileName} of the frontend '{plan.FrontendDirectory}' names versions of crates that the vendor folder no longer holds ({LockFileRules.Describe(stale, vendored)}), and bringing it in step failed, so the file was left as it was. "
                + problem + Environment.NewLine
                + $"To manage the file yourself instead, remove its marker line (the line that starts \"{PlatformCrates.LockFileMarkerPrefix}\").");
        }

        return new LockFileOutcome(true) { Repairs = repairs };
    }

    /// <summary>
    /// Refuses to start dx while a frontend's Cargo.lock names a version of a crate the vendor
    /// folder holds only in other versions: the offline build would fail with cargo's message,
    /// and this one says what to run (both crate modes).
    /// </summary>
    /// <exception cref="FrontendBuildException">A lock file has stale entries.</exception>
    internal void RequireLockFilesInStep() => RequireLockFilesInStep(_plans);

    /// <summary>The check of <see cref="RequireLockFilesInStep()"/> for some of the applications.</summary>
    /// <exception cref="FrontendBuildException">A lock file has stale entries.</exception>
    private void RequireLockFilesInStep(IEnumerable<ApplicationPlan> plans)
    {
        if (!File.Exists(Path.Combine(Options.VendorDirectory, PlatformCrates.StampFileName)))
        {
            return;
        }

        IReadOnlyDictionary<string, HashSet<string>> vendored = null;
        foreach (var plan in plans)
        {
            var path = Path.Combine(plan.FrontendDirectory, LockFileRules.FileName);
            if (!File.Exists(path))
            {
                continue;
            }

            vendored ??= PlatformCrates.ReadVendoredCrates(Options.VendorDirectory);
            var text = File.ReadAllText(path, Encoding.UTF8);
            var locked = LockFileRules.ReadCratesIoPackages(text);
            var stale = LockFileRules.FindStale(locked, vendored);
            if (stale.Count > 0)
            {
                throw new FrontendBuildException(LockFileRules.StaleMessage(plan.FrontendDirectory, stale, locked, vendored, LockFileRules.HasMarker(text)) + Environment.NewLine + "dx was not started.");
            }
        }
    }

    /// <summary>
    /// Builds the servable site of every application with dx, each from a clean dx output
    /// folder. A release build is shrunk by wasm-opt, which dx runs - the packaged one from
    /// CodeBrix.WebPlatform.WasmShrink first on PATH, an installed one as the fallback - and
    /// fails if dx reports that wasm-opt failed (dx itself only logs that). A debug build is not
    /// shrunk. <see cref="PlatformFrontendOptions.Shrink"/> changes either: <c>true</c> shrinks a
    /// debug build (this library runs wasm-opt on dx's output), <c>false</c> leaves a release
    /// build unshrunk (dx is told to skip wasm-opt, and no wasm-opt is needed). An application
    /// built with bundle splitting (<see cref="PlatformFrontendOptions.WasmSplit"/>) is always
    /// shrunk by dx, piece by piece. An application that has a name is built with that name as
    /// its base path. <see cref="FrontendBuildResult.Shrunk"/> says what happened. dx is started
    /// with the libgit2 library it needs (see <see cref="Libgit2Directory"/>). Call
    /// <see cref="MaterializeAsync"/> first.
    /// <para>
    /// With a backend project folder, the sites are copied, once every application has been
    /// built, into its built frontend folder, <see cref="BuiltFrontend.FolderName"/>, which
    /// belongs to the build entirely: afterwards it holds exactly the built applications - the
    /// root application's site at its top, an application that has a name in the sub-folder of
    /// that name - with the frontend manifest (<see cref="FrontendManifest.FileName"/>) beside
    /// them for the backend to read, and the folder's own <c>.gitignore</c> (written by the
    /// build, never removed, never compressed); an additional file a build program wrote there
    /// (<see cref="WriteBuiltFile(string, string, byte[], FrontendConfiguration, CancellationToken)"/>)
    /// is removed too, so write it again after the build. The backend's <c>wwwroot</c> is never touched.
    /// A release build with <see cref="PlatformFrontendOptions.RobotsTxt"/> or
    /// <see cref="PlatformFrontendOptions.Sitemap"/> on also writes <c>robots.txt</c>, or
    /// <c>sitemap.xml</c> and the files it names, at the folder's top
    /// (<see cref="FrontendBuildResult.SiteFiles"/>); a build that does not write one, such
    /// as every debug build, removes the one of an earlier build. A release build with
    /// <see cref="PlatformFrontendOptions.PreRender"/> on for an application also writes its
    /// prerendered pages (<see cref="FrontendBuildResult.PreRendering"/>): it compiles the
    /// frontend for this machine too, starts the backend for the pages' data and stops it again,
    /// and draws every page, all of it before the folder is touched; any other build removes the
    /// prerendered pages of an earlier one.
    /// Then, as <see cref="PlatformFrontendOptions.CompressOutput"/> asks (by default Brotli and
    /// gzip for a release build and nothing for a debug build), a <c>.br</c> and/or <c>.gz</c>
    /// copy is written beside each file of the built applications whose extension is in
    /// <see cref="PlatformFrontendOptions.CompressibleExtensions"/>;
    /// <see cref="FrontendBuildResult.Compression"/> says what was written. Nothing is copied or
    /// compressed without a backend project folder.
    /// </para>
    /// </summary>
    /// <param name="configuration">Release (the build that ships) or Debug.</param>
    /// <param name="backendProjectDirectory">The backend project's folder (the backend's content
    /// root), which must exist; the sites go into its <see cref="BuiltFrontend.FolderName"/>
    /// folder. <c>null</c> leaves each site where dx put it.</param>
    /// <param name="cancellationToken">Stops dx.</param>
    /// <returns>Where the first application's site is, and how it was built;
    /// <see cref="FrontendBuildResult.Applications"/> has one result per application.</returns>
    /// <exception cref="FrontendBuildException">Something the build needs is missing on this machine
    /// - checked before anything starts, with <see cref="CheckPrerequisitesAsync"/>: Rust
    /// at the minimum version with its WebAssembly target, the packaged Tailwind, dx and
    /// wasm-bindgen, the libgit2 library, and wasm-opt when the build shrinks (the message lists
    /// each with how to fix it); a frontend's Cargo.lock names a version of a crate the vendor
    /// folder no longer holds (the message gives the command that brings it in step; dx is not
    /// started); a frontend's <c>Dioxus.toml</c> moves the Tailwind stylesheets; the backend
    /// project folder does not exist; dx failed; wasm-opt failed;
    /// <see cref="PlatformFrontendOptions.CompressOutput"/> is not a <see cref="FrontendCompression"/>
    /// value or <see cref="PlatformFrontendOptions.CompressibleExtensions"/> holds something that
    /// is not an extension (both checked before anything else); in a release build,
    /// <see cref="PlatformFrontendOptions.BaseUrl"/> breaks its rule or is missing while
    /// <see cref="PlatformFrontendOptions.Sitemap"/> is on, a setting in the build program's
    /// project file is not one of its values, or, with a sitemap or prerendering on, the backend
    /// is missing or does not build, or its class that lists the site's pages
    /// (<see cref="Core.Pages.ISitePages"/>) fails (all before dx is started), or an
    /// application's route enum does not derive <c>Sitemap</c> while
    /// <see cref="PlatformFrontendOptions.RobotsTxt"/>, <see cref="PlatformFrontendOptions.Sitemap"/>
    /// or <see cref="PlatformFrontendOptions.PreRender"/> needs it, a frontend whose pages are
    /// prerendered does not compile for this machine or does not start with
    /// <c>codebrix_webplatform::launch</c>, the backend does not start for the pages' data, does not
    /// answer in time or ends too early, the root application's site has
    /// a <c>robots.txt</c> or a <c>sitemap*.xml</c> of its own while the build is to write one, a
    /// route marked <c>disallow</c> starts with a dynamic segment while <c>robots.txt</c> is
    /// written, or the sitemap breaks a limit of its protocol (an address of 2,048 characters or
    /// more, more than 50,000 files); or a file or a compressed copy could not
    /// be written.</exception>
    public Task<FrontendBuildResult> BuildAsync(FrontendConfiguration configuration = FrontendConfiguration.Release, string backendProjectDirectory = null, CancellationToken cancellationToken = default)
        => BuildPlansAsync(_plans, single: false, configuration, backendProjectDirectory, cancellationToken);

    /// <summary>
    /// Builds ONE application, as <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/>
    /// builds each, and replaces only that application's part of the built frontend folder: a
    /// named application's sub-folder; for the root application, the entries at the folder's
    /// top that are not the sub-folder of a registered named application, the manifest or the
    /// <c>.gitignore</c>. The other applications' output is left as it is - or missing, which is
    /// not an error here (the backend reports what it finds). The manifest is written for every
    /// registered application, as always, and so are <c>robots.txt</c> and the sitemap
    /// (<see cref="FrontendBuildResult.SiteFiles"/>), from the route tables that the manifest holds
    /// of the others. The prerendered pages of the others stay, unless
    /// <see cref="PlatformFrontendOptions.PreRender"/> is off for them or this is a debug build. Of the applications' files only this one's are compressed. An
    /// additional file of the build program's (<see cref="WriteBuiltFile(string, string, byte[], FrontendConfiguration, CancellationToken)"/>)
    /// is left alone by a named application's build and removed by the root application's.
    /// </summary>
    /// <param name="applicationName">The application to build: its name, or <c>null</c>, empty
    /// or "app" for the root application.</param>
    /// <param name="configuration">Release (the build that ships) or Debug.</param>
    /// <param name="backendProjectDirectory">The backend project's folder (the backend's content
    /// root), which must exist; <c>null</c> leaves the site where dx put it.</param>
    /// <param name="cancellationToken">Stops dx.</param>
    /// <returns>Where the application's site is, and how it was built;
    /// <see cref="FrontendBuildResult.Applications"/> holds only this result.</returns>
    /// <exception cref="FrontendBuildException">There is no application of that name (the
    /// message lists the names), or any of the reasons of
    /// <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> for this application.</exception>
    public async Task<FrontendBuildResult> BuildAsync(string applicationName, FrontendConfiguration configuration = FrontendConfiguration.Release, string backendProjectDirectory = null, CancellationToken cancellationToken = default)
    {
        var plan = FindPlan(applicationName, forServe: false);
        return await BuildPlansAsync(new[] { plan }, single: true, configuration, backendProjectDirectory, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The compression a build makes: the option when it is set, else Brotli and gzip for Release and none for Debug.</summary>
    internal static FrontendCompression EffectiveCompression(FrontendCompression? option, FrontendConfiguration configuration)
        => option ?? (configuration == FrontendConfiguration.Release ? FrontendCompression.BrotliAndGzip : FrontendCompression.None);

    private async Task<FrontendBuildResult> BuildPlansAsync(IReadOnlyList<ApplicationPlan> plans, bool single, FrontendConfiguration configuration, string backendProjectDirectory, CancellationToken cancellationToken)
    {
        RequireCompressOutput();
        RequireSitePagesTimeLimit();
        RequirePreRenderOptions();
        var compression = EffectiveCompression(Options.CompressOutput, configuration);
        var extensions = OutputCompressor.RequireExtensions(Options.CompressibleExtensions);
        CheckSiteSettings(configuration);
        var builtDirectory = ResolveBuiltDirectory(backendProjectDirectory);
        foreach (var plan in plans)
        {
            RequireFrontend(plan);
            RequireFixedStylesheetPaths(plan, "dx was not started.");
        }

        var features = SiteFeaturesFor(configuration);
        //The documents are for the backend: without its folder there is no place for them.
        var preRendered = plans.Where(p => features.HasPreRender(p) && builtDirectory != null).ToList();
        foreach (var plan in preRendered)
        {
            NativeFrontend.RequireSharedCrate(plan);
        }

        await RefreshAddedCratesAsync(plans, cancellationToken).ConfigureAwait(false);
        RequireLockFilesInStep(plans);
        var needsWasmOpt = plans.Any(p => ShrinkPlan.Decide(configuration, Options.Shrink, p.WasmSplit).NeedsWasmOpt);
        await RequirePrerequisitesAsync("The build", needsWasmOpt, cancellationToken).ConfigureAwait(false);
        var tools = FindHostTools();
        if (builtDirectory == null && plans.Any(features.HasPreRender))
        {
            _runner.Say($"No page is prerendered, although {nameof(PlatformFrontendOptions.PreRender)} is on: the pages go into the backend project's folder, and this build was given none.");
        }

        SitePages = SitePageList.None;
        //Before dx, which takes minutes: a class of the backend that fails is known at once.
        using var backendPages = await AskForSitePagesAsync(features, backendProjectDirectory, cancellationToken).ConfigureAwait(false);
        var built = new List<(ApplicationPlan Plan, string Output, bool Shrunk, WasmOptSource Source, IReadOnlyList<string> Warnings, int SharedChunks)>();
        var routeTables = new Dictionary<string, FrontendRouteTable>(StringComparer.Ordinal);
        foreach (var plan in plans)
        {
            // BEFORE dx as well as after it: dx runs Tailwind first, and Tailwind scans every
            // folder that does not ignore itself - a target/ without its .gitignore (removed with
            // the folder by `cargo clean`, then made again by cargo) would feed it class names
            // from cargo's and dx's output, and the stylesheet would depend on what an earlier
            // build left there.
            EnsureFrontendIgnoreFiles(plan);
            var (output, shrunk, source, warnings, sharedChunks) = await BuildOneAsync(plan, configuration, preRendered.Contains(plan), tools, cancellationToken).ConfigureAwait(false);
            EnsureFrontendIgnoreFiles(plan);
            built.Add((plan, output, shrunk, source, warnings, sharedChunks));
            if (NeedsRouteTable(plan, configuration))
            {
                var routeTable = CompiledRouteTable.Read(CompiledRouteTable.GetPath(plan.TargetDirectory, PackageName(plan)), plan.Subject);
                routeTables.Add(plan.Application.Name, RequireRouteTable(plan, routeTable));
            }
        }

        if (single && builtDirectory != null)
        {
            KeepRecordedRouteTables(routeTables, built[0].Plan, configuration, builtDirectory);
        }

        if (backendPages != null)
        {
            SitePages = new SitePageListBuilder(new FrontendApplicationSet(Applications, routeTables), _plans, features, _runner.Say)
                .Build(backendPages.Answer.Classes, backendPages.Answer.PassedOver, backendPages.Answer.ReadPages());
        }

        //Before the built frontend folder is touched: what stops the build leaves the site as it was.
        var siteFiles = SiteFilesStep.Prepare(new FrontendApplicationSet(Applications, routeTables), _plans, features, SitePages, builtDirectory, built.FirstOrDefault(b => b.Plan.Application.IsDefault).Output, SitemapLimits.Protocol, _runner.Say);
        using var preRenderStep = await PreRenderStep.PrepareAsync(
            built.Where(b => preRendered.Contains(b.Plan)).Select(b => new PreRenderApplication(b.Plan, PackageName(b.Plan), b.Output, SitePages.PagesToPreRender(b.Plan).ToList(), b.Warnings)).ToList(),
            CreatePreRenderTools(tools, backendPages),
            cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<ApplicationPlan, FrontendPreRenderingResult> preRendering = null;
        FrontendSiteFiles writtenSiteFiles = null;
        string manifest = null;
        IReadOnlyList<int> copied = null;
        var compressed = new FrontendCompressionResult[built.Count];
        if (builtDirectory != null)
        {
            copied = single
                ? new[] { BuiltFrontendWriter.WriteOne(builtDirectory, new FrontendApplicationSet(Applications, routeTables), built[0].Plan.Application, built[0].Output, siteFiles.KeptFiles) }
                : BuiltFrontendWriter.Write(builtDirectory, built.Select(b => (b.Plan.Application, b.Output)).ToList(), routeTables);
            manifest = FrontendManifestWriter.GetPath(builtDirectory);
            for (var i = 0; i < built.Count; i++)
            {
                compressed[i] = CompressBuiltFiles(built[i].Plan, built[i].Output, ApplicationDirectory(builtDirectory, built[i].Plan), compression, extensions, cancellationToken);
            }

            preRendering = preRenderStep.Write(builtDirectory, _plans.Where(p => !features.HasPreRender(p)), compression, extensions, cancellationToken);
            writtenSiteFiles = siteFiles.Write(compression, extensions, cancellationToken);
        }

        var results = new List<FrontendBuildResult>();
        for (var i = 0; i < built.Count; i++)
        {
            var (plan, output, shrunk, source, warnings, sharedChunks) = built[i];
            results.Add(new FrontendBuildResult(configuration, output, shrunk, shrunk ? source : WasmOptSource.Missing, tools, builtDirectory, copied == null ? 0 : copied[i])
            {
                ApplicationName = plan.Application.Name,
                WasmSplit = plan.WasmSplit,
                SharedChunks = sharedChunks,
                BuiltApplicationDirectory = builtDirectory == null ? null : ApplicationDirectory(builtDirectory, plan),
                ManifestFile = manifest,
                Compression = compressed[i],
                SiteFiles = writtenSiteFiles,
                PreRendering = preRendering?.GetValueOrDefault(plan),
                CompilerWarnings = warnings.Concat(preRenderStep.WarningsOf(plan)).ToArray(),
                Sizes = ReportSizes(plan, output, compressed[i]),
            });
        }

        foreach (var result in results)
        {
            result.Applications = results;
        }

        return results[0];
    }

    /// <summary>
    /// What a build of a configuration does for <c>robots.txt</c>, the sitemap and prerendered
    /// pages; everything is off in a debug build. Every step that acts on those settings asks this.
    /// </summary>
    /// <param name="configuration">The kind of build.</param>
    internal SiteFeatures SiteFeaturesFor(FrontendConfiguration configuration)
        => configuration == FrontendConfiguration.Release ? _releaseFeatures : SiteFeatures.None;

    /// <summary>
    /// Asks the backend for the pages of the site, when this build lists or prerenders pages of
    /// any application - also when it builds only another one, because the sitemap is the whole
    /// site's. The backend is built first (from its project, in Release), so that the answer never
    /// comes from an earlier state of it; one named by its assembly alone is taken as it is, and
    /// the build says how old it is.
    /// </summary>
    /// <param name="features">What the build does.</param>
    /// <param name="backendProjectDirectory">The folder the caller builds into, or <c>null</c>.</param>
    /// <param name="cancellationToken">Stops the backend build and the program that asks.</param>
    /// <returns>The answer, to be disposed; <c>null</c> when the build needs none.</returns>
    /// <exception cref="FrontendBuildException">The backend is missing or does not build, or its
    /// class fails.</exception>
    internal async Task<BackendPages> AskForSitePagesAsync(SiteFeatures features, string backendProjectDirectory, CancellationToken cancellationToken)
    {
        if (!features.AnySitemap && !features.AnyPreRender)
        {
            return null;
        }

        var hasProject = !string.IsNullOrWhiteSpace(Options.BackendProjectPath);
        var assembly = await PrepareBackendAsync("Building the backend to ask it for the pages of the site ...", cancellationToken).ConfigureAwait(false);
        if (!hasProject && File.Exists(assembly))
        {
            _runner.Say($"Asking the backend for the pages of the site, as it was built at {File.GetLastWriteTime(assembly):yyyy-MM-dd HH:mm:ss} ('{assembly}'; with {nameof(PlatformFrontendOptions.BackendProjectPath)} set it is built first) ...");
        }

        var directory = hasProject ? Path.GetDirectoryName(Path.GetFullPath(Options.BackendProjectPath))
            : backendProjectDirectory != null ? Path.GetFullPath(backendProjectDirectory)
            : Path.GetDirectoryName(assembly);
        return await BackendPages.AskAsync(_runner, _toolsBaseDirectory, assembly, directory, Options.SitePagesTimeLimit, new Dictionary<string, string>(Options.BackendEnvironmentVariables), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What the prerendering step works with in a build: the real programs, and the backend the pages were asked of.</summary>
    private PreRenderTools CreatePreRenderTools(HostTools tools, BackendPages backendPages) => new()
    {
        Run = (program, arguments, directory, environment, token) => _runner.RunAsync(program, arguments, directory, environment, echo: false, token),
        StartBackend = async token => await PreRenderBackend.StartAsync(backendPages.BackendAssembly, backendPages.WorkingDirectory, Options.BackendEnvironmentVariables, Options.BackendStartTimeLimit, token).ConfigureAwait(false),
        DxPath = tools.DxPath,
        DxEnvironment = plan => CreateDxEnvironment(tools, plan),
        PagesAtOnce = Options.PreRenderPagesAtOnce ?? Math.Min(Environment.ProcessorCount, PlatformFrontendOptions.MostPreRenderPagesAtOnce),
        PageTimeLimit = Options.PreRenderPageTimeLimit,
        Say = _runner.Say,
    };

    /// <summary>
    /// Before anything is started: a release build says once what the settings of the options and
    /// the project file have to say about each other, and stops when one of them is wrong. A
    /// debug build acts on none of them, so it does not stop - a wrong address of the public site
    /// must not keep a developer from working - but says what would stop the release build.
    /// </summary>
    /// <exception cref="FrontendBuildException">A release build, and a setting is wrong or a
    /// needed one is missing.</exception>
    private void CheckSiteSettings(FrontendConfiguration configuration)
    {
        if (configuration != FrontendConfiguration.Release)
        {
            foreach (var problem in _settings.Problems)
            {
                _runner.Say("Warning: a release build would stop here: " + problem);
            }

            return;
        }

        if (!_saidSettingsNotes)
        {
            _saidSettingsNotes = true;
            foreach (var note in _settings.Notes)
            {
                _runner.Say(note);
            }
        }

        if (_settings.Problems.Count > 0)
        {
            throw new FrontendBuildException(string.Join(Environment.NewLine, _settings.Problems.Append("dx was not started.")));
        }
    }

    /// <summary>The route table of an application that needs one, as read from what was just built.</summary>
    /// <param name="plan">The application.</param>
    /// <param name="table">Its table, or <c>null</c> when the frontend holds none.</param>
    /// <returns><paramref name="table"/>.</returns>
    /// <exception cref="FrontendBuildException">There is none.</exception>
    internal FrontendRouteTable RequireRouteTable(ApplicationPlan plan, FrontendRouteTable table)
    {
        if (table != null)
        {
            return table;
        }

        var settings = _releaseFeatures.NeedingRouteTable(plan);
        throw new FrontendBuildException(
            $"The routes of {plan.Subject} in '{plan.FrontendDirectory}' are not known to the build, and {string.Join(", ", settings)} {(settings.Count == 1 ? "needs" : "need")} them. "
            + "Add the platform's Sitemap derive to the route enum its Router component is given: `use codebrix_webplatform::Sitemap;`, and `Sitemap` beside `Routable` in the enum's `#[derive(..)]`.");
    }

    /// <summary>
    /// THE ONE PLACE that decides whether a build reads an application's route table and records
    /// it in the frontend manifest: a release build in which a feature that needs the table is on
    /// for that application. A debug build never does, and records none that an earlier build
    /// left. With no such feature on, the manifest is the same as without route tables.
    /// </summary>
    internal bool NeedsRouteTable(ApplicationPlan plan, FrontendConfiguration configuration)
        => configuration == FrontendConfiguration.Release && RouteTableFeatures(plan);

    /// <summary>
    /// For a build of one application: adds the route tables the manifest holds of the OTHER
    /// applications that need one, so that they stay recorded, and says which has none yet.
    /// </summary>
    internal void KeepRecordedRouteTables(IDictionary<string, FrontendRouteTable> routeTables, ApplicationPlan built, FrontendConfiguration configuration, string builtDirectory)
    {
        var others = _plans.Where(p => !p.Application.Equals(built.Application) && NeedsRouteTable(p, configuration)).ToList();
        if (others.Count == 0)
        {
            return;
        }

        var recorded = RecordedRouteTables.Read(FrontendManifestWriter.GetPath(builtDirectory));
        foreach (var other in others)
        {
            if (recorded.TryGetValue(other.Application.Name, out var table))
            {
                routeTables[other.Application.Name] = table;
            }
            else
            {
                _runner.Say($"No route table is recorded for {other.Subject}, so its pages are not known to this build. Build every application once in Release (BuildAsync without a name); its route enum must derive Sitemap.");
            }
        }
    }

    /// <summary>The built frontend folder of a backend project folder, or <c>null</c> for none.</summary>
    /// <exception cref="FrontendBuildException">The folder is blank or does not exist.</exception>
    private static string ResolveBuiltDirectory(string backendProjectDirectory)
    {
        if (backendProjectDirectory == null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(backendProjectDirectory))
        {
            throw new FrontendBuildException("The backend project folder given to BuildAsync is blank. Name the backend project's folder (its content root), or pass null to leave the built sites where dx put them.");
        }

        var backend = Path.GetFullPath(backendProjectDirectory);
        if (!Directory.Exists(backend))
        {
            throw new FrontendBuildException(
                $"The backend project folder '{backend}' does not exist. BuildAsync takes the backend project's folder (its content root) and writes the built sites into its {BuiltFrontend.FolderName} folder.");
        }

        return BuiltFrontendWriter.GetDirectory(backend);
    }

    private static string ApplicationDirectory(string builtDirectory, ApplicationPlan plan)
        => plan.Application.IsDefault ? builtDirectory : Path.Combine(builtDirectory, plan.Application.Folder);

    /// <summary>
    /// Measures one application's WebAssembly files (with the sizes of the compressed copies
    /// written for them, if any) and writes the report to the output.
    /// </summary>
    private FrontendSizeReport ReportSizes(ApplicationPlan plan, string site, FrontendCompressionResult compression)
    {
        var problems = new List<string>();
        var report = SizeReportBuilder.Measure(site, PackageName(plan), compression?.Files, problems);
        foreach (var line in SizeReportBuilder.Describe(report, plan.Subject).Concat(problems.Select(p => "  " + p)))
        {
            _runner.Say(line);
        }

        return report;
    }

    /// <summary>
    /// Writes the compiler warnings dx reported for one application to the output (dx's own
    /// output is not shown for a build that succeeds).
    /// </summary>
    private void ReportCompilerWarnings(ApplicationPlan plan, IReadOnlyList<string> warnings)
    {
        if (warnings.Count == 0)
        {
            return;
        }

        _runner.Say($"The Rust compiler gave {warnings.Count} warning(s) for {plan.Subject}:");
        foreach (var warning in warnings)
        {
            foreach (var line in warning.Split('\n'))
            {
                _runner.Say("    " + line);
            }
        }
    }

    /// <summary>
    /// Writes the compressed copies of one application's files in the built frontend folder (the
    /// files dx built, nothing else) and says what it did.
    /// </summary>
    private FrontendCompressionResult CompressBuiltFiles(ApplicationPlan plan, string site, string applicationDirectory, FrontendCompression compression, IReadOnlyCollection<string> extensions, CancellationToken cancellationToken)
    {
        var files = Directory.EnumerateFiles(site, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(site, f)).ToList();
        var result = OutputCompressor.Compress(applicationDirectory, files, compression, extensions, cancellationToken);
        if (compression != FrontendCompression.None)
        {
            _runner.Say($"Compressed {result.Files.Count} files of {plan.Subject} in {BuiltFrontend.FolderName} ({compression}) in {result.Elapsed.TotalSeconds:0.0} s: {result.OriginalBytes} bytes"
                + (result.BrotliFileCount > 0 ? $", {result.BrotliBytes} with Brotli" : string.Empty)
                + (result.GzipFileCount > 0 ? $", {result.GzipBytes} with gzip" : string.Empty) + ".");
        }

        return result;
    }

    /// <summary>
    /// Writes an ADDITIONAL file of the build program's own - generated notices, for example -
    /// into the built frontend folder (<see cref="BuiltFrontend.FolderName"/> in the backend
    /// project folder), with the compressed copies <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/>
    /// would write for a file of its extension: <see cref="PlatformFrontendOptions.CompressOutput"/>
    /// for <paramref name="configuration"/> (by default Brotli and gzip for Release, none for
    /// Debug) and <see cref="PlatformFrontendOptions.CompressibleExtensions"/>, each copy only
    /// when it is smaller. Copies of an earlier version of the file that are not written again
    /// are removed, so no stale copy is ever served. The platform backend serves the file like
    /// the sites' files (at the address of its path in the folder).
    /// <para>
    /// THE FILE DOES NOT SURVIVE A BUILD THAT REPLACES ITS PLACE: a full build
    /// (<see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/>) and a build
    /// of the root application remove it, like everything else in the folder that the build did
    /// not write; a build of a named application leaves it alone. Write it after every build,
    /// with the build's configuration.
    /// </para>
    /// </summary>
    /// <param name="backendProjectDirectory">The backend project's folder (the backend's content
    /// root), as for <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/>;
    /// it must exist. The built frontend folder is created when missing.</param>
    /// <param name="relativePath">Where the file goes, relative to the built frontend folder,
    /// with <c>/</c> (or <c>\</c>) separators: <c>THIRD-PARTY-NOTICES.txt</c>, or
    /// <c>legal/NOTICES.txt</c>.</param>
    /// <param name="content">The file's bytes.</param>
    /// <param name="configuration">The kind of build the file belongs to (it decides the
    /// compression when <see cref="PlatformFrontendOptions.CompressOutput"/> is not set).</param>
    /// <param name="cancellationToken">Stops the compression.</param>
    /// <returns>What was compressed, in the result form of a build: <see cref="FrontendCompressionResult.Files"/>
    /// holds the file (path relative to the built frontend folder) when its extension is
    /// compressible and copies were asked for, and is empty otherwise;
    /// <see cref="FrontendCompressionResult.RemovedCopyCount"/> counts the earlier copies that
    /// were removed and not written again.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
    /// <exception cref="FrontendBuildException">The backend project folder is blank or missing;
    /// the path is blank, rooted, has a <c>.</c> or <c>..</c> segment, is the manifest
    /// (<see cref="FrontendManifest.FileName"/> at the top), a <c>.gitignore</c>, a <c>.br</c> /
    /// <c>.gz</c> name, a folder, inside a registered named application's folder or the folder of
    /// the prerendered pages (<see cref="PreRenderedPages.FolderName"/>), a file of
    /// the root application's built site (in dx's output folder of either configuration), or, in
    /// a release build, <c>robots.txt</c> while <see cref="PlatformFrontendOptions.RobotsTxt"/> is
    /// on or a <c>sitemap*.xml</c> while <see cref="PlatformFrontendOptions.Sitemap"/> is;
    /// <see cref="PlatformFrontendOptions.CompressOutput"/> or
    /// <see cref="PlatformFrontendOptions.CompressibleExtensions"/> is wrong as for a build; or
    /// the file or a copy could not be written.</exception>
    public FrontendCompressionResult WriteBuiltFile(string backendProjectDirectory, string relativePath, byte[] content, FrontendConfiguration configuration = FrontendConfiguration.Release, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        RequireCompressOutput();
        var compression = EffectiveCompression(Options.CompressOutput, configuration);
        var extensions = OutputCompressor.RequireExtensions(Options.CompressibleExtensions);
        var builtDirectory = ResolveBuiltDirectory(backendProjectDirectory)
            ?? throw new FrontendBuildException("WriteBuiltFile needs the backend project folder (its content root); it was null.");
        var relative = RequireAdditionalFilePath(relativePath);
        var setting = relative.Contains('/') ? null : SiteFileNames.SettingFor(relative, SiteFeaturesFor(configuration));
        if (setting != null)
        {
            throw new FrontendBuildException($"'{relative}' is a file the build writes itself, because {setting} is on. Give the additional file another name, or switch {setting} off to write your own.");
        }

        var path = Path.Combine(builtDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
        if (Directory.Exists(path))
        {
            throw new FrontendBuildException($"'{relative}' is a folder in {BuiltFrontend.FolderName}, not a file. Name a file.");
        }

        var root = _plans.FirstOrDefault(p => p.Application.IsDefault);
        if (root != null)
        {
            foreach (var kind in new[] { FrontendConfiguration.Release, FrontendConfiguration.Debug })
            {
                if (File.Exists(Path.Combine(GetOutputDirectory(root, kind), relative.Replace('/', Path.DirectorySeparatorChar))))
                {
                    throw new FrontendBuildException(
                        $"'{relative}' is a file of the root application's built site (dx's output holds it); the built sites belong to the build. Give the additional file another name.");
                }
            }
        }

        var copies = new[] { path + OutputCompressor.BrotliSuffix, path + OutputCompressor.GzipSuffix };
        var before = copies.Where(File.Exists).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildOutputFolder.EnsureIgnoreFile(builtDirectory);
            foreach (var copy in before)
            {
                File.Delete(copy);
            }

            File.WriteAllBytes(path, content);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            throw new FrontendBuildException($"'{path}' could not be written: {e.Message}", e);
        }

        var result = OutputCompressor.Compress(builtDirectory, new[] { relative }, compression, extensions, cancellationToken, removeStaleCopies: false);
        var removed = before.Count(c => !File.Exists(c));
        return new FrontendCompressionResult(result.Compression, result.Files, result.RemovedCopyCount + removed, result.Elapsed);
    }

    /// <summary>
    /// Writes an additional text file into the built frontend folder, as UTF-8 without a byte
    /// order mark, exactly as <see cref="WriteBuiltFile(string, string, byte[], FrontendConfiguration, CancellationToken)"/>
    /// writes bytes (same rules, same copies, same lifetime).
    /// </summary>
    /// <param name="backendProjectDirectory">The backend project's folder (the backend's content root).</param>
    /// <param name="relativePath">Where the file goes, relative to the built frontend folder.</param>
    /// <param name="text">The file's text, written as it is (line endings included).</param>
    /// <param name="configuration">The kind of build the file belongs to.</param>
    /// <param name="cancellationToken">Stops the compression.</param>
    /// <returns>What was compressed (see the byte form).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FrontendBuildException">As for the byte form.</exception>
    public FrontendCompressionResult WriteBuiltFile(string backendProjectDirectory, string relativePath, string text, FrontendConfiguration configuration = FrontendConfiguration.Release, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return WriteBuiltFile(backendProjectDirectory, relativePath, new UTF8Encoding(false).GetBytes(text), configuration, cancellationToken);
    }

    /// <summary>
    /// Checks the path of an additional file and returns it relative to the built frontend
    /// folder with <c>/</c> separators.
    /// </summary>
    /// <exception cref="FrontendBuildException">It is not a path the build program may write.</exception>
    private string RequireAdditionalFilePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new FrontendBuildException("The path of the additional file is blank. Name the file relative to " + BuiltFrontend.FolderName + ", such as \"THIRD-PARTY-NOTICES.txt\".");
        }

        var normal = relativePath.Replace('\\', '/');
        if (Path.IsPathRooted(relativePath) || normal.StartsWith('/') || (normal.Length >= 2 && normal[1] == ':'))
        {
            throw new FrontendBuildException($"The path of the additional file, '{relativePath}', is rooted. Name it relative to {BuiltFrontend.FolderName}.");
        }

        var segments = normal.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s == "." || s == ".."))
        {
            throw new FrontendBuildException($"The path of the additional file, '{relativePath}', has a '.' or '..' segment; an additional file stays inside {BuiltFrontend.FolderName}. Name it relative to that folder without them.");
        }

        var relative = string.Join('/', segments);
        var name = segments[^1];
        if (segments.Length == 1 && string.Equals(name, FrontendManifest.FileName, StringComparison.OrdinalIgnoreCase))
        {
            throw new FrontendBuildException($"'{relative}' is the frontend manifest, which the build writes. Give the additional file another name.");
        }

        if (string.Equals(name, BuildOutputFolder.IgnoreFileName, StringComparison.OrdinalIgnoreCase))
        {
            throw new FrontendBuildException($"'{relative}' is a .gitignore; the build keeps {BuiltFrontend.FolderName}'s own and writes no other. Give the additional file another name.");
        }

        if (PreRenderedPages.IsInFolder(relative))
        {
            throw new FrontendBuildException($"'{relative}' has the name '{PreRenderedPages.FolderName}', the folder the build keeps an application's prerendered pages in; the backend never serves anything under that name. Give the additional file another place.");
        }

        if (OutputCompressor.IsCopyName(name))
        {
            throw new FrontendBuildException($"'{relative}' is the name of a compressed copy (.br / .gz); the copies are written beside the file. Write the file itself.");
        }

        var named = Applications.Named.FirstOrDefault(a => segments.Length > 1 && string.Equals(a.Folder, segments[0], StringComparison.OrdinalIgnoreCase));
        if (named != null)
        {
            throw new FrontendBuildException($"'{relative}' is inside the folder of the application '{named.Name}', which belongs to its build. Put the additional file outside the applications' folders.");
        }

        if (segments.Length == 1 && Applications.Named.Any(a => string.Equals(a.Folder, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new FrontendBuildException($"'{relative}' is the name of the application '{name}''s folder. Give the additional file another name.");
        }

        return relative;
    }

    /// <summary>Refuses a <see cref="PlatformFrontendOptions.SitePagesTimeLimit"/> that is no time to wait.</summary>
    /// <exception cref="FrontendBuildException">It is not one.</exception>
    private void RequireSitePagesTimeLimit()
    {
        var limit = Options.SitePagesTimeLimit;
        if (limit != Timeout.InfiniteTimeSpan && (limit <= TimeSpan.Zero || limit.TotalMilliseconds > int.MaxValue))
        {
            throw new FrontendBuildException($"PlatformFrontendOptions.SitePagesTimeLimit is {limit}. Set it to a time of more than zero and at most {TimeSpan.FromMilliseconds(int.MaxValue).Days} days, or to Timeout.InfiniteTimeSpan for no limit.");
        }
    }

    /// <summary>Refuses options for prerendering that no build can follow.</summary>
    /// <exception cref="FrontendBuildException">One of them is such.</exception>
    private void RequirePreRenderOptions()
    {
        if (Options.PreRenderPagesAtOnce is < 1)
        {
            throw new FrontendBuildException($"PlatformFrontendOptions.PreRenderPagesAtOnce is {Options.PreRenderPagesAtOnce}. Set it to at least 1, or leave it unset for as many pages as the machine has processors.");
        }

        var page = Options.PreRenderPageTimeLimit;
        if (page < TimeSpan.FromSeconds(1) || page > TimeSpan.FromHours(1) || page.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            throw new FrontendBuildException($"PlatformFrontendOptions.PreRenderPageTimeLimit is {page}. Set it to whole seconds, from one second to one hour.");
        }

        var start = Options.BackendStartTimeLimit;
        if (start != Timeout.InfiniteTimeSpan && start <= TimeSpan.Zero)
        {
            throw new FrontendBuildException($"PlatformFrontendOptions.BackendStartTimeLimit is {start}. Set it to a time of more than zero, or to Timeout.InfiniteTimeSpan for no limit.");
        }

        var wrong = Options.BackendEnvironmentVariables.Keys.FirstOrDefault(k => string.IsNullOrWhiteSpace(k) || k.Contains('=') || k.Contains('\0'));
        if (wrong != null)
        {
            throw new FrontendBuildException($"PlatformFrontendOptions.BackendEnvironmentVariables has an entry named \"{wrong}\", which cannot be the name of an environment variable.");
        }
    }

    /// <summary>Refuses a <see cref="PlatformFrontendOptions.CompressOutput"/> that is not a <see cref="FrontendCompression"/> value.</summary>
    /// <exception cref="FrontendBuildException">It is not one.</exception>
    private void RequireCompressOutput()
    {
        if (Options.CompressOutput.HasValue && !Enum.IsDefined(Options.CompressOutput.Value))
        {
            throw new FrontendBuildException(
                $"PlatformFrontendOptions.CompressOutput is {(int)Options.CompressOutput.Value}, which is not a FrontendCompression value. Set it to None, Brotli, Gzip or BrotliAndGzip, or leave it unset (null: Brotli and gzip for a release build, none for a debug build).");
        }
    }

    /// <summary>Builds one application's site with dx and returns where dx left it.</summary>
    private async Task<(string Output, bool Shrunk, WasmOptSource Source, IReadOnlyList<string> Warnings, int SharedChunks)> BuildOneAsync(ApplicationPlan plan, FrontendConfiguration configuration, bool preRender, HostTools tools, CancellationToken cancellationToken)
    {
        var shrinkPlan = ShrinkPlan.Decide(configuration, Options.Shrink, plan.WasmSplit);
        var frontend = plan.FrontendDirectory;
        var environment = CreateDxEnvironment(tools, plan);
        environment[ShrinkPlan.SkipVariable] = shrinkPlan.SkipVariableValue;
        SharedChunkSettings.Apply(environment, plan);
        var source = shrinkPlan.NeedsWasmOpt || shrinkPlan.SkipRequested ? await FindWasmOptAsync(cancellationToken).ConfigureAwait(false) : WasmOptSource.Missing;
        if (shrinkPlan.NeedsWasmOpt && source == WasmOptSource.Missing)
        {
            throw new FrontendBuildException(PrerequisiteRules.DescribeWasmOpt(source, HostTools.CurrentRuntimeIdentifier).Message);
        }

        var dxOutput = Path.Combine(frontend, "target", "dx");
        if (Directory.Exists(dxOutput))
        {
            Directory.Delete(dxOutput, recursive: true);
        }

        var what = plan.Subject;
        var splitting = plan.WasmSplit ? ", bundle splitting" : string.Empty;
        _runner.Say(configuration == FrontendConfiguration.Release
            ? (shrinkPlan.SkipRequested ? $"Building {what}, unshrunk (cargo, wasm-bindgen, Tailwind; Shrink is false) ..." : $"Building {what} (cargo, wasm-bindgen{splitting}, wasm-opt, Tailwind) ...")
            : (plan.WasmSplit ? $"Building {what} for development (cargo, wasm-bindgen{splitting}, wasm-opt, Tailwind) ..." : $"Building {what} for development (cargo, wasm-bindgen, Tailwind) ..."));
        var arguments = GetDxBuildArguments(configuration, plan.Application.Name, plan.WasmSplit, Options.KeepFunctionNames, preRender);
        var result = await _runner.RunAsync(tools.DxPath, arguments, frontend, environment, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        var output = GetOutputDirectory(plan, configuration);
        if (!result.Succeeded || !File.Exists(Path.Combine(output, "index.html")))
        {
            throw new FrontendBuildException($"The build of {what} failed:" + Environment.NewLine + OutputText.Tail(result.Output, 60));
        }

        var sharedChunks = plan.WasmSplit ? SharedChunkSettings.ReportedChunks(result.Output) : 0;
        if (sharedChunks == null)
        {
            throw new FrontendBuildException(SharedChunkSettings.MismatchMessage(what) + OutputText.Tail(result.Output, 30));
        }

        var warnings = DxCompilerWarnings.Read(result.Output);
        ReportCompilerWarnings(plan, warnings);
        var dxShrank = shrinkPlan.DxRanWasmOpt(configuration, result.Output);
        if (dxShrank && ReportsShrinkFailure(result.Output))
        {
            throw new FrontendBuildException($"dx built {what}, but wasm-opt failed and the WebAssembly was left unshrunk:" + Environment.NewLine + OutputText.Tail(result.Output, 60));
        }

        if (shrinkPlan.LibraryShrinks)
        {
            await ShrinkFilesAsync(output, source, cancellationToken).ConfigureAwait(false);
        }

        CompiledRouteTable.RemoveFromSite(output);
        return (output, dxShrank || shrinkPlan.LibraryShrinks, source, warnings, sharedChunks.Value);
    }

    /// <summary>
    /// Runs <c>dx serve</c> with hot reload for the application that has no name - or, when
    /// there is none, for the only application. See <see cref="ServeAsync(string, CancellationToken)"/>.
    /// </summary>
    /// <param name="cancellationToken">Stops dx.</param>
    /// <returns>dx's exit code.</returns>
    /// <exception cref="FrontendBuildException">Several applications have names and none is
    /// without one (the message lists them), or the frontend folder, a program or the libgit2
    /// library is missing.</exception>
    public Task<int> ServeAsync(CancellationToken cancellationToken = default) => ServeAsync(null, cancellationToken);

    /// <summary>
    /// Runs <c>dx serve</c> with hot reload in one application's frontend folder, with the same
    /// environment as <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> (the libgit2 library included), the application's
    /// base path when it has a name, and its serve features, until it ends or is cancelled. Its
    /// output goes to <see cref="PlatformFrontendOptions.Output"/>. Nothing is compressed and
    /// nothing is written into the backend project's <c>frontend-built</c> folder
    /// (<see cref="PlatformFrontendOptions.CompressOutput"/> is for
    /// <see cref="BuildAsync(FrontendConfiguration, string, CancellationToken)"/> only). The
    /// <c>.gitignore</c> files of <c>target</c> and <c>assets/generated</c> are written first,
    /// as materializing writes them. Call <see cref="MaterializeAsync"/> first.
    /// </summary>
    /// <param name="applicationName">The application to run. <c>null</c> or empty: the
    /// application that has no name; when there is none and there is exactly one application,
    /// that one.</param>
    /// <param name="cancellationToken">Stops dx.</param>
    /// <returns>dx's exit code.</returns>
    /// <exception cref="FrontendBuildException">There is no application of that name, or no name
    /// was given and it cannot be told which is meant (the message lists the names); the
    /// frontend folder is missing; something dx serve needs is missing on this machine - checked
    /// before dx is started, with <see cref="CheckPrerequisitesAsync"/>: Rust, the packaged
    /// Tailwind, dx and wasm-bindgen, the libgit2 library (the message lists each with how to fix
    /// it); the frontend's Cargo.lock names a version of a crate the vendor folder no longer holds (the message gives the
    /// command that brings it in step); or its <c>Dioxus.toml</c> moves the Tailwind stylesheets.</exception>
    public async Task<int> ServeAsync(string applicationName, CancellationToken cancellationToken = default)
    {
        var plan = FindPlan(applicationName, forServe: true);
        var frontend = RequireFrontend(plan);
        RequireFixedStylesheetPaths(plan, "dx was not started.");
        await RefreshAddedCratesAsync(new[] { plan }, cancellationToken).ConfigureAwait(false);
        RequireLockFilesInStep(new[] { plan });
        await RequirePrerequisitesAsync("dx serve", false, cancellationToken).ConfigureAwait(false);
        var tools = FindHostTools();
        var arguments = new List<string> { "serve", "--platform", "web" };
        if (!plan.Application.IsDefault)
        {
            arguments.Add("--base-path");
            arguments.Add(plan.Application.BasePath);
        }

        if (plan.ServeFeatures.Count > 0)
        {
            arguments.Add("--features");
            arguments.Add(string.Join(",", plan.ServeFeatures));
        }

        EnsureFrontendIgnoreFiles(plan);
        _runner.Say($"Starting dx serve{(plan.IsOneOfSeveral ? " for " + plan.Subject : string.Empty)} (Ctrl+C stops it) ...");
        using var watcher = Options.CrateMode == CrateMode.ApplicationAddsCrates
            ? AddedCratesWatcher.Start(plan.FrontendDirectory, token => RefreshAddedCratesWhileServingAsync(plan, token), _runner.Say, AddedCratesWatchDelay, cancellationToken)
            : null;
        var result = await _runner.RunAsync(tools.DxPath, arguments, frontend, CreateDxEnvironment(tools, plan), cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.ExitCode;
    }

    /// <summary>
    /// Where dx leaves the first application's site for a configuration:
    /// <c>target/dx/&lt;package name&gt;/&lt;release|debug&gt;/web/public</c> in the frontend folder.
    /// </summary>
    /// <param name="configuration">The kind of build.</param>
    /// <returns>The folder, as a full path.</returns>
    /// <exception cref="FrontendBuildException">The frontend's Cargo.toml is missing or names no package.</exception>
    public string GetOutputDirectory(FrontendConfiguration configuration) => GetOutputDirectory(_plans[0], configuration);

    /// <summary>
    /// Where dx leaves an application's site for a configuration:
    /// <c>target/dx/&lt;package name&gt;/&lt;release|debug&gt;/web/public</c> in its frontend folder.
    /// </summary>
    /// <param name="applicationName">The application's name; <c>null</c> or empty for the one without a name.</param>
    /// <param name="configuration">The kind of build.</param>
    /// <returns>The folder, as a full path.</returns>
    /// <exception cref="FrontendBuildException">There is no application of that name, or its
    /// Cargo.toml is missing or names no package.</exception>
    public string GetOutputDirectory(string applicationName, FrontendConfiguration configuration)
        => GetOutputDirectory(FindPlan(applicationName, forServe: false), configuration);

    private string GetOutputDirectory(ApplicationPlan plan, FrontendConfiguration configuration)
        => Path.Combine(plan.FrontendDirectory, "target", "dx", PackageName(plan), configuration == FrontendConfiguration.Release ? "release" : "debug", "web", "public");

    /// <summary>The package name of an application's frontend crate.</summary>
    /// <exception cref="FrontendBuildException">The frontend's Cargo.toml is missing or names no package.</exception>
    private static string PackageName(ApplicationPlan plan)
    {
        var frontend = RequireFrontend(plan);
        string name;
        try
        {
            name = CargoManifest.Load(Path.Combine(frontend, CargoManifest.FileName)).Package?.Name;
        }
        catch (Exception exception) when (exception is RustToolsException or IOException or FormatException)
        {
            throw new FrontendBuildException($"The frontend's {CargoManifest.FileName} could not be read: {exception.Message}", exception);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new FrontendBuildException($"The frontend's {CargoManifest.FileName} has no [package] name.");
        }

        return name;
    }

    /// <summary>
    /// Finds an application's plan by name. No name: the application that has none; for
    /// <paramref name="forServe"/>, when there is none and there is exactly one application,
    /// that one.
    /// </summary>
    private ApplicationPlan FindPlan(string applicationName, bool forServe)
    {
        var names = string.Join(", ", _plans.Select(p => p.Application.IsDefault ? ApplicationPlan.RootApplicationText + " (no name)" : "'" + p.Application.Name + "'"));
        if (!string.IsNullOrEmpty(applicationName) && !string.Equals(applicationName, FrontendApplication.DefaultName, StringComparison.Ordinal))
        {
            return _plans.FirstOrDefault(p => !p.Application.IsDefault && string.Equals(p.Application.Name, applicationName, StringComparison.Ordinal))
                ?? throw new FrontendBuildException($"There is no frontend application named '{applicationName}'. The applications are: {names}.");
        }

        var unnamed = _plans.FirstOrDefault(p => p.Application.IsDefault);
        if (unnamed != null)
        {
            return unnamed;
        }

        if (forServe && string.IsNullOrEmpty(applicationName) && _plans.Count == 1)
        {
            return _plans[0];
        }

        throw new FrontendBuildException(string.IsNullOrEmpty(applicationName) && forServe
            ? $"Name the frontend application to run: every application has a name, and there are several ({names})."
            : $"There is no root application (a frontend application without a name). The applications are: {names}.");
    }

    /// <summary>
    /// Refuses a frontend whose <c>Dioxus.toml</c> sets <c>tailwind_input</c> or
    /// <c>tailwind_output</c> to another path than the platform's fixed one.
    /// </summary>
    /// <param name="plan">The application.</param>
    /// <param name="consequence">The sentence that ends the message ("Nothing was written.").</param>
    /// <exception cref="FrontendBuildException">It does.</exception>
    private static void RequireFixedStylesheetPaths(ApplicationPlan plan, string consequence)
    {
        var problem = DioxusTailwindSettings.DescribeProblem(plan.FrontendDirectory);
        if (problem != null)
        {
            throw new FrontendBuildException(problem + " " + consequence);
        }
    }

    /// <summary>
    /// Writes the <c>.gitignore</c> of the build-owned folders of a frontend that the build does
    /// not otherwise write into itself: <c>target</c> (cargo's and dx's output; <c>cargo clean</c>
    /// removes it with the folder, and it comes back here) and <c>assets/generated</c> (when it
    /// exists or the frontend has a Tailwind input, so that dx will write the stylesheet there).
    /// </summary>
    private static void EnsureFrontendIgnoreFiles(ApplicationPlan plan)
    {
        BuildOutputFolder.EnsureIgnoreFile(plan.TargetDirectory);
        if (Directory.Exists(plan.GeneratedAssetsDirectory) || File.Exists(plan.TailwindInputFile))
        {
            BuildOutputFolder.EnsureIgnoreFile(plan.GeneratedAssetsDirectory);
        }
    }

    /// <summary>
    /// The environment dx runs with. PATH starts with the folder of the packaged Tailwind program
    /// (<see cref="PackagedTailwind"/>), then the folder of the packaged wasm-opt (when the package
    /// has one for this machine) and then the folder of wasm-bindgen, so those are the ones dx
    /// finds - a Tailwind installed on the machine is never the one dx runs; DX_HOME is
    /// the application's <c>target/dx-home</c>; and the folder holding the libgit2 library dx needs to start (<see cref="Libgit2Directory"/>) goes first on the
    /// loader's search variable - LD_LIBRARY_PATH on Linux, DYLD_LIBRARY_PATH on macOS, PATH on
    /// Windows. Only dx's process gets these.
    /// </summary>
    /// <exception cref="FrontendBuildException">The packaged Tailwind program was not found, or
    /// libgit2 could not be supplied.</exception>
    internal Dictionary<string, string> CreateDxEnvironment(HostTools tools, ApplicationPlan plan = null)
    {
        plan ??= _plans[0];
        var tailwindProblem = PackagedTailwind.TryLocate(_toolsBaseDirectory, tools.RuntimeIdentifier ?? HostTools.CurrentRuntimeIdentifier, out var tailwind);
        if (tailwindProblem != null)
        {
            throw new FrontendBuildException(tailwindProblem);
        }

        var path = tools.WasmBindgenDirectory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        if (WasmShrinkTool.IsAvailable)
        {
            path = WasmShrinkTool.GetToolDirectory() + Path.PathSeparator + path;
        }

        path = tailwind.Directory + Path.PathSeparator + path;

        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = path,
            ["DX_HOME"] = plan.DxHomeDirectory,
        };
        var problem = PrepareLibgit2(tools, out var supply, plan);
        if (problem != null)
        {
            throw new FrontendBuildException(problem);
        }

        supply.ApplyTo(environment);
        return environment;
    }

    /// <summary>
    /// Prepares the libgit2 library for a dx (<see cref="Libgit2Supply.Prepare"/>), with the
    /// commit and version the CodeBrix.LibGit2 package reports for itself.
    /// </summary>
    /// <returns><c>null</c> when prepared, otherwise what to do.</returns>
    internal string PrepareLibgit2(HostTools tools, out Libgit2Supply supply, ApplicationPlan plan = null)
    {
        var version = GlobalSettings.Version;
        var packageVersion = version.InformationalVersion ?? string.Empty;
        var plus = packageVersion.IndexOf('+');
        return Libgit2Supply.Prepare(
            tools.DxPath,
            tools.RuntimeIdentifier ?? HostTools.CurrentRuntimeIdentifier,
            _toolsBaseDirectory,
            Path.Combine((plan ?? _plans[0]).DxHomeDirectory, "libgit2"),
            version.LibGit2CommitSha,
            plus < 0 ? packageVersion : packageVersion.Substring(0, plus),
            out supply);
    }

    /// <summary>
    /// True when dx's output says that wasm-opt ran and failed. dx does not treat that as an
    /// error: it logs it, keeps the unshrunk file and reports a successful build.
    /// </summary>
    /// <param name="dxOutput">Everything dx wrote.</param>
    internal static bool ReportsShrinkFailure(string dxOutput)
        => (dxOutput ?? string.Empty).Contains(ShrinkFailureText, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Says where the wasm-opt that shrinks the WebAssembly comes from: the
    /// CodeBrix.WebPlatform.WasmShrink package, else one installed on PATH, else none.
    /// </summary>
    internal async Task<WasmOptSource> FindWasmOptAsync(CancellationToken cancellationToken)
    {
        if (WasmShrinkTool.IsAvailable)
        {
            return WasmOptSource.Package;
        }

        var installed = await _runner.RunAsync(WasmShrinkTool.ToolName, new[] { "--version" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        return installed.Succeeded ? WasmOptSource.Installed : WasmOptSource.Missing;
    }

    private static string RequireFrontend(ApplicationPlan plan)
    {
        var frontend = plan.FrontendDirectory;
        if (!File.Exists(Path.Combine(frontend, CargoManifest.FileName)))
        {
            throw new FrontendBuildException($"'{frontend}' is not a frontend folder: it has no {CargoManifest.FileName}.");
        }

        return frontend;
    }

    /// <summary>The backend's assembly: built now in Release when the options name its project, otherwise the one they name.</summary>
    /// <param name="message">The progress line of the build.</param>
    /// <param name="cancellationToken">Stops the build.</param>
    private async Task<string> PrepareBackendAsync(string message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Options.BackendProjectPath))
        {
            if (string.IsNullOrWhiteSpace(Options.BackendAssemblyPath))
            {
                throw new FrontendBuildException("Name the backend in the options: BackendProjectPath (built in Release, then read) or BackendAssemblyPath (read as it is).");
            }

            return Path.GetFullPath(Options.BackendAssemblyPath);
        }

        var project = Path.GetFullPath(Options.BackendProjectPath);
        if (!File.Exists(project))
        {
            throw new FrontendBuildException($"The backend project '{project}' does not exist.");
        }

        _runner.Say(message);
        var build = await _runner.RunAsync(
            "dotnet",
            new[] { "build", project, "--configuration", "Release", "--nologo", "--verbosity", "quiet" },
            Path.GetDirectoryName(project),
            echo: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!build.Succeeded)
        {
            throw new FrontendBuildException("Building the backend failed:" + Environment.NewLine + OutputText.Tail(build.Output, 40));
        }

        var assembly = string.IsNullOrWhiteSpace(Options.BackendAssemblyPath)
            ? await ResolveTargetPathAsync(project, cancellationToken).ConfigureAwait(false)
            : Path.GetFullPath(Options.BackendAssemblyPath);
        if (!File.Exists(assembly))
        {
            throw new FrontendBuildException($"The backend was built, but '{assembly}' does not exist. Set BackendAssemblyPath to the assembly the build produces.");
        }

        return assembly;
    }

    /// <summary>Asks MSBuild where the Release build of a project puts its assembly.</summary>
    internal async Task<string> ResolveTargetPathAsync(string project, CancellationToken cancellationToken)
    {
        var query = await _runner.RunAsync(
            "dotnet",
            new[] { "msbuild", project, "-getProperty:TargetPath", "-property:Configuration=Release", "-nologo" },
            Path.GetDirectoryName(project),
            echo: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        var path = query.Succeeded
            ? query.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault()
            : null;
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new FrontendBuildException($"Where the build of '{project}' puts its assembly could not be worked out (a project with several target frameworks has no single one). Set BackendAssemblyPath.");
        }

        return path;
    }

    /// <summary>
    /// The arguments, after the file and the level, that this library runs wasm-opt with when it
    /// shrinks a debug build: the WebAssembly features dx enables too, then <c>--strip-debug</c>,
    /// or <c>--debuginfo</c> for a build that keeps the function names (wasm-opt writes the
    /// <c>name</c> section only with it).
    /// </summary>
    /// <param name="keepFunctionNames"><see cref="PlatformFrontendOptions.KeepFunctionNames"/>.</param>
    internal static IReadOnlyList<string> GetWasmOptArguments(bool keepFunctionNames)
        => WasmOptArguments.Append(keepFunctionNames ? "--debuginfo" : "--strip-debug").ToList();

    private async Task ShrinkFilesAsync(string site, WasmOptSource source, CancellationToken cancellationToken)
    {
        var program = source == WasmOptSource.Package ? WasmShrinkTool.GetExecutablePath() : WasmShrinkTool.ToolName;
        foreach (var file in Directory.EnumerateFiles(site, "*.wasm", SearchOption.AllDirectories).ToList())
        {
            _runner.Say($"Shrinking {Path.GetFileName(file)} ...");
            var arguments = new List<string> { file, "-Oz", "-o", file };
            arguments.AddRange(GetWasmOptArguments(Options.KeepFunctionNames));
            var result = await _runner.RunAsync(program, arguments, site, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                throw new FrontendBuildException($"wasm-opt failed on '{file}':" + Environment.NewLine + OutputText.Tail(result.Output, 30));
            }
        }
    }
}
