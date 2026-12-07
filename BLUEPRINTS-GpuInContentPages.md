# CodeBrix.WebPlatform Blueprints: GPU pictures in content pages

These recipes cover GPU pictures inside ordinary pages - pages that are
mostly text and markup, where a canvas is one part among others. The first
group comes from the SoundAndPicture sample, whose pages put a canvas beside
sound: the pictures made only where WebGPU works, with a panel in their place
elsewhere; a canvas mounted with its layer and the page's shared clock; every
picture drawn as a small scene through one generic SpriteBatch layer; keyboard
and drag input taken by the layer; and a lost device or a failed draw noticed
instead of a canvas silently going blank.

The other two groups are decorations. A 3D centrepiece on a home page is asked
for only after the text is on screen and only while it is in view, keeps its
GPU resources for the page's life as it comes and goes, and a small model can
be drawn into a box of its own on a page-wide canvas. An animated drawing builds a
still picture line by line from the same geometry and timing module and hands
back to the still one when it ends, and short ornaments play on one page-wide
canvas that exists only while something plays.

Reach for this file when a page should gain a canvas without becoming a GPU
application, or when a decoration must never slow the page's text, never run
where motion is unwelcome, and never download GPU code a browser cannot use.
Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Show the pictures only where WebGPU works](#show-the-pictures-only-where-webgpu-works)
- [Put a WebGPU canvas on a page with its layer and clock](#put-a-webgpu-canvas-on-a-page-with-its-layer-and-clock)
- [Draw every picture as a scene through one SpriteBatch layer](#draw-every-picture-as-a-scene-through-one-spritebatch-layer)
- [Take keyboard and drag input in a canvas layer](#take-keyboard-and-drag-input-in-a-canvas-layer)
- [Notice a lost device and drawing errors in a layer](#notice-a-lost-device-and-drawing-errors-in-a-layer)
- [Show a 3D centrepiece only after the text is on screen and only while it is in view](#show-a-3d-centrepiece-only-after-the-text-is-on-screen-and-only-while-it-is-in-view)
- [Keep a canvas's GPU resources for the life of the page when the canvas comes and goes](#keep-a-canvass-gpu-resources-for-the-life-of-the-page-when-the-canvas-comes-and-goes)
- [Draw a small 3D model into a box of its own and lay it onto a page-wide canvas](#draw-a-small-3d-model-into-a-box-of-its-own-and-lay-it-onto-a-page-wide-canvas)
- [Share one geometry and timing module between a still SVG drawing and an animated GPU drawing](#share-one-geometry-and-timing-module-between-a-still-svg-drawing-and-an-animated-gpu-drawing)
- [Lay an animated GPU drawing over a still picture and hand back to the still one](#lay-an-animated-gpu-drawing-over-a-still-picture-and-hand-back-to-the-still-one)
- [Play short ornaments on one page-wide canvas that exists only while something plays](#play-short-ornaments-on-one-page-wide-canvas-that-exists-only-while-something-plays)

## Related blueprints

- [BLUEPRINTS-SoundAndPictureInStep.md](BLUEPRINTS-SoundAndPictureInStep.md) - the shared timeline the SoundAndPicture canvases are drawn from
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - when the page becomes a 3D application of its own
- [BLUEPRINTS-AnimationPlayersAndFilms.md](BLUEPRINTS-AnimationPlayersAndFilms.md) - when the animation is the content rather than a decoration
- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - the GPU piece these decorations ask for, and the WebGPU question asked first
- [BLUEPRINTS-BrowserInterop.md](BLUEPRINTS-BrowserInterop.md) - onvisible sentinels and a full-window canvas over page elements
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the page-wide registry through which page elements cue ornaments
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - motion in the theme and reduced motion respected

---

## A canvas on an ordinary page

### Show the pictures only where WebGPU works

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/main.rs`, `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/on_page.rs`

**When you want this.** Every page has canvases, but the rest of the page (and
here the sound) must work in a browser without WebGPU, with a message instead
of the pictures.

**The shape.** One `Pictures` component wraps its children in
`WebGpuBoundary` with a `fallback` closure that receives the reason
(`GpuUnavailable`) and shows a panel using `reason.advice()`. Inside the
boundary, a canvas component calls `codebrix_webgpu::use_gpu()` for the page's
GPU context.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/ui.rs
/// The canvases of a page: made only where WebGPU works; elsewhere a panel that says so (the sound still plays).
#[component]
pub fn Pictures(children: Element) -> Element {
    rsx! {
        WebGpuBoundary {
            fallback: |reason: codebrix_webgpu::GpuUnavailable| rsx! {
                div { id: "no-webgpu", class: "mt-4 rounded-lg bg-slate-900 p-4 text-sm text-amber-200 ring-1 ring-white/10",
                    "WebGPU is not available in this browser ({reason.advice()}), so the pictures are not drawn; the sound and the timeline work as without them."
                }
            },
            {children}
        }
    }
}
```

**Watch for.**
- `use_gpu()` panics outside a boundary: every component that calls it must
  be inside `Pictures`.
- The boundary shows nothing (never the fallback first) while the browser is
  still answering; give the space a fixed size if the page must not move.

**See also.** CodeBrix.WebPlatform.WebGpu AGENT-README, A PART OF THE PAGE
ONLY WHERE WEBGPU WORKS.

### Put a WebGPU canvas on a page with its layer and clock

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/text_scene.rs`

**When you want this.** A page shows one canvas drawn by one layer on a given
clock.

**The shape.** A component inside the WebGPU boundary takes the page's GPU
context with `use_gpu()`, makes its layer list ONCE with `use_hook`
(`CanvasLayers::single(RendererHandle::new(layer))`), and renders
`WebGpuCanvas` with the context, the layers, the clock (the shared one, or a
page's own), a clear colour, an `id`, an accessible `label` and the canvas
class.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/timeline.rs
#[component]
fn DialCanvas() -> Element {
    let site = use_site();
    let gpu = codebrix_webgpu::use_gpu();
    let report = use_hook(LayerReport::default);
    let layers = use_hook(|| CanvasLayers::single(RendererHandle::new(ShapeLayer::new(&gpu, DialScene::default(), report.clone()))));
    rsx! {
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clock: site.clock.clone(),
            clear_color: wgpu::Color { r: 0.004, g: 0.005, b: 0.01, a: 1.0 },
            id: "timeline-canvas",
            label: "A dial, a beat lamp and the place in the track, drawn from the canvas clock's frame.",
            class: CANVAS,
        }
    }
}
```

**Watch for.**
- Pass the clock explicitly: a canvas without one has a clock of its own,
  which the page's seeks (and the transport) never reach.
- Make the layers in `use_hook`, not in the component body, or a new layer
  is made on every render.

**See also.** "Show the pictures only where WebGPU works".

### Draw every picture as a scene through one SpriteBatch layer

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/text_layer.rs` (a SpriteBatch in a layer of its own)

**When you want this.** Several pages draw 2D shapes made in code (no image,
font or model files), and you want each page to write only what it draws,
not the batch, the render pass and the error handling.

**The shape.** A small `Scene` trait with two steps - `read` the frame (its
time, points, timeline, analysis) before the batch is opened, then `draw`
into the open batch in CSS pixels - and an optional `input`. One generic
`ShapeLayer<S: Scene>` implements the canvas host's `CanvasRenderer`: it
wraps the host's device in a `GraphicsContext`, makes its `SpriteBatch` in
`prepare`, and in `render` calls `read`, begins the graphics frame and a
render pass that LOADS what the host cleared, begins the batch with a
transform from CSS pixels to device pixels, calls `draw`, ends the batch, and
collects every error.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/paint.rs
/// A picture of one page, drawn every frame.
pub trait Scene {
    /// Reads what this frame's picture needs from the frame (its time, points, timeline, analysis), before the batch
    /// is opened (the frame is then still free to read).
    fn read(&mut self, frame: &CanvasFrame<'_>);

    /// Draws the picture into the open batch. `size` is the canvas's size in CSS pixels.
    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2);

    /// The canvas's pointer, wheel and key input (nothing by default).
    fn input(&mut self, _input: &CanvasInput) {}
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/paint.rs
/// A layer that draws a [`Scene`] with a SpriteBatch.
pub struct ShapeLayer<S: Scene> {
    graphics: GraphicsContext,
    batch: Option<SpriteBatch>,
    scene: S,
    report: LayerReport,
}

impl<S: Scene> ShapeLayer<S> {
    /// A layer drawing `scene` on the canvas host's device, reporting to `report`.
    pub fn new(gpu: &GpuContext, scene: S, report: LayerReport) -> ShapeLayer<S> {
        ShapeLayer { graphics: GraphicsContext::wrap_gpu_context(gpu), batch: None, scene, report }
    }
}

impl<S: Scene> CanvasRenderer for ShapeLayer<S> {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {
        match SpriteBatch::new(&self.graphics) {
            Ok(batch) => self.batch = Some(batch),
            Err(error) => self.report.error(error.to_string()),
        }
    }

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        if let Some(reason) = frame.context.lost_reason() {
            if !self.report.lost.replace(true) {
                let text = format!("the device was lost: {reason} (seen by a layer at its frame {}, {:.3} s after the page started)", *self.report.frames.borrow(), crate::web::now_ms() / 1000.0);
                crate::web::console_error(&text);
                self.report.error(text);
            }
        }
        self.scene.read(frame);
        let ratio = frame.info.pixel_ratio as f32;
        let size = Vec2::new(frame.info.width as f32 / ratio, frame.info.height as f32 / ratio);
        let graphics = self.graphics.clone();
        let mut failures = Vec::new();
        if let Some(batch) = self.batch.as_mut() {
            let mut graphics_frame = graphics.begin_canvas_frame(frame, None);
            // None: LOAD what the host cleared; a layer never clears.
            match graphics_frame.begin_render_pass(None, None) {
                Ok(mut pass) => {
                    let options = SpriteBatchBeginOptions { transform: Affine2::from_scale(Vec2::splat(ratio)), blend: BlendPreset::AlphaBlend };
                    if let Err(error) = batch.begin(&pass, options) {
                        failures.push(error.to_string());
                    }
                    self.scene.draw(batch, size);
                    if let Err(error) = batch.end(&mut pass) {
                        failures.push(error.to_string());
                    }
                }
                Err(error) => failures.push(error.to_string()),
            };
        }
        for error in failures {
            self.report.error(error);
        }
        for error in graphics.take_errors() {
            self.report.error(error.to_string());
        }
        *self.report.frames.borrow_mut() += 1;
    }

    fn input(&mut self, input: &CanvasInput) {
        self.scene.input(input);
    }
}
```

A page's scene reads only from its frame and draws with the batch:

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/timeline.rs
/// The picture: what it read from its frame.
#[derive(Default)]
struct DialScene {
    time: f64,
    timeline: Option<f64>,
    state: Option<TimelineState>,
}

impl Scene for DialScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        self.timeline = frame.timeline.map(|t| t.time);
        self.state = frame.timeline.map(|t| t.state);
    }
```

**Watch for.**
- Read the frame BEFORE opening the batch: the graphics frame borrows the
  canvas frame, and the frame is still free to read before that.
- `begin_render_pass(None, None)` loads what the host cleared; a layer never
  clears (the canvas's `clear_color` does).
- Draw in CSS pixels and let the batch's transform scale by the pixel ratio,
  so shapes keep their size on any display.
- Read `frame.info.time` rather than adding up deltas: the first frame, the
  frame after a seek and the frame after a resume have delta 0.

**See also.** "Notice a lost device and drawing errors in a layer";
CodeBrix.WebPlatform.WebGpu AGENT-README (the canvas host and the graphics
crate's SpriteBatch).

### Take keyboard and drag input in a canvas layer

**When you want this.** The user moves a camera in a canvas with the arrow
keys or W A S D and turns it with a drag, and the input belongs to the
picture, not to the page around it.

**The shape.** The canvas host hands each layer its input as `CanvasInput`
values; the sample's `Scene` trait passes them on, and the scene matches
`KeyDown { key, .. }` and `PointerMove { dx, pressed: true, .. }` and
changes its shared state.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/positional.rs
    /// Arrow keys (or W A S D) move and turn the camera; a drag to the side turns it.
    fn input(&mut self, input: &CanvasInput) {
        let mut world = self.world.borrow_mut();
        let [fx, fz] = world.forward();
        match input {
            CanvasInput::KeyDown { key, .. } => match key.as_str() {
                "ArrowUp" | "w" | "W" => {
                    world.camera[0] += fx * 0.5;
                    world.camera[1] += fz * 0.5;
                }
                "ArrowDown" | "s" | "S" => {
                    world.camera[0] -= fx * 0.5;
                    world.camera[1] -= fz * 0.5;
                }
                "ArrowLeft" | "a" | "A" => world.yaw -= 0.15,
                "ArrowRight" | "d" | "D" => world.yaw += 0.15,
                _ => {}
            },
            CanvasInput::PointerMove { dx, pressed: true, .. } => world.yaw += *dx * 0.01,
            _ => {}
        }
    }
```

**Watch for.**
- The canvas must have focus for key input: the page tells the user to click
  the canvas first, and the canvas class shows keyboard focus with
  `focus-visible:`.

**See also.** "Draw every picture as a scene through one SpriteBatch layer";
CodeBrix.WebPlatform.WebGpu AGENT-README (canvas input).

### Notice a lost device and drawing errors in a layer

**When you want this.** A page (or a self-test) must know when its GPU device
was lost or a draw failed, instead of a canvas silently going blank.

**The shape.** A cheap `Clone` report of shared counters - frames drawn, the
first few dozen error texts, a lost flag - that the layer writes and the page
reads. Each frame the layer checks `frame.context.lost_reason()` (logging it
once, with when it happened) and drains `graphics.take_errors()` after
drawing.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/paint.rs
/// What a layer reports to its page: frames drawn and the errors seen (the device's and the batch's).
#[derive(Clone, Default)]
pub struct LayerReport {
    /// Frames drawn.
    pub frames: Rc<RefCell<u64>>,
    /// Every error, as text (the first few dozen).
    pub errors: Rc<RefCell<Vec<String>>>,
    /// The device was seen lost.
    pub lost: Rc<std::cell::Cell<bool>>,
}

impl LayerReport {
    fn error(&self, text: String) {
        let mut errors = self.errors.borrow_mut();
        if errors.len() < 40 {
            errors.push(text);
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/paint.rs
    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        if let Some(reason) = frame.context.lost_reason() {
            if !self.report.lost.replace(true) {
                let text = format!("the device was lost: {reason} (seen by a layer at its frame {}, {:.3} s after the page started)", *self.report.frames.borrow(), crate::web::now_ms() / 1000.0);
                crate::web::console_error(&text);
                self.report.error(text);
            }
        }
```

**Watch for.**
- A headless browser without the right switches loses the WebGPU device at
  once; the self-test then reports a lost device (the sample's
  MAINTAINER-README.txt, A RUN WITHOUT A SCREEN).

**See also.** "Draw every picture as a scene through one SpriteBatch layer",
where the same check opens the layer's `render`.

## A 3D centrepiece

### Show a 3D centrepiece only after the text is on screen and only while it is in view

**When you want this.** A home page opens with a large drawn picture and, where the
browser can, a turning 3D model in front of it. The page's text must never wait
for the GPU piece, and a canvas the visitor has scrolled past should not keep
drawing.

**The shape.** Three signals in the page: `rendered` (set by a `use_effect`, so it
becomes true only after the first render has reached the screen), `in_view` (a
sentinel's `onvisible`), and `shown` (set by the GPU layer after its first drawn
frame). The canvas is asked for through `GpuPiece` - a component that renders
nothing until the lazily loaded GPU piece has arrived, and never suspends the
page - only when `rendered && in_view && !still`. The drawn picture stays underneath until `shown`
is true, then fades out with a CSS transition while the canvas fades in.

**Code.**

```rust
// Pattern
#[component]
pub fn Home() -> Element {
    let Ok(page) = use_page(String::new())? else {
        return rsx! { Missing {} };
    };
    let mut rendered = use_signal(|| false);
    use_effect(move || rendered.set(true));
    let mut in_view = use_signal(|| true);
    let shown = use_signal(|| false);
    let still = use_hook(reduced_motion);
    rsx! {
        section { class: "relative isolate overflow-hidden",
            div { class: "relative h-[min(40rem,80svh)]",
                div { class: if shown() { "absolute inset-0 opacity-0 transition-opacity duration-1000" } else { "absolute inset-0 transition-opacity duration-1000" },
                    StillPicture { class: "absolute inset-0 size-full", label: page.title.clone() }
                }
                div { class: "pointer-events-none absolute inset-x-0 bottom-0 h-3/4",
                    if rendered() && in_view() && !still {
                        GpuPiece { view: GpuView::Centrepiece { shown } }
                    }
                }
                span {
                    class: "pointer-events-none absolute bottom-12 left-1/2 size-px",
                    "aria-hidden": "true",
                    onvisible: move |event: VisibleEvent| {
                        let visible = event.is_intersecting().unwrap_or(true);
                        if *in_view.peek() != visible {
                            in_view.set(visible);
                        }
                    },
                }
                h1 { id: "page-title", class: "relative text-5xl", "{page.title}" }
            }
        }
    }
}
```

In the piece, the canvas fades itself in once the layer has drawn:

```rust
// Pattern
let fade = if shown() { "opacity-100" } else { "opacity-0" };
rsx! {
    div { class: "pointer-events-none size-full", inert: true, "aria-hidden": "true",
        WebGpuCanvas {
            context: engine.context.clone(),
            layers: engine.layers.clone(),
            clock: Some(engine.clock.clone()),
            transparent: true,
            class: "pointer-events-none block size-full transition-opacity duration-1000 motion-reduce:transition-none {fade}",
        }
    }
}
```

**Watch for.** Removing the canvas while scrolled past ends its frame loop; to make
coming back cheap, keep what was costly to build (next recipe). The heading is
drawn after the canvas in the markup, so it stays on top. Because the drawn
picture is the page's own and stays until `shown`, a GPU piece that never
arrives (no WebGPU, or a download that fails - which the code is never told
of) simply leaves the picture in place.

**See also.** "Keep a canvas's GPU resources for the life of the page when the
canvas comes and goes"; "Ask whether the browser has WebGPU before downloading
a GPU piece" in BLUEPRINTS-LazyLoadingStatesAndPreloading.md (what `GpuPiece`
does); "Start work when an element comes well into view with onvisible and a
sentinel" in BLUEPRINTS-BrowserInterop.md.

### Keep a canvas's GPU resources for the life of the page when the canvas comes and goes

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/page_cache.rs` (the fetched bytes only)

**When you want this.** A canvas is mounted and unmounted as the visitor scrolls or
as ornaments start and stop. Rebuilding the model on the GPU, the renderers, the
lighting and the clock each time would make every return slow.

**The shape.** An `Engine` struct holds the `GpuContext`, the `CanvasLayers`, the
`CanvasClock` and the shared state the layers read. It lives in a `thread_local!`
and is rebuilt only when the context is a different device (`GpuContext`
implements `PartialEq`). The model fetch runs as a `spawn_forever` task, so it is
not cancelled when the first canvas goes before the bytes arrive. Signals of the
CURRENT canvas's component are handed to the layers through an
`Rc<RefCell<Option<Links>>>` that the component fills on mount and empties in
`use_drop`, so a layer never writes to a dropped component's signal.

**Code.**

```rust
// Pattern
use std::cell::RefCell;
use std::rc::Rc;

use codebrix_webgpu::{use_gpu, CanvasClock, CanvasLayers, GpuContext, RendererHandle, WebGpuCanvas};
use codebrix_webgpu_graphics::GraphicsContext;
use dioxus::prelude::*;

#[derive(Clone, Copy)]
struct Links {
    shown: Signal<bool>,
}

#[derive(Clone)]
struct Engine {
    context: GpuContext,
    layers: CanvasLayers,
    clock: CanvasClock,
    links: Rc<RefCell<Option<Links>>>,
}

thread_local! {
    static ENGINE: RefCell<Option<Engine>> = const { RefCell::new(None) };
}

/// The engine for `context` (made on first use; made again only for another device).
fn engine(context: &GpuContext) -> Engine {
    if let Some(engine) = ENGINE.with(|e| e.borrow().clone()).filter(|e| e.context == *context) {
        return engine;
    }
    let graphics = GraphicsContext::wrap_gpu_context(context);
    let links: Rc<RefCell<Option<Links>>> = Rc::new(RefCell::new(None));
    let files = Rc::new(RefCell::new(None));
    {
        let files = files.clone();
        // A task of the page's root: it does not end when the canvas goes.
        dioxus::core::spawn_forever(async move {
            *files.borrow_mut() = Some(model_files::fetch("example_set", "example_model.gltf").await);
        });
    }
    let layer = ModelLayer { graphics, files, links: links.clone(), gpu: None };
    let layers = CanvasLayers::new(vec![RendererHandle::new(layer)]);
    let engine = Engine { context: context.clone(), layers, clock: CanvasClock::new(), links };
    ENGINE.with(|e| *e.borrow_mut() = Some(engine.clone()));
    engine
}

#[component]
fn CentrepieceCanvas(shown: Signal<bool>) -> Element {
    let context = use_gpu();
    let engine = use_hook(|| {
        let engine = engine(&context);
        *engine.links.borrow_mut() = Some(Links { shown });
        engine
    });
    let links = engine.links.clone();
    use_drop(move || *links.borrow_mut() = None);
    rsx! {
        WebGpuCanvas { context: engine.context.clone(), layers: engine.layers.clone(), clock: Some(engine.clock.clone()), transparent: true, class: "block size-full" }
    }
}
```

The layer builds its GPU objects lazily on its first frame after the bytes
arrived, and tells the page through the links:

```rust
// Pattern
impl CanvasRenderer for ModelLayer {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {}

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        if self.gpu.is_none() {
            self.gpu = match &*self.files.borrow() {
                Some(Ok(files)) => Some(self.create_gpu(files)),
                Some(Err(error)) => Some(Err(error.clone())),
                None => None,
            };
        }
        let Some(Ok(gpu)) = self.gpu.as_mut() else { return };
        // ... draw with gpu at frame.info.time
        if let Some(mut links) = *self.links.borrow() {
            if !*links.shown.peek() {
                links.shown.set(true);
            }
        }
    }
}
```

**Watch for.** The add-in's AGENT-README says `context`, `layers` and
`transparent` are taken when the canvas element is mounted and `clock` at the
component's first render; handing the same kept handles to each new canvas is
what lets the new surface pick up where the last one stopped. Keeping GPU
objects for the page's life suits one small model that comes and goes with
scrolling; for whole scenes a visitor moves between, keep only the bytes.

**See also.** "Let a scene's GPU objects and tasks end with its component while
the bytes stay" in BLUEPRINTS-Building3DApplications.md (the
opposite choice, for scene pages).

### Draw a small 3D model into a box of its own and lay it onto a page-wide canvas

**When you want this.** A page-wide transparent canvas carries mostly 2D effects,
and now and then a small 3D model beside one element. Rendering the 3D scene at
the window's size would cost GPU time for the whole window.

**The shape.** The 3D layer keeps an HDR target (`create_headless_target_with_samples`,
`Rgba16Float`, depth, 4 samples) and an 8-bit render texture, both the size of
the model's box in device pixels, made again only when that size changes. Each
frame: draw the model into the HDR target cleared to transparent; tone map it
with `preserve_alpha` into the render texture (`ToneMapper::apply`); then, in a
pass on the canvas that loads what is there, a `SpriteBatch` with
`BlendPreset::PremultipliedAlpha` draws the texture at the box, tinted by the
fade. A small soft-shadow texture made with `create_texture_from_rgba` is drawn
first, under the model's foot.

**Code.**

```rust
// Pattern
use codebrix_webgpu::{wgpu, CanvasFrame, CanvasRenderer, CanvasTarget, GpuContext};
use codebrix_webgpu_graphics::{BlendPreset, Color4, GraphicsException, HeadlessTargetOptions, RectangleF, RenderPassOptions, RenderTextureOptions, SpriteBatchBeginOptions, ToneMapOperator};

fn create_gpu(&self) -> Result<Gpu, GraphicsException> {
    let models = self.graphics.create_model_renderer()?;
    let mut tone = self.graphics.create_tone_mapper()?;
    tone.operator = ToneMapOperator::KhronosPbrNeutral;
    tone.preserve_alpha = true;
    let sprites = self.graphics.create_sprite_batch()?;
    // ... the model instance and its SceneLighting
    Ok(Gpu { models, tone, sprites, view: None, /* ... */ })
}

fn draw_box(&mut self, frame: &mut CanvasFrame<'_>, place: Rect, ratio: f64, alpha: f32) -> Result<(), GraphicsException> {
    let gpu = self.gpu.as_mut().unwrap();
    let (w, h) = (((place.width * ratio).round() as u32).max(1), ((place.height * ratio).round() as u32).max(1));
    if gpu.view.as_ref().is_none_or(|(vw, vh, _, _)| *vw != w || *vh != h) {
        let hdr = self.graphics.create_headless_target_with_samples(w, h, HeadlessTargetOptions { format: wgpu::TextureFormat::Rgba16Float, with_depth: true, depth_format: wgpu::TextureFormat::Depth24Plus }, 4)?;
        let picture = self.graphics.create_render_texture(w, h, RenderTextureOptions { format: wgpu::TextureFormat::Rgba8UnormSrgb, label: Some("box picture".to_string()) })?;
        gpu.view = Some((w, h, hdr, picture));
    }
    let Some((_, _, hdr, picture)) = gpu.view.as_ref() else { return Ok(()) };
    let mut graphics_frame = self.graphics.begin_canvas_frame(frame, None);
    {
        let options = RenderPassOptions { label: Some("box scene".to_string()), ..RenderPassOptions::default() };
        let mut pass = graphics_frame.begin_render_pass_with_options(Some(&hdr.view()), Some(Color4::TRANSPARENT), Some(1.0), &options)?;
        gpu.models.begin(&pass, &gpu.camera, Some(&gpu.lighting))?;
        gpu.models.draw(&gpu.instance)?;
        gpu.models.end(&mut pass)?;
    }
    gpu.tone.apply(&mut graphics_frame, hdr.color(), &picture.as_render_target())?;
    let options = RenderPassOptions { label: Some("box onto the page".to_string()), ..RenderPassOptions::default() };
    let mut pass = graphics_frame.begin_render_pass_with_options(None, None, None, &options)?;
    gpu.sprites.begin(&pass, SpriteBatchBeginOptions { blend: BlendPreset::PremultipliedAlpha, ..SpriteBatchBeginOptions::default() })?;
    let destination = RectangleF::new((place.left * ratio) as f32, (place.top * ratio) as f32, w as f32, h as f32);
    // A premultiplied tint fades the whole picture.
    gpu.sprites.draw(picture, destination, Color4::new(alpha, alpha, alpha, alpha));
    gpu.sprites.end(&mut pass)?;
    Ok(())
}
```

After drawing, collect what the device reported:

```rust
// Pattern
for error in self.graphics.take_errors() {
    self.stage.borrow_mut().report(error.to_string());
}
```

**Watch for.** The tint is premultiplied: to fade, scale all four channels. A pass
with `None` for its target draws on the canvas's own view and loads what earlier
layers drew. Skip the whole layer when the box is outside the window or fully
faded.

**See also.** "Play short ornaments on one page-wide canvas that exists only while
something plays"; "Draw 3D models on a frameless, transparent canvas over the
page's own content" in the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-ScenesAndModels.md), the whole-canvas form.

## Animated drawings and ornaments

### Share one geometry and timing module between a still SVG drawing and an animated GPU drawing

**When you want this.** A picture is shown two ways: as a finished still (inline
SVG, for a browser without WebGPU or a visitor who asks for reduced motion) and
as an animated drawing on a WebGPU canvas that builds the same picture over some
seconds. Where the animated one ends, the still must begin, line for line.

**The shape.** One module in the shared crate holds the geometry and the
timing as pure functions: where everything sits in a frame (a `Layout` built
from width and height), how many lines are drawn by a given moment, and the
second at which the animated drawing is finished. The drawing module of the
shared crate builds the still's shapes from those functions, with a function
that takes an `end` index so the still passes "all" and the animated drawing
passes "landed so far". The GPU drawing in the frontend's lazy piece calls the
same functions each frame and clamps its time at the finished second. Native
tests pin the timing.

**Code.**

```rust
// Pattern
// shared/src/orbit_pattern.rs
/// The number of lines in the finished pattern.
pub const LINE_COUNT: usize = 600;
/// When the animated drawing draws (seconds).
pub const INTRO_SECONDS: f64 = 0.8;
pub const DRAW_END_SECONDS: f64 = 20.0;
pub const SETTLE_SECONDS: f64 = 0.5;
/// When the animated drawing is finished (it is then the still drawing exactly).
pub const FINISHED_SECONDS: f64 = DRAW_END_SECONDS + SETTLE_SECONDS;

/// How far along the pattern is at `seconds` of the animated drawing (0 to 1).
pub fn progress_at(seconds: f64) -> f64 {
    ((seconds - INTRO_SECONDS) / (DRAW_END_SECONDS - INTRO_SECONDS)).clamp(0.0, 1.0)
}

/// The number of lines drawn by `progress`.
pub fn lines_by(progress: f64) -> usize {
    ((progress * (LINE_COUNT - 1) as f64 + 1e-9).floor() as usize + 1).min(LINE_COUNT)
}

/// Where everything sits in a frame `w` x `h`.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Layout {
    pub centre: (f64, f64),
    pub radius: f64,
}

impl Layout {
    pub fn new(w: f64, h: f64) -> Layout {
        let radius = w.min(h) * 0.4;
        Layout { centre: (w * 0.5, h * 0.5), radius }
    }

    /// Line `k`: its two ends.
    pub fn line(&self, k: usize) -> ((f64, f64), (f64, f64)) {
        // ... the pattern's formula
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_animated_drawing_ends_on_the_last_line() {
        assert_eq!(lines_by(progress_at(0.0)), 1);
        assert_eq!(lines_by(progress_at(DRAW_END_SECONDS)), LINE_COUNT);
    }
}
```

```rust
// Pattern
// shared/src/art/orbit_pattern.rs: the still's lines up to (not including) `end`
pub fn lines(f: Frame, end: usize) -> Shape {
    let layout = orbit_pattern::Layout::new(f.w, f.h);
    let mut path = PathData::new();
    for k in 0..end.min(orbit_pattern::LINE_COUNT) {
        let ((ax, ay), (bx, by)) = layout.line(k);
        path = path.move_to(ax, ay).line_to(bx, by);
    }
    Shape::hairline(path.done(), palette::ACCENT.hex, 0.2)
}

/// The finished still.
pub fn finished(f: Frame) -> Drawing {
    let mut d = Drawing::new(f);
    d.push(lines(f, orbit_pattern::LINE_COUNT));
    d
}
```

```rust
// Pattern
// frontend/src/gpu/orbit.rs (inside the WebGPU piece): each frame
let seconds = time.min(orbit_pattern::FINISHED_SECONDS);
let landed = orbit_pattern::lines_by(orbit_pattern::progress_at(seconds));
let shape = art::orbit_pattern::lines(Frame { w: width, h: height }, landed);
// ... draw `shape` into the frame's drawing session
```

**Watch for.**
- Both drawings must use the same frame (width and height): a `Layout` from a
  different frame puts every line elsewhere.
- Stop the canvas's work once the animated drawing has passed its finished
  second; from then on it is the still.

**See also.** "Lay an animated GPU drawing over a still picture and hand back to
the still one" (the page side); "Organise vector illustrations as code: a data
model, primitives, scenes and a key registry" in BLUEPRINTS-ComponentsAndForms.md.

### Lay an animated GPU drawing over a still picture and hand back to the still one

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/on_page.rs` (the frameless transparent canvas alone)

**When you want this.** An ordinary page shows a drawn picture (inline SVG). Where the
browser has WebGPU and the visitor allows motion, the same picture should draw
itself once when it comes into view, and then the canvas should go, leaving the
still picture - which is exactly where the animation ends.

**The shape.** The still picture is always rendered. Over it, inside the same
positioned box, a small component checks reduced motion, waits for a sentinel's
`onvisible`, then shows `GpuPiece { view: GpuView::AnimatedDrawing { finished } }`
until the piece sets `finished`. In the piece, a `WebGpuBoundary` with an empty
fallback holds a transparent `WebGpuCanvas` whose one layer is an
`AnimationLayer` that redraws a `DrawingSession` from the frame's time, clamped
to the drawing's end; when time passes the end it sets `finished`.

**Code.**

```rust
// Pattern
#[component]
fn AnimatedOverlay() -> Element {
    let mut seen = use_signal(|| false);
    let finished = use_signal(|| false);
    let still = use_hook(reduced_motion);
    if still {
        return rsx! {};
    }
    rsx! {
        if seen() && !finished() {
            div { class: "pointer-events-none absolute inset-0", "aria-hidden": "true",
                GpuPiece { view: GpuView::AnimatedDrawing { finished } }
            }
        }
        span {
            class: "pointer-events-none absolute top-1/2 left-1/2 size-px",
            "aria-hidden": "true",
            onvisible: move |event: VisibleEvent| {
                if event.is_intersecting().unwrap_or(false) && !*seen.peek() {
                    seen.set(true);
                }
            },
        }
    }
}
```

```rust
// Pattern
use codebrix_webgpu::{use_gpu, CanvasClock, CanvasLayers, GpuContext, RendererHandle, WebGpuBoundary, WebGpuCanvas};
use codebrix_webgpu_animation::rendering::AnimationLayer;
use codebrix_webgpu_animation::{DrawingSession, DrawingSessionOptions};

const FINISHED_SECONDS: f64 = 12.0;

#[component]
pub fn AnimatedDrawing(finished: Signal<bool>) -> Element {
    rsx! {
        WebGpuBoundary {
            fallback: move |_| rsx! {},
            AnimatedCanvas { finished }
        }
    }
}

#[component]
fn AnimatedCanvas(finished: Signal<bool>) -> Element {
    let context: GpuContext = use_gpu();
    let layers = use_hook(|| {
        let mut finished = finished;
        let layer = AnimationLayer::new(move |frame, scene| {
            let (width, height, time) = (frame.info.width, frame.info.height, frame.info.time);
            let mut session = DrawingSession::new(DrawingSessionOptions { calibration_size: (width, height), layer_opacity: 255, ..Default::default() });
            // The drawing at `time`, a pure function of it, held at its last frame.
            draw_example(&mut session, width as f64, height as f64, time.min(FINISHED_SECONDS));
            session.render(scene, width, height);
            if time >= FINISHED_SECONDS + 0.25 && !*finished.peek() {
                finished.set(true);
            }
        });
        CanvasLayers::new(vec![RendererHandle::new(layer)])
    });
    let clock = use_hook(CanvasClock::new);
    rsx! {
        div { class: "pointer-events-none absolute inset-0", inert: true, "aria-hidden": "true",
            WebGpuCanvas { context, layers, clock: Some(clock), transparent: true, class: "pointer-events-none block size-full" }
        }
    }
}
```

**Watch for.** The still picture and the animated one must be drawn from the same
geometry in the same frame, or the hand-back jumps. Without WebGPU the piece is
never downloaded and the still picture stays alone; a piece that fails to
download (the code is never told) leaves it alone in the same way; with
reduced motion nothing is asked for. The add-in also offers `interactive: false` on `WebGpuCanvas` (no
focus, no input listeners, `pointer-events: none`) for exactly such an ornament;
the `inert` wrapper keeps it out of the keyboard order either way.

**See also.** "Share one geometry and timing module between a still SVG drawing
and an animated GPU drawing" (how the two stay line for line the same); "Start work
when an element comes well into view with onvisible and a sentinel" in
BLUEPRINTS-BrowserInterop.md; "Leave motion out for visitors who ask for reduced
motion" in BLUEPRINTS-ComponentsAndForms.md; "Float an animation on the web page
through a frameless transparent canvas" in the CodeBrix.WebPlatform.WebGpu
blueprints (BLUEPRINTS-Animation-WipesBlendsAndLooks.md).

### Play short ornaments on one page-wide canvas that exists only while something plays

**When you want this.** Small animated touches anywhere on a page - a mark drawing
itself beside a heading, a rule that lives for a moment, a brief wash between
pages - without a canvas per touch and without a canvas sitting over the page
when nothing plays.

**The shape.** The layout holds an ornament layer. It owns a
`Copy` struct of signals: a queue of requests (`cues`), `active` (the canvas is
wanted), `enabled` (this page takes part, motion is allowed, WebGPU exists).
`cue()` pushes a request and sets `active`. While `active && enabled` the layer
renders `GpuPiece { view: GpuView::Ornaments(ornaments) }`: one transparent canvas,
fixed over the whole window, in an `inert`, `aria-hidden`, `pointer-events-none`
wrapper. Its first layer takes the queued requests each frame, judges them (at
most two moving, one of a kind), and when nothing has played for two frames sets
`active` to false, which removes the canvas. The piece's boundary fallback
switches the ornaments off for the page where WebGPU fails after all.

**Code.**

```rust
// Pattern
#[derive(Clone, Copy, PartialEq)]
pub struct Ornaments {
    pub cues: Signal<Vec<Cue>>,
    pub active: Signal<bool>,
    pub enabled: Signal<bool>,
    pub stats: Signal<String>,
}

impl Ornaments {
    /// Asks for an ornament (nothing happens where they are off).
    pub fn cue(mut self, cue: Cue) {
        if !*self.enabled.peek() {
            return;
        }
        self.cues.write().push(cue);
        if !*self.active.peek() {
            self.active.set(true);
        }
    }
}

#[component]
pub fn OrnamentLayer(takes_part: bool, page: String) -> Element {
    let still = use_hook(reduced_motion);
    let ornaments = use_hook(|| Ornaments { cues: Signal::new(Vec::new()), active: Signal::new(false), enabled: Signal::new(false), stats: Signal::new(String::new()) });
    // Asked once, and never where nothing would play.
    let webgpu = use_resource(move || async move { if still { false } else { has_webgpu().await } });
    let wanted = takes_part && !still && webgpu().unwrap_or(false);
    use_effect(use_reactive!(|(wanted,)| {
        let mut ornaments = ornaments;
        if *ornaments.enabled.peek() != wanted {
            ornaments.enabled.set(wanted);
        }
        if !wanted {
            ornaments.cues.write().clear();
        }
    }));
    rsx! {
        if (ornaments.active)() && wanted {
            GpuPiece { view: GpuView::Ornaments(ornaments) }
        }
    }
}
```

```rust
// Pattern
#[component]
pub fn OrnamentStage(ornaments: Ornaments) -> Element {
    rsx! {
        WebGpuBoundary {
            fallback: move |_| rsx! { NoWebGpu { ornaments } },
            StageCanvas { ornaments }
        }
    }
}

/// Without WebGPU: nothing shown; the page's ornaments stop asking.
#[component]
fn NoWebGpu(ornaments: Ornaments) -> Element {
    use_effect(move || {
        let mut o = ornaments;
        o.enabled.set(false);
        o.cues.write().clear();
        o.active.set(false);
    });
    rsx! {}
}

#[component]
fn StageCanvas(ornaments: Ornaments) -> Element {
    let context = use_gpu();
    let engine = use_hook(|| engine(&context, ornaments));
    rsx! {
        div { class: "pointer-events-none fixed inset-0 z-30", inert: true, "aria-hidden": "true",
            WebGpuCanvas {
                context: engine.context.clone(),
                layers: engine.layers.clone(),
                clock: Some(engine.clock.clone()),
                transparent: true,
                class: "pointer-events-none block size-full",
            }
        }
    }
}
```

The stage, read by every layer, lets the canvas go:

```rust
// Pattern
pub fn begin_frame(&mut self, time: f64) {
    self.take_requests();
    self.plays.retain(|p| p.age(time) < p.length());
    let waiting = !self.ornaments.cues.peek().is_empty();
    if self.plays.is_empty() && !waiting {
        self.idle_frames += 1;
        if self.idle_frames >= 2 && *self.ornaments.active.peek() {
            self.ornaments.active.set(false);
        }
    } else {
        self.idle_frames = 0;
    }
}
```

**Watch for.** Read signals inside a layer with `peek()` (no subscription from a
frame loop) and write them only on a change. Keep the stage and the layers in an
engine kept for the page's life (see "Keep a canvas's GPU resources for the life
of the page when the canvas comes and goes") so putting the canvas back costs a
surface and a first frame. Every ornament must end faded out within a fixed
length, or the canvas never goes. A page that should stay plain (a specimen
page) passes `takes_part: false` from the layout's route match.

**See also.** "Let page elements ask for canvas effects through a page-wide
registry" in BLUEPRINTS-StateAndDataFlow.md (how a heading deep in a page cues
an ornament); "Draw over page elements from a fixed full-window canvas by
reading where they are each frame" in BLUEPRINTS-BrowserInterop.md.
