//! The one layout: the navigation, the TRANSPORT (pause, resume, seek and speed of the page's one canvas clock - the
//! timeline's controller, so they move picture and sound together), the state of the audio (with the button that
//! starts it, and what the page says before the first click), and the page.

use dioxus::prelude::*;

use crate::routes::Route;
use crate::site::{clock_text, parse_time, use_site, SoundsState};
use crate::ui::{BUTTON, BUTTON_QUIET, READOUT};
use crate::GRAPHICS_ONLY_PATH;

/// The navigation entries: route and label (the graphics-only page is a full page load: see its own page).
fn entries() -> Vec<(Route, &'static str)> {
    vec![
        (Route::Timeline {}, "One timeline"),
        (Route::Visualizer {}, "Visualizer"),
        (Route::Hits {}, "Sounds at points"),
        (Route::Positional {}, "Positional"),
        (Route::SelfTest {}, "Self-test"),
    ]
}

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
    let audio = match site.engine.as_ref() {
        None => "no audio engine on this page (graphics only)".to_string(),
        Some(engine) if !engine.audio_started() => "audio has NOT started yet - the picture runs on frame time; click anywhere (or the button) to start the sound".to_string(),
        Some(engine) => format!("audio {:?}, rate {:.2}", engine.status(), engine.rate()),
    };
    let sounds = match (site.sounds)() {
        SoundsState::NoEngine => String::new(),
        SoundsState::Loading => "loading the sounds...".to_string(),
        SoundsState::Ready(count) => format!("{count} sounds loaded"),
        SoundsState::Failed(error) => format!("a sound failed to load: {error}"),
    };
    let not_started = site.engine.as_ref().is_some_and(|e| !e.audio_started());
    let has_engine = site.engine.is_some();
    let music_on = site.music.read().is_some();
    let (c1, c2, c3, c4, c5) = (clock.clone(), clock.clone(), clock.clone(), clock.clone(), clock.clone());
    let start = site.engine.clone();
    let mut music_site = site.clone();
    rsx! {
        div { class: "min-h-dvh",
            header { class: "border-b border-white/10 bg-slate-900",
                nav { class: "mx-auto flex max-w-5xl flex-wrap gap-x-4 gap-y-1 px-4 py-3 text-sm",
                    span { class: "font-semibold text-sky-300", "SoundAndPicture" }
                    for (route, label) in entries() {
                        if has_engine {
                            Link { to: route, class: "text-slate-300 hover:text-sky-300", active_class: "font-semibold text-sky-300", "{label}" }
                        } else {
                            // Started at the graphics-only page (no engine): a full page load, so that the application
                            // starts again with its engine.
                            a { href: "{route}", class: "text-slate-300 hover:text-sky-300", "{label}" }
                        }
                    }
                    // A full page load: the application then starts without an engine.
                    a { href: GRAPHICS_ONLY_PATH, class: "text-slate-300 hover:text-sky-300", "Graphics only" }
                }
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
                    if has_engine {
                        button {
                            id: "music-toggle",
                            class: BUTTON_QUIET,
                            onclick: move |_| music_site.set_music(!music_on),
                            if music_on { "Music off" } else { "Music on" }
                        }
                    }
                }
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
            }
            main { class: "mx-auto max-w-5xl px-4 py-6", Outlet::<Route> {} }
        }
    }
}
