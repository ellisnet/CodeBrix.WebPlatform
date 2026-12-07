# CodeBrix.WebPlatform Blueprints: Styling and theming

These recipes cover how a CodeBrix.WebPlatform frontend is styled. Every
frontend uses Tailwind through the packaged program: nothing is installed on
the build machine, the build program's host-tools package brings it, and the
FrontendBuilder runs it. The first recipes say how to write `tailwind.css`,
what the build does with it, where the generated stylesheet goes, and how that
stylesheet reaches the page under a Content-Security-Policy that allows no
inline styles. Then the one rule every component follows: Tailwind finds only
class names written out in full in the Rust source, so class lists are
constants and a value from data picks between complete literals.

The next recipes give an application its own typeface - an application may
supply and use its own fonts, carrying each font file and its licence file
itself; only the CodeBrix libraries are held to fonts shipped in a CodeBrix.*
NuGet package - and its own fixed light or dark look, and keep wide tables inside
their cards on a narrow screen. The last section is a shared theme and design
system for several applications: one theme stylesheet imported by every
frontend, Tailwind's own colours and fonts switched off, a fluid type scale
named with `@utility`, motion tokens that respect reduced motion, page-wide
defaults in the base layer, the palette carried in Rust for GPU code, a
specimen page, and the method that ties them together. Reach for this file
when you set up a new frontend's styling, when the stylesheet is missing or a
class has no effect, or when several applications must look like one site.
Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Generate the stylesheet from the Rust files with the packaged Tailwind](#generate-the-stylesheet-from-the-rust-files-with-the-packaged-tailwind)
- [Get the packaged Tailwind into the build without installing anything](#get-the-packaged-tailwind-into-the-build-without-installing-anything)
- [Know what the build does with tailwind.css and where the stylesheet goes](#know-what-the-build-does-with-tailwindcss-and-where-the-stylesheet-goes)
- [Know how the stylesheet reaches the page under the security policy](#know-how-the-stylesheet-reaches-the-page-under-the-security-policy)
- [Make every class name visible to the scanner](#make-every-class-name-visible-to-the-scanner)
- [Keep the design's class lists as named constants written out in full](#keep-the-designs-class-lists-as-named-constants-written-out-in-full)
- [Map data values to Tailwind classes with exhaustive matches](#map-data-values-to-tailwind-classes-with-exhaustive-matches)
- [Serve the application's own typeface from a fixed-name asset folder](#serve-the-applications-own-typeface-from-a-fixed-name-asset-folder)
- [Give each application its own fixed theme, light or always dark](#give-each-application-its-own-fixed-theme-light-or-always-dark)
- [Keep wide tables inside their card on a narrow screen](#keep-wide-tables-inside-their-card-on-a-narrow-screen)
- [Import one theme file into every frontend's Tailwind input](#import-one-theme-file-into-every-frontends-tailwind-input)
- [Allow only the theme's colours and fonts](#allow-only-the-themes-colours-and-fonts)
- [Declare a fluid type scale as tokens and name the type styles with @utility](#declare-a-fluid-type-scale-as-tokens-and-name-the-type-styles-with-utility)
- [Keep motion in the theme: one easing, named animations, reduced motion respected](#keep-motion-in-the-theme-one-easing-named-animations-reduced-motion-respected)
- [Set page-wide defaults once in the theme's base layer](#set-page-wide-defaults-once-in-the-themes-base-layer)
- [Keep the palette in Rust beside the theme tokens, with linear values for GPU code](#keep-the-palette-in-rust-beside-the-theme-tokens-with-linear-values-for-gpu-code)
- [Show the design system on a specimen page](#show-the-design-system-on-a-specimen-page)
- [Run a design system from one theme, one component crate and one specimen page](#run-a-design-system-from-one-theme-one-component-crate-and-one-specimen-page)

## Related blueprints

- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the components that use these class lists and consume the shared theme's tokens
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program, the host-tools package and the fixed frontend layout the stylesheet belongs to
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the Content-Security-Policy that decides how styles and fonts may reach the page
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - the shared crate and the several frontends one theme serves
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - the test that keeps the Rust palette and the theme tokens equal
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - styling topics no sample shows yet, such as a visitor's own light/dark switch and the Styling add-in's options and tools used directly

---

## The packaged Tailwind and tailwind.css

### Generate the stylesheet from the Rust files with the packaged Tailwind

**Also seen in.** the `tailwind.css` of every sample frontend.

**When you want this.** The application styles everything with Tailwind
utility classes written in its Rust components, and the stylesheet must hold
exactly the classes used.

**The shape.** The developer's own `frontend/tailwind.css` imports Tailwind
and names the Rust sources with `@source`; the build writes the generated
stylesheet to `assets/generated/tailwind.css` (build output, ignored in git),
and `main.rs` names that file as an asset.

**Code.**

```css
/* From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/tailwind.css */
@import "tailwindcss";
@source "./src/**/*.rs";
```

**Watch for.**
- Class names must appear whole in the Rust source for Tailwind to find them:
  the sample keeps them in string constants and literal `class:` values (see
  "Make every class name visible to the scanner").
- `GenerateMissingStylesheet` (on by default) writes a missing input
  stylesheet when materializing.

**See also.** AGENT-README.txt, THE PACKAGED TAILWIND.

### Get the packaged Tailwind into the build without installing anything

**Also seen in.** every sample's build csproj (the same conditional host-tools groups);
ApplicationSplitter, WorkSite and GraphicsDemo MAINTAINER-README.txt ("nothing to install
for Tailwind; one on PATH is never used")

**When you want this.** Every platform frontend is styled with Tailwind, and the machine that
builds it needs the standalone Tailwind program. You want that program to come with the
build program's packages, so a fresh machine needs only .NET and Rust - no Node.js, no npm,
no Tailwind on PATH.

**The shape.** The build program references the FrontendBuilder and the host-tools package of
the machine it is built on. The host-tools package depends on the Styling package of the same
platform, which copies Tailwind Labs' standalone program beside the build program as
`tailwind/<rid>/tailwindcss` (with its licence, its third-party notices and `version.txt`).
Nothing in the build program names Tailwind: the FrontendBuilder finds the program there,
checks it, and runs it.

**Code.**

The host-tools references, one per build machine, each only on its own platform. None of
the samples references a Styling package itself; the samples' project files are the source
of truth for the exact package and version.

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/SoundAndPicture.BuildFrontend.csproj -->
<!--
  dx and wasm-bindgen: the host-tools package of the machine this program is built and run on. All five are named,
  each only on its own platform; the package copies its programs beside this program (frontend-tools/<rid>/).
-->
<ItemGroup Condition="$([MSBuild]::IsOSPlatform('Linux')) And '$([System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture)' == 'X64'">
  <PackageReference Include="CodeBrix.WebPlatform.FrontendBuilder.LinuxX64..." Version="$(WebPlatformPackageVersion)" />
</ItemGroup>
<!-- ... the same for LinuxArm64, WindowsX64, MacOSArm64 and MacOSX64 -->
```

What the sample's own documentation tells a developer to install - and what it does not:

```text
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
What must be installed (the build program checks and tells you; it installs
nothing): the .NET ... SDK; Rust (rustup) at the platform's minimum version
or later with the WebAssembly target (`rustup target add
wasm32-unknown-unknown`). No C compiler, and no Tailwind: dx and
wasm-bindgen come prebuilt in the host-tools package, and the standalone
Tailwind program in its Styling package dependency.
```

WorkSite's own checks say the same in code: it adds a Docker check of its own beside the
platform's, and nothing for Tailwind.

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/Prerequisites.cs
/// <summary>
/// WorkSite's own prerequisites, beside the ones CodeBrix.WebPlatform.FrontendBuilder checks
/// for every platform frontend: Docker for the containers. Nothing is ever installed by the
/// build program (Tailwind comes in the host-tools package, through its Styling package).
/// </summary>
```

What the FrontendBuilder does with the program (AGENT-README, THE PACKAGED TAILWIND and
STEP 3):

- `check` (CheckPrerequisitesAsync) reports a Tailwind item: the packaged program is beside
  the build program and answers `--help` with its version. A Tailwind on PATH is never
  looked at. When it is missing, the item says which package to add.
- `generate` (MaterializeAsync) runs it once by its full path when the generated stylesheet
  is missing (see "Know what the build does with tailwind.css and where the stylesheet
  goes").
- `build` and `serve` start dx with `tailwind/<rid>/` FIRST on PATH, so the tailwindcss dx
  runs is always the packaged one; and they refuse to start ("The build cannot start: ...")
  when the packaged program is missing, rather than letting dx fail on the stylesheet.

**Watch for.**
- Reference the package of the machine that BUILDS the frontend, not of the server the site
  is deployed to.
- There is no Windows Arm64, musl or other Tailwind package: the host-tools platforms
  (Linux x64 and Arm64, Windows x64, macOS Arm64 and x64) are the only build machines.
- A build program that names its own dx and wasm-bindgen (DxPath, WasmBindgenPath) and
  references no host-tools package must reference the Styling package of its machine itself
  (the Styling AGENT-README shows a condition on `$(NETCoreSdkRuntimeIdentifier)` for that).
  No sample does this.
- Do not delete `LICENSE-Tailwind.txt` or `THIRD-PARTY-NOTICES-Tailwind.txt` from beside the
  program; the program contains code under several licences.

**See also.** CodeBrix.WebPlatform AGENT-README, INSTALLATION (THE HOST-TOOLS PACKAGE) and
THE PACKAGED TAILWIND; CodeBrix.WebPlatform.Styling AGENT-README (TailwindTool, for a build
program that runs the program itself).

### Know what the build does with tailwind.css and where the stylesheet goes

**Also seen in.** every frontend folder (the same two fixed paths); ApplicationSplitter
MAINTAINER-README.txt (A FRESH CLONE)

**When you want this.** Before you write a stylesheet or touch Dioxus.toml: the platform owns
the Tailwind paths and the moments Tailwind runs, and knowing them explains a fresh clone that
will not compile and a setting that the build refuses.

**The shape.** Two fixed files per frontend folder: `tailwind.css` (the developer's input,
committed) and `assets/generated/tailwind.css` (the generated stylesheet, build output that
ignores itself in git). MaterializeAsync writes the generated file once when it is missing,
so `cargo check` works on a fresh clone; dx rewrites it on every build, with the packaged
program first on PATH. The root component names the generated file with
`asset!()`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
```

The sample's maintainer notes on a fresh clone:

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
A FRESH CLONE: the frontend does not compile, with cargo or with dx, until
`generate` has written src/generated, platform/ and .cargo/ - and the
Tailwind stylesheet main.rs names (assets/generated/tailwind.css), which the
platform's Materialize writes with the packaged Tailwind when it is missing.
```

And Dioxus.toml stays free of any Tailwind setting:

```toml
# From CodeBrix.WebPlatform/samples/WorkSite/frontend/Dioxus.toml
# Settings for `dx` (the Dioxus build tool). Only the page title is set here (it fills
# `{app_title}` in index.html); everything else keeps dx's defaults.
[application]
name = "WorkSite"

[web.app]
title = "WorkSite"
```

The details, from the AGENT-README (STEP 2, item 8, and GIT: WHAT IS BUILD OUTPUT):

- The input is `<frontend>/tailwind.css`; when it does not exist the frontend does not use
  Tailwind and the step reports NotApplicable.
- The generated stylesheet is written only when MISSING, by `tailwindcss -i <input> -o
  <output>` in the frontend folder. An existing one is never touched by Materialize (dx
  rewrites it on every build). The result's `Stylesheet` (a StylesheetOutcome: Generated,
  AlreadyPresent, NotApplicable, SwitchedOff, SkippedTailwindNotAvailable,
  SkippedTailwindFailed) and `StylesheetMessage` say what happened; a failure here does NOT
  fail Materialize. `GenerateMissingStylesheet = false` switches the step off; no sample
  does.
- `assets/generated/` carries its own `.gitignore` (written by Materialize, Build and Serve),
  so the application needs no ignore rule for it - and Tailwind, which honours .gitignore
  files, never reads class names from build output.
- Setting `tailwind_input` or `tailwind_output` in Dioxus.toml to anything else makes
  MaterializeAsync fail first, and BuildAsync / ServeAsync fail before dx starts.

**Watch for.**
- "Asset at /assets/generated/tailwind.css doesn't exist" from cargo after generate: the
  packaged Tailwind is not beside the build program, or it failed; StylesheetMessage says
  which. Reference the machine's host-tools package, rebuild the build program, generate
  again.
- The asset path is `/assets/generated/tailwind.css`, never `/assets/tailwind.css`.
- The generated stylesheet's name keeps its dx hash from build to build unless a change adds
  or removes a class (AGENT-README, CODE SPLITTING): the build's own output is not scanned.

**See also.** AGENT-README, FRONTENDBUILDER API REFERENCE: STEP 2 (item 8) and THE FIXED
LAYOUT; GIT: WHAT IS BUILD OUTPUT.

### Know how the stylesheet reaches the page under the security policy

**Also seen in.** every sample backend's Program.cs carries the same `style-src 'self'`
(AudioDemo, BrixInvaders, CardsAndDiceDemo, GameEngineDemo, GoddessTempleDiscovery,
ApplicationSplitter, ControlGallery, PlotterDemo, GraphicsDemo; WorkSite from
SecuritySettings.DefaultContentSecurityPolicy); the "Tailwind classes only" module comments of
AudioDemo, GameEngineDemo, SoundAndPicture and ControlGallery ui.rs

**When you want this.** To know why the samples' styling looks the way it does: every rule
comes from one generated stylesheet file served by the site, and nothing else can style the
page.

**The shape.** The backend's Content-Security-Policy says `style-src 'self'`: stylesheets from
the site itself only, and no inline styles (no `style` attributes, no `<style>` elements). The
generated Tailwind stylesheet is a file of the built site, linked by `document::Stylesheet`,
so it is allowed. A font from the site needs nothing more (`default-src 'self'`, no
`font-src`).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/Program.cs
    /// <summary>
    /// The Content-Security-Policy every answer carries. Scripts, styles and connections come from this site only;
    /// <c>'wasm-unsafe-eval'</c> is what lets a browser compile WebAssembly. WebGPU and Web Audio need nothing more:
    /// the frontend draws and plays from its own WebAssembly, with no script of its own.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; "
        + "connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
```

```rust
// From CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/ui.rs
//! The few pieces of page every page uses (Tailwind classes only: the site's policy allows no inline styles).
```

**Watch for.**
- Under this policy the samples keep to classes: anything a class cannot say goes into
  tailwind.css (the ControlGallery sample keeps a `@keyframes` rule there), and sizes that
  vary with data are SVG attributes or one of a set of literal classes (see "Draw a column
  chart in inline SVG without inline styles" and "Draw charts with Tailwind classes instead
  of inline styles" in BLUEPRINTS-ComponentsAndForms.md).
- A stylesheet or font from another site (a CDN) is refused. Bring the file into the site.
- GoddessTempleDiscovery's policy adds `blob:` to `img-src`; `style-src` is the same in every
  sample.

**See also.** "Send a Content-Security-Policy that lets WebAssembly compile and nothing
more" in BLUEPRINTS-SecurityAndAuth.md (the policy itself and the other headers).

## Class names the scanner can see

### Make every class name visible to the scanner

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/colors.rs`,
`CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/ui.rs`, the
`components/ui.rs` of each frontend under
`CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/`,
`CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/charts.rs`,
`CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/system.rs`,
`CodeBrix.WebPlatform.GameEngine/samples/GoddessTempleDiscovery/frontend/src/panes.rs`

**When you want this.** Any class that depends on state. Tailwind reads the source files as
text and generates a class only when the complete name appears somewhere; a name assembled at
run time (`format!("w-[{}%]", n)`, `format!("bg-{colour}-600")`) is never generated and the
element silently goes unstyled.

**The shape.** Each frontend's `tailwind.css` imports Tailwind and names its
own Rust sources with an `@source` line; the packaged Tailwind builds the
stylesheet from the class names it finds there. Keep whole class names in the
source, in one of a few shapes: a named constant per look; an `if`/`else` (or
`match`) whose arms are complete lists; a helper that receives a complete
token from its caller; a fixed table of whole names that a value is snapped
to.

**Code.**

```css
/* From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/tailwind.css */
@import "tailwindcss";
@source "./src/**/*.rs";
```

Named constants, one per look (ControlGallery's ui.rs):

```rust
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/ui.rs
/// The class of a button.
pub const BUTTON: &str = "rounded-md bg-sky-700 px-3 py-1 text-sm text-white hover:bg-sky-600 disabled:bg-slate-400";

/// The class of a text input.
pub const INPUT: &str = "rounded border border-slate-400 bg-white px-2 py-1 text-sm text-slate-900 dark:bg-slate-800 dark:text-slate-100";

/// The class of a read-out line.
pub const READOUT: &str = "font-mono text-sm";

/// The class of a link in a page's text.
pub const LINK: &str = "text-sky-800 underline dark:text-sky-300";
```

A helper that formats the shared part and takes the colour as a complete token from each
caller (AudioDemo) - `bg-indigo-600` and `bg-amber-500` appear whole at the call sites:

```rust
// From CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/pages/analysis.rs
    let lit = |on: bool, colour: &str| if on { format!("w-40 rounded-lg {colour} px-6 py-5 text-center font-mono text-2xl font-semibold text-white") } else { "w-40 rounded-lg bg-slate-200 px-6 py-5 text-center font-mono text-2xl font-semibold text-slate-400".to_string() };
    let beat_class = lit(beat_lit, "bg-indigo-600");
    let flag_class = if beat_now { "rounded bg-indigo-400 px-2 py-1 font-mono text-xs text-white" } else { "rounded bg-slate-100 px-2 py-1 font-mono text-xs text-slate-400" };
```

A fixed table of arbitrary-value classes, one per row, chosen by data (PlotterDemo):

```rust
// From CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/frontend/src/pages/text_rendering/mod.rs

/// One row of the grid: the default font size and the classes of the browser-text strip in that row's sizes (written
/// out whole so that the stylesheet generator finds them).
struct RowSpec {
    size: f64,
    text_class: &'static str,
    title_class: &'static str,
    subtitle_class: &'static str,
}

/// The rows: default font sizes 10, 12 and 14; the title 1.5 times and the subtitle 14/12 times the size.
const ROWS: [RowSpec; 3] = [
    RowSpec { size: 10.0, text_class: "text-[10px]", title_class: "text-[15px]", subtitle_class: "text-[11.6667px]" },
    RowSpec { size: 12.0, text_class: "text-[12px]", title_class: "text-[18px]", subtitle_class: "text-[14px]" },
    RowSpec { size: 14.0, text_class: "text-[14px]", title_class: "text-[21px]", subtitle_class: "text-[16.3333px]" },
```

Both arms of a condition complete (GraphicsDemo):

```rust
// From CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/page_scene.rs
    let canvas_class = if hidden() { "invisible absolute inset-0 block h-full w-full touch-none select-none" } else { "absolute inset-0 block h-full w-full touch-none select-none" };
```

**Watch for.**
- Interpolation is fine when what is interpolated is itself a complete class list defined as
  a literal (`class: "{button}"`, `"{BUTTON} gallery-slide"`); it is wrong when the pieces
  are fragments of one class name.
- A value that varies continuously (a percentage) cannot have a class per value: snap it to
  a fixed set of whole classes (ApplicationSplitter's five-percent width steps), or set the
  one property at run time through the element's style object ("Change one value at run
  time without a style attribute", in the CodeBrix.WebPlatform.PlayTest blueprints,
  BLUEPRINTS-ApplicationStructure.md).
- Say so in the module's first doc comment ("Class lists are complete literals so that
  Tailwind finds every name"), so the next developer does not "simplify" the table into a
  `format!`.
- `MaterializeAsync` writes the generated stylesheet
  (`assets/generated/tailwind.css`) when it is missing; dx rewrites it on every
  build. The application names it with
  `asset!("/assets/generated/tailwind.css")`.
- Build output folders ignore themselves, so Tailwind never reads class names
  from `target/`.

**See also.** "Keep the design's class lists as named constants written out in
full" and "Map data values to Tailwind classes with exhaustive matches" (the
constants and the matches in full, from WorkSite); AGENT-README.txt, THE
PACKAGED TAILWIND, and CODE SPLITTING (a class added or removed renames the
stylesheet).

### Keep the design's class lists as named constants written out in full

**Also seen in.** WorkSite's `src/util/colors.rs` and every layout and page; the
`components/ui.rs` of each ApplicationSplitter frontend

**When you want this.** Buttons, inputs, cards and links should look the same
on every page, and Tailwind must find every class name when it scans the
source.

**The shape.** `components/ui.rs` holds `pub const` strings, one per kind of
control (primary, secondary, danger, ghost and icon buttons, input and invalid
input, label, card, link). Pages use them directly (`class: BTN_PRIMARY`) or
add a few classes in a format string (`class: "{BTN_SECONDARY} mt-6"`). A
variant is a second complete constant, not a string built at run time.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/ui.rs
//! The shared look: button and field class lists, and small building blocks (spinner, loading /
//! empty / error states, page header, badges). Class lists are complete literals so Tailwind
//! finds every name.

use codebrix_webplatform::browser;
use dioxus::prelude::*;

use crate::components::icons::{Icon, IconName};
use crate::util::colors;

pub const BTN_PRIMARY: &str = "inline-flex min-h-10 cursor-pointer items-center justify-center gap-2 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white shadow-sm transition-colors hover:bg-indigo-500 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600 disabled:cursor-not-allowed disabled:opacity-60";
pub const BTN_SECONDARY: &str = "inline-flex min-h-10 cursor-pointer items-center justify-center gap-2 rounded-lg bg-white px-4 py-2 text-sm font-semibold text-slate-700 shadow-sm ring-1 ring-slate-300 ring-inset transition-colors hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600 disabled:cursor-not-allowed disabled:opacity-60";
pub const BTN_DANGER: &str = "inline-flex min-h-10 cursor-pointer items-center justify-center gap-2 rounded-lg bg-red-600 px-4 py-2 text-sm font-semibold text-white shadow-sm transition-colors hover:bg-red-500 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-600 disabled:cursor-not-allowed disabled:opacity-60";
pub const BTN_GHOST: &str = "inline-flex min-h-10 cursor-pointer items-center justify-center gap-2 rounded-lg px-3 py-2 text-sm font-medium text-slate-600 transition-colors hover:bg-slate-100 hover:text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600 disabled:cursor-not-allowed disabled:opacity-60";
pub const BTN_ICON: &str = "inline-flex size-10 shrink-0 cursor-pointer items-center justify-center rounded-lg text-slate-500 transition-colors hover:bg-slate-100 hover:text-slate-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600 disabled:cursor-not-allowed disabled:opacity-50";
pub const BTN_ICON_DANGER: &str = "inline-flex size-10 shrink-0 cursor-pointer items-center justify-center rounded-lg text-slate-500 transition-colors hover:bg-red-50 hover:text-red-600 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-600 disabled:cursor-not-allowed disabled:opacity-50";

pub const INPUT: &str = "block min-h-10 w-full rounded-lg border-0 bg-white px-3 py-2 text-base text-slate-900 shadow-sm ring-1 ring-slate-300 ring-inset placeholder:text-slate-400 focus:ring-2 focus:ring-indigo-600 focus:outline-none focus:ring-inset disabled:cursor-not-allowed disabled:bg-slate-50 disabled:text-slate-500 sm:text-sm";
pub const INPUT_INVALID: &str = "block min-h-10 w-full rounded-lg border-0 bg-white px-3 py-2 text-base text-slate-900 shadow-sm ring-1 ring-red-400 ring-inset placeholder:text-slate-400 focus:ring-2 focus:ring-red-600 focus:outline-none focus:ring-inset disabled:cursor-not-allowed disabled:bg-slate-50 disabled:text-slate-500 sm:text-sm";
pub const LABEL: &str = "mb-1.5 block text-sm font-medium text-slate-700";
pub const CARD: &str = "rounded-xl border border-slate-200 bg-white shadow-sm";
pub const LINK: &str = "rounded font-semibold text-indigo-600 underline-offset-4 hover:text-indigo-500 hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600";
```

**Watch for.**
- Tailwind scans `src/**/*.rs` (the `@source` line of `tailwind.css`) for
  literal class names. A class assembled from pieces at run time
  (`format!("bg-{color}-500")`) is never generated.
- Every control has a visible `focus-visible:outline` and a `disabled:` style;
  keep both when you add a variant.
- `min-h-10` gives every button a comfortable touch target.

**See also.** "Make every class name visible to the scanner" (the scanner
rule behind these constants); "Keep the page pieces and class
strings in one ui module" in BLUEPRINTS-ComponentsAndForms.md.

### Map data values to Tailwind classes with exhaustive matches

**Also seen in.** WorkSite's `src/components/ui.rs`, `src/components/charts.rs`
and `src/components/form.rs`

**When you want this.** A value from the API (a client's colour name) decides
the colour of badges, dots, chart bars and the picker's ring, and Tailwind must
still generate every class.

**The shape.** `util/colors.rs` lists the colour names the API accepts and one
function per use returning a `&'static str` written out in full. Unknown names
fall back to slate, and `normalise` turns an unknown name into the default. A
test proves every contract colour has its own classes.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/colors.rs
//! The client colours from the API contract and the Tailwind classes for each. Every class is
//! written out in full so Tailwind's scanner finds it; never build these names at run time.

/// The colour names the API accepts, in the order the picker shows them.
pub const CLIENT_COLORS: [&str; 10] = [
    "slate", "red", "orange", "amber", "green", "teal", "sky", "indigo", "violet", "pink",
];

/// The colour a new client starts with.
pub const DEFAULT_CLIENT_COLOR: &str = "indigo";

pub fn color_label(color: &str) -> &'static str {
    match color {
        "red" => "Red",
        "orange" => "Orange",
        "amber" => "Amber",
        "green" => "Green",
        "teal" => "Teal",
        "sky" => "Sky",
        "indigo" => "Indigo",
        "violet" => "Violet",
        "pink" => "Pink",
        _ => "Slate",
    }
}

/// Background, text and ring classes for a client badge.
pub fn badge_classes(color: &str) -> &'static str {
    match color {
        "red" => "bg-red-50 text-red-700 ring-red-600/20",
        "orange" => "bg-orange-50 text-orange-700 ring-orange-600/20",
        "amber" => "bg-amber-50 text-amber-800 ring-amber-600/25",
        "green" => "bg-green-50 text-green-700 ring-green-600/20",
        "teal" => "bg-teal-50 text-teal-700 ring-teal-600/20",
        "sky" => "bg-sky-50 text-sky-700 ring-sky-600/20",
        "indigo" => "bg-indigo-50 text-indigo-700 ring-indigo-600/20",
        "violet" => "bg-violet-50 text-violet-700 ring-violet-600/20",
        "pink" => "bg-pink-50 text-pink-700 ring-pink-600/20",
        _ => "bg-slate-100 text-slate-700 ring-slate-500/20",
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/colors.rs
/// Returns `color` when it is one the API knows, otherwise the default.
pub fn normalise(color: &str) -> &'static str {
    CLIENT_COLORS
        .iter()
        .copied()
        .find(|c| *c == color)
        .unwrap_or(DEFAULT_CLIENT_COLOR)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_contract_colour_has_its_own_classes() {
        for color in CLIENT_COLORS {
            assert!(
                badge_classes(color).split(' ').any(|c| c.starts_with("bg-") && c.contains(color)),
                "{color}"
            );
            assert!(dot_class(color).contains(color), "{color}");
            assert!(fill_class(color).contains(color), "{color}");
            assert!(selected_ring_class(color).contains(color), "{color}");
            assert_eq!(color_label(color).to_lowercase(), color);
        }
    }

    #[test]
    fn unknown_colours_fall_back() {
        assert_eq!(badge_classes("chartreuse"), badge_classes("slate"));
        assert_eq!(normalise("chartreuse"), DEFAULT_CLIENT_COLOR);
        assert_eq!(normalise("teal"), "teal");
        assert_eq!(fill_class(""), "fill-indigo-500");
    }
}
```

**Watch for.** The comment says it plainly: never build these names at run
time. Adding a colour to the contract means adding a line to every match; the
test catches the one you forget.

## Fonts, light and dark, narrow screens

### Serve the application's own typeface from a fixed-name asset folder

**Also seen in.** CodeBrix.WebPlatform AGENT-README.txt, FONTS (which describes this
route as the usual one)

**When you want this.** The application has its own typeface, the
stylesheet's `@font-face` must name an address that does not change between
builds, and every `font-sans` text should pick the face up without a class
change anywhere in the Rust. Which font is the application's choice: an
application may supply and use its own fonts, and that is intended and
supported. The application carries the font file and its licence file itself;
any font whose licence lets you ship it works the same way. The
CodeBrix.WebPlatform packages ship no font, and the libraries themselves use
and name only fonts that ship in a CodeBrix.* NuGet package - a rule for the
libraries, not for your application. WorkSite sets its text in Roboto, the
font of the CodeBrix.Platform.Fonts.Roboto package.

**The shape.** The font and its licence file sit together in
`frontend/assets/fonts/` (`Roboto.ttf`, `OFL.txt`). `main.rs` declares the
FOLDER as an asset: dx copies a folder into the site under its own name and
never adds a hash to the names in it. Nothing in Rust reads the folder, so the
static carries `#[used]` to keep it in the build. `tailwind.css` keeps a plain
CSS `@font-face` rule (Tailwind passes it through unchanged, address included)
and an `@theme` block that sets Tailwind's own variable `--font-sans`, so the
font becomes the `font-sans` family.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
/// WorkSite's typeface (Roboto, with its licence file beside it). A FOLDER asset: dx copies the
/// folder into the site under its own name and never adds a hash to the names in it, so the
/// stylesheet's `@font-face` can name the fixed address `/assets/fonts/Roboto.ttf`. Nothing in the
/// Rust code reads it, so `#[used]` keeps it in the build (dx finds the assets it copies in the
/// compiled program).
#[used]
static FONTS: Asset = asset!("/assets/fonts", AssetOptions::folder());
```

```css
/* From CodeBrix.WebPlatform/samples/WorkSite/frontend/tailwind.css */
@import "tailwindcss";
@source "./src/**/*.rs";

/* WorkSite's typeface: Roboto, the variable font (every weight from 100 to 900 in one file), from
   assets/fonts/. That folder is copied into the site under its own name, without dx's hash
   (main.rs declares it as a folder asset), so this address is fixed. The font comes from this
   site, which the Content-Security-Policy allows (no font-src: default-src 'self' covers it). */
@font-face {
  font-family: "Roboto";
  src: url("/assets/fonts/Roboto.ttf") format("truetype");
  font-weight: 100 900;
  font-style: normal;
  font-display: swap;
}

@theme {
  --font-sans: "Roboto", sans-serif;
}
```

**Watch for.**
- An `asset!()` of the `.ttf` itself would get a hashed name the stylesheet
  cannot know.
- Write the `url()` absolute. The generated stylesheet is served from another
  folder under a hashed name, so a relative url would not reach the fonts. A
  frontend served under a name (a named application) puts its name in front:
  `/<name>/assets/fonts/...` (`/sales/assets/fonts/...`).
- No `font-src` is needed in the Content-Security-Policy: `default-src 'self'`
  allows a font from the site itself. A font from another site is not allowed.
- Keep the licence file beside the font; it is copied and served with it.
  Record the font in the application's notices too.
- `@theme` is also where colour or spacing tokens go. WorkSite sets only the
  font token and uses Tailwind's palette classes (`slate`, `indigo`...) for
  colour; the shared-theme recipes at the end of this file declare a whole
  set of tokens.

**See also.** AGENT-README.txt "FONTS" (what the backend serves the font with:
`font/ttf`, the precompressed copies, `Cache-Control: no-cache`, and the
alternative of a backend file action); "Import one theme file into every
frontend's Tailwind input" for a font shared by several applications.

### Give each application its own fixed theme, light or always dark

**Also seen in.** CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/index.html
(`scheme-dark`); CodeBrix.WebPlatform/samples/WorkSite/frontend/src/platform.rs
(`prepare_document`)

**When you want this.** The applications of one site look different on
purpose - a light landing page, a light working application, an always-dark
console - and none of them should follow the browser's light or dark setting.

**The shape.** `index.html` puts the base classes on `<html>` and `<body>` so the
page has the right colours before the WebAssembly starts; the layout's first
render puts the same classes there again through web-sys
(`prepare_document`). `scheme-dark` (or `scheme-light`) makes the browser draw
its own controls - scroll bars, the lists of a select - in that scheme. The
dark application uses only dark palette classes and no `dark:` variant
anywhere.

**Code.**

```html
<!-- From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/index.html -->
<html lang="en" class="scheme-dark bg-zinc-950">
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/layout.rs
/// Puts the dark base colours on `<html>` and `<body>` (index.html carries the same classes, so
/// the page is dark before the application starts). `scheme-dark` makes the browser draw its
/// own controls - scroll bars, the lists of a select - dark as well, whatever the visitor's
/// setting.
fn prepare_document() {
    if let Some(document) = web_sys::window().and_then(|w| w.document()) {
        if let Some(html) = document.document_element() {
            html.set_class_name("scheme-dark bg-zinc-950");
        }
        if let Some(body) = document.body() {
            body.set_class_name("min-h-dvh bg-zinc-950 font-sans text-zinc-100 antialiased");
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/layout.rs
#[component]
pub fn AdminShell() -> Element {
    use_hook(prepare_document);
    let route = use_route::<Route>();
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/components/ui.rs
//! The admin application's dark look: class lists for buttons, fields and panels, and the small
//! components every page uses (page title and header, panels, badges, a switch, loading and
//! error states). Only dark palette classes are used and no `dark:` variant anywhere, so the
//! look does not change with the browser's setting. Class lists are complete literals so that
//! Tailwind finds every name.
```

**Watch for.**
- The `web-sys` features `Document`, `Element`, `HtmlElement` and `Window` are
  named in the crate's Cargo.toml for these calls.
- The light applications do the same with `scheme-light bg-white` (home) and
  `scheme-light bg-gray-50` (sales).
- A select in the dark theme gets an opaque background class of its own
  (`SELECT` uses `bg-zinc-800` where text fields use `bg-white/5`), so its
  drop-down list stays readable.

### Keep wide tables inside their card on a narrow screen

**When you want this.** Tables and charts sit in a grid of cards; on a phone a
wide table must scroll inside its card instead of widening the page.

**The shape.** The grid declares `grid-cols-1` (one column of `minmax(0, 1fr)`)
at the narrow size so the column is held to the page's width; each table sits
in a `div` with `overflow-x-auto`. When the table has an absolutely placed
`sr-only` heading, the scrolling box is also `relative`, so that heading
cannot escape it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/overview.rs
            // `grid-cols-1` (one column of minmax(0, 1fr)) holds the cards to the page's width on
            // a narrow screen; without it the column grows to the widest content and the page
            // scrolls sideways. Wide content scrolls inside its own card instead.
            div { class: "grid grid-cols-1 gap-6 lg:grid-cols-3",
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs
                                    // `relative` makes this box the containing block of the
                                    // absolutely placed `sr-only` "Actions" heading: without it
                                    // that heading escapes the scrolling box and widens the page.
                                    div { class: "relative overflow-x-auto",
```

**Watch for.**
- The sample's MAINTAINER-README checklist asks for no horizontal overflow at
  a narrow (360 px) width and at desktop widths in all three applications.

**See also.** "Show stacked cards on phones and a table on wider screens" in
BLUEPRINTS-ListsFiltersAndDashboards.md.

## A shared theme and a design system

### Import one theme file into every frontend's Tailwind input

**When you want this.** Several frontend applications must look like one site:
the same colours, fonts, type sizes and easing. Each frontend has its own
Tailwind input and its own generated stylesheet, but the tokens should be
written once.

**The shape.** The tokens live in one file, `frontends/shared/theme.css`, next
to the shared crate. Each frontend's `tailwind.css` imports Tailwind, then that
file, and adds two `@source` lines: its own Rust and the shared crate's Rust
(the shared folder is outside the frontend folder, so Tailwind would not find
the shared components' class names without it). The file is imported, never
copied. Each frontend's build still writes its own
`assets/generated/tailwind.css`, holding only the classes that frontend and the
shared crate use.

**Code.**

```css
/* Pattern */
/* frontends/park/tailwind.css (the same four lines in every frontend) */
/* The Tailwind INPUT of this frontend. The theme is the ONE master shared by the frontends,
   imported from frontends/shared/theme.css. Class names are read from this frontend's Rust and
   from the shared path crate (outside this folder, hence its @source line). The generated
   stylesheet is assets/generated/tailwind.css, written by the build. */
@import "tailwindcss";
@import "../shared/theme.css";
@source "./src/**/*.rs";
@source "../shared/src/**/*.rs";
```

```css
/* Pattern */
/* frontends/shared/theme.css */
/*
  The one master of the design system's Tailwind tokens, shared by every frontend. Each
  frontend's tailwind.css imports this file directly; it is never copied. Colours, fonts, the
  type scale, tracking and easing are declared here once.
*/
@font-face {
  font-family: "Example Display";
  src: url("/assets/fonts/exampledisplay/ExampleDisplay.ttf") format("truetype");
  font-weight: 400 900;
  font-style: normal;
  font-display: swap;
}

@theme {
  --color-*: initial;
  --color-surface: #e4eef8;
  --color-surface-dark: #0a1830;
  --color-text: #16243a;
  --color-accent: #2f6f8f;
  /* ... */
}
```

The font files named by the `@font-face` rules belong to the application:
it supplies the fonts it wants, keeps each font's licence file beside it, and
serves them from the root application's assets folder (see "Serve the
application's own typeface from a fixed-name asset folder"). The rule that
only fonts shipped in a CodeBrix.* NuGet package are used is the libraries'
rule, not the application's.

**Watch for.**
- The paths are relative to each `tailwind.css`: `../shared/...` works because
  every frontend folder sits beside `shared/`.
- The `@source` glob for the shared crate must reach every file that holds
  class names; a component whose classes Tailwind never sees renders unstyled
  in that frontend only.
- `@theme`, `@utility` and `@import` of a local file are the syntax of the
  Tailwind the Styling add-in packages; the build runs that program, never one
  installed on the machine.

**See also.** "Allow only the theme's colours and fonts"; AGENT-README.txt, THE
PACKAGED TAILWIND and SHARING RUST CODE BETWEEN FRONTENDS (the `@source` line).

### Allow only the theme's colours and fonts

**When you want this.** A design system that must not be bypassed: a stray
`bg-gray-100` or `font-sans` from habit should produce nothing, so only the
tokens can be used and a mistake shows on screen at once.

**The shape.** Inside `@theme`, reset Tailwind's default namespaces with
`--color-*: initial;` and `--font-*: initial;`, then declare your own. The
default family is set through `--default-font-family`, pointing at your text
token.

**Code.**

```css
/* Pattern */
@theme {
  /* Only these colours exist. */
  --color-*: initial;

  /* Ground */
  --color-surface: #e4eef8;
  --color-surface-deep: #ccdcec;
  --color-surface-dark: #0a1830;
  --color-text: #16243a;
  /* Accents */
  --color-accent: #2f6f8f;
  --color-accent-soft: #9cc0d0;
  --color-highlight: #d4a72c;

  /* Only these families exist. */
  --font-*: initial;
  --font-display: "Example Display", serif;
  --font-text: "Example Text", sans-serif;
  --font-mono: "Example Mono", monospace;
  --default-font-family: var(--font-text);
  --default-mono-font-family: var(--font-mono);
}
```

Then components use the token classes only (`bg-surface`, `text-text/65`,
`border-accent/35`, `font-display`), with Tailwind's opacity modifier for the
lighter steps instead of more colours.

**Watch for.**
- Reset only the namespaces you replace; spacing and breakpoints keep their
  defaults unless you reset them too.
- Every colour you keep must be in the theme, including the ones only GPU code
  uses, if a specimen page or a test lists them (see "Keep the palette in Rust
  beside the theme tokens, with linear values for GPU code").

### Declare a fluid type scale as tokens and name the type styles with @utility

**When you want this.** Headings that scale with the viewport, each size with
its own line height and tracking, and short readable class names in the Rust
(`type-display-l` rather than five classes repeated everywhere).

**The shape.** The theme declares `--text-<name>` with `clamp()` sizes and the
Tailwind sub-tokens `--text-<name>--line-height` and
`--text-<name>--letter-spacing`, plus layout tokens (`--container-*`,
`--spacing-*`) and tracking tokens. `@utility` composes each type style from
those tokens: family, weight, size, line height, tracking, and case for labels.

**Code.**

```css
/* Pattern */
@theme {
  /* The type scale (fluid). Each size carries its line height and tracking. */
  --text-display-l: clamp(2.25rem, 7vw, 6rem);
  --text-display-l--line-height: 1.05;
  --text-display-l--letter-spacing: -0.025em;
  --text-display-s: clamp(1.25rem, 3vw, 1.875rem);
  --text-display-s--line-height: 1.25;
  --text-display-s--letter-spacing: -0.005em;
  --text-body: 1rem;
  --text-body--line-height: 1.7;
  --text-label: 0.75rem;
  --text-label--line-height: 1.3;
  --text-label--letter-spacing: 0.2em;

  /* The page frame: content width, side margins, vertical rhythm. */
  --container-page: 80rem;
  --container-measure: 40rem;
  --spacing-gutter: clamp(1rem, 4vw, 4rem);
  --spacing-section: clamp(4rem, 10vw, 10rem);

  /* Tracking */
  --tracking-wordmark: 0.5em;
}

@utility type-display-l {
  font-family: var(--font-display);
  font-weight: 600;
  font-size: var(--text-display-l);
  line-height: var(--text-display-l--line-height);
  letter-spacing: var(--text-display-l--letter-spacing);
}
@utility type-label {
  font-family: var(--font-text);
  font-weight: 600;
  font-size: var(--text-label);
  line-height: var(--text-label--line-height);
  letter-spacing: var(--text-label--letter-spacing);
  text-transform: uppercase;
}
/* Timecodes and coordinates. */
@utility type-mono {
  font-family: var(--font-mono);
  font-variant-numeric: tabular-nums;
}
/* The wordmark: wide tracking with the same padding on the left so it stays optically centred. */
@utility type-wordmark {
  font-family: var(--font-display);
  text-transform: uppercase;
  letter-spacing: var(--tracking-wordmark);
  padding-inline-start: var(--tracking-wordmark);
}
/* The text link's underline. */
@utility underline-thin {
  text-decoration-line: underline;
  text-decoration-thickness: 1px;
  text-underline-offset: 0.3em;
}
/* A soft radial glow, as light behind a title on the dark ground. */
@utility glow-accent {
  background-image: radial-gradient(circle, color-mix(in oklab, var(--color-accent) 30%, transparent), transparent 70%);
}
```

```rust
// Pattern
rsx! {
    section { class: "mx-auto max-w-page px-gutter pb-section",
        p { class: "type-label text-accent", "Chapter one" }
        h2 { class: "type-display-l mt-8 max-w-measure", "A heading" }
    }
}
```

**Watch for.**
- `max-w-page`, `px-gutter`, `pb-section` and `max-w-measure` come from the
  `--container-*` and `--spacing-*` tokens; the token name is the class part.
- A `@utility` that reads a token keeps one source of truth: change the token
  and every type style follows.
- A glow made with `color-mix()` over a token follows a colour change too, and
  is a class, so the Content-Security-Policy's refusal of inline styles does not
  matter.

### Keep motion in the theme: one easing, named animations, reduced motion respected

**When you want this.** Every transition and animation in every application
should move the same way, and a visitor who asks for reduced motion should see
the end state with no movement.

**The shape.** The theme declares one easing token (`--ease-<name>`, used as
`ease-<name>`), animation tokens (`--animate-<name>`, used as
`animate-<name>`) and their `@keyframes` inside `@theme`. A utility sets up a
path that draws itself with `pathLength="1"` and a dash offset. Components
pair every movement class with a `motion-reduce:` class that removes it.

**Code.**

```css
/* Pattern */
@theme {
  /* Motion: one easing for everything. */
  --ease-soft: cubic-bezier(0.3, 0.9, 0.3, 1);
  --animate-stroke-draw: stroke-draw 2.4s var(--ease-soft) infinite;
  --animate-swell: swell 2.4s ease-in-out infinite;
  --animate-fade-up: fade-up 0.8s var(--ease-soft) both;

  @keyframes stroke-draw {
    0% { stroke-dashoffset: 1; }
    50% { stroke-dashoffset: 0; }
    100% { stroke-dashoffset: -1; }
  }
  @keyframes swell {
    0%, 100% { opacity: 0.6; transform: scale(0.95); }
    50% { opacity: 1; transform: scale(1); }
  }
  @keyframes fade-up {
    from { opacity: 0; transform: translateY(0.5rem); }
    to { opacity: 1; transform: translateY(0); }
  }
}

/* A path drawn with pathLength="1" that draws itself on and off. */
@utility stroke-drawable {
  stroke-dasharray: 1;
  stroke-dashoffset: 1;
}
```

```rust
// Pattern
rsx! {
    a { class: "type-label transition-colors duration-500 ease-soft hover:text-accent motion-reduce:transition-none", href: "/", "Home" }
    path {
        d: "{d}",
        "pathLength": "1",
        class: "stroke-drawable animate-stroke-draw motion-reduce:animate-none motion-reduce:[stroke-dashoffset:0]",
    }
}
```

**Watch for.**
- `motion-reduce:animate-none` alone leaves a drawn path at its starting dash
  offset (invisible); add `motion-reduce:[stroke-dashoffset:0]` so it stands
  fully drawn.
- Keyframes written inside `@theme` are emitted only when an `animate-*`
  class that uses them appears in the sources.

**See also.** "Leave motion out for visitors who ask for reduced motion" and
"Draw a loading mark that animates in CSS and stands still under reduced
motion" in BLUEPRINTS-ComponentsAndForms.md.

### Set page-wide defaults once in the theme's base layer

**When you want this.** The page background, text colour and face, the keyboard
focus ring and the selection colour should be the design system's in every
application without any component setting them.

**The shape.** An `@layer base` block in the shared theme styles `html`,
`::selection`, `:focus-visible` and inline code elements from the tokens.

**Code.**

```css
/* Pattern */
@layer base {
  html {
    background-color: var(--color-surface);
    color: var(--color-text);
    font-family: var(--font-text);
    font-weight: 400;
    /* Never a faux italic or a faux bold: use only weights and styles the font files carry. */
    font-synthesis: none;
    -webkit-font-smoothing: antialiased;
  }
  ::selection {
    background-color: var(--color-highlight);
    color: var(--color-text);
  }
  /* The keyboard's focus: a clear ring a little away from the control. */
  :focus-visible {
    outline: 2px solid var(--color-accent);
    outline-offset: 0.25rem;
  }
  /* Code and keys in running text use the mono face. */
  code, kbd {
    font-family: var(--font-mono);
  }
}
```

**Watch for.**
- An application with a dark ground still sets its own classes on `<html>`
  and `<body>` (see "Give each application its own fixed theme, light or
  always dark"); the base layer is the default under them.
- `font-synthesis: none` matters when the text face has no italic file:
  without it the browser slants the roman.

### Keep the palette in Rust beside the theme tokens, with linear values for GPU code

**When you want this.** The pages use the palette through Tailwind classes, and
the WebGPU code (clear colours, shaders, generated drawings) needs the same
colours as numbers. WebGPU takes linear colour; the theme holds sRGB hex.

**The shape.** A `palette` module in the shared crate declares each colour once
as a constant: its token name (the class part), its group, its hex, its 8-bit
sRGB channels and its linear channels (the sRGB transfer function undone).
Helpers return the linear colour in the forms GPU code takes. A static list
holds every colour in order, and a group filter feeds a specimen page. GPU code
in any frontend uses the constants by name.

**Code.**

```rust
// Pattern
// shared/src/palette.rs
/// The group a colour belongs to.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Group {
    /// Backgrounds and body text.
    Base,
    /// Accents.
    Accents,
    /// Materials of the 3D scenes; never text.
    Materials,
}

impl Group {
    /// The group's name as shown on the specimen page.
    pub const fn title(self) -> &'static str {
        match self {
            Group::Base => "Base",
            Group::Accents => "Accents",
            Group::Materials => "Materials",
        }
    }
}

/// One named colour.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Colour {
    /// The token name (the Tailwind class part: `bg-<name>`, `text-<name>`).
    pub name: &'static str,
    pub group: Group,
    /// "#RRGGBB".
    pub hex: &'static str,
    /// The sRGB channels, 0-255.
    pub srgb: [u8; 3],
    /// The linear channels, 0-1.
    pub linear: [f32; 3],
}

impl Colour {
    /// The linear colour with an alpha, as WebGPU takes it (premultiply it yourself for a
    /// translucent layer).
    pub const fn linear_rgba(&self, alpha: f32) -> [f32; 4] {
        [self.linear[0], self.linear[1], self.linear[2], alpha]
    }

    /// The linear colour as f64 channels with an alpha (wgpu::Color's fields).
    pub fn linear_f64(&self, alpha: f64) -> [f64; 4] {
        [self.linear[0] as f64, self.linear[1] as f64, self.linear[2] as f64, alpha]
    }
}

pub const SURFACE: Colour = Colour { name: "surface", group: Group::Base, hex: "#E4EEF8", srgb: [228, 238, 248], linear: [0.775822, 0.854993, 0.938686] };
pub const SURFACE_DARK: Colour = Colour { name: "surface-dark", group: Group::Base, hex: "#0A1830", srgb: [10, 24, 48], linear: [0.003035, 0.009134, 0.029557] };
// ... one line per token

/// Every colour, in the theme's order.
pub static ALL: [Colour; 2] = [SURFACE, SURFACE_DARK /* , ... */];

/// Every colour of one group, in order.
pub fn group(group: Group) -> impl Iterator<Item = &'static Colour> {
    ALL.iter().filter(move |c| c.group == group)
}
```

```rust
// Pattern
// studio/src/player.rs: the canvas cleared to the page's dark ground, so the two meet
// without a seam
use crate::shared::palette;

let [r, g, b, a] = palette::SURFACE_DARK.linear_f64(1.0);
rsx! {
    WebGpuCanvas {
        context: context.clone(),
        layers: layers.clone(),
        clear_color: wgpu::Color { r, g, b, a },
        class: "block aspect-video w-full",
    }
}
```

**Watch for.**
- The canvas host clears with linear, premultiplied colour and its sRGB view
  encodes it, so passing the hex's sRGB values as if linear gives a colour
  visibly lighter than the page around it.
- Write the linear values into the constants (computed once, checked by a
  test) rather than converting at run time: the constants stay `const` and the
  test catches a hex edited without its channels.
- A colour that exists only for GPU materials still gets a theme token if the
  test compares the two lists exactly; a "never text" group says so.

**See also.** "Test that the theme tokens and the Rust palette agree" in
BLUEPRINTS-Testing-DocumentsCachesAndContent.md.

### Show the design system on a specimen page

**When you want this.** Before and while the pages are built, someone has to
look at the palette, the type scale, the faces and the components together, on
both grounds, in the real browser with the real stylesheet.

**The shape.** One route in the root application, linked from nowhere, renders
the specimen. Its sections: the palette as swatches grouped by the palette
module's groups (name and hex under each), the type scale as rows of style name
and specification beside a sample, the faces, every shared component on the
light ground, and a dark section showing the bar, links and marks with
`Tone::Dark`. Swatch classes come from an exhaustive `match` on the token name
that returns literal classes, so Tailwind generates them. The layout leaves
out page-wide effects on this route, so the specimen shows the parts alone.

**Code.**

```rust
// Pattern
// site/src/specimen.rs
use crate::shared::components::{Eyebrow, NavBar, NavLink, TextLink, Tone, Wordmark};
use crate::shared::palette::{self, Colour, Group};

/// Each colour's swatch class, as a literal string so Tailwind sees it in the source.
fn swatch_class(colour: &Colour) -> &'static str {
    match colour.name {
        "surface" => "bg-surface ring-1 ring-inset ring-text/12",
        "surface-dark" => "bg-surface-dark",
        "text" => "bg-text",
        "accent" => "bg-accent",
        "accent-soft" => "bg-accent-soft",
        "highlight" => "bg-highlight",
        _ => "bg-surface-deep",
    }
}

#[component]
fn Swatch(colour: Colour) -> Element {
    rsx! {
        div { class: "flex flex-col",
            div { class: "aspect-square w-full rounded-sm {swatch_class(&colour)}" }
            p { class: "type-label mt-3", "{colour.name}" }
            p { class: "type-mono mt-1 text-text/60", "{colour.hex}" }
        }
    }
}

#[component]
fn SwatchGroup(group: Group, #[props(into)] role: String) -> Element {
    rsx! {
        div { class: "grid gap-y-6 lg:grid-cols-4 lg:gap-x-10",
            div { class: "lg:col-span-1",
                h3 { class: "type-display-s", "{group.title()}" }
                p { class: "type-small mt-2 text-text/70", "{role}" }
            }
            div { class: "grid grid-cols-2 gap-6 sm:grid-cols-4 lg:col-span-3",
                for colour in palette::group(group) {
                    Swatch { key: "{colour.name}", colour: *colour }
                }
            }
        }
    }
}

/// A type-scale row: the style's name and values beside a sample.
#[component]
fn ScaleRow(#[props(into)] name: String, #[props(into)] spec: String, children: Element) -> Element {
    rsx! {
        div { class: "grid gap-y-4 border-t border-text/15 py-8 lg:grid-cols-4 lg:gap-x-10",
            div { class: "lg:col-span-1",
                p { class: "type-label", "{name}" }
                p { class: "type-mono mt-1 text-text/60", "{spec}" }
            }
            div { class: "min-w-0 lg:col-span-3", {children} }
        }
    }
}

#[component]
pub fn Specimen() -> Element {
    rsx! {
        section { id: "palette", class: "mx-auto max-w-page px-gutter pb-section",
            Eyebrow { text: "Colours" }
            SwatchGroup { group: Group::Base, role: "Backgrounds and text." }
            SwatchGroup { group: Group::Accents, role: "Links, rules and highlights." }
        }
        section { id: "type", class: "mx-auto max-w-page px-gutter pb-section",
            ScaleRow { name: "Large display", spec: "display face 600, fluid, line height 1.05",
                p { class: "type-display-l", "A page title" }
            }
            ScaleRow { name: "Label", spec: "text face 600, caps, tracked",
                p { class: "type-label", "A label" }
            }
        }
        section { id: "components", class: "mx-auto max-w-page px-gutter pb-section",
            Wordmark { class: "text-6xl" }
            TextLink { href: "/about", text: "A text link", internal: true }
        }
        section { id: "dark", class: "bg-surface-dark text-surface",
            NavBar { home: NavLink::internal("Home", "/"), links: vec![NavLink::internal("About", "/about")], tone: Tone::Dark }
            TextLink { href: "/park", text: "Into the park", tone: Tone::Dark }
        }
    }
}
```

```rust
// Pattern
// site/src/routes.rs (excerpt): the route exists but no navigation links it
#[route("/specimen")]
Specimen {},
```

```rust
// Pattern
// site/src/layout.rs: page-wide effects play on every page but the specimen
let route: Route = use_route();
let decorated = !matches!(route, Route::Specimen {});
```

**Watch for.**
- The swatches are driven by the palette module, so a colour added to the
  palette appears on the specimen; the `match` must also gain its literal
  class, or the swatch falls back to the default class (the palette test does
  not check the specimen).
- A specimen that shows the navigation bar twice puts two overlays with the
  same id on the page; see "Build one navigation bar every application can
  use, with every word a prop" in BLUEPRINTS-ComponentsAndForms.md.
- "Linked from nowhere" is not private: the route is served like any other.

### Run a design system from one theme, one component crate and one specimen page

**When you want this.** Several applications, one look, and a design that
stays consistent as pages are added by different hands.

**The shape.** The method, in five parts:

1. TOKENS DECLARED ONCE. Colours, font families, the type scale, layout
   widths, tracking, easing and animations live in the shared
   `theme.css` under `@theme`; Tailwind's own colours and fonts are switched
   off, so nothing else can be used. Each frontend imports the file.
2. THE SAME COLOURS FOR GPU CODE. A Rust palette module carries the theme's
   colours with linear values; a test keeps it equal to the theme.
3. COMPONENTS THAT CONSUME TOKENS ONLY. The shared crate's components (bar,
   footer, links, marks, loading indicators) are written with the theme's
   classes and `@utility` type styles only, take a tone for their ground, and
   take every word as a prop.
4. RULES THE STYLESHEET CANNOT ENFORCE, WRITTEN DOWN. A short design document
   names the shapes allowed (for example one corner radius for every card and
   none elsewhere), the use of each colour group, motion durations and the
   reduced-motion rule, and the imagery policy (for example SVG drawn from
   shared geometry; no inline `style`, because of the
   Content-Security-Policy). It says the theme file is the source of truth for
   every number, and the document is corrected to match the theme.
   Fonts are the application's own choice: it supplies its fonts and keeps
   each font's licence file beside it. (Using only fonts shipped in a
   CodeBrix.* NuGet package is the libraries' rule, not the application's.)
5. A SPECIMEN PAGE that renders the tokens and every component on both
   grounds, used to choose and to review.

**Code.**

```css
/* Pattern */
/*
  THE THEME: the one master of the design system's Tailwind tokens, shared by every frontend.
  Each frontend's tailwind.css imports this file directly; it is never copied. The Rust palette
  module carries the same colours for WebGPU, and a test checks that the two agree.

  Tailwind's default colours and fonts are switched OFF (--color-*: initial; --font-*: initial):
  a class such as bg-gray-100 or font-sans produces nothing, so only the theme can be used.
*/
```

```rust
// Pattern
//! The small components every frontend uses, in the design system's terms. They are styled
//! with the theme's Tailwind classes only. Inline SVG uses presentation attributes (fill,
//! stroke, ...) and classes, never a `style` attribute (the Content-Security-Policy refuses
//! inline styles).
```

**Watch for.**
- A design document that repeats numbers drifts; let it state rules and roles,
  and point at the theme for values.
- Banned Tailwind classes (a radius size, a shadow) are not caught by the
  build; a review on the specimen page, or a text search in a test, is what
  catches them.

**See also.** "Import one theme file into every frontend's Tailwind input";
"Keep the palette in Rust beside the theme tokens, with linear values for GPU
code"; "Show the design system on a specimen page"; "Give shared components a
tone instead of letting them guess the application" in
BLUEPRINTS-ComponentsAndForms.md.
