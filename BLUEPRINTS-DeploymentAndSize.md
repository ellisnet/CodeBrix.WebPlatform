# CodeBrix.WebPlatform Blueprints: Release builds, size and notices

These recipes cover what happens to a frontend between the compiler and the
visitor's browser, and how to keep an eye on it. A release profile tuned for
a small WebAssembly file; wasm-opt, which arrives with the FrontendBuilder
through the WasmShrink package and is run by dx before the files are named
after their content; when a build is shrunk and when it is not (a split
application always is); and the order of the steps - materialize, compile,
split, shrink, name, compress, then the build program's own files and its
measurements - with the reason nothing may be shrunk or compressed by hand
afterwards. Then the sizes: the size report the build writes for every
WebAssembly file, a profiling build that breaks the code down by crate, a
size table of every script, stylesheet and WebAssembly file with its Brotli
and gzip copies, and tests that hold each application's downloads to budgets
you chose on purpose. Measured figures are never given here, only how to
measure. The file ends with the long-lived cache headers that content-hashed
names allow, what keeps those names stable between builds, and the
third-party notices a built site serves beside its files.

Reach for this file when you prepare a release, when a page has become slow
to load, when you want a build to fail rather than grow unnoticed, or when
you need to know which notices the site owes and where the build program
writes them. How the build program itself is put together is in
BLUEPRINTS-ProjectLayoutAndBuild.md; shipping the result in containers is in
BLUEPRINTS-DockerDeployment.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Size the release profile for a small WebAssembly file](#size-the-release-profile-for-a-small-webassembly-file)
- [Get wasm-opt into the build without installing it](#get-wasm-opt-into-the-build-without-installing-it)
- [Know when the build shrinks the WebAssembly and when it does not](#know-when-the-build-shrinks-the-webassembly-and-when-it-does-not)
- [Follow the order the build uses: compile, shrink, name, compress](#follow-the-order-the-build-uses-compile-shrink-name-compress)
- [Check that wasm-opt is available before a split build starts](#check-that-wasm-opt-is-available-before-a-split-build-starts)
- [Order the build: materialize, split and shrink, compress, add your files, then measure](#order-the-build-materialize-split-and-shrink-compress-add-your-files-then-measure)
- [Read the size report of a split build](#read-the-size-report-of-a-split-build)
- [Report after a build which applications were split](#report-after-a-build-which-applications-were-split)
- [Measure each application's size before and after a split](#measure-each-applications-size-before-and-after-a-split)
- [Make a profiling build that names the crates in each piece](#make-a-profiling-build-that-names-the-crates-in-each-piece)
- [Print a size table of every script, stylesheet and WebAssembly file after each build](#print-a-size-table-of-every-script-stylesheet-and-webassembly-file-after-each-build)
- [Hold each application's downloads to budgets in a test](#hold-each-applications-downloads-to-budgets-in-a-test)
- [Let the browser keep every piece and revalidate only index.html](#let-the-browser-keep-every-piece-and-revalidate-only-indexhtml)
- [Keep a split application's file names stable between builds](#keep-a-split-applications-file-names-stable-between-builds)
- [Write the application's own notices file by hand](#write-the-applications-own-notices-file-by-hand)
- [Serve the third-party notices beside the built site](#serve-the-third-party-notices-beside-the-built-site)
- [Serve the platform's notices beside the built sites](#serve-the-platforms-notices-beside-the-built-sites)
- [Write one notices file for the platform's crates and every bundle's](#write-one-notices-file-for-the-platforms-crates-and-every-bundles)
- [Link the site's third-party notices from the footer and the about page](#link-the-sites-third-party-notices-from-the-footer-and-the-about-page)

## Related blueprints

- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program, its options and the host-tools package these steps run in
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - splitting an application into pieces, whose sizes these reports and budgets watch
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - several applications in one build, each measured on its own
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - publishing the built site with the backend and running it in containers
- [BLUEPRINTS-DeveloperTools.md](BLUEPRINTS-DeveloperTools.md) - other tools that sit beside an application and its build
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - the build program's tests, beside which the budget tests live
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - shrinking and size topics no sample shows yet, such as explicit shrink settings and compressed output switched off

---

## Release builds and shrinking

### Size the release profile for a small WebAssembly file

**Also seen in.** every platform frontend's `Cargo.toml`, for example
`CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/Cargo.toml`
(all three ApplicationSplitter frontends carry the same profile) and
`CodeBrix.WebPlatform/samples/WorkSite/frontend/Cargo.toml`

**When you want this.** The release build ships to visitors, so the
WebAssembly file should be as small as the compiler can make it, and it must
still pass through wasm-bindgen.

**The shape.** Optimise for size, link-time optimisation, one code-generation
unit, abort on panic - and no `strip`, because wasm-bindgen needs the custom
sections the linker writes; the platform's shrinking step (wasm-opt) shrinks
the file afterwards.

**Code.**

```toml
# From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/Cargo.toml
[profile.release]
opt-level = "z"
lto = true
codegen-units = 1
panic = "abort"
# No `strip`: wasm-bindgen needs the custom sections the linker writes; wasm-opt shrinks the file afterwards.
```

**Watch for.**
- `panic = "abort"` means a panic ends the application; the sample's panic
  hook writes the message to the console first (see "Report a panic on the
  console and keep the start address before launching" in
  BLUEPRINTS-AppStructureAndStartup.md).
- The only `strip` setting the AGENT-README mentions is `strip =
  "debuginfo"`, for a profiling build of an unsplit application (see "Make a
  profiling build that names the crates in each piece").
- A Release build compresses every compressible file into `.br` and `.gz`
  copies; a Debug build gives none. The `build` command prints, per
  application, how many files it compressed, their size before and after and
  the time it took.

**See also.** AGENT-README.txt, SHRINKING, COMPRESSION and PERFORMANCE TIPS.

### Get wasm-opt into the build without installing it

**Also seen in.** the FrontendBuilder comment in every sample's build program project file (the
same sentence); the usage text in
`CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Program.cs` (`check`
reports where wasm-opt comes from and installs nothing);
`CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/MAINTAINER-README.txt`

**When you want this.** A release build of a platform frontend is shrunk with wasm-opt, and
you want that program to arrive with the build program's packages rather than be installed on
every build machine.

**The shape.** The FrontendBuilder package depends on the WasmShrink package, which copies
`wasm-opt` for every supported build platform beside the build program
(`wasm-opt/<rid>/wasm-opt`). The FrontendBuilder puts that folder on dx's PATH and dx runs
wasm-opt itself during a release build. No sample references WasmShrink or calls
`WasmShrinkTool`; the reference is the FrontendBuilder's, and the comment in each project file
says so.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/SoundAndPicture.BuildFrontend.csproj -->
    <!--
      CodeBrix.WebPlatform.FrontendBuilder brings Core, BackendMapper, WasmShrink (wasm-opt), CodeBrix.LibGit2 and
      CodeBrix.RustTools with it, and copies the platform's crates beside this program (frontend-crates/).
    -->
```

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
SHRINKING THE WEBASSEMBLY
=========================
The release build of the frontend is shrunk by wasm-opt. NOTHING IS INSTALLED
FOR THAT: the program comes from the CodeBrix.WebPlatform.WasmShrink package,
which the platform's FrontendBuilder library depends on; everything about it
is the platform library's behaviour (see the root AGENT-README.txt,
SHRINKING). WorkSite leaves wasm-opt's level at dx's default (level "z", the
smallest file); [web.wasm_opt] in frontend/Dioxus.toml would change it. The
platform's Shrink option can also leave a release build unshrunk (dx then
skips wasm-opt); WorkSite does not use it.
```

What `check` reports for it (AGENT-README, STEP 1): a WasmOpt item whose source is Package
(the WasmShrink package: normal), Installed (the package has no program for this machine
yet and one on PATH is used - a Note) or Missing. BuildAsync refuses to start when it will
shrink and wasm-opt is Missing.

**Watch for.**
- Do not add the WasmShrink package to the backend or to any project that is deployed: it is
  a build-time package, referenced only by the program that builds (WasmShrink AGENT-README,
  OVERVIEW and COMMON PITFALLS TO AVOID).
- Do not install a wasm-opt of your own for the platform's build. The FrontendBuilder gives dx
  its own data folder (`target/dx-home`) as DX_HOME so that a wasm-opt some other dx once
  downloaded is never used, and puts the packaged one on PATH ahead of an installed one.
- A program of your own that shrinks a file outside dx (another tool's output, say) can call
  `WasmShrinkTool.ShrinkAsync(input, output)` from the same package; the WasmShrink
  AGENT-README has the API. No sample does.

**See also.** CodeBrix.WebPlatform AGENT-README, SHRINKING and STEP 3 (the dx environment);
CodeBrix.WebPlatform.WasmShrink AGENT-README.

### Know when the build shrinks the WebAssembly and when it does not

**Also seen in.** every sample's `build [--debug]` command (the configuration decides); WorkSite
builds Release only; GraphicsDemo sets `WasmSplit = false` for both applications

**When you want this.** To read a build's size correctly and to choose a quick development
build: whether wasm-opt ran depends on the configuration and on splitting, and the samples
rely entirely on the defaults.

**The shape.** With the Shrink option unset (every sample): a Release build is shrunk by dx
before dx names the files after their content; a Debug build is not. An application built
with splitting (WasmSplit) is ALWAYS shrunk, main file and every piece, Debug too, and Shrink
is ignored for it. Each application of a several-application build is decided on its own -
which ApplicationSplitter's three applications show side by side.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
    /// <summary>
    /// The sample's frontend applications. The first has no name, so it is served at the site
    /// root; "sales" and "admin" are served below their names. "sales" is built with bundle
    /// splitting and "admin" is not. Every application's Cargo.toml declares the <c>devtools</c>
    /// feature, which <c>serve</c> switches on for hot reload.
    /// </summary>
    /// <param name="root">The sample's folder.</param>
    /// <param name="output">Where progress is written.</param>
    /// <returns>The options for the platform's FrontendBuilder.</returns>
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output)
    {
        var options = new PlatformFrontendOptions
        {
            BackendProjectPath = BackendProject(root),
            CrateMode = CrateMode.PlatformCratesOnly,
            ServeFeatures = { "devtools" },
            Output = output,
        };
        options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Path.Combine(root, "frontends", "home") });
        options.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = Path.Combine(root, "frontends", "sales"), WasmSplit = true });
        options.Applications.Add(new FrontendApplicationOptions { Name = "admin", FrontendDirectory = Path.Combine(root, "frontends", "admin"), WasmSplit = false });
        return options;
    }
```

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  build     generate, then build all three with dx into the backend
            project's frontend-built/ (with the manifest) and write the
            notices there; it prints each application's file count and
            folder and which one was split. Release by default; --debug for
            a debug build (sales is shrunk by wasm-opt either way: a split
            build always is). A Release build gives every compressible file
            Brotli and gzip copies; a Debug build gives none. With a NAME -
            app (the platform's name for the application at the site root),
            sales or admin - only that application is built, and only its
            part of frontend-built/ is replaced; the others' output stays as
            it was (the platform's one-application BuildAsync).
```

The configuration comes from the command line in every single-file build program:

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
        var configuration = args.Contains("--debug") ? FrontendConfiguration.Debug : FrontendConfiguration.Release;
```

The options no sample sets, from the AGENT-README (SHRINKING, BUILDING A FRONTEND):

- `Shrink = true` shrinks a Debug build too (after dx, each .wasm; safe because debug file
  names are not content-hashed). `Shrink = false` leaves a Release build unshrunk (dx is told
  to skip wasm-opt through DX_SKIP_WASM_OPT and prints "Skipping wasm-opt at the caller's
  request"). `FrontendBuildResult.Shrunk` says what happened.
- How hard wasm-opt works is dx's `[web.wasm_opt]` setting in the frontend's Dioxus.toml
  (level "z", the smallest file, when unset). No sample's Dioxus.toml has it.
- `KeepFunctionNames = true` makes a PROFILING build whose WebAssembly keeps its function
  names (and adds a per-crate size breakdown to the size report); never ship it.
- When dx's wasm-opt fails, dx keeps the unshrunk file and logs "wasm-opt failed";
  BuildAsync reads that and FAILS the build, so a site is never shipped unshrunk by accident.

**Watch for.**
- Never shrink a release build's output yourself afterwards: dx has already named the files
  after their shrunk content, and a later change would leave names that do not match.
- `serve` never splits and never shrinks: hot reload serves one unshrunk WebAssembly file.
  Use `build` to see sizes.
- A Debug build is not compressed either (no .br/.gz copies), which keeps it quick; a Release
  build gets Brotli and gzip copies by default.

**See also.** AGENT-README, SHRINKING; CODE SPLITTING; THE SIZE REPORT AND FUNCTION NAMES.

### Follow the order the build uses: compile, shrink, name, compress

**Also seen in.** every sample build program's csproj comment on what FrontendBuilder brings (WasmShrink among it)

**When you want this.** You want to know which step makes the pieces small,
where wasm-opt comes from, and why you must not shrink or rename the built
files afterwards.

**The shape.** In one `BuildAsync`, per application: dx compiles (for a split
build it switches on link-time optimisation and debug information itself),
cuts the pieces, runs wasm-opt on the main file and EVERY piece, names each
file after its content (`-dxh<hash>`), and writes the site; then the platform
copies it into `frontend-built/` and writes the `.br` / `.gz` copies; the
backend serves the copies with the long-lived cache header. The wasm-opt
comes from the WasmShrink package, which FrontendBuilder brings with it:

```xml
<!-- From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/ApplicationSplitter.BuildFrontend.csproj -->
    <!--
      CodeBrix.WebPlatform.FrontendBuilder brings Core, BackendMapper, WasmShrink (wasm-opt),
      CodeBrix.LibGit2 and CodeBrix.RustTools with it, and copies the platform's crates beside
      this program (frontend-crates/).
    -->
```

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
    A release build is shrunk BY dx, because dx names the files after their
    content AFTER shrinking; shrinking later would leave names that do not
    match. dx keeps going when wasm-opt fails (it logs "wasm-opt failed" and
    keeps the unshrunk file); BuildAsync reads dx's output and FAILS the build
    in that case. How hard wasm-opt works is dx's setting: [web.wasm_opt] in
    the frontend's Dioxus.toml (level "z", the smallest file, when unset).
    AN APPLICATION BUILT WITH SPLITTING (WasmSplit, see CODE SPLITTING) is
    ALWAYS shrunk, by dx, the main file and every piece, in a Debug build
    too: Shrink is ignored for it, a wasm-opt must be available, and Shrunk
    is true. Each application of a build is decided on its own.
```

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
SHRINKING. A split build ALWAYS runs wasm-opt: dx shrinks the main file and
every piece, for a Debug build too; Shrink is ignored for it and
FrontendBuildResult.Shrunk is true (see SHRINKING). dx switches on link-time
optimisation and debug information for the compile by itself; the shipped
files carry no debug or name sections (names only with KeepFunctionNames, see
THE SIZE REPORT AND FUNCTION NAMES).
```

WasmShrink's own rule, which is why the platform leaves shrinking to dx:

```text
# From CodeBrix.WebPlatform.WasmShrink/AGENT-README.txt
  - Shrink BEFORE a file name is derived from the file's content (a hash in
    the name for browser caching). Shrinking afterwards leaves a name that no
    longer matches the contents.
```

**Watch for.**
- Do NOT run `WasmShrinkTool.ShrinkAsync` (or any wasm-opt) over the files in
  `frontend-built/` afterwards: the names would no longer match the contents
  and the `.br` / `.gz` copies would be of the old bytes. WasmShrinkTool is
  for a WebAssembly file the platform does not build.
- How hard wasm-opt works is dx's setting, `[web.wasm_opt]` in Dioxus.toml
  (level "z", the smallest file, when unset). No sample sets it.
- `Shrink = false` does not apply to a split application: it is shrunk
  anyway, and a wasm-opt must be available (see "Check that wasm-opt is
  available before a split build starts").
- Compression is the build's last step and needs a backend project folder:
  `BuildAsync` without one compresses nothing (AGENT-README.txt, COMPRESSION).

**See also.** AGENT-README.txt, SHRINKING, CODE SPLITTING (SHRINKING) and
COMPRESSION; WasmShrink's AGENT-README.txt.

### Check that wasm-opt is available before a split build starts

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs (checks before every build)

**When you want this.** A split build cannot skip wasm-opt. On a new machine
you want the build program to say what is missing before minutes of
compiling, not after.

**The shape.** `CheckPrerequisitesAsync` reports a `WasmOpt` item (where
wasm-opt comes from); `BuildAsync` runs the same check itself and refuses
before anything starts when something it needs is missing - wasm-opt "only
when the build will shrink", which a split build always does. A `check`
command lets the developer ask first:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
                case "check":
                    var report = await frontend.CheckPrerequisitesAsync(stop.Token);
                    foreach (var item in report.Items)
                    {
                        Console.WriteLine($"  {item.Kind,-12} {item.Status,-8} {item.Message}");
                    }

                    return report.Items.All(i => i.Status != CodeBrix.WebPlatform.FrontendBuilder.Prerequisites.PrerequisiteStatus.Missing) ? 0 : 1;
```

WorkSite checks before every build, because `MaterializeAsync` (which builds
the backend) is slower than the check:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    public async Task BuildAsync(CancellationToken cancellationToken = default)
    {
        Require((await Frontend.CheckPrerequisitesAsync(cancellationToken).ConfigureAwait(false)).Problems);
        await GenerateAsync(cancellationToken).ConfigureAwait(false);
```

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
        WasmOpt    where wasm-opt comes from (WasmOptSource): Package (the
                   CodeBrix.WebPlatform.WasmShrink package - normal), Installed
                   (the package has no binary for this machine yet; one on
                   PATH is used - a Note), Missing.
```

**Watch for.**
- `Installed` (a wasm-opt from PATH) is only a Note: it is used when the
  package has no program for this machine. WasmShrink's AGENT-README: an
  installed wasm-opt elsewhere on PATH is a different copy; the build puts
  the package's folder first.
- WasmShrink carries wasm-opt for the build platforms its AGENT-README
  lists (Linux there means a glibc distribution); on another machine the
  check reports what is missing.

### Order the build: materialize, split and shrink, compress, add your files, then measure

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/build (materialize and build; no size step)

**When you want this.** A split, shrunk, compressed site has a fixed order of
steps, and doing one by hand in the wrong place leaves files whose names do not
match their content, or files without compressed copies, or a size table that
leaves something out.

**The shape.** One `BuildAsync` method in the build program:

1. MATERIALIZE (generated client, shared crate, vendored crates, cargo
   configuration) - `MaterializeAsync`.
2. BUILD - `BuildAsync`, which per application runs dx: compile, SPLIT (for a
   `WasmSplit` application), SHRINK with wasm-opt (always, for a split
   application; dx names the files after their content after shrinking), then
   COMPRESS every file of the built site into `.br` and `.gz` copies.
3. ADD the files of the build program's own (notices) with `WriteBuiltFile`,
   which writes their compressed copies too, AFTER every build (a full build
   and a build of the root application remove them).
4. MEASURE: the size table per application, last.

Never run wasm-opt or a compressor yourself on the output: the names would no
longer match, and the copies would be stale.

**Code.**

```csharp
// Pattern
private static async Task BuildAsync(PlatformFrontend frontend, string root, string only, FrontendConfiguration configuration, CancellationToken cancellationToken)
{
    // 1. materialize
    await frontend.MaterializeAsync(cancellationToken);
    // 2. build: compile, split, shrink, compress (all of it inside BuildAsync)
    var backend = Path.GetDirectoryName(BackendProject(root));
    var built = only == null
        ? await frontend.BuildAsync(configuration, backend, cancellationToken)
        : await frontend.BuildAsync(only.Length == 0 ? null : only, configuration, backend, cancellationToken);
    // 3. the build program's own files, with their compressed copies
    frontend.WriteBuiltFile(backend, "THIRD-PARTY-NOTICES.txt", Notices(root), configuration, cancellationToken);
    // 4. what a visitor downloads
    foreach (var application in built.Applications)
    {
        SizeTable.Write(application, Console.Out);
    }
}
```

**Watch for.**
- `only` is null for every application, `""` for the root one, or a name;
  the ApplicationSplitter sample's own `BuildAsync` has the same two calls
  (`CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs`).
- The size table is "Print a size table of every script, stylesheet and
  WebAssembly file after each build".
- How hard wasm-opt works is dx's setting in the frontend's Dioxus.toml; the
  smallest file is the default.
- A Debug build is not compressed by default; budgets are for Release.

**See also.** AGENT-README.txt, SHRINKING, CODE SPLITTING (SHRINKING) and
NOTICES FOR A BUILT SITE; "Follow the order the build uses: compile, shrink,
name, compress", for what happens inside step 2.

## Size reports and download budgets

### Read the size report of a split build

**When you want this.** You split an application and want to know what each
visitor downloads: how large the main file is, how large each piece and each
shared chunk is, and what the Brotli copies weigh.

**The shape.** After every build, `BuildAsync` reads the WebAssembly files of
each application's site (in .NET, no program run) and writes one line per
file to `Options.Output`; the same numbers are in `result.Sizes`. No sample
reads `Sizes` in code: every sample build program sets `Output =
Console.Out` (or its own writer), so the lines appear in the build's output.

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
    THE SIZE REPORT AND FUNCTION NAMES. After every build, BuildAsync reads
    the WebAssembly files of each application's site (in .NET; no program is
    run) and writes one line per file to Output - the main file, and for a
    build with splitting every shared chunk and every piece - with its size,
    the sizes of its .br / .gz copies where they were written, and its code
    and data; result.Sizes holds the same:

        public sealed class FrontendSizeReport   // ...FrontendBuilder.Sizes
        {
            IReadOnlyList<WasmFileSize> Files;   // main, shared chunks, pieces,
                                                 // other .wasm files
            long Bytes; long BrotliBytes;        // all files (a file without
                                                 // a .br copy counts itself)
            bool HasFunctionNames;
        }
        public sealed class WasmFileSize
        {
            string Path;                         // in the site: assets/...
            WasmFileKind Kind;                   // Main, Piece, SharedChunk,
                                                 // Other
            long Bytes; long? BrotliBytes, GzipBytes;
            long CodeBytes, DataBytes; int FunctionCount;
            bool HasFunctionNames;
            IReadOnlyList<WasmCrateSize> Crates; // largest first; empty
                                                 // without names
        }
        public sealed class WasmCrateSize { string Crate; long CodeBytes;
                                            int FunctionCount; }
```

How to read it for a split application:
- `Kind` tells the main file, the shared chunks and the pieces apart. The
  main file is what EVERY first visit downloads; a first visit to a page adds
  the chunks its piece uses and the piece itself (AGENT-README.txt, CODE
  SPLITTING, WHAT IS SPLIT).
- `BrotliBytes` is what a browser that accepts Brotli downloads for the file
  (the Release build writes the `.br` copy; a file without one counts its own
  size in the totals).
- `CodeBytes` and `DataBytes` separate compiled code from constants: data
  that several pieces use is moved like code (see "Know where data that
  several pieces use ends up" in BLUEPRINTS-CodeSplittingAndLazyLoading.md).
- A breakdown BY CRATE needs function names, which a shipped file does not
  carry: see the next recipe.

**Watch for.**
- The shared-chunk threshold "counts code and data BEFORE optimisation; the
  shipped file is about that size and its Brotli copy roughly a third of it"
  (CODE SPLITTING, THE SHARED CHUNKS): compare chunk sizes in the report with
  that in mind before you tune the threshold.

**See also.** AGENT-README.txt, STEP 3, THE SIZE REPORT AND FUNCTION NAMES.

### Report after a build which applications were split

**When you want this.** A build program that builds several applications
should say, in its own output, which of them came out in pieces, so that a
misconfigured feature or option is noticed at once.

**The shape.** `BuildAsync` returns one `FrontendBuildResult` per
application in `built.Applications`; each carries `WasmSplit` and, for a split
build, `SharedChunks`. The sample prints one line per application:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        foreach (var application in built.Applications)
        {
            Console.WriteLine($"  {application.ApplicationName,-6} {application.BuiltFileCount,3} files in {application.BuiltApplicationDirectory}"
                + (application.WasmSplit ? " (bundle splitting)" : string.Empty));
        }
```

The result's members that describe the split:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
        bool WasmSplit;                          // built with splitting
        int SharedChunks;                        // the shared chunks dx made
                                                 // (split builds; else 0)
```

**Watch for.**
- `BuiltFileCount` counts dx's files only (not the `.br` / `.gz` copies, the
  manifest or the `.gitignore`), so a split application shows more files than
  an unsplit one of the same size: the pieces, the shared chunks and the
  pieces' loader script.
- A split build FAILS when the dx program does not report its shared chunks:
  "the FrontendBuilder package and the host-tools package of the machine ship
  together, at the same version" (AGENT-README.txt, CODE SPLITTING).

**See also.** "Read the size report of a split build"; "Switch bundle
splitting on for one frontend application" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md.

### Measure each application's size before and after a split

**When you want this.** You want numbers, not impressions: how large each
application's WebAssembly is (and its Brotli copy) before a split, and what
each visitor downloads after it.

**The shape.** After every build, `BuildAsync` reads each application's
WebAssembly files and writes one line per file to the options' `Output` - the
main file and, for a split build, every shared chunk and piece - with its
size, the sizes of its `.br` and `.gz` copies and its code and data; it also
writes one compression line per application. The same numbers are in each
application's `FrontendBuildResult.Sizes`. The samples hand `Console.Out` to
`Output` and print each application's file count and folder themselves.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output)
    {
        var options = new PlatformFrontendOptions
        {
            BackendProjectPath = BackendProject(root),
            CrateMode = CrateMode.PlatformCratesOnly,
            ServeFeatures = { "devtools" },
            Output = output,
        };
```

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        foreach (var application in built.Applications)
        {
            Console.WriteLine($"  {application.ApplicationName,-6} {application.BuiltFileCount,3} files in {application.BuiltApplicationDirectory}"
                + (application.WasmSplit ? " (bundle splitting)" : string.Empty));
        }
```

**How to compare.**
1. Before the split: a Release `build` of the one application; keep its size
   lines (main file, and its Brotli size - what a browser that accepts
   Brotli downloads).
2. After the split: a Release `build` of all applications; keep each
   application's lines.
3. For each kind of visitor, add up what THEIR application's first page
   downloads: the main file (plus, for a split application, the shared
   chunks and the piece of the page they open). Compare with step 1.
4. In the browser, the network panel shows the same per application; the
   samples' browser checklists say what to expect (see "Check a
   several-application site in a browser" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

**Watch for.**
- Compare Release builds: a Debug build is not compressed by default and is
  not shrunk unless split.
- `FrontendSizeReport` has `Bytes` and `BrotliBytes` for all of an
  application's files; each `WasmFileSize` has its `Kind` (Main, Piece,
  SharedChunk, Other).
- To see WHICH CRATES make an application large, build once with
  `KeepFunctionNames = true`: the report then breaks each file's code down by
  crate. Such a build is for profiling only; never ship it.
- No sample reads `Sizes` in its build program or sets `KeepFunctionNames`;
  the lines in the build's output are the report. "Print a size table of
  every script, stylesheet and WebAssembly file after each build" reads the
  build result in code.
- To compare against an unsplit build of the same code, see "Switch bundle
  splitting off from the build program's command line to compare sizes" in
  BLUEPRINTS-CodeSplittingAndLazyLoading.md.

**See also.** AGENT-README.txt, STEP 3 (THE SIZE REPORT AND FUNCTION NAMES),
COMPRESSION (THE TIME); the sample MAINTAINER-READMEs, CHECKING IN A BROWSER.

### Make a profiling build that names the crates in each piece

**When you want this.** The size report shows a piece or the main file is
larger than expected and you need to know which crate the code comes from, or
a browser CPU profile shows `wasm-function[N]` and you want Rust names.

**The shape.** `KeepFunctionNames = true` on the options makes a PROFILING
build: dx is started with `--keep-names` (and, for a release build,
`--debug-symbols true`), wasm-opt keeps the names, and the size report adds a
"code by crate:" line under each file. Never ship such a build.

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
        public bool KeepFunctionNames { get; set; }       // default false;
            // true: a PROFILING build whose WebAssembly keeps its function
            // names - see THE SIZE REPORT AND FUNCTION NAMES
```

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
    A shipped file carries no function names, so the code is broken down BY
    CRATE only in a build with KeepFunctionNames = true (Output then adds a
    "code by crate:" line under each file). A function counts for the crate
    that DEFINES it: generic code for the crate it is written in, whatever it
    was instantiated for (core::ptr::drop_glue<MyType> is core's). Functions
    named without a Rust name are WasmCrateSize.OtherNames, functions without
    a name WasmCrateSize.NoName. Such a build is for PROFILING and for this
    report (a browser's CPU profile then shows the Rust functions instead of
    wasm-function[N]); never ship it. dx is started with --keep-names and, for
    a release build, --debug-symbols true, so wasm-opt keeps the names. In
    an application built WITHOUT splitting it keeps the debug information the
    compiled standard library carries as well, which makes the main file much
    larger and leaves wasm-opt less free to optimise; to keep the names
    without it, the frontend's Cargo.toml can set `strip = "debuginfo"` in
    [profile.release] (dx then removes the debug information before wasm-opt
    runs, and the names stay). A split build's files carry the names only.
```

The dx arguments the option changes:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
        public static IReadOnlyList<string> GetDxBuildArguments(
            FrontendConfiguration configuration, string applicationName,
            bool wasmSplit, bool keepFunctionNames);
            // the same; keepFunctionNames: a release build passes
            // --debug-symbols true instead of false, and every build ends
            // with --keep-names
```

**Watch for.**
- A split build is the better one to profile: its files carry the names only.
  An UNSPLIT build with names also keeps the standard library's debug
  information, which makes the main file much larger; `strip = "debuginfo"`
  in `[profile.release]` avoids that (and is the only `strip` setting the
  AGENT-README mentions: the samples' profiles deliberately set no `strip`,
  see "Size the release profile for a small WebAssembly file").
- A function counts for the crate that DEFINES it, so generic code
  instantiated for your types is reported under the crate it is written in.

**See also.** "Read the size report of a split build"; AGENT-README.txt,
THE SIZE REPORT AND FUNCTION NAMES.

### Print a size table of every script, stylesheet and WebAssembly file after each build

**When you want this.** After every build you want to see what a visitor of
each application downloads: the main .wasm, every piece and shared chunk, and
the scripts and stylesheet beside them, each raw and compressed - so a change
that moves an engine into the main file, or doubles a piece, shows up at once.

**The shape.** `BuildAsync` returns a result per application whose
`Compression.Files` lists every file of that application's built site with its
size and the sizes of the `.br` and `.gz` copies the build wrote (null where a
copy would not be smaller). A small static class in the build program filters
it to `.wasm`, `.js` and `.css`, orders it - the main .wasm first, then the
pieces (`module_*`), the shared chunks (`chunk_*`), the scripts, the
stylesheets, each group largest first - and prints a table, with the totals of
all files of the application under it. The build program calls it for each
application, last.

**Code.**

```csharp
// Pattern
public static class SizeTable
{
    public static void Write(FrontendBuildResult application, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(output);
        if (application.Compression == null) return;
        var files = application.Compression.Files
            .Where(f => f.Path.EndsWith(".wasm", StringComparison.Ordinal) || f.Path.EndsWith(".js", StringComparison.Ordinal) || f.Path.EndsWith(".css", StringComparison.Ordinal))
            .OrderBy(f => Kind(f.Path))
            .ThenByDescending(f => f.OriginalBytes)
            .ToList();
        output.WriteLine();
        output.WriteLine($"  {application.ApplicationName} ({(application.WasmSplit ? "split" : "not split")}):");
        output.WriteLine($"    {"file",-64} {"raw",10} {"br",10} {"gz",10}");
        foreach (var file in files)
        {
            output.WriteLine($"    {file.Path,-64} {file.OriginalBytes,10:N0} {Format(file.BrotliBytes),10} {Format(file.GzipBytes),10}");
        }

        output.WriteLine($"    {"all files (" + application.Compression.Files.Count + ")",-64} {application.Compression.OriginalBytes,10:N0} {application.Compression.BrotliBytes,10:N0} {application.Compression.GzipBytes,10:N0}");
    }

    /// The main .wasm first, then the pieces, the chunks, the scripts, the stylesheets.
    private static int Kind(string path)
    {
        var name = Path.GetFileName(path);
        if (name.EndsWith(".wasm", StringComparison.Ordinal))
        {
            return name.StartsWith("module_", StringComparison.Ordinal) ? 1 : name.StartsWith("chunk_", StringComparison.Ordinal) ? 2 : 0;
        }

        return name.EndsWith(".js", StringComparison.Ordinal) ? 3 : 4;
    }

    private static string Format(long? bytes) => bytes.HasValue ? bytes.Value.ToString("N0") : "-";
}
```

```csharp
// Pattern
// In the build program, after the build and the files it writes itself.
foreach (var application in built.Applications)
{
    SizeTable.Write(application, Console.Out);
}
```

**Watch for.**
- `Compression` is null when the build was given no backend project folder;
  the table is then skipped.
- The FrontendBuilder already writes its own size report of the .wasm files
  (`result.Sizes`, with code and data per file and, with `KeepFunctionNames`,
  code per crate); this table adds the .js and .css files and the totals that
  a visitor's browser actually fetches. Use the crate breakdown to find WHAT
  made a piece large, and this table to see THAT it did.
- The Brotli column is what a visitor whose browser takes Brotli downloads;
  read budgets from it, not from the raw column.
- A piece's file name carries the name given in its `extern` (or its route),
  so the table says which split point each file is.
- Restart the backend after every frontend build before you look at the site
  in a browser: it reads the build's manifest once, at start-up.

**See also.** AGENT-README.txt, THE SIZE REPORT AND FUNCTION NAMES and
COMPRESSION; "Hold each application's downloads to budgets in a test"; "Read
the size report of a split build".

### Hold each application's downloads to budgets in a test

**When you want this.** The size table shows the numbers, but nobody reads it
on every build. You want a test that fails when an application's main file,
its largest piece, its shared chunk or a key page's first download grows past
a budget you chose on purpose.

**The shape.** A test class in the build program's test project reads the
backend project's `frontend-built/` folder as the last build left it. It skips
(`Assert.Skip`) when nothing has been built there (no
`codebrix-frontends.toml`). For each application it classifies the .wasm files
by name - `module_*` a piece, `chunk_*` a shared chunk, anything else the main
file - and counts what a Brotli-taking browser downloads: the `.br` copy, or
the file itself when it has none. Budgets are constants a little above the
measured sizes, with a comment saying what they cover; a change that moves a
size ON PURPOSE resets them from the size table.

Four kinds of budget, each a theory or fact:

- the main file of each application;
- the largest piece of each application (that the application is split at
  all is asserted on the way);
- the shared chunk, for an application whose engine and content pieces share
  a large library (then the largest-piece budget leaves the chunk out);
- the first download of a light page: main file + shared chunks + that page's
  route piece, which must not include an engine piece.

**Code.**

```csharp
// Pattern
public class DownloadBudgetTests
{
    /// Per application (its folder below frontend-built/; "" for the root one): the
    /// main file's budget and the largest piece's, in Brotli bytes.
    private static readonly Dictionary<string, (long Main, long Piece)> Budgets = new Dictionary<string, (long Main, long Piece)>(StringComparer.Ordinal)
    {
        [""] = (MainSite, PieceSite),
        ["park"] = (MainPark, PiecePark),
        ["studio"] = (MainStudio, PieceStudio),
    };

    /// Applications whose shared chunk has a budget of its own.
    private static readonly Dictionary<string, long> ChunkBudgets = new Dictionary<string, long>(StringComparer.Ordinal)
    {
        ["studio"] = ChunkStudio,
    };

    // Set a few per cent above the sizes the size table showed; reset them when a
    // change moves a size on purpose.
    private const long MainSite = 250_000; // an example figure: take yours from the size table
    // ... one constant per budget

    private static string BuiltFrontend => ApplicationFolder.Path("backend", "MyApp.Api", "frontend-built");

    public static TheoryData<string> Applications => new TheoryData<string>(Budgets.Keys);

    [Theory]
    [MemberData(nameof(Applications))]
    public void The_main_file_stays_within_its_budget(string application)
    {
        //Arrange
        var assets = Assets(application);

        //Act
        var main = Directory.EnumerateFiles(assets, "*.wasm").Where(f => !IsPiece(f)).ToList();

        //Assert
        main.Should().HaveCount(1, "the application has one main .wasm file");
        Downloaded(main[0]).Should().BeLessThanOrEqualTo(Budgets[application].Main);
    }

    [Theory]
    [MemberData(nameof(Applications))]
    public void The_application_is_split_and_its_largest_piece_stays_within_its_budget(string application)
    {
        //Arrange
        var assets = Assets(application);

        //Act
        var pieces = Directory.EnumerateFiles(assets, "*.wasm").Where(IsPiece).Where(p => !(ChunkBudgets.ContainsKey(application) && IsChunk(p))).ToList();

        //Assert
        pieces.Should().NotBeEmpty("the application is built with bundle splitting");
        pieces.Max(Downloaded).Should().BeLessThanOrEqualTo(Budgets[application].Piece);
    }

    [Fact]
    public void The_light_page_first_download_stays_within_its_budget()
    {
        //Arrange
        var wasm = Directory.EnumerateFiles(Assets("studio"), "*.wasm").ToList();

        //Act
        var page = wasm.Where(f => Path.GetFileName(f).Contains("_routeIndex", StringComparison.Ordinal)).ToList();
        var first = wasm.Where(f => !IsPiece(f) || IsChunk(f)).Concat(page).ToList();

        //Assert
        page.Should().HaveCount(1, "the page is one route piece");
        first.Should().NotContain(f => Path.GetFileName(f).Contains("engine_view", StringComparison.Ordinal));
        first.Sum(Downloaded).Should().BeLessThanOrEqualTo(LightPageFirst);
    }

    private static string Assets(string application)
    {
        if (!File.Exists(Path.Combine(BuiltFrontend, "codebrix-frontends.toml"))) Assert.Skip("The frontends have not been built into frontend-built/.");
        var assets = Path.Combine(BuiltFrontend, application, "assets");
        Directory.Exists(assets).Should().BeTrue(assets + " exists");
        return assets;
    }

    private static bool IsPiece(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith("module_", StringComparison.Ordinal) || name.StartsWith("chunk_", StringComparison.Ordinal);
    }

    private static bool IsChunk(string path) => Path.GetFileName(path).StartsWith("chunk_", StringComparison.Ordinal);

    /// What a browser that takes Brotli downloads: the .br copy, or the file itself.
    private static long Downloaded(string path) => File.Exists(path + ".br") ? new FileInfo(path + ".br").Length : new FileInfo(path).Length;
}
```

**Watch for.**
- The test measures whatever the LAST build left: run it after a Release
  build of every application (a Debug or `--no-split` build fails the
  "is split" assertion, which is the point).
- A route piece's file name contains `_route<Name>` and a hand-made piece's the
  name of its loader's function (`engine_view` for `fn engine_view`), so a test
  can find a page's piece and refuse an engine piece by name.
- Code that changes length renames most pieces (AGENT-README, FILE NAMES AND
  THE BROWSER'S CACHE); match on the stable part of the name, never on the hash.
- Switching prerendering on makes the main file of each prerendered application
  larger, by the code that attaches it to the page that arrived. That is a size
  moved on purpose: reset the budget (BLUEPRINTS-PrerenderedPages.md, "Keep a
  prerendered page light").
- Keep the measured figures and the date they were measured in the comment
  beside the constants, so the next reset knows what moved.
- A test that finds no built site skips rather than fails, so the suite
  still passes on a fresh clone; the budgets only bite where a build has
  run.

**See also.** "Print a size table of every script, stylesheet and WebAssembly
file after each build".

## Compression, caching and stable file names

### Let the browser keep every piece and revalidate only index.html

**When you want this.** A returning visitor should not download any piece
again, and a new build must still reach them at once.

**The shape.** Every built `.wasm`, `.js` and `.css` file of a Release build
carries its content hash in its name (pieces, shared chunks and the pieces'
loader included), so the backend serves it as immutable for a year; each
`index.html` is served `no-cache`, so the browser asks each time and gets the
new names after a new build. The backend's defaults:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
    HashedFileCacheControl     default "public, max-age=31536000, immutable"
                               (PlatformBackendOptions.DefaultHashed...): a
                               built file whose name carries dx's content
                               hash, <stem>-dxh<8 to 16 lowercase hex
                               digits> then the extension
                               (app_bg-dxh4e7e6d433fe816da.wasm), which never
                               changes under its name
    UnhashedFileCacheControl   default "no-cache" (...DefaultUnhashed...):
                               every other file - each application's
                               index.html, by its address or through its
                               fallback, and EVERY wwwroot/ file whatever its
                               name (the browser may keep it but asks each
                               time whether it changed)

Null or blank sends no header; a value must be one line (start-up throws
otherwise). A compressed copy and its 304 carry its file's value. The FILE
NAME decides: wasm-bindgen's snippets (assets/snippets/<crate>-<hash>/...)
carry their hash in the folder's name, not the file's, so they get the
unhashed value and are revalidated on each page load.
```

The sample's checklist for the headers and the compressed pieces:

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  - the build's compressed copies: `build` prints, per application, how many
    files it compressed, their size before and after and the time it took;
    in the network log the .wasm, .js and .css files (the pieces of sales
    included) arrive with Content-Encoding br, or gzip when the browser does
    not ask for Brotli (look at the request's Accept-Encoding), and the
    pages work exactly as without; /sales/index.html.br answers 404;
```

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  - the headers (Backend defaults): a file whose name carries dx's hash
    (-dxh<hex>) has Cache-Control "public, max-age=31536000, immutable";
    every index.html, every fallback page and /THIRD-PARTY-NOTICES.txt have
    "no-cache"; .wasm is application/wasm, .js text/javascript;
    charset=utf-8, .css text/css; charset=utf-8, .txt text/plain;
    charset=utf-8; /THIRD-PARTY-NOTICES.txt arrives with Content-Encoding br
    (or gzip) like the built files;
```

**Watch for.**
- An unchanged application rebuilt IN THE SAME FOLDER keeps every name; a
  change that alters a source file's length can rename every piece and the
  main file (see "Keep a split application's file names stable between
  builds").
- wasm-bindgen's snippets carry their hash in the folder's name, not the
  file's, so they get the unhashed value and are revalidated on each load.
- A copy is never served under its own name: `/sales/index.html.br` is 404.
- Behind a proxy or CDN that compresses, the platform's compression is turned
  off with three options (AGENT-README.txt, BEHIND A PROXY THAT COMPRESSES);
  the hashed names and their cache header stay.

### Keep a split application's file names stable between builds

**When you want this.** A returning visitor's browser should reuse what it
already has. Every Release build names its `.wasm`, `.js` and `.css` files
after their content (`name-dxh<hash>.ext`), so an unchanged application must
produce the same names and bytes again - split or not.

**The shape.** Nothing to call: the build is reproducible as long as you build
in the SAME folder each time. The sample's maintainer file gives the check:
build from clean twice and compare every file's SHA-256, then change one
string of one page without changing its length and see that only that page's
piece, the split loader, the main script, their compressed copies and
index.html change.

**Code.** The build that is checked is the ordinary one:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
                case "build":
                    await BuildAsync(frontend, root, Name(args), configuration, stop.Token);
                    return 0;
```

**Watch for.**
- A change that makes a source file longer or shorter can rename every piece
  and the main `.wasm` (split points are named from their position in the
  compiled source): expect the whole split application to be downloaded again
  after such a change.
- A copy of the same source in another folder gives other names: the compiled
  code carries absolute paths. Build a deployed site in one fixed folder.
- The stylesheet keeps its name because Tailwind skips build output: `target/`
  carries its own `.gitignore`, which Tailwind honours.
- What must be deleted for a clean build: each frontend's `target/`,
  `platform/`, `.cargo/`, `src/generated/`, `assets/generated/`, and the
  backend's `frontend-built/`.

**See also.** AGENT-README.txt, CODE SPLITTING (FILE NAMES AND THE BROWSER'S
CACHE); the sample's MAINTAINER-README.txt, CHECKING THAT A BUILD IS
REPRODUCIBLE.

## Notices for a built site

### Write the application's own notices file by hand

**Also seen in.** every sample has a THIRD-PARTY-NOTICES.txt at its root

**When you want this.** Deciding what goes into the application's own notices
file, which the site serves in front of the platform's.

**The shape.** The file records only what is the application's beyond the
platform: the stylesheet tool and its generated output, fonts it ships, the
NuGet packages its projects reference (split into the backend's, which are
in the published application, the build program's and the tests'), and the
container images its Docker files name. What the platform compiles into the
application is recorded by the platform, in the notices file the
FrontendBuilder package carries.

**Code.**

```text
# From CodeBrix.WebPlatform/samples/WorkSite/THIRD-PARTY-NOTICES.txt
What the CodeBrix.WebPlatform platform compiles into the application - its
shared Rust crate and the Rust crates it provides, every one of which the
WorkSite frontend builds from - is recorded by the platform, in the notices
file the CodeBrix.WebPlatform.FrontendBuilder package carries
(THIRD-PARTY-NOTICES-PlatformCrates.txt, generated in the repository at
src/CodeBrix.WebPlatform.FrontendBuilder/Rust/notices). WorkSite adds no Rust
crate of its own, so this file records only what is WorkSite's beyond the
platform. It is written by hand.

The site serves this file followed by the platform's notices, as one file at
/THIRD-PARTY-NOTICES.txt (WorkSite's build program writes it beside the
built site, in the backend project's frontend-built folder), because the
compiled application contains third-party code. It is shipped inside the
WorkSite container image.
```

```text
# From CodeBrix.WebPlatform/samples/WorkSite/THIRD-PARTY-NOTICES.txt
Container images
  Where:    not in this repository and not distributed by it. The files under
            samples/WorkSite/docker name them, and Docker pulls them on the
            machine that runs the sample.
    mcr.microsoft.com/dotnet/aspnet - the ASP.NET Core runtime on a Linux
        base image; https://github.com/dotnet/dotnet-docker
    postgres - the PostgreSQL database server; https://www.postgresql.org
  Like any Linux image, both contain operating-system components under many
  licenses, including the GNU General Public License. They are run, not
  redistributed, by this sample.
```

**Watch for.**
- Edit the file when a component is added, removed or changes license
  (MAINTAINER-README, NOTICES).
- A font the site serves gets its own entry, and its licence file sits
  beside it in the assets folder and is served beside it.
- The dx and wasm-bindgen programs are build tools, not part of the site;
  their licence files travel beside them in the build program's
  `frontend-tools` folder.

### Serve the third-party notices beside the built site

**Also seen in.** every sample's build program writes the same file (see
"Compare the samples' build programs" in BLUEPRINTS-ProjectLayoutAndBuild.md)

**When you want this.** The compiled WebAssembly contains third-party code
(the platform's crates, the shared crate's SignalR client), and the site
ships a Tailwind-generated stylesheet and a font. The notices for all of it
should be served by the site itself, at `/THIRD-PARTY-NOTICES.txt`.

**The shape.** The application keeps its OWN notices file, written by hand,
at the sample root: what the application uses beyond the platform. After
every build, the build program appends the platform's generated notices
(`PlatformCrates.ReadNotices()`) and writes the result into
`frontend-built/` with `WriteBuiltFile`, which also writes the `.br` and
`.gz` copies a build would. The backend serves it like any built file;
publishing carries it into the container image.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
        var built = await Frontend.BuildAsync(FrontendConfiguration.Release, _paths.ApiProjectDirectory, cancellationToken).ConfigureAwait(false);
        // After every build (a full build removes the files it did not write itself); written
        // with its compressed copies, as the build writes its own files.
        Frontend.WriteBuiltFile(_paths.ApiProjectDirectory, BuilderPaths.BuiltNoticesFileName,
            CombineNotices(File.ReadAllText(_paths.Layout.NoticesFile), PlatformCrates.ReadNotices()), FrontendConfiguration.Release, cancellationToken);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    /// <summary>
    /// The notices file the site serves: WorkSite's own notices, then the platform's (everything
    /// the platform compiles into the WebAssembly file).
    /// </summary>
    /// <param name="workSiteNotices">WorkSite's own notices.</param>
    /// <param name="platformNotices">The platform's notices (<see cref="PlatformCrates.ReadNotices"/>).</param>
    public static string CombineNotices(string workSiteNotices, string platformNotices)
        => (workSiteNotices ?? string.Empty).TrimEnd() + "\n\n\n" + (platformNotices ?? string.Empty);
```

A test writes the combined file through the real platform library into a
throw-away backend folder and checks the compressed copies:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public void the_notices_file_is_written_beside_the_built_site_with_its_compressed_copies()
    {
        //Arrange
        using var folder = new TempFolder();
        var paths = ArrangePaths(folder);
        Directory.CreateDirectory(paths.ApiProjectDirectory);
        folder.Write("samples/WorkSite/frontend/Cargo.toml", "[package]\nname = \"worksite-frontend\"\nversion = \"0.1.0\"\n");
        var frontend = new PlatformFrontend(WorkSiteFrontend.CreateOptions(paths, null));
        var notices = Builder.CombineNotices(string.Concat(Enumerable.Repeat("WorkSite's own notices.\n", 200)), string.Concat(Enumerable.Repeat("The platform's notices.\n", 200)));

        //Act
        var result = frontend.WriteBuiltFile(paths.ApiProjectDirectory, BuilderPaths.BuiltNoticesFileName, notices, FrontendConfiguration.Release, TestContext.Current.CancellationToken);

        //Assert
        File.ReadAllText(paths.BuiltNoticesFile).Should().Be(notices);
        File.Exists(paths.BuiltNoticesFile + ".br").Should().BeTrue();
        File.Exists(paths.BuiltNoticesFile + ".gz").Should().BeTrue();
        result.Files.Should().HaveCount(1);
    }
```

**Watch for.**
- Write it after EVERY build: a full build (and a build of the root
  application) removes everything in `frontend-built/` it did not write
  itself, this file and its copies included.
- Never write it into `wwwroot/`: that folder is the developer's own files;
  the build output goes into `frontend-built/`.
- Pass the build's configuration, so the copies match what the build makes.
- `PlatformCrates.ReadNotices` covers the platform's crates only. Crates an
  application adds, and crates a registered crate bundle adds, are the
  application's (or the bundle package's) to record.
- The build refuses to start when the application's own notices file is
  missing: it is part of the sample.
- The test repeats its text 200 times so the file is large enough to be
  compressed (a copy is written only when it is smaller).

**See also.** AGENT-README.txt, NOTICES FOR A BUILT SITE and STEP 3 (A FILE
OF THE BUILD PROGRAM'S OWN).

### Serve the platform's notices beside the built sites

**Also seen in.** `CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs`,
`CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs`
(each with more notices joined in; see the next recipes)

**When you want this.** The built site contains the platform's crates, and you
want their notices served at `/THIRD-PARTY-NOTICES.txt` with the same
compressed copies and caching as the rest of the build, without putting build
output into `wwwroot/`.

**The shape.** After every build, the build program writes
`PlatformCrates.ReadNotices()` into `frontend-built/` with
`PlatformFrontend.WriteBuiltFile(backendDirectory, relativePath, text,
configuration, token)`. The file's address is its relative path; a Release
build gives it Brotli and gzip copies as the build gives its own files.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        // After EVERY build: a full build (and one of the root application) removes the files it
        // did not write itself. WriteBuiltFile gives it compressed copies, as the build gives its own.
        frontend.WriteBuiltFile(backendDirectory, "THIRD-PARTY-NOTICES.txt", PlatformCrates.ReadNotices(), configuration, cancellationToken);
```

**Watch for.**
- Pass the build's own configuration so the copies match (Debug: none).
- `WriteBuiltFile` refuses a path inside a registered named application's
  folder, a file the root application's site holds, a `.gitignore`, a
  `.br`/`.gz` name and the manifest's name.
- The notices cover the platform's crates only; an application with
  third-party material of its own (or crate bundles) owes its own notices. This
  sample has none.
- `/THIRD-PARTY-NOTICES.txt` is served with `Cache-Control: no-cache`.

**See also.** AGENT-README.txt, NOTICES FOR A BUILT SITE and WriteBuiltFile.

### Write one notices file for the platform's crates and every bundle's

**Also seen in.** GraphicsDemo (platform, WebGpu, graphics and animation
notices), AudioDemo (platform and audio notices), WorkSite (its own notices
file and the platform's).

**When you want this.** The built WebAssembly file contains third-party
crates - the platform's, and every registered bundle's - so their notices
must be served with the site. The platform's notices do not cover the
bundles' crates.

**The shape.** After every build, the build program joins the notices each
package hands it (`PlatformCrates.ReadNotices()`, `WebGpuCrates.ReadNotices()`,
`GraphicsCrates.ReadNotices()`, `AudioCrates.ReadNotices()`) and writes them
into the backend's `frontend-built/` with `PlatformFrontend.WriteBuiltFile`,
passing the build's configuration so the file gets the same compressed copies
a build would. The backend then serves it at `/THIRD-PARTY-NOTICES.txt`. The
sample's own sound files and drawn shapes are its own work and need no notice.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    /// <summary>
    /// Builds the application into the backend project's frontend-built folder, and writes the site's notices file
    /// beside it (PlatformFrontend.WriteBuiltFile, with its compressed copies): the platform's crates, the WebGpu and
    /// graphics crates and the audio crates are compiled into the application's WebAssembly. The sample's sound files
    /// and pictures are its own work (Apache-2.0; the sounds: backend/SoundAndPicture.Assets/Sounds/SOUND-FILES.txt;
    /// the pictures are shapes the frontend draws) and need no notice.
    /// </summary>
    private static async Task BuildAsync(PlatformFrontend frontend, string root, FrontendConfiguration configuration, CancellationToken cancellationToken)
    {
        await MaterializeAsync(frontend, cancellationToken);
        var backendDirectory = Path.GetDirectoryName(BackendProject(root));
        var built = await frontend.BuildAsync(configuration, backendDirectory, cancellationToken);
        frontend.WriteBuiltFile(backendDirectory, "THIRD-PARTY-NOTICES.txt",
            PlatformCrates.ReadNotices() + "\n\n\n" + WebGpuCrates.ReadNotices() + "\n\n\n" + GraphicsCrates.ReadNotices() + "\n\n\n" + AudioCrates.ReadNotices(),
            configuration, cancellationToken);
        Console.WriteLine($"  built {built.BuiltFileCount} files into {built.BuiltApplicationDirectory}");
        foreach (var warning in built.CompilerWarnings)
        {
            Console.WriteLine("  COMPILER WARNING: " + warning);
        }
    }
```

**Watch for.**
- Write the file after EVERY build: a full build removes anything in
  `frontend-built/` it did not write.
- Never write it into `wwwroot/`, which holds the developer's own files.
- The build program also prints the Rust compiler's warnings from
  `CompilerWarnings`; the sample's rule is zero warnings from the .NET build,
  `cargo check` and the dx build.

**See also.** AGENT-README.txt, NOTICES FOR A BUILT SITE and STEP 3 (A FILE
OF THE BUILD PROGRAM'S OWN); the Audio package's AGENT-README, NOTICES FOR A
BUILT SITE.

### Link the site's third-party notices from the footer and the about page

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/public.rs`
(the footer)

**When you want this.** A built site carries open-source code and a font whose
licences ask for notices, and visitors should be able to read them.

**The shape.** A plain link to `/THIRD-PARTY-NOTICES.txt`, written as an `a`
element (a full-page request), not a router `Link`. The build program writes
that file into the built site after every build (the application's own notices
followed by the platform crates' notices), and the Backend library serves it at
that address like the built site's other files.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/about.rs
            section { class: "flex flex-col gap-4 rounded-2xl bg-slate-50 p-6 ring-1 ring-slate-200 sm:flex-row sm:items-center sm:p-8",
                div { class: "flex size-11 shrink-0 items-center justify-center rounded-xl bg-white text-indigo-600 ring-1 ring-slate-200",
                    Icon { name: IconName::Layers, class: "size-6" }
                }
                div {
                    h2 { class: "text-base font-semibold text-slate-900", "Open-source components" }
                    p { class: "mt-1 text-sm leading-6 text-slate-600",
                        "WorkSite is built on open-source libraries. Their licences and notices are listed in "
                        a { href: "/THIRD-PARTY-NOTICES.txt", class: LINK, "the third-party notices" }
                        "."
                    }
                }
            }
```

**See also.** AGENT-README.txt "NOTICES FOR A BUILT SITE"; "Serve the
third-party notices beside the built site".
