//! What stands in for the module `prerender` in a browser build without the cargo feature of that
//! name: the same names, each saying at once that there is no prerendering. The crate's other
//! modules use them without a condition of their own, and nothing of them is left in the program.

/// Nothing is ever being attached: there is nothing to wait for, and no `await` either, which would
/// cost a state of the task around it. A condition is compiled, so that it is checked, and never
/// asked.
macro_rules! wait_until_attached {
    () => {};
    (if $condition:expr) => {
        let _ = || $condition;
    };
}
pub(crate) use wait_until_attached;

/// No page carries an answer.
macro_rules! answered_by_the_page {
    ($address:expr, if $condition:expr) => {};
}
pub(crate) use answered_by_the_page;

/// Nobody notes a failure: the block stands in the function as if it were written there.
macro_rules! noting_failures {
    ($address:expr, $asks:block) => {
        $asks
    };
}
pub(crate) use noting_failures;

/// Nobody writes an answer into a page.
macro_rules! keep_for_the_page {
    ($address:expr, $answer:expr, if $condition:expr) => {};
}
pub(crate) use keep_for_the_page;

/// Everything a browser can answer is known.
#[inline(always)]
pub(crate) fn not_known() -> bool {
    false
}

#[inline(always)]
pub(crate) fn start() {}

/// A request that nobody counts.
#[derive(Default)]
pub(crate) struct InFlight;

impl InFlight {
    #[inline(always)]
    pub(crate) fn begin(_address: &str) -> InFlight {
        InFlight
    }

    #[inline(always)]
    pub(crate) fn set(&mut self, _in_flight: bool) {}
}

pub(crate) mod answers {
    //! Nobody notes a failure.

    #[inline(always)]
    pub(crate) fn failed(_address: &str, _error: &crate::api::ApiError) {}
}

pub(crate) mod document {
    //! Nothing the page asks of its document is kept.

    #[inline(always)]
    pub(crate) fn keep_title(_title: &str) -> bool {
        false
    }

    #[inline(always)]
    pub(crate) fn keep_classes(_html: &str, _body: &str) -> bool {
        false
    }
}

pub(crate) mod stand_ins {
    //! Every answer is a real one.

    #[inline(always)]
    pub(crate) fn note(_helper: &'static str) {}
}
