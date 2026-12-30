//! Which helpers had to give a made-up answer while a page was drawn on the build machine.
//!
//! The helpers of [`crate::browser`] whose answer is a plain value have no way to say "not known":
//! [`today`](crate::browser::today) has to name a day. On the build machine such a helper gives a
//! fixed value, the same on every machine, and is noted here. A page it was asked for would say
//! something untrue (the year 1970) to everyone who reads it before the application runs, search
//! engines above all, so it is not a page to publish: the renderer asks [`noted`] and says which
//! helper it was. An application asks the helper's `_if_known` form instead, or waits for
//! [`crate::browser::attached`].

use std::cell::RefCell;

thread_local! {
    static NOTED: RefCell<Vec<&'static str>> = const { RefCell::new(Vec::new()) };
}

/// The helpers that gave a made-up answer so far, each once, by their paths in this crate
/// (`browser::today`). Empty for a page that is fit to be published, and always in a browser.
pub fn noted() -> Vec<&'static str> {
    NOTED.try_with(|noted| noted.borrow().clone()).unwrap_or_default()
}

/// Notes that `helper` has made its answer up.
pub(crate) fn note(helper: &'static str) {
    // In a browser the real answer follows at once, when the application is attached.
    if cfg!(target_arch = "wasm32") || !crate::attach::attaching() {
        return;
    }
    let _ = NOTED.try_with(|noted| {
        let mut noted = noted.borrow_mut();
        if !noted.contains(&helper) {
            noted.push(helper);
        }
    });
}

/// Forgets them (tests share threads when run with one test thread).
#[cfg(test)]
pub(crate) fn forget_for_tests() {
    NOTED.with(|noted| noted.borrow_mut().clear());
}
