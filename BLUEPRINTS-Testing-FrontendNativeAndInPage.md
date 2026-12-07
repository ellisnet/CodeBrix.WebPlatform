# CodeBrix.WebPlatform Blueprints: Testing: frontend code natively and in the page

These recipes test a frontend's Rust code where the subtle bugs live - camera
maths, clocks, picking, shared geometry, animated films - and make its
pictures repeatable. The first group keeps that code testable with plain
`cargo test` on the development machine: modules that touch no browser API,
tests that compare a shared crate's geometry with a file another tool writes,
run offline against the vendored crates, and films that reach the browser only
through one small host module, so a native crate can compile the very same
source files with a stand-in host and record a still. The second group works
inside the page: an address that opens a scene at a fixed moment, camera and
paused clock for screenshots and comparison, and an address that sweeps every
version and every transition of an animation through the renderer and reports
the worst of its counters.

Reach for this file when frontend logic deserves unit tests but the code
around it is browser code, when you need the same frame every time for a
still or a visual check, or when a rendering limit only shows at some moments
of an animation.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Test the engine's maths natively by keeping browser code out of it](#test-the-engines-maths-natively-by-keeping-browser-code-out-of-it)
- [Test shared geometry natively against a file another tool writes](#test-shared-geometry-natively-against-a-file-another-tool-writes)
- [Route a film's browser calls through one host module so it also compiles natively](#route-a-films-browser-calls-through-one-host-module-so-it-also-compiles-natively)
- [Open a scene at a fixed moment and camera from the address for repeatable pictures](#open-a-scene-at-a-fixed-moment-and-camera-from-the-address-for-repeatable-pictures)
- [Sweep every version and every wipe through the renderer and report the worst counters](#sweep-every-version-and-every-wipe-through-the-renderer-and-report-the-worst-counters)

## Related blueprints

- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - running the frontend's own tests natively and in-page self-tests in the WorkSite sample
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - tests that hold content, palettes, models and download budgets to the frontends' source
- [BLUEPRINTS-DeveloperTools.md](BLUEPRINTS-DeveloperTools.md) - tools beside an application, such as native rendering to files
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - query strings and addresses that the repeatable-picture switches are read from
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - testing topics no sample shows yet

---

## Frontend code tested natively

### Test the engine's maths natively by keeping browser code out of it

**Also seen in.** `CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/frontend/crates/brixinvaders-rules` (a rules crate tested natively)

**When you want this.** Camera maths, clocks, path sampling, crossing rules and flights are where
the subtle bugs live, and they are easy to test as plain functions - if they do not touch the
browser. Write them in modules that use only glam and the WebGpu crates' plain types
(`CanvasInput`, `Camera`), put `#[cfg(test)] mod tests` beside them, and run `cargo test` for the
host.

**Code.**

```rust
// Pattern
#[cfg(test)]
mod tests {
    use super::*;
    use codebrix_webgpu::{ModifierKeys, PointerButtons, PointerKind};

    fn down(id: i32, x: f64, y: f64) -> CanvasInput {
        CanvasInput::PointerDown { x, y, pointer_id: id, button: PointerButton::Primary, buttons: PointerButtons::PRIMARY, kind: PointerKind::Mouse, modifiers: ModifierKeys::NONE, tap_count: 1 }
    }

    #[test]
    fn a_turn_back_from_the_limit_answers_at_once() {
        let held = soft_turn(0.0, 250.0, 80.0);
        let back = soft_turn(held, -10.0, 80.0);
        assert!((held - back - 10.0).abs() < 1e-3, "no dead zone: {held} -> {back}");
    }

    #[test]
    fn the_pointer_picks_the_box_it_points_at() {
        let mut camera = Camera::new();
        camera.position = Vec3::new(0.0, 140.0, 120.0);
        camera.target = Vec3::new(0.0, 10.0, -90.0);
        camera.field_of_view = 45f32.to_radians();
        let marks = vec![example_landmark()];
        assert_eq!(pick(&camera, 640.0, 400.0, (1280.0, 800.0), &marks), Some(0));
        assert_eq!(pick(&camera, 16.0, 16.0, (1280.0, 800.0), &marks), None);
    }
}
```

**Watch for.** A module that needs `web_sys` (the page clock, `matchMedia`) takes the value as a
parameter instead (`now: fn() -> f64`, `reduced_motion: bool`), so its logic stays testable.

**See also.** "Run the frontend's own tests natively with cargo" in
BLUEPRINTS-Testing-BuildProgramAndFrontend.md; "Test the rules crate natively
from a test module inside the crate" in the CodeBrix.WebPlatform.GameEngine
blueprints.

### Test shared geometry natively against a file another tool writes

**Also seen in.** `CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/frontend/crates/brixinvaders-rules` (native tests of a path crate)

**When you want this.** The same shape is defined twice - in the shared crate
for the pages and the GPU code, and in another tool that writes models or
files - and the two must agree point for point.

**The shape.** The other tool writes its definition as JSON beside the
application. The shared crate's unit tests read it through
`env!("CARGO_MANIFEST_DIR")` and a relative path, compare constants and every
point within the file's rounding, and skip quietly (with a line on stderr) when
the file is not there, so the crate's tests still run in a checkout without
the tool's output. `serde_json` is a dev-dependency only (it is in the vendored
set). The tests run natively on the build machine, but from a FRONTEND's folder
with `--manifest-path` pointing at the shared crate: that frontend's
`.cargo/config.toml` then points cargo at the vendored crates, offline, and a
`--target-dir` inside the frontend's `target/` keeps the output with the rest
of the build output. The `Cargo.lock` that run writes in the shared folder is
committed, like every frontend's.

**Code.**

```rust
// Pattern
#[cfg(test)]
mod tests {
    use super::*;

    /// The generator's definition (models/emblem/emblem.json at the application's root), when
    /// it exists. The crate's folder is frontends/shared/, two levels below it.
    fn generated() -> Option<serde_json::Value> {
        let path = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("../../models/emblem/emblem.json");
        let text = std::fs::read_to_string(path).ok()?;
        Some(serde_json::from_str(&text).expect("emblem.json is valid JSON"))
    }

    #[test]
    fn outline_agrees_with_the_generated_file() {
        let Some(json) = generated() else {
            eprintln!("models/emblem/emblem.json is not there: nothing to compare");
            return;
        };
        assert_eq!(json["strokes"].as_u64(), Some(STROKE_COUNT as u64));
        let samples = json["samples_per_side"].as_u64().unwrap() as usize;
        for stroke in json["outlines"].as_array().unwrap() {
            let index = stroke["index"].as_u64().unwrap() as usize;
            let expected = stroke_outline(index, 1.0, samples);
            let points = stroke["points"].as_array().unwrap();
            assert_eq!(points.len(), expected.len(), "stroke {index}: point count");
            for (k, (point, (x, y))) in points.iter().zip(expected.iter()).enumerate() {
                let (px, py) = (point[0].as_f64().unwrap(), point[1].as_f64().unwrap());
                // The file rounds to six decimals.
                assert!((px - x).abs() < 1e-6 && (py - y).abs() < 1e-6, "stroke {index} point {k}");
            }
        }
    }

    #[test]
    fn svg_path_is_closed_and_starts_at_the_centre() {
        let d = stroke_path(0, 60.0, 60.0, 48.0);
        assert!(d.starts_with("M60 60L"));
        assert!(d.ends_with('Z'));
    }
}
```

```sh
# Pattern
cd frontends/site && cargo test --offline --manifest-path ../shared/Cargo.toml --target-dir target/shared-tests
```

**Watch for.**
- Plain `cargo test` inside `frontends/shared/` has no vendored
  configuration (the build writes it into each frontend, never into the
  shared folder), so it reaches for the network; run it from a frontend
  folder after the build program's materialize step.
- The build program's generate (materialize) step must have run at least once,
  or the frontend has no vendored crates to point at.

### Route a film's browser calls through one host module so it also compiles natively

**When you want this.** Films that should also be built outside the browser: rendered to image
files for stills and fallback pictures, or exercised by `cargo test` on the development machine.
Film code that calls web APIs directly cannot be compiled natively; film code that only reaches
the browser through one small module can, with a stand-in for that module.

**The shape.** The frontend has `engine/host.rs`, the films' only way to the browser: a console
line and "fetch these files of this film" (through the generated client's action that returns a
film file's bytes, declared on the backend). A separate native crate (a member of a tool's own
workspace) includes the frontend's film files read-only with `#[path]` attributes, rebuilding the
module tree they expect (`crate::engine::film`, `crate::engine::films::film_set`, `crate::shared`, ...)
around them, and supplies its own `host` with the same two functions: files read from the
backend's folder on disk, synchronously, console lines kept for the caller. A still is the film's
versions built exactly as the player builds them and one look recorded into a `VectorScene`. The
films' own `#[cfg(test)]` modules run in that crate too. The fonts' family names and files live in
a module of plain constants with no browser code (`engine/font_names.rs`), which the native crate
includes as it is and reads the same font files from disk.

**Code.**

```rust
// Pattern
//! (frontend) What a film asks of the page it plays in - the ONLY browser code a film reaches.
//! The native films crate compiles the films with its own host in place of this file.

use crate::generated::api::films;

/// A line on the browser's console.
pub fn log(line: &str) {
    web_sys::console::log_1(&line.into());
}

/// Fetches `files` of `film` one after another, in the background, and gives each to `arrived`.
pub fn fetch_files(film: &'static str, files: &'static [&'static str], arrived: fn(&str, Vec<u8>)) {
    dioxus::prelude::spawn(async move {
        for &file in files {
            match films::film_file_bytes(film, file).await {
                Ok(bytes) => arrived(file, bytes),
                Err(e) => log(&format!("[film] {film}: {file} could not be fetched: {}", e.message())),
            }
        }
    });
}
```

```rust
// Pattern
//! (native films crate at tools/films-native/, src/lib.rs) The studio's films compiled natively
//! from the frontend's own source files (#[path] includes, read-only; nothing is copied). The
//! film code names its neighbours as `crate::engine::...` and `crate::shared`, so this crate
//! rebuilds that module tree around the very same files.

use example_shared as shared;

pub mod engine;
pub mod stills;
```

```rust
// Pattern
//! (src/engine.rs) The frontend's `engine` module as far as the films need it.

#[path = "../../../web-frontend/src/engine/film.rs"]
pub mod film;

pub mod films;

/// Our stand-in for the frontend's host.rs (src/engine/host.rs).
pub mod host;
```

```rust
// Pattern
//! (src/engine/films.rs) The frontend's `engine::films` module: the film set and the films. Its
//! films/mod.rs is not included (its `scene` serves the browser pieces).

#[path = "../../../../web-frontend/src/engine/films/film_set.rs"]
pub mod film_set;

#[path = "../../../../web-frontend/src/engine/films/bouncing_ball/mod.rs"]
pub mod bouncing_ball;
```

```rust
// Pattern
//! (native films crate, src/engine/host.rs) STAND-IN for the frontend's host.rs: a film's files
//! read from the backend's folder on disk, synchronously, so they have arrived before its
//! versions are built; console lines kept for the caller.

use std::cell::RefCell;
use std::path::PathBuf;

thread_local! {
    static FOLDER: RefCell<Option<PathBuf>> = const { RefCell::new(None) };
    static LINES: RefCell<Vec<String>> = const { RefCell::new(Vec::new()) };
}

/// Where this thread's films read their files.
pub fn serve_from(folder: PathBuf) {
    FOLDER.with(|f| *f.borrow_mut() = Some(folder));
}

pub fn log(line: &str) {
    LINES.with(|l| l.borrow_mut().push(line.to_string()));
}

pub fn take_lines() -> Vec<String> {
    LINES.with(|l| std::mem::take(&mut *l.borrow_mut()))
}

pub fn fetch_files(film: &'static str, files: &'static [&'static str], arrived: fn(&str, Vec<u8>)) {
    let Some(folder) = FOLDER.with(|f| f.borrow().clone()) else {
        log(&format!("{film}: no folder was given (host::serve_from)"));
        return;
    };
    for &file in files {
        let path = folder.join(film).join(file);
        match std::fs::read(&path) {
            Ok(bytes) => arrived(file, bytes),
            Err(e) => log(&format!("{}: {e}", path.display())),
        }
    }
}
```

```rust
// Pattern
//! (native films crate, src/stills.rs) A film built as the player builds it, one moment recorded.

use codebrix_webgpu_animation::rendering::VectorScene;

use crate::engine::film::{Film, FilmSet, FilmScene, Version};

pub fn record(film: &dyn Film, film_set: &FilmSet, versions: usize, version: Version, t: f64, width: u32, height: u32) -> Result<(VectorScene, Vec<String>), String> {
    let mut scene = FilmScene::new(film, versions, film_set)?;
    let mut recorded = VectorScene::new();
    let local = scene.local(t);
    scene.draw(version, local, &mut recorded, width, height, None);
    Ok((recorded, scene.take_reports()))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_version_of_the_film_draws_at_its_poster() {
        crate::engine::host::serve_from(test_folders().films);
        let film = crate::engine::films::bouncing_ball::BouncingBall::new().unwrap();
        let film_set = test_film_set();
        for version in Version::ALL {
            let (scene, reports) = record(&film, &film_set, Version::ALL.len(), version, film.poster(), 320, 200).unwrap();
            assert!(scene.draw_count() > 1, "{version:?} draws");
            assert!(reports.is_empty(), "{reports:?}");
        }
    }
}
```

**Watch for.**
- `FilmScene::new` is generic with `F: Film + ?Sized`, so the browser pieces each get their own
  copy and the native crate can still pass a `&dyn Film`.
- The included files must not reach anything browser-only: no `web_sys`, no generated client,
  no dioxus outside `host.rs` and the engine. A rule in the film-writing checklist ("files and
  console lines only through the host") keeps it so; the native build fails loudly when it is
  broken. Grep the included files for `web_sys`, `generated::` and `dioxus` in a native test as
  well, to keep the rule from eroding.
- A file that arrives after the first frame must be something the film can draw without (a
  detail that appears when it is there); a builder never waits on the page. Natively the files
  have arrived before the versions are built, so a still can show what the browser shows a
  moment later.
- `fn` pointers (not closures) for `arrived` keep the host's signature the same in both builds;
  the film keeps what arrives in its own thread-local.
- A thread-local "fetched once" flag in a film is per thread natively: a test that needs a fresh
  fetch runs on a thread of its own.
- How the recorded `VectorScene` becomes an image file (a GPU device, a readback, an encoder) is
  the native tool's business, not the films'.

**See also.** "Keep the GPU context and the fonts for the life of the page"
(the `font_names.rs` constants and the fonts they name) and "Fetch a film's
own files from its builder and draw nothing until they arrive" (a film that
calls `host::fetch_files`) in BLUEPRINTS-AnimationPlayersAndFilms.md;
"Keep a game's rules in a crate with no dependencies beside the game crate"
in the CodeBrix.WebPlatform.GameEngine blueprints
(BLUEPRINTS-GameRulesCratesAndState.md) for the same idea applied to game
rules.

## Repeatable pictures and in-page sweeps

### Open a scene at a fixed moment and camera from the address for repeatable pictures

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/page.rs` (starts at a scene, a time and a paused clock from `?scene=`, `&t=` and `&paused=1`)

**When you want this.** To check a scene by eye, compare builds, or take stills for the
no-WebGPU fallback, you need the same frame every time: a time on the clock, paused, a fixed
camera (no auto-orbit), riding a given car looking a given way, and nothing but the picture.

**Code.**

```rust
// Pattern
let clock = use_hook(|| {
    let clock = CanvasClock::new();
    if let Some(t) = query.number("t") {
        clock.seek(t as f64);
    }
    if query.flag("paused") {
        clock.pause();
    }
    clock
});
let start = SceneStart {
    yaw: query.number("yaw"),
    pitch: query.number("pitch"),
    distance: query.number("distance"),
    still: query.flag("still"),
    look: query.pair("look").unwrap_or((0.0, 0.0)),
};
let ride_along = use_signal(|| if query.get("view") == Some("ride") { Some(first_vehicle) } else { None });
let picture = query.flag("picture");  // hides the title, the bar and the overlay; the window full height
```

```rust
// Pattern
/// `name=<a>,<b>` (or `<a>` alone; `%2C` is a comma) as two finite numbers.
fn parse_pair(text: &str) -> Option<(f32, f32)> {
    let text = text.replace("%2C", ",").replace("%2c", ",");
    let mut parts = text.split(',');
    let a = parts.next()?.trim().parse::<f32>().ok().filter(|v| v.is_finite())?;
    let b = match parts.next() {
        Some(b) => b.trim().parse::<f32>().ok().filter(|v| v.is_finite())?,
        None => 0.0,
    };
    if parts.next().is_some() {
        return None;
    }
    Some((a, b))
}
```

A riding camera started from the address starts inside the car with no glide, and the ride's
clock starts at the canvas time, so `?t=` names the same moment at every speed. A screenshot tool
waits for `data-scene-ready="true"` on the scene window.

**Watch for.** The router replaces an address that differs from its route's own form, taking the
query string away: keep the opened address in `main` before the router starts and read it from
there.

**See also.** "Keep the start-up query string and read switches from it" in the
CodeBrix.WebPlatform.GameEngine blueprints
(BLUEPRINTS-ApplicationAndBuild-PagesAndPanes.md).

### Sweep every version and every wipe through the renderer and report the worst counters

**When you want this.** The Animation crate's renderer nests offscreen work only
so deep; an effect nested deeper is drawn without its effect and counted in
`RenderStats::unsupported`. A wipe puts the incoming version one level deeper,
so a version that is fine alone can lose effects mid-wipe, at some moments
only. Watching the counters while playing misses most moments. You want one
address (`?sweep=1`) that draws every version at many times and every wipe at
several fractions, and reports the worst counters of each kind.

**The shape.** The page builds a list of steps (a name, a look, a time). A
shared `Rc<Cell<Option<(Look, f64)>>>` "forced" slot sits between the layer
wrapper and the `AnimationLayer` closure: each `render`, the wrapper puts the
next step in the slot, the closure draws the forced look instead of the
clock's, and after the inner render the wrapper reads
`AnimationLayerControl::stats()` and keeps the maximum of each counter per step
name. After the last step it writes a report to the console and into a signal
the page shows in a `pre`.

**Code.**

```rust
// Pattern
struct SweepStep {
    name: String,
    look: Look,
    t: f64,
}

#[derive(Clone, Default)]
struct SweepWorst {
    frames: usize,
    unsupported: usize,
    offscreen: usize,
    effects: usize,
    draws: usize,
}

fn sweep_steps(available: usize, duration: f64) -> Vec<SweepStep> {
    let variants: Vec<Variant> = Variant::ALL.into_iter().take(available).collect();
    let mut steps = Vec::new();
    for &v in &variants {
        let mut t = 0.0;
        while t < duration {
            steps.push(SweepStep { name: format!("steady {}", v.id()), look: Look::Steady(v), t });
            t += 0.4;
        }
    }
    for &from in &variants {
        for &to in &variants {
            if from == to {
                continue;
            }
            for fraction in [0.2, 0.5, 0.8] {
                let mut t = 0.0;
                while t < duration {
                    steps.push(SweepStep { name: format!("wipe {}>{}", from.id(), to.id()), look: Look::Wipe { from, to, fraction }, t });
                    t += 2.5;
                }
            }
        }
    }
    steps
}
```

The closure prefers the forced step:

```rust
// Pattern
let forced: Rc<Cell<Option<(Look, f64)>>> = Rc::new(Cell::new(None));
let inner = {
    let (stage, scene, forced) = (stage.clone(), scene.clone(), forced.clone());
    AnimationLayer::new(move |frame, vector| {
        let (look, t) = match forced.get() {
            Some(step) => step,
            None => (stage.borrow_mut().look(frame.info.time), scene.borrow().local(frame.info.time)),
        };
        scene.borrow_mut().draw(look, t, vector, frame.info.width, frame.info.height);
    })
};
let control = inner.control();
```

The wrapper steps, measures and reports:

```rust
// Pattern
fn render(&mut self, frame: &mut CanvasFrame<'_>) {
    let step_name = match self.steps.get(self.index) {
        Some(step) => {
            self.forced.set(Some((step.look, step.t)));
            Some(step.name.clone())
        }
        None => {
            self.forced.set(None);
            None
        }
    };
    self.inner.render(frame);
    let stats = self.control.stats();
    if let Some(name) = step_name {
        let entry = match self.worst.iter().position(|(n, _)| *n == name) {
            Some(i) => &mut self.worst[i].1,
            None => {
                self.worst.push((name, SweepWorst::default()));
                &mut self.worst.last_mut().expect("just pushed").1
            }
        };
        entry.frames += 1;
        entry.unsupported = entry.unsupported.max(stats.unsupported);
        entry.offscreen = entry.offscreen.max(stats.offscreen);
        entry.effects = entry.effects.max(stats.effects);
        entry.draws = entry.draws.max(stats.draws);
        self.index += 1;
        if self.index == self.steps.len() {
            let mut lines = vec![format!("SWEEP frames={}", self.steps.len())];
            for (name, w) in &self.worst {
                lines.push(format!("{name}: frames={} unsupported_max={} offscreen_max={} effects_max={} draws_max={}", w.frames, w.unsupported, w.offscreen, w.effects, w.draws));
            }
            let text = lines.join("\n");
            web_sys::console::log_1(&text.as_str().into());
            self.report.set(text);
        }
    }
}
```

**Watch for.**
- Ship nothing whose sweep shows `unsupported_max` above 0: those frames are
  missing effects.
- One step per frame means the sweep takes as many frames as it has steps;
  keep the time step coarse for wipes.
- The stats are those of the frame just rendered, so read them right after
  `inner.render`.
- A deliberately over-nested test version (behind another query option) proves
  the sweep catches a dropped effect.
- A browser test can open the address, wait for the report element, and assert
  that every maximum is 0.

**See also.** "Show the renderer's statistics and a smoothed frame cost" in
the CodeBrix.WebPlatform.WebGpu blueprints
(BLUEPRINTS-Animation-SessionsLayersAndTime.md); the
CodeBrix.WebPlatform.WebGpu AGENT-README.txt on the renderer's nesting limit
and `RenderStats`.
