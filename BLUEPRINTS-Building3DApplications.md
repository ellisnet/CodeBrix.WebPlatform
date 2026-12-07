# CodeBrix.WebPlatform Blueprints: Building 3D applications

These recipes cover the structure of a data-driven, real-time 3D application
built on the WebGpu add-in: not one feature of the Graphics crate, but how a
frontend that shows many scenes of one kind is put together. They start with
the engine module - one job per file, a drawing core with no browser code
wrapped in a thin canvas layer, and a second layer that extends the first by
wrapping it - and go on to scenes the backend describes: a catalogue of scene
recipes that refuses unknown models, one address dispatcher for every file a
scene names, a byte cache with a budget, loading stages reported to the page,
placements, clips and hidden nodes built from the description, and groups a
page can switch. Then the scene's lifetime - GPU objects that end with the
component while the bytes stay, and still pictures where there is no WebGPU -
and the frame itself: the order of the passes with a timer per pass, posing
only what is shown, lighting moods baked once, and a baked interior lit flat.

The second half is what makes a scene feel alive: a ride's own clock beside
real time, vehicles on sampled paths and riders on nodes a clip moves, cameras
(orbit limits from the description, a minimum horizontal field of view, a glide
between modes, a ride-along view that looks into the curves, looking around
relative to the vehicle, a flight to a landmark), glows, emissive strength,
sparks and spray that answer the vehicles, water, blob shadows and light
shafts drawn with your own passes, and the habits that keep a large scene
inside its frame budget, including timing layers you did not write.

Reach for this file when an application, rather than a demonstration, is
being built on the WebGpu add-in: several scenes from backend data, a page
around each, and a frame that has to stay fast. For the individual features
the recipes call on - models, lights, glows, particles, water, the orbit
controller - go to the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-ScenesAndModels.md, BLUEPRINTS-LightingAndEffects.md). Blocks
introduced by `// Pattern` show a technique no application in this repository
demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Lay out a 3D frontend as an engine module with one job per file](#lay-out-a-3d-frontend-as-an-engine-module-with-one-job-per-file)
- [Keep the frame's drawing free of browser code and wrap it in a thin canvas layer](#keep-the-frames-drawing-free-of-browser-code-and-wrap-it-in-a-thin-canvas-layer)
- [Extend a scene layer by wrapping it in another canvas renderer](#extend-a-scene-layer-by-wrapping-it-in-another-canvas-renderer)
- [Register every 3D scene in one catalogue built by recipes that refuse unknown models](#register-every-3d-scene-in-one-catalogue-built-by-recipes-that-refuse-unknown-models)
- [Fetch every file a scene names through one address dispatcher and limit texture sizes per model](#fetch-every-file-a-scene-names-through-one-address-dispatcher-and-limit-texture-sizes-per-model)
- [Keep fetched bytes for the page within a budget, never dropping the open scene's](#keep-fetched-bytes-for-the-page-within-a-budget-never-dropping-the-open-scenes)
- [Report real loading stages to an overlay the page lays over the scene window](#report-real-loading-stages-to-an-overlay-the-page-lays-over-the-scene-window)
- [Build placements, clips and hidden nodes from a scene description](#build-placements-clips-and-hidden-nodes-from-a-scene-description)
- [Switch groups of placements on and off, with alternatives where exactly one shows](#switch-groups-of-placements-on-and-off-with-alternatives-where-exactly-one-shows)
- [Let a scene's GPU objects and tasks end with its component while the bytes stay](#let-a-scenes-gpu-objects-and-tasks-end-with-its-component-while-the-bytes-stay)
- [Show stills in the scene's place without WebGPU and lift the loading overlay](#show-stills-in-the-scenes-place-without-webgpu-and-lift-the-loading-overlay)
- [Order a full frame: opaque, ground decals, sky, water, blended, effects, tone map](#order-a-full-frame-opaque-ground-decals-sky-water-blended-effects-tone-map)
- [Pose only the shown animated instances, each on its own clock](#pose-only-the-shown-animated-instances-each-on-its-own-clock)
- [Prepare every lighting mood once and switch between them in a frame](#prepare-every-lighting-mood-once-and-switch-between-them-in-a-frame)
- [Light a baked interior with a flat hemisphere ambient and no key light](#light-a-baked-interior-with-a-flat-hemisphere-ambient-and-no-key-light)
- [Run the ride's motion on its own clock while the world keeps real time](#run-the-rides-motion-on-its-own-clock-while-the-world-keeps-real-time)
- [Move vehicles along sampled paths from a motion table](#move-vehicles-along-sampled-paths-from-a-motion-table)
- [Ride along on a node an animation clip moves, and carry instances on it](#ride-along-on-a-node-an-animation-clip-moves-and-carry-instances-on-it)
- [Give each scene its own orbit limits, pan box and auto-orbit from its description](#give-each-scene-its-own-orbit-limits-pan-box-and-auto-orbit-from-its-description)
- [Keep a minimum horizontal field of view on tall phone canvases](#keep-a-minimum-horizontal-field-of-view-on-tall-phone-canvases)
- [Glide the camera between an orbit and a ride-along view instead of cutting](#glide-the-camera-between-an-orbit-and-a-ride-along-view-instead-of-cutting)
- [Ride a track with a camera that looks into the curves](#ride-a-track-with-a-camera-that-looks-into-the-curves)
- [Let a rider look around with a drag, relative to the moving vehicle](#let-a-rider-look-around-with-a-drag-relative-to-the-moving-vehicle)
- [Fly the camera to a chosen landmark through orbit poses, then open its page](#fly-the-camera-to-a-chosen-landmark-through-orbit-poses-then-open-its-page)
- [Rebuild glows every frame from sources that follow, answer and fade](#rebuild-glows-every-frame-from-sources-that-follow-answer-and-fade)
- [Pin a glow to a skinned figure's joint from a point given in its rest pose](#pin-a-glow-to-a-skinned-figures-joint-from-a-point-given-in-its-rest-pose)
- [Brighten a model with a vehicle's light by easing its instances' emissive strength](#brighten-a-model-with-a-vehicles-light-by-easing-its-instances-emissive-strength)
- [Stream sparks from moving nodes, one particle system per anchor](#stream-sparks-from-moving-nodes-one-particle-system-per-anchor)
- [Burst spray when a vehicle passes a point of its path](#burst-spray-when-a-vehicle-passes-a-point-of-its-path)
- [Replace a model's stand-in water with the water renderer's surface](#replace-a-models-stand-in-water-with-the-water-renderers-surface)
- [Draw soft blob shadows with your own multiplied pass](#draw-soft-blob-shadows-with-your-own-multiplied-pass)
- [Draw soft light shafts as camera-facing beams with additive blending](#draw-soft-light-shafts-as-camera-facing-beams-with-additive-blending)
- [Keep per-frame work and page re-renders down in a large scene](#keep-per-frame-work-and-page-re-renders-down-in-a-large-scene)
- [Time layers you do not own by bracketing them with two marker layers](#time-layers-you-do-not-own-by-bracketing-them-with-two-marker-layers)

## Related blueprints

- [BLUEPRINTS-GpuInContentPages.md](BLUEPRINTS-GpuInContentPages.md) - a single canvas, a 3D centrepiece or a page-wide decoration on an ordinary page, before a whole engine is needed
- [BLUEPRINTS-AnimationPlayersAndFilms.md](BLUEPRINTS-AnimationPlayersAndFilms.md) - the same structure for an application that plays long 2D animations
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - putting the engine and every WebGPU crate behind one lazily loaded piece
- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - what the page shows while that piece downloads, and asking for WebGPU first
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the control signals a scene layer reads each frame
- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the scene window, its control bar and the loading overlay
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - one page component serving many scenes by id
- [BLUEPRINTS-Testing-FrontendNativeAndInPage.md](BLUEPRINTS-Testing-FrontendNativeAndInPage.md) - testing the engine's maths natively and opening a scene at a fixed moment
- [BLUEPRINTS-DeveloperTools.md](BLUEPRINTS-DeveloperTools.md) - compiling the drawing modules natively to render stills to files

---

## The engine and its layer

### Lay out a 3D frontend as an engine module with one job per file

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer.rs`, `viewer_actors.rs` and `model_files.rs` beside it (a viewer, its actors and its model files in separate files, at a smaller scale)

**When you want this.** Your frontend is not a demo of one feature but an application: several
scenes of one kind, each built from data the backend sends, with loading states, a camera that
rides, effects, and a page around it. Putting all of it in one layer file makes every change
risky. An engine module with one job per file keeps the drawing testable, the page thin and a
new scene a matter of data.

**The shape.** `src/engine/` holds the machinery every scene uses; pages never touch the GPU.
The files split along the seams that matter: what is fetched (`load`, `cache`, `scene_data`),
what is drawn without any browser code (`renderer` and the feature modules it calls), the canvas
layer that feeds the drawing from the page's signals (`layer`), and the component that shows the
canvas and its controls (`view`). Feature modules (`sky`, `glow`, `shadow`, `water`,
`particles`, `path`, `camera`, `clock`) are each small and know nothing of Dioxus.

**Code.**

```rust
// Pattern
//! THE SCENE ENGINE: the machinery every scene uses. A scene is built from the backend's
//! DESCRIPTION (api/scenes/<id>) and the bytes it names.
//!
//! - `load`       the description and the files (model files and what they name, paths, skies)
//! - `cache`      the page's cache of those bytes, with a budget
//! - `scene_data` the loaded scene as plain data (no browser code)
//! - `renderer`   the frame: models, instances, clips, cameras, passes (no browser code)
//! - `layer`      the canvas layer: the page's controls in, the statistics out
//! - `view`       the scene window: canvas, control bar, keys, loading and failure states
//! - `sky`, `glow`, `shadow`, `water`, `particles`, `path`, `ride_camera`, `ride_clock`
//!                one feature each, called by `renderer`

pub mod cache;
pub mod controls;
pub mod glow;
pub mod layer;
pub mod load;
pub mod particles;
pub mod path;
pub mod renderer;
pub mod ride_camera;
pub mod ride_clock;
pub mod scene_data;
pub mod shadow;
pub mod sky;
pub mod view;
pub mod water;

// What pages may use: the scene component, its words, and what a page shares with it.
pub use controls::{LoadProgress, PageLink};
pub use load::SceneRequest;
pub use view::{ExampleScene, SceneLabels, WINDOW_HEIGHT};
```

The rule that keeps it working: a new behaviour is a new FIELD of the scene description with
its handling in `renderer`, never a special case in one page. A page passes an id, its words and
a link of signals; everything else comes from the description.

**Watch for.** Keep `renderer`, `path`, the clock and the camera maths free of `web_sys` and
Dioxus. They can then be compiled natively for unit tests and for an offscreen renderer that
draws the same frames, and the browser-only code stays in `layer`, `view` and `load`.

**See also.** "Keep the frame's drawing free of browser code and wrap it in a thin canvas
layer"; "Put every WebGPU crate behind one lazy piece that all scene pages share" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md; "Serve many scenes of one kind from one page
component keyed by an id" in BLUEPRINTS-RoutingAndNavigation.md; "Build one scene window with a
control bar, keys and stable heights" in BLUEPRINTS-ComponentsAndForms.md.

### Keep the frame's drawing free of browser code and wrap it in a thin canvas layer

**When you want this.** The frame code is the biggest and most delicate part of a 3D
application. If it reads signals, calls `web_sys` or measures time with `performance.now`, it
can only run in a browser. Split it in two: a core that draws a frame from plain inputs into any
`GraphicsFrame`, and a canvas layer that turns the page's signals into those inputs and
publishes what the core reports. The same core can then be unit-tested natively and drive an
offscreen renderer that writes stills of exactly the frames the page shows.

**The shape.** `SceneDrawing` (renderer.rs) owns the GPU objects and the camera. It takes a
`FrameControls` value, the clock's `FrameInfo`, a `now: fn() -> f64` for real milliseconds, and a
`DrawTo` saying where the tone-mapped picture goes (the canvas, a target of the caller's, or
nowhere when a frame only advances integrated state). `SceneLayer` (layer.rs) implements
`CanvasRenderer`, reads the signals with `peek`, calls the core, and sets `ready`, the errors and
the statistics.

**Code.**

```rust
// Pattern - renderer.rs (no browser code)
use codebrix_webgpu::FrameInfo;
use codebrix_webgpu_graphics::{GraphicsContext, GraphicsFrame, RenderTargetView};

/// The scene's controls as they stand in one frame.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct FrameControls {
    pub time_of_day: String,
    pub glows: bool,
    pub ride_along: Option<usize>,
    pub resume_orbit: u64,
    pub orbit_nudge: (f32, f32),
    pub ride_speed: f64,
}

/// Where a frame is drawn.
#[derive(Clone, Copy)]
pub struct DrawTo<'a> {
    /// None: the frame's own view (the canvas); Some: a target of the caller's.
    pub target: Option<&'a RenderTargetView>,
    /// True: draw nothing, only advance what is integrated over time (particles, eased cameras).
    pub advance_only: bool,
}

impl DrawTo<'_> {
    pub const CANVAS: DrawTo<'static> = DrawTo { target: None, advance_only: false };
}

pub struct FrameReport {
    pub drawn: bool,
    pub draws: usize,
    pub triangles: u64,
}

pub struct SceneDrawing {
    graphics: GraphicsContext,
    now: fn() -> f64,
    errors: Vec<String>,
    // ...the loaded scene, the GPU objects (built in prepare), the camera
}

impl SceneDrawing {
    pub fn prepare(&mut self) { /* build models, skies, renderers; push errors */ }
    pub fn resize(&mut self, width: u32, height: u32) { /* the HDR target */ }
    pub fn draw(&mut self, frame: &mut GraphicsFrame<'_>, info: &FrameInfo, controls: &FrameControls, to: DrawTo<'_>) -> Option<FrameReport> {
        // ...None until prepared and sized
        None
    }
    pub fn take_errors(&mut self) -> Vec<String> {
        std::mem::take(&mut self.errors)
    }
}
```

```rust
// Pattern - layer.rs (the browser side)
use codebrix_webgpu::{CanvasFrame, CanvasInput, CanvasRenderer, CanvasTarget, GpuContext};
use codebrix_webgpu_graphics::GraphicsContext;
use dioxus::prelude::*;

pub struct SceneLayer {
    graphics: GraphicsContext,
    core: SceneDrawing,
    controls: ControlSignals,
    errors: Signal<Vec<String>>,
}

impl SceneLayer {
    fn publish_errors(&mut self) {
        let reported = self.core.take_errors();
        if reported.is_empty() {
            return;
        }
        let mut errors = self.errors.write();
        for error in reported {
            if errors.len() < 16 {
                errors.push(error);
            }
        }
    }
}

impl CanvasRenderer for SceneLayer {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {
        self.core.prepare();
        self.publish_errors();
    }

    fn resize(&mut self, _context: &GpuContext, width: u32, height: u32) {
        self.core.resize(width, height);
        self.publish_errors();
    }

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let info = frame.info;
        let state = frame_controls(&self.controls);
        let report = {
            let mut graphics_frame = self.graphics.begin_canvas_frame(frame, None);
            self.core.draw(&mut graphics_frame, &info, &state, DrawTo::CANVAS)
        };
        self.publish_errors();
        let Some(report) = report else { return };
        if report.drawn && !*self.controls.ready.peek() {
            self.controls.ready.set(true);
        }
    }

    fn input(&mut self, input: &CanvasInput) {
        self.core.input(input);
    }
}
```

**Watch for.**
- Give the core the clock as a plain function pointer (`now: fn() -> f64`): the layer passes
  `performance.now`, a native host passes its own.
- Cap the errors you copy into a signal: a failing frame reports every frame.
- `advance_only` lets an offscreen renderer step from time zero to a picture's time in small
  steps without drawing, so particles and eased cameras are where the live page would have them.

**See also.** "Read the page's controls into a plain frame state, and send one-shot commands as
counters" in BLUEPRINTS-StateAndDataFlow.md; "Test the engine's maths natively by keeping
browser code out of it" in BLUEPRINTS-Testing-FrontendNativeAndInPage.md; "Compile a
frontend's drawing modules natively with #[path] includes and stand-ins" in
BLUEPRINTS-DeveloperTools.md.

### Extend a scene layer by wrapping it in another canvas renderer

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/picking.rs` (labels and picking inside one layer)

**When you want this.** The overview needs everything a scene layer does plus labels, hover,
choosing and a flight. Do not fork the scene layer: wrap it. The wrapper implements
`CanvasRenderer`, forwards `prepare`/`resize`/`render`/`input`, and does its own work round them
through accessors the inner layer offers (`core()`, `core_mut()`).

**Code.**

```rust
// Pattern
use codebrix_webgpu::{CanvasFrame, CanvasInput, CanvasRenderer, CanvasTarget, GpuContext, PointerButton};

const CLICK_SLOP: f64 = 5.0;
const CLICK_MS: f64 = 600.0;

pub struct OverviewLayer {
    inner: SceneLayer,
    landmarks: Vec<Landmark>,
    link: OverviewLink,
    css: (f32, f32),
    flight: Option<(FlyTo, f64, usize)>,
    press: Option<(f64, f64, f64, i32)>,
    published: Vec<LabelSpot>,
}

impl CanvasRenderer for OverviewLayer {
    fn prepare(&mut self, context: &GpuContext, target: &CanvasTarget) {
        self.inner.prepare(context, target);
    }

    fn resize(&mut self, context: &GpuContext, width: u32, height: u32) {
        self.inner.resize(context, width, height);
    }

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let ratio = frame.info.pixel_ratio.max(0.01);
        self.css = ((frame.info.width as f64 / ratio) as f32, (frame.info.height as f64 / ratio) as f32);
        self.start_flight();
        if let Some((flight, started, index)) = self.flight {
            let k = flight.progress(((now_ms() - started) / 1000.0) as f32);
            let pose = flight.pose(k);
            self.inner.core_mut().place_camera(Some((pose.eye(), pose.target)));
            if k >= 1.0 && self.link.arrived.peek().is_none() {
                self.link.arrived.set(Some(index));
            }
        }
        self.inner.render(frame);
        // Labels: publish only when one moved by half a pixel or came into or out of view.
        let camera = self.inner.core().camera();
        let spots: Vec<LabelSpot> = self.landmarks.iter().map(|l| {
            let at = camera.world_to_canvas(l.anchor, self.css.0, self.css.1);
            LabelSpot { x: at.x, y: at.y, shown: at.in_view }
        }).collect();
        let moved = spots.len() != self.published.len() || spots.iter().zip(self.published.iter()).any(|(a, b)| a.shown != b.shown || (a.x - b.x).abs() > 0.5 || (a.y - b.y).abs() > 0.5);
        if moved {
            self.published = spots.clone();
            self.link.spots.set(spots);
        }
    }

    fn input(&mut self, input: &CanvasInput) {
        if self.flight.is_some() {
            return;
        }
        match *input {
            CanvasInput::PointerDown { x, y, pointer_id, button: PointerButton::Primary, .. } => self.press = Some((x, y, now_ms(), pointer_id)),
            CanvasInput::PointerDown { .. } => self.press = None,
            CanvasInput::PointerMove { x, y, pressed: false, .. } => {
                let hovered = self.landmark_at(x, y);
                if *self.link.hovered.peek() != hovered {
                    self.link.hovered.set(hovered);
                }
            }
            CanvasInput::PointerMove { x, y, pointer_id, .. } => {
                if let Some((px, py, _, id)) = self.press {
                    if id == pointer_id && ((x - px).powi(2) + (y - py).powi(2)).sqrt() > CLICK_SLOP {
                        self.press = None;  // a drag: it orbits, it does not choose
                    }
                }
            }
            CanvasInput::PointerUp { x, y, pointer_id, .. } => {
                if let Some((px, py, at, id)) = self.press.take() {
                    let still = id == pointer_id && ((x - px).powi(2) + (y - py).powi(2)).sqrt() <= CLICK_SLOP && now_ms() - at <= CLICK_MS;
                    if still {
                        if let Some(index) = self.landmark_at(x, y) {
                            self.link.chosen.set(Some(index));
                        }
                    }
                }
            }
            _ => {}
        }
        // The orbit still hears every event, so it never holds a pointer down.
        self.inner.input(input);
    }
}
```

The page lays a real router `Link` per landmark over the canvas (focusable, read as a
navigation), positioned with `left:`/`top:` attributes that Dioxus sets through the element's
style object (allowed by a strict Content-Security-Policy), and put the label component in its
own component so a frame's new positions re-render only the labels. A label's click sets
`chosen` (with `onclick_only` so the link does not navigate itself) and the flight begins.

**Watch for.** Picking uses `canvas_to_ray` and `nearest_box_hit` over each landmark's pick box;
widen a flat box on the ground so small things are easy to point at.

**See also.** "Fly the camera to a chosen landmark through orbit poses, then open its page";
"Pick the model under the
pointer with a ray" in the CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ScenesAndModels.md).

## Scenes described by the backend

### Register every 3D scene in one catalogue built by recipes that refuse unknown models

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/backend/GraphicsDemo.Assets/Scene/ViewerSceneLayout.cs` (one scene described by the backend)

**When you want this.** A frontend draws many 3D scenes, each described by the
backend as JSON: which model files to fetch, what stands where, the camera, the
lights. With more than a handful of scenes you want one place that lists them,
one recipe per scene, and an error at the first wrong model name rather than a
blank spot in the browser.

**The shape.** A static `SceneIndex` holds the list (id, title, kind) and two
switches: the scene's own models, and the recipe that builds its description.
Each scene's recipe is a small static class with an `Id` constant,
`SceneModels()` and `Describe(library)`. Every recipe starts a `SceneIndexBuilder`
with the scene's own models - which the builder resolves against the embedded
model names, throwing for one that does not exist - then places instances.
Placing a model the scene did not name throws too. The controller answers the
list and one description, or the not-found body. The backend never opens a
model file: the browser's graphics crate reads clips and triangles from it.

**Code.**

```csharp
// Pattern
public static class SceneIndex
{
    /// <summary>Every scene, in the order a listing shows them.</summary>
    public static IReadOnlyList<SceneSummary> All { get; } = new[]
    {
        new SceneSummary { Id = FirstRideScene.Id, Title = "First ride", Kind = "ride" },
        new SceneSummary { Id = SecondRideScene.Id, Title = "Second ride", Kind = "ride" },
        new SceneSummary { Id = OverviewScene.Id, Title = "The overview", Kind = "map" },
    };

    /// <summary>The scene's own models, or null for an unknown id.</summary>
    public static IReadOnlyList<string> SceneModels(string id) => id switch
    {
        FirstRideScene.Id => FirstRideScene.SceneModels(),
        SecondRideScene.Id => SecondRideScene.SceneModels(),
        OverviewScene.Id => OverviewScene.SceneModels(),
        _ => null,
    };

    /// <summary>The description of a scene, or null for an unknown id.</summary>
    public static SceneDescription Describe(SceneLibrary library, string id)
    {
        ArgumentNullException.ThrowIfNull(library);
        return id switch
        {
            FirstRideScene.Id => FirstRideScene.Describe(library),
            SecondRideScene.Id => SecondRideScene.Describe(library),
            OverviewScene.Id => OverviewScene.Describe(library),
            _ => null,
        };
    }
}
```

```csharp
// Pattern
public sealed class SceneIndexBuilder
{
    private readonly SceneLibrary library;
    private readonly Dictionary<string, SceneModel> models = new Dictionary<string, SceneModel>(StringComparer.Ordinal);

    public SceneIndexBuilder(SceneLibrary library, string id, string title, IReadOnlyList<string> sceneModels)
    {
        this.library = library;
        Description = new SceneDescription { Id = id, Title = title, Models = new List<SceneModel>(), Placements = new List<ScenePlacement>() };
        foreach (string reference in sceneModels)
        {
            string name = library.Resolve(reference) ?? throw new ArgumentException("The scene '" + id + "' names the model '" + reference + "', which is not among the embedded models.", nameof(sceneModels));
            SceneModel model = new SceneModel { Name = name, File = "models/" + library.FileOf(name) };
            models[name] = model;
            Description.Models.Add(model);
        }
    }

    public SceneDescription Description { get; }

    public ScenePlacement Place(string id, string model, string role, IEnumerable<SceneInstance> instances)
    {
        SceneModel found = (model != null && models.TryGetValue(library.Resolve(model) ?? model, out SceneModel m) ? m : null)
            ?? throw new ArgumentException("The model '" + model + "' is not part of the scene '" + Description.Id + "'.", nameof(model));
        ScenePlacement placement = new ScenePlacement { Id = id, Model = found.Name, Role = role, Instances = new List<SceneInstance>(instances), Clips = new List<SceneClip>() };
        Description.Placements.Add(placement);
        return placement;
    }
}
```

```csharp
// Pattern
[HttpGet("{id}")]
[ProducesResponseType(typeof(SceneDescription), StatusCodes.Status200OK)]
public IActionResult Describe(string id)
{
    SceneDescription description = SceneIndex.Describe(library, id);
    if (description == null) return new ApiProblemResult(ApiProblems.NotFound("There is no scene named '" + id + "'."));
    return Ok(description);
}
```

`SceneLibrary` indexes the embedded model files by name when it is made (a
`.gltf` one folder below the models folder), throwing when two folders hold the
same name, and `Resolve` accepts "name", "name.gltf", "folder/name" or
"folder/name.gltf".

**Watch for.** Adding a scene touches the list and both switches; a test that
walks `SceneIndex.All` fails for a scene registered in one place and not the
others. The description is rebuilt on every request; it is cheap because the
library behind it reads each data file once.

**See also.** "Test every scene of the catalogue against the model files it
names" in BLUEPRINTS-Testing-DocumentsCachesAndContent.md; "Serve many scenes of one kind from
one page component keyed by an id" in BLUEPRINTS-RoutingAndNavigation.md.

### Fetch every file a scene names through one address dispatcher and limit texture sizes per model

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/model_files.rs` (one served set)

**When you want this.** A scene's models come from several backend sources - the scene's own
models, a shared pack of props in folders that point at a common `../Textures/` folder - and each
source is its own `[WireFile]` action. Big photographic textures in a pack can be halved in the
browser without touching the files. The description names each model by the address the
browser fetches; one dispatcher maps an address to the right generated call, and the model set
gets a texture-size limit per model.

**The shape.** The description's `SceneModel` carries `file` (an address such as
`models/<set>/<file>` or `packs/<group>/<folder>/<file>`) and `max_texture_size`. The loader
parses each `.gltf` with `GltfDocument::parse`, asks `external_files` with the model's FOLDER as
base (so `../Textures/x.jpg` from every prop is one address), fetches each address once, and
keeps `ModelDocument { name, base, document, max_texture_size }`. The layer builds all of them
into ONE `GltfModelSet`.

**Code.**

```rust
// Pattern
use std::collections::HashMap;
use std::rc::Rc;

use codebrix_webgpu_graphics::GltfDocument;

fn folder_of(address: &str) -> String {
    address.rsplit_once('/').map_or(String::new(), |(folder, _)| folder.to_string())
}

/// One served file by its address, through the page's cache.
async fn fetch_file(address: &str) -> Result<Rc<Vec<u8>>, String> {
    let key = format!("file:{address}");
    let message = |e: codebrix_webplatform::api::ApiError| format!("The model file '{address}' could not be read from the backend: {}", e.message());
    let parts: Vec<&str> = address.split('/').collect();
    match parts.as_slice() {
        ["models", set, file] => cache::bytes(&key, async { models::model_file_bytes(set, file).await.map_err(message) }).await,
        ["models", set, folder, file] => cache::bytes(&key, async { models::model_folder_file_bytes(set, folder, file).await.map_err(message) }).await,
        ["packs", group, folder, file] => cache::bytes(&key, async { packs::pack_file_bytes(group, folder, file).await.map_err(message) }).await,
        _ => Err(format!("The model file '{address}' is not one the backend serves.")),
    }
}

// In load():
let mut documents = Vec::with_capacity(description.models.len());
let mut files: HashMap<String, Rc<Vec<u8>>> = HashMap::new();
for model in &description.models {
    let data = fetch_file(&model.file).await?;
    let document = GltfDocument::parse(&data).map_err(|e| format!("The model file '{}' could not be read: {e}", model.file))?;
    let base = folder_of(&model.file);
    for external in document.external_files(Some(&base), true) {
        if files.contains_key(&external.address) {
            continue;
        }
        let file = fetch_file(&external.address).await?;
        files.insert(external.address, file);
    }
    documents.push(ModelDocument { name: model.name.clone(), base, document, max_texture_size: model.max_texture_size.max(0) as u32 });
}
```

```rust
// Pattern - in the layer's prepare
use codebrix_webgpu_graphics::{GltfLoadOptions, GltfModelSet, ModelLoadOptions};

let files = loaded.files.clone();
let lookup = |address: &str| files.get(address).map(|bytes| bytes.as_slice());
let mut set = GltfModelSet::new();
for entry in loaded.models.iter() {
    // A pack's large photographs are halved in the browser (0 keeps every size).
    let options = GltfLoadOptions { max_texture_size: entry.max_texture_size, ..GltfLoadOptions::default() };
    set.add(&entry.document, &entry.name, Some(&entry.base), &lookup, &options).map_err(|e| format!("The model '{}' could not be built: {e}", entry.name))?;
}
let built = set.create_models(&graphics, &ModelLoadOptions { label: Some(description.id.clone()), ..ModelLoadOptions::default() }).map_err(|e| format!("The scene's models could not be uploaded: {e}"))?;
let models: HashMap<String, Model> = loaded.models.iter().map(|m| m.name.clone()).zip(built).collect();
```

**Watch for.**
- Pass the SAME base address to `external_files` and to `GltfModelSet::add`; the file function
  is asked for exactly the addresses `external_files` returned.
- `max_texture_size` is the main lever on GPU memory (decoded textures are uncompressed RGBA8);
  an image several models name with different limits is uploaded per limit.
- One model set per scene decodes and uploads a shared image once.

**See also.** CodeBrix.WebPlatform.WebGpu AGENT-README "PERFORMANCE TIPS" and the glTF section.

### Keep fetched bytes for the page within a budget, never dropping the open scene's

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/page_cache.rs` (the same cache without a budget)

**When you want this.** Visitors move between scenes. Keeping every fetched byte for the life of
the page makes a second visit instant and lets scenes that share files (a common pack of props, a
sky panorama) ask the backend for nothing - but a page that tours every scene would keep
hundreds of megabytes on the CPU side. Keep the bytes with a "last used" stamp and, after each
load, let go of the least recently used entries the current scene does not name until the page
is under its budget.

**The shape.** A `thread_local!` map from key to `(Rc<Vec<u8>>, used)` and a counter. `bytes`
returns the kept bytes (stamping them used) or awaits the fetch and keeps a success. The loader
collects every key the scene used and calls `trim(&keys, BUDGET)` at the end. GPU objects are
not kept: a scene rebuilds them from these bytes when it opens and drops them when it closes.

**Code.**

```rust
// Pattern
use std::cell::RefCell;
use std::collections::HashMap;
use std::future::Future;
use std::rc::Rc;

pub const BUDGET_BYTES: usize = 320 * 1024 * 1024;

struct Entry {
    bytes: Rc<Vec<u8>>,
    used: u64,
}

thread_local! {
    static KEPT: RefCell<(HashMap<String, Entry>, u64)> = RefCell::new((HashMap::new(), 0));
}

/// The bytes kept under `key`, or those `fetch` brings (a failure is not kept).
pub async fn bytes<F>(key: &str, fetch: F) -> Result<Rc<Vec<u8>>, String>
where
    F: Future<Output = Result<Vec<u8>, String>>,
{
    if let Some(kept) = touch(key) {
        return Ok(kept);
    }
    let fetched = Rc::new(fetch.await?);
    KEPT.with(|kept| {
        let mut kept = kept.borrow_mut();
        kept.1 += 1;
        let used = kept.1;
        kept.0.insert(key.to_string(), Entry { bytes: fetched.clone(), used });
    });
    Ok(fetched)
}

/// The bytes kept under `key`, marked as used now.
pub fn touch(key: &str) -> Option<Rc<Vec<u8>>> {
    KEPT.with(|kept| {
        let mut kept = kept.borrow_mut();
        kept.1 += 1;
        let used = kept.1;
        kept.0.get_mut(key).map(|entry| {
            entry.used = used;
            entry.bytes.clone()
        })
    })
}

/// Lets go of the least recently used entries not in `keep` until at most `budget` bytes remain.
pub fn trim(keep: &[String], budget: usize) -> usize {
    KEPT.with(|kept| {
        let mut kept = kept.borrow_mut();
        let mut total: usize = kept.0.values().map(|e| e.bytes.len()).sum();
        let mut released = 0;
        while total > budget {
            let oldest = kept.0.iter().filter(|(k, _)| !keep.contains(k)).min_by_key(|(_, e)| e.used).map(|(k, _)| k.clone());
            let Some(key) = oldest else { break };
            if let Some(entry) = kept.0.remove(&key) {
                total -= entry.bytes.len();
                released += entry.bytes.len();
            }
        }
        released
    })
}
```

In the loader, every fetch goes through `bytes` under a key that names what it is
(`file:<address>`, `path:<name>`, `panorama:<name>`), the keys are collected, and the last step
is `trim(&keys, BUDGET_BYTES)`.

**Watch for.**
- Keys must be the same for the same file in every scene (the full served address, not a name
  local to one model), or shared files are fetched and kept twice.
- The budget bounds the CPU copies only; the open scene's GPU copies are counted elsewhere.
- Across a reload the browser's HTTP cache revalidates with the backend's ETags (see the notes
  in GraphicsDemo's `page_cache.rs`); this cache is only for moves inside one page.

**See also.** "Fetch every file a scene names through one address dispatcher and limit texture
sizes per model"; "Let a scene's GPU objects and tasks end with its component while the bytes
stay".

### Report real loading stages to an overlay the page lays over the scene window

**Also seen in.** `CodeBrix.WebPlatform.GameEngine/samples/GameEngineDemo` (a loading pane driven by a progress signal)

**When you want this.** A scene takes seconds to arrive: the engine piece downloads, the
description and model files are fetched, the panoramas, then the first frame uploads the models
and bakes the skies. A designed loading overlay that names the REAL stage (and a hairline of the
steps done) is honest and calm; it should play before the engine piece arrives, so it must live
in the page, not in the engine.

**The shape.** `LoadProgress { key, done, total }` travels in the page link. The page shows its
overlay over the scene window while `ready` is false, with a line per stage key. The loader
reports each step; the first drawn frame sets `ready`; a failure also sets `ready` so the
overlay lifts and the error shows.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq)]
pub struct LoadProgress {
    /// "engine" while the piece arrives, then "models", "packs", "sky", then "ready".
    pub key: &'static str,
    pub done: u32,
    /// 0 while unknown.
    pub total: u32,
}

impl LoadProgress {
    pub fn at(key: &'static str, done: u32, total: u32) -> LoadProgress {
        LoadProgress { key, done, total }
    }
    pub fn fraction(&self) -> Option<f32> {
        (self.total > 0).then(|| self.done as f32 / self.total as f32)
    }
}

/// Tells `stage` where loading is, writing only a change.
fn report(stage: Option<Signal<LoadProgress>>, key: &'static str, done: u32, total: u32) {
    if let Some(mut stage) = stage {
        let next = LoadProgress::at(key, done, total);
        if *stage.peek() != next {
            stage.set(next);
        }
    }
}

pub async fn load(request: SceneRequest, stage: Option<Signal<LoadProgress>>) -> Result<LoadedScene, String> {
    report(stage, "models", 0, 0);
    let description = scenes::describe(&request.id).await.map_err(|e| format!("The scene's description could not be read: {}", e.message()))?;
    let total = 2 + (description.models.len() + description.paths.len()) as u32;
    let mut done = 1;
    for model in &description.models {
        report(stage, if model.pack.is_some() { "packs" } else { "models" }, done, total);
        done += 1;
        // ...fetch the model file and the files it names
    }
    // ...paths, panoramas
    // What is left is the layer's first frame (models onto the GPU, skies baked).
    report(stage, "sky", total - 1, total);
    Ok(loaded)
}
```

```rust
// Pattern - the scene component
let stage = link.map(|l| l.stage);
let loaded = use_resource(move || load(request.clone(), stage));
// A failure takes the page's overlay away, so the message shows.
use_effect(move || {
    if let (Some(Err(_)), Some(mut link)) = (&*loaded.read(), link) {
        link.ready.set(true);
    }
});
match &*loaded.read() {
    // On a page with its own overlay, an empty box of the window's height.
    None if link.is_some() => rsx! { div { class: "{WINDOW_HEIGHT}" } },
    None => rsx! { div { class: "{WINDOW_HEIGHT}", "{labels.loading}" } },
    Some(Err(message)) => rsx! {
        div { role: "alert", class: "{WINDOW_HEIGHT}",
            p { "{labels.error}" }
            p { class: "text-xs", "{message}" }
        }
    },
    Some(Ok(scene)) => rsx! { SceneWindow { scene: scene.clone(), label, labels, link } },
}
```

```rust
// Pattern - the page
let stage = (link.stage)();
rsx! {
    div { class: "relative",
        LazyRideScene { id, label, labels, link, waiting: "" }
        LoadingOverlay { line: stage_line(&stage), fraction: stage.fraction(), done: (link.ready)() }
    }
}
```

**Watch for.**
- Report from the loader with `peek`-guarded writes: every `set` re-renders the page.
- Every message names what failed and where it came from ("The model file '...' could not be
  read from the backend: ..."), so a failure is diagnosable from the page alone.
- The failures this loader sees are its own backend calls and the files it reads. The engine
  piece itself failing to download is never reported: the loader never runs, no error reaches
  the code, the overlay stays on its "engine" line, the browser's console shows "Failed to
  load wasm-split module", and only a reload of the page tries the piece again. Run a time-out
  of the page's own if the overlay should give up.
- Honour reduced motion in the overlay's own CSS (finished and still, no fade).

**See also.** "Show stills in the scene's place without WebGPU and lift the loading overlay";
"Cover a GPU canvas with a loading overlay that follows the real stages and fades into the first
frame" in BLUEPRINTS-ComponentsAndForms.md (the overlay itself); "Report a lazily loaded player's
real loading stages to the page through one signal" in BLUEPRINTS-StateAndDataFlow.md.

### Build placements, clips and hidden nodes from a scene description

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer.rs` (instances placed from the backend's description)

**When you want this.** The backend describes a scene as placements: a model, a list of
instances (position, yaw, uniform scale, clip offset), the clips every instance plays (layer 0
plays, higher layers blend at a weight), the nodes that are drawn another way, and an optional
group. The frontend turns that into `ModelInstance`s once and checks every name, so a typo in a
recipe is a clear message instead of a silent gap.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::{Mat4, Quat, Vec3};
use codebrix_webgpu_graphics::{AnimationLoopMode, PlayOptions};

for placement in &description.placements {
    let model = models.get(&placement.model).ok_or_else(|| format!("The placement '{}' names the model '{}', which the scene does not load.", placement.id, placement.model))?;
    let mut instances = Vec::with_capacity(placement.instances.len());
    for at in &placement.instances {
        let world = Mat4::from_scale_rotation_translation(Vec3::splat(at.scale), Quat::from_rotation_y(at.yaw_degrees.to_radians()), vec3(&at.position));
        let mut instance = model.create_instance_at(world);
        // Nodes drawn another way (a stand-in surface another renderer replaces).
        for node in placement.hidden_nodes.iter().flatten() {
            if !instance.set_node_visible_named(node, false) {
                return Err(format!("The placement '{}' hides the node '{node}', which its model does not have.", placement.id));
            }
        }
        for clip in &placement.clips {
            let loop_mode = match clip.r#loop.as_str() {
                "pingpong" => AnimationLoopMode::PingPong,
                "once" => AnimationLoopMode::Once,
                _ => AnimationLoopMode::Loop,
            };
            let options = PlayOptions { loop_mode, speed: clip.speed, start_time: at.clip_offset_seconds, layer: clip.layer };
            let mut player = instance.animation();
            let played = if clip.layer == 0 { player.play_named(&clip.name, options).map(|_| ()) } else { player.blend_named(&clip.name, clip.weight, options).map(|_| ()) };
            played.map_err(|e| format!("{}: {e}", placement.id))?;
        }
        if !placement.clips.is_empty() {
            instance.animation().evaluate();
        }
        instances.push(instance);
    }
    placements.push(Placement { id: placement.id.clone(), shown: true, group: placement.group.clone(), animated: !placement.clips.is_empty(), triangles: model.triangle_count() as u64, instances });
}
```

Each instance's own `start_time` (the clip offset) lets many copies of one swaying tree or one
walking figure play the same clip out of step. `evaluate()` poses them before the first frame.

**Watch for.** Keep the per-placement bookkeeping (shown, group, animated, triangles) beside the
instances: the frame uses it to skip hidden placements, to animate only what moves, and to count
triangles for the statistics.

**See also.** "Place model instances from a scene description and draw them with the
ModelRenderer" in the CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ScenesAndModels.md);
"Register every 3D scene in one catalogue built by recipes that refuse unknown models" (the
backend side of the description).

### Switch groups of placements on and off, with alternatives where exactly one shows

**When you want this.** An engineering page compares variants of a scene (three layouts of the
same plaza, the trees on or off). Give placements, glows and shadows an optional group; give
groups an optional "choice": groups of one choice are alternatives, exactly one shown. The
address picks them (`?<choice>=<group>`, `?<group>=0`), the bar toggles them, and every drawing
loop filters by the same predicate.

**Code.**

```rust
// Pattern
fn group_visible(groups: &[(String, bool)], group: &Option<String>) -> bool {
    group.as_ref().is_none_or(|g| groups.iter().any(|(name, on)| name == g && *on))
}

let initial_groups = move || {
    let mut groups: Vec<(String, bool)> = description.groups.iter().map(|g| (g.name.clone(), g.visible)).collect();
    for group in &description.groups {
        let Some(choice) = group.choice.as_ref() else {
            if let Some(entry) = groups.iter_mut().find(|(n, _)| n == &group.name) {
                entry.1 = query.switch(&group.name, group.visible);
            }
            continue;
        };
        if let Some(wanted) = query.get(choice) {
            if let Some(entry) = groups.iter_mut().find(|(n, _)| n == &group.name) {
                entry.1 = group.name == wanted;
            }
        }
    }
    groups
};
let groups = use_signal(initial_groups);
```

A choice button sets its group on and every other group of the same choice off.

**Watch for.** Rebuild things derived from groups (the static shadow discs) only when the groups
or the time of day change - keep the last key and compare.

## Lifetime and the no-WebGPU path

### Let a scene's GPU objects and tasks end with its component while the bytes stay

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer.rs` (GPU objects rebuilt per visit from page-wide bytes)

**When you want this.** A visitor leaves a scene page for another. Everything on the GPU for the
old scene - models, textures, skies, particle systems, the HDR target - should go, and any task
the scene started should stop; the fetched bytes should stay, so coming back is quick.

**The shape.** Make every GPU object inside the layer, in `prepare` (not in a page-wide static);
hold the layer only through `use_hook` in the scene window component. When the route changes,
the component is dropped: the canvas host stops its frame loop and lets go of the layers (it does
this in its own `use_drop`), the layer is dropped and every GPU resource with it (a resource is
released when it is dropped). A task started with `spawn` in the component's scope ends with it.
The bytes live in the page's cache module, outside the component.

**Code.**

```rust
// Pattern
#[component]
fn SceneWindow(scene: LoadedScene, label: String, labels: SceneLabels, link: Option<PageLink>) -> Element {
    let context = use_gpu();
    let graphics = use_hook(|| GraphicsContext::wrap_gpu_context(&context));
    let clock = use_hook(CanvasClock::new);
    let stats = use_signal(SceneStats::default);
    let errors = use_signal(Vec::<String>::new);
    let timer_slot: Rc<RefCell<Option<GpuTimer>>> = use_hook(|| Rc::new(RefCell::new(None)));
    let controls = use_control_signals(&scene);
    // The layer (and every GPU object it makes in prepare) lives exactly as long as this component.
    let layers = {
        let graphics = graphics.clone();
        let scene = scene.clone();
        let timer_slot = timer_slot.clone();
        use_hook(move || CanvasLayers::single(RendererHandle::new(SceneLayer::new(graphics, scene, controls, stats, errors, timer_slot))))
    };
    // A page task for the GPU timer: it ends with the component.
    {
        let timer_slot = timer_slot.clone();
        use_hook(move || {
            spawn(async move {
                loop {
                    sleep_ms(1000).await;
                    let Some(timer) = timer_slot.borrow().clone() else { continue };
                    if let Ok(Some(ms)) = timer.read_milliseconds().await {
                        // ...average into a signal
                    }
                }
            });
        });
    }
    rsx! { WebGpuCanvas { context: context.clone(), layers, clock: clock.clone(), class: "block w-full" } }
}
```

**Watch for.**
- Do not keep `Model`s or `EnvironmentMap`s in a `thread_local!` "to be quick next time": the GPU
  memory of every scene visited would stay. Keep bytes; rebuild GPU objects per visit.
- The layer hands its GPU timer to the page through a shared slot (`Rc<RefCell<Option<_>>>`)
  filled in `prepare`, because the page's async task cannot borrow the layer.

**See also.** "Keep fetched bytes for the page within a budget, never dropping the open
scene's"; "Build each scene's GPU models from page-wide bytes, one model per name" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ScenesAndModels.md); "Keep a canvas's GPU
resources for the life of the page when the canvas comes and goes" in
BLUEPRINTS-GpuInContentPages.md (the opposite choice, for one small model).

### Show stills in the scene's place without WebGPU and lift the loading overlay

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/main.rs` (its own panel), `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/main.rs` (the crate's message)

**When you want this.** A browser without WebGPU should still see the scene - as pre-rendered
stills in the window's place, with the item's words beside it as usual - and the page's loading
overlay must go away (no first frame will ever be drawn). Where there are no stills, show the
crate's plain message and a line of your own.

**Code.**

```rust
// Pattern
use codebrix_webgpu::{set_page_gpu_options, wgpu, GpuUnavailable, PageGpuOptions, WebGpuBoundary, WebGpuUnavailable};

#[component]
pub fn GpuSlot(labels: SceneLabels, link: Option<PageLink>, children: Element) -> Element {
    use_hook(|| set_page_gpu_options(PageGpuOptions { optional_features: wgpu::Features::TIMESTAMP_QUERY, ..PageGpuOptions::default() }));
    rsx! {
        WebGpuBoundary {
            fallback: move |reason| rsx! { NoGpu { reason, labels: labels.clone(), link } },
            {children}
        }
    }
}

#[component]
fn NoGpu(reason: GpuUnavailable, labels: SceneLabels, link: Option<PageLink>) -> Element {
    use_effect(move || {
        if let Some(mut link) = link {
            link.ready.set(true);
        }
    });
    // The page's stills (read reactively from the link), else the ones it gave first.
    let mut stills = link.map(|l| (l.stills)()).unwrap_or_default();
    if stills.is_empty() {
        stills = labels.stills.clone();
    }
    if !stills.is_empty() {
        return rsx! { StillsSlideshow { stills, class: WINDOW_HEIGHT } };
    }
    rsx! {
        div { class: "{WINDOW_HEIGHT}",
            WebGpuUnavailable { reason, class: "", heading_class: "text-xl", text_class: "mt-3" }
            if !labels.no_webgpu.is_empty() {
                p { class: "mt-8 italic", "{labels.no_webgpu}" }
            }
        }
    }
}
```

The stills are pictures the backend serves (rendered offline from the same scene), so the index
of items can show each one's first still in every browser too.

**Watch for.** `GpuSlot` lives inside the lazy scene piece, so a browser without WebGPU still
downloads the piece once; the boundary then decides. The fallback must not depend on anything
the engine would have loaded.

**See also.** "Report real loading stages to an overlay the page lays over the scene window";
"Show still pictures in the player's frame where there is no WebGPU" in
BLUEPRINTS-AnimationPlayersAndFilms.md (the arrangement that downloads nothing without WebGPU).

## The frame

### Order a full frame: opaque, ground decals, sky, water, blended, effects, tone map

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer.rs` (opaque, sky, blended) and `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/water_pond.rs` (capture and a second pass) show the parts

**When you want this.** One picture holds models with opaque and translucent parts, your own
multiplied ground decals, a sky, still water that refracts what is under it, particles, glows
and custom additive shaders, all lit in HDR and tone mapped. The order decides what is correct.

**The shape.** Into an `Rgba16Float` target with its own `Depth32Float` depth (the water
renderer captures depth, so the depth must be a format it can copy):
pass A - every instance queued, `end_opaque`; multiplied decals (depth tested, not written);
the skybox (only where nothing covered). With water: capture colour and depth, end pass A, begin
pass B loading both; draw the water; then `end_blended` of the SAME renderer pair, back to front
over the sky and the water; then particles, glows, custom additive passes. Finally a tone-map
pass into the canvas (or a caller's target). A GPU timer times each pass where the browser
grants timestamps.

**Code.**

```rust
// Pattern
use codebrix_webgpu::wgpu;
use codebrix_webgpu_graphics::{Color4, GraphicsException, HeadlessTargetOptions, RenderPassOptions, SkyboxDrawOptions};

const HDR_FORMAT: wgpu::TextureFormat = wgpu::TextureFormat::Rgba16Float;
const DEPTH_FORMAT: wgpu::TextureFormat = wgpu::TextureFormat::Depth32Float;

// resize:
self.hdr = Some(graphics.create_headless_target(width, height, HeadlessTargetOptions { format: HDR_FORMAT, with_depth: true, depth_format: DEPTH_FORMAT })?);

// draw:
let result: Result<(), GraphicsException> = (|| {
    // Particle systems step outside any pass, before the pass that draws them.
    particles.update(graphics_frame, ride_time, delta)?;
    let timestamps = gpu.timer.as_ref().map(|t| t.pass(0)).transpose()?;
    let options = RenderPassOptions { label: Some("scene".to_string()), timestamps, ..RenderPassOptions::default() };
    let mut pass = graphics_frame.begin_render_pass_with_options(Some(&hdr.view()), Some(Color4::BLACK), Some(1.0), &options)?;
    gpu.renderer.begin(&pass, &camera, Some(&lighting))?;
    for placement in gpu.placements.iter().filter(|p| p.shown && group_visible(&groups, &p.group)) {
        for instance in &placement.instances {
            gpu.renderer.draw(instance)?;
        }
    }
    gpu.renderer.end_opaque(&mut pass)?;
    if shadows_on && !shadows_late {
        gpu.shadow.draw(&mut pass, &camera, aspect, shadow_darkness)?;
    }
    gpu.skybox.draw_environment(&mut pass, &camera, &environment, SkyboxDrawOptions { intensity: sky_intensity, rotation: 0.0, exposure: 1.0 })?;
    if let Some(water) = gpu.water.as_mut() {
        drop(pass);
        water.capture(graphics_frame, hdr)?;
        let timestamps = gpu.timer.as_ref().map(|t| t.pass(2)).transpose()?;
        let options = RenderPassOptions { label: Some("scene, pass B".to_string()), timestamps, ..RenderPassOptions::default() };
        pass = graphics_frame.begin_render_pass_with_options(Some(&hdr.view()), None, None, &options)?;
        water.draw(&mut pass, &camera, &water_lighting, time, None)?;
    }
    gpu.renderer.end_blended(&mut pass)?;
    if shadows_on && shadows_late {
        // A ground that is part of a model with blended parts is drawn after the sky.
        gpu.shadow.draw(&mut pass, &camera, aspect, shadow_darkness)?;
    }
    particles.draw(&mut pass, &camera)?;
    gpu.glows.begin(&pass, &camera, time)?;
    gpu.glows.add_all(&glows);
    gpu.glows.end(&mut pass)?;
    drop(pass);
    {
        let timestamps = gpu.timer.as_ref().map(|t| t.pass(1)).transpose()?;
        let options = RenderPassOptions { label: Some("tone map".to_string()), timestamps, ..RenderPassOptions::default() };
        let mut pass = graphics_frame.begin_render_pass_with_options(to.target, None, None, &options)?;
        gpu.tone.apply_in_pass(&mut pass, hdr.color())?;
    }
    if let Some(timer) = gpu.timer.as_ref() {
        timer.resolve(graphics_frame);
    }
    Ok(())
})();
```

The renderer's `frame_stats()` after `end_blended` gives the frame's draw calls, instances and
culled instances for the statistics. Keep a switch that finishes the pair with `end` BEFORE the
sky to compare: a translucent part with only sky behind it is then painted over.

**Watch for.**
- Translucent things below a water surface are hidden by it (the water's limit): keep them above.
- With water the blended half must be drawn in pass B, after the water, or the water covers it.
- `begin_render_pass_with_options(None, ..)` targets the frame's own view (the canvas).
- Make the timer with as many slots as passes (two, or three with water) and only where
  `has_feature(TIMESTAMP_QUERY)` is true.

**See also.** "Draw soft blob shadows with your own multiplied pass" and "Replace a model's
stand-in water with the water renderer's surface"; the CodeBrix.WebPlatform.WebGpu AGENT-README.txt, "THE DRAWING ORDER" and "WATER".

### Pose only the shown animated instances, each on its own clock

**When you want this.** A large scene has hundreds of animated instances; some belong to groups
switched off, some to variants not drawn this frame. Posing them costs CPU every frame. And
some clips are the world (trees sway on real time) while others are the ride (a wheel's turn
runs at the visitor's chosen speed).

**Code.**

```rust
// Pattern
use codebrix_webgpu_graphics::AnimationPlayer;

let mut animated = 0;
for placement in placements.iter_mut().filter(|p| p.animated && p.shown && group_visible(&groups, &p.group)) {
    // The first call poses the clips as if they had played since time ZERO (a page opened at a
    // later time, or a seek, shows the pose of that time); later calls are update_to.
    AnimationPlayer::update_all_to_since_zero(&mut placement.instances, if placement.ride { ride_time } else { time });
    animated += placement.instances.len();
}
```

**Watch for.** A placement that is hidden for a while and shown again jumps straight to the
pose of the current time, which is what you want for a looping clip.

**See also.** The CodeBrix.WebPlatform.WebGpu AGENT-README.txt on `update_all_to_since_zero`;
"Run the ride's motion on its own clock while the world keeps real time" (where `ride_time`
comes from).

### Prepare every lighting mood once and switch between them in a frame

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer.rs` (a procedural sky and, when chosen, a panorama)

**When you want this.** A scene offers times of day - noon and sunset as procedural skies, night
as a starry panorama - each with its own key light, image-based light, exposure, tone map and
effect strengths. Baking an environment takes noticeable time, so bake them all once in the
layer's `prepare`; a switch is then an index change in the next frame.

**Code.**

```rust
// Pattern
use codebrix_webgpu_graphics::{EnvironmentMap, EnvironmentOptions, GraphicsContext, ProceduralSkyOptions, SceneLighting, ToneMapOperator};

/// A panorama with fine detail (stars) needs a larger cube than the default.
pub const PANORAMA_CUBE_SIZE: u32 = 2048;

pub struct ResolvedTime {
    pub time: SceneTimeOfDay,
    pub environment: EnvironmentMap,
}

pub fn prepare(graphics: &GraphicsContext, times: &[SceneTimeOfDay], panoramas: &HashMap<String, Rc<Vec<u8>>>) -> Result<Vec<ResolvedTime>, String> {
    let mut prepared = Vec::with_capacity(times.len());
    for time in times {
        let mut options = EnvironmentOptions { label: Some(format!("sky: {}", time.name)), ..EnvironmentOptions::default() };
        let environment = if time.sky.kind == "panorama" {
            options.cube_size = PANORAMA_CUBE_SIZE;
            let name = time.sky.panorama.clone().unwrap_or_default();
            let bytes = panoramas.get(&name).ok_or_else(|| format!("The panorama '{name}' was not fetched."))?;
            graphics.create_environment_from_bytes(bytes, Some(&options)).map_err(|e| e.to_string())?
        } else {
            let sky = &time.sky;
            let sky_options = ProceduralSkyOptions {
                sun_direction: vec3(&sky.sun_direction).normalize_or_zero(),
                sun_color: color(&sky.sun_colour),
                sun_intensity: sky.sun_intensity,
                zenith_color: color(&sky.zenith_colour),
                horizon_color: color(&sky.horizon_colour),
                ground_color: color(&sky.ground_colour),
                turbidity: sky.turbidity,
                ..ProceduralSkyOptions::default()
            };
            graphics.create_procedural_sky(Some(&sky_options), Some(&options)).map_err(|e| e.to_string())?
        };
        prepared.push(ResolvedTime { time: time.clone(), environment });
    }
    Ok(prepared)
}

impl ResolvedTime {
    /// The models' lighting; exposure 1 here because the tone mapper applies the time's exposure
    /// to everything at once.
    pub fn lighting(&self) -> SceneLighting {
        SceneLighting {
            light_direction: vec3(&self.time.light_direction).normalize_or_zero(),
            light_color: color(&self.time.light_colour),
            light_intensity: self.time.light_intensity,
            environment: Some(self.environment.clone()),
            environment_intensity: self.time.environment_intensity,
            exposure: 1.0,
            ..SceneLighting::default()
        }
    }
}

/// The tone map operator named in the description (the default when unknown).
pub fn operator(name: &str) -> ToneMapOperator {
    ToneMapOperator::ALL.iter().copied().find(|o| o.name() == name).unwrap_or_default()
}
```

In the frame: find the prepared time by the control's name, set `tone.operator` and
`tone.exposure` from it (times the page's exposure scale), and take the glow strength, shadow
darkness and sky intensity from the same record.

**Watch for.** Report each bake's milliseconds in the statistics; a panorama at 2048 texels a
face costs many times a 512 one (the default).

**See also.** "Light a scene with image-based light from a procedural sky" and "Light a scene
from an HDR panorama the backend serves, fetched only when chosen" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-LightingAndEffects.md).

### Light a baked interior with a flat hemisphere ambient and no key light

**When you want this.** Part of a scene is a cave or hall whose light is baked into vertex
colours. The sky's image-based light and the sun would light it wrongly; a flat ambient of one
colour above and below, with no key light, shows the baked light exactly as it was made. The
same scene may switch to the outdoor light when a ridden vehicle leaves the interior's stretch
of its path.

**Code.**

```rust
// Pattern
use codebrix_webgpu_graphics::{AmbientLighting, Color4, SceneLighting};

fn interior_lighting(mut lighting: SceneLighting, colour: Color4, intensity: f32) -> SceneLighting {
    let flat = Color4::new(colour.r * intensity, colour.g * intensity, colour.b * intensity, 1.0);
    lighting.ambient = AmbientLighting::Hemisphere;
    lighting.ambient_color = flat;
    lighting.ambient_ground_color = Some(flat);
    lighting.light_intensity = 0.0;
    lighting.additional_lights.clear();
    lighting
}

/// Always without a stretch; in the orbit; and while the ridden vehicle is within from..to.
fn interior_holds(from: f32, to: f32, ridden: Option<f32>) -> bool {
    if from == 0.0 && to == 0.0 {
        return true;
    }
    ridden.is_none_or(|s| s >= from && s < to)
}

let lighting = match description.interior.as_ref().filter(|i| interior_holds(i.inside_from, i.inside_to, ridden_s)) {
    Some(i) => interior_lighting(prepared.lighting(), color(&i.ambient_colour), i.ambient_intensity),
    None => prepared.lighting(),
};
```

**Watch for.** Still water in such an interior reflects the ambient where nothing on screen is
reflected, which would look white; give the water its own copy of the lighting with the ambient
darkened to the cave's dark.

## Clocks and things that move

### Run the ride's motion on its own clock while the world keeps real time

**When you want this.** A speed control should speed up the RIDE - vehicles, the machine's clips,
spray bursts as a car passes, sparks - but not the world round it: trees, water ripples, mist and
glow pulses would look wrong at a faster pace. Pause stops both. A seek (`?t=`) must name a moment
of the ride's timetable at any speed. Keep a second clock that advances by the canvas clock's
delta times a rate, and snaps to the canvas time on the first frame and after a seek.

**Code.**

```rust
// Pattern
/// Motion-table seconds per real second at a speed setting (0.5, 1, 1.5).
pub fn ride_rate(speed: f64) -> f64 {
    if speed.is_finite() && speed > 0.0 { speed * 1.5 } else { 0.0 }
}

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct MotionClock {
    time: Option<f64>,
}

impl MotionClock {
    /// The ride's time and its step for a canvas frame at `time`, `delta` after the frame before
    /// (`previous`: that frame's time; None for the first), at `rate`.
    pub fn advance(&mut self, time: f64, delta: f64, previous: Option<f64>, rate: f64) -> (f64, f64) {
        // The canvas clock reports a delta of 0 with a moved time after a seek.
        let seek = previous.is_some_and(|p| delta == 0.0 && (time - p).abs() > 1e-9);
        let (now, step) = match self.time {
            Some(last) if !seek => {
                let step = delta.max(0.0) * rate.max(0.0);
                (last + step, step)
            }
            _ => (time, 0.0),
        };
        self.time = Some(now);
        (now, step)
    }
}

// In the frame:
let rate = ride_rate(controls.ride_speed);
let (ride_time, ride_delta) = self.motion_clock.advance(info.time, info.delta, info.previous_time, rate);
// Vehicles, the machine's clips and the ride camera's easing use ride_time / ride_delta;
// tree sway, water, mist and glows use info.time / info.delta.
```

```rust
// Pattern
#[test]
fn a_change_of_speed_carries_on_from_where_the_ride_is() {
    let mut clock = MotionClock::default();
    clock.advance(0.0, 0.0, None, 1.5);
    clock.advance(2.0, 2.0, Some(0.0), 1.5);
    let (time, _) = clock.advance(3.0, 1.0, Some(2.0), 3.0);
    assert!((time - 6.0).abs() < 1e-9, "no jump: 3 + 3");
}
```

The bar's Speed button cycles a signal through the settings; a query `speed=` picks the start.

**Watch for.** Anything integrated over the ride's delta (particle systems, eased cameras) must
accept larger steps at higher speeds: raise a particle system's `max_step` by the fastest rate.

### Move vehicles along sampled paths from a motion table

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer_actors.rs` (actors on paths that are formulas of time)

**When you want this.** A vehicle runs on a track a generator made: a long curve that no formula
describes, with its own banking. Serve the track as samples (position, tangent, up every few
centimetres) in a compact binary file, and the vehicle's timing as a table over a cycle: time to
arc length, plus optional light (0..1) and turn columns. The frontend reads both; each frame
gives arc length, then a frame on the path, then the vehicle's world matrix.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::{Mat4, Quat, Vec3};

pub struct TrackPath {
    pub closed: bool,
    pub length: f32,
    pub spacing: f32,
    pub positions: Vec<Vec3>,
    pub tangents: Vec<Vec3>,
    pub ups: Vec<Vec3>,
}

pub struct PathFrame {
    pub position: Vec3,
    pub tangent: Vec3,
    pub up: Vec3,
}

impl TrackPath {
    /// "PTH1", u16 major and minor version, u32 flags (bit 0 closed), u32 count, f32 length,
    /// f32 spacing, then nine f32 per sample.
    pub fn read(bytes: &[u8]) -> Result<TrackPath, String> {
        if bytes.len() < 24 || &bytes[0..4] != b"PTH1" {
            return Err("The path is not in the expected form.".to_string());
        }
        let u32_at = |at: usize| u32::from_le_bytes([bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]]);
        let f32_at = |at: usize| f32::from_le_bytes([bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]]);
        let count = u32_at(12) as usize;
        if count < 2 || bytes.len() != 24 + 36 * count {
            return Err(format!("The path holds {} bytes for {} samples.", bytes.len(), count));
        }
        let (mut positions, mut tangents, mut ups) = (Vec::with_capacity(count), Vec::with_capacity(count), Vec::with_capacity(count));
        for i in 0..count {
            let at = 24 + 36 * i;
            let v = |k: usize| Vec3::new(f32_at(at + 12 * k), f32_at(at + 12 * k + 4), f32_at(at + 12 * k + 8));
            positions.push(v(0));
            tangents.push(v(1));
            ups.push(v(2));
        }
        Ok(TrackPath { closed: u32_at(8) & 1 == 1, length: f32_at(16), spacing: f32_at(20), positions, tangents, ups })
    }

    /// Wrapped on a loop, clamped on an open path; linear between samples, re-normalised.
    pub fn frame_at(&self, s: f32) -> PathFrame {
        let n = self.positions.len();
        let s = if self.closed { s.rem_euclid(self.length) } else { s.clamp(0.0, self.length) };
        let f = s / self.spacing;
        let last = if self.closed { n - 1 } else { n - 2 };
        let i = (f.floor() as usize).min(last);
        let j = if self.closed { (i + 1) % n } else { i + 1 };
        let t = (f - i as f32).clamp(0.0, 1.0);
        PathFrame {
            position: self.positions[i].lerp(self.positions[j], t),
            tangent: self.tangents[i].lerp(self.tangents[j], t).normalize_or_zero(),
            up: self.ups[i].lerp(self.ups[j], t).normalize_or_zero(),
        }
    }
}

impl PathFrame {
    /// "tangent": +Z along the travel, +Y along the path's up (banking), turned about the up by
    /// `turn`; "plumb" (hanging from a cable): turned about +Y only, never pitching or rolling.
    pub fn vehicle_world(&self, facing: &str, turn: f32) -> Mat4 {
        if facing == "plumb" {
            return Mat4::from_rotation_translation(Quat::from_rotation_y(self.tangent.x.atan2(self.tangent.z) + turn), self.position);
        }
        let z = if turn != 0.0 { Quat::from_axis_angle(self.up.normalize_or(Vec3::Y), turn) * self.tangent } else { self.tangent };
        let x = self.up.cross(z).normalize_or_zero();
        let y = z.cross(x);
        Mat4::from_cols(x.extend(0.0), y.extend(0.0), z.extend(0.0), self.position.extend(1.0))
    }
}
```

```rust
// Pattern - the motion table and the frame
/// Arc length, light and turn at `time` (the cycle repeats; linear between rows).
pub fn motion_sample(motion: &SceneMotion, time: f64) -> MotionSample {
    if motion.times.is_empty() || motion.cycle_seconds <= 0.0 {
        return MotionSample { s: 0.0, light: 1.0, turn: 0.0 };
    }
    let t = ((time as f32 + motion.offset_seconds).rem_euclid(motion.cycle_seconds)).min(*motion.times.last().unwrap_or(&0.0));
    let i = motion.times.partition_point(|&x| x <= t).clamp(1, motion.times.len()) - 1;
    let j = (i + 1).min(motion.times.len() - 1);
    let f = if motion.times[j] > motion.times[i] { (t - motion.times[i]) / (motion.times[j] - motion.times[i]) } else { 0.0 };
    let read = |v: &[f32], missing: f32| match (v.get(i), v.get(j)) { (Some(a), Some(b)) => a + (b - a) * f, _ => missing };
    MotionSample { s: read(&motion.distances, 0.0), light: read(&motion.lights, 1.0), turn: read(&motion.turns, 0.0).to_radians() }
}

/// Speed along the path, m/s (central difference).
pub fn motion_speed(motion: &SceneMotion, time: f64) -> f32 {
    (motion_sample(motion, time + 0.025).s - motion_sample(motion, time - 0.025).s) / 0.05
}

for vehicle in vehicles.iter_mut() {
    vehicle.sample = motion_sample(&vehicle.motion, ride_time);
    let at = vehicle.path.frame_at(vehicle.sample.s);
    vehicle.position = at.position;
    vehicle.instance.world = at.vehicle_world(&vehicle.facing, vehicle.sample.turn);
}
```

A train is one vehicle per car with the same table and its own offset; block-spaced single cars
are the same table with `offset_seconds` apart.

**Watch for.** Fetch path files through the page's byte cache like model files; validate the
size against the count so a truncated file is an error, not garbage.

**See also.** "Move actors along paths that are a function of the scene time" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ScenesAndModels.md); "Run the ride's motion
on its own clock while the world keeps real time".

### Ride along on a node an animation clip moves, and carry instances on it

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/model_layer.rs` (a node's world position read from a posed instance)

**When you want this.** Some rides are not vehicles on paths but clips inside one model: a wheel
turning, swings flying out, a platform going round. Read the nodes the clips move every frame
with `get_node_world_matrix` and hang things on them: a ride-along camera (eye and look point in
the node's frame, the up leaning part way with the node), and MOUNTS - instances of other models
(figures that each play their own clip) placed every frame at `node x T(position + bob) x
R_y(facing) x S(scale)`.

**Code.**

```rust
// Pattern
#[derive(Clone, Copy)]
pub struct NodeRef {
    pub placement: usize,
    pub instance: usize,
    pub node: Option<usize>,
}

impl NodeRef {
    pub fn find(placements: &[Placement], placement: &str, instance: usize, node: Option<&str>) -> Result<NodeRef, String> {
        let index = placements.iter().position(|p| p.id == placement).ok_or_else(|| format!("No placement '{placement}'."))?;
        let found = placements[index].instances.get(instance).ok_or_else(|| format!("The placement '{placement}' has no instance {instance}."))?;
        let node = match node {
            Some(name) => Some(found.model().find_node(name).ok_or_else(|| format!("The model of '{placement}' has no node named '{name}'."))?),
            None => None,
        };
        Ok(NodeRef { placement: index, instance, node })
    }

    pub fn world(&self, placements: &[Placement]) -> Option<Mat4> {
        let instance = placements.get(self.placement)?.instances.get(self.instance)?;
        Some(match self.node {
            Some(node) => instance.get_node_world_matrix(node),
            None => instance.world,
        })
    }
}

/// The camera of a node ride this frame: eye, target, up.
pub fn node_ride_camera(ride: &NodeRide, placements: &[Placement]) -> Option<(Vec3, Vec3, Vec3)> {
    let world = ride.at.world(placements)?;
    let eye = world.transform_point3(ride.eye);
    let target = world.transform_point3(ride.look);
    let node_up = world.transform_vector3(Vec3::Y).normalize_or(Vec3::Y);
    let up = Vec3::Y.lerp(node_up, ride.lean).normalize_or(Vec3::Y);
    Some((eye, target, up))
}

/// Moves every mount (after this frame's clips have posed the frame node).
pub fn update_mounts(mounts: &[Mount], placements: &mut [Placement], time: f64) {
    for mount in mounts {
        let Some(frame) = mount.frame.and_then(|f| f.world(placements)) else { continue };
        let (amplitude, period, phase) = mount.bob;
        let bob = if amplitude != 0.0 && period > 0.0 { amplitude * (std::f64::consts::TAU * (time / period as f64 + phase as f64)).sin() as f32 } else { 0.0 };
        let local = Mat4::from_scale_rotation_translation(Vec3::splat(mount.scale), Quat::from_rotation_y(mount.facing), mount.position + Vec3::Y * bob);
        if let Some(instance) = placements.get_mut(mount.target.0).and_then(|p| p.instances.get_mut(mount.target.1)) {
            instance.world = frame * local;
        }
    }
}
```

Count node rides AFTER the scene's vehicles, so "Ride along", "Next car" and the glide work for
both with one index. The same `NodeRef` places glows on moving nodes and blob shadows under them
(fading as the node rises).

**Watch for.** Update mounts after the clips are posed and before drawing; a mounted figure's own
clip plays as an ordinary placement instance, so instances of one model still batch.

## Cameras

### Give each scene its own orbit limits, pan box and auto-orbit from its description

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/viewer.rs` (`OrbitController::new` with the default limits)

**When you want this.** Every scene needs a different orbit: how close and how far, how low and
how high, a box the target may be panned within (so a visitor cannot pan past the scene's edge),
an opening view and an auto-orbit speed. Put these in the scene's description and build the
controller from them; a fixed camera from the address (`yaw=`, `pitch=`, `distance=`, `still`)
switches the auto-orbit off for repeatable pictures.

**Code.**

```rust
// Pattern
use codebrix_webgpu_graphics::{Camera, OrbitCamera, OrbitController, OrbitLimits};

let c = &description.camera;
let mut orbit = OrbitCamera::new();
orbit.set_min_distance(c.min_distance.min(0.25));
orbit.target = vec3(&c.target);
orbit.set_distance(start.distance.unwrap_or(c.distance));
orbit.set_pitch(start.pitch.unwrap_or(c.pitch_degrees).to_radians());
orbit.yaw = start.yaw.unwrap_or(c.yaw_degrees).to_radians();
// The scene's own limits; the controller brings the starting pitch and distance within them.
let limits = OrbitLimits { min_pitch: c.min_pitch_degrees.to_radians(), max_pitch: c.max_pitch_degrees.to_radians(), min_distance: c.min_distance, max_distance: c.max_distance };
let mut controller = OrbitController::with_limits(orbit, limits);
if let (Some(min), Some(max)) = (c.pan_min.as_ref(), c.pan_max.as_ref()) {
    controller.pan_bounds = Some((vec3(min), vec3(max)));
}
controller.auto_orbit_start_yaw = orbit.yaw;
controller.auto_orbit_speed = c.auto_orbit_degrees_per_second.to_radians();
let fixed = start.yaw.is_some() || start.pitch.is_some() || start.distance.is_some() || start.still;
if fixed || c.auto_orbit_degrees_per_second == 0.0 {
    controller.set_auto_orbit(false);
}
let mut camera = Camera::new();
camera.field_of_view = c.field_of_view_degrees.to_radians();
camera.near_plane = c.near_plane;
camera.far_plane = c.far_plane;

// Every frame, orbiting:
controller.set_viewport(&camera, info.height as f32 / info.pixel_ratio.max(0.01) as f32);
controller.update(info.time);
controller.apply(&mut camera);
```

**Watch for.** Tell the controller the canvas's CSS height every frame (`set_viewport`), so a pan
moves the content exactly with the pointer on every screen.

**See also.** "Drive a camera with the OrbitController: orbit, pan, zoom, touch and auto-orbit" in
the CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ScenesAndModels.md); "Open a scene at a
fixed moment and camera from the address for repeatable pictures" in
BLUEPRINTS-Testing-FrontendNativeAndInPage.md.

### Keep a minimum horizontal field of view on tall phone canvases

**When you want this.** A camera's field of view is vertical. On a phone held upright the canvas
is tall and narrow, so a scene framed for a desktop is cropped at the sides. Give each scene a
narrowest horizontal field of view and widen the vertical one to keep it, up to a cap.

**Code.**

```rust
// Pattern
let aspect = info.width.max(1) as f32 / info.height.max(1) as f32;
let min_horizontal = description.camera.min_horizontal_field_of_view_degrees.to_radians();
camera.field_of_view = if min_horizontal > 0.0 {
    base_fov.max(2.0 * ((min_horizontal / 2.0).tan() / aspect).atan()).min(95f32.to_radians())
} else {
    base_fov
};
```

### Glide the camera between an orbit and a ride-along view instead of cutting

**When you want this.** Switching from orbiting a scene to riding in a vehicle (or from one car
to the next) should never cut. Record where the camera was when the mode changed, compute the
new mode's camera as usual every frame, and blend from the recorded pose to the live one over a
fixed time of REAL milliseconds (a paused clock still glides), eased in and out.

**Code.**

```rust
// Pattern
#[derive(Clone, Copy)]
struct Glide {
    eye: Vec3,
    forward: Vec3,
    up: Vec3,
    started_ms: f64,
    from_vehicle: Option<usize>,
    fov: f32,
}

fn ease_in_out(k: f32) -> f32 {
    let k = k.clamp(0.0, 1.0);
    if k < 0.5 { 4.0 * k * k * k } else { 1.0 - (-2.0 * k + 2.0).powi(3) / 2.0 }
}

fn turn_toward(a: Vec3, b: Vec3, k: f32) -> Vec3 {
    let rotation = Quat::from_rotation_arc(a.normalize_or(Vec3::NEG_Z), b.normalize_or(Vec3::NEG_Z));
    (Quat::IDENTITY.slerp(rotation, k) * a).normalize_or(b)
}

// When the wanted mode changes:
if wanted != self.mode {
    self.glide = Some(Glide { eye: self.camera.position, forward: (self.camera.target - self.camera.position).normalize_or(Vec3::NEG_Z), up: self.camera.up, started_ms: real_ms, from_vehicle: self.mode, fov: self.base_fov });
    self.mode = wanted;
}
// ...compute `live` (position, target, up) and `wanted_fov` for the current mode, then:
let mut glide_k = 1.0;
if let Some(glide) = self.glide {
    let k = ((real_ms - glide.started_ms) / 1000.0 / glide_seconds) as f32;
    if k >= 1.0 {
        self.glide = None;
    } else {
        glide_k = ease_in_out(k);
        let forward = turn_toward(glide.forward, (live.target - live.position).normalize_or(Vec3::NEG_Z), glide_k);
        live.position = glide.eye.lerp(live.position, glide_k);
        live.target = live.position + forward * 8.0;
        live.up = glide.up.lerp(live.up, glide_k).normalize_or(Vec3::Y);
    }
}
// "Inside" the vehicle once the glide is well under way, or until well out of the one left.
let inside = match (self.mode, self.glide) {
    (Some(v), _) if glide_k >= 0.7 => Some(v),
    (_, Some(glide)) if glide_k < 0.3 => glide.from_vehicle,
    _ => None,
};
let fov = match self.glide { Some(g) => g.fov + (wanted_fov - g.fov) * glide_k, None => wanted_fov };
```

**Watch for.** The eye moves on a straight line and the look turns by slerp, so the camera never
looks away from where it is going. Use `inside` (not the mode) to decide what is drawn for a
rider: inside variants, hidden own lamps.

### Ride a track with a camera that looks into the curves

**When you want this.** A camera rigidly fixed to a car looks at the rail in front and snaps
round every bend. A rider's eye instead looks along the track AHEAD - a reach that grows with
speed - so it turns into a curve a beat early; the horizon stays level on an unbanked ride or
banks with the track; the view widens a little with speed; and points of interest along the way
draw the look toward them when they are ahead and near. Everything eases on the ride's clock.

**Code.**

```rust
// Pattern
fn ease(dt: Option<f32>, tau: f32) -> f32 {
    match dt { Some(dt) if tau > 0.0 => 1.0 - (-dt / tau).exp(), _ => 1.0 }
}

pub fn track_view(path: &TrackPath, s: f32, speed: f32, eye: &TrackEye, points: &[Interest], state: &mut TrackLook, dt: Option<f32>) -> TrackView {
    let at = path.frame_at(s + eye.forward);
    let position = at.position + at.up * eye.up;
    // The look: three points over the track ahead, the reach growing with the speed.
    let reach = (speed.abs() * 0.6).clamp(eye.look_ahead * 0.4, eye.look_ahead);
    let mut sum = Vec3::ZERO;
    for (fraction, weight) in [(0.3f32, 0.4f32), (0.6, 0.35), (1.0, 0.25)] {
        let ahead = path.frame_at(s + eye.forward + reach * fraction);
        let point = ahead.position + ahead.up * eye.look_up;
        sum += (point - position).normalize_or(at.tangent) * weight;
    }
    // Never more than 50 degrees off the travel, never through the floor.
    let wanted = limit(sum.normalize_or(at.tangent), at.tangent, 50f32.to_radians());
    let look = match state.look { Some(previous) => slerp(previous, wanted, ease(dt, 0.15)), None => wanted };
    state.look = Some(look);
    // ...a point of interest ahead within its radius pulls the look (weight x nearness x pull,
    //    eased in over half a second, at most 35 degrees off the track look)
    let up = if eye.level {
        Vec3::Y
    } else {
        let up = match state.up { Some(previous) => slerp(previous, at.up, ease(dt, 0.1)), None => at.up };
        state.up = Some(up);
        up
    };
    let wanted_fov = if eye.fov_speed > 0.0 { eye.fov_widen * smooth(speed.abs() / eye.fov_speed) } else { 0.0 };
    state.fov_extra += (wanted_fov - state.fov_extra) * ease(dt, 0.5);
    TrackView { eye: position, target: position + look * 8.0, up, fov_extra: state.fov_extra, forward: at.tangent }
}
```

`dt` is the RIDE clock's step (None after a seek or on the first frame: snap), so the camera
keeps its shape at every speed and holds still while paused. For a vertical car, pull the look's
pitch down with the falling speed and let the eye lag a little above the car, swinging below as
the brake catches - the same eased pattern with the vertical speed as input.

**Watch for.** Reset the eased state when the camera changes vehicle, or the new car starts
looking where the old one did.

### Let a rider look around with a drag, relative to the moving vehicle

**When you want this.** A rider wants to look left at something as the car passes. A drag (left
button, one finger, a pen) turns a gaze offset - yaw and pitch RELATIVE TO THE CAR - that stays
where the rider leaves it; a double-click or double tap glides it back to straight ahead. The
offset is applied after the car's own view is resolved, so "left" on a hairpin is left of the car,
and the horizon never tilts with a turn of the head.

**The shape.** `LookOffset` keeps `wanted` and `shown` (eased toward wanted in about 60 ms of real
time), the pointers down, a possible tap, and a recentring glide. Its `input` takes the canvas
host's `CanvasInput`; the layer routes input to the orbit controller while orbiting and to the
gaze while riding. Limits are soft: linear to 65 percent of the limit, then an exponential
approach that never quite reaches it.

**Code.**

```rust
// Pattern
use codebrix_webgpu::{CanvasInput, PointerButton};

pub const YAW_LIMIT: f32 = 80.0;
pub const PITCH_LIMIT: f32 = 40.0;
const KNEE: f32 = 0.65;
const DEGREES_PER_PIXEL: f32 = 0.2;

/// `value` turned by `delta` within +-limit, held softly past the knee; a turn back is linear.
pub fn soft_turn(value: f32, delta: f32, limit: f32) -> f32 {
    let mut v = value.clamp(-limit, limit);
    let mut d = delta;
    if d == 0.0 {
        return v;
    }
    let sign = d.signum();
    if v * sign < 0.0 {
        if d.abs() <= v.abs() {
            return v + d;
        }
        d += v;
        v = 0.0;
    }
    let knee = limit * KNEE;
    let (from, by) = (v.abs(), d.abs());
    let linear = (knee - from).max(0.0);
    let out = if by <= linear { from + by } else { let start = from.max(knee); limit - (limit - start) * (-(by - linear) / (limit - knee)).exp() };
    sign * out
}

impl LookOffset {
    pub fn input(&mut self, input: &CanvasInput, now_ms: f64) -> bool {
        match *input {
            CanvasInput::PointerDown { x, y, pointer_id, button, .. } => {
                self.pointers.retain(|p| *p != pointer_id);
                self.pointers.push(pointer_id);
                if self.pointers.len() == 1 && button == PointerButton::Primary {
                    self.dragging = Some(pointer_id);
                    self.press = Some((pointer_id, now_ms, x, y, 0.0));
                } else {
                    // A second finger ends the look (no pinch while riding).
                    self.dragging = None;
                    self.press = None;
                }
                false
            }
            CanvasInput::PointerMove { dx, dy, pressed, pointer_id, buttons, .. } => {
                if self.dragging != Some(pointer_id) || !pressed || !buttons.primary() || self.pointers.len() != 1 {
                    return false;
                }
                if let Some(press) = self.press.as_mut() {
                    press.4 += (dx * dx + dy * dy).sqrt();
                }
                // The content follows the pointer: drag right looks left, drag down looks up.
                self.turn(-dx as f32 * DEGREES_PER_PIXEL, dy as f32 * DEGREES_PER_PIXEL);
                true
            }
            CanvasInput::PointerUp { x, y, pointer_id, .. } => {
                self.pointers.retain(|p| *p != pointer_id);
                if self.dragging == Some(pointer_id) {
                    self.dragging = None;
                }
                let Some(press) = self.press.take().filter(|p| p.0 == pointer_id) else { return false };
                if press.4 > 10.0 || now_ms - press.1 > 250.0 {
                    self.last_tap = None;
                    return false;
                }
                let double = self.last_tap.is_some_and(|(at, tx, ty)| now_ms - at <= 350.0 && ((x - tx).powi(2) + (y - ty).powi(2)).sqrt() <= 24.0);
                if double {
                    self.last_tap = None;
                    self.recentre(now_ms);
                    return true;
                }
                self.last_tap = Some((now_ms, x, y));
                false
            }
            _ => false,
        }
    }
}
```

`look_around(eye, look_at, up, car_forward, yaw, pitch)` then builds the final look: straight
ahead is the car's forward laid into the view's horizon (`up`), the view's own turn off the car
(into a curve, toward a point of interest) fades in proportion as the gaze turns away, the car's
slope fades with the cosine of the gaze's yaw (looking sideways from a climbing car is looking
level), and the whole look stays within 75 degrees of the horizon. With no gaze it returns the
view unchanged.

**Watch for.**
- Leaving the ride clears the gaze; moving to the next car keeps it.
- Keyboard looks (Shift with the arrows) go through the same soft turn as running totals from
  the page (see "Read the page's controls into a plain frame state, and send one-shot commands
  as counters" in BLUEPRINTS-StateAndDataFlow.md).
- Write the gaze's behaviour as unit tests with synthetic `CanvasInput` events: the limit is
  never reached, a turn back answers at once, a second finger ends the look, two slow clicks do
  not recentre.

### Fly the camera to a chosen landmark through orbit poses, then open its page

**When you want this.** An overview scene (a map in 3D) lists landmarks; choosing one should fly
the camera down to that landmark's own opening view and then open its page, so the page begins
on the very view the flight ended on. Interpolating eye positions in a straight line dips through
scenery and looks away; interpolate ORBIT POSES instead: the target slides, the distance shrinks
geometrically, the yaw turns the short way round, the pitch follows a little late.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::Vec3;
use codebrix_webgpu_graphics::OrbitCamera;

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct OrbitPose {
    pub target: Vec3,
    pub distance: f32,
    pub yaw: f32,
    pub pitch: f32,
}

impl OrbitPose {
    pub fn of(orbit: &OrbitCamera) -> OrbitPose {
        OrbitPose { target: orbit.target, distance: orbit.distance(), yaw: orbit.yaw, pitch: orbit.pitch() }
    }
    pub fn eye(&self) -> Vec3 {
        OrbitCamera::orbit_position(self.target, self.distance, self.yaw, self.pitch)
    }
}

pub struct FlyTo {
    pub from: OrbitPose,
    pub to: OrbitPose,
    pub seconds: f32,
}

impl FlyTo {
    pub fn progress(&self, elapsed: f32) -> f32 {
        if self.seconds <= 0.0 { 1.0 } else { (elapsed / self.seconds).clamp(0.0, 1.0) }
    }
    pub fn pose(&self, k: f32) -> OrbitPose {
        let e = ease_in_out(k);
        let p = ease_in_out(k.powf(1.25));
        let mut turn = (self.to.yaw - self.from.yaw).rem_euclid(std::f32::consts::TAU);
        if turn > std::f32::consts::PI {
            turn -= std::f32::consts::TAU;
        }
        let ratio = self.to.distance.max(0.01) / self.from.distance.max(0.01);
        OrbitPose {
            target: self.from.target.lerp(self.to.target, e),
            distance: self.from.distance * ratio.powf(e),
            yaw: self.from.yaw + turn * e,
            pitch: self.from.pitch + (self.to.pitch - self.from.pitch) * p,
        }
    }
}
```

The drawing core takes a placed camera in place of the orbit (`place_camera(Some((eye, target)))`,
the orbit then ignoring input). The overview's layer starts the flight from the orbit as it
stands when a landmark is chosen, places the camera each frame at `pose(progress)`, and sets an
`arrived` signal at the end; the page's effect then pushes the route:

```rust
// Pattern
let navigator = use_navigator();
use_effect(move || {
    if let Some(arrived) = (map_link.arrived)() {
        if let Some((_, href)) = hrefs.iter().find(|(index, _)| *index == arrived) {
            navigator.push(href.as_str());
        }
    }
});
```

**Watch for.** With reduced motion asked for (`matchMedia("(prefers-reduced-motion: reduce)")`),
make the flight zero seconds: the page opens at once. While flying, fade the other labels and
take no input.

## Lights, glows and particles that answer the scene

### Rebuild glows every frame from sources that follow, answer and fade

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/glow.rs` (fixed glows with pulses)

**When you want this.** Glows in an animated scene move: a lamp on a car's nose travels and turns
with it, a lantern at a station brightens as a car comes near, and a glow the camera passes
through would wash out the whole view. Keep the description's glows as SOURCES and build the
crate's `Glow` list from them every frame. The crate's glows are round; an upright glow (a light
standing up a seam) is a column of round ones, a flat pool on the ground one dimmer glow just
above it.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::Vec3;
use codebrix_webgpu_graphics::{Glow, GlowPulse};

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct HaloQuad {
    pub centre: [f32; 4],  // xyz, w radius
    pub colour: [f32; 4],  // rgb linear, a intensity
    pub pulse: [f32; 4],   // x period (0 steady), y phase, z shape (0 round, 1 flat, 2 upright), w upright half-height in radii
}

pub fn add_glows(sprite: &HaloQuad, strength: f32, out: &mut Vec<Glow>) {
    let centre = Vec3::new(sprite.centre[0], sprite.centre[1], sprite.centre[2]);
    let radius = sprite.centre[3].max(1e-3);
    let colour = Vec3::new(sprite.colour[0], sprite.colour[1], sprite.colour[2]);
    let intensity = sprite.colour[3] * strength;
    if intensity <= 0.0 {
        return;
    }
    let pulse = (sprite.pulse[0] > 0.0).then(|| GlowPulse { rate: 1.0 / sprite.pulse[0], depth: 0.35, phase: sprite.pulse[1].rem_euclid(1.0) });
    let make = |position: Vec3, size: f32, intensity: f32| {
        let glow = Glow::new(position, size, colour, intensity);
        match pulse {
            Some(p) => glow.with_pulse(p),
            None => glow,
        }
    };
    if sprite.pulse[2] > 1.5 {
        let half = radius * sprite.pulse[3].max(1.0);
        let count = ((half / radius).ceil() as usize).clamp(1, 12);
        for k in 0..count {
            let y = if count == 1 { 0.0 } else { -half + radius + (2.0 * (half - radius)) * k as f32 / (count - 1) as f32 };
            out.push(make(centre + Vec3::Y * y, 2.0 * radius, intensity));
        }
    } else if sprite.pulse[2] > 0.5 {
        out.push(make(centre + Vec3::Y * radius * 0.2, 2.0 * radius, intensity * 0.6));
    } else {
        out.push(make(centre, 2.0 * radius, intensity));
    }
}

/// 1 beyond 1.6 radii from the eye, 0 within 0.4 of a radius, smooth between.
pub fn near_fade(eye: Vec3, sprite: &HaloQuad) -> f32 {
    let radius = sprite.centre[3].max(1e-3);
    let distance = eye.distance(Vec3::new(sprite.centre[0], sprite.centre[1], sprite.centre[2]));
    let x = ((distance - 0.4 * radius) / (1.2 * radius)).clamp(0.0, 1.0);
    x * x * (3.0 - 2.0 * x)
}
```

```rust
// Pattern - every frame
let mut sprites = Vec::with_capacity(sources.len());
for source in sources.iter().filter(|g| group_visible(&groups, &g.group)) {
    let mut sprite = source.sprite;
    if let Some(index) = source.vehicle {
        if source.hide_when_riding && inside == Some(index) {
            continue;
        }
        let v = &vehicles[index];
        let near = if source.follow {
            // The offset turns with the vehicle (a lamp on its nose).
            let at = v.position + v.instance.world.transform_vector3(source.offset);
            sprite.centre = [at.x, at.y, at.z, sprite.centre[3]];
            1.0
        } else {
            nearness(v.position.distance(source.offset), source.reach)
        };
        sprite.colour[3] *= source.rest + (1.0 - source.rest) * v.sample.light * near;
    }
    sprite.colour[3] *= near_fade(camera.position, &sprite);
    if sprite.colour[3] > 0.001 {
        sprites.push(sprite);
    }
}
let mut glows = Vec::with_capacity(sprites.len());
for sprite in &sprites {
    add_glows(sprite, time_of_day_glow_strength * page_glow_scale, &mut glows);
}
```

**Watch for.** Hide a vehicle's own lamps while the camera rides in it; the glow would sit in
front of the lens.

**See also.** "Add glows in the 3D scene and bloom on the HDR path" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-LightingAndEffects.md); "Glide the camera
between an orbit and a ride-along view instead of cutting" (where `inside` comes from).

### Pin a glow to a skinned figure's joint from a point given in its rest pose

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/lights.rs` (a light following a bone with a fixed world offset)

**When you want this.** The description says where an effect sits in the figure's REST pose (a
lamp in a figure's hand, in world units as the figure is placed). As the clip moves the joint,
the effect must stay exactly where the skinned mesh puts that point. Convert the rest-pose point
into the joint's own space once - through the skin's inverse bind matrix - then carry it by the
joint's world matrix every frame.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::{Mat4, Quat, Vec3};
use codebrix_webgpu_graphics::{Model, ModelInstance};

pub struct Attachment {
    pub node: usize,
    pub local: Vec3,
}

pub fn attach(model: &Model, node: &str, position: Vec3, yaw: f32, scale: f32, rest: Vec3) -> Option<Attachment> {
    let index = model.find_node(node)?;
    let world = Mat4::from_scale_rotation_translation(Vec3::splat(scale), Quat::from_rotation_y(yaw), position);
    let in_model = world.inverse().transform_point3(rest);
    let bind = model.skins().iter().find_map(|skin| skin.joints.iter().position(|&j| j == index).and_then(|j| skin.inverse_bind_matrices.get(j).copied()));
    let local = match bind {
        // A joint: carried as the skinned mesh is.
        Some(inverse_bind) => inverse_bind.transform_point3(in_model),
        // Any other node: by its rest transform.
        None => {
            let figure: ModelInstance = model.create_instance_at(world);
            figure.get_node_world_matrix(index).inverse().transform_point3(rest)
        }
    };
    Some(Attachment { node: index, local })
}

/// Where the attached point is this frame (after the clips have posed the instance).
pub fn attached_centre(instance: &ModelInstance, attachment: &Attachment) -> Vec3 {
    instance.get_node_world_matrix(attachment.node).transform_point3(attachment.local)
}
```

**Watch for.** Read the joint after this frame's animation update; skip it when the placement is
hidden.

**See also.** "Attach a light to a moving bone of an animated model" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-LightingAndEffects.md).

### Brighten a model with a vehicle's light by easing its instances' emissive strength

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/glow.rs` (emissive strength set from a slider)

**When you want this.** Something in the scene answers a vehicle - a sign that glows brighter
as its car comes by, a gate that lights as a train comes near. The level is the vehicle's light
(from its motion table) times its nearness to the thing, never below a rest level, scaled by the
time of day, and EASED so it never pops. One placement's instances take an emissive strength that
follows the level through a list of strengths; or a set of placements (dimmest first) of which
one is drawn; and while the camera is inside (riding that vehicle, or within a capsule) an
"inside" placement is drawn instead.

**Code.**

```rust
// Pattern
fn nearness(distance: f32, reach: f32) -> f32 {
    if reach <= 0.0 {
        return 1.0;
    }
    let x = ((distance - reach * 0.15) / (reach * 0.85)).clamp(0.0, 1.0);
    1.0 - x * x * (3.0 - 2.0 * x)
}

/// The strength at `level` (0..1) of evenly spaced strengths, linear between them.
fn strength_at(strengths: &[f32], level: f32) -> f32 {
    match strengths {
        [] => 1.0,
        [only] => *only,
        _ => {
            let x = level.clamp(0.0, 1.0) * (strengths.len() - 1) as f32;
            let i = (x.floor() as usize).min(strengths.len() - 2);
            strengths[i] + (strengths[i + 1] - strengths[i]) * (x - i as f32)
        }
    }
}

for set in variants.iter_mut() {
    let lit = match set.vehicle.and_then(|v| vehicles.get(v)) {
        Some(v) => set.rest + (1.0 - set.rest) * v.sample.light * nearness(v.position.distance(set.centre), set.reach),
        None => set.rest,
    };
    let target = (lit * time_of_day_strength).clamp(0.0, 1.0);
    match ride_dt {
        Some(dt) if set.started => set.level += (target - set.level) * (1.0 - (-(dt as f32) / set.ease.max(0.01)).exp()),
        _ => set.level = target,
    }
    set.started = true;
    let last = set.levels.len().saturating_sub(1);
    let level = ((set.level * last as f32).round() as usize).min(last);
    let in_shell = set.capsule.is_some_and(|c| in_capsule(camera.position, c));
    let pick = match set.inside {
        Some(shell) if (inside.is_some() && set.inside_vehicle == inside) || in_shell => Some(shell),
        _ => set.levels.get(level).copied(),
    };
    if !set.strengths.is_empty() {
        let emissive = strength_at(&set.strengths, set.level);
        if let Some(placement) = set.levels.first().and_then(|&index| placements.get_mut(index)) {
            for instance in placement.instances.iter_mut() {
                instance.emissive_strength = emissive;
            }
        }
    }
    for &index in set.levels.iter().chain(set.inside.iter()) {
        placements[index].shown = Some(index) == pick;
    }
}

/// True when `point` lies within the capsule from a to b.
pub fn in_capsule(point: Vec3, (a, b, radius): (Vec3, Vec3, f32)) -> bool {
    let ab = b - a;
    let k = if ab.length_squared() > 0.0 { ((point - a).dot(ab) / ab.length_squared()).clamp(0.0, 1.0) } else { 0.0 };
    point.distance(a + ab * k) <= radius
}
```

**Watch for.** Ease on the ride's clock step, so the shape is the same at every speed; snap on the
first frame and after a seek (`ride_dt` None). A translucent shell seen from inside washes out the
view: swap it for an inside version (edges only) while the eye is in it.

### Stream sparks from moving nodes, one particle system per anchor

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/particles.rs` (one emitter moved in a circle)

**When you want this.** Sparks should trail behind several moving seats. Give each anchor its
OWN particle system and move its emitter to the node every frame: the crate spreads a step's
spawns along the emitter's path, so each stream trails behind its seat. Emit only while the
anchor moves fast enough, at a rate that follows its speed, and step the systems by the ride's
delta (paused: frozen; faster: the trail keeps its length).

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::{Mat4, Vec3};
use codebrix_webgpu_graphics::{EmitterShape, GlowBlend, ParticleEmitter, ParticleSettings, ParticleSystemOptions};

/// The crate's default longest step (0.1 s) times the fastest ride rate (2.25).
const MAX_STEP_SECONDS: f32 = 0.225;

for (k, name) in description.anchors.iter().enumerate() {
    let at = NodeRef::find(placements, &description.placement, 0, Some(name))?;
    let mut system = graphics.create_particle_system(&ParticleSystemOptions { capacity, seed: 11 + k as u32, blend: GlowBlend::Additive, max_step: MAX_STEP_SECONDS, label: Some(format!("sparks {k}")) }).map_err(|e| e.to_string())?;
    system.emitter = ParticleEmitter { shape: EmitterShape::Sphere { radius: 0.08 }, position: Vec3::ZERO, direction: Vec3::Y, spread: std::f32::consts::PI, rate: 0.0, speed_min: 0.0, speed_max: description.random_speed, lifetime_min: lives.0, lifetime_max: lives.1 };
    system.settings = ParticleSettings { acceleration: Vec3::new(0.0, -description.gravity, 0.0), drag: description.drag, size_at_birth: size_max, size_at_death: size_min, color_at_birth: colours[k % colours.len()], color_at_death: colours[(k + 1) % colours.len()], opacity_at_birth: 1.0, opacity_at_death: 1.0, intensity: description.intensity, fade_out: 0.3 };
    anchors.push(Anchor { at, system, last: None, emit: 0.0 });
}

// Every frame, outside any pass, after the clips have posed the nodes:
for anchor in anchors.iter_mut() {
    let Some(world) = anchor.at.world(placements) else { continue };
    let position = world.transform_point3(Vec3::ZERO);
    if ride_delta > 0.0 {
        let speed = anchor.last.map_or(0.0, |last| last.distance(position) / ride_delta as f32);
        let fraction = speed / full_speed;
        anchor.emit = if fraction < min_speed_fraction { 0.0 } else { fraction.min(1.0) };
        anchor.last = Some(position);
    }
    anchor.system.emitter.place(Mat4::from_translation(position));
    anchor.system.emitter.rate = emit_per_second * anchor.emit * time_of_day_rate;
    anchor.system.update(graphics_frame, ride_delta)?;
}
// In pass B, after the glows: anchor.system.draw(&mut pass, &camera)?
```

**Watch for.** A seek does not rewind a particle system; the sparks carry on from where the
anchors are. `alive_at_most()` and `capacity()` summed over the anchors make a cheap statistic.

**See also.** "Run GPU particle systems on the canvas clock" in the CodeBrix.WebPlatform.WebGpu
blueprints (BLUEPRINTS-LightingAndEffects.md); "Ride along on a node an animation clip moves, and
carry instances on it" (`NodeRef`).

### Burst spray when a vehicle passes a point of its path

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/particles.rs` (bursts where the visitor clicks)

**When you want this.** A boat hits a drop and white water flies up. Each spray watches some
vehicles and an arc length: when a vehicle steps FORWARD over that arc length between two
frames of the ride's time, the spray bursts. A motion table that snaps back to zero at the end
of a cycle, a seek, or a rollback must not count as a pass.

**Code.**

```rust
// Pattern
/// Faster than this along the path is a jump, never a pass (m/s of ride time).
const MOST_PLAUSIBLE_SPEED: f32 = 70.0;

/// True when a vehicle at `from` and now at `to`, `seconds` later, moved forward over `s` on a
/// path that wraps at `length` (no wrap when 0).
fn crossed(from: f32, to: f32, s: f32, length: f32, seconds: f32) -> bool {
    let forward = if length > 0.0 { (to - from).rem_euclid(length) } else { to - from };
    if forward <= 0.0 || forward > MOST_PLAUSIBLE_SPEED * seconds.max(0.0) + 1.0 || (length > 0.0 && forward > 0.5 * length) {
        return false;
    }
    let ahead = if length > 0.0 { (s - from).rem_euclid(length) } else { s - from };
    ahead > 0.0 && ahead <= forward
}

// Every frame, before the pass that draws the spray:
if let Some(last) = last_ride_time.filter(|l| *l < ride_time && ride_time - *l < 1.5) {
    let passed = riders.iter().filter(|r| spray.vehicles.iter().any(|v| v == r.id)).any(|r| crossed(motion_sample(r.motion, last).s, motion_sample(r.motion, ride_time).s, spray.s, r.length, (ride_time - last) as f32));
    if passed {
        spray.system.burst(spray.count as u32);
    }
}
spray.system.update(graphics_frame, info.delta)?;
```

Set the system up ballistically from the wanted height: launch speed `sqrt(2 g h)`, lifetime
`2 v / g`, gravity in `settings.acceleration`. Particles are unlit, so scale their colour and rate
by a per-time-of-day factor, or a night's mist glows white.

**Watch for.** The bursts follow the ride's time; the droplets follow the canvas clock's delta
(water keeps its natural pace at every speed). Keep the crossing rule in a pure function with
unit tests: a wrap past the end counts, a snap back to zero does not.

## Water, shadows and light shafts

### Replace a model's stand-in water with the water renderer's surface

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/water_pond.rs` (a pool the demo builds itself)

**When you want this.** Models made in a modelling tool carry a flat stand-in for each still pond
or lake. The crate's water renderer draws a far better surface - refraction by real depth,
caustics, reflections - as a level rectangle. Describe the rectangle (centre, size, rotation,
look) beside the placement, hide the stand-in node by name, and let opaque ground above the level
hide the rectangle's corners. One rectangle may cover several bodies at one level.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::{Vec2, Vec3};
use codebrix_webgpu_graphics::{WaterDetail, WaterFrame, WaterLook, WaterSurface};

// The placement lists the stand-in in its hidden nodes (set_node_visible_named(node, false)).
let renderer = graphics.create_water_renderer().map_err(|e| e.to_string())?;
let surfaces: Vec<WaterSurface> = set.surfaces.iter().map(|s| {
    let look = WaterLook { absorption: Vec3::new(s.absorption.r, s.absorption.g, s.absorption.b), scattering_color: Vec3::new(s.scattering.r, s.scattering.g, s.scattering.b), turbidity: s.turbidity, reflectivity: s.reflectivity, ..WaterLook::default() };
    // About one grid cell per two metres.
    let grid = ((s.size_x.max(s.size_z) / 2.0).ceil() as u32).clamp(8, 96);
    WaterSurface { center: vec3(&s.centre), size: Vec2::new(s.size_x, s.size_z), rotation: s.rotation_degrees.to_radians(), grid, detail: WaterDetail { strength: s.ripple * 0.25, ..WaterDetail::default() }, look, ..WaterSurface::default() }
}).collect();

// After pass A: renderer.capture_scene(graphics_frame, &hdr)?; then in pass B:
let frame = WaterFrame { camera: &camera, lighting: Some(&water_lighting), time, sun_shadow: None };
for surface in &surfaces {
    renderer.draw(&mut pass, &frame, surface)?;
}
```

**Watch for.** The crate's water is still and level; rivers and falls stay the model's own
surfaces (animated with a morph clip, for example). Check in the backend's tests that every node a
placement hides exists in its model.

**See also.** "Simulate a pool of water and draw it with the water renderer" and "Set the water's
look, rain and an island" in the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-LightingAndEffects.md); "Order a full frame: opaque, ground decals, sky, water,
blended, effects, tone map".

### Draw soft blob shadows with your own multiplied pass

**When you want this.** Hundreds of trees, rocks and moving vehicles need a soft contact shadow,
and the ground round the scene needs a tint per time of day. Real shadow maps for all of them are
costly; soft discs MULTIPLIED into the HDR picture after the opaque parts are cheap, look right
from far away, and can be moved every frame.

**The shape.** A `#[repr(C)]` disc (centre and radius, darkness and tint) in a storage buffer,
one uniform block with the view-projection, a pipeline with `BlendPreset::Multiply` and a
read-only depth, and one instanced draw of six vertices per disc. The buffer grows to the next
power of two when the set outgrows it. A negative darkness marks the ground-tint disc.

**Code.**

```rust
// Pattern
use codebrix_webgpu::glam::Mat4;
use codebrix_webgpu::wgpu;
use codebrix_webgpu_graphics::{bytemuck, BindingEntry, BindingLayoutEntry, BlendPreset, Camera, ColorTargetOptions, DepthOptions, DepthPreset, DrawOptions, GpuBindGroup, GpuBindGroupLayout, GpuBuffer, GpuRenderPipeline, GraphicsContext, GraphicsException, RenderPass};

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct GroundShadow {
    /// xyz centre on the ground, w radius.
    pub centre: [f32; 4],
    /// x darkness (negative: the tint disc), yzw the tint (linear).
    pub look: [f32; 4],
}
// SAFETY: eight f32, #[repr(C)], no padding.
unsafe impl bytemuck::Zeroable for GroundShadow {}
unsafe impl bytemuck::Pod for GroundShadow {}

#[repr(C)]
#[derive(Clone, Copy, Debug)]
struct Globals {
    view_proj: [f32; 16],
    params: [f32; 4],
}
unsafe impl bytemuck::Zeroable for Globals {}
unsafe impl bytemuck::Pod for Globals {}

pub struct ShadowLayer {
    graphics: GraphicsContext,
    pipeline: GpuRenderPipeline,
    layout: GpuBindGroupLayout,
    globals: GpuBuffer,
    discs: GpuBuffer,
    group: GpuBindGroup,
    capacity: usize,
    count: u32,
}

impl ShadowLayer {
    pub fn new(graphics: &GraphicsContext, format: wgpu::TextureFormat, depth: wgpu::TextureFormat) -> Result<ShadowLayer, GraphicsException> {
        let shader = graphics.create_shader(include_str!("shadow.wgsl"), Some("blob shadows"));
        let layout = graphics.create_bind_group_layout(Some("blob shadows"), &[BindingLayoutEntry::uniform(0, wgpu::ShaderStages::VERTEX | wgpu::ShaderStages::FRAGMENT), BindingLayoutEntry::storage(1, wgpu::ShaderStages::VERTEX, true)]);
        let pipeline = graphics
            .create_render_pipeline(&shader)
            .with_color_target(format, ColorTargetOptions::blended(BlendPreset::Multiply))
            .with_depth(depth, DepthOptions { preset: DepthPreset::ReadOnly, ..DepthOptions::default() })
            .with_bind_group_layouts(&[&layout])
            .with_label("blob shadows")
            .build()?;
        let globals = graphics.create_uniform_buffer(std::mem::size_of::<Globals>() as u64, Some("shadow globals"))?;
        let capacity = 64;
        let discs = graphics.create_storage_buffer((capacity * std::mem::size_of::<GroundShadow>()) as u64, Some("blob shadows"))?;
        let group = graphics.create_bind_group(&layout, Some("blob shadows"), &[BindingEntry::for_buffer(0, &globals), BindingEntry::for_buffer(1, &discs)]);
        Ok(ShadowLayer { graphics: graphics.clone(), pipeline, layout, globals, discs, group, capacity, count: 0 })
    }

    /// Replaces the discs (when the set changes; moving ones every frame).
    pub fn set(&mut self, discs: &[GroundShadow]) -> Result<(), GraphicsException> {
        if discs.len() > self.capacity {
            self.capacity = discs.len().next_power_of_two();
            self.discs = self.graphics.create_storage_buffer((self.capacity * std::mem::size_of::<GroundShadow>()) as u64, Some("blob shadows"))?;
            self.group = self.graphics.create_bind_group(&self.layout, Some("blob shadows"), &[BindingEntry::for_buffer(0, &self.globals), BindingEntry::for_buffer(1, &self.discs)]);
        }
        if !discs.is_empty() {
            self.discs.write(discs, 0)?;
        }
        self.count = discs.len() as u32;
        Ok(())
    }

    pub fn draw(&mut self, pass: &mut RenderPass<'_>, camera: &Camera, aspect: f32, darkness: f32) -> Result<(), GraphicsException> {
        if self.count == 0 {
            return Ok(());
        }
        let view_proj: Mat4 = camera.get_view_projection_matrix(aspect);
        self.globals.write_value(&Globals { view_proj: view_proj.to_cols_array(), params: [darkness, 0.0, 0.0, 0.0] }, 0)?;
        pass.set_pipeline(&self.pipeline);
        pass.set_bind_group(0, &self.group);
        pass.draw(6, DrawOptions { instance_count: self.count, ..DrawOptions::default() });
        Ok(())
    }
}
```

```wgsl
// Pattern
struct Globals {
    view_proj: mat4x4<f32>,
    params: vec4<f32>,  // x: the shadows' darkness scale
};
struct Disc {
    centre: vec4<f32>,  // xyz centre, w radius
    look: vec4<f32>,    // x darkness (< 0: the tint disc), yzw tint
};
@group(0) @binding(0) var<uniform> globals: Globals;
@group(0) @binding(1) var<storage, read> discs: array<Disc>;

struct VertexOutput {
    @builtin(position) clip: vec4<f32>,
    @location(0) corner: vec2<f32>,
    @location(1) look: vec4<f32>,
};

@vertex
fn vs_main(@builtin(vertex_index) vertex: u32, @builtin(instance_index) instance: u32) -> VertexOutput {
    var corners = array<vec2<f32>, 6>(vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, 1.0), vec2<f32>(1.0, -1.0), vec2<f32>(-1.0, -1.0), vec2<f32>(-1.0, 1.0), vec2<f32>(1.0, 1.0));
    let disc = discs[instance];
    let corner = corners[vertex];
    // Lie a little above the ground so the depth test keeps the disc visible.
    let lift = select(0.03, 0.01, disc.look.x < 0.0);
    let world = disc.centre.xyz + vec3<f32>(corner.x * disc.centre.w, lift, corner.y * disc.centre.w);
    var output: VertexOutput;
    output.clip = globals.view_proj * vec4<f32>(world, 1.0);
    output.corner = corner;
    output.look = disc.look;
    return output;
}

@fragment
fn fs_main(input: VertexOutput) -> @location(0) vec4<f32> {
    let d = length(input.corner);
    if (d >= 1.0) {
        discard;
    }
    if (input.look.x < 0.0) {
        let t = 1.0 - smoothstep(0.8, 1.0, d);
        return vec4<f32>(mix(vec3<f32>(1.0), input.look.yzw, t), 1.0);
    }
    let shade = input.look.x * globals.params.x * pow(1.0 - smoothstep(0.0, 1.0, d), 1.5);
    return vec4<f32>(vec3<f32>(1.0 - clamp(shade, 0.0, 0.9)), 1.0);
}
```

A moving vehicle's disc fades and spreads as it climbs; rebuild the static discs only when the
groups or the time of day change, and add the moving ones to a copy every frame:

```rust
// Pattern
pub fn vehicle_shadow(position: Vec3, radius: f32, ground: f32) -> Option<GroundShadow> {
    let height = (position.y - ground).max(0.0);
    let fade = (1.0 - height / 18.0).clamp(0.0, 1.0);
    if fade <= 0.03 || radius <= 0.0 {
        return None;
    }
    let spread = radius * (1.0 + height * 0.05);
    Some(GroundShadow { centre: [position.x, ground, position.z, spread], look: [0.6 * fade, 0.0, 0.0, 0.0] })
}
```

**Watch for.** Draw the discs after `end_opaque` and before the sky; when the ground itself is
part of a model with blended parts (drawn after the sky), draw them after `end_blended` instead,
or the ground covers them.

**See also.** "Order a full frame: opaque, ground decals, sky, water, blended, effects, tone
map"; "Cast sun shadows over a region
and spotlight shadows" in the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-LightingAndEffects.md) for the Graphics crate's own shadow maps.

### Draw soft light shafts as camera-facing beams with additive blending

**When you want this.** Sunlight slanting through a canopy, a searchlight's beam: long soft
shafts that must look the same from every side. Each beam is a quad along its axis, turned about
the axis to face the camera, ADDED to the HDR picture, fading at both ends and edges and when
seen end-on.

**Code.**

```rust
// Pattern
let blend = wgpu::BlendState {
    color: wgpu::BlendComponent { src_factor: wgpu::BlendFactor::One, dst_factor: wgpu::BlendFactor::One, operation: wgpu::BlendOperation::Add },
    alpha: wgpu::BlendComponent { src_factor: wgpu::BlendFactor::Zero, dst_factor: wgpu::BlendFactor::One, operation: wgpu::BlendOperation::Add },
};
let pipeline = graphics
    .create_render_pipeline(&shader)
    .with_color_target(format, ColorTargetOptions { custom_blend: Some(blend), ..ColorTargetOptions::default() })
    .with_depth(depth, DepthOptions { preset: DepthPreset::ReadOnly, ..DepthOptions::default() })
    .with_bind_group_layouts(&[&layout])
    .with_label("light beams")
    .build()?;

// Draw: rewrite the storage buffer only when the time of day (which beams show) changes.
if self.loaded.as_deref() != Some(time_name) {
    let shown: Vec<Beam> = self.beams.iter().filter(|(_, times)| times.is_empty() || times.iter().any(|t| t == time_name)).map(|(b, _)| *b).collect();
    if !shown.is_empty() {
        self.buffer.write(&shown, 0)?;
    }
    self.count = shown.len() as u32;
    self.loaded = Some(time_name.to_string());
}
self.globals.write_value(&Globals { view_proj: view_proj.to_cols_array(), eye: [camera.position.x, camera.position.y, camera.position.z, strength] }, 0)?;
pass.set_pipeline(&self.pipeline);
pass.set_bind_group(0, &self.group);
pass.draw(6, DrawOptions { instance_count: self.count, ..DrawOptions::default() });
```

```wgsl
// Pattern
struct Globals { view_proj: mat4x4<f32>, eye: vec4<f32> };   // eye.w: strength
struct Beam { centre: vec4<f32>, axis: vec4<f32>, colour: vec4<f32> };  // w: half length, half width, intensity
@group(0) @binding(0) var<uniform> globals: Globals;
@group(0) @binding(1) var<storage, read> beams: array<Beam>;

struct VertexOutput {
    @builtin(position) clip: vec4<f32>,
    @location(0) corner: vec2<f32>,
    @location(1) colour: vec3<f32>,
};

@vertex
fn vs_main(@builtin(vertex_index) vertex: u32, @builtin(instance_index) instance: u32) -> VertexOutput {
    var corners = array<vec2<f32>, 6>(vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, -1.0), vec2<f32>(1.0, 1.0), vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, 1.0), vec2<f32>(-1.0, 1.0));
    let beam = beams[instance];
    let corner = corners[vertex];
    let axis = beam.axis.xyz;
    let to_eye = normalize(globals.eye.xyz - beam.centre.xyz);
    var across = cross(axis, to_eye);
    let side = length(across);
    across = select(vec3<f32>(1.0, 0.0, 0.0), across / max(side, 1e-4), side > 1e-4);
    let world = beam.centre.xyz + axis * corner.x * beam.centre.w + across * corner.y * beam.axis.w;
    var output: VertexOutput;
    output.clip = globals.view_proj * vec4<f32>(world, 1.0);
    output.corner = corner;
    // Fainter seen end-on: a beam looked along would pile its light into one smear.
    output.colour = beam.colour.rgb * beam.colour.a * globals.eye.w * smoothstep(0.1, 0.45, side);
    return output;
}

@fragment
fn fs_main(input: VertexOutput) -> @location(0) vec4<f32> {
    let ends = smoothstep(1.0, 0.6, abs(input.corner.x)) * smoothstep(-1.0, -0.7, input.corner.x);
    let edge = exp(-input.corner.y * input.corner.y * 3.0) * (1.0 - input.corner.y * input.corner.y);
    return vec4<f32>(input.colour * ends * edge, 0.0);
}
```

**Watch for.** Additive output with alpha 0 and an alpha blend that keeps the destination's
alpha; draw after the blended parts and the glows, depth tested but never written.

**See also.** "Draw soft blob shadows with your own multiplied pass" (the same pipeline shape
with a multiply blend).

## Performance

### Keep per-frame work and page re-renders down in a large scene

**When you want this.** A scene with tens of thousands of instances, hundreds of glows and a
canvas at full screen has little room. Most of the savings come from not doing work and not
waking Dioxus.

**The measures, each small:**

```rust
// Pattern
// 1. Publish statistics every N frames, averaged, never every frame (a set re-renders the page).
const STATS_EVERY: u64 = 45;
if info.number % STATS_EVERY == 0 && self.samples > 0 {
    self.stats.set(SceneStats { cpu_ms: self.cpu_sum / self.samples as f64, cpu_ms_max: self.cpu_max, ..report_stats });
    self.cpu_sum = 0.0;
    self.cpu_max = 0.0;
    self.samples = 0;
}

// 2. Write a signal only when its value changes.
if *self.controls.ready.peek() != true {
    self.controls.ready.set(true);
}

// 3. Animate only what is shown (group on, variant drawn); skip the rest entirely.
for placement in placements.iter_mut().filter(|p| p.animated && p.shown && group_visible(&groups, &p.group)) { /* ... */ }

// 4. Rebuild derived GPU data only when its inputs change (the static shadow discs on a change of
//    groups or time of day; a beam buffer on a change of time of day).
if self.extras.as_ref() != Some(&key) {
    // ...rebuild, then
    self.extras = Some(key);
}

// 5. Halve big textures in the browser, per model.
let options = GltfLoadOptions { max_texture_size: 1024, ..GltfLoadOptions::default() };
```

Further: one model set per scene (shared images decoded once); keep frustum culling on and read
`frame_stats().culled_instances`; put label positions on their own component and publish them
only when they move by half a pixel; time the passes with a GPU timer where the browser grants
timestamps and show CPU milliseconds, the browser's frame interval, draws, instances, triangles
and the adapter under `?stats`, so a budget can be checked on a reference machine.

**Watch for.** A headless browser is vsync-paced: the frame interval alone does not show
headroom; the layer's own CPU milliseconds and the GPU pass times do.

**See also.** The CodeBrix.WebPlatform.WebGpu AGENT-README.txt, "PERFORMANCE TIPS"; "Time layers
you do not own by bracketing them with two marker layers"; "Keep each scene within size, instance
and triangle budgets in a test" in BLUEPRINTS-Testing-DocumentsCachesAndContent.md.

### Time layers you do not own by bracketing them with two marker layers

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/demos/timings.rs` (timing your own passes)

**When you want this.** You want the CPU and GPU cost of a canvas's drawing layers -
including an `AnimationLayer` whose passes you do not write - and you want the
numbers where a measuring tool outside the page can read them.

**The shape.** Two extra layers wrap the drawing layers in the canvas's
`CanvasLayers`. The first calls `timer.begin_frame()`, asks `timer.pass("frame")`
for a timestamp slot, and records an EMPTY render pass (load and store, nothing
drawn) that writes only the slot's beginning index; it hands a `PassTimestamps`
with only the end index to the last layer. The last layer records another empty
pass writing that end index, then `timer.end_frame(..)`. The GPU time of "frame"
then spans every pass in between. Each GPU result arrives a few frames late and is
counted once (by its `gpu_frame` number). Every Nth frame a line of means goes to
a signal shown in a visually hidden element with a fixed id.

**Code.**

```rust
// Pattern
use codebrix_webgpu::{wgpu, CanvasFrame, CanvasRenderer, CanvasTarget, GpuContext, RendererHandle};
use codebrix_webgpu_graphics::{FrameTimer, FrameTimerOptions, GraphicsContext, PassTimestamps};

/// An empty pass on the frame, loading and keeping what is there, that writes `timestamps`.
fn marker_pass(frame: &mut CanvasFrame<'_>, label: &str, timestamps: &PassTimestamps) {
    let writes = wgpu::RenderPassTimestampWrites { query_set: timestamps.query_set.handle(), beginning_of_pass_write_index: timestamps.beginning_index, end_of_pass_write_index: timestamps.end_index };
    let _pass = frame.encoder.begin_render_pass(&wgpu::RenderPassDescriptor {
        label: Some(label),
        color_attachments: &[Some(wgpu::RenderPassColorAttachment { view: frame.view, depth_slice: None, resolve_target: None, ops: wgpu::Operations { load: wgpu::LoadOp::Load, store: wgpu::StoreOp::Store } })],
        depth_stencil_attachment: None,
        timestamp_writes: Some(writes),
        occlusion_query_set: None,
        multiview_mask: None,
    });
}

struct Start(Rc<RefCell<Sums>>);
struct End(Rc<RefCell<Sums>>, GraphicsContext);

impl CanvasRenderer for Start {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {}

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let mut sums = self.0.borrow_mut();
        let Some(timer) = sums.timer.as_mut() else { return };
        timer.begin_frame();
        if let Some(span) = timer.pass("frame") {
            marker_pass(frame, "measured layers begin", &PassTimestamps::new(&span.query_set, span.beginning_index, None));
            sums.pending = Some(PassTimestamps::new(&span.query_set, None, span.end_index));
        }
    }
}

impl CanvasRenderer for End {
    fn prepare(&mut self, _context: &GpuContext, _target: &CanvasTarget) {}

    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        let mut guard = self.0.borrow_mut();
        let sums = &mut *guard;
        if let Some(span) = sums.pending.take() {
            marker_pass(frame, "measured layers end", &span);
        }
        let Some(timer) = sums.timer.as_mut() else { return };
        let mut graphics_frame = self.1.begin_canvas_frame(frame, None);
        timer.end_frame(&mut graphics_frame);
        let t = timer.timings();
        sums.frames += 1;
        sums.cpu_ms += t.cpu_ms;
        // Each GPU result once, in whichever frame it arrives.
        if let Some(n) = t.gpu_frame {
            if sums.counted != Some(n) {
                sums.counted = Some(n);
                if let Some(ms) = t.passes.iter().find(|p| p.name == "frame").map(|p| p.gpu_ms) {
                    sums.gpu_ms += ms;
                    sums.gpu_n += 1;
                }
            }
        }
        if sums.frames % 24 == 0 {
            let gpu = if sums.gpu_n == 0 { "-".to_string() } else { format!("{:.3}", sums.gpu_ms / sums.gpu_n as f64) };
            (sums.sink)(format!("frames={} cpu_ms={:.3} gpu_ms={} gpu_n={}", sums.frames, sums.cpu_ms / sums.frames as f64, gpu, sums.gpu_n));
        }
    }
}

/// The two bracketing layers: put the first before the measured layers, the second after.
pub fn brackets(graphics: &GraphicsContext, sink: Rc<dyn Fn(String)>) -> (RendererHandle, RendererHandle) {
    let timer = graphics.create_frame_timer(FrameTimerOptions { max_passes: 2, smoothing_frames: 16, label: Some("measured layers".to_string()) }).ok();
    let sums = Rc::new(RefCell::new(Sums { timer, pending: None, frames: 0, cpu_ms: 0.0, gpu_ms: 0.0, gpu_n: 0, counted: None, sink }));
    (RendererHandle::new(Start(sums.clone())), RendererHandle::new(End(sums, graphics.clone())))
}
```

```rust
// Pattern
let stats = use_signal(String::new);
let layers = use_hook(|| {
    let graphics = GraphicsContext::wrap_gpu_context(&context);
    let sink: Rc<dyn Fn(String)> = Rc::new(move |line: String| {
        let mut stats = stats;
        stats.set(line);
    });
    let (start, end) = meter::brackets(&graphics, sink);
    CanvasLayers::new(vec![start, RendererHandle::new(drawing_layer), end])
});
rsx! {
    WebGpuCanvas { context, layers, transparent: true, class: "block size-full" }
    // For a measuring tool: hidden from every reader.
    p { id: "picture-stats", class: "sr-only", "aria-hidden": "true", "{stats}" }
}
```

A layer inside the bracket can take a span of its own across several of its
passes the same way, with `RenderPassOptions { timestamps: Some(first), .. }` on
its first pass and `timestamps: Some(last)` on its last; give the timer room
(`max_passes`) for every span. An `AnimationLayer`'s own CPU time is in
`layer.control().stats().cpu_ms()`.

**Watch for.** GPU numbers need the device feature `TIMESTAMP_QUERY`: ask for it as
an optional feature with `set_page_gpu_options`, and expect only CPU numbers where
the adapter lacks it (`timer.gpu_available()`). Count the first few frames of a
new canvas apart (they build what the canvas needs). The canvas host's own clear
and its final compose of a transparent canvas lie outside the bracket.

**See also.** "Measure CPU and GPU frame timings with the FrameTimer" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ScenesAndModels.md); "Keep
per-frame work and page re-renders down in a large scene".
