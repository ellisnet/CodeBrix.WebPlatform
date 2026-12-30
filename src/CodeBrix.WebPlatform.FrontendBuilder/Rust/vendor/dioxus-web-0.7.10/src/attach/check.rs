// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: whether the page that arrived is the application's own.

use dioxus_core::VirtualDom;
use web_sys::Element;

use super::bind::Places;

/// `NodeFilter.SHOW_COMMENT`.
const COMMENTS: u32 = 0x80;

/// Said when the page is not whole any more.
const CHANGED: &str = "Something changed the page on its way or in the browser: a proxy that \
                       shortens pages, or an add-on of the browser.";

/// Why the application must not be bound to the page that arrived in `root`; none when it may be.
///
/// Two things have to hold: the page the application has drawn is the page that was written, which
/// the hook answers from the mark that was written with it; and what was written is still there. A
/// proxy or a browser's add-on may have taken elements away, or the comments that mark the texts.
pub(super) fn refusal(
    virtual_dom: &VirtualDom,
    root: &Element,
    mark: &str,
    places: &Places,
) -> Option<String> {
    let Some(hooks) = super::hooks() else {
        return Some(
            "nobody could say whether the page is the application's own, because \
             dioxus_web::attach::set_hooks was not called during the first draw. Call it there."
                .to_string(),
        );
    };
    if let Err(reason) = (hooks.check_page)(virtual_dom, mark) {
        return Some(reason);
    }

    let elements = root
        .query_selector_all("[data-node-hydration]")
        .map_or(0, |found| found.length());
    if elements != places.elements {
        return Some(format!(
            "the page that arrived holds {elements} of the {} elements the application has to \
             bind. {CHANGED}",
            places.elements
        ));
    }

    // At least as many: HTML the application writes as it is may hold comments of its own.
    let wanted = 2 * places.texts + places.placeholders;
    let comments = count_comments(root, wanted);
    if comments < wanted {
        return Some(format!(
            "the page that arrived holds {comments} of the {wanted} comments that mark its texts \
             and empty places. {CHANGED}"
        ));
    }
    None
}

/// How many comments are in `root`, as far as `enough`.
fn count_comments(root: &Element, enough: u32) -> u32 {
    let document = root.owner_document();
    let Some(walker) = document.and_then(|document| {
        document
            .create_tree_walker_with_what_to_show(root, COMMENTS)
            .ok()
    }) else {
        return 0;
    };
    let mut found = 0;
    while found < enough && matches!(walker.next_node(), Ok(Some(_))) {
        found += 1;
    }
    found
}
