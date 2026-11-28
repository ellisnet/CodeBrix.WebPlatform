//! The self-test: what the two libraries must do TOGETHER, exercised without a person, measured where it can be
//! measured, one PASS or FAIL line per check in the page and the console, and a summary in the page's title ("DONE n
//! passed, m failed"), so that a browser without a screen can run it and its result be read back.
//!
//! Address switches (read at start-up):
//!   /self-test?selftest          the checks with sound (the application started with its engine)
//!   /self-test?selftest&click    audio is not allowed to start by itself: the page checks what it shows before the
//!                                first click, then asks its driver for a real click ("ACTION click" in the console)
//!   /graphics-only?selftest      the checks without an engine (the application made none)
//!
//! What is measured: four probe layers on the page (two canvases on the application's controlling clock, two on a
//! following clock of the page's own) record every frame they are handed; the application's frame loop notes every
//! animation-frame timestamp; and for the run the sound provider in the platform's registry is a recording one around
//! the engine's, so that every start a clock asks for is seen with its timeline time.

mod checks;
mod probe;

use std::cell::{Cell, RefCell};
use std::future::Future;
use std::rc::Rc;

use codebrix_audio::browser::{AudioEngine, OggStream, PlayOptions, SoundId, SoundOptions};
use codebrix_audio::raw::SampleBlock;
use codebrix_audio::track::TrackState;
use codebrix_webgpu::timeline;
use codebrix_webgpu::{wgpu, CanvasClock, CanvasLayers, RendererHandle, WebGpuCanvas};
use dioxus::prelude::*;

pub use probe::note_frame;
use probe::{Probe, ProbeFrame, ProbeScene, RecordingProvider};

use crate::pages::graphics_only::Seen;
use crate::pages::positional::{Handed, PositionalView, World};
use crate::paint::ShapeLayer;
use crate::site::{use_site, Site, SoundsState};
use crate::ui::{PageHead, Pictures, BUTTON, READOUT};
use crate::web;

/// What a check reports: Ok(details) for PASS, Err(details) for FAIL.
pub type Outcome = Result<String, String>;

/// The name of the sound queued at start-up, before any canvas clock has drawn a frame.
pub const EARLY: &str = "self-test early";

thread_local! {
    static EARLY_SOUND: Cell<Option<(SoundId, f64)>> = const { Cell::new(None) };
}

/// True when the address asks for the self-test.
pub fn requested() -> bool {
    web::query_flag("selftest")
}

/// For the self-test's start check: queues a sound of the application's own samples (a 0.4 s tone) for 1.5 s after
/// start-up - BEFORE the controlling clock's first frame, as an application that plays a sound in its setup does.
pub fn queue_early_sound(engine: &AudioEngine) {
    let rate = engine.sample_rate();
    let tone: Vec<f32> = (0..(rate * 0.4) as usize).map(|i| (i as f32 * 440.0 * std::f32::consts::TAU / rate).sin() * 0.15).collect();
    let Ok(block) = SampleBlock::new(rate as u32, vec![tone]) else {
        return;
    };
    if engine.add_samples(EARLY, block, SoundOptions::default()).is_err() {
        return;
    }
    let at = engine.now() + 1.5;
    if let Ok(id) = engine.play_with(EARLY, at, PlayOptions::default()) {
        EARLY_SOUND.with(|e| e.set(Some((id, at))));
    }
}

/// The sound queued at start-up and its time.
pub fn early_sound() -> Option<(SoundId, f64)> {
    EARLY_SOUND.with(|e| e.get())
}

/// The probes of the self-test page.
#[derive(Clone, Default, PartialEq)]
pub struct Probes {
    /// The two canvases on the application's (controlling) clock.
    pub c1: Probe,
    pub c2: Probe,
    /// The two canvases on the page's following clock.
    pub f1: Probe,
    pub f2: Probe,
    /// The canvas of a fresh clock made the controller during a check.
    pub x: Probe,
}

impl Probes {
    /// Every probe with its name.
    pub fn all(&self) -> Vec<(&'static str, &Probe)> {
        vec![("controller 1", &self.c1), ("controller 2", &self.c2), ("follower 1", &self.f1), ("follower 2", &self.f2), ("fresh controller", &self.x)]
    }
}

/// What the checks share.
pub struct Ctx {
    /// The application's shared state.
    pub site: Site,
    /// The application's engine.
    pub engine: AudioEngine,
    /// The probes.
    pub probes: Probes,
    /// The page's following clock.
    pub follower: CanvasClock,
    /// The slot of the fresh controller's canvas.
    pub fresh: Signal<Option<CanvasClock>>,
    /// The positional view shown.
    pub positional: Signal<bool>,
    /// What the positional view handed to the engine.
    pub handed: Handed,
    /// The recording sound provider (registered for the run).
    pub recorder: Rc<RecordingProvider>,
    /// The first click comes from the driver.
    pub click: bool,
    /// The stream opened before the first click (with `&click`).
    pub placed: RefCell<Option<OggStream>>,
}

struct Report {
    lines: Signal<Vec<String>>,
    passed: usize,
    failed: usize,
}

impl Report {
    fn line(&mut self, text: String) {
        web::console_log(&text);
        self.lines.write().push(text);
    }

    fn check(&mut self, name: &str, outcome: Outcome) {
        match outcome {
            Ok(detail) => {
                self.passed += 1;
                self.line(format!("PASS {name}: {detail}"));
            }
            Err(detail) => {
                self.failed += 1;
                self.line(format!("FAIL {name}: {detail}"));
            }
        }
    }

    fn finish(&mut self, note: &str) {
        let summary = format!("DONE {} passed, {} failed{note}", self.passed, self.failed);
        web::set_title(&summary);
        self.line(summary);
    }
}

/// Ok when `condition`, with `detail`; else Err with it.
pub fn verdict(condition: bool, detail: String) -> Outcome {
    if condition {
        Ok(detail)
    } else {
        Err(detail)
    }
}

/// Waits until `condition` holds (checked every animation frame), at most `seconds`; true when it held.
pub async fn wait_for(seconds: f64, mut condition: impl FnMut() -> bool) -> bool {
    let until = web::now_ms() + seconds * 1000.0;
    while web::now_ms() < until {
        if condition() {
            return true;
        }
        web::next_frame().await;
    }
    condition()
}

async fn run_check<F: Future<Output = Outcome>>(report: &mut Report, name: &str, check: F) {
    web::console_log(&format!("RUNNING {name}"));
    let outcome = check.await;
    report.check(name, outcome);
    web::sleep_ms(200.0).await;
}

async fn run(ctx: Ctx, lines: Signal<Vec<String>>) {
    let mut report = Report { lines, passed: 0, failed: 0 };
    report.line(format!("START self-test ({})", if ctx.click { "the first click from the driver" } else { "audio allowed to start by itself" }));
    // The canvases first (WebGPU answers asynchronously).
    if !wait_for(15.0, || ctx.probes.c1.last.borrow().is_some() && ctx.probes.f1.last.borrow().is_some()).await {
        report.check("canvases drawn", Err("no probe canvas drew a frame within 15 s (is WebGPU available?)".to_string()));
        report.finish(" (no WebGPU)");
        return;
    }
    report.check("canvases drawn", Ok(format!("the four probe canvases draw (WebGPU device: {:?})", ctx.probes.all().iter().map(|(_, p)| *p.report.frames.borrow()).collect::<Vec<_>>())));
    report.check("engine registered as the providers", checks::providers(&ctx));
    run_check(&mut report, "before the first click, and the start", checks::start(&ctx)).await;
    if !ctx.engine.audio_started() {
        report.finish(" (audio never started)");
        return;
    }
    // The sounds and the music for the rest.
    let loaded = wait_for(15.0, || matches!(*ctx.site.sounds.peek(), SoundsState::Ready(_))).await;
    let music = wait_for(15.0, || ctx.site.music.peek().as_ref().is_some_and(|m| m.state() == TrackState::Playing)).await;
    report.check("sounds loaded and the music streaming", checks_ready(loaded, music, &ctx));
    if ctx.click {
        run_check(&mut report, "a stream placed on the timeline before the first click", checks::placed_before_click(&ctx)).await;
    }
    // The recording sound provider, around the engine's, for the rest of the run.
    timeline::register_audio_provider(ctx.recorder.clone());
    run_check(&mut report, "clock equals timeline, frame by frame", checks::following(&ctx)).await;
    run_check(&mut report, "an offset change glides: no clock jump, no seek", checks::offset_glide(&ctx)).await;
    run_check(&mut report, "transport through the controlling clock", checks::transport(&ctx)).await;
    run_check(&mut report, "a paused timeline stands still", checks::paused_stands_still(&ctx)).await;
    run_check(&mut report, "taking control loses no sound", checks::take_control(&ctx)).await;
    run_check(&mut report, "sounds at named points", checks::cues(&ctx)).await;
    run_check(&mut report, "analysis through the frame", checks::analysis(&ctx)).await;
    run_check(&mut report, "positional: the scene's camera and source each frame", checks::positional(&ctx)).await;
    run_check(&mut report, "a stream follows the timeline past its end and back", checks::past_the_end_and_back(&ctx)).await;
    run_check(&mut report, "dropping an engine unregisters it", checks::drop_engine(&ctx)).await;
    timeline::register_audio_provider(ctx.recorder.inner());
    report.check("no errors", checks::no_errors(&ctx));
    report.line(format!("note: the page's WebAssembly memory at the end: {:.1} MB", wasm_memory_mb()));
    report.finish("");
}

/// The self-test page.
#[component]
pub fn SelfTest() -> Element {
    let site = use_site();
    let probes = use_hook(Probes::default);
    let follower = use_hook(CanvasClock::new);
    let fresh = use_signal(|| None::<CanvasClock>);
    let positional = use_signal(|| false);
    let handed: Handed = use_hook(Handed::default);
    let world = use_hook(|| Rc::new(RefCell::new(World::default())));
    let lines = use_signal(Vec::<String>::new);
    let running = use_hook(|| Rc::new(Cell::new(false)));
    let start = {
        let (site, probes, follower, handed, running) = (site.clone(), probes.clone(), follower.clone(), handed.clone(), running.clone());
        move || {
            let Some(engine) = site.engine.clone() else {
                return;
            };
            if running.replace(true) {
                return;
            }
            let Some(audio) = timeline::audio_provider() else {
                return;
            };
            let ctx = Ctx {
                site: site.clone(),
                engine,
                probes: probes.clone(),
                follower: follower.clone(),
                fresh,
                positional,
                handed: handed.clone(),
                recorder: Rc::new(RecordingProvider::new(audio)),
                click: web::query_flag("click"),
                placed: RefCell::new(None),
            };
            spawn(run(ctx, lines));
        }
    };
    let auto = start.clone();
    use_hook(move || {
        if requested() {
            auto();
        }
    });
    if site.engine.is_none() {
        return rsx! {
            PageHead { title: "Self-test",
                p { "This application started without its audio engine (at the graphics-only page). Open /self-test?selftest for the checks with sound, or /graphics-only?selftest for the checks without." }
            }
        };
    }
    rsx! {
        PageHead { title: "Self-test",
            p {
                "Runs every check of the two libraries together without a person and says PASS or FAIL for each, with what was measured. "
                "Open the address with ?selftest to run it at once (with &click the first click is a real one from the driver); the page's title "
                "then ends as \"DONE n passed, m failed\". It plays sound and moves the timeline."
            }
        }
        button { class: BUTTON, onclick: move |_| start(), "Run the self-test" }
        Pictures {
            div { class: "mt-4 grid grid-cols-2 gap-2 md:grid-cols-4",
                ProbeCanvas { clock: site.clock.clone(), probe: probes.c1.clone(), id: "probe-controller-1" }
                ProbeCanvas { clock: site.clock.clone(), probe: probes.c2.clone(), id: "probe-controller-2" }
                ProbeCanvas { clock: follower.clone(), probe: probes.f1.clone(), id: "probe-follower-1" }
                ProbeCanvas { clock: follower.clone(), probe: probes.f2.clone(), id: "probe-follower-2" }
                if let Some(clock) = fresh() {
                    ProbeCanvas { clock, probe: probes.x.clone(), id: "probe-fresh" }
                }
            }
            if positional() {
                PositionalView { world: world.clone(), handed: handed.clone() }
            }
        }
        div { id: "self-test-lines", class: "mt-4 space-y-1",
            for line in lines() {
                p { class: if line.starts_with("FAIL") { "font-mono text-xs text-red-400" } else { READOUT }, "{line}" }
            }
        }
    }
}

/// A probe layer's canvas.
#[component]
fn ProbeCanvas(clock: CanvasClock, probe: Probe, id: String) -> Element {
    let gpu = codebrix_webgpu::use_gpu();
    let engine = use_site().engine;
    let layers = use_hook(|| CanvasLayers::single(RendererHandle::new(ShapeLayer::new(&gpu, ProbeScene::new(probe.clone(), engine.clone()), probe.report.clone()))));
    rsx! {
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clock: clock.clone(),
            clear_color: wgpu::Color { r: 0.004, g: 0.005, b: 0.01, a: 1.0 },
            id: "{id}",
            label: "A probe layer of the self-test.",
            class: "aspect-video w-full rounded ring-1 ring-white/10",
        }
    }
}

/// The checks of the graphics-only page (no engine made): run by the page itself with `?selftest`.
#[component]
pub fn GraphicsOnlySelfTest(clock: CanvasClock, seen: Rc<RefCell<Seen>>) -> Element {
    let probes = use_hook(|| (Probe::default(), Probe::default(), Probe::default()));
    let lines = use_signal(Vec::<String>::new);
    let later = use_signal(|| false);
    let (p1, p2, p3) = probes.clone();
    let check_clock = clock.clone();
    use_hook(move || {
        spawn(run_graphics_only(check_clock, (p1, p2, p3), later, seen.clone(), lines));
    });
    rsx! {
        div { class: "mt-4 grid grid-cols-2 gap-2",
            ProbeCanvas { clock: clock.clone(), probe: probes.0.clone(), id: "probe-plain-1" }
            ProbeCanvas { clock: clock.clone(), probe: probes.1.clone(), id: "probe-plain-2" }
            if later() {
                ProbeCanvas { clock: clock.clone(), probe: probes.2.clone(), id: "probe-plain-later" }
            }
        }
        div { id: "self-test-lines", class: "mt-4 space-y-1",
            for line in lines() {
                p { class: if line.starts_with("FAIL") { "font-mono text-xs text-red-400" } else { READOUT }, "{line}" }
            }
        }
    }
}

async fn run_graphics_only(clock: CanvasClock, probes: (Probe, Probe, Probe), mut later: Signal<bool>, seen: Rc<RefCell<Seen>>, lines: Signal<Vec<String>>) {
    let (p1, p2, p3) = probes;
    let mut report = Report { lines, passed: 0, failed: 0 };
    report.line("START self-test without an engine".to_string());
    if !wait_for(15.0, || p1.last.borrow().is_some() && p2.last.borrow().is_some()).await {
        report.check("canvases drawn", Err("no probe canvas drew a frame within 15 s (is WebGPU available?)".to_string()));
        report.finish(" (no WebGPU)");
        return;
    }
    later.set(true);
    let early = wait_for(3.0, || *p3.report.frames.borrow() > 30).await;
    report.check("a canvas added early draws", verdict(early, format!("a canvas on the clock, made {:.1} s after the page: {} frames drawn", web::now_ms() / 1000.0, p3.report.frames.borrow())));
    later.set(false);
    checks::frames(5).await;
    let early_frames = *p3.report.frames.borrow();
    report.check(
        "nothing registered",
        verdict(
            timeline::clock_provider().is_none() && timeline::audio_provider().is_none(),
            format!("clock provider {}, sound provider {} (the application made no engine)", timeline::clock_provider().is_some(), timeline::audio_provider().is_some()),
        ),
    );
    // Frame time: no timeline, no analysis, steps of exactly the frame timestamps; the bounce points crossed once a
    // second, their cued sounds doing nothing.
    p1.compare.set(true);
    p1.start();
    p2.start();
    let crossed_before = seen.borrow().crossed;
    web::sleep_ms(3000.0).await;
    let crossed_in = seen.borrow().crossed - crossed_before;
    let (f1, f2) = (p1.stop(), p2.stop());
    let without = f1.iter().all(|f| f.timeline.is_none()) && f2.iter().all(|f| f.timeline.is_none());
    let analyses = f1.iter().filter(|f| matches!(f.analyses, Some((Some(_), _)))).count();
    let errors: Vec<f64> = steps_of(&f1).iter().map(|(clock, frame)| clock - frame).collect();
    let (median, p95, max) = checks::spread(&errors);
    let same = f1.iter().filter(|a| f2.iter().any(|b| b.number == a.number && b.time == a.time)).count();
    report.check(
        "the clock on frame time",
        verdict(
            without && analyses == 0 && max < 0.001 && (2..=4).contains(&crossed_in) && same > 100,
            format!("{} frames over 3 s, none with a timeline: {without}; none with an analysis: {}; the clock's step against the frame timestamps' step: median {median:.4} ms, 95% {p95:.4} ms, max {max:.4} ms; bounce points crossed {crossed_in} (their cued sounds do nothing without a sound provider); the two canvases of the clock agree in {same} frames", f1.len(), analyses == 0),
        ),
    );
    // The transport on frame time.
    clock.pause();
    checks::frames(2).await;
    let a = clock.elapsed();
    web::sleep_ms(400.0).await;
    let b = clock.elapsed();
    clock.resume();
    clock.seek(20.0);
    p1.start();
    checks::frames(3).await;
    let first = p1.stop().first().map(|f| f.time);
    clock.set_speed(2.0);
    checks::frames(2).await;
    p1.start();
    web::sleep_ms(1000.0).await;
    let fast = p1.stop();
    clock.set_speed(1.0);
    let rate = match (fast.first(), fast.last()) {
        (Some(x), Some(y)) if y.wall > x.wall => (y.time - x.time) / ((y.wall - x.wall) / 1000.0),
        _ => f64::NAN,
    };
    report.check(
        "pause, seek and speed on frame time",
        verdict(a == b && first == Some(20.0) && (rate - 2.0).abs() < 0.05, format!("paused: {a:.3} -> {b:.3} s in 0.4 s; after a seek to 20 s the next frame showed {first:?}; at speed 2 the clock ran {rate:.3} x")),
    );
    later.set(true);
    let drew = wait_for(5.0, || *p3.report.frames.borrow() > early_frames + 30).await;
    report.check("a canvas added later draws", verdict(drew, format!("a canvas on the clock, made {:.1} s after the page: {} frames drawn in its first seconds", web::now_ms() / 1000.0, *p3.report.frames.borrow() - early_frames)));
    let layer_errors: Vec<String> = [&p1, &p2, &p3].iter().flat_map(|p| p.report.errors.borrow().clone()).collect();
    report.check("no errors", verdict(layer_errors.is_empty(), format!("layer errors {layer_errors:?}")));
    report.finish("");
}

/// The size of the application's WebAssembly memory, in megabytes.
pub fn wasm_memory_mb() -> f64 {
    use wasm_bindgen::JsCast;
    wasm_bindgen::memory().dyn_into::<js_sys::WebAssembly::Memory>().map_or(f64::NAN, |m| m.buffer().unchecked_into::<js_sys::ArrayBuffer>().byte_length() as f64 / 1_048_576.0)
}

/// The clock's steps and the frame timestamps' steps (seconds) of consecutive frames.
fn steps_of(frames: &[ProbeFrame]) -> Vec<(f64, f64)> {
    frames
        .windows(2)
        .filter_map(|pair| {
            let a = probe::stamp_for(pair[0].wall)?;
            let b = probe::stamp_for(pair[1].wall)?;
            (b > a).then(|| (pair[1].time - pair[0].time, (b - a) / 1000.0))
        })
        .collect()
}

/// The sounds loaded and the music streaming.
fn checks_ready(loaded: bool, music: bool, ctx: &Ctx) -> Outcome {
    let names = ctx.engine.sound_names();
    let position = ctx.site.music.peek().as_ref().and_then(|m| m.position());
    verdict(loaded && music, format!("sounds {names:?} (loaded {loaded}); the music streaming from the backend's ranged action: {music}, track at {position:?} with the timeline at {:.3} s", ctx.engine.now()))
}
