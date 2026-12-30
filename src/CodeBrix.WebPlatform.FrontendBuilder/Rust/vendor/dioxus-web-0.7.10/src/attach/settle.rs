// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: running the application, unseen, until it comes to rest.

use dioxus_core::VirtualDom;
use futures_util::{pin_mut, select_biased, FutureExt};
use gloo_timers::future::TimeoutFuture;

use crate::dom::WebsysDom;

/// How long one look for more work lasts, in milliseconds.
pub(super) const LOOK: u32 = 4;

/// The same when it has taken long already: what the application waits for wakes it, and there may
/// be nothing to come any more.
pub(super) const LONG_LOOK: u32 = 250;

/// The application is at rest when this many looks in a row found nothing. More than one, because
/// an answer can pass through several tasks before it reaches the page.
const QUIET_LOOKS: usize = 2;

/// How long an application may go on drawing without waiting for anything, in milliseconds.
const DRAWING_LIMIT: f64 = 10_000.0;

/// How long it may take altogether, in milliseconds, before it is said that it takes long. The
/// application may be waiting for ever: nobody is told when a piece of WebAssembly could not be
/// loaded.
const WHOLE_LIMIT: f64 = 30_000.0;

/// How the application came out of a [`settle`].
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(super) enum Settled {
    /// It has come to rest.
    AtRest,
    /// It went on drawing without waiting for anything.
    KeepsDrawing,
    /// It is still waiting for something that is under way.
    StillWaiting,
}

/// Runs the application, which has been drawn once, with every change to the page skipped, until it
/// comes to rest: nothing it waits for is under way and nothing asks to be drawn; or until a limit
/// ends it. It can be called again to go on. `look` is [`LOOK`] or [`LONG_LOOK`].
pub(super) async fn settle(
    virtual_dom: &mut VirtualDom,
    dom: &mut WebsysDom,
    look: u32,
) -> Settled {
    dom.skip_mutations = true;

    let started = js_sys::Date::now();
    let mut last_look = started;
    let mut drawing = 0.0;
    let mut quiet_looks = 0;
    let settled = loop {
        virtual_dom.render_immediate(dom);
        let worked = {
            let work = virtual_dom.wait_for_work().fuse();
            let pause = TimeoutFuture::new(look).fuse();
            pin_mut!(work, pause);
            // The work first: when both are ready there is something to draw.
            select_biased! {
                _ = work => true,
                _ = pause => false,
            }
        };
        let waiting = super::hooks().is_some_and(|hooks| (hooks.waiting)());
        quiet_looks = if worked || waiting { 0 } else { quiet_looks + 1 };
        if quiet_looks == QUIET_LOOKS {
            break Settled::AtRest;
        }

        let now = js_sys::Date::now();
        if !waiting {
            drawing += now - last_look;
        }
        last_look = now;
        if drawing > DRAWING_LIMIT {
            break Settled::KeepsDrawing;
        }
        if now - started > WHOLE_LIMIT {
            break Settled::StillWaiting;
        }
    };

    dom.skip_mutations = false;
    settled
}
