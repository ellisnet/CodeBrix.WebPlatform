//! The checks of the self-test, each measured with numbers wherever it can be: what the canvas clocks did frame by
//! frame (the probe layers), what they asked the sound provider for (the recording provider), and what the engine
//! says (its timeline, its seek count, its sounds).

use std::rc::Rc;

use codebrix_audio::browser::{AudioEngine, AudioStatus, EngineEvent, EngineOptions};
use codebrix_audio::track::TrackState;
use codebrix_webgpu::timeline::{self, TimelineState};
use codebrix_webgpu::CanvasClock;
use dioxus::prelude::*;

use super::probe::{stamp_for, Play, ProbeFrame};
use super::{verdict, wait_for, Ctx, Outcome};
use crate::sounds::{CHIME, TICK};
use crate::web;

/// Waits `n` animation frames.
pub async fn frames(n: u32) {
    for _ in 0..n {
        web::next_frame().await;
    }
}

/// The median, the 95th percentile and the largest of the absolute values, in milliseconds (values in seconds).
pub fn spread(values: &[f64]) -> (f64, f64, f64) {
    if values.is_empty() {
        return (f64::NAN, f64::NAN, f64::NAN);
    }
    let mut v: Vec<f64> = values.iter().map(|x| x.abs() * 1000.0).collect();
    v.sort_by(f64::total_cmp);
    (v[v.len() / 2], v[(v.len() * 95 / 100).min(v.len() - 1)], v[v.len() - 1])
}

/// For each pair of consecutive frames: the clock's step, and the step of the animation-frame timestamps (seconds).
fn steps(frames: &[ProbeFrame]) -> Vec<(f64, f64, f64)> {
    frames
        .windows(2)
        .filter_map(|pair| {
            let a = stamp_for(pair[0].wall)?;
            let b = stamp_for(pair[1].wall)?;
            (b > a).then(|| (pair[1].time - pair[0].time, (b - a) / 1000.0, pair[1].wall))
        })
        .collect()
}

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

/// The text of an element of the page (DOM read, no script).
fn element_text(id: &str) -> String {
    web::window().document().and_then(|d| d.get_element_by_id(id)).and_then(|e| e.text_content()).unwrap_or_default()
}

/// Before the first click the picture animates on frame time and the page says audio has not started; the first
/// click (with `&click`: a real one, from the driver) starts the audio and the timeline - and with it the controlling
/// clock - carries on without a jump. Also: the sound queued at start-up, BEFORE the controlling clock's first frame,
/// is still heard (taking control seeks nothing).
pub async fn start(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let probe = &ctx.probes.c1;
    let mut details = Vec::new();
    let mut problems = Vec::new();
    if ctx.click {
        let status = engine.status();
        let said = element_text("audio-state");
        probe.start();
        web::sleep_ms(1500.0).await;
        let before = probe.snapshot();
        if status != AudioStatus::NotStarted {
            problems.push(format!("status before the click {status:?}"));
        }
        if !said.contains("NOT started") {
            problems.push(format!("the page did not say audio has not started: \"{said}\""));
        }
        let advanced = before.last().zip(before.first()).map_or(0.0, |(l, f)| (l.time - f.time) / ((l.wall - f.wall) / 1000.0));
        let not_started = before.iter().all(|f| f.timeline.is_some_and(|t| t.state == TimelineState::NotStarted && t.controlling));
        if !(0.97..1.03).contains(&advanced) || !not_started {
            problems.push(format!("before the click the clock ran at {advanced:.3} x frame time (timeline NotStarted in every frame: {not_started})"));
        }
        details.push(format!("before the click: status {status:?}, the page said \"{said}\", the controlling clock ran at {advanced:.3} x real time on frame time over {} frames, timeline NotStarted", before.len()));
        // A stream placed on the timeline (track time = timeline time) BEFORE the first click; the next check reads it.
        match crate::sounds::open_on_timeline(engine, "self-test placed", 0.0) {
            Ok(stream) => *ctx.placed.borrow_mut() = Some(stream),
            Err(error) => problems.push(format!("the stream before the click could not be opened: {error}")),
        }
        web::console_log("ACTION click");
        if !wait_for(15.0, || engine.audio_started()).await {
            probe.stop();
            return Err(format!("audio never started after the click: {:?}", engine.status()));
        }
        web::sleep_ms(1500.0).await;
        let all = probe.stop();
        let st = steps(&all);
        let worst = st.iter().map(|(clock, frame, at)| (clock - frame, *at)).fold((0.0f64, 0.0f64), |w, x| if x.0.abs() > w.0.abs() { x } else { w });
        let running_after = all.last().and_then(|f| f.timeline).map(|t| t.state);
        details.push(format!("after a real mouse click (DevTools Input.dispatchMouseEvent): status {:?}, timeline {running_after:?}; the largest frame-to-frame difference between the clock's step and the frame's step across the start: {:.2} ms over {} steps", engine.status(), worst.0 * 1000.0, st.len()));
        if worst.0.abs() > 0.004 {
            problems.push(format!("the clock jumped by {:.2} ms across the start", worst.0 * 1000.0));
        }
    } else {
        if !wait_for(5.0, || engine.audio_started()).await {
            return Err(format!("audio did not start by itself (autoplay switch missing?): {:?}", engine.status()));
        }
        details.push(format!("audio started without a user action (the browser's autoplay switch): status {:?}", engine.status()));
    }
    // The sound queued at start-up, before the controlling clock's first frame.
    match super::early_sound() {
        Some((id, at)) => {
            wait_for(5.0, || engine.now() > at + 0.15).await;
            let playing = engine.is_playing(id);
            let dropped = ctx.site.log.borrow().iter().any(|(_, e)| matches!(e, EngineEvent::SoundDropped { name } if name == super::EARLY));
            if ctx.click {
                details.push(format!("the sound queued at start-up for {at:.3} s: playing {playing}, dropped {dropped} (the click came after its time: the late-start policy drops it)"));
                if !playing && !dropped {
                    problems.push("the sound queued at start-up neither played nor was dropped".to_string());
                }
            } else {
                details.push(format!("the sound queued at start-up for {at:.3} s, before the controlling clock's first frame, is playing at {:.3} s: {playing}", engine.now()));
                if !playing {
                    problems.push(format!("the sound queued before the controller took control is not playing (dropped: {dropped})"));
                }
            }
        }
        None => problems.push("no sound was queued at start-up".to_string()),
    }
    let seeks = engine.seek_count();
    details.push(format!("seek count {seeks} (taking control moved nothing)"));
    if seeks != 1 {
        problems.push(format!("the timeline was moved {} time(s) without a seek being asked for", seeks - 1));
    }
    verdict(problems.is_empty(), with_problems(details, problems))
}

fn with_problems(details: Vec<String>, problems: Vec<String>) -> String {
    if problems.is_empty() {
        details.join("; ")
    } else {
        format!("{}; PROBLEMS: {}", details.join("; "), problems.join("; "))
    }
}

/// (With `&click`.) A stream placed on the timeline (`TrackStart::At(0.0)`: its track time is the timeline's time)
/// before the first click is in step with the timeline once the audio runs.
pub async fn placed_before_click(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let Some(stream) = ctx.placed.borrow_mut().take() else {
        return Err("no stream was opened before the click".to_string());
    };
    let playing = wait_for(8.0, || stream.state() == TrackState::Playing).await;
    frames(10).await;
    let (position, now) = (stream.position(), engine.now());
    stream.close();
    let offset = position.map_or(f64::NAN, |p| p - now);
    verdict(
        playing && offset.abs() < 0.05,
        format!("opened before the click (the timeline on frame time); once the audio ran: playing {playing}, track at {position:?} with the timeline at {now:.3} s (the track {offset:.3} s from the timeline's time)"),
    )
}

/// A stream placed on the timeline follows the controlling clock's seek past the track's end and back into it.
pub async fn past_the_end_and_back(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let clock = &ctx.site.clock;
    let stream = crate::sounds::open_on_timeline(engine, "self-test end", 0.0)?;
    let playing = wait_for(8.0, || stream.state() == TrackState::Playing).await;
    let duration = wait_for(5.0, || stream.duration().is_some()).await.then(|| stream.duration()).flatten();
    let Some(duration) = duration else {
        stream.close();
        return Err(format!("the stream did not play or tell its length (playing {playing})"));
    };
    clock.seek(duration + 5.0);
    let ended = wait_for(5.0, || stream.state() == TrackState::Ended).await;
    clock.seek(20.0);
    let back = wait_for(6.0, || stream.state() == TrackState::Playing && stream.position().is_some_and(|p| (p - engine.now()).abs() < 0.05)).await;
    let (state, position, now) = (stream.state(), stream.position(), engine.now());
    stream.close();
    verdict(
        ended && back,
        format!("a {duration:.1} s track: after a seek to {:.1} s it ended: {ended}; after a seek back to 20 s: {state:?}, track at {position:?} with the timeline at {now:.3} s", duration + 5.0),
    )
}

/// While the music plays: the controlling clock's time IS the timeline's in every frame; a following clock (two
/// canvases) moves by exactly the timeline's change in every frame; and how smoothly the time runs frame to frame
/// against the animation-frame timestamps.
pub async fn following(ctx: &Ctx) -> Outcome {
    let (c, f1, f2) = (&ctx.probes.c1, &ctx.probes.f1, &ctx.probes.f2);
    c.start();
    f1.start();
    f2.start();
    web::sleep_ms(4000.0).await;
    let (cf, f1f, f2f) = (c.stop(), f1.stop(), f2.stop());
    let mut problems = Vec::new();
    let with: Vec<&ProbeFrame> = cf.iter().filter(|f| f.timeline.is_some()).collect();
    let controller_error = with.iter().map(|f| (f.time - f.timeline.unwrap().time).abs()).fold(0.0, f64::max);
    if with.len() + 2 < cf.len() || controller_error > 1e-9 {
        problems.push(format!("controller: {} of {} frames with a timeline, largest difference {controller_error:e} s", with.len(), cf.len()));
    }
    let offsets: Vec<f64> = f1f.iter().filter_map(|f| f.timeline.map(|t| f.time - t.time)).collect();
    let drift = offsets.first().map_or(f64::NAN, |o0| offsets.iter().map(|o| (o - o0).abs()).fold(0.0, f64::max));
    let following = f1f.iter().all(|f| f.timeline.is_some_and(|t| t.following && !t.controlling));
    if drift.is_nan() || drift >= 1e-6 || !following {
        problems.push(format!("follower: the clock-minus-timeline offset moved by {drift:e} s (following in every frame: {following})"));
    }
    // The two canvases of the following clock: the same clock, so the same time for the same frame number.
    let mut shared = 0;
    let mut differing = 0;
    for a in &f1f {
        if let Some(b) = f2f.iter().find(|b| b.number == a.number) {
            shared += 1;
            if a.time != b.time {
                differing += 1;
            }
        }
    }
    if shared == 0 || differing > 0 {
        problems.push(format!("the two canvases of one clock: {shared} frames in common, {differing} with different times"));
    }
    let rate = ctx.engine.rate();
    let st = steps(&cf);
    let errors: Vec<f64> = st.iter().map(|(clock, frame, _)| clock - frame * rate).collect();
    let backwards = st.iter().filter(|(clock, _, _)| *clock < 0.0).count();
    let (median, p95, max) = spread(&errors);
    if max > 4.0 || backwards > 0 {
        problems.push(format!("smoothness: largest step error {max:.2} ms, {backwards} backward steps"));
    }
    verdict(
        problems.is_empty(),
        with_problems(
            vec![format!(
                "over 4 s: the controlling clock's time equals the timeline's in {} of {} frames (largest difference {controller_error:e} s); the following clock's offset to the timeline held to {drift:e} s over {} frames, the same time in both of its canvases in all {shared} shared frames; the clock's step against the frame's step x rate {rate}: median {median:.3} ms, 95% {p95:.3} ms, max {max:.3} ms over {} steps, {backwards} backward",
                with.len(),
                cf.len(),
                f1f.len(),
                st.len()
            )],
            problems,
        ),
    )
}

/// A change of the calibration offset is taken over gradually and is NOT a timeline move: the following clock's time
/// keeps stepping with the frames (the time reported runs at most a fifth faster or slower while the offset glides,
/// never jumps), the seek count does not change, and the follower stays on the timeline throughout.
pub async fn offset_glide(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let follower = &ctx.probes.f1;
    let seeks = engine.seek_count();
    follower.start();
    frames(10).await;
    engine.set_application_offset(0.1);
    web::sleep_ms(1500.0).await;
    let taken = engine.application_offset_in_use();
    engine.set_application_offset(0.0);
    web::sleep_ms(1500.0).await;
    let seen = follower.stop();
    let seeks_after = engine.seek_count();
    let rate = engine.rate();
    let st = steps(&seen);
    let errors: Vec<f64> = st.iter().map(|(clock, frame, _)| (clock - frame * rate) * 1000.0).collect();
    let largest = errors.iter().cloned().fold(0.0f64, |m, e| m.max(e.abs()));
    let backwards = st.iter().filter(|(clock, _, _)| *clock < 0.0).count();
    let following = seen.iter().all(|f| f.timeline.is_some_and(|t| t.following));
    let back = engine.application_offset_in_use();
    verdict(
        largest < 10.0 && backwards == 0 && seeks_after == seeks && following && (taken - 0.1).abs() < 1e-6 && back.abs() < 1e-6,
        format!(
            "offset +100 ms, then back to 0, over {} frames of the following clock: its step against the frame's step x rate {rate} at most {largest:.2} ms off ({backwards} backward steps; a jump would be 100 ms); the offset in use {:.1} ms after 1.5 s, {:.1} ms after the return; seek count {seeks} -> {seeks_after}; following in every frame: {following}",
            seen.len(),
            taken * 1000.0,
            back * 1000.0
        ),
    )
}

/// Pause, resume, seek and speed of the controlling clock reach the engine (its timeline's state, its seek count, its
/// rate), the following clock moves with them, and the music follows the seek.
pub async fn transport(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let clock = &ctx.site.clock;
    let mut details = Vec::new();
    let mut problems = Vec::new();

    // Pause: the state reaches the engine (how still the paused timeline stands is the next check's).
    clock.pause();
    frames(3).await;
    let (state, status) = (engine.timeline_state(), engine.status());
    let f0 = ctx.follower.elapsed();
    web::sleep_ms(300.0).await;
    let f1 = ctx.follower.elapsed();
    details.push(format!("pause: timeline {state:?}, engine {status:?}, the following clock moved {:.2} ms in 0.3 s", (f1 - f0) * 1000.0));
    if state != TimelineState::Stopped || status != AudioStatus::Paused || (f1 - f0).abs() > 0.02 {
        problems.push("the pause did not reach the engine".to_string());
    }

    // Resume.
    clock.resume();
    frames(3).await;
    let (a, fa) = (engine.now(), ctx.follower.elapsed());
    web::sleep_ms(500.0).await;
    let (b, fb) = (engine.now(), ctx.follower.elapsed());
    details.push(format!("resume: timeline {:?}, it ran {:.3} s and the following clock {:.3} s in 0.5 s", engine.timeline_state(), b - a, fb - fa));
    if engine.timeline_state() != TimelineState::Running || !(0.45..0.55).contains(&(b - a)) || !(0.45..0.55).contains(&(fb - fa)) {
        problems.push("the resume did not start the timeline and the following clock again".to_string());
    }

    // Seek.
    let seeks = engine.seek_count();
    let follower_before = ctx.follower.elapsed();
    let timeline_before = engine.now();
    ctx.probes.c1.start();
    clock.seek(30.0);
    let counted = engine.seek_count();
    frames(4).await;
    let after = ctx.probes.c1.stop();
    let first = after.first().map(|f| f.time);
    let now = engine.now();
    let follower_moved = ctx.follower.elapsed() - follower_before;
    let jump = 30.0 - timeline_before;
    details.push(format!("seek to 30 s: seek count {seeks} -> {counted} at once, the controlling clock's next frame showed {first:?}, the engine at {now:.3} s a few frames later, the following clock moved {follower_moved:.3} s for a jump of {jump:.3} s"));
    if counted != seeks + 1 || first != Some(30.0) || !(30.0..30.2).contains(&now) || (follower_moved - jump).abs() > 0.1 {
        problems.push("the seek did not reach the engine and the following clock as it should".to_string());
    }
    if let Some(music) = ctx.site.music.peek().as_ref() {
        let followed = wait_for(3.0, || music.state() == TrackState::Playing && music.position().is_some_and(|p| (p - engine.now()).abs() < 0.05)).await;
        details.push(format!("the music followed the seek: {followed} (track {:?} at timeline {:.3})", music.position(), engine.now()));
        if !followed {
            problems.push("the music did not follow the timeline's seek".to_string());
        }
    }

    // Speed.
    clock.set_speed(1.5);
    let rate = engine.rate();
    frames(2).await;
    ctx.probes.c1.start();
    ctx.probes.f1.start();
    web::sleep_ms(1000.0).await;
    let (cf, ff) = (ctx.probes.c1.stop(), ctx.probes.f1.stop());
    let measured = |frames: &[ProbeFrame]| match (frames.first(), frames.last()) {
        (Some(a), Some(b)) if b.wall > a.wall => (b.time - a.time) / ((b.wall - a.wall) / 1000.0),
        _ => f64::NAN,
    };
    let timeline_rate = match (cf.first().and_then(|f| f.timeline), cf.last().and_then(|f| f.timeline), cf.first(), cf.last()) {
        (Some(ta), Some(tb), Some(a), Some(b)) => (tb.time - ta.time) / ((b.wall - a.wall) / 1000.0),
        _ => f64::NAN,
    };
    let (controller_rate, follower_rate) = (measured(&cf), measured(&ff));
    clock.set_speed(1.0);
    frames(2).await;
    details.push(format!("speed 1.5: the engine's rate {rate}, measured over 1 s: timeline {timeline_rate:.3} x, controlling clock {controller_rate:.3} x (its speed not applied twice), following clock {follower_rate:.3} x; back to 1: rate {}", engine.rate()));
    let near = |x: f64| (x - 1.5).abs() < 0.05;
    if rate != 1.5 || !near(timeline_rate) || !near(controller_rate) || !near(follower_rate) || engine.rate() != 1.0 {
        problems.push("the speed did not reach the engine or the clocks as it should".to_string());
    }
    verdict(problems.is_empty(), with_problems(details, problems))
}

/// A paused timeline stands still: while the controlling clock is paused the engine's time as heard does not move
/// (and so neither does a following clock).
pub async fn paused_stands_still(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let clock = &ctx.site.clock;
    // Paused one second after a fresh second of running, so that the engine has read the browser's output delay again.
    web::sleep_ms(1100.0).await;
    clock.pause();
    frames(3).await;
    let (t0, f0, d0) = (engine.now(), ctx.follower.elapsed(), engine.output_delay());
    let mut lowest = t0;
    let mut highest = t0;
    let until = web::now_ms() + 1500.0;
    while web::now_ms() < until {
        web::next_frame().await;
        lowest = lowest.min(engine.now());
        highest = highest.max(engine.now());
    }
    let (t1, f1, d1) = (engine.now(), ctx.follower.elapsed(), engine.output_delay());
    clock.resume();
    frames(3).await;
    verdict(
        (highest - lowest) < 0.0005 && (f1 - f0).abs() < 0.0005,
        format!(
            "paused 1.5 s: the timeline moved {:.2} ms (range {:.2} .. {:.2} ms, frame by frame), the following clock {:.2} ms; the engine's output delay meanwhile {:.2} -> {:.2} ms{}",
            (t1 - t0) * 1000.0,
            (lowest - t0) * 1000.0,
            (highest - t0) * 1000.0,
            (f1 - f0) * 1000.0,
            d0 * 1000.0,
            d1 * 1000.0,
            if (d1 - d0).abs() > 1e-6 { " - the time as heard moved with the output delay while paused (the engine moved its output delay toward a newly reported one while the timeline was stopped)" } else { "" }
        ),
    )
}

/// Taking control with a sound queued, as an application meets it: a sound is queued, THEN a fresh clock is made the
/// controller and its canvas drawn - taking control must not seek the timeline (which would drop the sound).
pub async fn take_control(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let mut problems = Vec::new();
    let at = engine.now() + 0.8;
    let id = engine.play(CHIME, at).map_err(|e| format!("the chime could not be queued: {e}"))?;
    let seeks = engine.seek_count();
    let fresh = CanvasClock::new();
    fresh.set_controls_timeline(true);
    let site_controls = ctx.site.clock.controls_timeline();
    ctx.probes.x.start();
    let mut slot = ctx.fresh;
    slot.set(Some(fresh.clone()));
    wait_for(5.0, || engine.now() > at + 0.3).await;
    let playing = engine.is_playing(id);
    let frames_seen = ctx.probes.x.stop();
    let first = frames_seen.first().cloned();
    let adopted = first.as_ref().and_then(|f| f.timeline.map(|t| (f.time, t.time, t.controlling)));
    let seeks_after = engine.seek_count();
    if seeks_after != seeks || !playing || site_controls || !adopted.is_some_and(|(c, t, controlling)| (c - t).abs() < 1e-9 && controlling) {
        problems.push("taking control disturbed the timeline or the queued sound".to_string());
    }
    // Control back to the application's clock.
    ctx.site.clock.set_controls_timeline(true);
    slot.set(None);
    frames(10).await;
    let back = engine.seek_count();
    let detail = format!(
        "chime queued for {at:.3} s, then a fresh clock made the controller (the application's clock stopped controlling: {}) and its canvas drawn: its first frame {adopted:?} (clock time, timeline time, controlling) - it adopted the timeline's time; seek count {seeks} -> {seeks_after}; the chime is playing at {:.3} s: {playing}; control given back to the application's clock: seek count {back} ({})",
        !site_controls,
        engine.now(),
        if back == seeks_after { "the clocks agreed: no seek" } else { "the application's clock had drifted from the timeline by more than a millisecond while it followed, so it moved the timeline when it took control again" }
    );
    verdict(problems.is_empty(), with_problems(vec![detail], problems))
}

fn plays_since(ctx: &Ctx, from: usize, name: &str) -> Vec<Play> {
    ctx.recorder.plays().into_iter().skip(from).filter(|p| p.name == name).collect()
}

/// A sound cued at a named point of the controlling clock (two canvases share it) is asked for once, at the point's
/// exact timeline time, ahead of it, and plays; a backward seek re-arms the cue; a forward seek over a point starts
/// nothing; and a following clock's cue is asked for at the point mapped onto the timeline.
pub async fn cues(ctx: &Ctx) -> Outcome {
    let engine = &ctx.engine;
    let clock = &ctx.site.clock;
    let mut details = Vec::new();
    let mut problems = Vec::new();

    // A cue of the controlling clock.
    let point_time = ((engine.now() + 1.5) * 1000.0).round() / 1000.0;
    let mark = ctx.recorder.plays().len();
    clock.define_point("self-test cue", point_time);
    clock.play_sound_at_point("self-test cue", CHIME);
    wait_for(5.0, || engine.now() > point_time + 0.3).await;
    let first = plays_since(ctx, mark, CHIME);
    let playing = first.first().and_then(|p| p.id).is_some_and(|id| engine.is_playing(id));
    match first.as_slice() {
        [play] => {
            details.push(format!(
                "point at {point_time:.3} s on the controlling clock (two canvases): asked once, for {:.9} s (difference {:e} s), {:.1} ms ahead of it; playing {:.3} s later: {playing}",
                play.at,
                play.at - point_time,
                (point_time - play.asked_at) * 1000.0,
                engine.now() - point_time
            ));
            if (play.at - point_time).abs() > 1e-9 || play.asked_at >= point_time || !playing {
                problems.push("the cue was not asked for exactly, ahead, or did not play".to_string());
            }
        }
        other => problems.push(format!("the cue was asked for {} times: {other:?}", other.len())),
    }

    // A backward seek re-arms it.
    clock.seek(point_time - 1.0);
    wait_for(5.0, || engine.now() > point_time + 0.3).await;
    let again = plays_since(ctx, mark, CHIME);
    details.push(format!("after a seek back to {:.3} s and running over the point again: asked {} times in all, the second for {:?}", point_time - 1.0, again.len(), again.get(1).map(|p| p.at)));
    if again.len() != 2 || again.get(1).is_none_or(|p| (p.at - point_time).abs() > 1e-9) {
        problems.push("the backward seek did not re-arm the cue exactly".to_string());
    }
    clock.remove_sound_cues("self-test cue");
    clock.remove_point("self-test cue");

    // A seek back made AFTER the clock asked for a cue's sound ahead of its point but BEFORE the point: the clock stops
    // the sound it asked for (the engine had kept it for its time) and asks again when it reaches the point again - the
    // sound is heard once, at the point.
    let ahead_point = ((engine.now() + 1.2) * 1000.0).round() / 1000.0;
    let mark_ahead = ctx.recorder.plays().len();
    let stops_before = ctx.recorder.stops().len();
    clock.define_point("self-test ahead", ahead_point);
    clock.play_sound_at_point("self-test ahead", CHIME);
    let asked = wait_for(5.0, || !plays_since(ctx, mark_ahead, CHIME).is_empty()).await;
    let asked_at = engine.now();
    clock.seek(asked_at - 0.5);
    wait_for(5.0, || engine.now() > ahead_point + 0.3).await;
    let ahead_plays = plays_since(ctx, mark_ahead, CHIME);
    let stops: Vec<_> = ctx.recorder.stops().into_iter().skip(stops_before).collect();
    let first_id = ahead_plays.first().and_then(|p| p.id);
    let first_stopped = first_id.is_some_and(|id| stops.iter().any(|(s, _)| *s == id));
    let first_playing = first_id.is_some_and(|id| engine.is_playing(id));
    let second_playing = ahead_plays.get(1).and_then(|p| p.id).is_some_and(|id| engine.is_playing(id));
    details.push(format!(
        "a seek back {:.3} s after the clock had asked ahead for a point at {ahead_point:.3} s (at {asked_at:.3} s): asked {} times, for {:?}; the first stopped by the clock: {first_stopped}; playing at {:.3} s: the first {first_playing}, the second {second_playing}",
        0.5,
        ahead_plays.len(),
        ahead_plays.iter().map(|p| p.at).collect::<Vec<_>>(),
        engine.now()
    ));
    if !asked || asked_at >= ahead_point || ahead_plays.len() != 2 || ahead_plays.iter().any(|p| (p.at - ahead_point).abs() > 1e-9) || !first_stopped || first_playing || !second_playing {
        problems.push("a sound asked for ahead was not stopped by the seek back, or not asked for again exactly once".to_string());
    }
    clock.remove_sound_cues("self-test ahead");
    clock.remove_point("self-test ahead");

    // A forward seek over a point starts nothing.
    let skipped = engine.now() + 2.0;
    let mark2 = ctx.recorder.plays().len();
    clock.define_point("self-test skipped", skipped);
    clock.play_sound_at_point("self-test skipped", TICK);
    frames(2).await;
    clock.seek(skipped + 1.0);
    web::sleep_ms(600.0).await;
    let jumped = plays_since(ctx, mark2, TICK);
    details.push(format!("a seek forward over a point at {skipped:.3} s: asked {} times", jumped.len()));
    if !jumped.is_empty() {
        problems.push("a point jumped over by a forward seek started its sound".to_string());
    }
    clock.remove_sound_cues("self-test skipped");
    clock.remove_point("self-test skipped");

    // A cue of the following clock (two canvases share it): mapped onto the timeline through the clock's offset.
    let follower = &ctx.follower;
    let point = follower.elapsed() + 1.5;
    let offset = ctx.probes.f1.last.borrow().as_ref().and_then(|f| f.timeline.map(|t| t.time - f.time));
    let mark3 = ctx.recorder.plays().len();
    follower.define_point("self-test follower cue", point);
    follower.play_sound_at_point("self-test follower cue", TICK);
    let expected = offset.map_or(f64::NAN, |o| point + o);
    wait_for(5.0, || engine.now() > expected + 0.3).await;
    let followed = plays_since(ctx, mark3, TICK);
    match (followed.as_slice(), offset) {
        ([play], Some(_)) => {
            details.push(format!("a point at {point:.3} s of the following clock (its timeline offset {:.6} s; two canvases): asked once, for {:.6} s, {:e} s from the point mapped onto the timeline", offset.unwrap_or(f64::NAN), play.at, play.at - expected));
            if (play.at - expected).abs() > 1e-6 {
                problems.push("the following clock's cue was not mapped exactly onto the timeline".to_string());
            }
        }
        (other, _) => problems.push(format!("the following clock's cue was asked for {} times (offset {offset:?})", other.len())),
    }
    follower.remove_sound_cues("self-test follower cue");
    follower.remove_point("self-test follower cue");
    details.push(format!("stops asked for by the clocks during the check: {:?}", ctx.recorder.stops()));
    verdict(problems.is_empty(), with_problems(details, problems))
}

/// The analysis a layer reads through its frame equals the engine's own analysis for the frame's timeline time.
pub async fn analysis(ctx: &Ctx) -> Outcome {
    let probe = &ctx.probes.c1;
    probe.compare.set(true);
    probe.start();
    web::sleep_ms(1500.0).await;
    let recorded = probe.stop();
    let mut compared = 0;
    let mut equal = 0;
    let mut missing = 0;
    let mut loudness = 0.0f32;
    let mut beats = 0;
    for frame in &recorded {
        match &frame.analyses {
            Some((Some(a), Some(b))) => {
                compared += 1;
                loudness += a.loudness;
                if a.beat {
                    beats += 1;
                }
                if a == b && a.time == frame.timeline.map_or(f64::NAN, |t| t.time) {
                    equal += 1;
                }
            }
            Some((a, b)) if a.is_some() != b.is_some() => missing += 1,
            Some(_) => {}
            None => {}
        }
    }
    let mean = if compared > 0 { loudness / compared as f32 } else { 0.0 };
    verdict(
        compared > 30 && equal == compared && missing == 0 && mean > 0.01,
        format!("{compared} frames compared over 1.5 s: identical (time, {} waveform samples, {} bands, loudness, beat) in {equal}; present on one side only in {missing}; mean loudness {mean:.3}, {beats} frames with a beat", super::probe::COMPARE_WAVEFORM, super::probe::COMPARE_BANDS),
    )
}

/// A second engine registers itself (replacing the first in the registry; the controlling clock takes control of it)
/// and, dropped, unregisters both providers; the clocks carry on on frame time without a jump. Afterwards the first
/// engine's providers are registered again.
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
    web::sleep_ms(1000.0).await;
    let (cf, ff) = (ctx.probes.c1.stop(), ctx.probes.f1.stop());
    let after_drop: Vec<&ProbeFrame> = cf.iter().filter(|f| f.timeline.is_none()).collect();
    let errors: Vec<f64> = steps(&cf).iter().map(|(clock, frame, _)| clock - frame).collect();
    let follower_errors: Vec<f64> = steps(&ff).iter().map(|(clock, frame, _)| clock - frame).collect();
    let (_, _, max) = spread(&errors);
    let (_, _, follower_max) = spread(&follower_errors);
    details.push(format!(
        "dropped: both providers unregistered {gone}; {} of {} frames after it without a timeline (on frame time); the largest frame-to-frame jump of the controlling clock across the drop {max:.3} ms, of the following clock {follower_max:.3} ms",
        after_drop.len(),
        cf.len()
    ));
    if !replaced || !gone || after_drop.len() < 20 || max.is_nan() || max >= 4.0 || follower_max.is_nan() || follower_max >= 4.0 {
        problems.push("the second engine did not register, unregister, or the clocks jumped".to_string());
    }
    // The first engine's providers back (the self-test's recording provider among them).
    let seeks = ctx.engine.seek_count();
    timeline::register_clock_provider(saved_clock);
    timeline::register_audio_provider(saved_audio);
    frames(10).await;
    let back = ctx.probes.c1.last.borrow().as_ref().and_then(|f| f.timeline).map(|t| (t.state, t.controlling));
    details.push(format!("the first engine registered again: the controlling clock's timeline {back:?}; seek count {seeks} -> {} (the clock moves the timeline to its own time when they differ)", ctx.engine.seek_count()));
    if back.is_none_or(|(state, controlling)| state != TimelineState::Running || !controlling) {
        problems.push("the first engine's timeline was not taken up again".to_string());
    }
    verdict(problems.is_empty(), with_problems(details, problems))
}

/// The positional view hands the scene's listener and source to the engine every frame, and the engine accepts them.
pub async fn positional(ctx: &Ctx) -> Outcome {
    let mut slot = ctx.positional;
    slot.set(true);
    let handed = ctx.handed.clone();
    wait_for(5.0, || handed.borrow().0 > 10).await;
    let start = *handed.borrow();
    let frames_before = ctx.probes.c1.last.borrow().as_ref().map_or(0, |f| f.number);
    web::sleep_ms(2000.0).await;
    let end = *handed.borrow();
    let frames_after = ctx.probes.c1.last.borrow().as_ref().map_or(0, |f| f.number);
    slot.set(false);
    frames(3).await;
    let given = end.0 - start.0;
    let drawn = frames_after - frames_before;
    verdict(
        end.1 == 0 && given + 3 >= drawn && given > 60,
        format!("in 2 s: {given} frames with the camera (listener) and the moving source's position handed to the engine, {drawn} frames drawn, {} refused (how it sounds is for the ears: see the checklist)", end.1),
    )
}

/// No layer saw a device or drawing error, and the engine reported no problem.
pub fn no_errors(ctx: &Ctx) -> Outcome {
    let mut errors = Vec::new();
    for (name, probe) in ctx.probes.all() {
        for error in probe.report.errors.borrow().iter() {
            errors.push(format!("{name}: {error}"));
        }
    }
    let problems: Vec<String> = ctx.site.log.borrow().iter().filter_map(|(_, e)| if let EngineEvent::Problem(p) = e { Some(p.clone()) } else { None }).collect();
    let frames: Vec<String> = ctx.probes.all().iter().map(|(name, p)| format!("{name} {}", p.report.frames.borrow())).collect();
    verdict(errors.is_empty() && problems.is_empty(), format!("layer errors {errors:?}, engine problems {problems:?}; frames drawn: {}", frames.join(", ")))
}
