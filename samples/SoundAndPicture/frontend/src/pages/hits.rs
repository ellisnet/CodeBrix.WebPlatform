//! Sounds at named points: a ball that hits the floor once a second, and shapes that appear on a beat grid every two
//! seconds. Every event is a NAMED POINT of the page's own canvas clock, with a sound cued at it
//! (`play_sound_at_point`): the clock asks the sound provider - the audio engine, found in the platform's shared
//! timeline - to start the sound at the point's exact timeline time, a little ahead, so that it is heard exactly as
//! the picture shows the event. TWO canvases share the page's clock (the ball from the side, the grid): each event's
//! sound is still started once.
//!
//! The page's clock FOLLOWS the timeline (it starts at 0 when the page opens and moves with the timeline): the
//! transport pauses it, changes its speed and seeks it (a seek back starts the sounds again when the clock runs over
//! the points again; a seek forward starts none of the points it jumps over).

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_webgpu::glam::Vec2;
use codebrix_webgpu::{wgpu, CanvasClock, CanvasFrame, CanvasLayers, RendererHandle, WebGpuCanvas};
use codebrix_webgpu_graphics::{Color4, RectangleF, SpriteBatch};
use dioxus::prelude::*;

use crate::paint::{hue, panel, rgb, ring, LayerReport, Scene, ShapeLayer};
use crate::site::use_site;
use crate::sounds::{CHIME, HIT};
use crate::ui::{PageHead, Panel, Pictures, CANVAS, READOUT};

/// How many bounces (one a second, from 1 s) and grid shapes (one every two seconds, from 0.5 s) are defined.
const BOUNCES: u32 = 900;
const SHAPES: u32 = 450;
/// The grid's cells.
const CELLS: u32 = 16;

/// The name of the n-th bounce (at n seconds of the page's clock).
pub fn bounce_point(n: u32) -> String {
    format!("bounce {n}")
}

/// The name of the k-th grid shape (at 2k + 0.5 seconds).
pub fn shape_point(k: u32) -> String {
    format!("shape {k}")
}

/// A clock with the page's points and cues: the bounces start the hit, the shapes the chime.
pub fn hits_clock() -> CanvasClock {
    let clock = CanvasClock::new();
    add_hit_points(&clock);
    clock
}

/// Defines the page's points on `clock`, each with its sound cue.
pub fn add_hit_points(clock: &CanvasClock) {
    for n in 1..=BOUNCES {
        let point = bounce_point(n);
        clock.define_point(&point, n as f64);
        clock.play_sound_at_point(&point, HIT);
    }
    for k in 0..SHAPES {
        let point = shape_point(k);
        clock.define_point(&point, 2.0 * k as f64 + 0.5);
        clock.play_sound_at_point(&point, CHIME);
    }
}

/// What a canvas saw: the events whose point its frames crossed, with the frame number they were crossed in.
#[derive(Clone, Default)]
pub struct Crossings(pub Rc<RefCell<Vec<(String, u64)>>>);

impl Crossings {
    fn note(&self, name: String, frame: u64) {
        let mut list = self.0.borrow_mut();
        list.push((name, frame));
        let excess = list.len().saturating_sub(200);
        list.drain(..excess);
    }
}

/// The ball, from the side.
struct BallScene {
    time: f64,
    crossings: Crossings,
}

impl Scene for BallScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        let n = self.time.floor().max(1.0) as u32;
        let name = bounce_point(n);
        if frame.point_crossed(&name) {
            self.crossings.note(name, frame.info.number);
        }
    }

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let floor = size.y * 0.85;
        batch.fill_rectangle(RectangleF::new(0.0, floor, size.x, size.y - floor), rgb(0.08, 0.1, 0.16));
        batch.draw_line(Vec2::new(0.0, floor), Vec2::new(size.x, floor), rgb(0.5, 0.55, 0.7), 3.0);
        let radius = size.y * 0.07;
        // A parabola: on the floor at every whole second, at the top half-way between.
        let phase = self.time.rem_euclid(1.0);
        let up = 1.0 - (2.0 * phase - 1.0).powi(2);
        let height = (size.y * 0.65) * up as f32;
        let x = size.x * (0.15 + 0.7 * (self.time / 8.0).rem_euclid(1.0) as f32);
        let centre = Vec2::new(x, floor - radius - height);
        // A flash that spreads from the point of contact for a fifth of a second after each bounce.
        if self.time >= 1.0 && phase < 0.2 {
            let k = (phase / 0.2) as f32;
            ring(batch, Vec2::new(x, floor), radius * (1.0 + 3.0 * k), Color4::new(1.0, 0.8, 0.3, 1.0 - k), 3.0);
        }
        batch.fill_circle(centre, radius, rgb(1.0, 0.45, 0.25), 0);
        ring(batch, centre, radius, rgb(1.0, 0.8, 0.6), 2.0);
    }
}

/// The beat grid: shape k appears in cell k mod 16 at its point and fades over the next eight seconds.
struct GridScene {
    time: f64,
    crossings: Crossings,
}

impl Scene for GridScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        if self.time >= 0.5 {
            let k = ((self.time - 0.5) / 2.0).floor() as u32;
            let name = shape_point(k);
            if frame.point_crossed(&name) {
                self.crossings.note(name, frame.info.number);
            }
        }
    }

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let side = (size.y * 0.8 / 4.0).min(size.x * 0.8 / 4.0);
        let origin = Vec2::new((size.x - side * 4.0) / 2.0, (size.y - side * 4.0) / 2.0);
        for cell in 0..CELLS {
            let at = origin + Vec2::new((cell % 4) as f32 * side, (cell / 4) as f32 * side);
            batch.draw_rectangle(RectangleF::new(at.x + 4.0, at.y + 4.0, side - 8.0, side - 8.0), rgb(0.15, 0.18, 0.28), 1.0);
        }
        if self.time < 0.5 {
            return;
        }
        let newest = ((self.time - 0.5) / 2.0).floor() as i64;
        for k in (newest - 3).max(0)..=newest {
            let age = (self.time - (2.0 * k as f64 + 0.5)) as f32;
            if !(0.0..8.0).contains(&age) {
                continue;
            }
            let cell = (k as u32) % CELLS;
            let centre = origin + Vec2::new((cell % 4) as f32 * side + side / 2.0, (cell / 4) as f32 * side + side / 2.0);
            let fade = 1.0 - age / 8.0;
            let pop = 1.0 + 0.25 * (-age * 8.0).exp();
            let colour = hue(k as f32 * 0.13, fade);
            let r = side * 0.32 * pop;
            match k % 3 {
                0 => batch.fill_circle(centre, r, colour, 0),
                1 => batch.fill_rectangle(RectangleF::new(centre.x - r, centre.y - r, 2.0 * r, 2.0 * r), colour),
                _ => batch.fill_triangle(centre + Vec2::new(0.0, -r), centre + Vec2::new(r, r * 0.8), centre + Vec2::new(-r, r * 0.8), colour),
            }
        }
    }
}

/// The page.
#[component]
pub fn Hits() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    let clock = use_hook(hits_clock);
    let ball = use_hook(Crossings::default);
    let grid = use_hook(Crossings::default);
    let last_ball = ball.0.borrow().last().cloned();
    let last_grid = grid.0.borrow().last().cloned();
    let timeline = clock.timeline().map(|t| format!("timeline {:.3} s, following {}, controlling {}", t.time, t.following, t.controlling)).unwrap_or_else(|| "no timeline".to_string());
    rsx! {
        PageHead { title: "Sounds at named points",
            p {
                "Every event is a named point of this page's canvas clock with a sound cued at it: the ball hits the floor at every whole "
                "second (a thud), a shape appears on the grid every two seconds, half a second after a bounce (a chime). The clock asks the "
                "audio engine to start each sound at the point's exact timeline time, a little ahead, so that it is heard as the picture "
                "shows it. The two canvases share the clock; each sound is still started once."
            }
            p { "The clock follows the timeline from 0 when the page opens. Pause, seek and speed with the transport: a seek back plays the hits again as the ball runs over them again; a seek forward plays none of the points it jumps over." }
        }
        Pictures {
            div { class: "mt-4 grid gap-4 md:grid-cols-2",
                HitsCanvas { clock: clock.clone(), crossings: ball.clone(), grid: false }
                HitsCanvas { clock: clock.clone(), crossings: grid.clone(), grid: true }
            }
        }
        Panel { title: "The page's clock",
            p { id: "hits-clock", class: READOUT, "clock {clock.elapsed():.3} s, frame {clock.frames()}; {timeline}" }
            p { id: "hits-ball", class: READOUT, "last bounce crossed: {last_ball:?}" }
            p { id: "hits-grid", class: READOUT, "last shape crossed: {last_grid:?}" }
        }
    }
}

#[component]
fn HitsCanvas(clock: CanvasClock, crossings: Crossings, grid: bool) -> Element {
    let gpu = codebrix_webgpu::use_gpu();
    let layers = use_hook(|| {
        let report = LayerReport::default();
        let handle = if grid {
            RendererHandle::new(ShapeLayer::new(&gpu, GridScene { time: 0.0, crossings: crossings.clone() }, report))
        } else {
            RendererHandle::new(ShapeLayer::new(&gpu, BallScene { time: 0.0, crossings: crossings.clone() }, report))
        };
        CanvasLayers::single(handle)
    });
    rsx! {
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clock: clock.clone(),
            clear_color: wgpu::Color { r: 0.004, g: 0.005, b: 0.01, a: 1.0 },
            id: if grid { "hits-grid-canvas" } else { "hits-ball-canvas" },
            label: if grid { "Shapes appearing on a beat grid, each with a chime." } else { "A ball hitting the floor once a second, each hit with a thud." },
            class: CANVAS,
        }
    }
}

impl PartialEq for Crossings {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}
