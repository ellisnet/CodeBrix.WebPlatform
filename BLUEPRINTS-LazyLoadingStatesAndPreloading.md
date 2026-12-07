# CodeBrix.WebPlatform Blueprints: Lazy loading states, preloading and failure

These recipes cover what a split application does while its pieces are on the
way, and how to make that wait shorter or invisible. The first group is the
loading state itself: the layout kept on screen with a loading panel in the
page area while a route's piece downloads, a button whose first press
downloads a piece and then runs it, an optional part that shows nothing at all
until its piece has arrived, and a page that paints its text at once and only
later mounts a GPU canvas over a still picture. The next group tells the
visitor how far loading has come with an overlay that appears only after a
short delay and in full only once per visit (the stages it shows are reported
through one signal, in BLUEPRINTS-StateAndDataFlow.md).

Then what a visitor sees when a piece cannot be downloaded - no error reaches
the application's code, the waiting state stays, and only a reload of the
page tries again - with a box held at the piece's final size, and the ways to
download ahead of need: asking whether the browser has WebGPU before any GPU
piece is fetched, downloading the engine and the item it plays side by side,
fetching a piece when the first page settles, when an element comes into view
or when the pointer reaches it, and keeping the GPU context for the page's
life so the next item asks for nothing.

Reach for this file once an application is split (see
BLUEPRINTS-CodeSplittingAndLazyLoading.md) and a visitor can see it wait: a
spinner that flashes, a page that jumps when a piece arrives, a download that
fails, or an engine that starts downloading only when it is already
needed. Blocks introduced by `// Pattern` show a technique no application in
this repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Keep the layout on screen while a page's piece downloads](#keep-the-layout-on-screen-while-a-pages-piece-downloads)
- [Show the first, slower call of a split function as it happens](#show-the-first-slower-call-of-a-split-function-as-it-happens)
- [Render an optional lazily loaded part that never holds the page back](#render-an-optional-lazily-loaded-part-that-never-holds-the-page-back)
- [Keep the first paint fast on a page that later mounts a GPU canvas](#keep-the-first-paint-fast-on-a-page-that-later-mounts-a-gpu-canvas)
- [Show the loading overlay only after a short delay, and in full only once per visit](#show-the-loading-overlay-only-after-a-short-delay-and-in-full-only-once-per-visit)
- [Know what the visitor sees when a piece cannot be downloaded](#know-what-the-visitor-sees-when-a-piece-cannot-be-downloaded)
- [Hold the piece's place at its final size while it downloads](#hold-the-pieces-place-at-its-final-size-while-it-downloads)
- [Ask whether the browser has WebGPU before downloading a GPU piece](#ask-whether-the-browser-has-webgpu-before-downloading-a-gpu-piece)
- [Download the engine and the item's piece side by side](#download-the-engine-and-the-items-piece-side-by-side)
- [Download a piece ahead of need: when the first page settles, on view, on hover](#download-a-piece-ahead-of-need-when-the-first-page-settles-on-view-on-hover)
- [Keep the GPU context for the page's life so the next item asks for nothing](#keep-the-gpu-context-for-the-pages-life-so-the-next-item-asks-for-nothing)

## Related blueprints

- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - the split points, loaders and per-item pieces whose loading these recipes handle
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - the shared loading mark and frame around every application's pages
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - signals, resources and timers the loading states are built from
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - the WebGPU boundary and fallbacks once a GPU piece has arrived
- [BLUEPRINTS-AnimationPlayersAndFilms.md](BLUEPRINTS-AnimationPlayersAndFilms.md) - the player whose loading stages and still pictures these recipes show
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - caching the pieces so a second visit downloads nothing
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - loading and preloading topics no sample shows yet

---

## While a piece downloads

### Keep the layout on screen while a page's piece downloads

**When you want this.** In a split application the first visit to a page
suspends while its piece downloads. You want the header and navigation to stay
put and a loading panel to fill only the page area.

**The shape.** The layout component is part of the main file. It wraps
`Outlet::<Route>` in a `SuspenseBoundary` whose fallback is a loading component
of the application's own; the boundary catches the suspension of whichever
route piece is arriving.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
            main { id: "content", tabindex: "-1", class: "flex-1 focus:outline-none",
                div { class: "mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8",
                    // While the piece of the page being opened downloads, this boundary shows the
                    // loading panel; the header above never goes away.
                    SuspenseBoundary {
                        fallback: |_| rsx! { PageLoading {} },
                        Outlet::<Route> {}
                    }
                }
            }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/ui.rs
/// What the page area shows while a page's piece of WebAssembly is being downloaded: the
/// layout's `SuspenseBoundary` falls back to this.
#[component]
pub fn PageLoading() -> Element {
    rsx! {
        div { id: "loading", class: "space-y-6", role: "status", "aria-live": "polite",
            div { class: "flex items-center gap-3 text-sm font-medium text-emerald-800",
                Spinner { class: "size-5" }
                "Loading this page\u{2026}"
            }
            div { class: "grid gap-4 sm:grid-cols-2 lg:grid-cols-4", "aria-hidden": "true",
                StatSkeleton {}
                StatSkeleton {}
                StatSkeleton {}
                StatSkeleton {}
            }
            div { class: "{CARD} h-64 animate-pulse", "aria-hidden": "true" }
        }
    }
}
```

**Watch for.**
- The admin application is not split and its layout renders `Outlet::<Route>`
  with no boundary (`frontends/admin/src/layout.rs`); add the boundary only
  where something can suspend.
- A boundary around the whole `Router` also works, but then the layout goes
  away while a page loads.

**See also.** AGENT-README.txt, CODE SPLITTING (THE LOADING STATE).

### Show the first, slower call of a split function as it happens

**When you want this.** A button runs code that lives in its own piece. The
first press downloads the piece and then runs it; later presses run at once.
The visitor should see that something is happening, must not start a second
run meanwhile, and (in a demonstration) can be told which run downloaded.

**The shape.** The page keeps a small state enum in a signal, the button is
disabled and shows a spinner while the state is `Running`, the card body
shows a `role: "status"` line, and the finished state records the time taken
and whether this was the first run. The time comes from the browser's
`performance.now()` (the `Performance` web-sys feature, which the sales
Cargo.toml names and the home and admin crates do not). The click handler
itself is in "Split a heavy calculation into its own piece with #[wasm_split]"
in BLUEPRINTS-CodeSplittingAndLazyLoading.md.

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/reports.rs
const RUNS: u32 = 20_000;

/// Where the forecast is.
#[derive(Clone, Debug, PartialEq)]
enum ForecastState {
    NotRun,
    Running,
    Done { forecast: Forecast, millis: f64, first: bool },
}

fn now_ms() -> f64 {
    web_sys::window().and_then(|w| w.performance()).map(|p| p.now()).unwrap_or(0.0)
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/reports.rs
                actions: rsx! {
                    button {
                        id: "run-forecast",
                        r#type: "button",
                        class: BTN_PRIMARY,
                        disabled: state() == ForecastState::Running,
                        onclick: run,
                        if state() == ForecastState::Running {
                            Spinner { class: "size-4" }
                            "Running\u{2026}"
                        } else {
                            Icon { name: IconName::Bolt, class: "size-4" }
                            if runs_done() == 0 { "Run the forecast" } else { "Run it again" }
                        }
                    }
                },
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/reports.rs
                    ForecastState::Running => rsx! {
                        div { class: "flex items-center justify-center gap-3 px-6 py-12 text-sm text-gray-700", role: "status",
                            Spinner { class: "size-5 text-emerald-700" }
                            "Downloading and running the simulation\u{2026}"
                        }
                    },
```

The result says which run downloaded the piece:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/reports.rs
#[component]
fn ForecastTable(forecast: Forecast, millis: f64, first: bool) -> Element {
    let top = forecast.months.iter().map(|m| m.high).max().unwrap_or(1).max(1);
    let took = format!("{millis:.0}");
    rsx! {
        div { class: "flex flex-wrap items-center gap-x-8 gap-y-2 border-b border-gray-100 px-4 py-4 sm:px-6",
            div {
                p { class: "text-xs font-medium tracking-wide text-gray-600 uppercase", "Expected next year" }
                p { id: "forecast-total", class: "text-2xl font-bold text-gray-900 tabular-nums", "{money(forecast.expected_year)}" }
            }
            p { id: "forecast-note", class: "text-sm text-gray-600",
                if first {
                    "Downloaded the forecast piece and ran {thousands(forecast.runs as i64)} simulated years in {took} ms."
                } else {
                    "Ran {thousands(forecast.runs as i64)} simulated years in {took} ms; the piece was already here."
                }
            }
        }
```

**Watch for.**
- The handler returns at once when the state is already `Running`, and the
  button is `disabled` too: two first presses would otherwise both wait on the
  same download.
- `first` is computed from the run count, not from the download: the page
  cannot ask whether a `#[wasm_split]` piece is loaded. (A `LazyLoader` can be
  asked: its `load()` is ready at once after the first time.)
- The waiting text names both steps ("Downloading and running the
  simulation"): the visitor cannot tell them apart, and on a later run the
  same text covers the run alone.
- If the piece does not download, the call never returns and nothing reports
  it: the state stays `Running` and the button disabled until the page is
  reloaded (the browser's console shows "Failed to load wasm-split module").

### Render an optional lazily loaded part that never holds the page back

**When you want this.** Some parts of a page are not its text - a decoration, a
animated picture. They come from a lazily loaded piece, but the page must never show
a loading mark for them, and nothing should stand in their place until they are
there.

**The shape.** A second component beside the suspending one: it awaits the same
loader in a `use_resource` and renders nothing until the answer is `Some(true)`,
then calls the loader. A piece that never downloads leaves `load()` waiting,
so the part simply never appears. No `suspend()`, so no `SuspenseBoundary` is
involved.

**Code.**

```rust
// Pattern
/// A part drawn by the parts piece that the page never waits for: nothing until that piece
/// has arrived, then the part.
#[component]
pub fn OptionalPart(block: Block) -> Element {
    let loader = use_resource(|| async { PARTS.load().await });
    match loader() {
        Some(true) => PARTS.call(block).unwrap_or_else(|_| rsx! {}),
        _ => rsx! {},
    }
}
```

```rust
// Pattern
rsx! {
    div { class: "flex min-h-dvh flex-col",
        // ... the navigation bar, the main region with its SuspenseBoundary, the footer
        OptionalPart { block: Block::Ornaments { takes_part: decorated, page: current.clone() } }
    }
}
```

**Watch for.** Use the suspending form for anything that is the page's content and
this form for everything else; mixing them up either flashes the loading mark for
an ornament or lets a page appear without its text.

**See also.** "Put the section renderer every page uses behind one lazy loader
the layout preloads" in BLUEPRINTS-CodeSplittingAndLazyLoading.md (the `PARTS`
loader and the suspending `Part`).

### Keep the first paint fast on a page that later mounts a GPU canvas

**When you want this.** A content page opens with an animated 3D picture behind
its title. The title and the text must appear as fast as on any other page;
the picture is a bonus that arrives when it can, and goes away when nobody can
see it.

**The shape.** The page draws a still picture (inline SVG, part of the page)
in the canvas's place first. Three signals decide when the GPU part is even
asked for: `rendered`, set by the page's first `use_effect` (so the request
starts only after the text has been rendered); `in_view`, set by an
`onvisible` marker inside the opening; and the visitor's reduced-motion
setting, read once. The GPU part is rendered through a component that never
suspends (it shows nothing until its piece has arrived), and it sets a `shown`
signal on its first frame, at which point the page cross-fades the still
picture away.

**Code.**

```rust
// Pattern
#[component]
pub fn Home() -> Element {
    // Asked for after the first render, only while the opening is in view.
    let mut rendered = use_signal(|| false);
    use_effect(move || rendered.set(true));
    let mut in_view = use_signal(|| true);
    let shown = use_signal(|| false);
    let still = use_hook(reduced_motion);
    rsx! {
        section { class: "relative isolate overflow-hidden",
            div { class: "relative h-[80svh]",
                // The still picture, until the animated one is on screen.
                div { class: if shown() { "absolute inset-0 opacity-0 transition-opacity duration-1000" } else { "absolute inset-0 transition-opacity duration-1000" },
                    Part { block: Block::Picture { name: "opening".to_string(), wide: true, class: "absolute inset-0 size-full".to_string(), label: alt.clone() } }
                }
                // The animated picture: never waited for.
                div { class: "pointer-events-none absolute inset-0",
                    if rendered() && in_view() && !still {
                        OptionalPart { block: Block::AnimatedPicture { shown } }
                    }
                }
                // Marks whether the opening is in view.
                span {
                    class: "pointer-events-none absolute bottom-[20%] left-1/2 size-px",
                    "aria-hidden": "true",
                    onvisible: move |event: VisibleEvent| {
                        let visible = event.is_intersecting().unwrap_or(true);
                        if *in_view.peek() != visible {
                            in_view.set(visible);
                        }
                    },
                }
                h1 { id: "page-title", class: "relative", "{title}" }
            }
        }
        // ... the rest of the page
    }
}

/// True when the visitor asked for reduced motion.
pub fn reduced_motion() -> bool {
    web_sys::window()
        .and_then(|w| w.match_media("(prefers-reduced-motion: reduce)").ok().flatten())
        .is_some_and(|m| m.matches())
}
```

```rust
// Pattern
// Inside the GPU piece: the canvas tells the page when its first frame is up.
if let Some(mut links) = *self.links.borrow() {
    if !*links.shown.peek() {
        links.shown.set(true);
    }
}
```

**Watch for.**
- The canvas leaves the page when the opening scrolls out of view and comes
  back when it returns. Keep what is costly to make (models on the GPU,
  renderers, lights) in a `thread_local` for the page's life and hand it to the
  next canvas, so coming back costs a surface and a first frame.
- The canvas layer is `pointer-events-none`, `inert` and `aria-hidden`: the
  text over it stays selectable and readable.
- Reduced motion and no WebGPU both mean the piece is never asked for; the
  still picture is then the whole design, so it must stand on its own.
- `peek()` before `set()` avoids re-rendering the page on every visibility
  event.

**See also.** "Ask whether the browser has WebGPU before downloading a GPU
piece"; "Render an optional lazily loaded part that never holds the page back"
(`OptionalPart`); "Put the section renderer every page uses behind one lazy loader the
layout preloads" in BLUEPRINTS-CodeSplittingAndLazyLoading.md (`Part`).

## Telling the visitor how far loading has come

### Show the loading overlay only after a short delay, and in full only once per visit

**When you want this.** A loading animation that flashes for a tenth of a
second looks like a glitch. You want it to appear only when loading takes
longer than a moment, to be the full animation on the first item of a visit
(when the engine is downloading) and only a quiet mark afterwards (the engine
is there; only the item's piece and build remain), and to stay still under
reduced motion - all without timers in Rust.

**The shape.** The overlay is absolutely positioned over the empty frame, not
over the controls. Its classes start it at opacity 0 through Tailwind's
`starting:` variant (`@starting-style`) and give the opacity transition a
delay, so it becomes visible only after that delay and a fast load replaces
it before it shows. A `static AtomicBool` swapped in a `use_hook` tells the
first item of the visit from later ones. The stage line and the hairline come
from a load signal the lazily loaded player writes as it goes (see "Report a
lazily loaded player's real loading stages to the page through one signal" in
BLUEPRINTS-StateAndDataFlow.md).

**Code.**

```rust
// Pattern
use std::sync::atomic::{AtomicBool, Ordering};

/// Whether an item page has shown the full loading animation in this visit.
static FIRST_ITEM_SEEN: AtomicBool = AtomicBool::new(false);

#[component]
fn PreviewWithLoading(item: ItemText, words: PlayerWords, stage_lines: StageLines) -> Element {
    let first = use_hook(|| !FIRST_ITEM_SEEN.swap(true, Ordering::Relaxed));
    let load = use_signal(LoadStage::default);
    let line = match load() {
        LoadStage::Engine => stage_lines.engine.clone(),
        LoadStage::Item => stage_lines.item.clone(),
        LoadStage::Fonts => stage_lines.fonts.clone(),
        _ => stage_lines.building.clone(),
    };
    let done = load().done();
    rsx! {
        div { class: "relative",
            // ... the LazyEngine slot (or the empty frame), as before
            div {
                id: "item-loading",
                "data-stage": "{load():?}",
                class: "pointer-events-none absolute inset-x-0 top-0 z-10 aspect-video opacity-100 transition-opacity delay-[500ms] duration-500 starting:opacity-0 motion-reduce:duration-0",
                if first {
                    FullLoading { line, fraction: load().fraction(), done }
                } else if !done {
                    QuietLoadingMark { label: line }
                }
            }
        }
    }
}
```

**Watch for.**
- The delay lives in the stylesheet, so it works before any WebAssembly piece
  has arrived and needs no `sleep` in Rust.
- Write the classes as complete literals (`delay-[500ms]`,
  `starting:opacity-0`) so Tailwind finds them in the Rust source.
- The full animation can itself be CSS keyframes (a mark drawing itself on):
  it then plays while the engine piece is still downloading. Give it a
  `motion-reduce:` variant that shows it finished and still.
- `FullLoading` fades itself out on `done`; the quiet mark simply disappears.
- A piece that never downloads is not reported to the page: no error reaches
  the application's code, the load signal stays at its stage and the overlay
  stays up. The browser's console shows "Failed to load wasm-split module",
  and only a reload of the page tries the piece again (AGENT-README, CODE
  SPLITTING: A PIECE THAT DOES NOT DOWNLOAD). A time-out the page runs itself
  is the only way to show something else.
- An `AtomicBool` in a `static` is fine in single-threaded WebAssembly; it
  resets on a full page load, which is a new visit for this application
  (moving from another application of the site is a full page load).
- With reduced motion the overlay still waits out the delay, then appears
  without a fade (`motion-reduce:duration-0`) and with its animation still.
- Lay it over the frame only: the controls under the frame stay usable while
  the item loads.
- The `data-stage` attribute lets a browser check read the stage over time on
  a slowed network without any script in the page.

**See also.** "Report a lazily loaded player's real loading stages to the page
through one signal" in BLUEPRINTS-StateAndDataFlow.md; "Keep the layout on
screen while a page's piece downloads" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md
(the route-level loading state).

## When a piece cannot be downloaded

### Know what the visitor sees when a piece cannot be downloaded

**When you want this.** A split application downloads pieces on demand; on a
bad network, or when a file is missing from the server, a download can fail.
Before you design an error message for that case, know what the framework
does: nothing reaches your code, so a message that waits for the failure is
never shown.

**The shape.** A piece that does not download is not loaded for the rest of
that page load. The browser's console shows "Failed to load wasm-split
module", and whatever waits for the piece waits for good: a route or a
`#[component(lazy)]` stays on its `SuspenseBoundary` fallback, a
`LazyLoader`'s `load()` never completes (it does not answer `false`), and a
`#[wasm_split]` function's call never returns. The pages already loaded keep
working, and the piece is tried again only when the page is loaded again. So
the waiting state IS what the visitor sees: make it a calm, honest
placeholder of the part's final size ("Downloading the details panel...")
rather than a spinner that suggests something will happen by itself.

The sales application's order details slot has failure arms (`Some(false)`,
and `Err` from `call()`) that render this component. They do not run when the
download fails - `load()` never answers - and `call()` runs only after
`load()` has answered `true`, so it does not fail either. The component shows
the message the sample would give:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/order_details.rs
#[component]
fn LoadFailed(message: String) -> Element {
    rsx! {
        div { class: "{CARD} flex items-start gap-3 px-6 py-6 text-sm text-red-800", role: "alert",
            Icon { name: IconName::Alert, class: "size-5 text-red-700" }
            p { "{message} Reload the page to try again." }
        }
    }
}
```

**Watch for.**
- `call()` before the piece has arrived answers `Err(FailedToLoad)`; that is
  the only error a `LazyLoader` gives, and it means "not here yet", not "the
  download failed".
- A page that wants to say more than the waiting state has to run its own
  time-out; the framework gives it nothing to wait on. No sample does this.
- What a visitor needs then is a reload of the page: there is no retry of a
  piece within one page load.
- `role: "status"` for the waiting state ("Downloading the details
  panel..."): the same role the rest of the sample uses for progress.

**See also.** AGENT-README.txt, CODE SPLITTING (A PIECE THAT DOES NOT
DOWNLOAD); "Hold the piece's place at its final size while it downloads" (a
large piece, a box of the final height); "Load a panel's code on demand with a
LazyLoader" in BLUEPRINTS-CodeSplittingAndLazyLoading.md (the slot).

### Hold the piece's place at its final size while it downloads

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/lazy/order_details.rs (a loading state of the panel's place)

**When you want this.** A large lazily loaded part (a scene window most of the
screen high) appears in the middle of a page. While it downloads, the page
around it must not jump, and the waiting state should say plainly what is
happening - it is also all the visitor sees if the download never completes.

**The shape.** The component outside the piece renders a box of the piece's
final height until `load()` has answered - its height classes repeated outside
the piece, with a comment saying why. On a page that lays its own loading
overlay over the place, the box is empty; elsewhere it carries the loading
mark. A piece that does not download is never reported: `load()` does not
answer `false`, it never answers, so the box simply stays (the browser's
console shows "Failed to load wasm-split module", and only a reload of the
page tries again).

**Code.**

```rust
// Pattern
/// The height of the scene window while the scene piece downloads (the engine's
/// own height, repeated here because this file is outside the piece).
const WAITING_HEIGHT: &str = "h-[75svh] min-h-96";

#[component]
fn LazyView(view: SceneView, #[props(into)] waiting: String) -> Element {
    let loaded = use_resource(|| async { SCENE.load().await });
    let has_overlay = view.has_page_overlay();
    match loaded() {
        Some(true) => match SCENE.call(view) {
            Ok(view) => view,
            Err(error) => rsx! { p { role: "alert", "The scene could not be shown: {error}" } },
        },
        // Until the piece has arrived. The page's own loading animation lies over this space.
        _ if has_overlay => rsx! { div { class: "bg-neutral-950 {WAITING_HEIGHT}" } },
        _ => rsx! {
            div { class: "flex items-center justify-center {WAITING_HEIGHT}",
                LoadingMark { class: "min-h-0", label: waiting.clone(), line: waiting.clone() }
            }
        },
    }
}
```

**Watch for.**
- `call()` runs only after `load()` has answered `true`; before that it would
  answer `Err(FailedToLoad)` ("not here yet"), which is why the slot awaits
  `load()` first.
- A loading mark with `role: "status"` and `aria-live: "polite"` and a label
  for screen readers says the same thing quietly while it waits.
- Keep the waiting box and the engine's window on one constant if you can; if
  the constant must live inside the piece, repeat it and say so.

**See also.** "Know what the visitor sees when a piece cannot be downloaded";
"Put every WebGPU crate behind one lazy piece that all scene pages share" and "Load
a panel's code on demand with a LazyLoader" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md.

## Downloading ahead of need, and only where it can run

### Ask whether the browser has WebGPU before downloading a GPU piece

**When you want this.** A page offers an animated picture where WebGPU works and a
still picture (or nothing) where it does not. The GPU piece is the largest
download of the application; a browser that cannot use it should never fetch
it.

**The shape.** Before any GPU piece is loaded, the page asks
`codebrix_webplatform::browser::has_webgpu_adapter()` - `navigator.gpu` exists
AND `requestAdapter()` gives an adapter - through reflection, so the question
itself pulls in no WebGPU bindings. The answer is kept for the page's life.
The component that shows a part of the GPU piece renders nothing until both
the answer is yes and the piece has arrived; the page that offers a fallback
reads the same answer and shows the stills instead of `LazyEngine`.

**Code.**

```rust
// Pattern
use std::cell::Cell;

thread_local! {
    static HAS_WEBGPU: Cell<Option<bool>> = const { Cell::new(None) };
}

/// Asked once per page life.
pub async fn has_webgpu() -> bool {
    if let Some(known) = HAS_WEBGPU.with(Cell::get) {
        return known;
    }
    let answer = codebrix_webplatform::browser::has_webgpu_adapter().await;
    HAS_WEBGPU.with(|known| known.set(Some(answer)));
    answer
}

static GPU: wasm_split::LazyLoader<GpuView, Element> =
    wasm_split::lazy_loader!(extern "site_gpu" fn gpu_view(view: GpuView) -> Element);

/// `view`, once the piece has arrived; nothing until then, and nothing at all
/// (the piece is never downloaded) where the browser has no WebGPU.
#[component]
pub fn GpuPiece(view: GpuView) -> Element {
    let arrived = use_resource(|| async { has_webgpu().await && GPU.load().await });
    match arrived() {
        Some(true) => GPU.call(view).unwrap_or_else(|_| rsx! {}),
        _ => rsx! {},
    }
}
```

```rust
// Pattern
// A page with a fallback: `LazyEngine` only where WebGPU works.
#[component]
fn FilmPreview(film: FilmText) -> Element {
    let load = use_signal(LoadStage::default);
    let webgpu = use_resource(has_webgpu);
    if webgpu() == Some(false) || load() == LoadStage::NoGpu {
        return rsx! { FilmStills { film } };
    }
    rsx! {
        div { class: "relative",
            if webgpu() == Some(true) {
                LazyEngine { request: request_for(&film, load), class: "aspect-video w-full" }
            } else {
                div { class: "aspect-video w-full" }
            }
        }
    }
}
```

**Watch for.**
- `navigator.gpu` alone does not tell: a browser can have it and still give no
  adapter (Chrome on Linux without its WebGPU switches).
- Even with an adapter the device request can fail. Inside the piece the
  engine still uses `WebGpuBoundary` (or `GpuContext::request`) and reports
  "no GPU" back through a signal, so the page can switch to the stills.
- The stills list is fetched only on the fallback path: a browser with WebGPU
  never asks for it.
- The check covers only what the page can ask. A piece that does not download
  is never reported to the code: `GPU.load()` never answers, so `GpuPiece`
  stays empty and `LazyEngine` keeps its empty frame (the browser's console
  shows "Failed to load wasm-split module"); only a reload of the page tries
  again.
- Asking for an adapter takes a moment; render the frame's final shape while
  the answer is unknown (`webgpu()` is `None`).
- The WebGpu add-in's AGENT-README warns against probing before
  `GpuContext::request`, because the browser is then asked for an adapter
  twice (Chrome logs "No available adapters." for each request where it has
  none). Here the probe is the price of not downloading the piece: ask it once
  per page life, as the cache does. The adapter the probe gets is only looked
  at and dropped; the piece asks for its own device through `WebGpuBoundary`.

**See also.** "Download a piece ahead of need: when the first page settles, on
view, on hover" (the `prefetch` that asks the same question); "Keep every
WebGPU crate in one lazily loaded piece" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md (the `GPU` loader and `GpuView`);
"Show still pictures in the player's frame where there is no WebGPU" in
BLUEPRINTS-AnimationPlayersAndFilms.md (the page side of the same check).

### Download the engine and the item's piece side by side

**When you want this.** A page needs two pieces - the engine and the item it
plays (see "Put the whole GPU player behind one lazy loader" and "Give
every item a lazily loaded piece of its own and fetch it beside the player" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md). Downloading them one after the
other doubles the wait.

**The shape.** The loader's component starts the item's download in a `use_hook`
the moment it is first rendered, before it even awaits the engine. Inside the
engine piece, the root component starts its own slow work at the same moment -
the GPU request, the font downloads - and a `use_resource` that awaits the
item's `load()`; whichever finishes last decides when the player appears. The
item loader module offers `prefetch` (fire and forget), `load` (await, cached for the
page's life) and `build`.

**Code.**

```rust
// Pattern
// In the loader's component, before awaiting the engine.
{
    let film = request.film.clone();
    use_hook(move || crate::film_loaders::prefetch(film));
}
let loaded = use_resource(|| async { ENGINE.load().await });
```

```rust
// Pattern
// src/film_loaders.rs
/// Downloads the film's piece (once per page life; at once when it is here).
/// False without WebGPU or when there is no piece; a failed download never answers.
pub async fn load(film: String) -> bool {
    match loader(&film) {
        Some(lazy) if codebrix_webplatform::browser::has_webgpu_adapter().await => lazy.load().await,
        _ => false,
    }
}

/// Starts downloading the film's piece beside the engine's.
pub fn prefetch(film: String) {
    dioxus::prelude::spawn(async move {
        load(film).await;
    });
}
```

```rust
// Pattern
// Inside the engine piece: the GPU, the fonts and the film's piece at once.
#[component]
fn EngineRoot(request: FilmRequest) -> Element {
    let gpu = gpu::use_gpu();
    let fonts = fonts::use_fonts();
    let piece = {
        let film = request.film.clone();
        use_resource(move || film_loaders::load(film.clone()))
    };
    // ... report the stage, then show the player once all three are there
}
```

**Watch for.**
- A piece starts downloading when its `load()` is first AWAITED, not when
  `load()` is called: the prefetch's spawned task is what starts it.
- `load()` on a piece that is already downloading or downloaded does not
  download it again; calling it from the prefetch and again from the engine is
  how the engine waits for the same download. If that download fails, both
  wait for good: nothing reports it to the code, and only a reload of the page
  tries again.
- Start the prefetch only where the engine will run (`load` asks
  `has_webgpu_adapter()` first), or a browser that cannot play the item
  downloads it for nothing.

**See also.** "Ask whether the browser has WebGPU before downloading a GPU
piece"; "Give every item a lazily loaded piece of its own and fetch it beside
the player" in BLUEPRINTS-CodeSplittingAndLazyLoading.md (the item loader module's
`load` and `build`).

### Download a piece ahead of need: when the first page settles, on view, on hover

**When you want this.** A piece is not needed for the first page, but the
visitor will probably want it soon (a page-turn effect, a hover effect). If it
starts downloading only when wanted, the effect arrives late; if it is in the
first download, everyone pays for it.

**The shape.** Three triggers, cheapest first:

- IDLE: after the first page has settled (a few seconds after its first
  render, and only on the first page of the visit), call the piece's
  `prefetch()`, which downloads it only where the browser can use it.
- IN VIEW: a 1-pixel marker inside the element with `onvisible` asks for the
  piece when the element comes well into view (place the marker inside or
  below the element, so the trigger fires once it is really visible, not at
  the window's edge).
- POINTER: `onmouseenter` on the element asks for the same.

Every trigger goes through the same `load()`, so the piece is downloaded once
whichever comes first.

**Code.**

```rust
// Pattern
/// Downloads the GPU piece ahead of need, only where the browser has WebGPU.
pub fn prefetch() {
    spawn(async {
        if has_webgpu().await {
            GPU.load().await;
        }
    });
}

const PREFETCH_SECONDS: f64 = 4.0;

// In the layout's part, on each new page:
use_effect(use_reactive!(|(page, wanted)| {
    let _ = &page;
    if !wanted {
        return;
    }
    let first_page = remember_arrival(); // true only on the visit's first page
    spawn(async move {
        if first_page {
            codebrix_webplatform::browser::sleep_ms((PREFETCH_SECONDS * 1000.0) as i32).await;
            crate::lazy::prefetch();
        }
    });
}));
```

```rust
// Pattern
/// A place an effect may start from: tells the page when it comes into view or
/// the pointer comes onto it.
#[component]
pub fn Spot(#[props(into)] sentinel_class: String, children: Element) -> Element {
    rsx! {
        div { class: "relative", onmouseenter: move |_| ask_for_effect(),
            {children}
            span { class: "pointer-events-none absolute size-px {sentinel_class}", "aria-hidden": "true",
                onvisible: move |event: VisibleEvent| {
                    if let Ok(true) = event.is_intersecting() {
                        ask_for_effect();
                    }
                },
            }
        }
    }
}
```

**Watch for.**
- Gate the prefetch on everything that would keep the effect off - no WebGPU,
  reduced motion, a switch that turns the effects off - or it downloads code
  that will never run.
- Prefetch on the first page only: on later pages the piece is either there
  already or was never wanted.
- A piece starts downloading when its `load()` is first AWAITED, not when
  `load()` is called: that is why `prefetch()` awaits it inside a spawned
  task. Every later `load()` waits for that same download, or answers at once
  when it is done.
- A prefetch that fails is not reported either: the piece stays missing for
  the rest of the page load, and the part that needs it later waits on its
  placeholder for good (only a reload of the page tries again).
- The browser's IntersectionObserver is behind `onvisible`; no script of your
  own is needed for either trigger.

**See also.** "Put the section renderer every page uses behind one lazy loader
the layout preloads" in BLUEPRINTS-CodeSplittingAndLazyLoading.md (`preload`
from the layout: the always-needed case); "Ask whether the browser has WebGPU
before downloading a GPU piece" (`has_webgpu`).

### Keep the GPU context for the page's life so the next item asks for nothing

**When you want this.** A visitor moves from one item to the next inside the
same application (a route change, not a page load). The engine piece is
already loaded; asking the browser for a new adapter and device each time adds
a wait that has nothing to do with downloading.

**The shape.** Inside the engine piece, a `thread_local` holds the
`GpuContext` once the browser has given one. The engine's GPU hook returns the
kept context at once, or requests one and keeps it. The view helper shows the
empty frame while the answer is pending and, when there is no GPU, only the
crate's plain message for assistive technology (the page shows the stills in
the engine's place, told through the loading signal).

**Code.**

```rust
// Pattern
use std::cell::RefCell;

use codebrix_webgpu::{GpuContext, GpuUnavailable, WebGpuUnavailable};
use dioxus::prelude::*;

thread_local! {
    static CONTEXT: RefCell<Option<GpuContext>> = const { RefCell::new(None) };
}

/// The page's GPU: the kept context, or a new request.
pub fn use_gpu() -> Resource<Result<GpuContext, GpuUnavailable>> {
    use_resource(|| async {
        if let Some(context) = CONTEXT.with(|c| c.borrow().clone()) {
            return Ok(context);
        }
        let answer = GpuContext::request().await;
        if let Ok(context) = &answer {
            CONTEXT.with(|c| *c.borrow_mut() = Some(context.clone()));
        }
        answer
    })
}

pub fn gpu_view(gpu: &Resource<Result<GpuContext, GpuUnavailable>>, waiting: &str, view: impl FnOnce(GpuContext) -> Element) -> Element {
    match &*gpu.read() {
        None => rsx! { div { class: "{waiting}" } },
        // The crate's message, for assistive technology only (the component's own box
        // carries the id webgpu-unavailable and the role alert).
        Some(Err(reason)) => rsx! {
            div { class: "sr-only",
                WebGpuUnavailable { reason: reason.clone(), class: "", heading_class: "", text_class: "" }
            }
        },
        Some(Ok(context)) => view(context.clone()),
    }
}
```

**Watch for.**
- This is the engine's own request; a page that renders inside
  `WebGpuBoundary` gets the page's one context from `codebrix_webgpu::use_gpu()`
  instead. Use one or the other per application, not both.
- The same holds for anything costly the engine builds from files (fonts,
  models): fetch them once per page life and keep them beside the context.

**See also.** "Report a lazily loaded player's real loading stages to the page
through one signal" in BLUEPRINTS-StateAndDataFlow.md (the `NoGpu` end state).
