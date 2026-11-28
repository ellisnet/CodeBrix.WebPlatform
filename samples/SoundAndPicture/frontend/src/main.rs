//! The SoundAndPicture application, served at the site root: pictures drawn through codebrix-webgpu-graphics and
//! sound played through codebrix-audio on ONE shared timeline. The two libraries know nothing of each other: they
//! meet only in the platform's shared timeline (`codebrix_webplatform::timeline`), where the audio engine registers
//! itself as the clock and sound provider when it is made and the canvas clock looks it up every frame.
//!
//! The pages (one each for what the pair must show, usable by a person and checked by the self-test):
//!   /                 one timeline: the page's clock CONTROLS the engine's timeline; pause, resume, seek and speed
//!                     move picture and sound together (speed changes pitch); the frame's timeline read out
//!   /visualizer       a WebGPU layer drawing the streamed music's analysis from its frame
//!   /hits             a ball that hits the floor and shapes on a beat grid, each event a named point of the clock
//!                     with a sound cued at it (two canvases on the one clock)
//!   /positional       a sound source moving in a scene seen from above; the application passes the camera (the
//!                     listener) and the source's position to the engine every frame
//!   /graphics-only    the same kind of picture with NO engine (open it directly: the application then makes none)
//!   /self-test        every check, without a person, with `?selftest`
//!
//! ONE audio engine for the whole page, made at start-up (making it needs no user action), and ONE canvas clock that
//! every canvas draws with. Before the first click the engine runs the timeline on frame time and the picture
//! animates; the first click, tap or key starts the audio and the timeline carries on without a jump.
//!
//! Address switches, read once at start-up: `?selftest` (the self-test page runs by itself; see selftest/mod.rs).

mod generated;
mod layout;
mod pages;
mod paint;
mod routes;
mod selftest;
mod site;
mod sounds;
mod ui;
mod web;

use dioxus::prelude::*;

use crate::routes::Route;
use crate::site::Site;

/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// The site icon (the CodeBrix icon as an .ico file). Served without a hash suffix, at the fixed path `index.html`
/// also links, so the browser finds it before the application has started.
const FAVICON: Asset = asset!("/assets/favicon.ico", AssetOptions::builder().with_hash_suffix(false));

/// The page a start without the audio engine is made for (the application then makes no engine at all).
pub const GRAPHICS_ONLY_PATH: &str = "/graphics-only";

fn main() {
    // A panic's message goes to the console (as an error), so that a run without a screen can read it back.
    std::panic::set_hook(Box::new(|info| web::console_error(&format!("panicked: {info}"))));
    web::keep_start_address();
    dioxus::launch(App);
}

#[component]
fn App() -> Element {
    // The platform's REST client, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    // A start at the graphics-only page makes no engine: nothing is registered with the shared timeline, and the
    // canvas clock runs on frame time as it does in an application without sound.
    let made = use_hook(|| Site::new(web::start_path().trim_end_matches('/') != GRAPHICS_ONLY_PATH));
    let (site, problem) = made.clone();
    use_context_provider(|| site.clone());
    use_hook(|| {
        spawn(site.clone().run_frames());
        spawn(site.clone().load());
    });
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        if let Some(problem) = problem {
            p { class: "bg-red-950 px-4 py-2 text-sm text-red-200", "This browser offers no audio ({problem}); the pictures run on frame time." }
        }
        Router::<Route> {}
    }
}
