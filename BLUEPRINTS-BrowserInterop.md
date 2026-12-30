# CodeBrix.WebPlatform Blueprints: Browser interop

These recipes cover the places where a frontend application reaches the browser
directly from Rust, through the `web-sys`, `js-sys` and `wasm-bindgen` bindings,
without writing any JavaScript of its own and without generating any from text
at run time. The shared crate already offers the general helpers - the origin,
the page title, the local date and clock, navigation, sleeping and the query the
page was opened with (`codebrix_webplatform::browser`) - so an application's own
module holds only what is its own: the page language and base classes put on
`<html>` and `<body>`, the scroll lock behind a dialog, waiting for the next
animation frame, and console lines, the title and the WebAssembly memory size
for a run with no screen to read.

The later recipes work with what the page shows: starting something when an
element comes well into view, through Dioxus's `onvisible` and a one-pixel
sentinel; reading the reduced-motion preference through the same CSS variant
that styles the page; reading where page elements are each frame so a fixed
canvas can draw beside them; and showing a WebGPU canvas full screen at the
resolution it already draws at, with every style set through the element's
style object so a strict Content-Security-Policy allows it. Reach for this
file when the platform's crates do not already offer what you need from the
browser, and remember that every web-sys type you use must be switched on as a
feature in the frontend's Cargo.toml.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Put the page language and base classes on html and body from Rust](#put-the-page-language-and-base-classes-on-html-and-body-from-rust)
- [Give every page its own title through one small component](#give-every-page-its-own-title-through-one-small-component)
- [Lock the page behind a dialog from scrolling](#lock-the-page-behind-a-dialog-from-scrolling)
- [Wait for the next animation frame or a timer from Rust, with no JavaScript](#wait-for-the-next-animation-frame-or-a-timer-from-rust-with-no-javascript)
- [Write to the console and the title so a run without a screen can read it](#write-to-the-console-and-the-title-so-a-run-without-a-screen-can-read-it)
- [Report the size of the WebAssembly memory](#report-the-size-of-the-webassembly-memory)
- [Start work when an element comes well into view with onvisible and a sentinel](#start-work-when-an-element-comes-well-into-view-with-onvisible-and-a-sentinel)
- [Read prefers-reduced-motion from CSS through a probe element](#read-prefers-reduced-motion-from-css-through-a-probe-element)
- [Draw over page elements from a fixed full-window canvas by reading where they are each frame](#draw-over-page-elements-from-a-fixed-full-window-canvas-by-reading-where-they-are-each-frame)
- [Show a WebGPU canvas full screen at the resolution it already draws at](#show-a-webgpu-canvas-full-screen-at-the-resolution-it-already-draws-at)

## Related blueprints

- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the frontend's Cargo.toml, where the web-sys features are switched on
- [BLUEPRINTS-PrerenderedPages.md](BLUEPRINTS-PrerenderedPages.md) - when code may ask the browser on a page that arrived already drawn
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the signals these helpers set, and the registry that page elements cue effects through
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - the address the page was opened at, kept before the router rewrites it
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the Content-Security-Policy these recipes are written to respect
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - the WebGPU canvases these recipes draw over and show full screen
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - browser topics no sample shows yet, such as remembered preferences in the browser's storage

---

## The document and the page

### Put the page language and base classes on html and body from Rust

**When you want this.** The generated page has no `lang` attribute and no base
colours on `<body>`, and the application wants both (for screen readers, for
Tailwind's base background and text colour, and for smooth scrolling) without
editing the host page by hand or writing JavaScript.

**The shape.** A small `platform` module holds the browser facilities only
this application needs, written with the `web-sys` bindings. The root
component calls `prepare_document` once through `use_hook`. The general
browser helpers (origin, title, local date, navigation, sleeping) are in the
shared crate's `codebrix_webplatform::browser`; this module holds only what is
WorkSite's own.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/platform.rs
//! The browser facilities only this application needs, reached through the `web-sys` Rust
//! bindings: WorkSite's own classes on the document, and the scroll lock behind its dialogs. The
//! general ones (origin, page title, local date and clock, navigation, sleeping) are in the
//! platform's shared crate, `codebrix_webplatform::browser`. No JavaScript is written by this app,
//! and none is generated from text at run time.

fn document() -> Option<web_sys::Document> {
    web_sys::window()?.document()
}

/// Puts the page language on `<html>` and the base colours on `<body>` (the generated
/// `index.html` has neither).
pub fn prepare_document() {
    if let Some(document) = document() {
        if let Some(html) = document.document_element() {
            let _ = html.set_attribute("lang", "en");
            let _ = html.set_attribute("class", "h-full scroll-smooth bg-slate-50");
        }
        if let Some(body) = document.body() {
            body.set_class_name("h-full bg-slate-50 text-slate-900 antialiased");
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
    use_hook(platform::prepare_document);
```

The web-sys features this needs are named in the frontend's own `Cargo.toml`
(see "Write the frontend's Cargo.toml" in BLUEPRINTS-ProjectLayoutAndBuild.md).

**Watch for.**
- Every call returns an `Option` or a `Result` that is ignored on purpose: a
  missing element should not panic the page.
- On a site whose pages are prerendered, set the classes with
  `browser::set_document_classes(html, body)` of the shared crate instead: it
  writes them into the page the server sends ("Set the title, the classes and
  the head elements" in BLUEPRINTS-PrerenderedPages.md).

### Give every page its own title through one small component

**Also seen in.** every page under `samples/WorkSite/frontend/src/pages/`

**When you want this.** Each page should set the browser tab title, declared
in its own markup.

**The shape.** `PageTitle` calls the shared crate's `browser::set_title` while
rendering and renders nothing. Each page starts its markup with
`PageTitle { title: "Clients" }`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/ui.rs
/// Sets the browser tab title (through the platform's `browser::set_title`, which the site's
/// Content-Security-Policy allows). A component so each page can declare its title in its markup.
#[component]
pub fn PageTitle(title: String) -> Element {
    browser::set_title(&format!("{title} \u{00b7} WorkSite"));
    rsx! {}
}
```

**Watch for.** Do not use Dioxus's `document::Title`: it sets the title by
running script text, which the platform's Content-Security-Policy forbids; the
browser refuses it and the title never changes. `browser::set_title` writes
`document.title` only when it changes.

### Lock the page behind a dialog from scrolling

**When you want this.** A modal is open and the page behind it should not
scroll under the user's finger or wheel.

**The shape.** One function toggles Tailwind's `overflow-hidden` on `<body>`
through `classList.toggle(name, force)`. The modal component turns it on in
`use_hook` (on mount) and off in `use_drop` (on unmount), so the lock can
never outlive the dialog.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/platform.rs
/// Stops the page behind a dialog from scrolling while the dialog is open.
pub fn set_scroll_lock(locked: bool) {
    if let Some(body) = document().and_then(|d| d.body()) {
        let _ = body.class_list().toggle_with_force("overflow-hidden", locked);
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/modal.rs
    use_hook(|| platform::set_scroll_lock(true));
    use_drop(|| platform::set_scroll_lock(false));
```

**Watch for.** `DomTokenList` is one of the web-sys features the frontend's
`Cargo.toml` switches on for this.

## Frames, timers and diagnostics

### Wait for the next animation frame or a timer from Rust, with no JavaScript

**When you want this.** Async Rust code (a frame loop, a self-test step) must
wait for the browser's next animation frame and get its timestamp, or sleep a
number of milliseconds.

**The shape.** Wrap `requestAnimationFrame` or `setTimeout` in a
`js_sys::Promise` whose resolve function is the callback, and await it with
`JsFuture`. The animation-frame timestamp is on the `performance.now()`
scale, which is the scale the audio engine and the canvas host expect.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/web.rs
/// The page's window.
pub fn window() -> web_sys::Window {
    web_sys::window().expect("the frontend runs in a page")
}

/// performance.now(), in milliseconds.
pub fn now_ms() -> f64 {
    window().performance().map_or(0.0, |p| p.now())
}

/// Waits for the next animation frame and gives its timestamp (milliseconds, the performance.now() scale). While the
/// page is hidden the browser draws no frames, so this waits until it is visible again.
pub async fn next_frame() -> f64 {
    let promise = js_sys::Promise::new(&mut |resolve, _reject| {
        let _ = window().request_animation_frame(&resolve);
    });
    JsFuture::from(promise).await.ok().and_then(|v| v.as_f64()).unwrap_or_else(now_ms)
}

/// Waits `milliseconds` (a timer; it runs while the page is hidden, at the browser's slower pace).
pub async fn sleep_ms(milliseconds: f64) {
    let promise = js_sys::Promise::new(&mut |resolve, _reject| {
        let _ = window().set_timeout_with_callback_and_timeout_and_arguments_0(&resolve, milliseconds.max(0.0) as i32);
    });
    let _ = JsFuture::from(promise).await;
}
```

**Watch for.**
- While the page is hidden the browser draws no frames, so `next_frame`
  waits until the page is visible again; a timer still runs, at the browser's
  slower pace.
- The web-sys features used must be named in the frontend's Cargo.toml
  (`Window`, `Performance`).
- For a plain timer the shared crate offers
  `codebrix_webplatform::browser::sleep_ms(ms: i32)`, the same
  promise-wrapped `setTimeout`.

**See also.** "React once to each new page in the layout and stop the previous
page's timers" in BLUEPRINTS-RoutingAndNavigation.md; "Redraw a component
every frame from a frame-counter signal" in BLUEPRINTS-StateAndDataFlow.md.

### Write to the console and the title so a run without a screen can read it

**When you want this.** A self-test or diagnostic must report to a headless
browser driver that reads the console and the page title over the DevTools
protocol and runs no script in the page.

**The shape.** Two console helpers (log and error) through
`web_sys::console`, and a title setter that forwards to the shared crate's
`codebrix_webplatform::browser::set_title`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/web.rs
/// Writes a line to the browser's console.
pub fn console_log(text: &str) {
    web_sys::console::log_1(&JsValue::from_str(text));
}

/// Writes an error line to the browser's console.
pub fn console_error(text: &str) {
    web_sys::console::error_1(&JsValue::from_str(text));
}

/// Sets the page's title (the browser's debugging endpoint reports it).
pub fn set_title(text: &str) {
    codebrix_webplatform::browser::set_title(text);
}
```

**Watch for.**
- The title setter forwards to the shared crate's
  `codebrix_webplatform::browser::set_title`, which sets the title only when
  it changes; call that directly when you need no wrapper.
- `main` installs a panic hook that writes through `console_error`, so a
  panic reaches the same reader (see "Report a panic on the console and keep
  the start address before launching" in
  BLUEPRINTS-AppStructureAndStartup.md).

### Report the size of the WebAssembly memory

**When you want this.** A self-test or diagnostic wants to note how much
memory the application's WebAssembly instance holds.

**The shape.** `wasm_bindgen::memory()` cast to `js_sys::WebAssembly::Memory`;
its buffer's byte length in megabytes.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
/// The size of the application's WebAssembly memory, in megabytes.
pub fn wasm_memory_mb() -> f64 {
    use wasm_bindgen::JsCast;
    wasm_bindgen::memory().dyn_into::<js_sys::WebAssembly::Memory>().map_or(f64::NAN, |m| m.buffer().unchecked_into::<js_sys::ArrayBuffer>().byte_length() as f64 / 1_048_576.0)
}
```

## Visibility, element positions and preferences

### Start work when an element comes well into view with onvisible and a sentinel

**When you want this.** Something should start when a part of the page has come
into view - an animation over a figure, an ornament beside a heading - but
not the moment its top edge touches the window, and without any JavaScript of
your own.

**The shape.** Dioxus's own `onvisible` event (the browser's IntersectionObserver)
on a 1-pixel `span` placed with absolute-position classes inside or below the
part: the event fires when that sentinel enters the window, so the distance of
the sentinel from the part's edge says "how well in view". The handler reads
`event.is_intersecting()` and sets a signal with `peek()` first, so it writes only
on a change. The same sentinel with the opposite reading tells when a part has
left the window.

**Code.**

```rust
// Pattern
#[component]
fn ComesIntoView(children: Element) -> Element {
    let mut seen = use_signal(|| false);
    rsx! {
        div { class: "relative",
            {children}
            // A sentinel a fifth of the window below the part's bottom edge: the part is
            // well in view when it enters.
            span {
                class: "pointer-events-none absolute left-1/2 top-[calc(100%+20vh)] size-px",
                "aria-hidden": "true",
                onvisible: move |event: VisibleEvent| {
                    if event.is_intersecting().unwrap_or(false) && !*seen.peek() {
                        seen.set(true);
                    }
                },
            }
            if seen() {
                AnimatedPart {}
            }
        }
    }
}
```

```rust
// Pattern
// "Still in view?" for a part that should stop when the visitor scrolls past.
let mut in_view = use_signal(|| true);
rsx! {
    span {
        class: "pointer-events-none absolute bottom-[15%] left-1/2 size-px",
        "aria-hidden": "true",
        onvisible: move |event: VisibleEvent| {
            let visible = event.is_intersecting().unwrap_or(true);
            if *in_view.peek() != visible {
                in_view.set(visible);
            }
        },
    }
}
```

**Watch for.** `is_intersecting()` returns a `Result`; decide what an error means for you
(false for "start", true for "keep running"). A sentinel must not take space or
input: `size-px`, `pointer-events-none`, `aria-hidden`.

**See also.** "Let page elements ask for canvas effects through a page-wide
registry" in BLUEPRINTS-StateAndDataFlow.md (a sentinel that cues an effect);
"Read prefers-reduced-motion from CSS through a probe element" (another
hidden one-pixel element).

### Read prefers-reduced-motion from CSS through a probe element

**When you want this.** Rust code (a timer loop, an auto-advance) must know
whether the visitor asked for reduced motion, and you would rather let the
same `motion-reduce:` variant that styles the page decide than add a media
query feature to web-sys.

**The shape.** The component renders a hidden one-pixel span with
`hidden motion-reduce:block` and a unique id (a counter in `use_hook`). When
reduced motion is on, the span is displayed and has a width; the Rust check
reads the element by id and asks for `client_width() > 0`. The check runs each
time it is needed, so a change of the setting is followed.

**Code.**

```rust
// Pattern
use std::sync::atomic::{AtomicUsize, Ordering};

static NEXT_PROBE: AtomicUsize = AtomicUsize::new(0);

/// True when the page's reduced-motion probe `id` is displayed (prefers-reduced-motion).
fn reduced_motion(id: &str) -> bool {
    web_sys::window()
        .and_then(|w| w.document())
        .and_then(|d| d.get_element_by_id(id))
        .map(|e| e.client_width() > 0)
        .unwrap_or(false)
}

// in the component:
let probe = use_hook(|| format!("motion-probe-{}", NEXT_PROBE.fetch_add(1, Ordering::Relaxed)));
rsx! {
    span { id: "{probe}", class: "pointer-events-none absolute hidden size-px motion-reduce:block", "aria-hidden": "true" }
}
```

```toml
# Pattern
web-sys = { version = "...", features = ["Document", "Element", "Window"] }
```

**Watch for.**
- The probe needs a positioned parent (`absolute`) so it never moves the
  layout.
- Each instance needs its own id; two carousels on one page with a fixed id
  would read the first one's probe (harmless here, wrong for any probe that
  depends on its place).

### Draw over page elements from a fixed full-window canvas by reading where they are each frame

**When you want this.** An effect must stand exactly beside an HTML element - the
left margin of a heading, the end of its last line, the lower corner of a figure -
and follow it through scrolling, resizing and late font loads, without writing
anything to the page.

**The shape.** The canvas is fixed over the whole window, so the window's CSS
coordinates are the canvas's (times the frame's `pixel_ratio`). In the first
layer of each frame, the stage looks up each playing effect's element by id
(`get_element_by_id`) and reads `get_bounding_client_rect()`. For text it reads the
computed `line-height`, and a `Range` over the element's contents gives the line
boxes; the last non-empty one says where the text ends. An effect whose element
has left the document (`is_connected()` false: the page changed) or that never
started before its place left the window is dropped.

**Code.**

```rust
// Pattern
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Rect {
    pub left: f64,
    pub top: f64,
    pub width: f64,
    pub height: f64,
}

impl Rect {
    pub fn meets_window(&self, width: f64, height: f64) -> bool {
        self.left + self.width > 0.0 && self.top + self.height > 0.0 && self.left < width && self.top < height
    }
}

pub fn element(id: &str) -> Option<web_sys::Element> {
    web_sys::window().and_then(|w| w.document()).and_then(|d| d.get_element_by_id(id))
}

pub fn rect_of(element: &web_sys::Element) -> Rect {
    let r = element.get_bounding_client_rect();
    Rect { left: r.left(), top: r.top(), width: r.width(), height: r.height() }
}

/// The element's line height in CSS px (its computed line-height, or 1.2 x font-size).
pub fn line_height(element: &web_sys::Element) -> f64 {
    let Some(style) = web_sys::window().and_then(|w| w.get_computed_style(element).ok().flatten()) else {
        return 0.0;
    };
    let px = |name: &str| style.get_property_value(name).ok().and_then(|v| v.trim_end_matches("px").parse::<f64>().ok());
    px("line-height").or_else(|| px("font-size").map(|size| size * 1.2)).unwrap_or(0.0)
}

/// Where the last line of the element's text ends, from its top left: (x, y, height).
pub fn last_line_end(element: &web_sys::Element) -> Option<(f64, f64, f64)> {
    let document = web_sys::window()?.document()?;
    let range = document.create_range().ok()?;
    range.select_node_contents(element).ok()?;
    let rects = range.get_client_rects()?;
    let last = (0..rects.length()).rev().filter_map(|i| rects.item(i)).find(|r| r.width() > 0.5 && r.height() > 0.5)?;
    let origin = element.get_bounding_client_rect();
    Some((last.right() - origin.left(), last.top() - origin.top(), last.height()))
}
```

```rust
// Pattern
impl CanvasRenderer for FrameStart {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {}

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let info = frame.info;
        let ratio = info.pixel_ratio.max(0.1);
        // CSS px of the window: the canvas covers it exactly.
        self.stage.borrow_mut().begin_frame(info.time, info.width as f64 / ratio, info.height as f64 / ratio, ratio);
    }
}

// In Stage::begin_frame: effects of a page that has gone leave first.
self.plays.retain(|p| p.element.as_ref().is_none_or(|e| e.is_connected()));
for play in self.plays.iter_mut() {
    if let Some(element) = &play.element {
        play.rect = rect_of(element);
    }
}
```

**Watch for.** Web-sys needs `DomRect`, `DomRectList`, `Range`, `CssStyleDeclaration`
and `Element`. Nothing is written to the page, which keeps a strict
Content-Security-Policy (no inline style) happy. Drawing layers multiply every
CSS position by `pixel_ratio`; a placement function that decides "left margin or
after the last line, or nowhere" is pure and natively testable.

**See also.** "Let page elements ask for canvas effects through a page-wide
registry" (the element ids this reads) in BLUEPRINTS-StateAndDataFlow.md;
"Label 3D objects with page text that follows them" in
CodeBrix.WebPlatform.WebGpu's BLUEPRINTS-ScenesAndModels.md (the other
direction: page text placed over a 3D scene).

## Full screen

### Show a WebGPU canvas full screen at the resolution it already draws at

**When you want this.** A Full screen button (and the F key) for an animation
canvas. Letting the canvas grow to the screen makes the canvas host build a
much larger surface, so every frame costs more; you want the picture ZOOMED to
the screen while the surface keeps the size it has on the page, a close button
in the corner, Esc to leave, and nothing left behind when the visitor leaves
the page.

**The shape.** A plain module of web-sys calls. The canvas host sizes the
surface from the canvas's LAYOUT size (`clientWidth` and `clientHeight` times
the pixel ratio), which a CSS transform does not change. So `enter` first
fixes the canvas's width and height at its current laid-out size, then asks
for full screen on the frame AROUND the canvas. The frame's `onresize` calls
`fit`, which, while the frame is the full-screen element, sets a centred
`scale()` transform as large as the aspect allows, and otherwise gives the
canvas back to the layout. Every style goes through the element's style object,
never an inline style attribute, so a `style-src 'self'` Content-Security-Policy
allows it. The player calls `leave` in a `use_drop`.

**Code.**

```rust
// Pattern
//! Full screen for the player's frame: the canvas zoomed to the screen at the
//! resolution it already draws at.
use web_sys::wasm_bindgen::JsCast;
use web_sys::{Document, Element, HtmlElement};

pub const FRAME_ID: &str = "player-frame";
pub const CANVAS_ID: &str = "player-canvas";

fn document() -> Option<Document> {
    web_sys::window().and_then(|w| w.document())
}

fn html_element(document: &Document, id: &str) -> Option<HtmlElement> {
    document.get_element_by_id(id).and_then(|e| e.dyn_into::<HtmlElement>().ok())
}

/// True when the browser can show an element full screen (an iPhone's Safari cannot).
pub fn available() -> bool {
    document().map(|d| d.fullscreen_enabled()).unwrap_or(false)
}

/// True while the player's frame is the element shown full screen.
pub fn active() -> bool {
    let Some(document) = document() else { return false };
    document.fullscreen_element().map(|e: Element| e.id() == FRAME_ID).unwrap_or(false)
}

/// Fixes the canvas at the size it is laid out at.
fn freeze(canvas: &HtmlElement) {
    let rect = canvas.get_bounding_client_rect();
    let style = canvas.style();
    let _ = style.set_property("width", &format!("{}px", rect.width()));
    let _ = style.set_property("height", &format!("{}px", rect.height()));
}

/// Gives the canvas back to the page's layout.
fn release(canvas: &HtmlElement) {
    let style = canvas.style();
    for name in ["width", "height", "transform"] {
        let _ = style.remove_property(name);
    }
}

pub fn enter() {
    let Some(document) = document() else { return };
    let (Some(frame), Some(canvas)) = (html_element(&document, FRAME_ID), html_element(&document, CANVAS_ID)) else { return };
    freeze(&canvas);
    if frame.request_fullscreen().is_err() {
        release(&canvas);
        return;
    }
    let _ = canvas.focus();
}

pub fn leave() {
    if active() {
        if let Some(document) = document() {
            document.exit_fullscreen();
        }
    }
}

pub fn toggle() {
    if active() {
        leave();
    } else if available() {
        enter();
    }
}

/// Follows the frame's size (its `onresize`). Returns whether it is full screen.
pub fn fit() -> bool {
    let Some(document) = document() else { return false };
    let Some(canvas) = html_element(&document, CANVAS_ID) else { return false };
    if !active() {
        release(&canvas);
        return false;
    }
    let Some(frame) = html_element(&document, FRAME_ID) else { return false };
    // offsetWidth and offsetHeight are the layout size, untouched by the transform.
    let (width, height) = (canvas.offset_width() as f64, canvas.offset_height() as f64);
    if width > 0.0 && height > 0.0 {
        let scale = (frame.client_width() as f64 / width).min(frame.client_height() as f64 / height);
        let _ = canvas.style().set_property("transform", &format!("scale({scale:.4})"));
    }
    true
}
```

The player's markup: the frame with `onresize`, the canvas with the known id,
the close button only while full screen, the Full screen button only where the
browser can, and teardown on leaving the page:

```rust
// Pattern
let can_full_screen = use_hook(full_screen::available);
let mut is_full_screen = use_signal(|| false);
use_drop(full_screen::leave);
rsx! {
    div {
        id: full_screen::FRAME_ID,
        class: if is_full_screen() { "relative flex items-center justify-center overflow-hidden bg-black" } else { "relative" },
        onresize: move |_| {
            let full = full_screen::fit();
            if full != *is_full_screen.peek() {
                is_full_screen.set(full);
            }
        },
        WebGpuCanvas {
            context: context.clone(),
            layers: layers.clone(),
            clock: clock.clone(),
            id: full_screen::CANVAS_ID,
            label: "{request.label}",
            class: "block aspect-video w-full shrink-0 touch-none select-none",
        }
        if is_full_screen() {
            button {
                r#type: "button",
                class: "absolute right-4 top-4 z-10 p-3",
                aria_label: "{words.close_full_screen}",
                onclick: move |_| full_screen::leave(),
                "\u{00d7}"
            }
        }
    }
    if can_full_screen {
        button { r#type: "button", onclick: move |_| full_screen::enter(), "{words.full_screen}" }
    }
}
```

And the F key, in the canvas layer's `input`:

```rust
// Pattern
fn input(&mut self, input: &CanvasInput) {
    if let CanvasInput::KeyDown { key, .. } = input {
        match key.as_str() {
            " " => {
                self.clock.toggle();
            }
            "f" | "F" => full_screen::toggle(),
            _ => {}
        }
    }
}
```

The web-sys features this needs, in Cargo.toml (the project file is the
source of truth for the version):

```toml
# Pattern
web-sys = { version = "...", features = ["CssStyleDeclaration", "Document", "DomRect", "Element", "HtmlElement", "Window"] }
```

**Watch for.**
- Full screen needs a user gesture: call `enter` from a click handler or a key
  handler, never from an effect.
- Take the FRAME full screen, not the canvas: the close button lives in it, and
  the frame's letterbox background fills the bars.
- `offsetWidth`/`offsetHeight` give the layout size untouched by the
  transform; `getBoundingClientRect` would include the scale.
- Esc is the browser's own key and needs no code: the frame shrinks, `onresize`
  runs, and `fit` releases the canvas.
- Hide the Full screen button where `fullscreenEnabled` is false.

**See also.** "Size the canvas host with classes and describe its keys in its
label" in CodeBrix.WebPlatform.WebGpu's BLUEPRINTS-GpuSetupAndSurfaces.md; for
games, "Go fullscreen, lock the pointer, hide the cursor and keep the screen
awake from a key" in CodeBrix.WebPlatform.GameEngine's
BLUEPRINTS-ApplicationAndBuild-PagesAndPanes.md.
