//! What happened to a picture before the application was attached is told to it again.
//!
//! A picture of a page that arrived with its HTML begins to load at once, and may be there, or have
//! failed, before the application is bound to the page. The browser said so once, with a `load` or
//! an `error` event, and nobody was listening: an application that waits for that event would wait
//! for ever. So, once the application is attached, every picture that is already complete is sent
//! its event again, and the application's own handler runs.
//!
//! Not where the page was drawn afresh: its pictures are new, and their events are still to come.

use wasm_bindgen::JsCast;
use web_sys::{Event, HtmlImageElement};

/// Sends every picture that is already complete its event again. To be run in a task of its own,
/// after the attach: the events run the application's handlers.
pub(super) async fn tell_again() {
    for picture in complete_pictures() {
        // A width says that it loaded. None says that it failed, or that it is a drawing without a
        // size of its own; only then is the browser asked whether it can be shown.
        let loaded = picture.natural_width() > 0 || wasm_bindgen_futures::JsFuture::from(picture.decode()).await.is_ok();
        // It may have been given another address meanwhile, whose own event is still to come.
        if !picture.complete() {
            continue;
        }
        if let Ok(event) = Event::new(if loaded { "load" } else { "error" }) {
            let _ = picture.dispatch_event(&event);
        }
    }
}

/// The page's pictures that are done, one way or the other. One without an address never had an
/// event, and one still loading (or, far down the page, not begun) has its own still to come.
fn complete_pictures() -> Vec<HtmlImageElement> {
    let document = web_sys::window().and_then(|window| window.document());
    let Some(pictures) = document.and_then(|document| document.query_selector_all("img").ok()) else {
        return Vec::new();
    };
    (0..pictures.length())
        .filter_map(|index| pictures.item(index)?.dyn_into::<HtmlImageElement>().ok())
        .filter(|picture| picture.complete() && !picture.current_src().is_empty())
        .collect()
}
