# CodeBrix.WebPlatform Blueprints: Code splitting and lazy loading

These recipes cover cutting one frontend application into a main WebAssembly
file and pieces the browser downloads the first time they are needed. They
begin with the decisions: which applications of a site are split and how the
build program says so, what must stay in the main file because every page
needs it at once, whether a set of similar pages is a route per item or one
route with a loader per item, and a table of what each sample of the family
splits or keeps in one file. Then the doing, from the ApplicationSplitter
sample's sales application: the two switches that turn splitting on (and the
one an unsplit application must leave off), every route made a piece by the
router, a rarely visited page given a route of its own, and the three ways of
splitting by hand inside a page - a `LazyLoader` for a panel, `#[wasm_split]`
for a heavy calculation and `#[component(lazy)]` for a card - gathered in one
module that says which form each part uses.

The middle of the file is about where code ends up: data and code that several
pieces use go once into shared chunks, the two options that tune those chunks,
and why a large add-in's code belongs behind one split point. The recipes that
follow carry that rule to engines: a GPU player behind one lazily loaded
loader module that no page looks through, one lazily loaded piece per large
content item, a catalogue of still pictures so the first page downloads no GPU
code, every WebGPU crate kept in one piece whether one page or several use it,
and a renderer every page draws with as one named piece the layout starts at
once. The file ends with working on a split application unsplit, a build
switch that compares split and unsplit sizes, and a checklist of what breaks
when an application is split.

Reach for this file when one application's first download is too large, when
some of its pages carry an engine the others never use, or when you are
deciding where its split points go. What a visitor sees while a piece
downloads, and how to fetch pieces ahead of need, is in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md. Blocks introduced by
`// Pattern` show a technique no application in this repository demonstrates;
they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Decide per application whether it is split, and say so in the build program](#decide-per-application-whether-it-is-split-and-say-so-in-the-build-program)
- [Keep what every page needs in the main file](#keep-what-every-page-needs-in-the-main-file)
- [Choose between a route per item and one route with a loader per item](#choose-between-a-route-per-item-and-one-route-with-a-loader-per-item)
- [Compare what each sample puts behind split points](#compare-what-each-sample-puts-behind-split-points)
- [Switch bundle splitting on for one frontend application](#switch-bundle-splitting-on-for-one-frontend-application)
- [Leave the wasm-split feature off in an application that is not split](#leave-the-wasm-split-feature-off-in-an-application-that-is-not-split)
- [Make every route a lazily loaded piece and keep the lint quiet](#make-every-route-a-lazily-loaded-piece-and-keep-the-lint-quiet)
- [Give a rarely visited page a route of its own](#give-a-rarely-visited-page-a-route-of-its-own)
- [Load a panel's code on demand with a LazyLoader](#load-a-panels-code-on-demand-with-a-lazyloader)
- [Split a heavy calculation into its own piece with #[wasm_split]](#split-a-heavy-calculation-into-its-own-piece-with-wasm_split)
- [Make a component a piece of its own with #[component(lazy)]](#make-a-component-a-piece-of-its-own-with-componentlazy)
- [Group the hand-split code in a module that says how each part is split](#group-the-hand-split-code-in-a-module-that-says-how-each-part-is-split)
- [Know where data that several pieces use ends up](#know-where-data-that-several-pieces-use-ends-up)
- [Tune the shared chunks when a first visit downloads too much](#tune-the-shared-chunks-when-a-first-visit-downloads-too-much)
- [Keep a large add-in's code out of the pages that do not use it](#keep-a-large-add-ins-code-out-of-the-pages-that-do-not-use-it)
- [Put the whole GPU player behind one lazy loader](#put-the-whole-gpu-player-behind-one-lazy-loader)
- [Give every item a lazily loaded piece of its own and fetch it beside the player](#give-every-item-a-lazily-loaded-piece-of-its-own-and-fetch-it-beside-the-player)
- [Show the catalogue as still pictures so the first page downloads no GPU code](#show-the-catalogue-as-still-pictures-so-the-first-page-downloads-no-gpu-code)
- [Keep every WebGPU crate in one lazily loaded piece](#keep-every-webgpu-crate-in-one-lazily-loaded-piece)
- [Put every WebGPU crate behind one lazy piece that all scene pages share](#put-every-webgpu-crate-behind-one-lazy-piece-that-all-scene-pages-share)
- [Put the section renderer every page uses behind one lazy loader the layout preloads](#put-the-section-renderer-every-page-uses-behind-one-lazy-loader-the-layout-preloads)
- [Work on a split application unsplit, then build it split to see the pieces](#work-on-a-split-application-unsplit-then-build-it-split-to-see-the-pieces)
- [Switch bundle splitting off from the build program's command line to compare sizes](#switch-bundle-splitting-off-from-the-build-programs-command-line-to-compare-sizes)
- [Watch for what breaks when an application is split](#watch-for-what-breaks-when-an-application-is-split)

## Related blueprints

- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - loading states, progress, failure messages and preloading for the pieces this file creates
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - the other way to a smaller download: separate applications behind one backend
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - the size report of a split build, stable file names, caching and download budgets
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - checking a split build in the page and in the browser's network log
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - the GPU code these recipes keep behind one lazily loaded piece
- [BLUEPRINTS-AnimationPlayersAndFilms.md](BLUEPRINTS-AnimationPlayersAndFilms.md) - the player and films behind the engine loader and the per-item pieces
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - splitting topics no sample shows yet, such as an add-in engine behind a split point in a sample

---

## Deciding what to split

### Decide per application whether it is split, and say so in the build program

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs (sales on, admin off); every single-application build program (option left unset: off)

**When you want this.** A site of several frontend applications, or one
application, where you have to choose which of them is cut into pieces.
Splitting pays where pages are many or heavy and a visitor opens few of them;
an application whose every page needs the same large code gains little and
gets the cost of the extra requests and a build that always runs wasm-opt.

**The shape.** `WasmSplit` lives on `FrontendApplicationOptions` (one per
application) and on `PlatformFrontendOptions` (the one-application form).
Writing `WasmSplit = false` beside the application that is not split makes
the decision visible to the next reader; leaving it unset also means off.
The value is resolved like this:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
        public bool? WasmSplit { get; set; }              // null: the first
            // application's setting; the first's null: the options' WasmSplit,
            // else off
```

GraphicsDemo states the decision for both of its applications, and says it
in the method's comment:

```csharp
// From CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/build/GraphicsDemo.BuildFrontend/Program.cs
    /// <summary>
    /// The sample's frontend applications. Both have a name, so nothing of the platform's is at
    /// the site root: "/" answers the backend's own wwwroot/index.html, which links to them.
    /// "graphics" is served below /graphics and "animation" below /animation; neither is built
    /// with bundle splitting.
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
            // `serve` builds with the frontends' devtools feature (dioxus/devtools: hot reload);
            // build and run never enable it.
            ServeFeatures = { DevToolsFeature },
            Output = output,
        };
        options.Applications.Add(new FrontendApplicationOptions { Name = "graphics", FrontendDirectory = Path.Combine(root, "frontends", "graphics"), WasmSplit = false });
        options.Applications.Add(new FrontendApplicationOptions { Name = "animation", FrontendDirectory = Path.Combine(root, "frontends", "animation"), WasmSplit = false });
        return options;
    }
```

A build program with ONE application (every add-in sample's) uses the
option on `PlatformFrontendOptions` itself:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
    // (one application: options.WasmSplit = true)
```

**Watch for.**
- The build program is only half of it: the application's Cargo.toml must
  turn on dioxus's `wasm-split` feature too (see "Switch bundle splitting on
  for one frontend application" and "Leave the wasm-split feature off in an
  application that is not split").
- A null `WasmSplit` on a later application takes the FIRST application's
  setting, not "off": in a list where the first application is split, write
  `WasmSplit = false` on every application that must stay one file.
- The AGENT-README's PERFORMANCE TIPS advise splitting the application whose
  pages are many or heavy: the first page then downloads the main file, the
  shared chunks its piece uses and its own piece only.

**See also.** AGENT-README.txt, FRONTENDBUILDER API REFERENCE: BUILDING A
FRONTEND (`PlatformFrontendOptions.WasmSplit`, `FrontendApplicationOptions`)
and CODE SPLITTING (SWITCHING IT ON).

### Keep what every page needs in the main file

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/live.rs (the page piece uses the same hub client)

**When you want this.** You are deciding what goes behind split points and
what must not: the frame around the pages, anything live on every page, the
platform's set-up, and anything that has to run before the first piece
arrives.

**The shape.** The router never splits a layout, and `App` is not a route:
both are in the main file, with everything they use. The sales application
puts there exactly what every page needs at once - the set-up call, the
self-check that must run before any piece arrives, the header with its
search and its live clock, and the `SuspenseBoundary` that shows the
loading panel:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/main.rs
#[component]
fn App() -> Element {
    // The platform's REST and SignalR clients, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    // The formatting self-check, run once before any piece of the application is downloaded.
    use_hook(|| selfcheck::at_start().len());
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        Router::<Route> {}
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
//! The frame every sales page sits in: a white header with the brand, a search for orders, the
//! live server-time pill, a way back to the sample's landing page and the tab navigation; the page area below it; a
//! footer. The layout is part of the main WebAssembly file (the router never splits a layout),
//! so it stays on screen while a page's piece is downloaded: its `SuspenseBoundary` shows a
//! loading panel in the page area meanwhile.
```

Each component the layout uses says in its module comment that it is part of
the main file:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/search.rs
//! The order search in the header: type a customer's name and press Enter to open the orders
//! page filtered by it (the text travels in the address, `/sales/orders?query=...`).
//!
//! It is part of the layout, so of the main WebAssembly file, and is on every page.
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/clock.rs
//! The server-time pill in the header. It holds a share of the public clock hub's SignalR
//! connection (the generated `ClockHub`) for as long as the layout is on screen, so it is live on
//! every page, and shows the connection's state next to the time. It proves that the platform's
//! SignalR client works from an application served below a name (/sales).
```

The Live page is a piece of its own, but the generated hub client it uses is
already in the main file, because the header's clock pill uses it:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/live.rs
#[component]
pub fn Live() -> Element {
    let hub = ClockHub::use_hub();
    let state = hub.use_state();
    let tick = ClockHub::use_tick();
```

**Watch for.**
- Everything the layout reaches is downloaded by EVERY visit: keep the layout
  light, and do not let it reach page-only code (a component the layout
  renders conditionally is still the layout's code).
- `generated::configure_platform` must run before any REST or hub call; it is
  in `App`, which is in the main file, so it has run before any page's piece
  can make a call.
- Checks of the split build itself (the formatting probes) must run in the
  main file (see "Prove in the page that splitting left the main file's text
  formatting whole" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).
- Telling the next reader which module is in the main file, as these module
  comments do, keeps someone from moving a heavy import into the layout.

### Choose between a route per item and one route with a loader per item

**When you want this.** An application shows a set of similar items, each on
its own page. With splitting on, every route is a piece, so how you write the
routes decides what each page downloads.

**The shape.** Two shapes, each right in its place:

- ONE ROUTE PER ITEM (`/ride/first`, `/ride/second`, ...): each item's page is
  its own piece. Right when the set is fixed and each page carries code of its
  own. Write each route's component as a one-line call of a shared page
  template with the item's id, so the template and the engine behind it stay
  shared.
- ONE PARAMETRISED ROUTE (`/film/:id`) plus a hand-made loader per item: the
  page code is one piece for every item, and each item's own code is a lazily
  loaded piece chosen by id at run time. Right when the pages are the same code
  and only the item's content code differs.

A parametrised route WITHOUT per-item loaders is one piece holding every
item's code.

**Code.**

```rust
// Pattern
// One route per item.
#![allow(non_snake_case)]

#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(ParkLayout)]
        #[route("/")]
        Map {},
        #[route("/ride/first-ride")]
        FirstRide {},
        #[route("/ride/second-ride")]
        SecondRide {},
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
}

// pages/first_ride.rs (its own piece): the template with the item's id.
#[component]
pub fn FirstRide() -> Element {
    rsx! { RidePage { id: "first-ride" } }
}
```

```rust
// Pattern
// One parametrised route; the item's code comes through its own loader.
#![allow(non_snake_case)]

#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(StudioLayout)]
        #[route("/")]
        Index {},
        #[route("/film/:id")]
        FilmPage { id: FilmSlug },
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
}
```

**Watch for.**
- When every item page is the same template and the item's differences are
  data from the backend, a route per item buys nothing: the pieces are a few
  lines each and the engine is shared anyway. Keep fixed routes then only for
  their readable addresses.
- A route parameter type of your own with a fallible `FromStr` (lower-case
  letters, digits, hyphens) keeps the router's generated code free of
  unreachable branches.
- Each extra route is one more request for its first visit, a small one.

**See also.** "Make every route a lazily loaded piece and keep the lint
quiet"; "Give every item a lazily loaded piece of its own and fetch it beside
the player"; "Give a rarely visited page a route of its own".

### Compare what each sample puts behind split points

**When you want this.** You are choosing a model for your own application
and want to see, across the family's samples, which application is split,
what it would put behind a split point, and what each keeps in its one file.

**The shape.** Facts are from each sample's build program, frontend
Cargo.toml, Dioxus.toml, routes.rs and `App`. "Router" means the frontend
names dioxus's `router` feature (a split needs it for per-route pieces).
Every frontend uses the same `[profile.release]` (`opt-level = "z"`, `lto`,
one codegen unit, `panic = "abort"`, no `strip`), no Dioxus.toml sets
`[web.wasm_opt]`, and every build program leaves `Shrink`, `CompressOutput`,
`KeepFunctionNames` and the shared-chunk options at their defaults.

| Sample (application) | Split | `wasm-split` feature | Router, layouts | Add-in crates registered | What is behind split points / what the one file holds |
|---|---|---|---|---|---|
| ApplicationSplitter `sales` | YES (`WasmSplit = true`) | yes | yes, one layout (`SalesShell`) with a `SuspenseBoundary` | none | Every route a piece; by hand: the order details panel (`lazy_loader!`, piece `order_details`), the revenue forecast (`#[wasm_split(forecast)]`), the account insights (`#[component(lazy)]`, piece `lazy`). Main file: `App` (set-up call, formatting self-check), the layout (header search, live clock pill, navigation, footer self-check result) |
| ApplicationSplitter `home`, `admin` | no (home unset, admin `WasmSplit = false`) | no ("must not") | yes, one layout each | none | One file each: a landing page, and the admin pages |
| GraphicsDemo `graphics`, `animation` | no (`WasmSplit = false`, said in the comment) | no | no router feature | WebGpu Graphics and Animation (`GraphicsCrates`, `AnimationCrates`) | One file each: the GPU scenes, the animation demos |
| AudioDemo | no (unset) | no | yes, one layout | Audio (`AudioCrates`) | One file; the audio engine is made in `App` for every page |
| SoundAndPicture | no (unset) | no | yes, one layout | Graphics and Audio | One file; one audio engine made in `App`, except when the start page is the graphics-only page |
| GameEngineDemo | no (unset) | no | yes, one layout | GameEngine (which registers WebGpu, Graphics and Audio first) | One file; one audio engine for the page in `App` (`Demo::new`), a game host per page |
| BrixInvaders | no (unset) | no | no router feature | GameEngine (Graphics, WebGpu, Audio, then the engine's own) | One file: one game, its rules and game crates; artwork and sounds fetched from the backend |
| GoddessTempleDiscovery | no (unset) | no | no router feature | CardsAndDice (which registers the GameEngine bundle - with WebGpu, Graphics and Audio - and Animation) | One file, including the rules crate's compiled-in content tables; artwork fetched from the backend |
| CardsAndDiceDemo | no (unset) | no | no router feature | CardsAndDice (as GoddessTempleDiscovery) | One file with one compiled-in font; every table's artwork fetched when the table is first chosen |
| PlotterDemo | no (unset) | no | yes, one layout; gallery pages share ONE route (`/gallery/<slug>`) from a registry | Plotter (which registers WebGpu and Animation first) | One file; fonts fetched from the backend once in `App` |
| WorkSite | no (unset) | no | yes, two layouts (`PublicLayout`, `AppShell`) | none | One file: public pages and the signed-in application |
| ControlGallery | no (unset) | no | yes, one layout | WebGpu Graphics (`GraphicsCrates`) | One file: every control page |

The PlotterDemo routes module, for the one-route gallery:

```rust
// From CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/frontend/src/routes.rs
//! The pages, inside the one layout (`SiteLayout`). Gallery pages share ONE route (`/gallery/<slug>`) and come from
//! the registry in pages/mod.rs, so adding one needs no line here.
```

**Watch for.**
- Only one application of the family's samples is split, and it uses no
  add-in: a split application with an add-in engine behind a split point is
  described only by the AGENT-README (see "Keep a large add-in's code out of
  the pages that do not use it").
- Every build program sets `ServeFeatures` to the frontends' `devtools`
  feature, so `serve` hot-reloads every sample; that is independent of
  splitting (`serve` never splits).
- A sample without the router feature (the games, GraphicsDemo) has no route
  pieces to gain; only the hand forms would apply.
- Several samples make their engine in `App`; splitting them would keep the
  engine in the main file unless that changed.

## Switching splitting on

### Switch bundle splitting on for one frontend application

**When you want this.** One application has many pages and a visitor usually
opens a few of them. With bundle splitting (lazy loading) the browser
downloads a main WebAssembly file and then each page's code only when the page
is first opened. It is decided per application; the others of the site stay
one file.

**The shape.** Two switches, both needed: the frontend's Cargo.toml turns on
the `wasm-split` feature of dioxus, and the build program sets
`WasmSplit = true` on that application's `FrontendApplicationOptions`. The
build then runs dx with `--wasm-split`. An application that is not split must
NOT turn the feature on.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/Cargo.toml
[dependencies]
# The platform's shared crate (the one set-up call, REST transport, SignalR client), written
# into `platform/` by the build program; the generated client code (src/generated) uses it.
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset", "wasm-split"] }
serde = { version = "1", features = ["derive"] }
serde_json = "1"
web-sys = { version = "0.3", features = ["Document", "Element", "HtmlElement", "Location", "Performance", "Window"] }
```

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        options.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = Path.Combine(root, "frontends", "sales"), WasmSplit = true });
        options.Applications.Add(new FrontendApplicationOptions { Name = "admin", FrontendDirectory = Path.Combine(root, "frontends", "admin"), WasmSplit = false });
```

**Watch for.**
- dx itself calls `--wasm-split` experimental.
- A split build ALWAYS runs wasm-opt, Debug included; `Shrink` is ignored for
  it.
- The Content-Security-Policy is unchanged: the pieces are WebAssembly from
  the same site, compiled under the `'wasm-unsafe-eval'` the site needs anyway.
- Code and data that several pieces use go once into shared chunk files
  (`chunk_<n>_split...wasm`), grouped by which pieces use them; how many there
  are is governed by `SharedChunkThreshold` and `SharedChunkLimit` on the
  options or the application (the sample uses the defaults).
- In a build without splitting (serve, or `WasmSplit` off) every split point is
  ordinary code that is already loaded, so the same frontend works split and
  unsplit.

**See also.** AGENT-README.txt, CODE SPLITTING (SWITCHING IT ON, THE SHARED
CHUNKS); "Decide per application whether it is split, and say so in the build
program"; "Leave the wasm-split feature off in an application that is not
split".

### Leave the wasm-split feature off in an application that is not split

**When you want this.** Several frontend crates sit side by side and only one
of them is split. Each crate's Cargo.toml must agree with what its build
program says about it.

**The shape.** The split application lists `"wasm-split"` among dioxus's
features; every other application leaves it out. The sample's maintainer
file states it as a rule:

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  - PLATFORM CRATES ONLY (CrateMode.PlatformCratesOnly, offline), and no
    crate beyond those each Cargo.toml names. Only sales switches on the
    wasm-split feature of dioxus; home and admin must not.
```

The admin application's dioxus line, next to the sales line in "Switch bundle
splitting on for one frontend application":

```toml
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/Cargo.toml
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset"] }
```

and its routes module says what that means for its pages:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/routes.rs
//! Every page of the admin application, all inside the one layout (`AdminShell`). The
//! application is built without bundle splitting, so all of them are in its one WebAssembly file.
```

**Watch for.**
- The dioxus version is a pin that moves with the platform: the
  application's own Cargo.toml is the source of truth for it.
- The admin layout has no `SuspenseBoundary` around its outlet (nothing in
  it suspends), and its routes module needs no `non_snake_case` allowance:
  both belong to the split application only.

### Make every route a lazily loaded piece and keep the lint quiet

**When you want this.** In a split application you want each page to be its
own download without marking anything by hand.

**The shape.** With the feature on, the router macro wraps EVERY route of the
`Routable` enum in a lazy loader: the page's component and everything only it
uses becomes a piece (`module_<n>_route<Name>...wasm`). The layout is never
split. The macro generates a function and a loader per route named in camel
case, which the compiler reports as `non_snake_case` once per route; an
`allow` on the enum does not reach them, so the enum lives in a module of its
own that allows the lint for the whole module.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/routes.rs
//! Every page of the sales application, all inside the one layout (`SalesShell`).
//!
//! THE BUNDLE SPLITTING. dioxus's `wasm-split` feature is on (Cargo.toml) and the build runs
//! `dx build --wasm-split`, so the router macro wraps EVERY route below in a lazy loader: the
//! page's component, and everything only it uses, becomes a piece of WebAssembly of its own
//! (`module_*.wasm`) that the browser downloads when the route is first shown. The layout is not
//! split: it stays on screen, and its `SuspenseBoundary` shows a loading panel while a piece
//! arrives. A second visit to a page needs no download.
//!
//! For each split route the router macro generates a function and a loader static named after
//! the route's variant in camel case (for example `routeOverview...`), which the compiler
//! reports as `non_snake_case`, once per route. The names are the macro's, not ours, and the
//! derive's output is a separate item that an `allow` on the enum does not reach, so the lint is
//! allowed for this module, which holds the enum and nothing else.
#![allow(non_snake_case)]

use dioxus::prelude::*;

use crate::layout::SalesShell;
use crate::pages::customers::Customers;
use crate::pages::diagnostics::Diagnostics;
use crate::pages::live::Live;
use crate::pages::new_quote::NewQuote;
use crate::pages::not_found::{NotFound, UnknownPath};
use crate::pages::orders::Orders;
use crate::pages::overview::Overview;
use crate::pages::reports::Reports;

/// The pages, in the order of the navigation.
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(SalesShell)]
        #[route("/")]
        Overview {},
        #[route("/orders?:query")]
        Orders { query: String },
        #[route("/customers")]
        Customers {},
        #[route("/quotes/new")]
        NewQuote {},
        #[route("/reports")]
        Reports {},
        #[route("/live")]
        Live {},
        #[route("/diagnostics")]
        Diagnostics {},
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
}
```

**Watch for.**
- A first page requests the main file, the shared chunks its piece uses and its
  own piece; a page opened later requests its own piece and only chunks not yet
  fetched; a second visit requests nothing; a deep link requests the main file,
  that page's chunks and its piece.
- Anything the layout uses (the header search, the clock pill, the self-check)
  is in the main file and is downloaded up front.
- The pieces are fetched from `/<base path>/assets/...`, so splitting works for
  a named application as for the root one.

**See also.** AGENT-README.txt, CODE SPLITTING (WHAT IS SPLIT, A WARNING PER
ROUTE); "Keep the layout on screen while a page's piece downloads" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md.

### Give a rarely visited page a route of its own

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/routes.rs (Diagnostics and the catch-all NotFound are routes, so pieces)

**When you want this.** A diagnostics page, an about page, a settings page or
a not-found page that few visitors open. In a split application the cheapest
place for its code is a route of its own: nobody downloads it until it is
opened, and a deep link to it still works.

**The shape.** Nothing beyond the route is needed: with the feature on, every
route of the `Routable` enum is a piece. The sales Diagnostics page says so in
its module comment, and keeps its own probes there because they belong in a
piece:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/diagnostics.rs
//! Diagnostics: the formatting self-check of the split build (see `selfcheck`), in full.
//!
//! The page shows what the probes of the main file gave when the application started and what
//! they give now, and beside them probes of its own. This page is a route, so its code and the
//! constants only it uses are a piece of WebAssembly of their own. Its probes are written with
//! templates that END like the main file's templates (`"order-{}{}"` ends like `"{}{}"`): the
//! linker may then store the main file's short template as the tail of this page's longer one,
//! which is the arrangement the splitter must not damage.
```

**Watch for.**
- A rarely used PART of a busy page cannot be a route; split it by hand
  instead (`lazy_loader!`, `#[wasm_split]` or `#[component(lazy)]`; see
  "Group the hand-split code in a module that says how each part is split").
- A deep link to a split page "requests the main .wasm, the chunks of the
  page it opens and its piece" (the sample's MAINTAINER-README).
- One route that serves many pages from a registry (PlotterDemo's
  `/gallery/<slug>`) is ONE piece in a split build; a page that should be its
  own download needs its own route (see "Choose between a route per item and
  one route with a loader per item").

## Splitting by hand inside a page

### Load a panel's code on demand with a LazyLoader

**When you want this.** A page has a part that many visitors never open - a
details panel, an editor - and you want its code out of the page's piece,
downloaded the first time it is opened.

**The shape.** A `static` made with `wasm_split::lazy_loader!(extern "<piece>"
fn f(arg: A) -> R)` stands for the function `f`; in a split build `f` and
everything only it uses go into the piece named in the `extern`. A slot
component awaits `LOADER.load()` in a `use_resource` (it downloads the piece
the first time and is ready at once afterwards), shows a loading state until
then, and calls `LOADER.call(arg)`, which returns a `Result`. The loaded
function only renders a component, so the component's hooks belong to a scope
of their own.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/order_details.rs
/// The lazily loaded panel function. `extern "order_details"` names the piece it goes into.
static ORDER_DETAILS: wasm_split::LazyLoader<Order, Element> =
    wasm_split::lazy_loader!(extern "order_details" fn order_details_panel(order: Order) -> Element);

/// Where the panel goes: a loading state until the piece has arrived, then the panel itself.
#[component]
pub fn OrderDetailsSlot(order: Order) -> Element {
    // `load()` downloads the piece the first time and is ready at once after that.
    let loaded = use_resource(|| async { ORDER_DETAILS.load().await });
    match loaded() {
        None => rsx! {
            div { id: "details-loading", class: "{CARD} flex items-center gap-3 px-6 py-10 text-sm text-gray-700", role: "status",
                Spinner { class: "size-5 text-emerald-700" }
                "Downloading the details panel\u{2026}"
            }
        },
        Some(true) => match ORDER_DETAILS.call(order) {
            Ok(panel) => panel,
            Err(e) => rsx! { LoadFailed { message: e.to_string() } },
        },
        Some(false) => rsx! { LoadFailed { message: "The details panel could not be downloaded." } },
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/order_details.rs
/// The function the loader stands for. It only hands over to the component, so that the
/// component's hooks belong to a scope of its own.
fn order_details_panel(order: Order) -> Element {
    rsx! { OrderDetails { order } }
}
```

The page renders the slot, keyed by the order so a new order gets a fresh
slot:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs
                                        OrderDetailsSlot { key: "{order.number}", order }
```

**Watch for.**
- `lazy_loader!` takes a function of EXACTLY ONE argument: pass several values
  as a tuple or struct, none as `()`.
- The macro names `wasm_split` by that path: this module has `use
  dioxus::prelude::*;`; a module without it needs `use dioxus::wasm_split;`.
- The `Some(false)` and `Err` arms never run when the download fails: a piece
  that does not download leaves `load()` waiting for good (it does not answer
  `false`), so the slot keeps its "Downloading" state, the browser's console
  shows "Failed to load wasm-split module", and only a reload of the page tries
  again. No error reaches the application's code.
- The download starts when `load()` is first AWAITED; `call()` before the piece
  has arrived answers `Err(FailedToLoad)`, which is why the slot calls it only
  after `load()` has answered.
- A lazy loader inside a lazily loaded piece works: dx cuts it into a piece of
  its own.

**See also.** AGENT-README.txt, CODE SPLITTING (the lower-level forms); "Know
what the visitor sees when a piece cannot be downloaded" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md.

### Split a heavy calculation into its own piece with #[wasm_split]

**When you want this.** A large calculation (a simulation, a parser, an
engine) is needed only when the visitor asks for it. You want its code out of
every page's download until the first call.

**The shape.** `#[wasm_split::wasm_split(<piece>)]` on an `async` function turns
it into a small stub; the body and everything only it uses go into the named
piece, downloaded on the first call. Because the attribute drops the
function's `pub` in the WebAssembly build, the split function stays private
and a public `async` function beside it calls it. The caller awaits it like
any async function; the first call simply waits longer.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/forecast.rs
/// Simulates `runs` possible next years from the last twelve months and summarises them. The
/// first call downloads the `forecast` piece.
pub async fn forecast(runs: u32, seed: u64) -> Forecast {
    run_forecast(runs, seed).await
}

/// The split function itself. (The attribute drops a function's `pub` in the WebAssembly build,
/// so the page calls the public `forecast` above, which stays in the page's own code.)
#[wasm_split::wasm_split(forecast)]
async fn run_forecast(runs: u32, seed: u64) -> Forecast {
    simulate(runs, seed)
}
```

The module imports the macro by path, since it has no prelude import:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/forecast.rs
use dioxus::wasm_split;
```

The page calls it from a button and records whether this was the first run
(the one that downloaded the piece):

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/reports.rs
    let run = move |_| async move {
        if state() == ForecastState::Running {
            return;
        }
        state.set(ForecastState::Running);
        let started = now_ms();
        let seed = 0x5eed_0000_u64 + runs_done() as u64;
        // The first call waits for the `forecast` piece to download, then runs it.
        let result = forecast(RUNS, seed).await;
        let first = runs_done() == 0;
        runs_done += 1;
        state.set(ForecastState::Done { forecast: result, millis: now_ms() - started, first });
    };
```

**Watch for.**
- `#[wasm_split]` takes async functions only.
- The simulation needs no crate (a small xorshift generator lives in the same
  file), so nothing beyond the platform's crates is pulled in.
- Code reached through ONE lazily loaded piece is not shared, so it stays in
  that piece and nobody else downloads it - the reason to keep a large
  dependency behind a single split function.

**See also.** AGENT-README.txt, CODE SPLITTING; "Show the first, slower call
of a split function as it happens" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md.

### Make a component a piece of its own with #[component(lazy)]

**When you want this.** A card on a page is shown only on request (a
"Show insights" toggle) and its rendering code is large enough to be worth a
separate download.

**The shape.** `#[component(lazy)]` moves the component's body into a piece;
every lazy component of an application shares the one piece called `lazy`
(its file is named after the component too). The component suspends until the
piece has arrived, so the page wraps it in a `SuspenseBoundary` of its own with
a small fallback: only that card waits, not the page.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/insights.rs
/// The value of the customers by region, and suggestions for the week.
#[component(lazy)]
pub fn AccountInsights(customers: Vec<Customer>) -> Element {
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/customers.rs
                            if show_insights() {
                                // A boundary of its own: only this card waits for the piece.
                                SuspenseBoundary {
                                    fallback: |_| rsx! {
                                        div { class: "flex items-center gap-3 px-6 py-8 text-sm text-gray-700", role: "status",
                                            Spinner { class: "size-5 text-emerald-700" }
                                            "Downloading the insights\u{2026}"
                                        }
                                    },
                                    AccountInsights { customers: everyone }
                                }
                            }
```

The toggle that reveals it carries its state for assistive technology:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/customers.rs
                                button {
                                    id: "toggle-insights",
                                    r#type: "button",
                                    class: BTN_SECONDARY,
                                    "aria-expanded": if show_insights() { "true" } else { "false" },
                                    onclick: move |_| show_insights.toggle(),
                                    if show_insights() { "Hide insights" } else { "Show insights" }
                                }
```

**Watch for.**
- All lazy components share one piece: the first lazy component shown brings
  the code of every other lazy component of the application with it.

**See also.** AGENT-README.txt, CODE SPLITTING (THE FILE NAMES).

### Group the hand-split code in a module that says how each part is split

**When you want this.** A split application mixes the router's automatic
pieces with a few parts split by hand. A reader should find every hand-made
split point, and the form each uses, in one place.

**The shape.** A `lazy` module holds one sub-module per hand-split part; its
module comment names the form each uses and states that in an unsplit build
they are ordinary code. Pages import from `crate::lazy::...`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/mod.rs
//! The code split off BY HAND, beside the per-route pieces the router makes. Each of the three
//! lower-level ways Dioxus offers is used once, in a module of its own:
//!
//! - `order_details`: `wasm_split::lazy_loader!` and a `LazyLoader` static, for a panel loaded
//!   on demand (`.load().await`, then `.call(..)`);
//! - `forecast`: `#[wasm_split(forecast)]` on an async function whose code is its own piece,
//!   downloaded the first time the function is called;
//! - `insights`: `#[component(lazy)]`, a component whose body is its own piece and which
//!   suspends until that piece has arrived.
//!
//! In a build without bundle splitting these are ordinary code (the loaders are already loaded).

pub mod forecast;
pub mod insights;
pub mod order_details;
```

The application's own explanation page lists the same table for visitors
(`frontends/home/src/pages/how_it_works.rs`, the `WAYS` constant).

## Where shared code lands

### Know where data that several pieces use ends up

**When you want this.** Constants (a catalogue, a table of figures) or
helper code are used by several pages and by a hand-split function. You want
to know whether splitting duplicates them, leaves them in the main file or
moves them, so you can predict what each first visit downloads.

**The shape.** A route piece holds the page's component and everything only
it uses. "CODE AND DATA THAT SEVERAL PIECES USE (and the main file does not
hold) GO ONCE INTO A SHARED CHUNK", fetched once per page load before the
first piece that needs it. The sales application keeps its made-up figures
in one module:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/data.rs
/// What the team sells.
pub const PRODUCTS: [Product; 5] = [
    Product { sku: "AS-100", name: "Analytics Suite", unit_price: 4_800, share: 38 },
    Product { sku: "FL-220", name: "Fleet Licences (10 seats)", unit_price: 2_150, share: 24 },
    Product { sku: "SP-310", name: "Support Plan, Premium", unit_price: 1_200, share: 17 },
    Product { sku: "ON-050", name: "On-site Onboarding", unit_price: 3_400, share: 13 },
    Product { sku: "TR-075", name: "Team Training Day", unit_price: 950, share: 8 },
];
```

and three pieces use the product catalogue - the overview page, the new-quote
page and the hand-split order details panel:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/overview.rs
use crate::data::{MONTHLY_REVENUE, PRODUCTS};
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
use crate::data::PRODUCTS;
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/order_details.rs
use crate::data::PRODUCTS;
```

while the twelve months of revenue are used by the overview page and by the
`forecast` piece:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/forecast.rs
use crate::data::MONTHLY_REVENUE;
```

How the shared code is grouped:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
THE SHARED CHUNKS. The shared code is grouped by the exact set of pieces
that use it. A group of at least SharedChunkThreshold bytes becomes a chunk
of its own, which only those pieces fetch; a smaller group goes into the
chunk of a larger group that all of its pieces use too (so nobody fetches a
chunk for it that they did not fetch anyway), or else into the common chunk,
chunk_0_split...wasm, which every piece that uses any of it fetches. There are at most
SharedChunkLimit chunks; beyond that the largest groups keep their own and
the others are grouped as the smaller ones are. Both are options of
PlatformFrontendOptions and of each FrontendApplicationOptions (the
application's value, else the options', else the default):

```

**Watch for.**
- Nothing in the source decides this: where a constant lands follows from
  which pieces reach it. Code the layout or `App` uses is in the main file
  and is never moved to a chunk.
- The same rule covers a path crate that several frontends share: "code of
  the path crate that several pieces use goes once into a shared chunk"
  (SHARING RUST CODE BETWEEN FRONTENDS).
- The MAINTAINER-README's network-log check depends on this: a first page
  requests the shared chunks ITS piece uses; with nothing shared there is
  one empty chunk that is never requested.

**See also.** "Tune the shared chunks when a first visit downloads too much";
"Read the size report of a split build" in BLUEPRINTS-DeploymentAndSize.md;
AGENT-README.txt, CODE SPLITTING, WHAT IS SPLIT and THE SHARED CHUNKS.

### Tune the shared chunks when a first visit downloads too much

**When you want this.** The size report and the network log show that a
first page downloads a shared chunk full of code it does not use, or that a
page needs many small chunks.

**The shape.** Two options, on `PlatformFrontendOptions` and on each
`FrontendApplicationOptions` (the application's value, else the options',
else the default). No sample sets them; ApplicationSplitter uses the
defaults.

```text
# Adapted from CodeBrix.WebPlatform/AGENT-README.txt
    options.Applications.Add(new FrontendApplicationOptions
        { Name = "sales", FrontendDirectory = "frontends/sales",
          WasmSplit = true,
          SharedChunkThreshold = ...,         // bytes; default
                                              // DefaultSharedChunkThreshold
          SharedChunkLimit = ... });          // default
                                              // DefaultSharedChunkLimit

  * The threshold counts code and data BEFORE optimisation; the shipped file
    is about that size and its Brotli copy roughly a third of it.
  * SharedChunkLimit = 1 gives ONE chunk with all the shared code: every
    first page then also downloads what any two pieces share.
  * A lower threshold gives first pages less to download and makes more,
    smaller files: each extra chunk is one more request and costs a little
    compression (a page that needs several chunks can download slightly
    more than with one).
  * Large code that only SOME pages need - a crate bundle's engine, for
    example - stays out of the other pages' downloads when its group is
    above the threshold. Keeping it behind ONE lazily loaded piece of its
    own (one #[wasm_split] function or one lazy_loader!) that those pages
    call still helps: code reached through a single piece is not shared,
    so it stays in that piece and nobody else downloads it.
```

**Watch for.**
- Each extra chunk is one more request and costs a little compression; a page
  that needs several chunks can download slightly more than with one.
- `SharedChunkLimit = 1` puts all shared code in one chunk that every first
  page downloads.
- The last point of the quoted list is the reason to keep a large crate
  behind ONE split point (see "Keep a large add-in's code out of the pages
  that do not use it").
- The MAINTAINER-README of the sample warns that how many chunks a build makes
  "depends on the platform version and its SharedChunkThreshold": check the
  build's report rather than counting files once and relying on it (see "Read
  the size report of a split build" in BLUEPRINTS-DeploymentAndSize.md).

**See also.** AGENT-README.txt, CODE SPLITTING, THE SHARED CHUNKS; the
options in FRONTENDBUILDER API REFERENCE: BUILDING A FRONTEND.

### Keep a large add-in's code out of the pages that do not use it

**When you want this.** One or two pages of an application use a large crate
from an add-in - the game engine, the audio engine, a plotter, GPU graphics -
and the rest of the pages are ordinary forms and tables. You want the
ordinary pages not to download the engine.

**The shape.** No sample does this: every sample that uses an add-in is built
unsplit, and the ones shown below make the engine in `App`, which keeps it in
the main file whatever is split. The AGENT-README gives the rule:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
  * Large code that only SOME pages need - a crate bundle's engine, for
    example - stays out of the other pages' downloads when its group is
    above the threshold. Keeping it behind ONE lazily loaded piece of its
    own (one #[wasm_split] function or one lazy_loader!) that those pages
    call still helps: code reached through a single piece is not shared,
    so it stays in that piece and nobody else downloads it.
```

The single split function it describes is the form the sales application
uses for its forecast: a private `#[wasm_split]` function behind a public
`async` one, so that everything only the body uses goes into the piece:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/forecast.rs
/// Simulates `runs` possible next years from the last twelve months and summarises them. The
/// first call downloads the `forecast` piece.
pub async fn forecast(runs: u32, seed: u64) -> Forecast {
    run_forecast(runs, seed).await
}

/// The split function itself. (The attribute drops a function's `pub` in the WebAssembly build,
/// so the page calls the public `forecast` above, which stays in the page's own code.)
#[wasm_split::wasm_split(forecast)]
async fn run_forecast(runs: u32, seed: u64) -> Forecast {
    simulate(runs, seed)
}
```

What keeps an engine in the main file - the samples make the one engine of
the page in `App`, for every page to share:

```rust
// From CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/main.rs
#[component]
fn App() -> Element {
    // The platform's REST client, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    let made = use_hook(|| AudioEngine::new(engine_options()).map_err(|e| e.to_string()));
```

```rust
// From CodeBrix.WebPlatform.GameEngine/samples/GameEngineDemo/frontend/src/main.rs
//! ONE audio engine for the whole page (`demo::Demo`), made at start-up without starting: the first page's START
//! ACTION (the click on a game's own Continue button) starts it, inside that click's event handler. Every page's game
//! host uses it.
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/main.rs
//! ONE audio engine for the whole page, made at start-up (making it needs no user action), and ONE canvas clock that
//! every canvas draws with. Before the first click the engine runs the timeline on frame time and the picture
//! animates; the first click, tap or key starts the audio and the timeline carries on without a jump.
```

**Watch for.**
- An engine made in `App` or used by the layout is part of the main file; a
  route or hand split cannot take it out. To split it, it has to be made by
  the pages (or the split function) that use it.
- The add-in's crates come into the frontend through the build program's
  crate-bundle registration (`GameEngineCrates.Register()`,
  `AudioCrates.Register()`, `PlotterCrates.Register()`, `GraphicsCrates.Register()`
  in the samples); registration only makes them available, it does not put
  them in any file - your code's use does.
- The Plotter's AGENT-README notes that text adds the Animation crate's text
  engine to the .wasm, and "every plot has text, so a plotting frontend always
  carries it": in a plotting application that is a reason to put the plots,
  not single charts, behind the split point.
- Expect the first visit to such a page to wait for the engine's piece: the
  page needs a loading state as in "Show the first, slower call of a split
  function as it happens" in BLUEPRINTS-LazyLoadingStatesAndPreloading.md.

**See also.** "Put the whole GPU player behind one lazy loader" (an
engine made by the pages that use it, behind one loader); "Decide which heavy
add-in crates each application compiles in" in
BLUEPRINTS-SplittingIntoSeveralApplications.md; AGENT-README.txt, CODE
SPLITTING, THE SHARED CHUNKS (the quoted list) and CRATE BUNDLES.

## Engines, items and renderers behind one loader

### Put the whole GPU player behind one lazy loader

**When you want this.** A frontend whose pages are mostly text and pictures,
but one kind of page plays an animation through WebGPU. The GPU code - the
canvas host, the Animation crate's renderer, the player, its fonts - is by far
the largest part of the WebAssembly, and most visits never need it. You want
it in ONE lazily loaded piece, downloaded once with the first page that plays
something, while the page code that decides what to show never names a GPU or
Animation type.

**The shape.** One loader module holds the only reference to the engine:
a `static` made with `wasm_split::lazy_loader!` standing for a function that
takes ONE request struct and returns an `Element`. Everything that function
reaches (an `engine` module with the GPU, the fonts, the player) goes into the
piece. The request carries plain values (which item, the words the player
shows, an accessible label) and `Signal`s the engine writes back for the page
(which version is on screen, how far loading has come), so the page can react
to the engine without knowing its types. A slot component awaits `load()`,
shows an empty frame of the player's shape meanwhile (so the layout does not
jump), and calls the loader.

**Code.**

```rust
// Pattern
//! The loader of the engine piece. Everything that uses WebGPU is reachable only
//! from the function the loader below stands for, so dx cuts it into ONE
//! lazily loaded piece ("player_engine"). The page hands the engine plain
//! values and two signals; it never names an engine type.

use dioxus::prelude::*;

use crate::variant::Variant;

/// The words the player shows, from the application's content (the engine
/// holds no text of its own).
#[derive(Clone, Debug, Default, PartialEq)]
pub struct PlayerWords {
    pub play: String,
    pub pause: String,
    pub restart: String,
    pub full_screen: String,
    pub close_full_screen: String,
    pub variants: [String; 3],
    pub error: String,
}

/// One item on its page.
#[derive(Clone, PartialEq)]
pub struct PlayRequest {
    /// The item (its address segment).
    pub item: String,
    /// The player's words.
    pub words: PlayerWords,
    /// The canvas's description for assistive technology.
    pub label: String,
    /// The variant on screen, written by the engine.
    pub shown: Signal<Variant>,
    /// How far loading has come, written by the engine.
    pub load: Signal<LoadStage>,
}

/// The loader of the engine piece.
static ENGINE: wasm_split::LazyLoader<PlayRequest, Element> =
    wasm_split::lazy_loader!(extern "player_engine" fn engine_view(request: PlayRequest) -> Element);

/// The function the loader stands for (in the engine piece).
fn engine_view(request: PlayRequest) -> Element {
    crate::engine::show(request)
}

/// The player on its page: an empty frame of the player's shape until the
/// engine piece has arrived, then what the engine draws.
#[component]
pub fn LazyEngine(request: PlayRequest, #[props(into, default)] class: String) -> Element {
    // Start this item's own piece downloading NOW, beside the engine (see the
    // next recipe).
    {
        let item = request.item.clone();
        use_hook(move || crate::item_loaders::prefetch(item));
    }
    let loaded = use_resource(|| async { ENGINE.load().await });
    match loaded() {
        Some(true) => match ENGINE.call(request) {
            Ok(element) => element,
            Err(_) => rsx! { div { class: "{class}" } },
        },
        // Until the piece has arrived (and for good if it never downloads):
        // the empty frame of the player's shape.
        _ => rsx! { div { class: "{class}" } },
    }
}
```

Inside the piece, the engine's entry point is an ordinary component:

```rust
// Pattern
// engine/mod.rs - the engine piece.
pub fn show(request: PlayRequest) -> Element {
    rsx! { EngineRoot { request } }
}
```

A page builds the request and renders the slot; it imports nothing from
`crate::engine`:

```rust
// Pattern
LazyEngine {
    request: PlayRequest { item: item.id.clone(), words: player_words(&text), label, shown, load },
    class: "aspect-video w-full",
}
```

**Watch for.**
- The function behind the loader only hands over to a component, so the
  engine's hooks belong to a scope of their own.
- `lazy_loader!` takes exactly one argument: bundle everything into the
  request struct.
- Keep every `use crate::engine::...` out of the page modules; one stray import
  of an engine type makes that code reachable from the page's piece, and dx
  then puts it in a shared chunk or the main file. A native test that reads
  the page sources and fails if they name the engine module keeps it that way
  (see "Guard the light page and the loader table with source tests" in
  BLUEPRINTS-Testing-DocumentsCachesAndContent.md).
- Signals in the request let the engine report back without the page knowing
  any engine type.
- The empty frame must have the player's final shape (an `aspect-video w-full`
  box, say), so the page does not move when the engine arrives; the loading
  overlay lies over it.
- A piece that does not download is never reported to the code: `load()` does
  not answer `false`, it never answers, so the frame stays empty, the browser's
  console shows "Failed to load wasm-split module", and only a reload of the
  page tries again. The engine writes the stages it reaches itself (a failure
  stage is for what it checks, such as no WebGPU), so the page's overlay stays
  on its first stage in that case.
- The download starts when `load()` is first awaited - here when the slot
  first renders; `call()` before the piece has arrived answers
  `Err(FailedToLoad)`.
- Code that both the engine piece and another piece reach (text shaping, path
  geometry used by scene builders AND the renderer) is counted as shared and
  lands in a shared chunk every visit downloads. Check the build's size table
  ("Print a size table of every script, stylesheet and WebAssembly file after
  each build" in BLUEPRINTS-DeploymentAndSize.md).

**See also.** "Load a panel's code on demand with a LazyLoader" (the basic
slot); "Give every item a lazily loaded piece of its own and fetch it beside
the player"; "Report a lazily loaded player's real loading stages to the page
through one signal" in BLUEPRINTS-StateAndDataFlow.md; AGENT-README.txt, CODE
SPLITTING.

### Give every item a lazily loaded piece of its own and fetch it beside the player

**When you want this.** The player is shared, but each item it plays (a film,
a scene, a level) carries a large body of its own code - its scene builder.
Putting every builder into the engine piece makes the first item cost all of
them. You want each item's code in a piece of its own, downloaded only for
that item's page, and downloaded IN PARALLEL with the engine rather than after
it.

**The shape.** A second loader module holds one `lazy_loader!` per item, each
standing for a small function that calls that item's builder and returns the
BUILT data (not an `Element`): here a scene value the engine's player draws.
A `match` on the item's address segment returns the loader. `prefetch` starts
the download from the page (the slot of the previous recipe calls it in a
`use_hook`), `load` awaits it (the engine awaits this before building), and
`build` calls the loader once it is there. The builder entry point is generic
over the item type, so each item's piece gets its own monomorphized copy and
nothing item-specific leaks into the shared engine.

**Code.**

```rust
// Pattern
//! The loaders of the item pieces: one lazy loader per item. An item's builder
//! is reachable ONLY through its loader here, so dx cuts each into a piece of
//! its own. Keep the list in step with the catalogue's list of items that play.

use dioxus::wasm_split;

use crate::engine::scene::{BuildFilmSet, ItemScene};
use crate::engine::items::{self, first_item, second_item};

/// What an item's piece is given.
pub struct BuildOrder {
    pub film_set: BuildFilmSet,
    pub variants: usize,
}

/// What an item's piece returns.
pub type Built = Result<ItemScene, String>;

type ItemLoader = wasm_split::LazyLoader<BuildOrder, Built>;

static FIRST_ITEM: ItemLoader = wasm_split::lazy_loader!(extern "item_first" fn first_item_scene(order: BuildOrder) -> Built);
static SECOND_ITEM: ItemLoader = wasm_split::lazy_loader!(extern "item_second" fn second_item_scene(order: BuildOrder) -> Built);

// The functions the loaders stand for, each in its item's piece.
fn first_item_scene(order: BuildOrder) -> Built {
    items::scene(first_item::FirstItem::new(), order)
}

fn second_item_scene(order: BuildOrder) -> Built {
    items::scene(second_item::SecondItem::new(), order)
}

/// The loader of an item's piece (None: the item has no scene yet).
fn loader(item: &str) -> Option<&'static ItemLoader> {
    match item {
        "first-item" => Some(&FIRST_ITEM),
        "second-item" => Some(&SECOND_ITEM),
        _ => None,
    }
}

/// Downloads the item's piece (once per page life). False when the browser
/// has no WebGPU (nothing is downloaded then) or the item has no piece; a
/// download that fails never answers.
pub async fn load(item: String) -> bool {
    match loader(&item) {
        Some(lazy) if crate::gpu_probe::has_webgpu().await => lazy.load().await,
        _ => false,
    }
}

/// Starts downloading the item's piece beside the engine piece.
pub fn prefetch(item: String) {
    dioxus::prelude::spawn(async move {
        load(item).await;
    });
}

/// Has the item's piece build the item (after `load`).
pub fn build(item: &str, order: BuildOrder) -> Built {
    let lazy = loader(item).ok_or_else(|| format!("There is no scene for '{item}'."))?;
    lazy.call(order).map_err(|e| format!("The item's piece is not here: {e}"))?
}
```

The builder entry point, generic so each piece has its own copy:

```rust
// Pattern
// engine/items/mod.rs
pub fn scene<I: Item>(item: Result<I, String>, order: BuildOrder) -> Result<ItemScene, String> {
    ItemScene::new(&item?, order.variants, &order.film_set)
}
```

In the engine, the item's piece is one more resource beside the GPU and the
fonts:

```rust
// Pattern
let piece = {
    let item = request.item.clone();
    use_resource(move || crate::item_loaders::load(item.clone()))
};
// ... once piece() == Some(true):
let scene = crate::item_loaders::build(&request.item, BuildOrder { film_set, variants })?;
```

**Watch for.**
- Nothing else may name an item's module: one `use` of an item type from a
  page or the engine makes that item's code reachable from outside its piece,
  so it lands in the page's piece, a shared chunk or the main file. The item's
  page names only the loader module.
- A lazy loader's function called from inside another piece (the engine) is
  the nested case the platform supports; these loaders live in the main code
  (the loader module) and the builders in their own pieces.
- `load()` is cheap after the first time: the download starts when it is
  first awaited (the page's prefetch), a later call waits for that same
  download, and it returns at once when the download has finished. A piece
  that fails to download leaves both waiting for good; nothing reports it to
  the code.
- The `extern` name becomes part of the piece's file name
  (`module_<n>_item_first...wasm`), which makes each item easy to find in the
  size table.
- The engine itself (GPU, player, renderer) is worth a piece of its own too, so
  a page that shows a still instead of the item downloads no drawing code at
  all.
- Library code that BOTH the engine and the items reach (text shaping, fonts,
  paths), or that two item pieces reach (a document reader), is code several
  pieces use, so dx puts it once into a shared chunk. A group above
  `SharedChunkThreshold` gets a chunk only its pieces fetch; a smaller one may
  land in a larger group's chunk or the common chunk (`chunk_0_split...wasm`),
  which other pages fetch too. Measure that chunk on its own and give it its
  own budget; watch the size table when an item starts using a library module
  no other item uses yet.
- A new item needs four edits: its module, its loader `static`, its function,
  its `match` arm (and its id in the catalogue's list). Write them down in the
  frontend's maintainer notes; a test that reads the loader module and the
  catalogue keeps them in step.
- The item's piece builds data, not markup, so it holds no hooks; it runs
  inside the engine's component when the player mounts.
- Start downloading the item's piece as soon as its page knows it will play
  it, and only where the browser can play it, beside the engine's piece
  rather than after it.

**See also.** "Put the whole GPU player behind one lazy loader";
"Download the engine and the item's piece side by side" and "Ask whether the
browser has WebGPU before downloading a GPU piece" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Choose between a route per item
and one route with a loader per item"; "Show the catalogue as still pictures
so the first page downloads no GPU code"; "Hold each application's downloads
to budgets in a test" in BLUEPRINTS-DeploymentAndSize.md.

### Show the catalogue as still pictures so the first page downloads no GPU code

**When you want this.** The landing page lists every animation. Live canvases
there would pull the engine and every item's scene code into the first visit.
You want the catalogue to be plain markup with one still picture per item -
the same in every browser, WebGPU or not - and the engine downloaded only when
the visitor opens an item.

**The shape.** The catalogue route loads the items' text through the
generated client and renders a row per item: a still picture served by a
backend file action (`<img>` with width, height, `loading="lazy"` and
`decoding="async"`), or a typeset title tile for an item without a still, and
the item's words. A small catalogue module lists which items have a moving
preview; their pages load the engine, the others show the title tile and load
no GPU code either. The catalogue module and the page never name a loader module.

**Code.**

```rust
// Pattern
//! catalogue.rs - which items have a moving preview yet. Only these have a
//! scene piece (item_loaders.rs), so only their pages load the engine.

pub const PREVIEWS: [&str; 2] = ["first-item", "second-item"];

pub fn has_preview(id: &str) -> bool {
    PREVIEWS.contains(&id)
}

pub fn item_href(id: &str) -> String {
    format!("/item/{id}")
}
```

```rust
// Pattern
#[component]
fn CatalogueTile(item: ItemText) -> Element {
    match &item.still {
        Some(still) => {
            let src = api::item_stills::picture_url(&item.id, &still.file);
            rsx! {
                figure {
                    img { src: "{src}", alt: "{still.alt}", width: "960", height: "540", loading: "lazy", decoding: "async", class: "block aspect-video w-full object-cover" }
                    figcaption { "{still.caption}" }
                }
            }
        }
        None => {
            let line = if catalogue::has_preview(&item.id) { "" } else { "No preview yet" };
            rsx! { TitleTile { title: item.title.clone(), line, class: "aspect-video w-full" } }
        }
    }
}
```

```rust
// Pattern
// One row per item; the whole row is a router link.
Link { to: catalogue::item_href(&item.id), class: "group grid md:grid-cols-12",
    div { class: "md:col-span-7", CatalogueTile { item: item.clone() } }
    div { class: "md:col-span-4",
        h2 { "{item.title}" }
        p { "{item.logline}" }
    }
}
```

**Watch for.**
- Render the stills ahead of time with the same scene code (a native tool; see
  "Compile a frontend's drawing modules natively with #[path] includes and
  stand-ins" in BLUEPRINTS-DeveloperTools.md), so the picture is exactly the
  animation.
- `width` and `height` on the `<img>` reserve the space before it loads; lazy
  loading keeps rows far down the page from loading at once.
- The item page's no-WebGPU path can show the catalogue still first: the
  browser has it cached.
- A native test that reads the catalogue page's source and fails if it names
  a loader module keeps the first visit small; the build's size table shows the
  result.

**See also.** "Put the whole GPU player behind one lazy loader";
"Show still pictures in the player's frame where there is no WebGPU" in
BLUEPRINTS-AnimationPlayersAndFilms.md.

### Keep every WebGPU crate in one lazily loaded piece

**When you want this.** A mostly textual site adds a few GPU pictures - a turning
3D centrepiece, small animated ornaments. wgpu and the WebGpu add-in's crates are
large; visitors who only read should never download them, and the main file, every
route's piece and the shared chunks should stay free of them.

**The shape.** Every line that names `codebrix_webgpu`, `codebrix_webgpu_graphics`
or `codebrix_webgpu_animation` lives in one module folder (`lazy/`), reached only
through one `LazyLoader<GpuView, Element>`. `GpuView` is an enum of the GPU parts a
page may show, carrying only plain data and signals, so the code outside the
piece names no GPU type. The Cargo.toml comment states the rule so it survives.

**Code.**

```toml
# Pattern
[dependencies]
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset", "wasm-split"] }
# Used ONLY by the one lazily loaded piece in src/lazy/, so the main file, the route
# pieces and the shared chunks carry no wgpu.
codebrix-webgpu = "..."
codebrix-webgpu-graphics = "..."
codebrix-webgpu-animation = "..."
```

```rust
// Pattern
//! src/lazy/mod.rs - the one lazily loaded WebGPU piece.
pub mod centrepiece;
pub mod animated_drawing;
pub mod ornaments;

use dioxus::prelude::*;

/// What a page shows of the WebGPU piece (plain data and signals only).
#[derive(Clone, PartialEq)]
pub enum GpuView {
    Centrepiece { shown: Signal<bool> },
    Ornaments(Ornaments),
    AnimatedDrawing { finished: Signal<bool> },
}

static GPU: wasm_split::LazyLoader<GpuView, Element> =
    wasm_split::lazy_loader!(extern "site_gpu" fn gpu_view(view: GpuView) -> Element);

fn gpu_view(view: GpuView) -> Element {
    match view {
        GpuView::Centrepiece { shown } => rsx! { centrepiece::Centrepiece { shown } },
        GpuView::Ornaments(ornaments) => rsx! { ornaments::OrnamentStage { ornaments } },
        GpuView::AnimatedDrawing { finished } => rsx! { animated_drawing::AnimatedDrawing { finished } },
    }
}
```

The piece's own components start with the add-in's boundary, so the device is
asked for only inside the piece:

```rust
// Pattern
use codebrix_webgpu::{set_page_gpu_options, wgpu, PageGpuOptions, WebGpuBoundary};

#[component]
pub fn Centrepiece(shown: Signal<bool>) -> Element {
    use_hook(|| set_page_gpu_options(PageGpuOptions { optional_features: wgpu::Features::TIMESTAMP_QUERY, ..PageGpuOptions::default() }));
    rsx! {
        WebGpuBoundary {
            fallback: move |_| rsx! {},
            CentrepieceCanvas { shown }
        }
    }
}
```

**Watch for.** A single stray `use codebrix_webgpu::...` in a route's module pulls
the crates into that route's piece (or a shared chunk). Keep the GPU piece's
component enum free of GPU types. A lazy loader may be reached from inside another
lazily loaded piece (the parts piece's renderer calls `GpuPiece`); AGENT-README.txt says
dx cuts it into a piece of its own.

**See also.** "Ask whether the browser has WebGPU before downloading a GPU
piece" in BLUEPRINTS-LazyLoadingStatesAndPreloading.md (`GpuPiece`); "Put every
WebGPU crate behind one lazy piece that all scene pages share" (the same rule
for an application whose scene pages each show one full scene window, with a
waiting box of the window's height; this recipe is for small GPU parts that
decorate text pages and show nothing until they arrive).

### Put every WebGPU crate behind one lazy piece that all scene pages share

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/order_details.rs (a LazyLoader for one panel)

**When you want this.** A frontend with bundle splitting turns each route into its
own piece. If several routes show 3D scenes, the code they share - wgpu, the
Graphics crate, your engine - is code several pieces use, and where it lands
depends on how the shared chunks are grouped (the threshold, the limit, which
other pages reach any of it). Put all of it behind ONE `LazyLoader`: code
reached through a single piece is not shared, so the engine arrives once, as
one named piece, with the first scene the visitor opens; pages that show no
scene never download it, and the route pieces stay small.

**The shape.** `scene.rs` (outside the engine) declares a `SceneView` enum of what a page can
ask for, one `wasm_split::lazy_loader!` static whose function matches on it, and small
components (`LazyRideScene`, `LazyScene`) that pages use. The loader's function is the only
place that names the engine, so the engine and the WebGPU crates land in that piece.

**Code.**

```rust
// Pattern
use dioxus::prelude::*;

use crate::engine::{ExampleScene, PageLink, SceneLabels, SceneRequest};
use crate::gpu::GpuSlot;

/// What a page asks the scene piece to show.
#[derive(Clone, PartialEq)]
pub enum SceneView {
    Scene { request: SceneRequest, label: String, labels: SceneLabels, link: Option<PageLink> },
}

/// The loader of the scene piece: wgpu, the graphics crate and the engine live behind it.
static SCENE: wasm_split::LazyLoader<SceneView, Element> =
    wasm_split::lazy_loader!(extern "scene_piece" fn scene_view(view: SceneView) -> Element);

fn scene_view(view: SceneView) -> Element {
    match view {
        SceneView::Scene { request, label, labels, link } => rsx! {
            GpuSlot { labels: labels.clone(), link, ExampleScene { request, label, labels, link } }
        },
    }
}

/// The height of the scene window (repeated here: this file is outside the piece).
const WAITING_HEIGHT: &str = "h-[72svh] min-h-[24rem]";

#[component]
fn SceneLoader(view: SceneView, #[props(into)] waiting: String) -> Element {
    let loaded = use_resource(|| async { SCENE.load().await });
    match loaded() {
        Some(true) => match SCENE.call(view) {
            Ok(view) => view,
            Err(error) => rsx! { p { role: "alert", "The scene could not be shown: {error}" } },
        },
        _ => rsx! { div { class: "flex items-center justify-center {WAITING_HEIGHT}", "{waiting}" } },
    }
}

/// What a scene page puts in its body.
#[component]
pub fn LazyRideScene(#[props(into)] id: String, #[props(into)] label: String, labels: SceneLabels, link: PageLink, #[props(into)] waiting: String) -> Element {
    rsx! { SceneLoader { waiting, view: SceneView::Scene { request: SceneRequest { id }, label, labels, link: Some(link) } } }
}
```

The waiting box has the window's height, so the page does not jump when the
scene arrives. `call()` answers `Err(FailedToLoad)` only when it runs before
the piece has arrived, which this order of calls rules out. A piece that does
not download is never reported to the code: `load()` does not answer `false`,
it never answers, so the waiting box stays, the browser's console shows
"Failed to load wasm-split module", and only a reload of the page tries again.

**Watch for.**
- Do not `use` engine types in page modules except through the enum's fields (plain data);
  a page that calls an engine function pulls the engine into its own piece.
- The waiting state's height must match the scene window's; keep the class string in one
  constant on each side of the split and say so in a comment.
- On a page that lays its own loading overlay over the scene, render an empty box of the
  window's height while the piece downloads instead of a second spinner.

**See also.** "Keep every WebGPU crate in one lazily loaded piece" (the same
rule for small GPU parts that decorate text pages, asked for through a
`GpuView` enum and shown only once they arrive); "Hold the
piece's place at its final size while it downloads" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Serve many scenes of one kind
from one page component keyed by an id" in BLUEPRINTS-RoutingAndNavigation.md;
AGENT-README.txt, CODE SPLITTING.

### Put the section renderer every page uses behind one lazy loader the layout preloads

**When you want this.** A content site splits every route into its own piece, but
every page draws with the same large renderer (section layouts, openings, drawn
art). You want that renderer downloaded once, beside the first page's piece, not
waited for behind it, as one named piece you can measure, and you want each
route's piece to hold only that page's own arrangement.

**The shape.** One enum, `Block`, names everything the renderer can draw; each
variant carries the data it needs. One `wasm_split::LazyLoader<Block, Element>`
stands for a function that matches on the block and renders a component. The
layout calls `preload()` once, which starts `PARTS.load()` in a task as soon as the
layout is on screen. Pages render `Part { block: Block::... }`: once the piece is
there `PARTS.call(block)` returns the view at once; before that the component
suspends on the loader's resource, so the layout's `SuspenseBoundary` shows its
loading mark.

**Code.**

```rust
// Pattern
use dioxus::prelude::*;

use crate::generated::models::{ContentPage, ContentSection};

/// What the parts piece draws. Everything the loaded function reaches is in the piece.
#[derive(Clone, Debug, PartialEq)]
pub enum Block {
    Opening { page: ContentPage, opening: Opening },
    Sections { sections: Vec<ContentSection>, hint: Hint },
    Section { section: ContentSection, hint: Hint, variant: Variant },
    Picture { name: String, wide: bool, class: String, label: String },
}

/// The loader of the parts piece.
static PARTS: wasm_split::LazyLoader<Block, Element> =
    wasm_split::lazy_loader!(extern "site_widgets" fn parts_view(block: Block) -> Element);

/// The function the loader stands for.
fn parts_view(block: Block) -> Element {
    view::render(block)
}

/// Starts downloading the parts piece (the layout calls it once).
pub fn preload() {
    spawn(async {
        PARTS.load().await;
    });
}

/// One part of a page, drawn by the parts piece. Suspends until that piece has arrived.
#[component]
pub fn Part(block: Block) -> Element {
    let loader = use_resource(|| async { PARTS.load().await });
    if let Ok(view) = PARTS.call(block) {
        return view;
    }
    loader.suspend()?;
    rsx! {}
}
```

```rust
// Pattern
#[component]
pub fn SiteLayout() -> Element {
    use_hook(parts::preload);
    rsx! {
        main { id: "content", class: "flex-1", tabindex: "-1",
            SuspenseBoundary {
                fallback: move |_| rsx! { LoadingMark {} },
                Outlet::<Route> {}
            }
        }
    }
}
```

```rust
// Pattern
#[component]
pub fn AboutPage() -> Element {
    let Ok(page) = use_page("about".to_string())? else {
        return rsx! { Missing {} };
    };
    rsx! {
        TitleOf { page: page.clone() }
        Part { block: Block::Opening { page: page.clone(), opening: Opening::Heading } }
        Part { block: Block::Sections { sections: page.sections.clone(), hint: Hint::Standard } }
    }
}
```

**Watch for.**
- `lazy_loader!` takes exactly one argument, which is why the enum carries
  everything; it must derive `Clone` and `PartialEq` to be a component prop.
- `Part` tries `PARTS.call(block)` FIRST: once the piece is there it renders at
  once, with no frame of suspense on later pages. Before that, `call()`
  answers `Err(FailedToLoad)` and the component suspends.
- The download starts when `preload()`'s task first awaits `PARTS.load()`, so
  the layout's `use_hook` starts it on the first render.
- If the piece does not download, nothing tells the code: `load()` never
  answers, every page stays on the layout's loading mark, the browser's
  console shows "Failed to load wasm-split module", and only a reload of the
  page tries again.
- Code that several route pieces use would otherwise go once into a shared
  chunk (AGENT-README.txt, THE SHARED CHUNKS), fetched before the first piece
  that needs it. Code reached through a single piece is not shared and stays
  in that piece. The hand-made piece adds what the chunk does not give: the
  layout starts it at once, in parallel with the first route's piece instead
  of after it, and the size table names it.
- Keep the `Block` enum and the components outside the piece (in the module
  that declares the loader); everything `view::render` reaches is inside.
- A heavier piece (a GPU one) may be reached only through the parts piece: a lazy
  loader inside a lazily loaded piece is cut into a piece of its own.
- A route with a parameter (`/entries/:slug`) is one piece for all its pages.
- In a build without splitting the loader is ordinary code that is already
  loaded.

**See also.** "Render an optional lazily loaded part that never holds the page
back" in BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Print a size table of
every script, stylesheet and WebAssembly file after each build" in
BLUEPRINTS-DeploymentAndSize.md; AGENT-README.txt, CODE SPLITTING.

## Working on a split application and measuring it

### Work on a split application unsplit, then build it split to see the pieces

**When you want this.** Day-to-day work on a split application: hot reload
for the pages, and a real split build only when you want to check the pieces.

**The shape.** `serve` never splits; every split point is then ordinary code
that is already loaded, so the same source runs both ways. A Debug build of a
split application is split (and shrunk). The AGENT-README's advice for a
quick loop is one application, Debug, unsplit:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
  * In a build without splitting (ServeAsync, or WasmSplit off, Debug or
    Release) all of this is ordinary code that is already loaded: dx writes
    a stand-in loader (__wasm_split.js) that reports every split point as
    loaded and calls the main module's own copy of each piece, so the same
    frontend works split and unsplit. A split Debug build works too.
```

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
  * While working on one frontend application, build only that one
    (BuildAsync(name, ...)), in Debug, unsplit.
```

The sample's maintainer file gives the same split between `serve` and
`build`:

```text
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/MAINTAINER-README.txt
  serve     generate, then `dx serve` with hot reload for ONE application:
            no name for home, or sales, or admin, at http://localhost:8080
            (sales below /sales). Serving never splits the bundle (the
            pieces are ordinary code that is already loaded); use build or
            run to see the pieces. The frontend's API calls need the backend
            running.
```

**Watch for.**
- "Unsplit" while working means `serve`, or `WasmSplit` set off for the
  moment in the build program: a split Debug build still runs wasm-opt on the
  main file and every piece, which takes time.
- Loading states and failure paths of the split points cannot be seen under
  `serve` (nothing is downloaded); check them in a split build with the
  browser's network panel (see "Verify the split in the browser's network
  log" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).
- `serve` does not compress either; compressed pieces are a `build` matter.

**See also.** "Switch bundle splitting off from the build program's command
line to compare sizes".

### Switch bundle splitting off from the build program's command line to compare sizes

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs (one split and one unsplit application, fixed in the options)

**When you want this.** Every application is shipped split, but while working on
a split point you want to see what the same application weighs as one file,
built the same way, or to rule splitting out when something misbehaves. A
switch on the build program's command line does it without editing code.

**The shape.** `CreateOptions` takes a `split` flag and sets `WasmSplit` on
every application from it; `Main` passes `!args.Contains("--no-split")`. The
frontends' Cargo feature stays on, so the split points are then ordinary code
that is already loaded and the same frontend works both ways. The size table
then shows one .wasm per application instead of a main file, pieces and
chunks.

**Code.**

```csharp
// Pattern
public static PlatformFrontendOptions CreateOptions(string root, TextWriter output, bool split = true)
{
    PlatformFrontendOptions options = new PlatformFrontendOptions
    {
        BackendProjectPath = BackendProject(root),
        CrateMode = CrateMode.PlatformCratesOnly,
        Output = output,
    };
    options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Path.Combine(root, "frontends", "site"), WasmSplit = split });
    options.Applications.Add(new FrontendApplicationOptions { Name = "park", FrontendDirectory = Path.Combine(root, "frontends", "park"), WasmSplit = split });
    options.Applications.Add(new FrontendApplicationOptions { Name = "studio", FrontendDirectory = Path.Combine(root, "frontends", "studio"), WasmSplit = split });
    return options;
}
```

```csharp
// Pattern
PlatformFrontend frontend = new PlatformFrontend(CreateOptions(root, Console.Out, !args.Contains("--no-split")));
FrontendConfiguration configuration = args.Contains("--debug") ? FrontendConfiguration.Debug : FrontendConfiguration.Release;
```

The usage text says what the switch is for:

```text
build [name] [--debug] [--no-split]
                 generate, then build the three frontends (or only the one named:
                 site, park or studio) into the backend's frontend-built/
                 (--no-split: without bundle splitting, for development only)
```

**Watch for.**
- What ships is split: `--no-split` is for measuring and development only.
  Never leave a `--no-split` build in the backend's built folder. Download
  budget tests that assert each application is split make a forgotten
  `--no-split` build fail them.
- A split build is always shrunk by dx (Debug too) and an unsplit Debug build
  is not, so compare Release with Release.
- `serve` never splits whatever the options say; use `build` to see pieces.
- A `<param>` comment on `split` in `CreateOptions` ("False builds without
  bundle splitting: one .wasm file per application, to compare the sizes;
  the Cargo feature stays on") keeps the reason beside the switch.

**See also.** "Measure each application's size before and after a split" and
"Hold each application's downloads to budgets in a test" in
BLUEPRINTS-DeploymentAndSize.md; "Work on a split application unsplit, then
build it split to see the pieces"; AGENT-README.txt, CODE SPLITTING and
SHRINKING.

### Watch for what breaks when an application is split

**When you want this.** Before you turn splitting on, or when a split build
behaves differently from `serve`. These are the problems the samples'
comments, self-checks and the AGENT-README record.

**The shape.** A checklist, each item with where it is recorded:

- FORMATTING IN THE MAIN FILE. The splitter can take out of the main file a
  `format!` template the linker stored as the tail of a piece's constant;
  formatting then gives an empty string, and the REST client (which builds
  addresses with such a template) fails. The sample checks it in the page
  ("Prove in the page that splitting left the main file's text formatting
  whole" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md;
  MAINTAINER-README, CHECKING IN A BROWSER).
- THE LINT PER ROUTE. The router macro's per-route names give one
  `non_snake_case` warning per route; allow it in a module that holds the
  `Routable` enum and nothing else ("Make every route a lazily loaded piece
  and keep the lint quiet").
- `#[wasm_split]` takes `async` functions only and drops `pub` in the
  WebAssembly build: keep it private behind a public function.
- `lazy_loader!` takes EXACTLY ONE argument, and expands to code that names
  `wasm_split` by path:

```text
# From CodeBrix.WebPlatform/AGENT-README.txt
  * lazy_loader! takes a function of EXACTLY ONE argument (LazyLoader<Args,
    Ret>: one Args): pass several values as a tuple or a struct, and none as
    `()`. A function of no argument, or of two or more, does not compile.
  * lazy_loader! expands to code that names `wasm_split` by that path: a
    module without `use dioxus::prelude::*;` needs `use dioxus::wasm_split;`,
    or it fails with "cannot find module or crate `wasm_split`".
```

- ALL LAZY COMPONENTS SHARE ONE PIECE (`lazy`): the first one shown brings
  the code of every other.
- FILE NAMES MOVE with a change of a source file's length, and a build in
  another folder names everything differently (see "Keep a split
  application's file names stable between builds" in
  BLUEPRINTS-DeploymentAndSize.md).
- TOOL VERSIONS. "A split build fails when the dx program does not report its
  shared chunks: the FrontendBuilder package and the host-tools package of
  the machine ship together, at the same version."
- WASM-OPT IS REQUIRED, in Debug too (see "Check that wasm-opt is available
  before a split build starts" in BLUEPRINTS-DeploymentAndSize.md).
- NO SPLITTING UNDER `serve`: loading states and download failures are only
  seen in a built site.
- A PIECE THAT DOES NOT DOWNLOAD is never reported to the code: whatever waits
  for it waits for good (a route or lazy component stays on its fallback, a
  `LazyLoader`'s `load()` and a `#[wasm_split]` call never complete), the
  browser's console shows "Failed to load wasm-split module", and only a
  reload of the page tries again (see "Know what the visitor sees when a piece
  cannot be downloaded" in BLUEPRINTS-LazyLoadingStatesAndPreloading.md).
- What does NOT break: the Content-Security-Policy ("the pieces are
  WebAssembly from the same site, compiled under the 'wasm-unsafe-eval' the
  site needs anyway"), a named application's base path (pieces are fetched
  from `/<base path>/assets/...`), and the generated hub and REST clients.

**See also.** AGENT-README.txt, CODE SPLITTING (the bullet list after THE
SHARED CHUNKS, WHAT ELSE CHANGES, FILE NAMES AND THE BROWSER'S CACHE).
