//! The application's start, in one line that holds wherever the application runs.

use dioxus::prelude::Element;

/// Starts the application with its root component: the last line of a frontend's `main`, in place of
/// `dioxus::launch`.
///
/// ```ignore
/// fn main() {
///     codebrix_webplatform::launch(App);
/// }
/// ```
///
/// In a browser it is `dioxus::launch` and nothing else. An application whose pages are prerendered
/// is compiled a second time, for the machine that builds the site; there the same line draws the
/// one page the frontend build asks this run of the program for, writes it, and ends the program
/// ([`crate::prerender`]). What `main` does before this line runs there too, so it must not need a
/// browser: call the helpers of [`crate::browser`], which do not, or keep the line to the browser
/// with `#[cfg(target_arch = "wasm32")]`. (A panic hook that writes to the browser's console may
/// stay: it is replaced there.)
///
/// An application that does not use prerendering may start either way.
pub fn launch(app: fn() -> Element) {
    #[cfg(target_arch = "wasm32")]
    dioxus::launch(app);
    #[cfg(all(not(target_arch = "wasm32"), feature = "prerender"))]
    crate::prerender::renderer::run(app);
    #[cfg(all(not(target_arch = "wasm32"), not(feature = "prerender")))]
    {
        let _ = app;
        eprintln!(
            "This frontend is an application for a browser and does nothing on this machine. Build and open it with the site's \
             build program. (The frontend build compiles it for this machine by itself, with the cargo feature \
             codebrix-webplatform/prerender, when its pages are prerendered.)"
        );
        std::process::exit(2);
    }
}
