// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: the head elements asked for while attaching.

use std::cell::RefCell;

use web_sys::{Element, HtmlHeadElement};

thread_local! {
    static KEPT: RefCell<Vec<(HtmlHeadElement, Element)>> = const { RefCell::new(Vec::new()) };
}

/// Keeps a head element the application asked for while it attaches, instead of adding it: a page
/// that arrived with its HTML has it already.
#[cfg_attr(not(feature = "document"), allow(dead_code))]
pub(crate) fn keep(head: HtmlHeadElement, element: Element) {
    KEPT.with(|kept| kept.borrow_mut().push((head, element)));
}

/// The page that arrived was not the application's own, so its head may lack something too: adds
/// each kept element that the head has no equal of.
pub(super) fn add_missing() {
    for (head, element) in KEPT.take() {
        let nodes = head.child_nodes();
        let there = (0..nodes.length())
            .filter_map(|index| nodes.get(index))
            .any(|node| node.is_equal_node(Some(&element)));
        if !there {
            let _ = head.append_child(&element);
        }
    }
}

/// The page that arrived is the application's own: it has them all.
pub(super) fn forget() {
    KEPT.take();
}
