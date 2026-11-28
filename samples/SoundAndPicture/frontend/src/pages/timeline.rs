//! One timeline: the page's clock is the CONTROLLER of the audio engine's timeline. The transport (in the layout)
//! pauses, resumes, seeks and changes the speed of that clock; it forwards each to the timeline, so the music (whose
//! track time is the timeline's time) and the picture move together, and a speed change changes the pitch. The
//! picture draws ONLY from its frame: a dial turning once every four seconds of the clock, a lamp on every half
//! second (the music's beat at 120 a minute), and the timeline's place in the two-minute track.

use codebrix_webgpu::glam::Vec2;
use codebrix_webgpu::timeline::TimelineState;
use codebrix_webgpu::{wgpu, CanvasFrame, CanvasLayers, RendererHandle, WebGpuCanvas};
use codebrix_webgpu_graphics::{RectangleF, SpriteBatch};
use dioxus::prelude::*;

use crate::paint::{hue, panel, rgb, ring, LayerReport, Scene, ShapeLayer};
use crate::site::{clock_text, use_site};
use crate::ui::{PageHead, Panel, Pictures, CANVAS, READOUT};

/// The music's length, in seconds (its track time is the timeline's time).
const TRACK_SECONDS: f64 = 120.0;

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

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let centre = Vec2::new(size.x * 0.28, size.y * 0.5);
        let radius = size.y * 0.36;
        ring(batch, centre, radius, rgb(0.3, 0.35, 0.5), 3.0);
        // Sixteen marks: a quarter second each of the four-second turn.
        for k in 0..16 {
            let a = k as f32 / 16.0 * std::f32::consts::TAU;
            let dir = Vec2::new(a.sin(), -a.cos());
            let inner = if k % 4 == 0 { 0.8 } else { 0.9 };
            batch.draw_line(centre + dir * radius * inner, centre + dir * radius, rgb(0.5, 0.55, 0.7), 2.0);
        }
        let turn = (self.time / 4.0).fract() as f32;
        let a = turn * std::f32::consts::TAU;
        let hand = Vec2::new(a.sin(), -a.cos()) * radius * 0.85;
        batch.draw_line(centre, centre + hand, rgb(1.0, 0.75, 0.25), 5.0);
        batch.fill_circle(centre, 7.0, rgb(1.0, 0.75, 0.25), 0);

        // The beat lamp: lit for the first tenth of a second after every half second of the clock.
        let since_beat = (self.time * 2.0).fract() / 2.0;
        let lamp = Vec2::new(size.x * 0.62, size.y * 0.3);
        let lit = since_beat < 0.1;
        let beat_index = (self.time * 2.0).floor() as i64;
        batch.fill_circle(lamp, 28.0, if lit { hue((beat_index % 8) as f32 / 8.0, 1.0) } else { rgb(0.08, 0.09, 0.14) }, 0);
        ring(batch, lamp, 28.0, rgb(0.4, 0.45, 0.6), 2.0);

        // The place in the track: a bar of the two minutes with the play head at the timeline's time (or, without a
        // timeline, the clock's).
        let left = size.x * 0.5;
        let width = size.x * 0.44;
        let top = size.y * 0.62;
        batch.fill_rectangle(RectangleF::new(left, top, width, 14.0), rgb(0.08, 0.09, 0.14));
        for section in [10.0, 40.0, 70.0, 100.0] {
            let x = left + width * (section / TRACK_SECONDS) as f32;
            batch.draw_line(Vec2::new(x, top - 6.0), Vec2::new(x, top + 20.0), rgb(0.35, 0.4, 0.55), 2.0);
        }
        let place = self.timeline.unwrap_or(self.time).clamp(0.0, TRACK_SECONDS) / TRACK_SECONDS;
        let state_colour = match self.state {
            Some(TimelineState::Running) => rgb(0.3, 0.9, 0.45),
            Some(TimelineState::Stopped) => rgb(0.95, 0.4, 0.3),
            Some(TimelineState::NotStarted) => rgb(0.95, 0.8, 0.3),
            None => rgb(0.5, 0.5, 0.6),
        };
        batch.fill_rectangle(RectangleF::new(left, top, width * place as f32, 14.0), state_colour);
    }
}

/// The page.
#[component]
pub fn Timeline() -> Element {
    rsx! {
        PageHead { title: "One timeline",
            p {
                "The audio engine registered itself with the platform's shared timeline when the application started; the canvas clock "
                "below finds it there and is the timeline's CONTROLLER (the application's one choice). The transport above pauses, "
                "resumes, seeks and changes the speed of that clock, which forwards each to the timeline: the music (its track time is the "
                "timeline's time; a high ding starts each section at 0:10, 0:40, 1:10 and 1:40) and the picture move together, and a "
                "speed change changes the pitch."
            }
            p { "The dial turns once every four seconds of the clock; the lamp lights on every half second (the music's beat); the bar is the timeline's place in the two-minute track (green running, red stopped, yellow not started)." }
        }
        Pictures { DialCanvas {} }
        TimelineReadout {}
    }
}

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

/// The read-out of the shared timeline at the clock's last frame, and of the engine.
#[component]
pub fn TimelineReadout() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    let clock = site.clock.clone();
    let line = match clock.timeline() {
        Some(t) => format!("timeline {:.3} s, state {:?}, following {}, controlling {}", t.time, t.state, t.following, t.controlling),
        None => "no frame timeline (no clock provider registered)".to_string(),
    };
    let engine = site.engine.as_ref().map(|e| format!("engine now {} ({:.3} s), {:?}, rate {:.2}, seek count {}, output delay {:.1} ms", clock_text(e.now()), e.now(), e.status(), e.rate(), e.seek_count(), e.output_delay() * 1000.0));
    let music = site.music.read().as_ref().map(|m| format!("music: {:?}, track position {}", m.state(), m.position().map(clock_text).unwrap_or_else(|| "-".to_string())));
    rsx! {
        Panel { title: "The frame's timeline",
            p { id: "frame-timeline", class: READOUT, "{line}" }
            p { id: "clock-line", class: READOUT, "clock {clock.elapsed():.3} s, frame {clock.frames()}, speed {clock.speed():.2}, paused {clock.is_paused()}, follows {clock.follows_timeline()}, controls {clock.controls_timeline()}" }
            if let Some(engine) = engine {
                p { id: "engine-line", class: READOUT, "{engine}" }
            }
            if let Some(music) = music {
                p { id: "music-line", class: READOUT, "{music}" }
            }
            for event in (site.events)().iter().rev() {
                p { class: READOUT, "event {event}" }
            }
        }
    }
}
