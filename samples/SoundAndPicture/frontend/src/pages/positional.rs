//! Positional sound following the camera: a scene seen from above - a camera (the listener) that the visitor moves,
//! and a sound source that circles the middle of the scene. The layer draws the scene and keeps its positions (the
//! camera's, the source's for the frame's time); every frame the APPLICATION - the only place that knows both the
//! scene and the engine - hands the camera to the engine as the listener and the source's position to the playing
//! sound. Neither library knows the other: the layer knows only the graphics crate, the engine only positions.
//!
//! Metres on the ground plane, the audio crate's axes: +X right, -Z ahead (up on the screen at the start), +Y up.

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_audio::browser::{PlayOptions, SoundId};
use codebrix_audio::spatial::Listener;
use codebrix_webgpu::glam::Vec2;
use codebrix_webgpu::{wgpu, CanvasFrame, CanvasInput, CanvasLayers, RendererHandle, WebGpuCanvas};
use codebrix_webgpu_graphics::{Color4, SpriteBatch};
use dioxus::prelude::*;

use crate::paint::{panel, rgb, ring, LayerReport, Scene, ShapeLayer};
use crate::site::{use_site, SoundsState};
use crate::sounds::HUM;
use crate::ui::{PageHead, Panel, Pictures, Row, BUTTON_QUIET, CANVAS, READOUT};
use crate::web;

/// The radius of the source's circle, in metres, and its time for one turn, in seconds of the clock.
const ORBIT_RADIUS: f64 = 4.0;
const ORBIT_SECONDS: f64 = 10.0;
/// The part of the scene the canvas shows: this many metres across its height.
const VIEW_METRES: f32 = 14.0;

/// The scene's state, shared by the layer (which draws it and moves the source) and the page (which hands it to the
/// engine).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct World {
    /// The camera on the ground plane (x, z), metres.
    pub camera: [f64; 2],
    /// The way the camera faces: 0 = -Z (ahead), growing clockwise seen from above (to the right), radians.
    pub yaw: f64,
    /// The source on the ground plane (x, z), metres, at the layer's last frame.
    pub source: [f64; 2],
    /// The layer's last frame number (0 before its first).
    pub frame: u64,
}

impl Default for World {
    fn default() -> Self {
        World { camera: [0.0, 6.0], yaw: 0.0, source: [0.0, -ORBIT_RADIUS], frame: 0 }
    }
}

impl World {
    /// The camera's forward direction on the ground plane (x, z).
    pub fn forward(&self) -> [f64; 2] {
        [self.yaw.sin(), -self.yaw.cos()]
    }

    /// The source's place for clock time `time`: once round the middle in [`ORBIT_SECONDS`].
    pub fn source_at(time: f64) -> [f64; 2] {
        let a = time / ORBIT_SECONDS * std::f64::consts::TAU;
        [ORBIT_RADIUS * a.sin(), -ORBIT_RADIUS * a.cos()]
    }

    /// The listener the camera is (ears at 1.6 m, looking along the ground).
    pub fn listener(&self) -> Listener {
        let [x, z] = self.camera;
        let [fx, fz] = self.forward();
        Listener::looking_at([x, 1.6, z], [x + fx, 1.6, z + fz], [0.0, 1.0, 0.0])
    }

    /// The source's position in space (at the listener's height).
    pub fn source_position(&self) -> [f64; 3] {
        [self.source[0], 1.6, self.source[1]]
    }

    /// The source seen from the camera: its distance (metres) and its direction (degrees, 0 ahead, positive to the
    /// right).
    pub fn bearing(&self) -> (f64, f64) {
        let dx = self.source[0] - self.camera[0];
        let dz = self.source[1] - self.camera[1];
        let [fx, fz] = self.forward();
        // Right of forward (x, z) is (-fz, fx) on this plane.
        let ahead = dx * fx + dz * fz;
        let right = dx * -fz + dz * fx;
        ((dx * dx + dz * dz).sqrt(), right.atan2(ahead).to_degrees())
    }
}

/// The picture: the scene from above.
struct TopView {
    world: Rc<RefCell<World>>,
    time: f64,
}

impl Scene for TopView {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        let mut world = self.world.borrow_mut();
        world.source = World::source_at(self.time);
        world.frame = frame.info.number;
    }

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let world = *self.world.borrow();
        let scale = size.y / VIEW_METRES;
        let centre = size / 2.0;
        let to_screen = |p: [f64; 2]| centre + Vec2::new(p[0] as f32, p[1] as f32) * scale;
        // A metre grid.
        for m in -10..=10 {
            let k = m as f32 * scale;
            let colour = if m == 0 { rgb(0.18, 0.22, 0.32) } else { rgb(0.07, 0.09, 0.14) };
            batch.draw_line(Vec2::new(centre.x + k, 0.0), Vec2::new(centre.x + k, size.y), colour, 1.0);
            batch.draw_line(Vec2::new(0.0, centre.y + k), Vec2::new(size.x, centre.y + k), colour, 1.0);
        }
        ring(batch, centre, ORBIT_RADIUS as f32 * scale, rgb(0.25, 0.3, 0.45), 2.0);
        // The source, with rings that spread from it.
        let source = to_screen(world.source);
        for k in 0..3 {
            let phase = ((self.time * 1.5 + k as f64 / 3.0).rem_euclid(1.0)) as f32;
            ring(batch, source, 10.0 + phase * 40.0, Color4::new(1.0, 0.6, 0.2, 1.0 - phase), 2.0);
        }
        batch.fill_circle(source, 10.0, rgb(1.0, 0.6, 0.2), 0);
        // The camera: a triangle pointing the way it faces, and its field of view.
        let camera = to_screen(world.camera);
        let [fx, fz] = world.forward();
        let f = Vec2::new(fx as f32, fz as f32);
        let r = Vec2::new(-f.y, f.x);
        batch.draw_line(source, camera, Color4::new(1.0, 1.0, 1.0, 0.25), 1.0);
        for side in [-1.0f32, 1.0] {
            batch.draw_line(camera, camera + (f + r * 0.6 * side) * 3.0 * scale, rgb(0.3, 0.6, 0.9), 1.0);
        }
        batch.fill_triangle(camera + f * 18.0, camera - f * 10.0 + r * 11.0, camera - f * 10.0 - r * 11.0, rgb(0.4, 0.8, 1.0));
    }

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
}

/// How many frames the scene's listener and source were handed to the engine, and how many the engine refused.
pub type Handed = Rc<RefCell<(u64, u64)>>;

/// The page.
#[component]
pub fn Positional() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    let world = use_hook(|| Rc::new(RefCell::new(World::default())));
    let handed: Handed = use_hook(Handed::default);
    let w = *world.borrow();
    let (distance, degrees) = w.bearing();
    let side = if degrees.abs() < 10.0 {
        "ahead"
    } else if degrees.abs() > 170.0 {
        "behind"
    } else if degrees > 0.0 {
        "to the right"
    } else {
        "to the left"
    };
    let (ok, bad) = *handed.borrow();
    let reset = world.clone();
    rsx! {
        PageHead { title: "Positional sound",
            p {
                "The scene from above: the blue triangle is the camera - the listener - and the orange disc the sound source, circling the "
                "middle once every ten seconds of the clock. Click the canvas, then move the camera with the arrow keys (or W A S D; a drag "
                "to the side turns it). Every frame the application hands the camera and the source's position from the scene to the audio "
                "engine. Headphones make the direction clearest."
            }
        }
        Pictures { PositionalView { world: world.clone(), handed: handed.clone() } }
        Panel { title: "What the engine is given",
            Row {
                button { class: BUTTON_QUIET, onclick: move |_| *reset.borrow_mut() = World::default(), "Camera back to its start" }
            }
            p { id: "positional-bearing", class: READOUT, "the source is {distance:.1} m away, {degrees:.0} degrees ({side}); camera at ({w.camera[0]:.1}, {w.camera[1]:.1}) facing {w.yaw.to_degrees():.0} degrees" }
            p { id: "positional-handed", class: READOUT, "frames with the listener and the source handed to the engine: {ok}; refused: {bad}" }
        }
    }
}

/// The scene's canvas, and the application's part: every frame it hands the scene's camera (as the listener) and
/// its source's position to the engine (the application is the only place that knows both). The source's sound is
/// started once the sounds are loaded, and stopped when the view goes.
#[component]
pub fn PositionalView(world: Rc<RefCell<World>>, handed: Handed) -> Element {
    let site = use_site();
    let playing = use_hook(|| Rc::new(RefCell::new(None::<SoundId>)));
    let (engine, scene, sound, sounds, count) = (site.engine.clone(), world.clone(), playing.clone(), site.sounds, handed.clone());
    use_future(move || {
        let (engine, scene, sound, count) = (engine.clone(), scene.clone(), sound.clone(), count.clone());
        async move {
            let Some(engine) = engine else {
                return;
            };
            loop {
                web::next_frame().await;
                let w = *scene.borrow();
                if sound.borrow().is_none() && matches!(*sounds.peek(), SoundsState::Ready(_)) {
                    let options = PlayOptions { position: Some(w.source_position()), volume: Some(0.8), ..PlayOptions::default() };
                    match engine.play_with(HUM, engine.now(), options) {
                        Ok(id) => *sound.borrow_mut() = Some(id),
                        Err(error) => web::console_log(&format!("the moving sound could not start: {error}")),
                    }
                }
                let mut failed = engine.set_listener(w.listener()).is_err();
                if let Some(id) = *sound.borrow() {
                    failed |= engine.set_sound_position(id, w.source_position()).is_err();
                }
                let mut c = count.borrow_mut();
                if failed {
                    c.1 += 1;
                } else {
                    c.0 += 1;
                }
            }
        }
    });
    let stop = (site.engine.clone(), playing.clone());
    use_drop(move || {
        if let (Some(engine), Some(id)) = (stop.0.as_ref(), *stop.1.borrow()) {
            engine.stop_with_fade(id, engine.now(), 0.1);
        }
    });
    rsx! { PositionalCanvas { world: world.clone() } }
}

#[component]
fn PositionalCanvas(world: Rc<RefCell<World>>) -> Element {
    let site = use_site();
    let gpu = codebrix_webgpu::use_gpu();
    let layers = use_hook(|| CanvasLayers::single(RendererHandle::new(ShapeLayer::new(&gpu, TopView { world: world.clone(), time: 0.0 }, LayerReport::default()))));
    rsx! {
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clock: site.clock.clone(),
            clear_color: wgpu::Color { r: 0.004, g: 0.005, b: 0.01, a: 1.0 },
            id: "positional-canvas",
            label: "A scene seen from above: the camera, which is the listener, and a sound source circling the middle.",
            class: CANVAS,
        }
    }
}
