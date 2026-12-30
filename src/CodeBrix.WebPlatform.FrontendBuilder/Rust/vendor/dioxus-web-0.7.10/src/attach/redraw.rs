// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: the application's page drawn afresh in place.

use dioxus_core::VirtualDom;
use web_sys::Element;

/// Puts the page the application has drawn where the page that arrived stands, in one step: as
/// HTML, with the marks the binding needs, written by the renderer that writes prerendered pages.
/// The application does not start again; nothing it knows is lost and nothing is asked again.
pub(super) fn redraw(virtual_dom: &VirtualDom, root: &Element) {
    root.set_inner_html(&dioxus_ssr::pre_render(virtual_dom));
    super::head::add_missing();
}
