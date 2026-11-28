//! Graphics only: the same kind of picture with NO audio engine. Opened directly (a full page load of
//! /graphics-only), the application makes no engine at all: nothing is registered with the platform's shared
//! timeline, the canvas clock runs on frame time exactly as in an application without sound, the frame has no
//! timeline and no analysis, and the cued sounds do nothing - and nothing breaks. Reached from inside the application
//! (an engine already made), the page says so and offers the full page load.

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_webgpu::glam::Vec2;
use codebrix_webgpu::{wgpu, AnalysisRequest, CanvasClock, CanvasFrame, CanvasLayers, RendererHandle, WebGpuCanvas};
use codebrix_webgpu_graphics::{RectangleF, SpriteBatch};
use dioxus::prelude::*;

use crate::pages::hits::{add_hit_points, bounce_point};
use crate::paint::{hue, panel, rgb, LayerReport, Scene, ShapeLayer};
use crate::site::use_site;
use crate::ui::{PageHead, Panel, Pictures, CANVAS, READOUT};
use crate::GRAPHICS_ONLY_PATH;

/// What the layer saw in its last frame.
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Seen {
    /// The frame's time.
    pub time: f64,
    /// The frame had a timeline.
    pub timeline: bool,
    /// The frame had an analysis.
    pub analysis: bool,
    /// Bounce points crossed so far.
    pub crossed: u64,
}

/// The picture: a bouncing ball and a row of lamps, on the clock's frame time.
struct PlainScene {
    seen: Rc<RefCell<Seen>>,
}

impl Scene for PlainScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        let mut seen = self.seen.borrow_mut();
        seen.time = frame.info.time;
        seen.timeline = frame.timeline.is_some();
        seen.analysis = frame.audio_analysis(&AnalysisRequest { spectrum_bands: 8, waveform_samples: 16, ..AnalysisRequest::default() }).is_some();
        let n = frame.info.time.floor().max(1.0) as u32;
        if frame.point_crossed(&bounce_point(n)) {
            seen.crossed += 1;
        }
    }

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let time = self.seen.borrow().time;
        let floor = size.y * 0.85;
        batch.draw_line(Vec2::new(0.0, floor), Vec2::new(size.x, floor), rgb(0.5, 0.55, 0.7), 3.0);
        let phase = time.rem_euclid(1.0);
        let up = (1.0 - (2.0 * phase - 1.0).powi(2)) as f32;
        let radius = size.y * 0.07;
        let x = size.x * (0.15 + 0.7 * (time / 8.0).rem_euclid(1.0) as f32);
        batch.fill_circle(Vec2::new(x, floor - radius - size.y * 0.6 * up), radius, rgb(0.4, 0.8, 1.0), 0);
        for k in 0..8 {
            let lit = ((time * 2.0).floor() as i64).rem_euclid(8) == k;
            let colour = if lit { hue(k as f32 / 8.0, 1.0) } else { rgb(0.08, 0.09, 0.14) };
            batch.fill_rectangle(RectangleF::new(20.0 + k as f32 * 36.0, 20.0, 28.0, 28.0), colour);
        }
    }
}

/// The page.
#[component]
pub fn GraphicsOnly() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    // Without an engine: the application's clock (the transport's), given the hits page's points with their sound cues,
    // which do nothing without a sound provider. With an engine (reached from inside the application): a clock of the
    // page's own, without cues, so that no hit sounds on the other pages later.
    let clock = use_hook(|| {
        if site.engine.is_none() {
            add_hit_points(&site.clock);
            site.clock.clone()
        } else {
            CanvasClock::new()
        }
    });
    let seen = use_hook(|| Rc::new(RefCell::new(Seen::default())));
    let s = *seen.borrow();
    let registered = (codebrix_webplatform::timeline::clock_provider().is_some(), codebrix_webplatform::timeline::audio_provider().is_some());
    rsx! {
        PageHead { title: "Graphics only",
            p {
                "The same kind of picture with no audio engine: opened directly, the application makes none, so nothing is registered with "
                "the platform's shared timeline. The canvas clock runs on frame time as in any application without sound, the frame has no "
                "timeline and no analysis, the sounds cued at the bounces do nothing - and nothing breaks. The transport above pauses, seeks "
                "and speeds the application's clock as before, now on frame time alone."
            }
            if site.engine.is_some() {
                p { class: "text-amber-300",
                    "This application already made its audio engine (it was opened at another page). "
                    a { href: GRAPHICS_ONLY_PATH, class: "underline", "Open this page directly" }
                    " to see it without one."
                }
            }
        }
        Pictures {
            PlainCanvas { clock: clock.clone(), seen: seen.clone() }
            if site.engine.is_none() && crate::selftest::requested() {
                crate::selftest::GraphicsOnlySelfTest { clock: clock.clone(), seen: seen.clone() }
            }
        }
        Panel { title: "What the frame carries",
            p { id: "graphics-only-registered", class: READOUT, "clock provider registered {registered.0}, sound provider registered {registered.1}" }
            p { id: "graphics-only-frame", class: READOUT, "clock {s.time:.3} s; frame timeline {s.timeline}; analysis {s.analysis}; bounce points crossed {s.crossed}" }
        }
    }
}

#[component]
fn PlainCanvas(clock: CanvasClock, seen: Rc<RefCell<Seen>>) -> Element {
    let gpu = codebrix_webgpu::use_gpu();
    let layers = use_hook(|| CanvasLayers::single(RendererHandle::new(ShapeLayer::new(&gpu, PlainScene { seen: seen.clone() }, LayerReport::default()))));
    rsx! {
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clock: clock.clone(),
            clear_color: wgpu::Color { r: 0.004, g: 0.005, b: 0.01, a: 1.0 },
            id: "graphics-only-canvas",
            label: "A bouncing ball and a row of lamps on the canvas clock's frame time, with no audio engine.",
            class: CANVAS,
        }
    }
}
