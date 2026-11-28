//! The visualizer: the streamed music (Ogg/Vorbis, read in parts from the backend's `[WireFile(CanSeek = true)]`
//! action through the audio crate's request protocol) drawn by a WebGPU layer that knows ONLY the graphics crate's
//! API: each frame it asks its frame for the sound's analysis at the frame's timeline time
//! (`frame.audio_analysis(&request)`) and draws the spectrum as bars, the waveform as a line and a pulse on every beat.
//! A seek of the timeline (the transport) moves the music and the picture together.

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_webgpu::glam::Vec2;
use codebrix_webgpu::{wgpu, AnalysisRequest, AudioAnalysis, CanvasFrame, CanvasLayers, RendererHandle, WebGpuCanvas};
use codebrix_webgpu_graphics::{Color4, RectangleF, SpriteBatch};
use dioxus::prelude::*;

use crate::paint::{hue, panel, rgb, ring, LayerReport, Scene, ShapeLayer};
use crate::site::use_site;
use crate::ui::{PageHead, Panel, Pictures, CANVAS, READOUT};

/// The spectrum bands drawn.
pub const BANDS: usize = 48;
/// The waveform samples drawn.
pub const WAVEFORM: usize = 256;

/// What the page shows about the picture's last frames.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct VisualizerStats {
    /// Frames drawn with an analysis.
    pub with_analysis: u64,
    /// Frames drawn without one.
    pub without_analysis: u64,
    /// Beats seen.
    pub beats: u64,
    /// The last analysis's loudness.
    pub loudness: f32,
    /// The last frame's timeline time and the last analysis's own time.
    pub times: (f64, f64),
}

/// The picture.
struct VisualizerScene {
    request: AnalysisRequest,
    analysis: Option<AudioAnalysis>,
    time: f64,
    last_beat: Option<f64>,
    stats: Rc<RefCell<VisualizerStats>>,
}

impl Scene for VisualizerScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        self.analysis = frame.audio_analysis(&self.request);
        let mut stats = self.stats.borrow_mut();
        match self.analysis.as_ref() {
            Some(a) => {
                stats.with_analysis += 1;
                stats.loudness = a.loudness;
                stats.times = (frame.timeline.map_or(f64::NAN, |t| t.time), a.time);
                if a.beat {
                    stats.beats += 1;
                    self.last_beat = Some(self.time);
                }
            }
            None => stats.without_analysis += 1,
        }
        // A seek back puts the last beat in the future: forget it.
        if self.last_beat.is_some_and(|b| b > self.time) {
            self.last_beat = None;
        }
    }

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let spectrum: Vec<f32> = self.analysis.as_ref().map(|a| a.spectrum.clone()).unwrap_or_else(|| vec![0.0; BANDS]);
        let waveform: Vec<f32> = self.analysis.as_ref().map(|a| a.waveform.clone()).unwrap_or_else(|| vec![0.0; WAVEFORM]);
        let loudness = self.analysis.as_ref().map_or(0.0, |a| a.loudness);

        // The spectrum: one bar per band, low on the left, along the bottom.
        let base = size.y * 0.95;
        let height = size.y * 0.5;
        let width = size.x * 0.9;
        let left = size.x * 0.05;
        let step = width / spectrum.len().max(1) as f32;
        for (i, value) in spectrum.iter().enumerate() {
            let v = value.clamp(0.0, 1.0);
            let h = (v * height).max(1.0);
            let colour = hue(0.6 - 0.6 * i as f32 / spectrum.len().max(1) as f32, 0.9);
            batch.fill_rectangle(RectangleF::new(left + i as f32 * step + 1.0, base - h, (step - 2.0).max(1.0), h), colour);
        }

        // The waveform: a line across the top third.
        let mid = size.y * 0.2;
        let amplitude = size.y * 0.15;
        let dx = width / (waveform.len().max(2) - 1) as f32;
        for (i, pair) in waveform.windows(2).enumerate() {
            let a = Vec2::new(left + i as f32 * dx, mid - pair[0].clamp(-1.0, 1.0) * amplitude);
            let b = Vec2::new(left + (i + 1) as f32 * dx, mid - pair[1].clamp(-1.0, 1.0) * amplitude);
            batch.draw_line(a, b, rgb(0.4, 0.95, 0.85), 2.0);
        }

        // The pulse: a disc that swells on every beat and fades over a third of a second; a ring for the loudness.
        let pulse = self.last_beat.map_or(0.0, |b| (-(self.time - b) * 6.0).exp() as f32);
        let centre = Vec2::new(size.x * 0.5, size.y * 0.42);
        let r = size.y * (0.05 + 0.08 * pulse);
        batch.fill_circle(centre, r, Color4::new(1.0, 0.45 + 0.4 * pulse, 0.25, 0.35 + 0.65 * pulse), 0);
        ring(batch, centre, size.y * (0.08 + 0.15 * loudness), rgb(0.9, 0.9, 1.0), 2.0);
    }
}

/// The page.
#[component]
pub fn Visualizer() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    let stats = use_hook(|| Rc::new(RefCell::new(VisualizerStats::default())));
    let s = stats.borrow().clone();
    let music = site.music.read().as_ref().map(|m| format!("{:?}", m.state())).unwrap_or_else(|| "off".to_string());
    rsx! {
        PageHead { title: "Visualizer",
            p {
                "The music is streamed: the audio engine asks for the bytes it needs (the start, a few small parts to find a position after "
                "a seek) and the page fetches them with the generated client functions track_range and track_stream_from. The picture is a "
                "layer that knows only the graphics library: every frame it reads the sound's analysis for its frame's timeline time from "
                "the frame itself, and draws the spectrum (bars, low to high), the waveform (the line) and a pulse on each beat (the disc; the "
                "ring is the loudness)."
            }
            p { "Watch and listen: the bars and the disc should move WITH the kick drum (twice a second from 0:10); seek with the transport and they follow at once." }
        }
        Pictures { VisualizerCanvas { stats: stats.clone() } }
        Panel { title: "What the layer read",
            p { id: "visualizer-stats", class: READOUT, "frames with analysis {s.with_analysis}, without {s.without_analysis}; beats {s.beats}; loudness {s.loudness:.3}; frame timeline {s.times.0:.3} s, analysis time {s.times.1:.3} s" }
            p { class: READOUT, "music {music}" }
        }
    }
}

#[component]
fn VisualizerCanvas(stats: Rc<RefCell<VisualizerStats>>) -> Element {
    let site = use_site();
    let gpu = codebrix_webgpu::use_gpu();
    let layers = use_hook(|| {
        let scene = VisualizerScene {
            request: AnalysisRequest { spectrum_bands: BANDS, waveform_samples: WAVEFORM, ..AnalysisRequest::default() },
            analysis: None,
            time: 0.0,
            last_beat: None,
            stats: stats.clone(),
        };
        CanvasLayers::single(RendererHandle::new(ShapeLayer::new(&gpu, scene, LayerReport::default())))
    });
    rsx! {
        WebGpuCanvas {
            context: gpu.clone(),
            layers,
            clock: site.clock.clone(),
            clear_color: wgpu::Color { r: 0.004, g: 0.005, b: 0.01, a: 1.0 },
            id: "visualizer-canvas",
            label: "The music's spectrum, waveform and beats, drawn from the analysis on the canvas frame.",
            class: CANVAS,
        }
    }
}
