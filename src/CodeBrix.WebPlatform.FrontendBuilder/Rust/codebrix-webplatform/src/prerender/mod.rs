//! Prerendered pages: what the crate does while an application draws a page on the machine that
//! builds the site, and while the application is attached to such a page in the visitor's browser.
//!
//! THE PAGE THE APPLICATION DRAWS BEFORE IT IS ATTACHED MUST BE THE PAGE THE BUILD MACHINE DREW.
//! So both sides go by one state, [`crate::attach`]: the build machine's renderer begins it before
//! it draws and never ends it; in the browser it begins on the application's first draw and ends
//! when the application is live. While it lasts,
//!
//! - a helper that can wait for its answer waits for the attach, and one that cannot answers "not
//!   known" and has whoever asked while drawing asked again afterwards (`gate`);
//! - a request that the build machine cannot make as the visitor would (one that needs sign-in, or
//!   changes state) waits; the others are counted, so that a page is finished only when none is
//!   under way (`in_flight`);
//! - the title and the classes a page asks for are kept: on the build machine for the renderer to
//!   write into the page ([`document`]), in the browser until the application is live.
//!
//! THE TEXT OF A PAGE IS DELIVERED ONCE. The answers the page was drawn from are written into it with
//! pointers to its own text in place of what it shows (`block` has the format), and until the
//! application is attached the REST client answers from them instead of asking (`answers`).
//!
//! [`renderer`] is what draws the page on the build machine, decides whether it is fit to be
//! published and writes it into the application's built `index.html`; an application starts it with
//! [`crate::launch`]. [`page_code`] is how the application in the browser knows the page it finds for
//! its own.
//!
//! IN THE BROWSER ALL OF THIS IS BEHIND THE CARGO FEATURE `prerender`: without it `off` stands in
//! for this module, and the crate does and weighs what it would if there were no prerendering.
//! Outside a browser the module is always there, so that it is tested with the rest of the crate;
//! nothing in it does anything there until a renderer begins to draw.
//!
//! An application uses none of this directly: it asks [`crate::browser`].

pub(crate) mod answers;
#[cfg(test)]
mod attach_numbers_tests;
pub mod backend;
// As the page's code below: the renderer writes it and a browser that attaches reads it.
#[cfg(any(feature = "prerender", test))]
mod block;
pub mod document;
mod gate;
mod in_flight;
// The code needs nothing that the feature brings in, but nobody else has a use for it.
#[cfg(any(feature = "prerender", test))]
pub mod page_code;
#[cfg(target_arch = "wasm32")]
mod page_text;
#[cfg(target_arch = "wasm32")]
mod pictures;
#[cfg(all(not(target_arch = "wasm32"), any(feature = "prerender", test)))]
pub mod renderer;
pub mod stand_ins;
#[cfg(target_arch = "wasm32")]
mod start;
#[cfg(test)]
mod page_ids_tests;
#[cfg(test)]
pub(crate) mod tests;

pub(crate) use gate::not_known;
pub use in_flight::requests_in_flight;
pub(crate) use in_flight::InFlight;

/// For the crate's own asynchronous code: goes on once the application is attached, at once where
/// nothing is being attached. With a condition, only what fulfils it waits. A macro, so that the
/// module `off` can leave nothing of it.
macro_rules! wait_until_attached {
    () => {
        $crate::attach::attached().await
    };
    (if $condition:expr) => {
        if $condition {
            $crate::attach::attached().await
        }
    };
}
pub(crate) use wait_until_attached;

/// For the REST client: returns the answer the page carries for a request, when it carries one. A
/// macro as above, and so are the next two.
macro_rules! answered_by_the_page {
    ($address:expr, if $condition:expr) => {
        if $condition {
            if let Some(answer) = $crate::prerender::answers::carried($address) {
                return Ok(RawBody::Text(answer));
            }
        }
    };
}
pub(crate) use answered_by_the_page;

/// For the REST client: the result of a block that ends with one or leaves with `?`. On the build
/// machine a failure is noted: a page whose request failed is not published.
macro_rules! noting_failures {
    ($address:expr, $asks:block) => {{
        let result: Result<_, ApiError> = async { $asks }.await;
        if let Err(error) = &result {
            $crate::prerender::answers::failed($address, error);
        }
        result
    }};
}
pub(crate) use noting_failures;

/// For the REST client: keeps an answer for the page that is being drawn on the build machine.
macro_rules! keep_for_the_page {
    ($address:expr, $answer:expr, if $condition:expr) => {
        if let (Ok(RawBody::Text(text)), true) = ($answer, $condition) {
            $crate::prerender::answers::keep($address, text);
        }
    };
}
pub(crate) use keep_for_the_page;

/// Called by [`crate::configure`], on the application's first draw: in a browser, takes part in
/// the attach when the page arrived with its HTML. On the build machine it is noted, because without
/// it the application could never be attached to the page.
pub(crate) fn start() {
    #[cfg(target_arch = "wasm32")]
    start::start();
    #[cfg(not(target_arch = "wasm32"))]
    let _ = SET_UP.try_with(|set_up| set_up.set(true));
}

#[cfg(not(target_arch = "wasm32"))]
thread_local! {
    static SET_UP: std::cell::Cell<bool> = const { std::cell::Cell::new(false) };
}

/// Whether the application has set the crate up.
#[cfg(all(not(target_arch = "wasm32"), any(feature = "prerender", test)))]
fn set_up() -> bool {
    SET_UP.try_with(std::cell::Cell::get).unwrap_or(false)
}
