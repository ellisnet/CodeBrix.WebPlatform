//! What the self-test measures with: a PROBE layer that records every frame the canvas host hands it (the clock's
//! time, the frame's timeline, the wall-clock moment it was drawn, and on request the analysis read through the frame
//! beside the engine's own for the same time), the animation-frame timestamps of the application's frame loop, and
//! a sound provider that records every start the canvas clocks ask for before handing it to the engine's.

use std::cell::{Cell, RefCell};
use std::collections::VecDeque;
use std::rc::Rc;

use codebrix_audio::browser::AudioEngine;
use codebrix_webgpu::glam::Vec2;
use codebrix_webgpu::{AnalysisRequest, AudioAnalysis, CanvasFrame, FrameTimeline};
use codebrix_webgpu_graphics::{RectangleF, SpriteBatch};
use codebrix_webplatform::timeline::{self, AudioProvider, SoundId};

use crate::paint::{hue, panel, LayerReport, Scene};
use crate::web;

/// The waveform samples and spectrum bands of the analysis comparison.
pub const COMPARE_WAVEFORM: usize = 256;
pub const COMPARE_BANDS: usize = 32;

thread_local! {
    /// The timestamps of the last animation frames of the application's frame loop.
    static STAMPS: RefCell<VecDeque<f64>> = const { RefCell::new(VecDeque::new()) };
}

/// Notes an animation frame's timestamp (the application's frame loop calls it every frame).
pub fn note_frame(timestamp: f64) {
    STAMPS.with(|s| {
        let mut s = s.borrow_mut();
        s.push_back(timestamp);
        if s.len() > 6000 {
            s.pop_front();
        }
    });
}

/// The timestamp of the animation frame a moment `wall` (performance time, milliseconds) fell in: every
/// requestAnimationFrame callback of one frame gets that frame's timestamp, and runs after it, before the next.
pub fn stamp_for(wall: f64) -> Option<f64> {
    STAMPS.with(|s| s.borrow().iter().rev().find(|t| **t <= wall).copied())
}

/// One frame as a probe layer saw it.
#[derive(Clone, Debug)]
pub struct ProbeFrame {
    /// The frame's number on its clock.
    pub number: u64,
    /// The clock's time.
    pub time: f64,
    /// The frame's timeline.
    pub timeline: Option<FrameTimeline>,
    /// performance.now() when the layer drew it.
    pub wall: f64,
    /// The analysis through the frame, and the engine's own for the frame's timeline time (when asked for).
    pub analyses: Option<(Option<AudioAnalysis>, Option<AudioAnalysis>)>,
}

/// A probe: what it recorded, and its switches.
#[derive(Clone, Default)]
pub struct Probe {
    /// The recorded frames (while recording).
    pub frames: Rc<RefCell<Vec<ProbeFrame>>>,
    /// Recording on.
    pub recording: Rc<Cell<bool>>,
    /// Compare the analysis through the frame with the engine's in every frame recorded.
    pub compare: Rc<Cell<bool>>,
    /// The layer's frames and errors.
    pub report: LayerReport,
    /// The last frame seen, recorded or not.
    pub last: Rc<RefCell<Option<ProbeFrame>>>,
}

impl PartialEq for Probe {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.frames, &other.frames)
    }
}

impl Probe {
    /// Starts recording afresh.
    pub fn start(&self) {
        self.frames.borrow_mut().clear();
        self.recording.set(true);
    }

    /// Stops recording; the frames recorded.
    pub fn stop(&self) -> Vec<ProbeFrame> {
        self.recording.set(false);
        self.compare.set(false);
        std::mem::take(&mut *self.frames.borrow_mut())
    }

    /// The frames recorded so far (recording goes on).
    pub fn snapshot(&self) -> Vec<ProbeFrame> {
        self.frames.borrow().clone()
    }
}

/// The probe's picture: a bar that runs across the canvas once every two seconds of the clock (so that the canvas
/// is seen to move), recording each frame.
pub struct ProbeScene {
    probe: Probe,
    engine: Option<AudioEngine>,
    time: f64,
}

impl ProbeScene {
    /// A probe layer's scene; `engine` is the engine the analysis is compared with.
    pub fn new(probe: Probe, engine: Option<AudioEngine>) -> ProbeScene {
        ProbeScene { probe, engine, time: 0.0 }
    }
}

impl Scene for ProbeScene {
    fn read(&mut self, frame: &CanvasFrame<'_>) {
        self.time = frame.info.time;
        let mut seen = ProbeFrame { number: frame.info.number, time: frame.info.time, timeline: frame.timeline, wall: web::now_ms(), analyses: None };
        if self.probe.recording.get() && self.probe.compare.get() {
            let request = AnalysisRequest { waveform_samples: COMPARE_WAVEFORM, spectrum_bands: COMPARE_BANDS, ..AnalysisRequest::default() };
            let through_frame = frame.audio_analysis(&request);
            let from_engine = match (self.engine.as_ref(), frame.timeline) {
                (Some(engine), Some(t)) => engine.analysis(t.time, None, COMPARE_WAVEFORM, COMPARE_BANDS).map(AudioAnalysis::from),
                _ => None,
            };
            seen.analyses = Some((through_frame, from_engine));
        }
        if self.probe.recording.get() {
            self.probe.frames.borrow_mut().push(seen.clone());
        }
        *self.probe.last.borrow_mut() = Some(seen);
    }

    fn draw(&mut self, batch: &mut SpriteBatch, size: Vec2) {
        panel(batch, size);
        let x = (self.time / 2.0).rem_euclid(1.0) as f32 * (size.x - 24.0);
        batch.fill_rectangle(RectangleF::new(x, 8.0, 24.0, size.y - 16.0), hue((self.time / 8.0) as f32, 1.0));
    }
}

/// One start a canvas clock asked the sound provider for.
#[derive(Clone, Debug)]
pub struct Play {
    /// The sound's name.
    pub name: String,
    /// The timeline time it was asked to start at.
    pub at: f64,
    /// The timeline's time when it was asked (the clock provider's now()).
    pub asked_at: f64,
    /// What the engine answered.
    pub id: Option<SoundId>,
}

/// A sound provider that records every start and stop, then hands it to the provider it wraps (the engine's). The
/// application registers it in the engine's place for the self-test only.
pub struct RecordingProvider {
    inner: Rc<dyn AudioProvider>,
    plays: RefCell<Vec<Play>>,
    stops: RefCell<Vec<(SoundId, f64)>>,
}

impl RecordingProvider {
    /// Wraps `inner`.
    pub fn new(inner: Rc<dyn AudioProvider>) -> RecordingProvider {
        RecordingProvider { inner, plays: RefCell::new(Vec::new()), stops: RefCell::new(Vec::new()) }
    }

    /// The provider it wraps.
    pub fn inner(&self) -> Rc<dyn AudioProvider> {
        self.inner.clone()
    }

    /// The starts recorded so far.
    pub fn plays(&self) -> Vec<Play> {
        self.plays.borrow().clone()
    }

    /// The stops recorded so far.
    pub fn stops(&self) -> Vec<(SoundId, f64)> {
        self.stops.borrow().clone()
    }
}

impl AudioProvider for RecordingProvider {
    fn play(&self, name: &str, at: f64) -> Option<SoundId> {
        let asked_at = timeline::clock_provider().map_or(f64::NAN, |c| c.now());
        let id = self.inner.play(name, at);
        self.plays.borrow_mut().push(Play { name: name.to_string(), at, asked_at, id });
        id
    }

    fn stop(&self, sound: SoundId, at: f64) {
        self.stops.borrow_mut().push((sound, at));
        self.inner.stop(sound, at);
    }

    fn analysis(&self, at: f64, request: &AnalysisRequest) -> Option<AudioAnalysis> {
        self.inner.analysis(at, request)
    }
}
