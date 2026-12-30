//! The crate's part in the attach: what it tells the attach mode of dioxus-web, and what it does
//! when the application is live.

use dioxus_web::attach::{Hooks, Outcome};

use super::{answers, document, gate, page_code, pictures, requests_in_flight};
use crate::{attach, browser};

/// On the application's first draw, before any other component exists or any task runs, so that
/// nothing can have asked too early.
pub(super) fn start() {
    if !dioxus_web::attach::attaching() || attach::attaching() {
        // An ordinary page, or the crate set up a second time.
        return;
    }
    debug_assert_eq!(page_code::ATTRIBUTE, dioxus_web::attach::ATTRIBUTE);
    attach::begin();
    answers::read();
    // Without the hooks nothing would ever end what has just begun.
    dioxus_web::attach::set_hooks(Hooks { waiting, check_page: page_code::check, done });
}

/// Whether an answer or a piece of the application's code is on its way.
fn waiting() -> bool {
    requests_in_flight() > 0 || wasm_splitter::loads_under_way() > 0
}

/// The application is live, on the page that arrived or on its own drawn afresh in its place.
fn done(outcome: &Outcome) {
    answers::forget();
    attach::end();
    browser::set_up_document(document::take());
    gate::ask_again();
    if *outcome == Outcome::Attached {
        // Not in here: the events run the application's handlers.
        wasm_bindgen_futures::spawn_local(pictures::tell_again());
    }
}
