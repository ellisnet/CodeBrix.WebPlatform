//! Draws a page until it is finished, the way a browser does: what is due is run, what has changed
//! is drawn again, and the page is at rest when no request is under way and nothing asks to be
//! drawn. The browser goes by the same rule before the application is attached (dioxus-web's attach
//! mode), so both stop at the same page.
//!
//! Dioxus has a way of its own to write a page on a server. It is not used: it leaves out
//! everything a page does not suspend on, such as a navigation bar whose entries arrive a little
//! later.

use std::rc::Rc;
use std::time::{Duration, Instant};

use dioxus::dioxus_core::{NoOpMutations, VirtualDom};
use dioxus::prelude::Element;
use dioxus_document::Document;
use dioxus_history::{History, MemoryHistory};

use super::order::Order;
use crate::prerender::document::KeptDocument;
use crate::prerender::{in_flight, requests_in_flight};

/// How long nothing may happen for a look at the page to count as quiet.
const LOOK: Duration = Duration::from_millis(4);

/// How many quiet looks in a row are rest: one alone could fall between an answer and the draw it
/// causes.
const QUIET_LOOKS: u32 = 2;

/// A page at rest.
pub(super) struct Drawn {
    pub dom: VirtualDom,
    /// Where the application has gone, as the router was told.
    pub history: Rc<MemoryHistory>,
}

/// Draws the page of the order. What comes back instead of a page completes "the page ... is not
/// prerendered: ".
pub(super) async fn draw(app: fn() -> Element, order: &Order) -> Result<Drawn, String> {
    let mut history = MemoryHistory::with_initial_path(&order.page);
    if !order.base_path.is_empty() {
        history = history.with_prefix(&order.base_path);
    }
    let history = Rc::new(history);
    let mut dom = VirtualDom::new(app);
    dom.provide_root_context(history.clone() as Rc<dyn History>);
    dom.provide_root_context(Rc::new(KeptDocument) as Rc<dyn Document>);

    let began = Instant::now();
    let mut waited_last = began;
    let mut quiet = 0;
    dom.rebuild_in_place();
    while quiet < QUIET_LOOKS {
        dom.render_immediate(&mut NoOpMutations);
        // Otherwise a page that always has something to draw would keep the answers from arriving.
        tokio::task::yield_now().await;
        let something_happened = tokio::time::timeout(LOOK, dom.wait_for_work()).await.is_ok();
        let now = Instant::now();
        if requests_in_flight() > 0 {
            waited_last = now;
            quiet = 0;
        } else if something_happened {
            quiet = 0;
        } else {
            quiet += 1;
        }
        // Nobody has to wait so long for a page that only draws.
        let drawing_for_ever = now - waited_last > order.limit / 3;
        if drawing_for_ever || now - began > order.limit {
            return Err(never_at_rest(order.limit));
        }
    }
    Ok(Drawn { dom, history })
}

fn never_at_rest(limit: Duration) -> String {
    let mut awaited = in_flight::awaited();
    awaited.dedup();
    if awaited.is_empty() {
        return "it never comes to rest: something in it asks to be drawn again and again. A component or an effect must not write \
                a signal that it also reads, and a task that repeats itself has to wait for \
                codebrix_webplatform::browser::attached() first"
            .to_string();
    }
    format!("after {} seconds it was still waiting for the backend's answer to {}", limit.as_secs(), awaited.join(", "))
}
