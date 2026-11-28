//! The shared timeline that pictures and sound follow, and the registry through which separate
//! packages find each other's part of it without naming each other.
//!
//! A package that owns a clock (an audio library) implements [`ClockProvider`] and registers it
//! with [`register_clock_provider`]; a package that draws (a graphics library) looks it up with
//! [`clock_provider`] and follows it. A package that plays sound implements [`AudioProvider`] and
//! registers it with [`register_audio_provider`]; code that knows nothing about audio types plays
//! a sound by the name the application gave it and reads [`AudioAnalysis`] as plain numbers.
//! Joining the two is the application's choice: nothing here starts anything.
//!
//! With nothing registered the lookups return `None`, and a package that looks a provider up then
//! behaves exactly as it does without one (a canvas clock runs on browser frame time).
//!
//! Everything here is single-threaded, like a browser page: the providers are `Rc`s and the
//! registry is per thread (each thread of a native test has its own). Plain Rust on std only, so
//! it compiles and is tested on the host, and a crate can implement or use the traits without the
//! browser-bound shared crate. The shared crate re-exports this module as
//! `codebrix_webplatform::timeline`; it is the same module and the same registry either way.
//!
//! New capabilities arrive as trait methods WITH DEFAULT BODIES, so a provider written today
//! keeps compiling, and the data types derive `Default` so that code building them with
//! `..Default::default()` keeps compiling when a field is added.
//!
//! The registry never holds its borrow while code of a provider runs: a lookup hands out a clone
//! of the `Rc`, and a provider that is replaced or removed is dropped after the registry is
//! released. So a provider's methods and its `Drop` may register, unregister and look up.
//!
//! A provider is called by the code that follows it in the middle of that code's own work (a
//! canvas clock reads the timeline while it steps a frame). A provider does what it is asked and
//! returns; it should not call back, directly or through an application callback it runs at
//! once, into the code that called it.

use std::cell::RefCell;
use std::rc::Rc;

/// Where the shared timeline stands.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub enum TimelineState {
    /// Nothing has started it yet (in a browser, sound cannot start before the first click, tap
    /// or key). The timeline may still advance on browser frame time; see [`ClockProvider`].
    #[default]
    NotStarted,
    /// It advances at [`ClockProvider::rate`] times real time.
    Running,
    /// It stands still: paused, or interrupted (the page hidden, the audio device lost).
    Stopped,
}

/// The ONE timeline pictures and sound share, in seconds. It is continuous: it never jumps except
/// by [`seek`](ClockProvider::seek).
///
/// While [`Running`](TimelineState::Running) it advances at [`rate`](ClockProvider::rate) times
/// real time. Before audio has started ([`NotStarted`](TimelineState::NotStarted)) an
/// implementation advances it on browser frame time; when audio starts, the audio clock takes
/// over from the same value, with no jump. [`Stopped`](TimelineState::Stopped) means paused or
/// interrupted. Sound plays at `rate` (its pitch shifts with it).
///
/// A canvas clock that FOLLOWS the timeline advances by the timeline's change between frames
/// instead of by the frame-timestamp difference, and still applies its own pause and speed. The
/// one canvas clock an application makes the CONTROLLER forwards its pause, resume, seek and
/// speed here (and so must not apply its speed a second time).
pub trait ClockProvider {
    /// The timeline time now, AS HEARD: the output delay the browser reports (and any offset the
    /// application set) is already taken off.
    fn now(&self) -> f64;

    /// The timeline time that a browser animation-frame timestamp corresponds to. The timestamp
    /// is in milliseconds on the `performance.now()` scale: the argument a
    /// `requestAnimationFrame` callback receives.
    fn time_at_frame(&self, timestamp_ms: f64) -> f64;

    /// Where the timeline stands.
    fn state(&self) -> TimelineState;

    /// How fast the timeline runs against real time: 1 is real time, 0.5 half speed.
    fn rate(&self) -> f64;

    /// Stops the timeline where it is (and the sound with it).
    fn pause(&self);

    /// Lets a paused timeline run again from where it stopped.
    fn resume(&self);

    /// Moves the timeline to `seconds` (the one way it jumps).
    fn seek(&self, seconds: f64);

    /// Sets how fast the timeline runs against real time (see [`rate`](ClockProvider::rate)).
    fn set_rate(&self, rate: f64);

    /// How many times this timeline has been MOVED since the provider was created: by a
    /// [`seek`](ClockProvider::seek), whoever called it, or by any other discontinuity that is not
    /// time simply going by (a jump the implementation makes on its own, such as a loop back to a
    /// start). Every such move counts, however small, and so does a seek to (about) the time the
    /// timeline already had whenever the provider carried it out as a move (for a sound provider:
    /// whenever it dropped or restarted sound that was playing or asked for ahead); only a seek the
    /// provider ignored completely may leave the count as it was. Pausing, resuming and
    /// [`set_rate`](ClockProvider::set_rate) are NOT moves and are not counted: they change how time
    /// goes by, not where the timeline is.
    ///
    /// The count never goes down. By the time a move returns (or, for a move of the provider's
    /// own, before [`now`](ClockProvider::now) or [`time_at_frame`](ClockProvider::time_at_frame)
    /// first gives a time after it), the count already includes it. An implementation that reports
    /// moves returns at least 1 from the moment it is created (its creation counts as the first
    /// placement on the timeline), so that 0 always means "not reported".
    ///
    /// A follower (a canvas clock) that sees the count change between two frames knows the
    /// timeline jumped in between, however small the jump, and treats it as a seek: what it
    /// derived from the old position, such as sounds it asked for ahead of time, is no longer
    /// valid. It compares the count only for a change, never for its size. The default, 0 forever,
    /// means the provider does not report moves; followers then fall back to judging by the size
    /// of the timeline's change between frames.
    fn seek_count(&self) -> u64 {
        0
    }
}

/// An opaque handle to one playing sound, given by [`AudioProvider::play`].
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct SoundId(pub u64);

/// What analysis [`AudioProvider::analysis`] is asked for.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct AnalysisRequest {
    /// The name of a sound or of a group of sounds, as the application registered it; `None`:
    /// everything that is heard.
    pub source: Option<String>,
    /// How many waveform samples to return ([`AudioAnalysis::waveform`]).
    pub waveform_samples: usize,
    /// How many spectrum bands to return ([`AudioAnalysis::spectrum`]).
    pub spectrum_bands: usize,
}

/// The sound at one moment of the timeline, as plain numbers.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct AudioAnalysis {
    /// The timeline time the analysis describes, in seconds.
    pub time: f64,
    /// The mono mix around [`time`](AudioAnalysis::time), each sample -1 to 1;
    /// [`AnalysisRequest::waveform_samples`] long.
    pub waveform: Vec<f32>,
    /// The level per frequency band, 0 to 1, from low to high;
    /// [`AnalysisRequest::spectrum_bands`] long.
    pub spectrum: Vec<f32>,
    /// How loud the sound is, 0 to 1.
    pub loudness: f32,
    /// Whether a beat falls at (or within one frame of) [`time`](AudioAnalysis::time).
    pub beat: bool,
    /// How strong that beat is, 0 to 1 (0 when there is none).
    pub beat_strength: f32,
}

/// Sound, as code that knows nothing about audio types can use it: by the names the application
/// gave its sounds, at times on the shared timeline.
pub trait AudioProvider {
    /// Starts the sound the APPLICATION registered under `name` at timeline time `at` (a time
    /// already past means now). `None` when no sound has that name.
    fn play(&self, name: &str, at: f64) -> Option<SoundId>;

    /// Stops `sound` at timeline time `at` (a time already past means now). A sound that has
    /// already ended, or was never started, is left alone.
    fn stop(&self, sound: SoundId, at: f64);

    /// The sound at timeline time `at` (which may lie slightly in the future, so that a picture
    /// can be ready in time), as `request` asks. `None` when it is not available - nothing
    /// analysed covers that time, or no source has that name.
    fn analysis(&self, at: f64, request: &AnalysisRequest) -> Option<AudioAnalysis>;
}

thread_local! {
    static CLOCK_PROVIDER: RefCell<Option<Rc<dyn ClockProvider>>> = const { RefCell::new(None) };
    static AUDIO_PROVIDER: RefCell<Option<Rc<dyn AudioProvider>>> = const { RefCell::new(None) };
}

/// Makes `provider` the timeline of this thread (the page), replacing any registered before.
///
/// The provider it replaces is dropped after the registry is released, so its `Drop` may use the
/// registry (it sees `provider`). During the thread's own end, when the registry is already gone,
/// `provider` is dropped and nothing is registered.
pub fn register_clock_provider(provider: Rc<dyn ClockProvider>) {
    let replaced = CLOCK_PROVIDER.try_with(|cell| cell.replace(Some(provider)));
    drop(replaced);
}

/// Removes the registered timeline, if any; from now on [`clock_provider`] returns `None`.
///
/// The removed provider is dropped after the registry is released, so its `Drop` may use the
/// registry (it sees nothing registered).
pub fn unregister_clock_provider() {
    let removed = CLOCK_PROVIDER.try_with(RefCell::take);
    drop(removed);
}

/// The registered timeline, or `None` when there is none (the default, and also during the
/// thread's own end). The registry is released before it returns, so a provider's methods may
/// register, unregister and look up freely.
pub fn clock_provider() -> Option<Rc<dyn ClockProvider>> {
    CLOCK_PROVIDER.try_with(|cell| cell.borrow().clone()).ok().flatten()
}

/// Makes `provider` the sound of this thread (the page), replacing any registered before.
///
/// As with [`register_clock_provider`], the provider it replaces is dropped after the registry is
/// released.
pub fn register_audio_provider(provider: Rc<dyn AudioProvider>) {
    let replaced = AUDIO_PROVIDER.try_with(|cell| cell.replace(Some(provider)));
    drop(replaced);
}

/// Removes the registered sound provider, if any; from now on [`audio_provider`] returns `None`.
/// The removed provider is dropped after the registry is released.
pub fn unregister_audio_provider() {
    let removed = AUDIO_PROVIDER.try_with(RefCell::take);
    drop(removed);
}

/// The registered sound provider, or `None` when there is none (the default, and also during the
/// thread's own end). The registry is released before it returns.
pub fn audio_provider() -> Option<Rc<dyn AudioProvider>> {
    AUDIO_PROVIDER.try_with(|cell| cell.borrow().clone()).ok().flatten()
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::Cell;

    /// A timeline that a test moves by hand: it records what it was asked to do.
    #[derive(Default)]
    struct HandClock {
        time: Cell<f64>,
        rate: Cell<f64>,
        state: Cell<TimelineState>,
    }

    impl ClockProvider for HandClock {
        fn now(&self) -> f64 {
            self.time.get()
        }

        fn time_at_frame(&self, timestamp_ms: f64) -> f64 {
            timestamp_ms / 1000.0
        }

        fn state(&self) -> TimelineState {
            self.state.get()
        }

        fn rate(&self) -> f64 {
            self.rate.get()
        }

        fn pause(&self) {
            self.state.set(TimelineState::Stopped);
        }

        fn resume(&self) {
            self.state.set(TimelineState::Running);
        }

        fn seek(&self, seconds: f64) {
            self.time.set(seconds);
        }

        fn set_rate(&self, rate: f64) {
            self.rate.set(rate);
        }
    }

    /// Sound that knows one name, "click", and analyses every time as silence with a beat on
    /// whole seconds.
    #[derive(Default)]
    struct OneSound {
        next: Cell<u64>,
        stopped: RefCell<Vec<(SoundId, f64)>>,
    }

    impl AudioProvider for OneSound {
        fn play(&self, name: &str, _at: f64) -> Option<SoundId> {
            (name == "click").then(|| {
                self.next.set(self.next.get() + 1);
                SoundId(self.next.get())
            })
        }

        fn stop(&self, sound: SoundId, at: f64) {
            self.stopped.borrow_mut().push((sound, at));
        }

        fn analysis(&self, at: f64, request: &AnalysisRequest) -> Option<AudioAnalysis> {
            Some(AudioAnalysis {
                time: at,
                waveform: vec![0.0; request.waveform_samples],
                spectrum: vec![0.0; request.spectrum_bands],
                beat: at.fract() == 0.0,
                beat_strength: if at.fract() == 0.0 { 1.0 } else { 0.0 },
                ..Default::default()
            })
        }
    }

    /// Unregisters both providers when dropped (the tests may share one thread).
    struct Unregister;

    impl Drop for Unregister {
        fn drop(&mut self) {
            unregister_clock_provider();
            unregister_audio_provider();
        }
    }

    #[test]
    fn with_nothing_registered_both_lookups_are_none() {
        let _unregister = Unregister;
        assert!(clock_provider().is_none());
        assert!(audio_provider().is_none());
    }

    #[test]
    fn a_registered_clock_is_the_one_looked_up() {
        let _unregister = Unregister;
        let clock = Rc::new(HandClock { rate: Cell::new(1.0), ..HandClock::default() });
        register_clock_provider(clock.clone());
        let found = clock_provider().expect("a clock");
        assert_eq!(found.state(), TimelineState::NotStarted);
        found.resume();
        found.seek(2.5);
        found.set_rate(0.5);
        assert_eq!(clock.state.get(), TimelineState::Running);
        assert_eq!(found.now(), 2.5);
        assert_eq!(found.rate(), 0.5);
        assert_eq!(found.time_at_frame(1500.0), 1.5);
        found.pause();
        assert_eq!(found.state(), TimelineState::Stopped);
        assert!(audio_provider().is_none());
    }

    #[test]
    fn registering_again_replaces_the_clock() {
        let _unregister = Unregister;
        register_clock_provider(Rc::new(HandClock::default()));
        let second = Rc::new(HandClock::default());
        second.time.set(9.0);
        register_clock_provider(second);
        assert_eq!(clock_provider().expect("a clock").now(), 9.0);
    }

    #[test]
    fn an_unregistered_clock_is_gone_and_released() {
        let _unregister = Unregister;
        let clock = Rc::new(HandClock::default());
        register_clock_provider(clock.clone());
        assert_eq!(Rc::strong_count(&clock), 2);
        unregister_clock_provider();
        assert!(clock_provider().is_none());
        assert_eq!(Rc::strong_count(&clock), 1);
        // Unregistering with nothing registered is harmless.
        unregister_clock_provider();
        assert!(clock_provider().is_none());
    }

    #[test]
    fn a_registered_sound_plays_by_name_and_analyses() {
        let _unregister = Unregister;
        let sound = Rc::new(OneSound::default());
        register_audio_provider(sound.clone());
        let found = audio_provider().expect("a sound provider");
        let click = found.play("click", 1.0).expect("a sound named click");
        assert_eq!(found.play("unknown", 1.0), None);
        found.stop(click, 2.0);
        assert_eq!(*sound.stopped.borrow(), vec![(click, 2.0)]);
        let request = AnalysisRequest { source: Some("music".to_string()), waveform_samples: 4, spectrum_bands: 2 };
        let analysis = found.analysis(3.0, &request).expect("an analysis");
        assert_eq!(analysis.time, 3.0);
        assert_eq!(analysis.waveform.len(), 4);
        assert_eq!(analysis.spectrum.len(), 2);
        assert!(analysis.beat);
        assert_eq!(analysis.beat_strength, 1.0);
        assert_eq!(analysis.loudness, 0.0);
        assert!(clock_provider().is_none());
    }

    #[test]
    fn an_unregistered_sound_provider_is_gone() {
        let _unregister = Unregister;
        register_audio_provider(Rc::new(OneSound::default()));
        unregister_audio_provider();
        assert!(audio_provider().is_none());
    }

    #[test]
    fn each_thread_has_its_own_registry() {
        let _unregister = Unregister;
        register_clock_provider(Rc::new(HandClock::default()));
        let elsewhere = std::thread::spawn(|| clock_provider().is_none()).join().expect("the thread");
        assert!(elsewhere);
        assert!(clock_provider().is_some());
    }

    #[test]
    fn a_clock_that_does_not_report_moves_has_a_seek_count_of_zero_forever() {
        let clock = HandClock::default();
        assert_eq!(clock.seek_count(), 0);
        clock.seek(4.0);
        clock.set_rate(2.0);
        assert_eq!(clock.seek_count(), 0);
    }

    /// A timeline that reports its moves, as the trait's documentation asks.
    struct CountingClock {
        time: Cell<f64>,
        moves: Cell<u64>,
    }

    impl ClockProvider for CountingClock {
        fn now(&self) -> f64 {
            self.time.get()
        }

        fn time_at_frame(&self, _timestamp_ms: f64) -> f64 {
            self.time.get()
        }

        fn state(&self) -> TimelineState {
            TimelineState::Running
        }

        fn rate(&self) -> f64 {
            1.0
        }

        fn pause(&self) {}

        fn resume(&self) {}

        fn seek(&self, seconds: f64) {
            self.time.set(seconds);
            self.moves.set(self.moves.get() + 1);
        }

        fn set_rate(&self, _rate: f64) {}

        fn seek_count(&self) -> u64 {
            self.moves.get()
        }
    }

    #[test]
    fn a_clock_that_reports_moves_counts_every_seek_through_the_registry() {
        let _unregister = Unregister;
        register_clock_provider(Rc::new(CountingClock { time: Cell::new(0.0), moves: Cell::new(1) }));
        let found = clock_provider().expect("a clock");
        let before = found.seek_count();
        assert_eq!(before, 1);
        found.seek(found.now() + 0.001);
        found.set_rate(0.5);
        found.pause();
        assert_eq!(found.seek_count(), before + 1);
    }

    /// A clock whose `Drop` uses the registry, and notes what it found there.
    struct LooksOnDrop {
        found_on_drop: Rc<Cell<Option<f64>>>,
        dropped: Rc<Cell<bool>>,
    }

    impl ClockProvider for LooksOnDrop {
        fn now(&self) -> f64 {
            -1.0
        }

        fn time_at_frame(&self, _timestamp_ms: f64) -> f64 {
            -1.0
        }

        fn state(&self) -> TimelineState {
            TimelineState::NotStarted
        }

        fn rate(&self) -> f64 {
            1.0
        }

        fn pause(&self) {}

        fn resume(&self) {}

        fn seek(&self, _seconds: f64) {}

        fn set_rate(&self, _rate: f64) {}
    }

    impl Drop for LooksOnDrop {
        fn drop(&mut self) {
            self.found_on_drop.set(clock_provider().map(|clock| clock.now()));
            // Registering and unregistering from a Drop must not panic either.
            let current = clock_provider();
            unregister_clock_provider();
            if let Some(current) = current {
                register_clock_provider(current);
            }
            let _ = audio_provider();
            self.dropped.set(true);
        }
    }

    fn looks_on_drop() -> (Rc<dyn ClockProvider>, Rc<Cell<Option<f64>>>, Rc<Cell<bool>>) {
        let found = Rc::new(Cell::new(None));
        let dropped = Rc::new(Cell::new(false));
        let clock = Rc::new(LooksOnDrop { found_on_drop: found.clone(), dropped: dropped.clone() });
        (clock, found, dropped)
    }

    #[test]
    fn a_replaced_clock_is_dropped_after_the_registry_is_released_and_sees_its_successor() {
        let _unregister = Unregister;
        let (old, found, dropped) = looks_on_drop();
        register_clock_provider(old);
        let next = Rc::new(HandClock::default());
        next.time.set(7.0);
        register_clock_provider(next);
        assert!(dropped.get());
        assert_eq!(found.get(), Some(7.0));
        assert_eq!(clock_provider().expect("the successor").now(), 7.0);
    }

    #[test]
    fn an_unregistered_clock_is_dropped_after_the_registry_is_released_and_sees_nothing() {
        let _unregister = Unregister;
        let (old, found, dropped) = looks_on_drop();
        found.set(Some(0.0));
        register_clock_provider(old);
        unregister_clock_provider();
        assert!(dropped.get());
        assert_eq!(found.get(), None);
        assert!(clock_provider().is_none());
    }

    /// Sound whose `Drop` replaces the registered sound provider.
    struct ReplacesOnDrop {
        dropped: Rc<Cell<bool>>,
    }

    impl AudioProvider for ReplacesOnDrop {
        fn play(&self, _name: &str, _at: f64) -> Option<SoundId> {
            None
        }

        fn stop(&self, _sound: SoundId, _at: f64) {}

        fn analysis(&self, _at: f64, _request: &AnalysisRequest) -> Option<AudioAnalysis> {
            None
        }
    }

    impl Drop for ReplacesOnDrop {
        fn drop(&mut self) {
            let _ = audio_provider();
            register_audio_provider(Rc::new(OneSound::default()));
            self.dropped.set(true);
        }
    }

    #[test]
    fn a_replaced_or_unregistered_sound_provider_may_use_the_registry_from_its_drop() {
        let _unregister = Unregister;
        let dropped = Rc::new(Cell::new(false));
        register_audio_provider(Rc::new(ReplacesOnDrop { dropped: dropped.clone() }));
        register_audio_provider(Rc::new(OneSound::default()));
        assert!(dropped.get());
        let again = Rc::new(Cell::new(false));
        register_audio_provider(Rc::new(ReplacesOnDrop { dropped: again.clone() }));
        unregister_audio_provider();
        assert!(again.get());
        // Its Drop registered a provider after the removal; that one stands.
        assert!(audio_provider().is_some());
    }

    /// A clock whose methods use the registry: `seek` hands the timeline over to another clock.
    struct HandsOver {
        next: RefCell<Option<Rc<dyn ClockProvider>>>,
    }

    impl ClockProvider for HandsOver {
        fn now(&self) -> f64 {
            clock_provider().map_or(f64::NAN, |clock| if std::ptr::eq(Rc::as_ptr(&clock) as *const u8, self as *const Self as *const u8) { 1.0 } else { 2.0 })
        }

        fn time_at_frame(&self, _timestamp_ms: f64) -> f64 {
            self.now()
        }

        fn state(&self) -> TimelineState {
            let _ = audio_provider();
            TimelineState::Running
        }

        fn rate(&self) -> f64 {
            1.0
        }

        fn pause(&self) {
            unregister_clock_provider();
        }

        fn resume(&self) {}

        fn seek(&self, _seconds: f64) {
            if let Some(next) = self.next.borrow_mut().take() {
                register_clock_provider(next);
            }
        }

        fn set_rate(&self, _rate: f64) {}
    }

    #[test]
    fn a_provider_method_may_register_unregister_and_look_up() {
        let _unregister = Unregister;
        let next = Rc::new(HandClock::default());
        next.time.set(5.0);
        let first = Rc::new(HandsOver { next: RefCell::new(Some(next)) });
        register_clock_provider(first.clone());
        let found = clock_provider().expect("a clock");
        assert_eq!(found.now(), 1.0);
        assert_eq!(found.state(), TimelineState::Running);
        found.seek(3.0);
        assert_eq!(found.now(), 2.0);
        assert_eq!(clock_provider().expect("the next clock").now(), 5.0);
        register_clock_provider(first);
        found.pause();
        assert!(clock_provider().is_none());
    }

    #[test]
    fn a_provider_whose_drop_uses_the_registry_does_not_panic_when_its_thread_ends() {
        let outcome = std::thread::spawn(|| {
            let (clock, _found, _dropped) = looks_on_drop();
            register_clock_provider(clock);
            register_audio_provider(Rc::new(ReplacesOnDrop { dropped: Rc::new(Cell::new(false)) }));
        })
        .join();
        assert!(outcome.is_ok());
    }

    #[test]
    fn the_defaults_are_nothing_started_and_nothing_asked() {
        assert_eq!(TimelineState::default(), TimelineState::NotStarted);
        let request = AnalysisRequest::default();
        assert_eq!(request.source, None);
        assert_eq!((request.waveform_samples, request.spectrum_bands), (0, 0));
        let analysis = AudioAnalysis::default();
        assert!(analysis.waveform.is_empty() && analysis.spectrum.is_empty() && !analysis.beat);
    }
}
