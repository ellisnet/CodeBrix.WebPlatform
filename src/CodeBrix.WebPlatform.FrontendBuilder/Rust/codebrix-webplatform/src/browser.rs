//! The browser facilities every platform application needs, reached through the `web-sys` /
//! `js-sys` Rust bindings: the page's origin and title, the query the page was opened with, the
//! local date and clock, navigation, sleeping and whether WebGPU has an adapter. No JavaScript is
//! written here, and none is generated from text at run time.
//!
//! PRERENDERED PAGES. A page can be drawn ahead of time by the application itself, on the machine
//! that builds the site; in the visitor's browser the application is then attached to it, which
//! works when it draws the same page. So what only a browser can answer stays open on both sides
//! until the application is attached:
//!
//! - [`sleep_ms`] and [`has_webgpu_adapter`] wait for it;
//! - [`origin`], [`local_time`], [`today_if_known`] and [`local_hour_if_known`] answer "not known"
//!   until then. A component that asked one of them while it was drawn is drawn again afterwards,
//!   with the answer. A value that was only kept (from `use_hook`, or from a spawned task) is not
//!   asked for again: ask in the component's body, or await [`attached`] first;
//! - [`today`] and [`local_hour`] cannot say "not known": a page that asks them while it is drawn
//!   is not prerendered;
//! - [`set_title`] and [`set_document_classes`] take effect once it is attached (the page arrived
//!   with its own).
//!
//! AN APPLICATION THAT ASKS THE BROWSER ITSELF - the window's size, a media query, the storage, who
//! is signed in - awaits [`attached`] first, or asks [`attaching`] and draws its "not known" state.
//! On any other page nothing is ever being attached, and all of this is as if it were not there.
//! Outside a browser nothing here fails: what it would ask of a browser is simply not known.

use std::cell::OnceCell;

use wasm_bindgen::{JsCast, JsValue};

use crate::dates::Date;
use crate::prerender;

pub use crate::attach::attached;

thread_local! {
    /// The query string of the address the page was opened with, once it has been read.
    static OPENED_QUERY: OnceCell<String> = const { OnceCell::new() };
}

/// The browser's window. `None` outside a browser, where the binding itself would panic.
fn window() -> Option<web_sys::Window> {
    #[cfg(target_arch = "wasm32")]
    return web_sys::window();
    #[cfg(not(target_arch = "wasm32"))]
    return None;
}

/// The browser's clock. `None` outside a browser, where the binding itself would panic, and where
/// the time (and the time zone) would be another on every machine.
fn clock() -> Option<js_sys::Date> {
    #[cfg(target_arch = "wasm32")]
    return Some(js_sys::Date::new_0());
    #[cfg(not(target_arch = "wasm32"))]
    return None;
}

/// Whether the application is still being attached to a page that arrived already drawn, for code
/// that cannot await [`attached`]. True for good on the build machine, where such pages are drawn;
/// false on any other page.
///
/// A component that asks while it is drawn is drawn again once the application is attached (so is
/// a memo, an effect or a resource run again):
///
/// ```ignore
/// let wide = (!browser::attaching()).then(window_is_wide); // None: not known yet
/// ```
pub fn attaching() -> bool {
    prerender::not_known()
}

/// `window.location.origin`, e.g. `https://app.example`. Empty outside a browser, and while the
/// application is being attached to a prerendered page (the machine that drew it does not know
/// where the site will be): an address made of it and a path is then the path alone, which leads
/// to the same place.
pub fn origin() -> String {
    if prerender::not_known() {
        return String::new();
    }
    page_origin()
}

/// The page's origin, for the platform's own requests, which need it at any time. Empty outside a
/// browser.
pub(crate) fn page_origin() -> String {
    window()
        .and_then(|w| w.location().origin().ok())
        .unwrap_or_default()
}

/// Sets the page title (`document.title`) through the DOM binding, and only when it changes.
///
/// Use this instead of Dioxus's `document::Title` component: that one sets the title by running
/// script text, which the Content-Security-Policy a platform site is served with forbids (the
/// browser refuses it and logs a violation). Call it from a page's component, for example in
/// `use_effect` or straight from the component body.
///
/// Where a page is prerendered, the title it sets last is written into it; while the application
/// is being attached to such a page, the title waits until it is live.
pub fn set_title(title: &str) {
    if !prerender::document::keep_title(title) {
        write_title(title);
    }
}

fn write_title(title: &str) {
    if let Some(document) = window().and_then(|w| w.document()) {
        if document.title() != title {
            document.set_title(title);
        }
    }
}

/// Puts these classes on `<html>` and `<body>`, the two elements an application does not draw
/// itself, in place of those they have: each text is the value of a `class` attribute. Call it from
/// the component that frames every page.
///
/// Where a page is prerendered, the classes are written into it, so that it is right from its first
/// paint; while the application is being attached to such a page, they wait until it is live. An
/// application that is prerendered therefore sets them here and not through the browser's bindings.
pub fn set_document_classes(html: &str, body: &str) {
    if !prerender::document::keep_classes(html, body) {
        write_classes(html, body);
    }
}

fn write_classes(html: &str, body: &str) {
    let Some(document) = window().and_then(|w| w.document()) else {
        return;
    };
    let elements = [(document.document_element(), html), (document.body().map(Into::into), body)];
    for (element, classes) in elements {
        if let Some(element) = element.filter(|element: &web_sys::Element| element.class_name() != classes) {
            element.set_class_name(classes);
        }
    }
}

/// Sets what was kept while the application was being attached.
#[cfg(all(target_arch = "wasm32", feature = "prerender"))]
pub(crate) fn set_up_document(kept: prerender::document::PageDocument) {
    if let Some(title) = kept.title {
        write_title(&title);
    }
    if let Some(classes) = kept.classes {
        write_classes(&classes.html, &classes.body);
    }
}

/// The browser's local hour, 0-23.
///
/// Outside a browser, and while the application is being attached to a prerendered page, there is
/// none and the answer is 0; a page that asks for it while it is drawn is not prerendered. Ask
/// [`local_hour_if_known`] on such a page.
pub fn local_hour() -> u32 {
    local_hour_if_known().unwrap_or_else(|| {
        prerender::stand_ins::note("browser::local_hour");
        0
    })
}

/// The browser's local hour, 0-23, or `None` when it is not known: outside a browser, and while the
/// application is being attached to a prerendered page (a component that asks is drawn again
/// afterwards).
pub fn local_hour_if_known() -> Option<u32> {
    if prerender::not_known() {
        return None;
    }
    clock().map(|now| now.get_hours())
}

/// The browser's local time of day (`14:05`) of an ISO-8601 instant such as
/// `2026-11-18T13:05:00Z`, or empty when the text is not one. Empty too when the browser's time
/// zone is not known: outside a browser, and while the application is being attached to a
/// prerendered page (a component that asks is drawn again afterwards).
pub fn local_time(instant: &str) -> String {
    if prerender::not_known() || clock().is_none() {
        return String::new();
    }
    let date = js_sys::Date::new(&js_sys::JsString::from(instant));
    if date.get_time().is_nan() {
        return String::new();
    }
    clock_text(date.get_hours(), date.get_minutes())
}

/// `hh:mm`, both with two digits.
fn clock_text(hours: u32, minutes: u32) -> String {
    format!("{hours:02}:{minutes:02}")
}

/// The browser's local calendar date.
///
/// Outside a browser, and while the application is being attached to a prerendered page, there is
/// none and the answer is 1 January 1970; a page that asks for it while it is drawn is not
/// prerendered. Ask [`today_if_known`] on such a page.
pub fn today() -> Date {
    today_if_known().unwrap_or_else(|| {
        prerender::stand_ins::note("browser::today");
        Date { year: 1970, month: 1, day: 1 }
    })
}

/// The browser's local calendar date, or `None` when it is not known: outside a browser, and while
/// the application is being attached to a prerendered page (a component that asks is drawn again
/// afterwards).
pub fn today_if_known() -> Option<Date> {
    if prerender::not_known() {
        return None;
    }
    clock().and_then(|now| Date::new(now.get_full_year() as i32, now.get_month() + 1, now.get_date()))
}

/// Sends the browser to a same-origin address (`location.assign`). For a download the server
/// answers with `Content-Disposition: attachment`, so the page stays where it is. Does nothing
/// outside a browser.
pub fn navigate(path: &str) {
    if let Some(window) = window() {
        let _ = window.location().assign(&format!("{}{}", page_origin(), path));
    }
}

/// Keeps the query string of the address the page was opened with (`window.location.search`,
/// such as `?view=north&stats`), so that [`opened_query`] and [`opened_query_value`] give it later.
///
/// Call it FIRST in `main`, before `codebrix_webplatform::launch`: when the router starts, it replaces the
/// browser's address with the route's own form whenever the two differ, and the query of a route
/// that declares none is lost then. Calling it again changes nothing; the first query is kept.
pub fn capture_opened_query() {
    remember_opened_query(current_query);
}

/// The query string the page was opened with, `?` included (`?view=north&stats`), or empty for
/// none: what [`capture_opened_query`] kept. Before any capture it captures the current one, which
/// is the opened one only while the router has not started.
///
/// The query belongs to the address, as the path does, so it is known at any time. A page is
/// prerendered for its address without a query; when it draws something else for the query it was
/// opened with, it is another page, and is drawn afresh in place.
pub fn opened_query() -> String {
    remember_opened_query(current_query)
}

/// One value of the query string the page was opened with ([`opened_query`]), decoded:
/// `Some("north")` for `?view=north`, `Some("")` for a name given without a value (`?stats`),
/// `None` when the name is not there.
pub fn opened_query_value(name: &str) -> Option<String> {
    crate::query::value(&opened_query(), name)
}

/// The kept query, reading it with `read` when nothing is kept yet.
fn remember_opened_query(read: impl FnOnce() -> String) -> String {
    OPENED_QUERY.with(|kept| kept.get_or_init(read).clone())
}

/// `window.location.search`. Empty outside a browser.
fn current_query() -> String {
    window()
        .and_then(|w| w.location().search().ok())
        .unwrap_or_default()
}

/// Whether the browser gives this page a WebGPU adapter: `navigator.gpu` exists AND
/// `navigator.gpu.requestAdapter()` resolves to an adapter. `navigator.gpu` alone does not tell:
/// a browser can have it and still give no adapter (Chrome on Linux without its WebGPU flags).
///
/// It asks through `js-sys` reflection, so a page that only wants to know (to show a notice
/// instead of a WebGPU canvas, or to choose which piece to load) pulls in no WebGPU bindings.
/// False outside a browser and when the request fails. While the application is being attached to a
/// prerendered page it waits, and on the machine that draws such a page there is no answer at all.
pub async fn has_webgpu_adapter() -> bool {
    prerender::wait_until_attached!();
    let Some(window) = window() else {
        return false;
    };
    let Some(gpu) = property(window.as_ref(), "navigator").and_then(|n| property(&n, "gpu")) else {
        return false;
    };
    let Some(request) = property(&gpu, "requestAdapter").and_then(|f| f.dyn_into::<js_sys::Function>().ok()) else {
        return false;
    };
    let Some(promise) = request
        .call0(&gpu)
        .ok()
        .and_then(|p| p.dyn_into::<js_sys::Promise>().ok())
    else {
        return false;
    };
    match wasm_bindgen_futures::JsFuture::from(promise).await {
        Ok(adapter) => is_present(&adapter),
        Err(_) => false,
    }
}

/// `target[name]`, when it is neither `undefined` nor `null`.
fn property(target: &JsValue, name: &str) -> Option<JsValue> {
    js_sys::Reflect::get(target, &JsValue::from_str(name))
        .ok()
        .filter(is_present)
}

fn is_present(value: &JsValue) -> bool {
    !value.is_undefined() && !value.is_null()
}

/// Resolves after `ms` milliseconds (a `setTimeout` wrapped in a promise).
///
/// While the application is being attached to a prerendered page no time passes: the milliseconds
/// begin when it is attached, and on the machine that draws such a page it never resolves. In any
/// other program outside a browser it resolves at once.
pub async fn sleep_ms(ms: i32) {
    prerender::wait_until_attached!();
    let Some(window) = window() else {
        return;
    };
    let promise = js_sys::Promise::new(&mut |resolve, _reject| {
        let _ = window.set_timeout_with_callback_and_timeout_and_arguments_0(&resolve, ms);
    });
    let _ = wasm_bindgen_futures::JsFuture::from(promise).await;
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_first_query_kept_is_the_opened_one() {
        assert_eq!(remember_opened_query(|| "?view=north&stats".to_string()), "?view=north&stats");
        assert_eq!(remember_opened_query(|| "".to_string()), "?view=north&stats");
        assert_eq!(remember_opened_query(|| panic!("read again")), "?view=north&stats");
    }

    #[test]
    fn the_clock_text_has_two_digits_for_hours_and_minutes() {
        assert_eq!(clock_text(9, 5), "09:05");
        assert_eq!(clock_text(23, 59), "23:59");
        assert_eq!(clock_text(0, 0), "00:00");
    }
}
