// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: the attach itself, from the first draw to the last hook.

use dioxus_core::VirtualDom;
use wasm_bindgen::JsCast;
use web_sys::Element;

use super::settle::{settle, Settled, LONG_LOOK, LOOK};
use super::{bind, check, head, hooks, redraw, Outcome, Phase, ATTRIBUTE, PHASE};
use crate::dom::WebsysDom;

/// Attaches the application to the page that arrived with its HTML. False when it did not arrive
/// so: then nothing has happened, and the application is still to be drawn.
pub(crate) async fn run(virtual_dom: &mut VirtualDom, dom: &mut WebsysDom) -> bool {
    let arrived = dom.root.dyn_ref::<Element>().and_then(|root| {
        let mark = root.get_attribute(ATTRIBUTE)?;
        Some((root.clone(), mark))
    });
    let Some((root, mark)) = arrived else {
        PHASE.with(|phase| phase.set(Phase::Over));
        return false;
    };
    PHASE.with(|phase| phase.set(Phase::Attaching));

    dom.skip_mutations = true;
    virtual_dom.rebuild(dom);
    let mut settled = settle(virtual_dom, dom, LOOK).await;
    if settled == Settled::StillWaiting && !fits(virtual_dom, &root, &mark) {
        // The page on screen is whole and can be read, and its links are ordinary links. The
        // application's own is not finished: drawn in its place now, it would take away what the
        // visitor is reading, and on a slow connection only to bring it back a little later.
        web_sys::console::warn_1(
            &"The application is not attached to this page yet: it is still waiting for an answer \
              or for a piece of its code. The page stays as it arrived until that is there."
                .into(),
        );
        while settled == Settled::StillWaiting && !fits(virtual_dom, &root, &mark) {
            settled = settle(virtual_dom, dom, LONG_LOOK).await;
        }
    }

    let Some(places) = bind::Places::of(virtual_dom) else {
        // A part of the application's page has no node of its own, so nothing can be bound: not to
        // the page that arrived, and not to one drawn afresh. An application that ran on would
        // change nodes that are not there, so it stops here, for good.
        web_sys::console::error_1(
            &"The application could not be attached to this page, and has been stopped: a part of \
              what it draws was not there when it came to rest. The page stays readable as it \
              arrived, and its links are ordinary links. Do not prerender this page."
                .into(),
        );
        return std::future::pending().await;
    };

    let outcome = match check::refusal(virtual_dom, &root, &mark, &places) {
        None => Outcome::Attached,
        Some(refusal) => {
            let reason = if settled == Settled::KeepsDrawing {
                format!("the application kept drawing and did not come to rest, and {refusal}")
            } else {
                refusal
            };
            redraw::redraw(virtual_dom, &root);
            web_sys::console::warn_1(
                &format!(
                    "The page was drawn afresh in place, not attached to as it arrived: {reason}"
                )
                .into(),
            );
            Outcome::Redrawn { reason }
        }
    };
    // CodeBrix change: whether something is behind a fallback, which the binding has to know.
    places.bind(dom, virtual_dom.suspended_tasks_remaining());
    let _ = root.remove_attribute(ATTRIBUTE);
    head::forget();

    PHASE.with(|phase| phase.set(Phase::Over));
    if let Some(hooks) = hooks() {
        (hooks.done)(&outcome);
    }
    // What the binding left to do: properties, and the mounted events, whose handlers are the
    // application's own code and find it attached.
    dom.flush_edits();
    true
}

/// Whether the page the application has drawn so far is already the one that arrived: what it still
/// waits for makes no difference to the page then.
fn fits(virtual_dom: &VirtualDom, root: &Element, mark: &str) -> bool {
    bind::Places::of(virtual_dom)
        .is_some_and(|places| check::refusal(virtual_dom, root, mark, &places).is_none())
}
