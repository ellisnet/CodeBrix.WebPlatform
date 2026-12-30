using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.RustTools;
using CodeBrix.RustTools.Projects;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Internal;
using CodeBrix.WebPlatform.FrontendBuilder.SharedCrate;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// A frontend compiled for the machine that builds the site: the program that draws the pages of
/// the application, one page each time it is run (the shared Rust crate's
/// <c>prerender/renderer</c>). It is compiled after dx's build, which writes the stylesheet the
/// names of the assets are made from and completes the <c>Cargo.lock</c>, and only then does dx
/// fill the assets' addresses in (<c>dx tools assets</c>), which are then those of dx's build.
/// </summary>
internal static class NativeFrontend
{
    /// <summary>The cargo feature of the shared crate that both builds of a prerendered frontend have on.</summary>
    internal const string Feature = SharedRustCrate.CrateName + "/prerender";

    /// <summary>
    /// The cargo profile. One of its own, given on the command line, so that a frontend's
    /// Cargo.toml needs none: an application's release profile is made for a small download (slow
    /// to compile) and may leave out what this program needs, unwinding and the symbols dx finds
    /// the assets by. It inherits <c>release</c> and not <c>dev</c>, because Dioxus's debug
    /// checks stop on pages a browser draws.
    /// </summary>
    internal const string Profile = "codebrix-prerender";

    /// <summary>The variable Dioxus reads the name an application is served below from, when it is compiled.</summary>
    internal const string AssetRootVariable = "DIOXUS_ASSET_ROOT";

    /// <summary>A part of what the program answers when it is run without a page to draw (<c>order.rs</c>).</summary>
    internal const string UsageText = "compiled for the machine that builds the site";

    private static readonly string[] ProfileSettings =
    {
        "inherits=\"release\"", "opt-level=1", "lto=\"off\"", "codegen-units=16", "incremental=true", "panic=\"unwind\"", "debug=false", "strip=\"none\"",
    };

    /// <summary>How long the program may take to answer that it was given no page.</summary>
    private static readonly TimeSpan AnswerTime = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Before dx: refuses a frontend that does not have the shared crate, whose feature both
    /// builds switch on.
    /// </summary>
    /// <exception cref="FrontendBuildException">It has not.</exception>
    internal static void RequireSharedCrate(ApplicationPlan plan)
    {
        CargoManifest manifest;
        try
        {
            manifest = CargoManifest.Load(Path.Combine(plan.FrontendDirectory, CargoManifest.FileName));
        }
        catch (Exception exception) when (exception is RustToolsException or IOException or FormatException)
        {
            throw new FrontendBuildException($"The {CargoManifest.FileName} of {plan.Subject} could not be read: {exception.Message}", exception);
        }

        if (!manifest.Dependencies.Any(d => d.Name == SharedRustCrate.CrateName && d.Kind == CargoDependencyKind.Normal && string.IsNullOrEmpty(d.Target)))
        {
            throw new FrontendBuildException(
                $"{nameof(PlatformFrontendOptions.PreRender)} is on for {plan.Subject}, and its {CargoManifest.FileName} in '{plan.FrontendDirectory}' does not name the platform's shared crate in [dependencies]. "
                + $"Add `{SharedRustCrate.CrateName} = {{ path = \"platform/{SharedRustCrate.CrateName}\" }}` there and start the application with `codebrix_webplatform::launch(App);`. dx was not started.");
        }
    }

    /// <summary>The arguments of <c>cargo</c>.</summary>
    /// <param name="binary">The program of the package to compile.</param>
    internal static IReadOnlyList<string> GetCargoArguments(string binary)
    {
        //--locked: dx has just built with the same lock file, which this build must leave as it is.
        var arguments = new List<string> { "build", "--offline", "--locked", "--bin", binary, "--features", Feature, "--profile", Profile };
        foreach (var setting in ProfileSettings)
        {
            arguments.Add("--config");
            arguments.Add($"profile.{Profile}.{setting}");
        }

        arguments.Add("--message-format=json");
        return arguments;
    }

    /// <summary>The environment of <c>cargo</c>: the machine's own, but for what would change the kind of build.</summary>
    internal static IReadOnlyDictionary<string, string> GetCargoEnvironment(ApplicationPlan plan) => new Dictionary<string, string>
    {
        [AssetRootVariable] = plan.Application.IsDefault ? null : plan.Application.Name,
        ["CARGO_BUILD_TARGET"] = null,
    };

    /// <summary>Compiles a frontend for this machine and makes its program ready to draw pages.</summary>
    /// <param name="run">What runs programs.</param>
    /// <param name="plan">The application.</param>
    /// <param name="binary">The name of its program (its package's).</param>
    /// <param name="dxPath">The dx program.</param>
    /// <param name="dxEnvironment">The environment dx is always given.</param>
    /// <param name="workFolder">An empty folder for the copy of the program.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>The program, and the compiler's warnings.</returns>
    /// <exception cref="FrontendBuildException">The frontend does not compile for this machine, or
    /// does not start through the shared crate; the message says what to do.</exception>
    internal static async Task<(string Program, IReadOnlyList<string> Warnings)> BuildAsync(StartProgram run, ApplicationPlan plan, string binary, string dxPath, IReadOnlyDictionary<string, string> dxEnvironment, string workFolder, CancellationToken cancellationToken)
    {
        var cargo = await run("cargo", GetCargoArguments(binary), plan.FrontendDirectory, GetCargoEnvironment(plan), cancellationToken).ConfigureAwait(false);
        if (cargo.NotFound)
        {
            throw new FrontendBuildException("cargo was not found on PATH. Install Rust (CheckPrerequisitesAsync says how). The built frontend was not changed.");
        }

        var messages = CargoMessages.Read(cargo.Output);
        if (!cargo.Succeeded)
        {
            throw new FrontendBuildException(DescribeFailure(plan, messages));
        }

        if (!messages.Programs.TryGetValue(binary, out var compiled) || !File.Exists(compiled))
        {
            throw new FrontendBuildException($"cargo compiled {plan.Subject} for this machine to prerender its pages, and did not say where it put the program '{binary}'. Its output ended with:" + Environment.NewLine + OutputText.Tail(messages.OtherOutput, 20));
        }

        //A copy, because dx writes into the program, and cargo must find its own as it left it.
        var program = Path.Combine(workFolder, Path.GetFileName(compiled));
        var assets = Path.Combine(workFolder, "assets");
        try
        {
            Directory.CreateDirectory(assets);
            File.Copy(compiled, program, overwrite: true);
            var symbols = Path.ChangeExtension(compiled, ".pdb");
            if (OperatingSystem.IsWindows() && File.Exists(symbols))
            {
                //dx looks for it beside the program.
                File.Copy(symbols, Path.ChangeExtension(program, ".pdb"), overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            throw new FrontendBuildException($"The program that draws the pages of {plan.Subject} could not be copied to '{workFolder}': {e.Message}", e);
        }

        var dx = await run(dxPath, new[] { "tools", "assets", program, assets }, plan.FrontendDirectory, dxEnvironment, cancellationToken).ConfigureAwait(false);
        if (!dx.Succeeded)
        {
            throw new FrontendBuildException($"dx could not fill the addresses of the assets into the program that draws the pages of {plan.Subject}. The built frontend was not changed. dx said:" + Environment.NewLine + OutputText.Tail(dx.Output, 30));
        }

        WorkFolders.DeleteQuietly(assets);
        await RequireLaunchAsync(run, plan, program, cancellationToken).ConfigureAwait(false);
        return (program, messages.Warnings);
    }

    /// <summary>
    /// Runs the program once without a page. One that starts through the shared crate says what it
    /// is and ends; one whose <c>main</c> starts Dioxus, or fails before it gets there, does
    /// anything but that, and would do so for every page.
    /// </summary>
    private static async Task RequireLaunchAsync(StartProgram run, ApplicationPlan plan, string program, CancellationToken cancellationToken)
    {
        var output = $"    (it was still running after {AnswerTime.TotalSeconds:0} seconds)";
        using (var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            limited.CancelAfter(AnswerTime);
            try
            {
                var answer = await run(program, Array.Empty<string>(), Path.GetDirectoryName(program), null, limited.Token).ConfigureAwait(false);
                if (answer.ExitCode == 2 && answer.Output.Contains(UsageText, StringComparison.Ordinal))
                {
                    return;
                }

                output = answer.Output.Trim().Length == 0 ? $"    (nothing; exit code {answer.ExitCode})" : OutputText.Tail(answer.Output, 15);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                //It never came to the shared crate's start.
            }
        }

        throw new FrontendBuildException(
            $"The pages of {plan.Subject} cannot be prerendered: its program does not start through the platform. "
            + $"End `main` in '{Path.Combine(plan.FrontendDirectory, "src", "main.rs")}' with `codebrix_webplatform::launch(App);` in place of `dioxus::launch(App);` (App is the root component; in the browser the two are the same). "
            + "If it does already, something before that line needs a browser, and there is none on the machine that draws the pages: put it behind `#[cfg(target_arch = \"wasm32\")]`. "
            + $"Or switch {nameof(PlatformFrontendOptions.PreRender)} off for the application. The built frontend was not changed. Started without a page to draw, the program said:"
            + Environment.NewLine + output);
    }

    private static string DescribeFailure(ApplicationPlan plan, CargoMessages messages)
    {
        const int Shown = 5;
        var errors = messages.Errors.Count == 0
            ? OutputText.Tail(messages.OtherOutput, 40)
            : string.Join(Environment.NewLine, messages.Errors.Take(Shown).Select(e => OutputText.Tail(e, 40)))
                + (messages.Errors.Count > Shown ? $"{Environment.NewLine}    ... and {messages.Errors.Count - Shown} more errors" : string.Empty);
        return $"The pages of {plan.Subject} cannot be prerendered: it compiles for the browser, but not for this machine. "
            + $"A frontend whose pages are prerendered ({nameof(PlatformFrontendOptions.PreRender)}) is compiled a second time, as a program of the machine that builds the site. "
            + "Code and crates that exist only in a browser must be left out there: put them behind `#[cfg(target_arch = \"wasm32\")]` with a stand-in beside them that draws what a visitor sees at first, and ask the browser through `codebrix_webplatform::browser`, which works on both sides. "
            + $"Or switch {nameof(PlatformFrontendOptions.PreRender)} off for the application. The built frontend was not changed." + Environment.NewLine + errors;
    }
}
