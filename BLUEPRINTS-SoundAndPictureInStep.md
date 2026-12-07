# CodeBrix.WebPlatform Blueprints: Sound and picture in step

These recipes keep pictures and sound in step through the platform's shared
timeline, from the SoundAndPicture sample, where a WebGPU picture and the
CodeBrix.WebPlatform.Audio engine move together without either library
naming the other. They begin with the one decision an application makes:
one audio engine made at start-up, which registers itself as the timeline's
clock and sound provider, and one canvas clock made the timeline's
controller, so a transport's pause, seek and speed move the picture and the
music together. The engine is ticked from the application's own frame loop,
and the page says plainly when the browser has not let audio start yet.

The middle recipes place sound on the timeline: a music track opened as a
stream whose track time is the timeline's time, its byte requests answered
by the generated ranged functions, short sounds loaded once under the names
the pages use, sounds cued at named points of a clock, and a sound queued
before any clock has run. Then the pictures that follow the sound: two
canvases sharing one clock and seeing a point crossed in the same frame, a
visualizer drawn from the sound's analysis at the frame's own time, and a
scene's camera and moving source handed to the engine every frame. The last
recipes check that it all holds: the same picture with no engine at all, a
live read-out of the timeline, and the registry of providers inspected from
a self-test.

Reach for this file when a picture must follow the music, a transport must
move both, or sound and picture drift apart. The CodeBrix.WebPlatform.WebGpu
and CodeBrix.WebPlatform.Audio repositories have blueprints of their own for
the drawing and the sound themselves.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Make one audio engine at start-up and make the page's canvas clock the timeline's controller](#make-one-audio-engine-at-start-up-and-make-the-pages-canvas-clock-the-timelines-controller)
- [Drive the audio engine from the application's own frame loop and keep its events](#drive-the-audio-engine-from-the-applications-own-frame-loop-and-keep-its-events)
- [Show that audio has not started and offer a button that starts it](#show-that-audio-has-not-started-and-offer-a-button-that-starts-it)
- [Build a transport that moves picture and sound together](#build-a-transport-that-moves-picture-and-sound-together)
- [Open a music track as a stream placed on the timeline](#open-a-music-track-as-a-stream-placed-on-the-timeline)
- [Answer an audio stream's byte requests with the generated ranged functions](#answer-an-audio-streams-byte-requests-with-the-generated-ranged-functions)
- [Load short sounds once and register them under the names the pages use](#load-short-sounds-once-and-register-them-under-the-names-the-pages-use)
- [Cue a sound at every named point of a clock that follows the timeline](#cue-a-sound-at-every-named-point-of-a-clock-that-follows-the-timeline)
- [Queue a sound of the application's own samples before any clock has run](#queue-a-sound-of-the-applications-own-samples-before-any-clock-has-run)
- [Share one clock between two canvases and react to a point in the frame that crosses it](#share-one-clock-between-two-canvases-and-react-to-a-point-in-the-frame-that-crosses-it)
- [Draw a visualizer from the sound's analysis on the canvas frame](#draw-a-visualizer-from-the-sounds-analysis-on-the-canvas-frame)
- [Hand the scene's camera and a moving source to the audio engine every frame](#hand-the-scenes-camera-and-a-moving-source-to-the-audio-engine-every-frame)
- [Run the same picture with no audio engine and check that nothing breaks](#run-the-same-picture-with-no-audio-engine-and-check-that-nothing-breaks)
- [Read out the frame's timeline, the clock and the engine](#read-out-the-frames-timeline-the-clock-and-the-engine)
- [Check what the shared timeline's registry holds](#check-what-the-shared-timelines-registry-holds)

## Related blueprints

- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - deciding at start-up whether the page gets an audio engine
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the frame-counter signal and the data shared between a layer and its page
- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - the seekable file actions the music stream reads from
- [BLUEPRINTS-GpuInContentPages.md](BLUEPRINTS-GpuInContentPages.md) - the canvases, layers and scenes these recipes draw with
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the Content-Security-Policy that WebGPU and Web Audio need nothing beyond
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - a sound streamed from its start without ranges, an offset between sound and picture the visitor sets, and stopping sounds cued at a clock's points

---

## One engine and one controlling clock

### Make one audio engine at start-up and make the page's canvas clock the timeline's controller

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/main.rs`
(makes its one engine in a `use_hook`)

**When you want this.** The page draws with WebGPU and plays sound, and the
picture and the sound must keep time with each other - including through
pause, seek and speed changes - without the graphics code naming the audio
crate or the audio crate naming the graphics crates.

**The shape.** The two libraries meet only in the platform's shared timeline.
Making the `AudioEngine` registers it there as the clock provider and the
sound provider (no user action is needed to MAKE it; audio itself starts at
the first click, tap or key). Every `CanvasClock` looks the providers up
each frame. The application's one choice is which clock CONTROLS the
timeline: here the one canvas clock every canvas of the application draws
with, so its pause, resume, seek and speed are forwarded to the engine.
Every other clock the application makes follows.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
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
```

**Watch for.**
- ONE engine per page and ONE controlling clock; the newest clock made the
  controller wins, and the previous one follows from its next frame without a
  jump.
- Taking control hands the timeline only what differs: a clock that has not
  run yet ADOPTS the timeline's time, so a sound the application queued in
  its set-up (here, for the self-test, before any canvas drew) is not lost
  to a seek. The self-test checks that the seek count stays at 1.
- `AudioEngine::new` can fail (a browser with no audio); keep the pictures
  running on frame time and say so.

**See also.** CodeBrix.WebPlatform.WebGpu AGENT-README, THE SHARED TIMELINE
(THE CONTROLLER); the CodeBrix.WebPlatform.Audio AGENT-README, THE FRONTEND SIDE;
AGENT-README.txt, `codebrix_webplatform::timeline`.

### Drive the audio engine from the application's own frame loop and keep its events

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo`.

**When you want this.** The engine must be updated once per animation frame,
early - before the canvases ask for the frame's time - and the page wants to
show and log what the engine reports.

**The shape.** One async loop, spawned once, awaits the next animation frame,
calls `engine.tick` with the frame's timestamp, takes its events, keeps a
short text history in a signal and a full log (with the timeline time each
was seen at) for the self-test, and bumps the frame counter every page
component reads.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
    /// The frame loop: every animation frame, the engine's tick, its events, then the pages. Runs for as long as
    /// the application does.
    pub async fn run_frames(self) {
        let mut site = self;
        loop {
            let timestamp = web::next_frame().await;
            selftest::note_frame(timestamp);
            if let Some(engine) = site.engine.as_ref() {
                engine.tick(timestamp);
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
```

**Watch for.**
- Update the engine from ONE loop only: the application's own (as here) or
  the engine's `run_frame_loop()`, never both - two loops update it twice a
  frame.
- `engine.tick(timestamp_ms)` is the call for an application's own loop
  (the CodeBrix.WebPlatform.Audio AGENT-README): it is `update` skipped when
  the engine is busy (a call from inside one of its own callbacks, where
  `update` would panic) or closed, so the loop never has to know which.
- The timestamp is the animation frame's (the `performance.now()` scale).

**See also.** "Redraw a component every frame from a frame-counter signal" in
BLUEPRINTS-StateAndDataFlow.md.

### Show that audio has not started and offer a button that starts it

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo`.

**When you want this.** Browsers let a page make sound only after a user
action. Until then the pictures should already animate, and the page should
say why there is no sound and offer an obvious way to start it.

**The shape.** Before the first click the engine runs the timeline on frame
time, so the pictures move. The layout reads `engine.audio_started()` every
frame: while it is false it shows a highlighted line and a "Start the sound"
button whose handler calls `engine.start()`. Any click, tap or key anywhere
on the page starts it too, and the timeline carries on from the same value
without a jump.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
    let audio = match site.engine.as_ref() {
        None => "no audio engine on this page (graphics only)".to_string(),
        Some(engine) if !engine.audio_started() => "audio has NOT started yet - the picture runs on frame time; click anywhere (or the button) to start the sound".to_string(),
        Some(engine) => format!("audio {:?}, rate {:.2}", engine.status(), engine.rate()),
    };
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
    let not_started = site.engine.as_ref().is_some_and(|e| !e.audio_started());
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
                div { class: "mx-auto flex max-w-5xl flex-wrap items-center gap-x-6 gap-y-1 px-4 pb-3",
                    span { id: "clock-time", class: READOUT, "clock {time}" }
                    span { id: "audio-state", class: if not_started { "text-xs font-semibold text-amber-300" } else { READOUT }, "{audio}" }
                    span { class: READOUT, "{sounds}" }
                    if not_started {
                        button {
                            id: "start-audio",
                            class: BUTTON,
                            onclick: move |_| {
                                if let Some(engine) = start.as_ref() {
                                    engine.start();
                                }
                            },
                            "Start the sound"
                        }
                    }
                }
```

**Watch for.**
- A one-off sound queued for a time that has passed when audio finally
  starts is dropped (a `SoundDropped` event, the late-start policy); loops and
  streams placed on the timeline begin in position.
- The self-test checks this state through the DOM (`audio-state` must say
  "NOT started"), which is why the read-out has an `id`.

**See also.** The CodeBrix.WebPlatform.Audio AGENT-README, Starting the audio.

### Build a transport that moves picture and sound together

**When you want this.** The user pauses, resumes, jumps, seeks to a typed time
and changes the speed, and the music and every picture must move together -
the music's pitch following the speed.

**The shape.** The buttons call the CONTROLLING canvas clock - `toggle`,
`seek`, `set_speed` - and the clock forwards each to the engine's timeline.
The music's track time is the timeline's time, so it moves too. The layout
reads `is_paused`, `speed` and `elapsed` from the clock every frame (it reads
the frame counter) to label the buttons and highlight the current speed. Each
closure takes its own clone of the clock handle.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
/// The speeds the transport offers.
const SPEEDS: [f64; 6] = [0.5, 0.75, 1.0, 1.25, 1.5, 2.0];

/// The layout around every page.
#[component]
pub fn SiteLayout() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    let clock = site.clock.clone();
    let mut typed = use_signal(|| "1:10".to_string());
    let paused = clock.is_paused();
    let speed = clock.speed();
    let time = clock_text(clock.elapsed());
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
                div { class: "mx-auto flex max-w-5xl flex-wrap items-center gap-2 px-4 pb-2",
                    button { id: "transport-toggle", class: BUTTON, onclick: move |_| { c1.toggle(); }, if paused { "Resume" } else { "Pause" } }
                    button { id: "transport-back", class: BUTTON_QUIET, onclick: move |_| c2.seek((c2.elapsed() - 10.0).max(0.0)), "-10 s" }
                    button { id: "transport-forward", class: BUTTON_QUIET, onclick: move |_| c3.seek(c3.elapsed() + 10.0), "+10 s" }
                    button { id: "transport-start", class: BUTTON_QUIET, onclick: move |_| c4.seek(0.0), "To 0:00" }
                    input { class: "w-20 rounded border border-white/20 bg-slate-950 px-2 py-1 font-mono text-sm", value: "{typed}", oninput: move |e| typed.set(e.value()) }
                    button {
                        id: "transport-seek",
                        class: BUTTON_QUIET,
                        onclick: move |_| {
                            if let Some(t) = parse_time(&typed()) {
                                c5.seek(t.max(0.0));
                            }
                        },
                        "Seek"
                    }
                    span { class: "ml-2 text-xs text-slate-400", "speed" }
                    for s in SPEEDS {
                        button {
                            class: if (speed - s).abs() < 1e-9 { BUTTON } else { BUTTON_QUIET },
                            onclick: {
                                let clock = clock.clone();
                                move |_| clock.set_speed(s)
                            },
                            "{s}x"
                        }
                    }
```

**Watch for.**
- The controlling clock's own speed is the timeline's rate and is NOT applied
  a second time; at 0.5x the music sounds an octave lower and at 2x an octave
  higher (MAINTAINER-README.txt, WHAT ONLY EYES AND EARS CAN JUDGE).
- After the controller's own seek, the next frame shows exactly the sought
  time.
- Clone the clock once per closure (`c1` ... `c5`): each `move` closure owns
  its handle.

**See also.** "Format and parse times as m:ss.mmm" in
BLUEPRINTS-ComponentsAndForms.md; CodeBrix.WebPlatform.WebGpu
AGENT-README, THE SHARED TIMELINE.

## Sound placed on the timeline

### Open a music track as a stream placed on the timeline

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo`.

**When you want this.** A long track should play in step with the pictures:
its position must BE the timeline's time, before the first click (when
nothing can sound yet), after the audio starts, and through every seek -
including past its end and back.

**The shape.** Open an Ogg/Vorbis stream with `StreamFile::Seekable` and
`StreamOptions { start: TrackStart::At(0.0), .. }`, in a group, and spawn its
request loop. Placed at timeline 0, its track time is the timeline's time:
the engine moves it into position when audio starts and with every seek. The
shared state opens it at start-up and can close it and open a new one.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/sounds.rs
/// Opens the music track as a stream placed on the timeline so that the track's time IS the timeline's time (it
/// begins at timeline 0; opened later, or started by the first click after the timeline ran on frame time, it joins
/// in position), moving with every seek of the timeline (back into the track after a seek past its end too), and
/// starts its request loop.
pub fn open_music(engine: &AudioEngine) -> Result<OggStream, String> {
    open_on_timeline(engine, MUSIC, 0.8)
}

/// Opens the music track as a stream named `name` at `volume`, placed on the timeline (its track time is the
/// timeline's time) and following the timeline's seeks, and starts its request loop.
pub fn open_on_timeline(engine: &AudioEngine, name: &str, volume: f32) -> Result<OggStream, String> {
    let options = StreamOptions { start: TrackStart::At(0.0), volume, ..StreamOptions::in_group(MUSIC) };
    let stream = engine.open_stream(name, StreamFile::Seekable { size: None }, options).map_err(|e| e.to_string())?;
    spawn_local(serve(stream.clone(), "music.ogg".to_string()));
    Ok(stream)
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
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
```

**Watch for.**
- `size: None`: the stream learns the file's size from the first ranged
  answer.
- A stream that played to its end keeps waiting, because a seek back asks
  for more; close it (`close()`) when it is no longer wanted, as `set_music`
  does with the old one.
- The application does nothing more for the track to follow the timeline:
  the self-test checks it follows a seek past its end and back.

**See also.** "Answer an audio stream's byte requests with the generated
ranged functions"; the CodeBrix.WebPlatform.Audio AGENT-README, Streams.

### Answer an audio stream's byte requests with the generated ranged functions

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/demo.rs`;
the CodeBrix.WebPlatform.Audio AGENT-README shows the same loop.

**When you want this.** The audio engine never fetches anything itself: an
`OggStream` asks for byte ranges (to find positions, to read on) and for
downloads from an offset, and the application answers from its backend.

**The shape.** A loop over `stream.next_requests().await`: `FetchRange` is
answered inline with the generated `track_range` (the crate's byte range
converted to the client's with a three-arm match) and handed back with
`provide_range` - bytes, where they start, the whole size and the entity
tag - or `range_failed`; `StreamFrom` starts a download in a task of its own
with `track_stream_from`, checks the answer's entity tag with
`stream_answered`, then `pump`s the body in; `Cancel` needs nothing. The
loop ends only when the stream is stopped or closed.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/sounds.rs
use codebrix_audio::browser::{spawn_local, AudioEngine, OggStream, SoundOptions, StreamFile, StreamOptions, StreamRequest};
use codebrix_audio::playback::SoundLoop;
use codebrix_audio::seek::ByteRange as AudioRange;
use codebrix_audio::spatial::SpatialOptions;
use codebrix_audio::track::TrackStart;
use codebrix_webplatform::api::client::ByteRange;
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/sounds.rs
/// The crate's byte range as the platform client's (the same three shapes).
fn client_range(range: AudioRange) -> ByteRange {
    match range {
        AudioRange::From { start } => ByteRange::From { start },
        AudioRange::Span { start, length } => ByteRange::Span { start, length },
        AudioRange::Last { length } => ByteRange::Last { length },
    }
}

/// The request loop of a stream: every request it makes is answered from the backend's track action until the stream
/// is stopped or closed (a stream that has played to its end keeps waiting: a seek back asks for more). Each download
/// runs in a task of its own.
async fn serve(stream: OggStream, file: String) {
    while let Some(requests) = stream.next_requests().await {
        for request in requests {
            match request {
                StreamRequest::FetchRange { id, range } => match tracks::track_range(&file, client_range(range)).await {
                    Ok(part) => stream.provide_range(id, part.start, &part.bytes, part.total_size, part.etag.as_deref()),
                    Err(error) => stream.range_failed(id, &error.message()),
                },
                StreamRequest::StreamFrom { id, offset } => {
                    let (stream, file) = (stream.clone(), file.clone());
                    spawn_local(async move {
                        match tracks::track_stream_from(&file, offset).await {
                            // The answer's entity tag first: a file replaced on the server since the stream's earlier
                            // answers is noticed (false: this download is not wanted).
                            Ok(mut body) if stream.stream_answered(id, body.etag()) => {
                                if let Err(error) = stream.pump(id, async || body.next().await).await {
                                    web::console_log(&format!("a download of {file} broke off: {}", error.message()));
                                }
                            }
                            Ok(_) => {}
                            Err(error) => {
                                web::console_log(&format!("a download of {file} failed: {}", error.message()));
                                stream.end_of_bytes(id);
                            }
                        }
                    });
                }
                // The pump sees that the download is no longer wanted and stops by itself.
                StreamRequest::Cancel { .. } => {}
            }
        }
    }
}
```

**Watch for.**
- Pass the part's entity tag: a new tag in an answer means the file changed
  between two reads, and the stream fails rather than mixing two files.
- A seekable file is read in bounded parts (`FetchRange` with spans) one at a
  time; `StreamFrom` is asked for only for a file served without `CanSeek`
  (answer it with `<name>_stream`) or a stream told to read open-ended.
- `end_of_bytes(id)` says one download's bytes are all in; it is not a stop.

**See also.** "Serve a long file in parts from a [WireFile(CanSeek = true)]
action" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md; the
CodeBrix.WebPlatform.Audio AGENT-README, Streams and A SEEKABLE FILE IS
READ IN BOUNDED PARTS.

### Load short sounds once and register them under the names the pages use

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo`.

**When you want this.** The pages start short sounds by name - from cues at
named points of a clock, or directly - so each file must be fetched and
decoded once and registered with its playback options.

**The shape.** Name constants for every sound and group. A table of (name,
file, options): `SoundOptions::in_group` for the group, a volume for one,
`looping: SoundLoop::Whole` and `spatial: Some(SpatialOptions::default())`
for the positioned loop. Each file is fetched with the generated
`effect_bytes`, turned into text on error with `e.message()`, and decoded
and registered with `engine.load_sound(name, &bytes, options).await`. A sound
already registered is skipped. The result is stored in a signal the layout
shows.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/sounds.rs
/// The ball's sound when it hits the floor.
pub const HIT: &str = "hit";
/// The sound of a shape appearing on the beat grid.
pub const CHIME: &str = "chime";
/// A short click (the self-test's cue sound).
pub const TICK: &str = "tick";
/// The moving source's sound (a seamless loop, mono, positioned).
pub const HUM: &str = "hum";
/// The stream's name (also the analysis source of the music alone).
pub const MUSIC: &str = "music";
/// The group the effects play in.
pub const EFFECTS_GROUP: &str = "effects";

/// Fetches the short sounds from the backend (the generated `effect_bytes`) and registers each with the engine under
/// its name. Ok with how many were loaded; Err with what failed.
pub async fn load_effects(engine: &AudioEngine) -> Result<usize, String> {
    let sounds: [(&str, &str, SoundOptions); 4] = [
        (HIT, "hit.flac", SoundOptions::in_group(EFFECTS_GROUP)),
        (CHIME, "chime.flac", SoundOptions { volume: 0.6, ..SoundOptions::in_group(EFFECTS_GROUP) }),
        (TICK, "tick.flac", SoundOptions::in_group(EFFECTS_GROUP)),
        (HUM, "hum.flac", SoundOptions { looping: SoundLoop::Whole, spatial: Some(SpatialOptions::default()), ..SoundOptions::in_group(EFFECTS_GROUP) }),
    ];
    let mut loaded = 0;
    for (name, file, options) in sounds {
        if engine.sound_info(name).is_some() {
            loaded += 1;
            continue;
        }
        let bytes = effects::effect_bytes(file).await.map_err(|e| format!("{file}: {}", e.message()))?;
        engine.load_sound(name, &bytes, options).await.map_err(|e| format!("{file}: {e}"))?;
        loaded += 1;
    }
    Ok(loaded)
}
```

**Watch for.**
- Use FLAC for effects (exact length, decoded by every current browser) and
  MONO files for positioned sounds: the panner places one point.
- The names given here are the names a canvas clock's cues use
  (`play_sound_at_point(point, HIT)`): the sound provider plays the sound the
  APPLICATION named so.

**See also.** "Cue a sound at every named point of a clock that follows the
timeline".

### Cue a sound at every named point of a clock that follows the timeline

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo` (its
animation frontend uses named points, without sound)

**When you want this.** Events in the picture (a ball hitting the floor, a
shape appearing) must be heard exactly when they are seen, and a seek must
behave sensibly: a seek back plays the events again as the picture runs over
them, a seek forward plays none of the points it jumps over.

**The shape.** The page makes a clock of its own (with `use_hook`), defines a
named point for every event with `define_point(name, seconds)` and cues a
sound at each with `play_sound_at_point(name, sound)`. The clock asks the
registered sound provider - the engine - to start the sound at the point's
exact timeline time, a little ahead. The page's clock is not the controller,
so it FOLLOWS the timeline: it starts at 0 when the page opens and moves with
the transport.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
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
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
    let clock = use_hook(hits_clock);
```

**Watch for.**
- Each sound is started once per reaching of its point, however many
  canvases share the clock.
- SOUNDS ALREADY PLAYING ARE NEVER STOPPED BY A SEEK; a sound asked for ahead
  of a point that a seek back leaves unreached is stopped before it begins
  and asked for again (the self-test measures this).
- With no sound provider registered the cues do nothing, and nothing breaks
  (the graphics-only page reuses `add_hit_points` to show it).
- Remove a point and its cues with `remove_sound_cues(name)` and
  `remove_point(name)` when they are temporary (the self-test does).

**See also.** CodeBrix.WebPlatform.WebGpu AGENT-README, NAMED POINTS IN TIME
and SOUNDS AT NAMED POINTS.

### Queue a sound of the application's own samples before any clock has run

**When you want this.** An application plays a sound in its set-up - before
any canvas has drawn a frame - and that sound must not be lost when a clock
later takes control of the timeline. (The sample does this only for its
self-test, as such an application would.)

**The shape.** Make the samples in code, wrap them in a `SampleBlock` (rate
and one vector per channel), register them with `engine.add_samples(name,
block, options)`, and `play_with` them at a timeline time a little ahead.
Keep the id and time to check it later.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/mod.rs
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
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
        if let Some(engine) = engine.as_ref() {
            if selftest::requested() {
                selftest::queue_early_sound(engine);
            }
        }
```

**Watch for.**
- If the first click comes after the sound's time, the late-start policy
  drops it (a `SoundDropped` event) - the self-test accepts either "playing"
  or "dropped" in the click run, and requires "playing" when audio starts by
  itself.

## Pictures that follow the sound

### Share one clock between two canvases and react to a point in the frame that crosses it

**When you want this.** Two canvases show the same moment from different
views, and each layer wants to know the frame in which an event happens (to
flash, to count, to log).

**The shape.** The page passes the same `CanvasClock` to both canvases as a
prop. Each layer reads `frame.point_crossed(name)` in its read step: it is
true in the ONE frame whose step reaches the point, in every layer the same
frame. The layers record the crossings in a shared list the page shows.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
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
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
        Pictures {
            div { class: "mt-4 grid gap-4 md:grid-cols-2",
                HitsCanvas { clock: clock.clone(), crossings: ball.clone(), grid: false }
                HitsCanvas { clock: clock.clone(), crossings: grid.clone(), grid: true }
            }
        }
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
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
```

**Watch for.**
- A pause crosses nothing; a seek forward over a point crosses it; a seek
  back crosses nothing.
- A name that is not defined gives false; check `frame.points.contains(name)`
  where a misspelt name must not pass silently.
- A prop holding `Rc<RefCell<..>>` needs `PartialEq`; the sample compares by
  pointer (see "Share mutable data between a layer and its page" in
  BLUEPRINTS-StateAndDataFlow.md).

### Draw a visualizer from the sound's analysis on the canvas frame

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/selftest/checks_sync.rs`
(reads the engine's analysis)

**When you want this.** A layer should draw the music - spectrum bars, a
waveform, a pulse on every beat - in step with what is heard, without
knowing anything about the audio crate.

**The shape.** The layer keeps an `AnalysisRequest` (how many spectrum bands
and waveform samples) and, in its read step, asks `frame.audio_analysis(&request)`.
The answer is the registered sound provider's analysis at THIS frame's
timeline time: time, waveform, spectrum, loudness, beat. It is `None` when
no provider is registered or there is nothing for that time, and the layer
draws flat bars then. A seek back puts the last beat in the future, so the
layer forgets it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/visualizer.rs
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
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/visualizer.rs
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
```

**Watch for.**
- Ask in the read step, before the batch is opened (see "Draw every picture
  as a scene through one SpriteBatch layer" in
  BLUEPRINTS-GpuInContentPages.md).
- `AnalysisRequest { .., ..AnalysisRequest::default() }`: build the struct
  with the default so a later field does not break the code.
- The self-test checks that the analysis read through the frame equals the
  engine's own for the same timeline time.

**See also.** CodeBrix.WebPlatform.WebGpu AGENT-README, SOUND ANALYSIS FOR A
LAYER.

### Hand the scene's camera and a moving source to the audio engine every frame

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/pages/positional.rs`

**When you want this.** A sound should come from an object in the scene and
be heard from where the camera is: from the right when the object is right of
the camera, louder when near, turning as the camera turns.

**The shape.** The scene's state (camera position, yaw, source position) lives
in an `Rc<RefCell<World>>` shared by the layer, which draws it and moves the
source for the frame's time, and by a component that knows the engine. That
component runs a per-frame `use_future` loop: once the sounds are loaded it
starts the looping mono sound with `play_with(.., PlayOptions { position, .. })`,
then every frame hands the camera to the engine as the listener
(`set_listener(Listener::looking_at(..))`) and the source's position to the
playing sound (`set_sound_position`). `use_drop` stops the sound with a short
fade when the view goes. Neither library knows the other: the application is
the only place that knows both the scene and the engine.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/positional.rs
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
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/positional.rs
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
```

**Watch for.**
- The audio crate's axes: metres, right-handed, +X right, +Y up, -Z forward;
  a 3D camera's position, forward and up fit unchanged.
- Call the position setters every frame for a moving source: the engine
  glides to each new position over one frame.
- Count refusals (`is_err()`) rather than ignoring them; the self-test reads
  the counts.
- Use a mono file for a positioned sound.

**See also.** The CodeBrix.WebPlatform.Audio AGENT-README, Positional.

## Checking that it holds

### Run the same picture with no audio engine and check that nothing breaks

**When you want this.** The graphics code must work in an application with
no sound library at all - and you want to prove it, not assume it.

**The shape.** Opened directly, the graphics-only page makes the application
start with no engine, so nothing is registered with the shared timeline. The
page then gives the application's own clock the same cued points as the hits
page; with no sound provider the cues do nothing. Reached from inside the
application (an engine already made), it uses a fresh clock without cues, so
no hit sounds on other pages later, and it offers the full page load. The
layer records whether its frame had a timeline and an analysis, and the page
shows what the registry holds through `timeline::clock_provider()` and
`timeline::audio_provider()`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/graphics_only.rs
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
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/graphics_only.rs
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
```

**Watch for.**
- With nothing registered, the clock runs on frame time exactly as in an
  application without sound, `frame.timeline` is `None` and
  `frame.audio_analysis(..)` is `None`.
- The page's own self-test (with `?selftest`) checks every one of those, and
  that pause, seek and speed still work on frame time.

**See also.** "Decide at start-up, from the address, whether the page gets
an audio engine" in BLUEPRINTS-AppStructureAndStartup.md.

### Read out the frame's timeline, the clock and the engine

**When you want this.** While developing (and for the person checking the
page by ear), the page should show what the timeline, the clock, the engine
and the music report, live.

**The shape.** A panel component reads the frame counter, then formats
`clock.timeline()` (time, state, following, controlling - `None` while no
clock provider is registered), the clock's own numbers, the engine's
(`now`, `status`, `rate`, `seek_count`, `output_delay`) and the stream's
(`state`, `position`), and the last engine events. Each line has an `id` so
a driver can read it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/timeline.rs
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
```

**See also.** "Redraw a component every frame from a frame-counter signal" in
BLUEPRINTS-StateAndDataFlow.md.

### Check what the shared timeline's registry holds

**When you want this.** A test (or a diagnostic read-out) must confirm that
the engine registered itself, that a second engine replaces it, and that
dropping an engine unregisters both providers - and then restore the state.

**The shape.** Look the providers up with `timeline::clock_provider()` and
`timeline::audio_provider()` (each `Option<Rc<dyn ..>>`), compare them by
pointer, and compare the clock provider's `now()` and `seek_count()` with
the engine's own. To test replacement, make a second engine (not started on
the first action, with its own frame loop handle), then drop both and check
that both lookups are `None`; finally register the saved providers again.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
fn same_rc<T: ?Sized>(a: &Rc<T>, b: &Rc<T>) -> bool {
    Rc::as_ptr(a) as *const () == Rc::as_ptr(b) as *const ()
}

/// The engine made at start-up registered itself as the platform's clock and sound providers.
pub fn providers(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let clock = timeline::clock_provider();
    let audio = timeline::audio_provider();
    let (Some(clock), Some(_)) = (clock, audio) else {
        return Err(format!("registered: clock provider {}, sound provider {}", timeline::clock_provider().is_some(), timeline::audio_provider().is_some()));
    };
    let (a, b) = (clock.now(), engine.now());
    let counts = (clock.seek_count(), engine.seek_count());
    verdict(
        (a - b).abs() < 0.002 && counts.0 == counts.1 && counts.0 >= 1,
        format!("both registered; the clock provider's now() {a:.4} s and the engine's {b:.4} s; seek count {} (provider) / {} (engine), reported from 1", counts.0, counts.1),
    )
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
pub async fn drop_engine(ctx: &Ctx) -> Outcome {
    let saved_clock = timeline::clock_provider();
    let saved_audio = timeline::audio_provider();
    let (Some(saved_clock), Some(saved_audio)) = (saved_clock, saved_audio) else {
        return Err("nothing registered before the check".to_string());
    };
    let mut details = Vec::new();
    let mut problems = Vec::new();
    let second = AudioEngine::new(EngineOptions { start_on_first_action: false, ..EngineOptions::default() }).map_err(|e| e.to_string())?;
    let loop_handle = second.run_frame_loop();
    let replaced = timeline::clock_provider().is_some_and(|c| !same_rc(&c, &saved_clock)) && timeline::audio_provider().is_some_and(|a| !same_rc(&a, &saved_audio));
    frames(30).await;
    let following_second = ctx.probes.c1.last.borrow().as_ref().and_then(|f| f.timeline).map(|t| (t.state, t.controlling));
    details.push(format!("a second engine registered itself in place of the first: {replaced}; the controlling clock's timeline then {following_second:?} (the second engine's audio is not started)"));
    ctx.probes.c1.start();
    ctx.probes.f1.start();
    web::sleep_ms(500.0).await;
    drop(loop_handle);
    drop(second);
    let gone = timeline::clock_provider().is_none() && timeline::audio_provider().is_none();
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/selftest/checks.rs
    // The first engine's providers back (the self-test's recording provider among them).
    let seeks = ctx.engine.seek_count();
    timeline::register_clock_provider(saved_clock);
    timeline::register_audio_provider(saved_audio);
```

**Watch for.**
- `same_rc` compares the data pointers of two `Rc<dyn Trait>` values as thin
  pointers.
- A provider that reports its moves returns a `seek_count()` of at least 1
  from its creation; 0 means "not reported".
- When a provider is registered again, the controlling clock hands the
  timeline only what differs; the check reports whether that moved the
  timeline.
