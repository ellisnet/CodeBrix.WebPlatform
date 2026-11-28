//! The one way the pages draw: a canvas LAYER (codebrix-webgpu's CanvasRenderer) that draws a SCENE with the graphics
//! library's SpriteBatch (codebrix-webgpu-graphics: rectangles, lines, triangles, circles), in CSS pixels. Every
//! page's picture is a [`Scene`]; [`ShapeLayer`] does the rest (the batch, the render pass, the device's errors).
//!
//! A scene knows only the graphics crate's API: what it draws comes from the frame the canvas host hands every layer
//! (the clock's time, its named points, the frame's timeline and the sound's analysis on that timeline). It never
//! names the audio crate.

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_webgpu::glam::{Affine2, Vec2};
use codebrix_webgpu::{CanvasFrame, CanvasInput, CanvasRenderer, CanvasTarget, GpuContext};
use codebrix_webgpu_graphics::{BlendPreset, CircleOptions, Color4, GraphicsContext, RectangleF, SpriteBatch, SpriteBatchBeginOptions};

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

/// A colour from linear components.
pub fn rgb(r: f32, g: f32, b: f32) -> Color4 {
    Color4::new(r, g, b, 1.0)
}

/// A colour of the hue circle (`turn` 0..1), fully saturated, linear, with alpha `a`.
pub fn hue(turn: f32, a: f32) -> Color4 {
    let h = turn.rem_euclid(1.0) * 6.0;
    let x = 1.0 - (h % 2.0 - 1.0).abs();
    let (r, g, b) = match h as u32 {
        0 => (1.0, x, 0.0),
        1 => (x, 1.0, 0.0),
        2 => (0.0, 1.0, x),
        3 => (0.0, x, 1.0),
        4 => (x, 0.0, 1.0),
        _ => (1.0, 0.0, x),
    };
    Color4::new(r, g, b, a)
}

/// The panel every scene draws first: a dark background with a thin frame.
pub fn panel(batch: &mut SpriteBatch, size: Vec2) {
    let rect = RectangleF::new(0.0, 0.0, size.x, size.y);
    batch.fill_rectangle(rect, rgb(0.012, 0.016, 0.035));
    batch.draw_rectangle(rect, rgb(0.12, 0.15, 0.25), 2.0);
}

/// A ring (a circle's outline).
pub fn ring(batch: &mut SpriteBatch, centre: Vec2, radius: f32, colour: Color4, thickness: f32) {
    batch.draw_circle(centre, radius, colour, CircleOptions { thickness, segments: 0 });
}
