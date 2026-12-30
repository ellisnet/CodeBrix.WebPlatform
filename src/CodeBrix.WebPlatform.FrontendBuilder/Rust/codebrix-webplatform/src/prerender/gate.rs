//! Holding back what only a browser can answer until the application is attached.
//!
//! A helper that can wait for its answer waits (`wait_until_attached!`). One that cannot asks [`not_known`]: while that says
//! yes, it gives its "not known" answer, and the component (or the memo, the effect, the resource)
//! that asked it while drawing is run again once the application is attached, exactly as if the
//! answer were a signal that has changed. On the build machine that moment never comes.

use dioxus::dioxus_core::{ReactiveContext, Subscribers};

use crate::attach;

thread_local! {
    /// Who was told "not known".
    static ASKED: Subscribers = Subscribers::new();
}

/// Whether the application is still being attached, so that a question only a browser can answer
/// has to stay open. Whoever asks while drawing is asked again when it is over ([`ask_again`]).
pub(crate) fn not_known() -> bool {
    if !attaching() {
        return false;
    }
    if let Some(asker) = ReactiveContext::current() {
        let _ = ASKED.try_with(|asked| asker.subscribe(asked.clone()));
    }
    true
}

/// Whether the application is being attached. In a browser also before its first draw, when the
/// crate has not been set up yet and only the page itself can say that it arrived with its HTML.
pub(super) fn attaching() -> bool {
    #[cfg(target_arch = "wasm32")]
    if dioxus_web::attach::attaching() {
        return true;
    }
    attach::attaching()
}

/// Runs everyone again who was told "not known". For the end of the attach.
#[cfg(any(target_arch = "wasm32", test))]
pub(crate) fn ask_again() {
    // Marked after the list has been released: what is marked may change it.
    let mut askers = Vec::new();
    let _ = ASKED.try_with(|asked| asked.visit(|asker| askers.push(*asker)));
    for asker in askers {
        asker.mark_dirty();
    }
}
