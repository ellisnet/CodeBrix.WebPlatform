# CodeBrix.WebPlatform Blueprints: Animation players and films

These recipes cover two sides of an application that plays long animations
drawn by the Animation crate of the WebGpu add-in. The first is the film as
code: a type that builds its sessions once and is then drawn at any time, a
folder of modules per film with the same file names in every one, and a small
shared set of time, easing, colour and binding helpers. (One host module as
the films' only way to the browser, so the same code also compiles natively,
is in BLUEPRINTS-Testing-FrontendNativeAndInPage.md.)
The second is the player: the GPU context and the fonts kept for the life of
the page, the device, the fonts and the film's piece started side by side,
still pictures in the player's frame where there is no WebGPU, a start on the
poster frame under reduced motion, and versions switched with timed wipes and
a walk-through, all measured on the canvas clock.

The rest is the method of authoring a long film in code. Timing lives in a
choreography module of pure functions of time with native tests - a time table
in its doc comment, characters paced by the distance they travel, a shot table
with dissolves and camera moves, a veil for fades through black, and a loop
with no seam. Versions share that one choreography while each draws in its
own way, down to a pen per version and supporting files that carry every
version inside them. And the drawing is built to stay cheap: geometry made
once, marks batched by a painter, an editing strip burned into the frame, the
title set from the site's content, supporting files fetched by the film itself,
and the habits that keep every version inside its frame budget.

Reach for this file when animation is the application's content rather than a
decoration: a catalogue of films, a page per film and a player, or a film long
enough that its timing, versions and cost need a method. For the Animation
crate's individual features - sessions, layers, shapes, text, wipes, SVG and
Lottie - go to the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-Animation-*.md). Blocks introduced by `// Pattern` show a technique
no application in this repository demonstrates; they are illustrative and name
no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Declare a long film as a type that builds its sessions once](#declare-a-long-film-as-a-type-that-builds-its-sessions-once)
- [Lay out a long film as a folder of modules by concern](#lay-out-a-long-film-as-a-folder-of-modules-by-concern)
- [Give every film one shared set of time, easing, colour and binding helpers](#give-every-film-one-shared-set-of-time-easing-colour-and-binding-helpers)
- [Keep the GPU context and the fonts for the life of the page](#keep-the-gpu-context-and-the-fonts-for-the-life-of-the-page)
- [Start the GPU request, the fonts and the item's piece side by side](#start-the-gpu-request-the-fonts-and-the-items-piece-side-by-side)
- [Show still pictures in the player's frame where there is no WebGPU](#show-still-pictures-in-the-players-frame-where-there-is-no-webgpu)
- [Start an animation player on its poster frame under reduced motion](#start-an-animation-player-on-its-poster-frame-under-reduced-motion)
- [Switch versions with timed wipes and a walk-through on the canvas clock](#switch-versions-with-timed-wipes-and-a-walk-through-on-the-canvas-clock)
- [Write a film's timing as a choreography module of pure functions of time](#write-a-films-timing-as-a-choreography-module-of-pure-functions-of-time)
- [Move a character by the distance it travels, paced over a cue](#move-a-character-by-the-distance-it-travels-paced-over-a-cue)
- [Cut a film into shots from one table, with dissolves and a camera move per shot](#cut-a-film-into-shots-from-one-table-with-dissolves-and-a-camera-move-per-shot)
- [Fade to black and cut through black with one veil bound to the time](#fade-to-black-and-cut-through-black-with-one-veil-bound-to-the-time)
- [Make a film loop without a seam, and prove it with native tests](#make-a-film-loop-without-a-seam-and-prove-it-with-native-tests)
- [Build several versions of one film from one choreography](#build-several-versions-of-one-film-from-one-choreography)
- [Separate what a character is from how each version draws it](#separate-what-a-character-is-from-how-each-version-draws-it)
- [Carry every version of a supporting file inside the file itself](#carry-every-version-of-a-supporting-file-inside-the-file-itself)
- [Build a film's shared geometry once and share it between its versions](#build-a-films-shared-geometry-once-and-share-it-between-its-versions)
- [Batch a version's marks into a few elements with a painter](#batch-a-versions-marks-into-a-few-elements-with-a-painter)
- [Burn a timeline strip, a playhead and a timecode into the film](#burn-a-timeline-strip-a-playhead-and-a-timecode-into-the-film)
- [Take a film's words from its content and set them on the title card](#take-a-films-words-from-its-content-and-set-them-on-the-title-card)
- [Fetch a film's own files from its builder and draw nothing until they arrive](#fetch-a-films-own-files-from-its-builder-and-draw-nothing-until-they-arrive)
- [Keep a long film inside its frame budget](#keep-a-long-film-inside-its-frame-budget)

## Related blueprints

- [BLUEPRINTS-GpuInContentPages.md](BLUEPRINTS-GpuInContentPages.md) - short animated drawings and ornaments on ordinary pages
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - the same engine structure for a 3D application
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - the engine's piece and a lazily loaded piece per film
- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - asking for WebGPU before any download, and the player's loading states
- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the player's controls, the stills carousel and reduced motion
- [BLUEPRINTS-BrowserInterop.md](BLUEPRINTS-BrowserInterop.md) - full screen for the player's canvas
- [BLUEPRINTS-Testing-FrontendNativeAndInPage.md](BLUEPRINTS-Testing-FrontendNativeAndInPage.md) - films compiled natively, and every version and wipe swept through the renderer

---

## A film as code

### Declare a long film as a type that builds its sessions once

**When you want this.** A film of half a minute or more, looping on a page, drawn by the
Animation crate. Building its layers, shapes and bindings every frame would be wasteful; building
them once and setting the time each frame keeps each frame cheap and lets the film be shown at
any moment - a poster still, a seek, a paused frame - with no extra code.

**The shape.** The film is a type behind a three-method trait of the application's own:
`duration`, `poster` and `build`. `build` returns a whole `DrawingSession` - layers, shapes,
bindings - made once when the player mounts. A small film set carries what every builder needs from
outside (the font registry the engine loaded, the film's words from the content). A built-film
wrapper keeps the sessions, wraps the clock to the film's length, and each frame sets the time on
the session it draws and renders it into the frame's `VectorScene`.

**Code.**

```rust
// Pattern
use codebrix_webgpu_animation::rendering::VectorScene;
use codebrix_webgpu_animation::text::FontRegistry;
use codebrix_webgpu_animation::{DrawingSession, RectangleF, SessionRenderOptions};

/// The film's calibrated frame: every builder draws in these units (16:9).
pub const FRAME: (u32, u32) = (1280, 720);

/// The versions a film can be built in, in order (see "Build several versions of one film").
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Version {
    Rough,
    Clean,
    Final,
}

impl Version {
    pub const ALL: [Version; 3] = [Version::Rough, Version::Clean, Version::Final];

    pub const fn index(self) -> usize {
        match self {
            Version::Rough => 0,
            Version::Clean => 1,
            Version::Final => 2,
        }
    }
}

/// What every film's builder is handed.
#[derive(Clone)]
pub struct FilmSet {
    /// The fonts, fetched and registered once by the engine.
    pub fonts: FontRegistry,
    /// The words the film draws, from its content (the title first).
    pub captions: Vec<String>,
}

/// One film. Implement it in a module of its own under `films`.
pub trait Film {
    /// The film's length in seconds; it loops.
    fn duration(&self) -> f64;
    /// A still worth stopping on: what reduced motion shows, paused.
    fn poster(&self) -> f64;
    /// One version of the film, built whole. The calibrated frame is FRAME.
    fn build(&self, version: Version, film_set: &FilmSet) -> Result<DrawingSession, String>;
}
```

```rust
// Pattern
/// A film's built versions, every one drawn at the same film time.
pub struct FilmScene {
    sessions: Vec<DrawingSession>,
    duration: f64,
    poster: f64,
}

impl FilmScene {
    /// Builds the first `versions` versions. Generic, so each film's lazily loaded piece keeps its
    /// own copy; a native tool can still pass a `&dyn Film`.
    pub fn new<F: Film + ?Sized>(film: &F, versions: usize, film_set: &FilmSet) -> Result<FilmScene, String> {
        let mut sessions = Vec::new();
        for version in Version::ALL.into_iter().take(versions.clamp(1, Version::ALL.len())) {
            sessions.push(film.build(version, film_set).map_err(|e| format!("The {version:?} version could not be built: {e}"))?);
        }
        Ok(FilmScene { sessions, duration: film.duration().max(0.1), poster: film.poster() })
    }

    pub fn duration(&self) -> f64 {
        self.duration
    }

    pub fn poster(&self) -> f64 {
        self.poster
    }

    /// The film's own time at a clock time (it loops).
    pub fn local(&self, clock_seconds: f64) -> f64 {
        clock_seconds.rem_euclid(self.duration)
    }

    /// Draws one version at film time `t` (`target` None: the whole canvas).
    pub fn draw(&mut self, version: Version, t: f64, scene: &mut VectorScene, width: u32, height: u32, target: Option<RectangleF>) {
        let options = SessionRenderOptions { include_background: true, target, ..Default::default() };
        let i = version.index().min(self.sessions.len() - 1);
        self.sessions[i].set_time(t);
        self.sessions[i].render_with(scene, width, height, &options);
    }

    /// The crate's reports from every version (an unknown layer name in a binding, ...).
    pub fn take_reports(&mut self) -> Vec<String> {
        self.sessions.iter_mut().flat_map(|s| s.take_reports()).collect()
    }
}
```

The host's frame closure then needs two lines per frame:

```rust
// Pattern
let t = film.local(clock_seconds);
film.draw(version, t, scene, width, height, None);
```

**Watch for.**
- Everything in a session is a function of the time it is given; never read a clock inside a
  film. Then the poster, a seek and a paused frame are all just `draw` at another `t`.
- The background colour of a film is the session's `background_fill_color`; ask for it with
  `include_background: true`, or a version drawn over another shows through.
- Take the crate's reports after the first frames and log them: a binding to a layer name that
  does not exist is reported, not panicked.
- Build every version once, when the player mounts; never in the frame loop.
- Every session drawn in a frame gets the same `t` first - also the outgoing one during a wipe -
  or the two drift apart.
- Give the version enum a short name for addresses and content (`id()`, and `from_id()` to read
  one back), so a player can start on a version named in the address.
- If a version is only a different LOOK of the same drawing (a line drawing, flat colours,
  effects off), one session rendered with the `paint` field of `SessionRenderOptions` set is
  cheaper. One session
  per version is for versions that differ in content: filled or outlined when made, extra
  elements, other effects.
- A wipe from one version to another is `SessionWipe::render_sessions` with two of these
  sessions.

**See also.** "Write a scene as a DemoScene that records into a VectorScene at a given time"
(a scene that records each frame itself) in the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-Animation-SessionsLayersAndTime.md); "Draw one session three ways: as authored, as a
line drawing, flat" and "Wipe between two renders with a soft straight edge or an iris" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-Animation-WipesBlendsAndLooks.md); "Switch
versions with timed wipes and a walk-through on the canvas clock".

### Lay out a long film as a folder of modules by concern

**When you want this.** A film that outgrows one file - characters, a world, a title card,
supporting files, two or more drawing styles. Thousands of lines stay navigable when every file
answers one question and every film answers it in a file of the same name.

**The shape.** One folder per film under `engine/films/`. `mod.rs` holds the film type, its
`Film` implementation and one builder per version, and opens with a doc comment that names the
techniques used and lists the versions, one line each. The time lives in `choreography.rs` (or
`story.rs` for a film cut in shots); shapes made once live in `geometry.rs` / `world.rs` /
`scenery.rs`; how each version draws lives in `pen.rs` / `media.rs`; characters in rig and
performance modules; supporting files in `assets.rs`; the title card in `title.rs`. A checklist
for adding a film sits in the frontend's maintainer notes.

**Code.**

```text
engine/
  film.rs              the Film trait, FilmSet, FilmScene (shared by every film)
  host.rs              the films' one way out to the browser (files, console)
  films/
    mod.rs             one `pub mod` per film; `scene` (what a film's piece calls)
    film_set.rs        palette tokens, spans and easings, polylines, binding helpers
    bouncing_ball/
      mod.rs           the film type, its versions, the doc header (techniques, versions)
      choreography.rs  every moving thing as a function of time; the time table; tests
      geometry.rs      shapes made once
    paper_boats/
      mod.rs
      story.rs         the shot table, cameras, cues; tests
      world.rs         the scenery, made once, seeded
      pen.rs           how each version draws an item
      rig.rs           characters as items with roles
      moves.rs         the performance: poses as functions of time, the cue list
      assets.rs        the film's own Lottie and SVG files
      title.rs         the title card
```

```rust
// Pattern
//! BOUNCING BALL (a short title sequence; three versions). A ball drops in, bounces to rest and
//! the title arrives under it.
//!
//! Techniques of the crate: path draw-on (the floor's trim), squash bound to the landings, a text
//! reveal by character (the title), a Lottie puff on the last landing.
//!
//! ONE CHOREOGRAPHY (`choreography`), THREE VERSIONS (`build`):
//!   Rough   pencil on paper; the arcs and landing marks drawn as guides.
//!   Clean   ink on paper; the ball's outline, the floor drawing itself on.
//!   Final   colour on the dark ground, a soft shadow under the ball, the title.

pub mod choreography;
mod geometry;
```

```text
ADDING A FILM
  1. Write engine/films/<film>/mod.rs: a type implementing Film - duration() (it loops: end
     where it began), poster() (a still worth stopping on), build(version, film_set) (one
     session per version, every one bound to the SAME functions of time; the calibrated frame
     is FRAME; the background is the session's background_fill_color; fonts from
     film_set.fonts; words from film_set.captions; files and console lines only through
     engine/host.rs; effects one offscreen level deep at most). A second file for its choreography as soon as it grows.
  2. Give it its own piece: a loader in film_loaders.rs, its function calling films::scene, its
     line in `loader`.
  3. Add its id to the catalogue.
  4. Check every version and every wipe with the renderer's statistics (no dropped effects), the
     poster, a seek, and the size table (the new film piece appears; reset the budgets if it moves
     them).
```

**Watch for.**
- Keep the version list in the doc header true: it is how a reader learns what the builders
  differ by without reading them.
- Name helper modules the same way in every film; a reader who knows one film then knows where
  to look in the next.

**See also.** "Give every item a lazily loaded piece of its own and fetch it beside the player"
in BLUEPRINTS-CodeSplittingAndLazyLoading.md (step 2 of the checklist); "Sweep every version and
every wipe through the renderer and report the worst counters" in
BLUEPRINTS-Testing-FrontendNativeAndInPage.md (step 4).

### Give every film one shared set of time, easing, colour and binding helpers

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/kit.rs` (short shape and track constructors shared across scenes)

**When you want this.** Several films, written over time by different hands, that should move
with the same feel and use the palette the same way. A shared film set is the house style in code.

**The shape.** A `film_set.rs` beside the films. Colours come only from the shared crate's palette
tokens, turned into the crate's `Color` at an alpha; time helpers (`span`, `gentle`, `settle`,
`lerp`) are plain functions; a named cubic-bezier curve is made once per thread; two binding
helpers wrap `BoundTrack::float_fn` and `point_fn` so a film binds any property to a closure of
`f64` in one line.

**Code.**

```rust
// Pattern
//! Small things every film's builder uses: palette tokens in the crate's colour type, time spans
//! and easings (slow, settling, never snapping), points and polylines, and bindings to closures.

use codebrix_webgpu_animation::animation::CubicBezierEasing;
use codebrix_webgpu_animation::models::{AnimatedProperty, BindingTarget, BoundTrack};
use codebrix_webgpu_animation::paths::{PathGeometry, PathGeometryBuilder};
use codebrix_webgpu_animation::{Color, DrawingSession, PointF};

use crate::shared::palette::Tone;

/// A palette token at an alpha (0..1).
pub fn colour(c: Tone, alpha: f64) -> Color {
    Color::from_rgba(c.srgb[0], c.srgb[1], c.srgb[2], (alpha.clamp(0.0, 1.0) * 255.0).round() as u8)
}

/// Two palette tokens mixed (`u` 0: `a`, 1: `b`), at an alpha.
pub fn mix(a: Tone, b: Tone, u: f64, alpha: f64) -> Color {
    let u = u.clamp(0.0, 1.0);
    let ch = |i: usize| (a.srgb[i] as f64 + (b.srgb[i] as f64 - a.srgb[i] as f64) * u).round() as u8;
    Color::from_rgba(ch(0), ch(1), ch(2), (alpha.clamp(0.0, 1.0) * 255.0).round() as u8)
}

/// How far (0..1) the time `t` is through the span from `a` to `b`.
pub fn span(t: f64, a: f64, b: f64) -> f64 {
    if b <= a {
        return if t >= b { 1.0 } else { 0.0 };
    }
    ((t - a) / (b - a)).clamp(0.0, 1.0)
}

/// Slow in, slow out (a half cosine).
pub fn gentle(u: f64) -> f64 {
    0.5 - 0.5 * (std::f64::consts::PI * u.clamp(0.0, 1.0)).cos()
}

/// Arrives quickly and settles for a long time.
pub fn settle(u: f64) -> f64 {
    thread_local! {
        static CURVE: Option<CubicBezierEasing> = CubicBezierEasing::new(0.4, 0.0, 0.2, 1.0);
    }
    let u = u.clamp(0.0, 1.0);
    CURVE.with(|c| c.map(|c| c.evaluate(u)).unwrap_or(u))
}

pub fn lerp(a: f64, b: f64, u: f64) -> f64 {
    a + (b - a) * u
}

pub fn point(x: f64, y: f64) -> PointF {
    PointF::new(x as f32, y as f32)
}

/// A geometry through points (closed or open).
pub fn polyline(points: &[(f64, f64)], closed: bool) -> PathGeometry {
    let pts: Vec<PointF> = points.iter().map(|&(x, y)| point(x, y)).collect();
    let mut builder = PathGeometryBuilder::new();
    builder.add_polygon(&pts, closed);
    builder.build()
}

/// Binds a float property of an element, a layer or the camera to a function of the time.
pub fn bind_float(session: &mut DrawingSession, target: impl Into<BindingTarget>, property: AnimatedProperty, f: impl Fn(f64) -> f64 + 'static) -> Result<(), String> {
    session.animations_mut().bind(target, property, BoundTrack::float_fn(move |t| f(t) as f32)).map(|_| ())
}

/// Binds a point property to a function of the time.
pub fn bind_point(session: &mut DrawingSession, target: impl Into<BindingTarget>, property: AnimatedProperty, f: impl Fn(f64) -> (f64, f64) + 'static) -> Result<(), String> {
    session.animations_mut().bind(target, property, BoundTrack::point_fn(move |t| {
        let (x, y) = f(t);
        point(x, y)
    })).map(|_| ())
}
```

**Watch for.**
- Choreography modules import only the time helpers, never the crate, so they stay testable
  natively; the drawing modules import the rest.
- Keep colours to palette tokens and mixes of tokens. A literal RGB in a film is a value nobody
  will find when the palette changes.
- A large film may keep its own copies of `span` and a smoothstep in a geometry module of its
  own; that is fine as long as the film set stays the shared vocabulary.

## The player

### Keep the GPU context and the fonts for the life of the page

**Also seen in.** CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/page_cache.rs (the same idea for fetched bytes)

**When you want this.** A routed frontend where the visitor goes from one
item's page to another (a route change, not a page load). Each page mounts the
engine afresh; asking the browser for a new device and fetching and
registering the fonts again every time would be slow and wasteful.

**The shape.** Two thread-locals in the engine piece keep the `GpuContext`
and the filled `FontRegistry` once they exist. A `use_gpu`-style hook and a
`use_fonts` hook wrap `use_resource` around "the kept one, or a new request".
Both types are shared handles, so cloning them out of the thread-local is
cheap and every clone is the same device or registry. A failure is not kept,
so the next page asks again. The fonts are the application's own choice: font
files it serves from its backend, named by family in a small module of plain
constants that the scene code names a face by (and that a native tool can
include as it is).

**Code.**

```rust
// Pattern
// engine/gpu.rs
use std::cell::RefCell;

use codebrix_webgpu::{GpuContext, GpuUnavailable};
use dioxus::prelude::*;

thread_local! {
    /// The context once the browser has given one.
    static CONTEXT: RefCell<Option<GpuContext>> = const { RefCell::new(None) };
}

/// The page's GPU: the kept context, or a new request.
pub fn use_page_gpu() -> Resource<Result<GpuContext, GpuUnavailable>> {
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
```

```rust
// Pattern
//! engine/font_names.rs - the fonts' family names and files: plain constants,
//! no browser code. The builders name a face by these; engine/fonts.rs fetches
//! the files and registers them under these names; a native tool includes this
//! very file and reads the same files from disk.

/// The display face (titles).
pub const DISPLAY: &str = "Example Display";
/// The text face (small lines).
pub const TEXT: &str = "Example Text";

/// The files, with the family names they are registered under.
pub const FILES: [(&str, &str); 2] = [("ExampleDisplay-Regular.ttf", DISPLAY), ("ExampleText-Medium.ttf", TEXT)];
```

```rust
// Pattern
// engine/fonts.rs
use std::cell::RefCell;

use codebrix_webgpu_animation::text::FontRegistry;
use dioxus::prelude::*;

use crate::engine::font_names::FILES;
use crate::generated::api::fonts;

thread_local! {
    /// The registry once its fonts have arrived.
    static REGISTRY: RefCell<Option<FontRegistry>> = const { RefCell::new(None) };
}

async fn load() -> Result<FontRegistry, String> {
    if let Some(registry) = REGISTRY.with(|r| r.borrow().clone()) {
        return Ok(registry);
    }
    let registry = FontRegistry::new();
    for (file, family) in FILES {
        let bytes = fonts::font_bytes(file).await.map_err(|e| format!("The font {file} could not be read from the backend: {}", e.message()))?;
        registry.register_font(bytes, Some(family))?;
    }
    REGISTRY.with(|r| *r.borrow_mut() = Some(registry.clone()));
    Ok(registry)
}

/// The fonts, once fetched.
pub fn use_fonts() -> Resource<Result<FontRegistry, String>> {
    use_resource(load)
}
```

**Watch for.**
- Register under explicit family names (`Some(family)`) that the scene code
  names through constants, so the builders never depend on what a font file
  calls itself.
- Which fonts to draw with is the application's choice: supplying and using
  fonts of its own is intended and supported (the CodeBrix.WebPlatform
  AGENT-README.txt, FONTS). The Animation crate draws only with fonts
  registered in the `FontRegistry` - it never reads a system font and has no
  fallback font - so making text before its font is registered fails with an
  error instead of falling back. Ship each font's licence file beside it.
- `WebGpuBoundary` keeps ONE request per page for every boundary, including
  boundaries that appear on later routes; a player that uses the boundary gets
  the GPU half of this recipe from the crate. The hand-kept context suits an
  engine that must report a failed request to the page itself.
- A lost device is not handled by a plain kept context; the boundary asks
  again for a new one when the kept device was lost.

**See also.** "Start the GPU request, the fonts and the item's piece side by
side"; "Route a film's browser calls through one host module so it also
compiles natively" in BLUEPRINTS-Testing-FrontendNativeAndInPage.md (why the
font names live in a module of their own); "Keep the GPU context for the
page's life so the next item asks for nothing" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Register fonts from
backend bytes in one FontRegistry" in the CodeBrix.WebPlatform.WebGpu
blueprints (BLUEPRINTS-Animation-SessionsLayersAndTime.md).

### Start the GPU request, the fonts and the item's piece side by side

**When you want this.** The player needs three independent things before it
can draw: a device, the fonts, and the item's built scene. Waiting for them one
after another adds their times; starting them together costs only the
longest.

**The shape.** The engine's root component creates all three resources in its
first render (each `use_resource` starts at once), then nests two small view
helpers - "the view once the GPU is there" and "the view once the fonts are
there" - each showing the same empty frame while its resource is pending. The
innermost closure matches on the item's piece and renders the player.

**Code.**

```rust
// Pattern
const WAITING_FRAME: &str = "aspect-video w-full";

#[component]
fn EngineRoot(request: PlayRequest) -> Element {
    // All three start at once.
    let gpu = gpu::use_page_gpu();
    let fonts = fonts::use_fonts();
    let piece = {
        let item = request.item.clone();
        use_resource(move || crate::item_loaders::load(item.clone()))
    };
    // ... the use_effect that reports the loading stage to the page
    gpu::gpu_view(&gpu, WAITING_FRAME, |context| {
        fonts::fonts_view(&fonts, WAITING_FRAME, |registry| match piece() {
            None => rsx! { div { class: WAITING_FRAME } },
            Some(true) => rsx! { player::ItemPlayer { context: context.clone(), fonts: registry, request: request.clone() } },
            Some(false) => rsx! { p { role: "alert", "{request.words.error}" } },
        })
    })
}
```

```rust
// Pattern
// engine/fonts.rs
pub fn fonts_view(fonts: &Resource<Result<FontRegistry, String>>, waiting: &str, view: impl FnOnce(FontRegistry) -> Element) -> Element {
    let state = fonts.read();
    match &*state {
        None => rsx! { div { class: "{waiting}" } },
        Some(Err(reason)) => rsx! { p { role: "alert", "{reason}" } },
        Some(Ok(registry)) => view(registry.clone()),
    }
}
```

**Watch for.**
- All hooks are called unconditionally at the top of the component; the
  nesting happens only in what is rendered.
- The item's piece was already downloading since the page's slot called
  `prefetch`; this `load` usually just waits for the same download.
- `Some(false)` means the loader module answered false: the item has no piece,
  or the browser has no WebGPU. A piece that fails to download never answers
  at all: `piece()` stays `None`, the waiting frame stays up, no error reaches
  this code, the browser's console shows "Failed to load wasm-split module",
  and only a reload of the page tries the piece again.
- Every waiting state renders the same frame classes, so nothing on the page
  moves while the three arrive.

**See also.** "Download the engine and the item's piece side by side" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md (the download side of the same
arrangement); "Report a lazily loaded player's real loading stages to the page
through one signal" in BLUEPRINTS-StateAndDataFlow.md.

### Show still pictures in the player's frame where there is no WebGPU

**Also seen in.** CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/on_page.rs (WebGpuBoundary, the simpler form)

**When you want this.** Every visitor should see the item, not an apology. A
browser without WebGPU (or one whose adapter gives no device) shows a few
still pictures of the animation in the same frame, with one quiet line saying
the moving version plays where WebGPU is available - and a browser WITH WebGPU
never fetches that list of pictures.

**The shape.** Two paths lead to the stills: the page's WebGPU probe (an
adapter request made once per page life, before any GPU code is downloaded)
answers `false`, or the engine's device request fails after the engine arrived
and the engine sets the page's load signal to `NoGpu`. The page's preview
component checks both before anything else and renders a stills component,
which only then fetches the list from the backend through the generated
client. Inside the engine, the GPU view keeps the crate's `WebGpuUnavailable`
message for assistive technology only, since the page shows its own
alternative.

**Code.**

```rust
// Pattern
// The item page's preview area.
#[component]
fn Preview(item: ItemText, words: PlayerWords) -> Element {
    let load = use_signal(LoadStage::default);
    let shown = use_signal(Variant::default);
    let webgpu = use_resource(crate::gpu_probe::has_webgpu);
    if webgpu() == Some(false) || load() == LoadStage::NoGpu {
        return rsx! { ItemStills { item, note: words.stills_note.clone() } };
    }
    rsx! {
        div { class: "relative",
            if webgpu() == Some(true) {
                LazyEngine {
                    request: PlayRequest { item: item.id.clone(), words, label: item.title.clone(), shown, load },
                    class: "aspect-video w-full",
                }
            } else {
                // Still asking: the empty frame of the player's shape.
                div { class: "aspect-video w-full" }
            }
        }
    }
}
```

```rust
// Pattern
// The page side: what a browser without WebGPU sees in the frame.
#[component]
fn ItemStills(item: ItemText, note: String) -> Element {
    let stills = {
        let id = item.id.clone();
        use_resource(move || {
            let id = id.clone();
            async move { api::item_stills::list(&id).await }
        })
    };
    let list: Vec<(String, String)> = match &*stills.read() {
        Some(Ok(list)) => list.iter().map(|s| (api::item_stills::picture_url(&item.id, &s.file), s.alt.clone())).collect(),
        _ => Vec::new(),
    };
    rsx! {
        div { id: "item-stills",
            if list.is_empty() {
                div { class: "aspect-video w-full" }
            } else {
                StillsSlideshow { stills: list, class: "aspect-video w-full" }
            }
            p { id: "item-stills-note", class: "mt-4 italic", "{note}" }
        }
    }
}
```

```rust
// Pattern
// The engine side (engine/gpu.rs): the view once the GPU is there, an empty
// frame while the browser answers, and the crate's message for assistive
// technology only when it cannot draw (the engine tells the page NoGpu).
pub fn gpu_view(gpu: &Resource<Result<GpuContext, GpuUnavailable>>, waiting: &str, view: impl FnOnce(GpuContext) -> Element) -> Element {
    let state = gpu.read();
    match &*state {
        None => rsx! { div { class: "{waiting}" } },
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
- `WebGpuUnavailable` already carries the id `webgpu-unavailable` and role
  `alert`; do not give the wrapper the same id.
- The stills are ordinary backend files served through a declared file action
  (`picture_url` is the generated address helper); the catalogue page can use
  the first of them too, so the browser has it cached already.
- With `WebGpuBoundary` and a `fallback` the crate makes this choice for you;
  the arrangement here exists because the engine is behind a lazy loader and
  must not even be downloaded without WebGPU.
- An adapter is not a device: the device request can still fail inside the
  engine, which is why the page also listens for `LoadStage::NoGpu`.

**See also.** "Ask whether the browser has WebGPU before downloading a GPU
piece" in BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Show the catalogue as
still pictures so the first page downloads no GPU code" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md; "Show a carousel of
still pictures where the browser has no WebGPU" in BLUEPRINTS-ComponentsAndForms.md;
"Show stills in the scene's place without WebGPU and lift the loading overlay"
in BLUEPRINTS-Building3DApplications.md; the
CodeBrix.WebPlatform.WebGpu AGENT-README.txt, GETTING A DEVICE, AND THE "NOT
AVAILABLE" MESSAGE.

### Start an animation player on its poster frame under reduced motion

**Also seen in.** CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/page.rs (start time and pause from the address)

**When you want this.** A visitor who asked the system for reduced motion
should not be met by a moving picture. The player should open paused on a
moment chosen to stand still well, with Play still there if they want it.
Developer options from the address (a start time, a paused start, a version)
should go through the same start-up step.

**The shape.** The player reads its start choices once, in a `use_hook`: the
opened query (kept by the platform before the router dropped it) and the
`(prefers-reduced-motion: reduce)` media query through web-sys. When the
canvas's layers are built, before the first frame, it seeks the shared
`CanvasClock` to the poster time and pauses it - or to the requested time.

**Code.**

```rust
// Pattern
use codebrix_webplatform::browser::opened_query_value;

fn reduced_motion() -> bool {
    web_sys::window()
        .and_then(|w| w.match_media("(prefers-reduced-motion: reduce)").ok().flatten())
        .map(|m| m.matches())
        .unwrap_or(false)
}

/// How the page asked to start.
#[derive(Clone, Debug, PartialEq)]
struct Start {
    t: f64,
    paused: bool,
    variant: Option<Variant>,
    reduced: bool,
}

impl Start {
    fn from_address() -> Start {
        let number = |key: &str| opened_query_value(key).and_then(|v| v.parse::<f64>().ok()).filter(|v| v.is_finite());
        Start {
            t: number("t").unwrap_or(0.0).max(0.0),
            paused: matches!(opened_query_value("paused").as_deref(), Some("1") | Some("true")),
            variant: opened_query_value("variant").and_then(|v| Variant::from_id(&v)),
            reduced: reduced_motion(),
        }
    }
}
```

```rust
// Pattern
// When the layers are built (before the first frame):
if start.reduced {
    clock.seek(scene.poster());
    clock.pause();
} else {
    clock.seek(start.t);
}
if start.paused {
    clock.pause();
}
```

```rust
// Pattern
#[component]
pub fn ItemPlayer(context: GpuContext, fonts: FontRegistry, request: PlayRequest) -> Element {
    let start = use_hook(Start::from_address);
    let clock = use_hook(CanvasClock::new);
    // ... build the layers with `start` and `clock`, then render the WebGpuCanvas
}
```

**Watch for.**
- Cargo.toml needs the web-sys `MediaQueryList` feature for `match_media`.
- `codebrix_webplatform::browser::capture_opened_query()` must be the first
  call in `main`; the query of a page reached by a link inside the
  application is then empty, so such a page starts plainly.
- Under reduced motion, version buttons switch at once instead of wiping
  (pass `animate = false`).
- A poster frame is part of the film's own definition (the `poster()` of the
  film trait); choose a moment that reads well as a still.

**See also.** "Keep the query string a page was opened with" in the
CodeBrix.WebPlatform.PlayTest blueprints (BLUEPRINTS-ApplicationStructure.md);
"Start at a scene, a time and a paused clock from the address" in the
CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ApplicationAndBuild.md);
"Leave motion out for visitors who ask for reduced motion" in
BLUEPRINTS-ComponentsAndForms.md.

### Switch versions with timed wipes and a walk-through on the canvas clock

**When you want this.** The viewer presses a version button while the item
plays and the new version washes in over the old one; a "walk-through" button
starts from the first version and washes each later one in, in turn. Pausing
must freeze a wipe half-way, and seeking must show the same frame again.

**The shape.** A small state machine with no clock of its own: every method
takes the canvas clock's time. `choose` records a wipe (from, to, start,
length) or switches at once when animation is off; `look(now)` returns what
to draw - one version, or a wipe at an eased fraction - and drops a finished
wipe; the walk-through is a pure function of the time since it began. The
`AnimationLayer`'s closure asks `look(frame.info.time)` every frame and draws
it. Because all of it is measured on the canvas clock, pausing the clock
pauses the wipe. `Variant` is the player's name for the film's versions (a
`Copy` enum with an `ALL` list in order and an `index()`), and the scene holds
one built session per version.

**Code.**

```rust
// Pattern
/// What is on screen at a moment.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Look {
    Steady(Variant),
    /// `to` washing in over `from`, `fraction` (0..1, eased) of the way.
    Wipe { from: Variant, to: Variant, fraction: f64 },
}

impl Look {
    pub fn target(self) -> Variant {
        match self {
            Look::Steady(v) => v,
            Look::Wipe { to, .. } => to,
        }
    }
}

pub const BUTTON_WIPE: f64 = 1.2;
pub const WALK_FIRST_HOLD: f64 = 2.0;
pub const WALK_WIPE: f64 = 2.6;
pub const WALK_HOLD: f64 = 2.0;

/// Slow in, slow out.
pub fn ease(u: f64) -> f64 {
    let u = u.clamp(0.0, 1.0);
    0.5 - 0.5 * (std::f64::consts::PI * u).cos()
}

#[derive(Clone, Copy)]
struct Wiping {
    from: Variant,
    to: Variant,
    start: f64,
    length: f64,
}

pub struct Stage {
    pub available: usize,
    pub shown: Variant,
    wiping: Option<Wiping>,
    walk_through: Option<f64>,
}

impl Stage {
    pub fn new(available: usize, shown: Variant) -> Stage {
        Stage { available: available.max(1), shown, wiping: None, walk_through: None }
    }

    /// A version button: `variant` washes in (at once when `animate` is false:
    /// a paused clock, reduced motion). Ends a walk-through.
    pub fn choose(&mut self, variant: Variant, now: f64, animate: bool) {
        if variant.index() >= self.available {
            return;
        }
        self.walk_through = None;
        if let Some(w) = self.wiping.take() {
            self.shown = w.to;
        }
        if variant == self.shown {
            return;
        }
        if animate {
            self.wiping = Some(Wiping { from: self.shown, to: variant, start: now, length: BUTTON_WIPE });
        }
        self.shown = variant;
    }

    /// Starts the walk-through at clock time `now`.
    pub fn start_walk_through(&mut self, now: f64) {
        self.wiping = None;
        self.shown = Variant::ALL[0];
        self.walk_through = Some(now);
    }

    /// What to draw at clock time `now`; moves the state on.
    pub fn look(&mut self, now: f64) -> Look {
        if let Some(start) = self.walk_through {
            let (look, done) = self.walk_at((now - start).max(0.0));
            self.shown = look.target();
            if done {
                self.walk_through = None;
            }
            return look;
        }
        if let Some(w) = self.wiping {
            let u = (now - w.start) / w.length;
            if (0.0..1.0).contains(&u) {
                return Look::Wipe { from: w.from, to: w.to, fraction: ease(u) };
            }
            self.wiping = None;
        }
        Look::Steady(self.shown)
    }

    /// The walk-through at `b` seconds into it, and whether it has finished.
    fn walk_at(&self, b: f64) -> (Look, bool) {
        if b < WALK_FIRST_HOLD {
            return (Look::Steady(Variant::ALL[0]), false);
        }
        let mut b = b - WALK_FIRST_HOLD;
        for step in 1..self.available {
            let (from, to) = (Variant::ALL[step - 1], Variant::ALL[step]);
            if b < WALK_WIPE {
                return (Look::Wipe { from, to, fraction: ease(b / WALK_WIPE) }, false);
            }
            b -= WALK_WIPE;
            if step + 1 < self.available && b < WALK_HOLD {
                return (Look::Steady(to), false);
            }
            b -= WALK_HOLD;
        }
        (Look::Steady(Variant::ALL[self.available - 1]), true)
    }
}
```

The layer's closure asks the stage each frame:

```rust
// Pattern
let stage = Rc::new(RefCell::new(Stage::new(available, start_variant)));
let scene = Rc::new(RefCell::new(built_scene));
let inner = {
    let (stage, scene) = (stage.clone(), scene.clone());
    AnimationLayer::new(move |frame, vector| {
        let look = stage.borrow_mut().look(frame.info.time);
        let t = scene.borrow().local(frame.info.time);
        scene.borrow_mut().draw(look, t, vector, frame.info.width, frame.info.height);
    })
};
```

A version button and the walk-through button act on the same shared state and
clock:

```rust
// Pattern
onclick: {
    let (clock, stage) = (clock.clone(), stage.clone());
    move |_| {
        let animate = !clock.is_paused() && !reduced_motion;
        stage.borrow_mut().choose(variant, clock.elapsed(), animate);
    }
},
```

```rust
// Pattern
let walk_through = {
    let (clock, stage) = (clock.clone(), stage.clone());
    move |_| {
        stage.borrow_mut().start_walk_through(0.0);
        clock.seek(0.0);
        clock.resume();
    }
};
```

**Watch for.**
- `draw(look, ...)` draws `Look::Steady` as `FilmScene::draw` does (see
  "Declare a long film as a type that builds its sessions once") and
  `Look::Wipe` with `SessionWipe` over the two sessions, both given the same
  `t`.
- Give the stage no clock: the canvas clock is the one source of time, so
  pause, seek and the keys need no extra wiring.
- With the clock paused (or reduced motion), switch at once: a wipe that
  starts while the clock stands still would never move.
- The state machine is plain Rust; test it natively with made-up times.
- A wipe held at a fraction (a "pinned" look from the address) is a third
  branch at the top of `look` - handy for inspecting the edge.

**See also.** "Declare a long film as a type that builds its sessions once";
"Build several versions of one film from one choreography"; "Wipe between two
renders with a soft straight edge or an iris" in the
CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-Animation-WipesBlendsAndLooks.md).

## Timing

### Write a film's timing as a choreography module of pure functions of time

**When you want this.** Any film longer than a few seconds. Timing scattered through the
drawing code cannot be read, retimed or tested; timing in one module reads like an exposure
sheet and is shared by every version.

**The shape.** A `choreography.rs` (or `story.rs`) beside the film's `mod.rs`. Its doc comment
opens with the film's time table - scene by scene, start and end - so the file is the film's
schedule. Constants hold the length, the poster time and the fixed places. Every moving thing is
one public function of `t` returning a number, a point or a small pose struct; easing comes from
the film set's `span` and curves. Moves of many members are written as a list of (start, end) spans
with a stagger per member. Nothing here touches the Animation crate, so the module compiles and
tests natively.

**Code.**

```rust
// Pattern
//! WHEN EVERYTHING HAPPENS - the one choreography every version is bound to, so the versions stay
//! in step. Units are the film's calibrated frame (1280 x 720).
//!
//!    0.0 -  2.0  SCENE 1  the floor draws itself on
//!    1.5 -  7.0  SCENE 2  the ball drops in and bounces, each bounce lower
//!    8.5 - 12.0  SCENE 3  the title card arrives under the resting ball
//!   12.0 - 14.0  SCENE 4  everything draws back; the film loops

use crate::engine::films::film_set::{gentle, lerp, span};

/// The film's length (it loops).
pub const DURATION: f64 = 14.0;
/// A still that shows it whole: the ball at rest over the title.
pub const POSTER: f64 = 10.6;
/// The floor's height, and the ball's radius.
pub const FLOOR: f64 = 560.0;
pub const RADIUS: f64 = 40.0;
/// Where the ball travels across the frame.
pub const ACROSS: (f64, f64) = (240.0, 1040.0);
/// The bounces: (when it lands, the height of the arc that follows).
pub const BOUNCES: [(f64, f64); 4] = [(2.6, 300.0), (4.2, 180.0), (5.4, 90.0), (6.2, 0.0)];

/// The ball's centre at `t`: falling into the first landing, then an arc between landings.
pub fn ball_centre(t: f64) -> (f64, f64) {
    let x = lerp(ACROSS.0, ACROSS.1, gentle(span(t, 1.5, 7.0)));
    let rest = FLOOR - RADIUS;
    let first = BOUNCES[0].0;
    if t < first {
        let u = span(t, 1.5, first);
        return (x, lerp(-RADIUS, rest, u * u));
    }
    for pair in BOUNCES.windows(2) {
        let ((land, height), (next, _)) = (pair[0], pair[1]);
        if t < next {
            let u = span(t, land, next);
            return (x, rest - 4.0 * height * u * (1.0 - u));
        }
    }
    (x, rest)
}

/// The squash on landing (1: round).
pub fn squash(t: f64) -> f64 {
    let hit = BOUNCES.iter().map(|&(land, _)| (1.0 - ((t - land).abs() / 0.08)).max(0.0)).fold(0.0, f64::max);
    1.0 - 0.25 * hit
}

/// How much of the floor line is drawn.
pub fn floor_drawn(t: f64) -> f64 {
    gentle(span(t, 0.0, 2.0)) * (1.0 - gentle(span(t, 12.4, 13.6)))
}

/// The ball's presence: it draws back at the end with everything else.
pub fn ball_alpha(t: f64) -> f64 {
    gentle(span(t, 1.4, 1.7)) * (1.0 - gentle(span(t, 12.0, 12.8)))
}

/// The title: how much is revealed, and its alpha.
pub fn title(t: f64) -> (f64, f64) {
    (span(t, 8.6, 10.0), 1.0 - gentle(span(t, 12.0, 12.8)))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_ball_touches_the_floor_at_every_landing() {
        for (land, _) in BOUNCES {
            assert!((ball_centre(land).1 - (FLOOR - RADIUS)).abs() < 1e-9);
        }
    }

    #[test]
    fn the_poster_shows_the_title_whole() {
        assert!(title(POSTER).0 >= 1.0 && title(POSTER).1 >= 1.0);
    }
}
```

When a group of members moves between formations, list the moves once and give each member a
stagger; between moves each member holds its station:

```rust
// Pattern
/// The group's moves between stations: (start, end) of the whole group.
pub const MOVES: [(f64, f64); 3] = [(3.0, 5.0), (6.0, 8.0), (9.0, 11.0)];
/// How much later each member leaves than the one before.
const STAGGER: f64 = 0.08;

/// Member `k`'s pose at `t`: at a station, or blended toward the next one.
pub fn pose(k: usize, t: f64) -> Pose {
    let delay = STAGGER * k as f64;
    let mut at = 0;
    for (i, &(start, end)) in MOVES.iter().enumerate() {
        let (s, e) = (start + delay, end + delay);
        if t < s {
            break;
        }
        if t < e {
            return blend(station(i, k, t), station(i + 1, k, t), settle((t - s) / (e - s)));
        }
        at = i + 1;
    }
    station(at, k, t)
}
```

**Watch for.**
- Write the time table in the doc comment first and keep it true; it is what a reader (and the
  next editor of the film) navigates by.
- Return small structs (`Pose { x, y, rot, scale }`) rather than tuples once a function returns
  more than two values; bindings then pick the field they need.
- A speed can be derived from the pose itself (the distance between `pose(t)` and
  `pose(t - 0.05)`), so effects that depend on motion (trails, blur) need no extra state.

### Move a character by the distance it travels, paced over a cue

**When you want this.** A walk, a run or a roll that must start and stop on given times, speed
up and slow down, and never let a planted foot slide. Driving the step cycle from time makes feet
skate whenever the speed changes; driving it from distance keeps them planted.

**The shape.** Two pure helpers built once with the film's performance. A `Pace` turns a speed
profile (any function of the seconds into a cue) into "how far along" (0..1) at a time,
normalised so the body arrives exactly at the cue's end. The step cycle is then a function of the
distance gone, not the time: the phase is distance divided by stride, and a foot is planted at a
place fixed by its cycle number until it lifts. Poses are computed from those two numbers.

**Code.**

```rust
// Pattern
/// A pace over a cue: how far (0..1 of the way) a body has gone at a time, from a speed profile
/// scaled so it arrives exactly at the cue's end.
pub struct Pace {
    start: f64,
    duration: f64,
    travelled: Vec<f64>,
}

impl Pace {
    pub fn new(start: f64, duration: f64, speed: impl Fn(f64) -> f64) -> Pace {
        const STEPS: usize = 480;
        let mut raw = vec![0.0; STEPS + 1];
        let mut sum = 0.0;
        for (i, slot) in raw.iter_mut().enumerate().skip(1) {
            sum += speed(duration * (i as f64 - 0.5) / STEPS as f64).max(0.0);
            *slot = sum;
        }
        let travelled = raw.iter().map(|r| r / sum.max(1e-9)).collect();
        Pace { start, duration, travelled }
    }

    pub fn at(&self, t: f64) -> f64 {
        let steps = self.travelled.len() - 1;
        let f = (t - self.start) / self.duration * steps as f64;
        if f <= 0.0 {
            return 0.0;
        }
        if f >= steps as f64 {
            return 1.0;
        }
        let i = f as usize;
        self.travelled[i] + (self.travelled[i + 1] - self.travelled[i]) * (f - i as f64)
    }
}
```

```rust
// Pattern
const STRIDE: f64 = 110.0;
/// The part of each cycle a foot is on the ground.
const DUTY: f64 = 0.6;

pub struct Hop {
    x0: f64,
    x1: f64,
    pace: Pace,
}

impl Hop {
    /// Gathers speed from a standstill and brakes into the stop over its last second.
    pub fn new(x0: f64, x1: f64, start: f64, end: f64) -> Hop {
        let duration = end - start;
        let pace = Pace::new(start, duration, move |s| (s / 0.4).min(1.0).max(0.15) * (1.0 - 0.9 * smooth((s - (duration - 1.0)) / 1.0)));
        Hop { x0, x1, pace }
    }

    /// The body's x, and the foot's x and lift, at `t`.
    pub fn at(&self, t: f64) -> (f64, f64, f64) {
        let x = self.x0 + (self.x1 - self.x0) * self.pace.at(t);
        let phase = (x - self.x0) / STRIDE; // cycles by DISTANCE, not by time
        let n = phase.floor();
        let p = phase - n;
        let planted = self.x0 + (n + 0.5) * STRIDE;
        if p < DUTY {
            return (x, planted, 0.0); // on the ground: it does not move, whatever the body does
        }
        let u = (p - DUTY) / (1.0 - DUTY);
        let next = planted + STRIDE;
        (x, planted + (next - planted) * smooth(u), 14.0 * (std::f64::consts::PI * u).sin())
    }
}

fn smooth(u: f64) -> f64 {
    let u = u.clamp(0.0, 1.0);
    u * u * (3.0 - 2.0 * u)
}
```

**Watch for.**
- Build `Pace` tables once (in the film's `new`, inside the performance struct held by `Rc`), not
  per frame: hundreds of samples each frame for every character adds up.
- Give strides a small seeded variation by distance (`DrawingNoise::value` of the distance) so no
  two steps are quite alike; keep it seeded so every version and every seek agree.
- A body that follows a path (a swim, a slide) can do the same with its head: a `Pace` along the
  path's length, every point of the body placed where the head was `s` units earlier.

### Cut a film into shots from one table, with dissolves and a camera move per shot

**When you want this.** A film told in shots rather than one continuous take: a storyboard
reel, an animatic, a trailer, an explainer with cuts. The shot list should be data you can read
and retime in one place, and every version of the film should cut at the same moments.

**The shape.** The timing module holds a `const` table of shots: number, start, end, dissolve
length, and the camera at the start and end of the shot's move. Two functions read the table:
`shown(i, t)` (1 while shot `i` plays, rising through its dissolve, still 1 under the next shot
while that one dissolves in) and `camera(i, t)` (the move eased between its two cameras, plus a
keyed hand-held shake where a shot asks for one). Each shot is drawn into its own layers, one
per depth plane, named after the shot; the film binds each layer's opacity to `shown` and its
anchor, position, scale and rotation to the camera as felt at that plane's depth. Native tests
check the table has no gaps and always has a whole shot on screen.

**Code.**

```rust
// Pattern
//! THE REEL'S TIMING: the shots on their timeline and the camera inside each shot, as pure
//! functions of the film time (so every version cuts and moves together).
//!
//!   SC 01   1    0.0 -  6.0   the ball on the shelf; push in
//!           2    6.0 - 12.0   it rolls off (dissolve in); pan with it
//!   SC 02   3A  12.0 - 15.0   the bounce; hand-held shake
//!           3B  15.0 - 24.0   it comes to rest; pull back, fade to black

use codebrix_webgpu_animation::planes::DrawingRandom;

use crate::engine::films::film_set::{gentle, lerp, span};

pub const DURATION: f64 = 24.0;
/// The shot's window in the frame (x, y, width, height), and the drawing's point at its centre.
pub const WINDOW: (f64, f64, f64, f64) = (80.0, 60.0, 1120.0, 470.0);
pub const REST: (f64, f64) = (560.0, 235.0);

/// Where the camera looks inside a shot: the drawing's point at the window's centre, and zoom.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Cam {
    pub x: f64,
    pub y: f64,
    pub z: f64,
}

const fn cam(x: f64, y: f64, z: f64) -> Cam {
    Cam { x, y, z }
}

/// One shot.
#[derive(Clone, Copy, Debug)]
pub struct Shot {
    pub number: &'static str,
    pub scene: u32,
    pub start: f64,
    pub end: f64,
    /// How long it takes to dissolve in (0: a cut).
    pub dissolve: f64,
    pub from: Cam,
    pub to: Cam,
    /// The move's span, seconds after the shot's start.
    pub moving: (f64, f64),
    /// How hard the camera shakes (0: locked off).
    pub shake: f64,
}

pub const SHOTS: [Shot; 4] = [
    Shot { number: "1", scene: 1, start: 0.0, end: 6.0, dissolve: 0.0, from: cam(560.0, 245.0, 1.0), to: cam(560.0, 230.0, 1.1), moving: (0.0, 6.0), shake: 0.0 },
    Shot { number: "2", scene: 1, start: 6.0, end: 12.0, dissolve: 0.8, from: cam(470.0, 235.0, 1.0), to: cam(690.0, 235.0, 1.0), moving: (0.4, 5.6), shake: 0.0 },
    Shot { number: "3A", scene: 2, start: 12.0, end: 15.0, dissolve: 0.0, from: cam(560.0, 235.0, 1.05), to: cam(560.0, 235.0, 1.05), moving: (0.0, 3.0), shake: 0.7 },
    Shot { number: "3B", scene: 2, start: 15.0, end: 24.0, dissolve: 0.0, from: cam(560.0, 235.0, 1.1), to: cam(560.0, 235.0, 0.9), moving: (0.5, 8.0), shake: 0.0 },
];

/// How much of shot `i` is on screen at `t`.
pub fn shown(i: usize, t: f64) -> f64 {
    let s = SHOTS[i];
    if t >= s.start && t < s.end {
        if s.dissolve > 0.0 && t < s.start + s.dissolve {
            return gentle(span(t, s.start, s.start + s.dissolve));
        }
        return 1.0;
    }
    // Still whole under the next shot while that one dissolves in over it.
    if let Some(next) = SHOTS.get(i + 1) {
        if next.dissolve > 0.0 && t >= next.start && t < next.start + next.dissolve {
            return 1.0;
        }
    }
    0.0
}

/// Shot `i`'s camera at `t`, and its roll: the move eased, plus a keyed shake.
pub fn camera(i: usize, t: f64) -> (Cam, f64) {
    let s = SHOTS[i];
    let u = gentle(span(t, s.start + s.moving.0, s.start + s.moving.1));
    let mut c = Cam { x: lerp(s.from.x, s.to.x, u), y: lerp(s.from.y, s.to.y, u), z: lerp(s.from.z, s.to.z, u) };
    let mut roll = 0.0;
    if s.shake > 0.0 {
        // Ten new positions a second, held between: a keyed shake, the same on every play.
        let step = (t * 10.0).floor() as i64;
        let mut random = DrawingRandom::for_key(101 + i as i64, step);
        c.x += s.shake * random.uniform(-6.0, 6.0);
        c.y += s.shake * random.uniform(-3.0, 3.0);
        roll = s.shake * random.uniform(-0.6, 0.6);
    }
    (c, roll)
}

/// The camera as a plane of depth `k` feels it (1 the drawing's own plane, below 1 farther,
/// above 1 nearer): the layer's anchor, position and scale.
pub fn layer_transform(c: Cam, k: f64) -> ((f64, f64), (f64, f64), f64) {
    let (ox, oy) = (WINDOW.0 + WINDOW.2 / 2.0, WINDOW.1 + WINDOW.3 / 2.0);
    let ax = REST.0 + (c.x - REST.0) * k;
    let ay = REST.1 + (c.y - REST.1) * k;
    ((ax, ay), (ox - ax, oy - ay), c.z.max(0.05).powf(k))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_shots_follow_each_other_without_gaps() {
        assert_eq!(SHOTS[0].start, 0.0);
        assert_eq!(SHOTS[SHOTS.len() - 1].end, DURATION);
        for pair in SHOTS.windows(2) {
            assert_eq!(pair[0].end, pair[1].start);
        }
    }

    #[test]
    fn one_shot_is_always_whole_on_screen() {
        let mut t = 0.0;
        while t < DURATION {
            assert!((0..SHOTS.len()).any(|k| shown(k, t) >= 1.0), "nothing whole at {t}");
            t += 0.05;
        }
    }
}
```

The film draws each shot into its own planes and binds them by layer name:

```rust
// Pattern
use codebrix_webgpu_animation::models::{AnimatedProperty, BindingTarget};

use self::story::{self as st, SHOTS};
use crate::engine::films::film_set::{bind_float, bind_point};

/// A shot's planes and their depths (multiplane).
const PLANES: [(&str, f64); 3] = [("far", 0.6), ("mid", 1.0), ("near", 1.3)];

fn plane(i: usize, name: &str) -> String {
    format!("S{i}-{name}")
}

fn shots(s: &mut DrawingSession) -> Result<(), String> {
    for i in 0..SHOTS.len() {
        draw_shot(s, i)?; // adds plane(i, "far"), plane(i, "mid"), plane(i, "near") as it needs them
        for (name, k) in PLANES {
            let layer = plane(i, name);
            if s.get_layer(&layer).is_none() {
                continue;
            }
            let target = BindingTarget::layer(&layer);
            bind_float(s, target.clone(), AnimatedProperty::Opacity, move |t| st::shown(i, t))?;
            bind_point(s, target.clone(), AnimatedProperty::Anchor, move |t| st::layer_transform(st::camera(i, t).0, k).0)?;
            bind_point(s, target.clone(), AnimatedProperty::Position, move |t| st::layer_transform(st::camera(i, t).0, k).1)?;
            bind_float(s, target.clone(), AnimatedProperty::Scale, move |t| st::layer_transform(st::camera(i, t).0, k).2)?;
            bind_float(s, target, AnimatedProperty::Rotation, move |t| st::camera(i, t).1)?;
        }
    }
    Ok(())
}
```

**Watch for.**
- A shake made of smooth noise looks like a drifting camera; a shake keyed to a fixed number of
  positions a second, held between, looks hand-held. Key it with `DrawingRandom::for_key` on the
  step number so a seek shows the same shake.
- Layers are drawn back to front in the order they were added: draw a shot's planes far to near,
  and add shots in order so a dissolving shot lies over the one it replaces.
- Cover everything outside the shot's window with a frame that has the window cut out (see
  "Burn a timeline strip, a playhead and a timecode into the film"); the planes' camera moves
  carry the drawings past the window's edges.

### Fade to black and cut through black with one veil bound to the time

**When you want this.** A film that opens from black, cuts between beats through black, and
closes to black so its loop is invisible; or one that dims everything behind a title so the
words can be read.

**The shape.** The timing module has one `black(t)` function: the maximum of the opening fade,
each cut's dip and the closing fade. The film adds a veil as its last layer, fixed to the frame
(parallax 0 under a moving camera): a full-frame rectangle made once, drawn by an
`AnimatedShape` at the veil's opacity, and not at all while the veil is clear. Scene changes are
timed to the exact moment `black(t)` is 1, so they are never seen.

**Code.**

```rust
// Pattern
/// The cut between the two beats, inside the black.
pub const CUT: f64 = 6.0;

/// How dark the whole frame is (0 clear, 1 black): the opening, the cut, the close.
pub fn black(t: f64) -> f64 {
    let open = 1.0 - gentle(span(t, 0.0, 1.2));
    let cut = gentle(span(t, 5.2, CUT)) - gentle(span(t, CUT, 6.8));
    let close = gentle(span(t, DURATION - 1.2, DURATION - 0.1));
    open.max(cut).max(close).clamp(0.0, 1.0)
}
```

```rust
// Pattern
use codebrix_webgpu_animation::shapes::{AnimatedShape, DrawingShape, RectangleShape, RectangleShapeOptions};

/// A veil over the whole frame, its opacity a function of the time.
fn veil(s: &mut DrawingSession, name: &str, ink: Color, alpha: impl Fn(f64) -> f64 + 'static) -> Result<(), String> {
    let options = RectangleShapeOptions { stroke_thickness: 1.0, color: Some(ink), is_filled: true, corner_radius: 0.0 };
    // A little larger than the frame, so no edge shows at any zoom of the device pixels.
    let rect = RectangleShape::new(-4.0, -4.0, FRAME.0 as f32 + 8.0, FRAME.1 as f32 + 8.0, options)?;
    let layer = s.add_layer(name, ink);
    layer.set_parallax(0.0)?;
    layer.add_element(AnimatedShape::new(move |t| {
        let a = alpha(t);
        if a <= 0.002 {
            return None;
        }
        let mut shape = DrawingShape::from(rect.clone());
        shape.set_opacity(a.min(1.0) as f32);
        Some(shape)
    }, 0.0));
    Ok(())
}

// Last in every version that is not drawn on paper:
veil(&mut s, "Black", colour(palette::LINE, 1.0), story::black)?;
// Before the title, a softer veil so the words read over the busy picture:
veil(&mut s, "Dim", colour(palette::DARK, 1.0), |t| 0.4 * story::title(t).1)?;
```

**Watch for.**
- Things that change at the cut (which set is on screen, where the camera is) should switch with
  time windows or `if t < CUT` inside their functions, at the exact time the veil is whole.
- A film that loops through black needs nothing else to hide its seam; one that does not must
  end exactly where it began (see "Make a film loop without a seam, and prove it with native
  tests").

### Make a film loop without a seam, and prove it with native tests

**When you want this.** A film that plays round and round on a page. The viewer must not see the
moment it wraps: everything must be where it was at the start, moving the way it moved.

**The shape.** Three habits. Things that cycle choose their rate so they complete a whole number
of cycles in the film's length. Things that happen end by returning to their opening state
before the end (or the film closes and opens through black). Textures that evolve - clouds,
smoke - are a short cycle of pictures computed once on a closed path through noise, crossfaded
round the loop. A `#[cfg(test)]` module in the choreography asserts that the state at `0` and at
`DURATION - 1e-9` agree; the choreography has no crate dependency, so the tests run natively.

**Code.**

```rust
// Pattern
/// The wheel turns exactly three times round the film, so it is turning as it began.
pub const SPIN: f64 = std::f64::consts::TAU * 3.0 / DURATION;

pub fn wheel_turn(t: f64) -> f64 {
    SPIN * t
}

/// The lamp blinks once as the film comes home, and is steady at both ends.
pub fn lamp(t: f64) -> f64 {
    1.0 - 0.7 * (std::f64::consts::PI * span(t, DURATION - 1.4, DURATION - 0.4)).sin().powi(2)
}
```

```rust
// Pattern
use codebrix_webgpu_animation::images::ImageSource;
use codebrix_webgpu_animation::planes::DrawingNoise;

/// How many pictures make one breath of the loop, and their size (stretched by the renderer).
pub const FRAMES: usize = 6;
const SIZE: (u32, u32) = (256, 96);

/// The cycle of cloud pictures: frame i samples the noise at a point on a circle in (drift, z),
/// so the last picture leads back into the first.
pub fn frames() -> Result<Vec<ImageSource>, String> {
    let (w, h) = SIZE;
    (0..FRAMES).map(|i| {
        let angle = std::f64::consts::TAU * i as f64 / FRAMES as f64;
        let (drift, z) = (0.5 * angle.cos(), 0.5 * angle.sin());
        let mut rgba = Vec::with_capacity((w * h * 4) as usize);
        for y in 0..h {
            for x in 0..w {
                let n = DrawingNoise::gradient_3d(x as f64 / 64.0 + drift, y as f64 / 48.0, z, 7);
                let alpha = ((n + 0.3) / 0.9).clamp(0.0, 1.0);
                rgba.extend_from_slice(&[236, 236, 244, (alpha * 255.0).round() as u8]);
            }
        }
        ImageSource::from_rgba_vec(rgba, w, h)
    }).collect()
}

/// Which two pictures to draw at `t`, and how much of the second.
pub fn crossfade(t: f64, duration: f64) -> (usize, usize, f64) {
    let p = (t / duration).rem_euclid(1.0) * FRAMES as f64;
    let i = p.floor() as usize % FRAMES;
    (i, (i + 1) % FRAMES, p - p.floor())
}
```

```rust
// Pattern
let pictures = Rc::new(clouds::frames()?); // once, in the film's new()
let factory = move |t: f64| -> Option<DrawingShape> {
    let (i, j, u) = clouds::crossfade(t, c::DURATION);
    let mut cloud = DrawingGroup::new(None);
    for (k, weight) in [(i, 1.0 - u), (j, u)] {
        let picture = ImageShape::new(pictures[k].clone(), RectangleF::new(-640.0, -240.0, 1280.0, 480.0), ImageShapeOptions::default()).ok()?;
        cloud.add(DrawingShape::from(picture).with_opacity(weight as f32));
    }
    Some(cloud.into())
};
```

```rust
// Pattern
#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_film_loops_without_a_seam() {
        let end = DURATION - 1e-9;
        assert!((wheel_turn(end) - std::f64::consts::TAU * 3.0).abs() < 1e-6);
        assert!((lamp(0.0) - lamp(end)).abs() < 1e-6);
        let (a, b) = (ball_centre(0.0), ball_centre(end));
        assert!((a.0 - b.0).abs() < 0.01 && (a.1 - b.1).abs() < 0.01, "{a:?} {b:?}");
    }
}
```

**Watch for.**
- A crossfaded picture cycle costs no offscreen work (unlike a blur or a glow), so it stays
  cheap inside a wipe or a faded group.
- An event that runs on past the end (a ring still spreading) must be repeated at a negative
  start too, or it pops at the wrap: start the time window before zero, or offset the element's
  time by `-begin` so it is already running when the film begins.

## Versions

### Build several versions of one film from one choreography

**When you want this.** The same film shown in more than one finish - a pencil rough, a clean
line, the final colour; or a storyboard and the finished shot - with the viewer able to switch
between them, or wipe one over another, mid-film. The Animation crate fixes a shape as filled or
outlined when it is made, so each finish is its own session.

**The shape.** `build` maps the version to a private style enum and calls one function that
builds a session for that style. Shapes are drawn differently per style, but every element is
bound to the SAME functions of time from the film's choreography module, so a ball is in the same
place, at the same squash, in every version. Small predicates on the style enum (`on_paper()`,
`lit()`) keep the many `if` branches readable.

**Code.**

```rust
// Pattern
use codebrix_webgpu_animation::models::AnimatedProperty;
use codebrix_webgpu_animation::paths::{PathGeometry, PathStrokeCap, PathStrokeJoin, PathStrokeStyle, PathStrokeStyleOptions};
use codebrix_webgpu_animation::shapes::{DrawingShape, PathShape};
use codebrix_webgpu_animation::{Color, DrawingSession, DrawingSessionOptions};

use self::choreography as c;
use crate::engine::film::{Film, FilmSet, Version, FRAME};
use crate::engine::films::film_set::{bind_float, bind_point, colour, point};
use crate::shared::palette;

/// The film, with the geometry every version shares (made once).
pub struct BouncingBall {
    ball: PathGeometry,
}

impl BouncingBall {
    pub fn new() -> Result<BouncingBall, String> {
        Ok(BouncingBall { ball: PathGeometry::ellipse(point(0.0, 0.0), c::RADIUS as f32, c::RADIUS as f32) })
    }
}

/// The ways the versions draw.
#[derive(Clone, Copy, Debug, PartialEq)]
enum Look {
    Pencil,
    Ink,
    Paint,
}

impl Look {
    /// The two drawings are on paper; the paint is on its own ground.
    fn on_paper(self) -> bool {
        matches!(self, Look::Pencil | Look::Ink)
    }
}

impl Film for BouncingBall {
    fn duration(&self) -> f64 {
        c::DURATION
    }

    fn poster(&self) -> f64 {
        c::POSTER
    }

    fn build(&self, version: Version, film_set: &FilmSet) -> Result<DrawingSession, String> {
        let look = match version {
            Version::Rough => Look::Pencil,
            Version::Clean => Look::Ink,
            Version::Final => Look::Paint,
        };
        self.version(look, film_set)
    }
}

fn pen(width: f64) -> Result<PathStrokeStyle, String> {
    PathStrokeStyle::new(width as f32, PathStrokeStyleOptions { cap: PathStrokeCap::Round, join: PathStrokeJoin::Round, ..PathStrokeStyleOptions::default() })
}

impl BouncingBall {
    fn version(&self, look: Look, film_set: &FilmSet) -> Result<DrawingSession, String> {
        let ground = if look.on_paper() { palette::LIGHT } else { palette::DARK };
        let mut s = DrawingSession::new(DrawingSessionOptions { calibration_size: FRAME, layer_opacity: 255, background_fill_color: colour(ground, 1.0), fonts: Some(film_set.fonts.clone()), ..DrawingSessionOptions::default() });
        s.add_layer("Ball", colour(palette::LINE, 1.0));
        let shape: DrawingShape = match look {
            Look::Pencil => PathShape::with_style(self.ball.clone(), pen(0.9)?, Some(colour(palette::LINE, 0.6)), None, None).into(),
            Look::Ink => PathShape::with_style(self.ball.clone(), pen(2.0)?, Some(colour(palette::LINE, 1.0)), Some(colour(palette::LIGHT, 1.0)), None).into(),
            Look::Paint => PathShape::with_fill_color(self.ball.clone(), colour(palette::ACCENT, 1.0)).into(),
        };
        let id = s.get_layer_mut("Ball").ok_or("no such layer")?.add_element(shape);
        // The same functions of time in every version: a wipe between two finds the ball in one place.
        bind_point(&mut s, id, AnimatedProperty::Position, c::ball_centre)?;
        bind_float(&mut s, id, AnimatedProperty::ScaleY, c::squash)?;
        bind_float(&mut s, id, AnimatedProperty::Opacity, c::ball_alpha)?;
        Ok(s)
    }
}
```

**Watch for.**
- Keep every moving value in the choreography module (see "Write a film's timing as a
  choreography module of pure functions of time"), never inline in one version: an inline
  number drifts the moment someone edits one version and not the others.
- A version may add things the others lack (construction guides in the rough, a glow in the
  final), but not move anything the others also draw.
- Each version is a full session built up front; the cost of a film's construction grows with
  the versions it has. Build only the versions the viewer can reach.

### Separate what a character is from how each version draws it

**When you want this.** A film with characters or props that appear in several finishes - a
blue-pencil rough, a clean ink line, ink and paint. Writing each character three times is how
versions drift apart; describing it once and letting a "pen" render it per version keeps one
source of truth.

**The shape.** A rig returns, for a moment, a list of items: outlines (lists of points) with a
role - a silhouette mass, a colour patch, an open line, a dark detail, a construction guide, a
joint dot. A `Pen` for one version and one moment turns items into the crate's shapes inside a
`DrawingGroup`: the rough strokes masses in two wobbly passes and shows guides; the clean-up fills
masses with the paper and inks their outline, drawing it on while a reveal runs, with the rough
fading beneath; the paint fills with colour and a darker line, and drops guides. Characters are
`AnimatedShape`s whose factory asks the rig for items at `t` and the pen to draw them.

**Code.**

```rust
// Pattern
use codebrix_webgpu_animation::paths::{PathStrokeCap, PathStrokeJoin, PathStrokeStyle, PathStrokeStyleOptions};
use codebrix_webgpu_animation::planes::DrawingNoise;
use codebrix_webgpu_animation::shapes::{DrawingGroup, PathShape};
use codebrix_webgpu_animation::Color;

pub type P = (f64, f64);

/// What an outline is, so each version's pen can draw it its own way.
#[derive(Clone, Copy, Debug)]
pub enum Role {
    /// A silhouette part (filled; outlined in ink and in paint).
    Mass(Color),
    /// An open line (a mouth, a crease) of a width.
    Line(Color, f64),
    /// A construction line of the rough (rough only), at an alpha.
    Guide(f64),
    /// A catch-light.
    Gleam,
}

/// One outline of a character at a moment, in world units.
#[derive(Clone, Debug)]
pub struct Item {
    pub contours: Vec<Vec<P>>,
    pub closed: bool,
    pub role: Role,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Look {
    Rough,
    CleanUp,
    Paint,
}

/// A pen for one version and one moment.
#[derive(Clone, Copy, Debug)]
pub struct Pen {
    pub look: Look,
    /// The film time (the rough's boil).
    pub t: f64,
    /// How much of the clean-up line is drawn on (1: all of it).
    pub reveal: f64,
    pub seed: i64,
    /// The rough's strength (the rough under a clean-up line fades out).
    pub fade: f64,
}

fn round(width: f64) -> PathStrokeStyle {
    PathStrokeStyle::new(width.max(0.1) as f32, PathStrokeStyleOptions { cap: PathStrokeCap::Round, join: PathStrokeJoin::Round, ..PathStrokeStyleOptions::default() }).expect("a positive width")
}

impl Pen {
    pub fn new(look: Look, t: f64, seed: i64) -> Pen {
        Pen { look, t, reveal: 1.0, seed, fade: 1.0 }
    }

    pub fn with_reveal(mut self, reveal: f64) -> Pen {
        self.reveal = reveal.clamp(0.0, 1.0);
        self
    }

    /// The rough's wobble: every point nudged by noise that changes six times a second.
    fn wobble(&self, contours: &[Vec<P>], amount: f64, pass: i64) -> Vec<Vec<P>> {
        let boil = (self.t * 6.0).floor();
        let seed = self.seed * 5 + pass;
        contours.iter().map(|c| c.iter().map(|&(x, y)| {
            let dx = DrawingNoise::gradient(x * 0.038 + boil * 1.3, y * 0.038, seed);
            let dy = DrawingNoise::gradient(x * 0.038, y * 0.038 + boil * 2.9, seed + 17);
            (x + dx * amount, y + dy * amount)
        }).collect()).collect()
    }

    /// Draws the items, in order, into the group.
    pub fn draw(&self, items: &[Item], group: &mut DrawingGroup) {
        match self.look {
            Look::Rough => {
                let k = self.fade;
                for item in items {
                    match item.role {
                        Role::Mass(_) => {
                            group.add(PathShape::with_style(polyline_all(&self.wobble(&item.contours, 1.2, 1), item.closed), round(1.3), Some(pencil(0.8 * k)), None, None));
                            group.add(PathShape::with_style(polyline_all(&self.wobble(&item.contours, 2.4, 2), item.closed), round(0.9), Some(pencil(0.4 * k)), None, None));
                        }
                        Role::Guide(a) => {
                            group.add(PathShape::with_style(polyline_all(&self.wobble(&item.contours, 1.6, 4), item.closed), round(1.0), Some(pencil(a * k)), None, None));
                        }
                        Role::Line(_, w) => {
                            group.add(PathShape::with_style(polyline_all(&self.wobble(&item.contours, 0.9, 5), item.closed), round(0.75 * w), Some(pencil(0.5 * k)), None, None));
                        }
                        Role::Gleam => {}
                    }
                }
            }
            Look::CleanUp => {
                let r = self.reveal;
                if r < 1.0 {
                    // The rough beneath the clean-up, fading as the ink is drawn on.
                    Pen { look: Look::Rough, fade: 0.5 * (1.0 - r), ..*self }.draw(items, group);
                }
                for item in items {
                    let geometry = polyline_all(&item.contours, item.closed);
                    let mut shape = match item.role {
                        Role::Mass(_) => PathShape::with_style(geometry, round(1.9), Some(ink(1.0)), Some(paper(r * r)), None),
                        Role::Line(_, w) => PathShape::with_style(geometry, round(w.max(1.1)), Some(ink(1.0)), None, None),
                        Role::Gleam => PathShape::with_fill_color(geometry, paper(r)),
                        Role::Guide(_) => continue,
                    };
                    if r < 1.0 {
                        let _ = shape.set_trim_end(r as f32);
                    }
                    group.add(shape);
                }
            }
            Look::Paint => {
                for item in items {
                    let geometry = polyline_all(&item.contours, item.closed);
                    match item.role {
                        Role::Mass(c) => group.add(PathShape::with_style(geometry, round(1.2), Some(darker(c)), Some(c), None)),
                        Role::Line(c, w) => group.add(PathShape::with_style(geometry, round(w), Some(c), None, None)),
                        Role::Gleam => group.add(PathShape::with_fill_color(geometry, paper(0.9))),
                        Role::Guide(_) => continue,
                    };
                }
            }
        }
    }
}
```

(`pencil`, `ink`, `paper` and `darker` are the film's colour helpers over the film set's palette
tokens; `polyline_all` builds one path from a list of contours.)

The film adds each character once per version, as an element made for each moment:

```rust
// Pattern
let rig = self.rig.clone();       // Rc: made once in the film's new()
let moves = self.moves.clone();   // Rc: the performance, poses as functions of time
let factory = move |t: f64| -> Option<DrawingShape> {
    let pose = moves.pose(t)?;                        // None before it enters
    let items = rig.items(&pose, look == Look::Rough); // the rough also returns guides
    let mut group = DrawingGroup::new(None);
    Pen::new(look, t, 11).with_reveal(reveal(look, t, &[(3.5, 5.0)])).draw(&items, &mut group);
    Some(group.into())
};
s.get_layer_mut("Cast").ok_or("no such layer")?.add_element(AnimatedShape::new(factory, 0.0));
```

Still scenery goes through the same pens once, at build time: draw the items into a group and
add the group's children to the layer one by one, so each can carry its own time window or
binding.

```rust
// Pattern
let mut group = DrawingGroup::new(None);
Pen::new(look, 0.0, 7).draw(&world::scenery(look == Look::Rough), &mut group);
for child in group.get_children().to_vec() {
    s.get_layer_mut("World").ok_or("no such layer")?.add_element(child);
}
```

**Watch for.**
- Make the rough's wobble a function of `floor(t * 6)`, not of `t`: the line "boils" six times
  a second like a drawn rough, and a seek shows the same boil. Scenery passes a fixed time so it
  does not boil.
- Rigs return items in drawing order; the pen never reorders them. Put far limbs first.
- Keep the role list short. Every role is a decision each pen must make; a role only one version
  draws (a guide, a joint dot) is fine - the others skip it.

### Carry every version of a supporting file inside the file itself

**When you want this.** A film built in several versions (rough, clean, final) that uses a Lottie
or a self-animating SVG. One file per version triples the downloads and the bookkeeping; one file
that holds every version keeps them in step.

**The shape.** A naming convention agreed with whoever makes the files. In a Lottie file, each
version is a marker named after it; the film plays that marker's span with `LottieRange::Marker`.
In an SVG document, each part exists once per version as a group with the id
`<part>-<version>`; the film hides the other versions' groups with `get_part_mut(..).is_visible`.
A `document_time_offset` starts the SVG's own animation at a film time.

**Code.**

```rust
// Pattern
use std::sync::Arc;

use codebrix_webgpu_animation::lottie::{DrawingLottie, DrawingLottieAspect, DrawingLottieShape, LottiePlayOptions, LottiePlayback, LottieRange};
use codebrix_webgpu_animation::svg::{DrawingSvg, DrawingSvgAspect, DrawingSvgShape};
use codebrix_webgpu_animation::RectangleF;

/// The version's name in the files: a Lottie marker, and the suffix of an SVG group's id.
fn version_name(look: Look) -> &'static str {
    match look {
        Look::Pencil => "rough",
        Look::Ink => "clean",
        Look::Paint => "final",
    }
}

/// A Lottie element playing the version's marker, beginning at the session time `begin`.
fn lottie_in_version(lottie: Arc<DrawingLottie>, dest: RectangleF, version: &str, playback: LottiePlayback, begin: f64) -> Option<DrawingLottieShape> {
    let options = LottiePlayOptions { playback, range: LottieRange::Marker(version.to_string()), begin_time: begin, ..LottiePlayOptions::default() };
    DrawingLottieShape::new(lottie, dest, DrawingLottieAspect::Meet, options).ok()
}

/// An SVG element showing only the version's group of each named part (`<part>-<version>`),
/// its own animation starting `offset` seconds into the film.
fn svg_in_version(svg: Arc<DrawingSvg>, dest: RectangleF, version: &str, parts: &[&str], offset: f64) -> DrawingSvgShape {
    let mut shape = DrawingSvgShape::new(svg, dest, DrawingSvgAspect::Meet);
    shape.document_time_offset = offset;
    for part in parts {
        for other in ["rough", "clean", "final"] {
            if other != version {
                if let Ok(group) = shape.get_part_mut(&format!("{part}-{other}")) {
                    group.is_visible = false;
                }
            }
        }
    }
    shape
}
```

**Watch for.**
- Check the document's report after loading (see "Fetch a film's own files from its builder and
  draw nothing until they arrive"): a marker or group id that is misspelled in the file shows up
  there, or as a version that draws the wrong finish.
- Several elements can play one document from different moments (a ring under a splash, the same
  ring under a surfacing): give each its own `begin_time` and hold the last frame with
  `LottiePlayback::Hold` for one-shot events.

**See also.** "Play one Lottie marker's span and put the markers on the host's clock" and "Draw an
SVG document as an element and animate its parts by id" in the CodeBrix.WebPlatform.WebGpu
blueprints (BLUEPRINTS-Animation-SvgAndLottie.md).

## Building the drawing

### Build a film's shared geometry once and share it between its versions

**When you want this.** Path booleans, splines, trees cut from many parts, fur outlines - any
geometry that takes real work to make - used by several versions of a film. Making it inside each
version multiplies the cost of opening the film by the number of versions.

**The shape.** Three places, by lifetime. Geometry every version uses goes into fields of the
film struct, made in its `new()` (which the film's piece calls once), behind `Rc` when closures
need it. Values a pure function needs (a smooth course through keyed points) go into a
thread-local `OnceCell`, made on first use. Families of parts asked for by key from several
places (a tree of a kind, a seed and a level of detail) go into a thread-local map.

**Code.**

```rust
// Pattern
use std::cell::{OnceCell, RefCell};
use std::collections::HashMap;
use std::rc::Rc;

use codebrix_webgpu_animation::paths::{PathBooleanOperation, PathGeometry};

/// The film, with the geometry every version shares.
pub struct ShelfFilm {
    ball: PathGeometry,
    /// The shelf and its brackets united once (path combining is the costly part).
    shelf: Rc<PathGeometry>,
}

impl ShelfFilm {
    pub fn new() -> Result<ShelfFilm, String> {
        let parts: Vec<PathGeometry> = geometry::shelf_parts();
        let shelf = PathGeometry::combine_all(&parts, PathBooleanOperation::Union, None)?;
        Ok(ShelfFilm { ball: geometry::ball(), shelf: Rc::new(shelf) })
    }
}

thread_local! {
    /// The ball's course, made the first time anything asks for it.
    static COURSE: OnceCell<Monotone> = const { OnceCell::new() };
    /// Trees by (kind, seed, detailed), cut once and shared by every version.
    static TREES: RefCell<HashMap<(u8, i64, bool), Rc<Vec<PathGeometry>>>> = RefCell::new(HashMap::new());
}

/// The ball's height at `t` (it only ever moves down: a monotone curve through keyed points).
pub fn drop_y(t: f64) -> f64 {
    COURSE.with(|cell| cell.get_or_init(|| Monotone::new(&[(0.0, 80.0), (2.0, 300.0), (4.0, 520.0)])).at(t))
}

pub fn tree(kind: u8, seed: i64, detailed: bool) -> Rc<Vec<PathGeometry>> {
    TREES.with(|made| {
        made.borrow_mut().entry((kind, seed, detailed)).or_insert_with(|| Rc::new(cut_tree(kind, seed, detailed))).clone()
    })
}
```

**Watch for.**
- A monotone curve (Fritsch-Carlson style) through keyed values cannot overshoot; a Catmull-Rom
  table can. Use the monotone one for values that must only ever increase (a fall, a fill level,
  a camera that only moves on), Catmull-Rom for loose secondary motion.
- Thread-local caches live for the page; that is right for a film the page may show again, and
  wrong for anything large that is seen once.
- Stroke widths drawn in a shape's own units change with its scale; divide by the scale and
  round to eighths so the renderer's cache keeps the outline while the scale changes little.

### Batch a version's marks into a few elements with a painter

**When you want this.** Scenery or panels drawn from hundreds of small marks - ink lines, solid
masses, brush strokes. Each mark as its own element is one draw each; marks of one kind laid
down one after another can be one element.

**The shape.** A `Painter` wraps the session while a version is built. Drawing calls (`line`,
`solid`, `strokes`) do not add elements at once; they extend a pending batch - one
`PathGeometryBuilder` per run of same-coloured filled marks, one list of brush-stroke records per
run of strokes - and `flush` turns the batch into one element when the kind or colour changes,
the layer changes, or a group begins. `begin_group`/`end_group` collect marks into one movable
element with an optional time window; bindings asked for inside a group wait until the group is
on its layer.

**Code.**

```rust
// Pattern
use codebrix_webgpu_animation::models::ElementId;
use codebrix_webgpu_animation::paths::PathGeometryBuilder;
use codebrix_webgpu_animation::shapes::{BrushStrokesOptions, BrushStrokesShape, DrawingGroup, DrawingShape, PathShape};
use codebrix_webgpu_animation::strokes::{BrushStrokeRecord, BrushStrokeSet, BrushTips};
use codebrix_webgpu_animation::{Color, DrawingSession, PointF};

enum Pending {
    None,
    Strokes(Vec<BrushStrokeRecord>),
    Ink { builder: PathGeometryBuilder, color: Color },
}

/// Draws marks into a session's layers and groups, batching runs of one kind.
pub struct Painter<'a> {
    pub s: &'a mut DrawingSession,
    tips: BrushTips,
    layer: String,
    group: Option<DrawingGroup>,
    pending: Pending,
}

impl<'a> Painter<'a> {
    pub fn new(s: &'a mut DrawingSession, tips: BrushTips) -> Painter<'a> {
        Painter { s, tips, layer: String::new(), group: None, pending: Pending::None }
    }

    /// Draws into the layer `name` from now on (made if it is new).
    pub fn layer(&mut self, name: &str) -> Result<(), String> {
        self.flush()?;
        if self.s.get_layer_mut(name).is_none() {
            self.s.add_layer(name, Color::from_rgba(0, 0, 0, 255));
        }
        self.layer = name.to_string();
        Ok(())
    }

    /// From now on, marks go into a new group.
    pub fn begin_group(&mut self) -> Result<(), String> {
        self.flush()?;
        self.group = Some(DrawingGroup::new(None));
        Ok(())
    }

    /// Adds the group to the layer, shown only between `window`'s two times when given.
    pub fn end_group(&mut self, window: Option<(f64, f64)>) -> Result<ElementId, String> {
        self.flush()?;
        let group = self.group.take().ok_or("end_group without begin_group")?;
        let mut shape = DrawingShape::from(group);
        if let Some((a, b)) = window {
            shape = shape.with_time_window(Some(a), Some(b));
        }
        self.add_now(shape)
    }

    fn add_now(&mut self, shape: impl Into<DrawingShape>) -> Result<ElementId, String> {
        match &mut self.group {
            Some(g) => Ok(g.add(shape)),
            None => Ok(self.s.get_layer_mut(&self.layer).ok_or("no such layer")?.add_element(shape)),
        }
    }

    /// Puts what is waiting into one element.
    pub fn flush(&mut self) -> Result<(), String> {
        match std::mem::replace(&mut self.pending, Pending::None) {
            Pending::None => {}
            Pending::Strokes(records) => {
                if !records.is_empty() {
                    let shape = BrushStrokesShape::new(BrushStrokeSet::new(records)?, BrushStrokesOptions { head_softness: 0.25, ..BrushStrokesOptions::default() })?.with_tips(self.tips.clone());
                    self.add_now(shape)?;
                }
            }
            Pending::Ink { builder, color } => {
                self.add_now(PathShape::with_fill_color(builder.build(), color))?;
            }
        }
        Ok(())
    }

    /// The pending filled path for this colour (a new batch when the colour changes).
    fn ink(&mut self, color: Color) -> Result<&mut PathGeometryBuilder, String> {
        let same = matches!(&self.pending, Pending::Ink { color: c, .. } if *c == color);
        if !same {
            self.flush()?;
            self.pending = Pending::Ink { builder: PathGeometryBuilder::new(), color };
        }
        match &mut self.pending {
            Pending::Ink { builder, .. } => Ok(builder),
            _ => Err("no ink".to_string()),
        }
    }

    /// A solid mass of ink.
    pub fn solid(&mut self, outline: &[PointF], color: Color) -> Result<(), String> {
        self.ink(color)?.add_polygon(outline, true);
        Ok(())
    }
}
```

**Watch for.**
- Round colours you compute (a tone times an alpha) to a few steps before they key a batch:
  `0.93 * tone` rounded to twentieths turns a hundred nearly-equal colours into a handful of
  batches.
- Remember to `flush` at the end of every version, and before adding anything that must stay in
  order relative to the pending marks.
- Overlapping marks in one batch fill as one path (non-zero): same-coloured solids merge, which is
  what ink does too; translucent marks that should darken where they overlap need separate
  elements.

### Burn a timeline strip, a playhead and a timecode into the film

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/timeline.rs` (a playhead drawn by a demo scene each frame)

**When you want this.** A reel shown as a work in progress - an animatic, a review copy, a
storyboard - where the frame itself should carry the editing board: the shot's number and
length, a strip of every shot with its dissolves, a playhead and the timecode.

**The shape.** One "Reel" layer on top. Still parts (a frame with the shot window cut out, the
strip's outlines, the tick marks) are built once, merged into as few paths as possible with a
`PathGeometryBuilder`. Per-shot labels and the lit block of the playing shot are ordinary
elements with time windows. The playhead is one shape whose position is bound to the time; the
timecode is an `AnimatedShape` that sets a `TextShape` for each moment.

**Code.**

```rust
// Pattern
use codebrix_webgpu_animation::paths::{PathFillRule, PathGeometryBuilder, PathStrokeStyle, PathStrokeStyleOptions};
use codebrix_webgpu_animation::shapes::{AnimatedShape, DrawingShape, PathShape, TextShape, TextShapeOptions};
use codebrix_webgpu_animation::text::TextAlign;
use codebrix_webgpu_animation::{DrawingSession, RectangleF};

/// The timecode of a film time at 24 frames a second.
pub fn timecode(t: f64) -> String {
    let frames = (t.max(0.0) * 24.0).floor() as i64;
    let (minutes, seconds, frame) = (frames / (24 * 60), (frames / 24) % 60, frames % 24);
    format!("00:{minutes:02}:{seconds:02}:{frame:02}")
}

fn board(s: &mut DrawingSession, film_set: &FilmSet) -> Result<(), String> {
    let (wx, wy, ww, wh) = st::WINDOW;
    s.add_layer("Reel", colour(palette::LIGHT, 1.0));
    // The ground round the shot window: the frame with the window cut out (even-odd).
    let mut builder = PathGeometryBuilder::new();
    builder.add_rectangle(RectangleF::new(-4.0, -4.0, FRAME.0 as f32 + 8.0, FRAME.1 as f32 + 8.0));
    builder.add_rectangle(RectangleF::new(wx as f32, wy as f32, ww as f32, wh as f32));
    let ground = builder.build().with_fill_rule(PathFillRule::EvenOdd);
    add(s, PathShape::with_fill_color(ground, colour(palette::DARK, 1.0)))?;
    // The strip: one outline per shot, merged into one path; a cross over every dissolve.
    let x_at = move |t: f64| wx + ww * t / st::DURATION;
    let (top, bottom) = (600.0, 624.0);
    let hairline = PathStrokeStyle::new(1.0, PathStrokeStyleOptions::default())?;
    let mut outlines = PathGeometryBuilder::new();
    let mut crosses = PathGeometryBuilder::new();
    for (i, shot) in st::SHOTS.iter().enumerate() {
        let (a, b) = (x_at(shot.start) + 1.5, x_at(shot.end) - 1.5);
        outlines.add_rectangle(RectangleF::new(a as f32, top as f32, (b - a) as f32, (bottom - top) as f32));
        if shot.dissolve > 0.0 {
            let (c, d) = (x_at(shot.start) - 3.0, x_at(shot.start + shot.dissolve) + 3.0);
            crosses.add_polygon(&[point(c, bottom), point(d, top)], false);
            crosses.add_polygon(&[point(c, top), point(d, bottom)], false);
        }
        // The shot's label above the window, shown while it plays.
        let end = st::SHOTS.get(i + 1).map(|n| n.start).unwrap_or(st::DURATION + 1.0);
        let words = format!("SC {:02}   SHOT {}", shot.scene, shot.number);
        let label = TextShape::new(&words, (wx + ww) as f32, 44.0, 10.0, &film_set.fonts, TextShapeOptions { color: Some(colour(palette::LIGHT, 0.8)), align: TextAlign::Right, family_name: Some(fonts::MONO.to_string()), ..TextShapeOptions::default() })?;
        add(s, DrawingShape::from(label).with_time_window(Some(shot.start), Some(end)))?;
    }
    add(s, PathShape::with_style(outlines.build(), hairline.clone(), Some(colour(palette::LIGHT, 0.3)), None, None))?;
    add(s, PathShape::with_style(crosses.build(), hairline.clone(), Some(colour(palette::LIGHT, 0.55)), None, None))?;
    // The playhead: one line, moved by the time.
    let mut head = PathGeometryBuilder::new();
    head.add_polygon(&[point(0.0, top - 2.0), point(0.0, bottom + 12.0)], false);
    let id = add(s, PathShape::with_style(head.build(), hairline, Some(colour(palette::LIGHT, 0.95)), None, None))?;
    bind_point(s, id, AnimatedProperty::Position, move |t| (x_at(t), 0.0))?;
    // The timecode: a text made for each moment.
    let fonts_for_code = film_set.fonts.clone();
    let code = move |t: f64| -> Option<DrawingShape> {
        TextShape::new(&timecode(t), (wx + ww) as f32, 664.0, 11.0, &fonts_for_code, TextShapeOptions { color: Some(colour(palette::LIGHT, 0.82)), align: TextAlign::Right, family_name: Some(fonts::MONO.to_string()), ..TextShapeOptions::default() }).ok().map(DrawingShape::from)
    };
    add(s, AnimatedShape::new(code, 0.0))?;
    Ok(())
}

fn add(s: &mut DrawingSession, shape: impl Into<DrawingShape>) -> Result<ElementId, String> {
    Ok(s.get_layer_mut("Reel").ok_or("no such layer")?.add_element(shape))
}
```

**Watch for.**
- Build many small marks into one `PathGeometryBuilder` and add one shape: dozens of tick marks
  as separate elements cost dozens of draws.
- A scene's name as a caption can also come from a captions file drawn by the session (see "Burn
  captions from an SRT file into the frame" in the CodeBrix.WebPlatform.WebGpu blueprints,
  BLUEPRINTS-Animation-TextAndCaptions.md); a timecode that changes every frame is an
  `AnimatedShape`.

### Take a film's words from its content and set them on the title card

**When you want this.** A title card, a series line or a credits card whose words are edited with the
site's content (translations, renames, a proofreader's pass) rather than in Rust code, and still
animated as part of the film.

**The shape.** The engine fetches the film's content and hands its words to the builder in the
film set, the title first; the builder takes them by position and falls back to a literal only so a
missing caption never fails the film. The title is laid out once with the session's
`layout_text_runs`, placed by its first line's baseline, and centred on its letters (tracking adds
space after the last letter too); a `TextBlockShape` reveals it by character, bound to the
choreography; a rule opens from its middle by binding its trim start and end.

**Code.**

```rust
// Pattern
use codebrix_webgpu_animation::models::AnimatedProperty;
use codebrix_webgpu_animation::shapes::{PathShape, TextBlockShape};
use codebrix_webgpu_animation::text::{TextRunDescriptor, TextUnit};

fn add_title(&self, s: &mut DrawingSession, film_set: &FilmSet) -> Result<(), String> {
    let title = film_set.captions.first().cloned().unwrap_or_else(|| "UNTITLED".to_string());
    let (size, tracking) = (48.0f32, 0.18f32);
    s.add_layer("Title", colour(palette::LIGHT, 1.0));
    let run = TextRunDescriptor::new(&title, size, Some(fonts::DISPLAY))?.with_color(colour(palette::LIGHT, 0.94)).with_tracking(tracking)?;
    let layout = s.layout_text_runs(&[run], None)?;
    // The tracking follows the last letter too: centre the letters, not the advance.
    let x = c::CENTRE.0 as f32 - (layout.width() - tracking * size) / 2.0;
    let top = c::TITLE_BASELINE as f32 - layout.lines().first().map(|l| l.baseline()).unwrap_or(size * 0.8);
    let mut block = TextBlockShape::new(layout, x, top, None)?;
    block.set_reveal_unit(TextUnit::Character);
    block.set_reveal_softness(2.5)?;
    block.set_reveal_fraction(0.0)?;
    let id = s.get_layer_mut("Title").ok_or("no such layer")?.add_element(block);
    bind_float(s, id, AnimatedProperty::RevealFraction, |t| gentle(c::title(t).0))?;
    // Shown only once its reveal begins (a soft reveal at 0 still shows its first letters).
    bind_float(s, id, AnimatedProperty::Opacity, |t| gentle(span(t, c::TITLE_FROM, c::TITLE_FROM + 0.35)) * c::title(t).1)?;
    // A rule under it, opening from its middle.
    let y = c::TITLE_BASELINE + 24.0;
    let mut rule = PathShape::with_style(polyline(&[(600.0, y), (680.0, y)], false), pen(1.0)?, Some(colour(palette::ACCENT, 0.8)), None, None);
    rule.set_trim_end(0.0)?;
    let id = s.get_layer_mut("Title").ok_or("no such layer")?.add_element(rule);
    bind_float(s, id, AnimatedProperty::TrimStart, |t| 0.5 - 0.5 * c::title(t).0)?;
    bind_float(s, id, AnimatedProperty::TrimEnd, |t| 0.5 + 0.5 * c::title(t).0)?;
    Ok(())
}
```

**Watch for.**
- The film never holds its own copy of the words; the fallback literal is only there so a film
  still plays when its content is incomplete. Keep the order of the captions documented beside
  the builder (title, series line, credits, ...).
- A soft reveal at fraction 0 already shows a sliver of the first letters; bind the opacity to
  arrive with the reveal's start.
- Fonts come from the film set's registry (registered once by the engine); refer to families by the
  constants the engine registers them under, never by file name.

**See also.** "Fade words in with a soft reveal" in the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-Animation-TextAndCaptions.md); "Keep the GPU context and the fonts for the life of
the page".

### Fetch a film's own files from its builder and draw nothing until they arrive

**When you want this.** A film that uses a few supporting documents - a Lottie splash, a
self-animating SVG - that no other film needs. Fetching them up front for every page would load
them for films the visitor never opens; fetching them inside the film keeps them with the film's
own lazily loaded piece.

**The shape.** An `assets.rs` in the film's folder: the film's address segment, the list of its
files, a thread-local struct of parsed documents (each an `Option<Arc<..>>`), and a flag so the
fetch is asked once per page life. The film's `new()` calls `assets::fetch()`, which goes through
the films' one host module; each file is parsed as it arrives (`DrawingLottie::load`,
`DrawingSvg::load`) and its report lines are logged. Elements that draw a document are factories
that return `None` until it is there - a fraction of a second after the film starts.

**Code.**

```rust
// Pattern
//! The film's supporting files, served by the backend under the film's own segment, fetched
//! once per page life when the film is first built, read into the crate's documents and kept.

use std::cell::RefCell;
use std::sync::Arc;

use codebrix_webgpu_animation::lottie::{DrawingLottie, DrawingLottieOptions};
use codebrix_webgpu_animation::svg::{DrawingSvg, DrawingSvgOptions};

use crate::engine::host;

const FILM: &str = "bouncing-ball";
const FILES: [&str; 2] = ["dust-puff.json", "title-swash.svg"];

#[derive(Clone, Default)]
pub struct Assets {
    pub puff: Option<Arc<DrawingLottie>>,
    pub swash: Option<Arc<DrawingSvg>>,
}

thread_local! {
    static ASSETS: RefCell<Assets> = RefCell::new(Assets::default());
    static ASKED: RefCell<bool> = const { RefCell::new(false) };
}

/// The documents that have arrived.
pub fn get() -> Assets {
    ASSETS.with(|a| a.borrow().clone())
}

/// Starts fetching the documents (once per page life).
pub fn fetch() {
    if ASKED.with(|a| a.replace(true)) {
        return;
    }
    host::fetch_files(FILM, &FILES, arrived);
}

fn arrived(file: &str, bytes: Vec<u8>) {
    match file {
        "dust-puff.json" => {
            let lottie = match DrawingLottie::load(&bytes, &DrawingLottieOptions::default()) {
                Ok(l) => {
                    for line in l.report() {
                        host::log(&format!("[film] {FILM}: {file}: {line}"));
                    }
                    Some(Arc::new(l))
                }
                Err(e) => {
                    host::log(&format!("[film] {FILM}: {file} could not be read: {e}"));
                    None
                }
            };
            ASSETS.with(|a| a.borrow_mut().puff = lottie);
        }
        "title-swash.svg" => {
            let svg = DrawingSvg::load(&bytes, &DrawingSvgOptions::default()).ok().map(Arc::new);
            ASSETS.with(|a| a.borrow_mut().swash = svg);
        }
        other => host::log(&format!("[film] {FILM}: {other} is not one of its files")),
    }
}
```

```rust
// Pattern
// In the film: nothing is drawn until the document is there.
let factory = move |t: f64| -> Option<DrawingShape> {
    if !(c::LANDING..c::LANDING + 1.2).contains(&t) {
        return None;
    }
    let lottie = assets::get().puff?;
    let options = LottiePlayOptions { playback: LottiePlayback::Hold, begin_time: c::LANDING, ..LottiePlayOptions::default() };
    DrawingLottieShape::new(lottie, RectangleF::new(600.0, 520.0, 160.0, 60.0), DrawingLottieAspect::Meet, options).ok().map(DrawingShape::from)
};
s.get_layer_mut("Effects").ok_or("no such layer")?.add_element(AnimatedShape::new(factory, 0.0));
```

**Watch for.**
- The film's documents arrive after its versions are built, so they can only be drawn by
  factories (or by elements added later); a still element made in `build` cannot wait for them.
- Code that reads a document format (the SVG reader, the Lottie reader) is linked into every
  piece that uses it. When a second film's piece reaches the same reader, the code splitter moves
  the reader into the shared chunk every first visit downloads; check the size table after adding
  a format to a film.

**See also.** "Route a film's browser calls through one host module so it also compiles natively"
in BLUEPRINTS-Testing-FrontendNativeAndInPage.md (`host::fetch_files`); "Read Lottie files served by the backend once and keep them by name" in
the CodeBrix.WebPlatform.WebGpu blueprints (BLUEPRINTS-ModelAndAssetDelivery.md), where the page
fetches its files before any scene starts.

### Keep a long film inside its frame budget

**When you want this.** A film whose every version must hold the frame rate at a device pixel
ratio of 2 on an ordinary laptop. A long film accumulates elements; most of them are off screen
or covered most of the time.

**The shape.** A handful of habits, each small. Elements that are only visible part of the film
get time windows - including everything under an opaque title card at the start and end. Element
factories return `None` when their subject is off camera. A still shape that needs a binding for
one short moment is split into three copies: still before, still after, and a bound copy whose
window covers only that moment. Big translucent copies of a whole sheet (a drop shadow, a fibre
texture) are replaced by something smaller that looks the same. Effects are kept shallow: the
renderer nests offscreen work only a few levels deep and draws deeper effects without them,
counting them in the render statistics.

**Code.**

```rust
// Pattern
/// The scenery is drawn between these times: the title card is wholly opaque before and after.
const UNDER_CARD: (f64, f64) = (2.5, 21.5);

for child in scenery_children {
    s.get_layer_mut("World").ok_or("no such layer")?.add_element(child.with_time_window(Some(UNDER_CARD.0), Some(UNDER_CARD.1)));
}

/// Whether a world span is in view at a time (with a margin), for factories under a moving camera.
fn in_view(t: f64, x0: f64, x1: f64) -> bool {
    let (camera_x, _, _) = c::camera(t);
    x1 > camera_x - 200.0 && x0 < camera_x + FRAME.0 as f64 + 200.0
}

let factory = move |t: f64| -> Option<DrawingShape> {
    if !in_view(t, 2400.0, 2560.0) {
        return None; // nothing is built, nothing is drawn
    }
    Some(reeds_at(t))
};
```

```rust
// Pattern
// A large glow that is still all film long, except for one blink: three copies, and only the
// short middle one carries a binding.
let glow = DrawingShape::from(CircleShape::with_fill(lx as f32, ly as f32, r as f32, light.into())?);
let (blink_from, blink_to) = c::BLINK;
let layer = s.get_layer_mut("Glow").ok_or("no such layer")?;
layer.add_element(glow.clone().with_time_window(None, Some(blink_from)));
layer.add_element(glow.clone().with_time_window(Some(blink_to), None));
let id = layer.add_element(glow.with_time_window(Some(blink_from), Some(blink_to)));
bind_float(s, id, AnimatedProperty::Opacity, c::glow)?;
```

```rust
// Pattern
/// A stroke width that looks the same at any scale, in eighths so the renderer keeps the
/// outline it cached while the scale changes only a little.
fn steady_width(width: f64, scale: f64) -> f64 {
    ((width / scale.max(0.05)) * 8.0).round() / 8.0
}
```

**Watch for.**
- Write the measured cost next to a choice that was made for speed (what the slower way cost a
  frame, and at which device pixel ratio), so nobody undoes it for looks without knowing.
- A sheet's soft shadow need not be the whole sheet drawn twice: its cut edge stroked thickly and
  offset a little shows the same sliver at a fraction of the fill.
- Prefer a gradient fill to an effect (a radial gradient instead of a glow, a gradient band
  instead of a mask): gradients cost no offscreen level.
- Keep effects to one offscreen level inside a plain layer (a layer effect, OR an element effect,
  not both nested), because a wipe or a faded group around the film adds one more. Check every
  version and every wipe with the renderer's statistics (`RenderStats` and its `unsupported`
  count) and ship nothing that drops an effect.
- Full-frame textures cost a full-frame pass each: leave them out of a version where they are
  nearly invisible.
