//! What every page shares: the ONE audio engine of the page (None on a start at the graphics-only page), the ONE
//! canvas clock every canvas draws with (the CONTROLLER of the shared timeline when there is an engine), the frame
//! loop that updates the engine, the sounds and the music.
//!
//! The two libraries never meet here by name: the engine registers itself with the platform's shared timeline when it
//! is made, and the canvas clock finds it there. The application only chooses which clock controls the timeline, and
//! - on the positional page - passes the scene's camera and source positions to the engine.

use std::cell::RefCell;
use std::rc::Rc;

use codebrix_audio::browser::{AudioEngine, EngineEvent, OggStream};
use codebrix_webgpu::CanvasClock;
use dioxus::prelude::*;

use crate::selftest;
use crate::sounds;
use crate::web;

/// Where the loading of the short sounds stands.
#[derive(Clone, Debug, PartialEq)]
pub enum SoundsState {
    /// No engine (graphics only).
    NoEngine,
    /// Being fetched and decoded.
    Loading,
    /// Loaded: this many sounds.
    Ready(usize),
    /// A sound could not be loaded.
    Failed(String),
}

/// The page's shared state (a cheap handle: the signals and the engine are shared).
#[derive(Clone)]
pub struct Site {
    /// The one engine; None when the application started at the graphics-only page.
    pub engine: Option<AudioEngine>,
    /// The ONE canvas clock of every canvas of the application; with an engine it controls the shared timeline (its
    /// pause, resume, seek and speed are the transport of picture and sound together).
    pub clock: CanvasClock,
    /// Counts the frames: a component that reads it is drawn again every frame.
    pub frame: Signal<u64>,
    /// The short sounds.
    pub sounds: Signal<SoundsState>,
    /// The music stream while the music is on.
    pub music: Signal<Option<OggStream>>,
    /// The engine's events so far, newest last (a short history, as text).
    pub events: Signal<Vec<String>>,
    /// Every engine event with the timeline time it was seen at (the self-test reads it).
    pub log: Rc<RefCell<Vec<(f64, EngineEvent)>>>,
}

impl Site {
    /// Makes the page's state: the engine unless `with_audio` is false, and the clock (made the timeline's
    /// controller when there is an engine).
    pub fn new(with_audio: bool) -> (Site, Option<String>) {
        let clock = CanvasClock::new();
        let (engine, problem) = if with_audio {
            // Making the engine registers it as the platform's clock and sound providers; audio starts at the first
            // click, tap or key on the page.
            match AudioEngine::new(codebrix_audio::browser::EngineOptions::default()) {
                Ok(engine) => (Some(engine), None),
                Err(error) => (None, Some(error.to_string())),
            }
        } else {
            (None, None)
        };
        if let Some(engine) = engine.as_ref() {
            if selftest::requested() {
                selftest::queue_early_sound(engine);
            }
        }
        if engine.is_some() {
            // The application's choice: the page's clock is the one that CONTROLS the timeline, so the transport moves
            // picture and sound together. Every other clock the application makes follows.
            clock.set_controls_timeline(true);
        }
        let sounds = if engine.is_some() { SoundsState::Loading } else { SoundsState::NoEngine };
        let site = Site {
            engine,
            clock,
            frame: Signal::new(0),
            sounds: Signal::new(sounds),
            music: Signal::new(None),
            events: Signal::new(Vec::new()),
            log: Rc::new(RefCell::new(Vec::new())),
        };
        (site, problem)
    }

    /// The frame loop: every animation frame, the engine's update, its events, then the pages. Runs for as long as
    /// the application does.
    pub async fn run_frames(self) {
        let mut site = self;
        loop {
            let timestamp = web::next_frame().await;
            selftest::note_frame(timestamp);
            if let Some(engine) = site.engine.as_ref() {
                engine.update(timestamp);
                let events = engine.take_events();
                if !events.is_empty() {
                    let now = engine.now();
                    let mut list = site.events.write();
                    for event in events {
                        list.push(format!("{now:.3} {event:?}"));
                        site.log.borrow_mut().push((now, event));
                    }
                    let excess = list.len().saturating_sub(8);
                    list.drain(..excess);
                }
            }
            *site.frame.write() += 1;
        }
    }

    /// Turns the music on and loads the short sounds. The music is opened at once, at start-up: placed on the
    /// timeline at 0, its track time IS the timeline's time - before the first click (the timeline then runs on frame
    /// time, with nothing to hear; the engine moves the music into position when the audio starts), and through every
    /// seek of the timeline, also past the track's end and back.
    pub async fn load(self) {
        let mut site = self;
        let Some(engine) = site.engine.clone() else {
            return;
        };
        site.set_music(true);
        match sounds::load_effects(&engine).await {
            Ok(count) => site.sounds.set(SoundsState::Ready(count)),
            Err(error) => site.sounds.set(SoundsState::Failed(error)),
        }
    }

    /// Turns the music on (a new stream, joining the timeline in position) or off (the stream closed).
    pub fn set_music(&mut self, on: bool) {
        let Some(engine) = self.engine.as_ref() else {
            return;
        };
        if let Some(old) = self.music.peek().as_ref() {
            old.close();
        }
        let stream = if on {
            match sounds::open_music(engine) {
                Ok(stream) => Some(stream),
                Err(error) => {
                    web::console_log(&format!("the music could not be opened: {error}"));
                    None
                }
            }
        } else {
            None
        };
        self.music.set(stream);
    }
}

/// The page's shared state.
pub fn use_site() -> Site {
    use_context::<Site>()
}

/// Seconds as m:ss.mmm.
pub fn clock_text(seconds: f64) -> String {
    if !seconds.is_finite() {
        return "-".to_string();
    }
    let sign = if seconds < 0.0 { "-" } else { "" };
    let s = seconds.abs();
    let minutes = (s / 60.0).floor();
    format!("{sign}{}:{:06.3}", minutes as u64, s - minutes * 60.0)
}

/// A time typed as "m:ss", "m:ss.s" or plain seconds.
pub fn parse_time(text: &str) -> Option<f64> {
    let text = text.trim();
    match text.split_once(':') {
        Some((m, s)) => Some(m.trim().parse::<f64>().ok()? * 60.0 + s.trim().parse::<f64>().ok()?),
        None => text.parse::<f64>().ok(),
    }
}
