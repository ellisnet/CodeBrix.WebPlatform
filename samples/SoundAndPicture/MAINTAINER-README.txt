================================================================================
MAINTAINER-README: the SoundAndPicture sample (CodeBrix.WebPlatform)
For people (and AI coding agents) changing the sample under
samples/SoundAndPicture
================================================================================

The libraries of this repository (src/, libs/, tests/, tools/ and the NuGet
packages) have their own maintainer file, MAINTAINER-README.txt at the
repository root. This file is about this sample only. How the platform's
shared timeline works is in AGENT-README.txt at the repository root (the
`timeline` module of the shared crate); how the graphics and the sound work is
in the AGENT-README.txt of the CodeBrix.WebPlatform.WebGpu packages and of the
CodeBrix.WebPlatform.Audio package.


PURPOSE AND SCOPE
=================
SoundAndPicture is the application that uses the platform's GRAPHICS packages
(CodeBrix.WebPlatform.WebGpu and CodeBrix.WebPlatform.WebGpu.Graphics) and its
SOUND package (CodeBrix.WebPlatform.Audio) TOGETHER. The two know nothing of
each other: they meet only in the platform's shared timeline
(`codebrix_webplatform::timeline`, in the browser-free types crate), where the
audio engine registers itself as the clock and sound provider when it is made
and the canvas clock looks the providers up every frame. The sample proves that
meeting, page by page, and its self-test measures it.

ONE backend, ONE build program, ONE frontend application (served at the site
root). The pages, each usable by a person and each checked by the self-test:

  /  (One timeline)
      The application's one canvas clock is the timeline's CONTROLLER (the
      application's only choice about the timeline). The transport in the
      layout (pause, resume, -10 s, +10 s, to 0:00, seek to a typed time,
      speed 0.5x to 2x) works on that clock, which forwards each to the
      engine's timeline: the music and the picture move together, and a speed
      change changes the pitch. The page reads out the frame's timeline (time,
      state, following, controlling), the clock and the engine (time as heard,
      status, rate, seek count, output delay) and the music's position.
  /visualizer
      The music (Ogg/Vorbis, two minutes, 120 beats a minute) streamed from
      the backend's [WireFile(CanSeek = true)] action: the audio engine asks
      for the bytes it needs and the page answers each request with the
      generated track_range / track_stream_from functions. A layer that knows
      only the graphics crate draws, from frame.audio_analysis(&request), the
      spectrum (bars), the waveform (a line) and a pulse on every beat.
  /hits  (Sounds at named points)
      A ball that hits the floor at every whole second and shapes that appear
      on a beat grid every two seconds; every event is a NAMED POINT of the
      page's own canvas clock with a sound cued at it (play_sound_at_point).
      The page's clock FOLLOWS the timeline (it starts at 0 when the page
      opens); two canvases share it, and each sound is still started once. A
      seek back replays the hits; a seek forward starts none of the points it
      jumps over.
  /positional
      A scene seen from above: a camera (the listener) the visitor moves with
      the arrow keys or W A S D (a drag turns it), and a sound source that
      circles the middle. The layer draws the scene and keeps its positions;
      every frame the APPLICATION - the only place that knows both the scene
      and the engine - hands the camera to the engine as the listener and the
      source's position to the playing sound.
  /graphics-only
      Opened DIRECTLY (a full page load: the navigation's link is a plain
      anchor), the application makes NO engine: nothing is registered with the
      shared timeline, the canvas clock runs on frame time, the frame has no
      timeline and no analysis, the hits' sound cues do nothing - and nothing
      breaks. Reached from inside the application it says so and offers the
      full page load.
  /self-test
      Every check without a person (THE SELF-TEST below).

Before the first click, tap or key the engine runs the timeline on frame time:
the pictures animate and the layout says that audio has not started (with a
"Start the sound" button). The first action starts the audio and the timeline
carries on without a jump. The music is opened at start-up, placed on the
timeline at 0 (TrackStart::At(0.0)) so that its track time is the timeline's
time: before the first click it waits (nothing can sound), and when the audio
starts the engine moves it into position at the time the timeline (on frame
time until then) has reached; every seek of the timeline moves it with the
timeline - also past the track's end and back into it, when it plays again. The
application does nothing more for that: it uses the audio library the natural
way (a stream placed on the timeline, its request loop answered).


THE RULES
=========
The platform's own rules (no Node.js, almost no JavaScript, and the rest) are
in the root maintainer file and hold here too. For this sample:

  - THE TWO FAMILIES NEVER MEET BY NAME. No layer names the audio crate; the
    audio engine names no graphics crate. They meet in the platform's
    timeline module. The application chooses the controlling clock and, on
    the positional page, hands positions from the scene to the engine.
  - EVERY PICTURE IS A LAYER THAT DRAWS FROM ITS FRAME (paint.rs: a Scene
    drawn with the graphics crate's SpriteBatch). Shapes only, made in code:
    no image, font or model files.
  - ONE ENGINE AND ONE CONTROLLING CLOCK for the page; the other clocks follow.
  - PLATFORM CRATES AND THE REGISTERED BUNDLES ONLY
    (CrateMode.PlatformCratesOnly, offline); the frontend names no crate
    beyond those its Cargo.toml names.
  - STYLING IS TAILWIND utility classes in the application's own Rust; no
    inline style attributes (the Content-Security-Policy forbids them), no
    JavaScript of our own.
  - THE SOUND FILES ARE THE SAMPLE'S OWN WORK, made with ffmpeg's expression
    generator; backend/SoundAndPicture.Assets/Sounds/SOUND-FILES.txt holds
    the exact command of each. A new sound is a new file and its lines there.
  - 0 warnings, from the .NET build, `cargo check` and the dx build.
  - NO SHELL SCRIPTS. Build and run steps are .NET programs.
  - STABLE RELEASES ONLY.

The repository's licence gate does NOT check the sample (an application's code
and crates are its own). The sample vendors nothing.


LAYOUT
======
All paths are inside samples/SoundAndPicture.

  SoundAndPicture.slnx          the backend, its assets library, the build
                                program and the tests (the root
                                CodeBrix.WebPlatform.slnx does NOT include it)
  MAINTAINER-README.txt         this file
  backend/
    SoundAndPicture.Api/        the one backend: Program.cs (the two Backend
                                calls), WireDeclarations.cs (the request
                                marker), Controllers/ (api/effects: the short
                                sounds whole; api/tracks: the music as a file
                                that can be read in parts, audio/ogg with an
                                entity tag)
      frontend-built/           BUILD OUTPUT: the built site, its manifest and
                                THIRD-PARTY-NOTICES.txt
    SoundAndPicture.Assets/     SoundLibrary (the sound files beside the
                                assembly) and Sounds/ (effects/: FLAC;
                                tracks/: Ogg/Vorbis; SOUND-FILES.txt)
  build/
    SoundAndPicture.BuildFrontend/
                                the build program: registers the graphics
                                bundles (GraphicsCrates.Register, which
                                registers the WebGpu bundle first) and the
                                audio bundle (AudioCrates.Register), then calls
                                the platform's FrontendBuilder
  frontend/                     the Dioxus crate: Cargo.toml, its own
                                Cargo.lock (committed), Dioxus.toml,
                                index.html, tailwind.css, assets/, src/
    src/main.rs                 the application (engine or not, from the
                                address it started at)
    src/site.rs                 the shared state: the engine, the one clock,
                                the frame loop, the sounds, the music
    src/sounds.rs               loading the effects; the music stream and its
                                request loop (the generated client)
    src/paint.rs                the layer that draws a Scene with SpriteBatch
    src/layout.rs, routes.rs, ui.rs, web.rs
                                the layout with the transport, the routes, the
                                page pieces, the browser helpers
    src/pages/                  one file per page
    src/selftest/               the self-test (mod.rs: the runner and the
                                page; checks.rs: the checks; probe.rs: the
                                probe layer, the frame timestamps and the
                                recording sound provider)
    src/generated/, platform/, .cargo/, assets/generated/, target/
                                BUILD OUTPUT (each ignores itself in git)
  tests/
    SoundAndPicture.Assets.Tests/
                                the sound library and the files' properties
                                (mono 48 kHz effects of the lengths their
                                recipes give; the moving sound holds whole
                                periods so it loops without a seam)


BUILDING AND RUNNING THE SAMPLE
===============================
From samples/SoundAndPicture (the repository's global.json pins the SDK):

    dotnet restore SoundAndPicture.slnx         (see THE PACKAGES)
    dotnet build SoundAndPicture.slnx
    dotnet test --solution SoundAndPicture.slnx
    dotnet run --project build/SoundAndPicture.BuildFrontend -- check
    dotnet run --project build/SoundAndPicture.BuildFrontend -- run

`run` materializes the frontend, builds it (Release) into the backend's
frontend-built folder, writes the notices beside it and starts the backend at
http://localhost:5240/. `build` does the same without starting the backend;
`generate` only materializes (then plain `cargo check --offline --target
wasm32-unknown-unknown` works in frontend/); `serve` runs dx serve. After a
`build`, build the backend again before starting it with --no-build: the
backend's output folder carries a copy of frontend-built/.

Open the site in a browser with WebGPU (Chrome on this laptop). Click once (or
press "Start the sound") to start the sound.


THE SELF-TEST
=============
Address switches, read at start-up:

    /self-test?selftest           the checks with sound
    /self-test?selftest&click     audio may not start by itself: the page
                                  checks what it shows before the first
                                  click, then writes "ACTION click" to the
                                  console for its driver to click
    /graphics-only?selftest       the checks without an engine

Each check writes one PASS or FAIL line, with what was measured, to the page
and the console; the page's title ends as "DONE n passed, m failed". What is
measured: probe layers on the page (two canvases on the application's
controlling clock, two on a following clock of the page's own) record every
frame they are handed; the frame loop notes every animation-frame timestamp;
and for the run the sound provider in the platform's registry is a recording
one around the engine's, so that every start a clock asks for is seen with its
timeline time. The checks with sound:

  - the engine registered as the clock and sound providers;
  - before the first click (with &click): status NotStarted, the page says so,
    the controlling clock runs on frame time; after a real click the clock
    carries on without a jump; a sound queued at start-up, BEFORE the
    controlling clock's first frame, plays (or, after a late click, is dropped
    as the late-start policy says) and taking control seeks nothing;
  - the sounds loaded and the music streaming in step with the timeline;
  - (with &click) a silent stream placed on the timeline (TrackStart::At)
    BEFORE the first click is in step with the timeline once the audio
    runs (the application's own music is opened before the click too: the
    previous check sees it streaming in step);
  - the controlling clock's time equals the timeline's in every frame; a
    following clock's offset to the timeline holds, the same in both of its
    canvases; the smoothness of the clock's steps against the frame
    timestamps (median, 95th percentile, largest);
  - a change of the engine's calibration offset (taken over gradually, not a
    timeline move) makes the following clock neither jump nor step back, and
    leaves the seek count as it was;
  - pause, resume, seek and speed through the controlling clock reach the
    engine (state, seek count, rate) and the following clock, and the music
    follows the seek;
  - a paused timeline stands still;
  - a sound queued, then a fresh clock made the controller: no seek, the
    sound plays;
  - a sound cued at a point (two canvases on the clock) is asked for once, at
    the point's exact timeline time, ahead of it, and plays; a seek back
    re-arms it; a seek back made after the clock asked ahead but before the
    point stops the sound asked for and asks again (heard once); a seek
    forward over a point starts nothing; a following clock's cue is mapped
    onto the timeline;
  - the analysis read through the frame equals the engine's for the same time;
  - the positional view hands the camera and the source to the engine every
    frame;
  - a silent stream placed on the timeline follows a seek past the track's
    end and back into it (the library brings a stream that follows the
    timeline back whenever the timeline is inside the track again; the
    application's music relies on that);
  - a second engine registers itself and, dropped, unregisters both
    providers; the clocks carry on on frame time without a jump; the first
    engine's providers are registered again;
  - no layer error, no lost device, no engine problem.

The checks without an engine: nothing registered; the clock on frame time (no
timeline, no analysis, steps exactly the frame timestamps', the cued points
crossed); pause, seek and speed on frame time; canvases added early and late
draw; no errors.

A RUN WITHOUT A SCREEN: headless Chrome with real WebGPU needs
`--enable-unsafe-webgpu --enable-features=Vulkan --use-angle=vulkan` on this
kind of Linux machine (without --use-angle=vulkan the GPU process cannot make
the WebGPU canvas's swap chain headless and the device is destroyed at once:
the self-test then reports a lost device), plus
`--autoplay-policy=no-user-gesture-required` for the run with sound starting
by itself. The driver reads the title, the console and the DOM over the
DevTools protocol and answers "ACTION click" with Input.dispatchMouseEvent; it
evaluates no script in the page.


WHAT ONLY EYES AND EARS CAN JUDGE
=================================
The self-test measures the timing; these need a person (with headphones for
the positional page):

  - One timeline: the dial and the beat lamp keep time with the music's kick;
    pause stops both at once; a seek moves both; at 0.5x the music is an
    octave lower and the dial turns at half speed, at 2x an octave higher.
  - Visualizer: the bars and the disc feel locked to the music (they move on
    the kick, twice a second from 0:10), and follow a seek at once.
  - Sounds at points: each thud is heard as the ball touches the floor, each
    chime as a shape appears; after a seek back the hits come again with the
    ball.
  - Positional: the hum moves with the orange disc - from the right when it
    is to the right of the camera, louder when it is near; turning the camera
    turns the sound.
  - Before the first click: the pictures move, nothing sounds, the layout
    says audio has not started; the click starts the sound without the
    pictures jumping.


THE PACKAGES
============
The build program references CodeBrix.WebPlatform.FrontendBuilder (and the
host-tools package of the machine) at one platform version,
CodeBrix.WebPlatform.WebGpu.Graphics at a version that pins that platform
version (it brings CodeBrix.WebPlatform.WebGpu, the same family version), and
CodeBrix.WebPlatform.Audio at a version that pins the SAME platform version
(each family pins Core exactly: if the two pin different platform versions,
NuGet reports a version conflict and the sample cannot use both); the backend
references CodeBrix.WebPlatform.Backend at the same platform version. The
versions are in SoundAndPicture.BuildFrontend.csproj
(WebPlatformPackageVersion, WebGpuPackageVersion, AudioPackageVersion) and
SoundAndPicture.Api.csproj (WebPlatformPackageVersion). FOR NOW they are
UNPUBLISHED versions from local folders of packages (restore with
RestoreAdditionalProjectSources naming those folders, separated by
semicolons; no nuget.config); they move to the published versions before the
sample is released.

A NEW AUDIO OR GRAPHICS PACKAGE WHOSE CRATE VERSION DID NOT CHANGE: cargo
keeps its compiled copy of the crate in frontend/target/ (the vendored
crate's version and path are the same). After moving to such a package, remove
frontend/target/ (or at least the crate's entries in it) before building, so
that the new crate source is compiled.


GIT
===
Never commit what the builds write: the folders listed as BUILD OUTPUT above
each carry their own .gitignore, written by the platform's library; bin/ and
obj/ are ignored by the repository's .gitignore.


CODING CONVENTIONS
==================
C#: the repository's (file-scoped namespaces, XML doc comments on everything
public, no nullable annotations on reference types). Rust: rustfmt-compatible,
doc comments on every item, small modules; time is always seconds of a named
timeline (the clock's, the timeline's or the track's).

================================================================================
END OF MAINTAINER-README
================================================================================
