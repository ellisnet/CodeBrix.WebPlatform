// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: the attach mode, its state and its interface.

//! Settle, then attach: how an application takes over a page that arrived with its HTML.
//!
//! A page can be drawn ahead of time by the same application, compiled for the machine that builds
//! the site, and arrive finished in the root element, which then carries the attribute
//! `data-attach`. Such a page is not drawn again. The application runs with every change to the
//! page skipped until it comes to rest, having drawn in its own memory the page that is already on
//! screen; the two are compared; and its nodes are bound to the elements that are there.
//!
//! This is not hydration as the `hydrate` feature does it. That binds after the application's
//! FIRST draw, which for a page that loads its data in tasks is the "loading" state, and it needs
//! a page drawn in Dioxus's server mode, which leaves out everything a page does not suspend on.
//!
//! What this crate cannot know comes in through [`Hooks`]: whether anything the application waits
//! for is under way, and whether the page that arrived is the page the application drew. Without
//! the attribute nothing here does anything, and the application starts as it always does.

// CodeBrix change: running the application, unseen, until it comes to rest.
mod settle;
// CodeBrix change: the places of the application's page, and their binding.
mod bind;
// CodeBrix change: which node an ordinary draw would have left each number with. Public for its test,
// which runs on the build machine; not for applications.
#[doc(hidden)]
pub mod drawn;
// CodeBrix change: whether the page that arrived is the application's own.
mod check;
// CodeBrix change: the head elements asked for while attaching.
pub(crate) mod head;
// CodeBrix change: the application's page drawn afresh in place.
mod redraw;
// CodeBrix change: the attach itself.
mod start;

pub(crate) use start::run;

use std::cell::{Cell, RefCell};

use dioxus_core::VirtualDom;

/// The attribute of the root element that says the page arrived with its HTML. Its value belongs
/// to whoever wrote the page and to [`Hooks::check_page`]; this crate only hands it on.
pub const ATTRIBUTE: &str = "data-attach";

/// What the attach mode has to be told by the code around the application.
#[derive(Clone, Copy)]
pub struct Hooks {
    /// Whether something the application waits for is under way that is not work of its own: a
    /// request without its answer, a piece of WebAssembly being loaded. Asked again and again; the
    /// application has not come to rest while it says yes.
    pub waiting: fn() -> bool,
    /// Whether the page the application has drawn (in its own memory) is the page that arrived,
    /// whose root element carried the given value of `data-attach`. When it is not, the answer
    /// says why, in words that go to the browser's console.
    pub check_page: fn(&VirtualDom, &str) -> Result<(), String>,
    /// Called once, when the attach is over and the application is live, before it draws again.
    pub done: fn(&Outcome),
}

/// How an attach ended.
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Outcome {
    /// The application is bound to the elements that arrived.
    Attached,
    /// The page that arrived was not the application's own, so the application has drawn its page
    /// afresh in its place, and is bound to that.
    Redrawn {
        /// Why, in words.
        reason: String,
    },
}

#[derive(Clone, Copy, PartialEq)]
enum Phase {
    /// The application has not been started.
    BeforeStart,
    /// The page arrived with its HTML and the application is not bound to it yet.
    Attaching,
    /// The application is live, or the page did not arrive with its HTML.
    Over,
}

thread_local! {
    static PHASE: Cell<Phase> = const { Cell::new(Phase::BeforeStart) };
    static HOOKS: RefCell<Option<Hooks>> = const { RefCell::new(None) };
}

/// Sets the hooks. Call it at the latest during the application's first draw. Without them a page
/// that arrived with its HTML cannot be checked, and is drawn afresh.
pub fn set_hooks(hooks: Hooks) {
    HOOKS.with(|slot| *slot.borrow_mut() = Some(hooks));
}

/// Whether the page arrived with its HTML and the application is not bound to it yet. May be asked
/// before the application is started.
pub fn attaching() -> bool {
    match PHASE.with(Cell::get) {
        Phase::BeforeStart => page_is_marked(),
        phase => phase == Phase::Attaching,
    }
}

fn page_is_marked() -> bool {
    let document = web_sys::window().and_then(|window| window.document());
    let marked = document
        .and_then(|document| document.query_selector(&format!("[{ATTRIBUTE}]")).ok())
        .flatten();
    marked.is_some()
}

fn hooks() -> Option<Hooks> {
    HOOKS.with(|slot| *slot.borrow())
}
