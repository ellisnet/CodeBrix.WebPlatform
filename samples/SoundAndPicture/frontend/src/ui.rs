//! The few pieces of page every page uses (Tailwind classes only: the site's policy allows no inline styles), and the
//! part of a page that exists only where WebGPU works.

use codebrix_webgpu::WebGpuBoundary;
use dioxus::prelude::*;

/// A page's title and what it shows.
#[component]
pub fn PageHead(title: String, children: Element) -> Element {
    rsx! {
        h1 { class: "text-2xl font-semibold text-white", "{title}" }
        div { class: "mt-2 max-w-3xl space-y-2 text-sm text-slate-300", {children} }
    }
}

/// A titled group of controls and read-outs.
#[component]
pub fn Panel(title: String, children: Element) -> Element {
    rsx! {
        section { class: "mt-4 rounded-lg bg-slate-900 p-4 ring-1 ring-white/10",
            h2 { class: "text-base font-semibold text-white", "{title}" }
            div { class: "mt-2 space-y-1", {children} }
        }
    }
}

/// The canvases of a page: made only where WebGPU works; elsewhere a panel that says so (the sound still plays).
#[component]
pub fn Pictures(children: Element) -> Element {
    rsx! {
        WebGpuBoundary {
            fallback: |reason: codebrix_webgpu::GpuUnavailable| rsx! {
                div { id: "no-webgpu", class: "mt-4 rounded-lg bg-slate-900 p-4 text-sm text-amber-200 ring-1 ring-white/10",
                    "WebGPU is not available in this browser ({reason.advice()}), so the pictures are not drawn; the sound and the timeline work as without them."
                }
            },
            {children}
        }
    }
}

/// The class of a button.
pub const BUTTON: &str = "rounded-md bg-sky-700 px-3 py-1 text-sm text-white hover:bg-sky-600 disabled:bg-slate-600";

/// The class of a quieter button.
pub const BUTTON_QUIET: &str = "rounded-md bg-slate-800 px-3 py-1 text-sm text-slate-100 ring-1 ring-white/10 hover:bg-slate-700";

/// The class of a line of numbers.
pub const READOUT: &str = "font-mono text-xs text-slate-300";

/// The class of a canvas: a size from the page's CSS (the surface follows the displayed size).
pub const CANVAS: &str = "aspect-video w-full touch-none select-none rounded-lg ring-1 ring-white/10 focus-visible:outline-2 focus-visible:outline-sky-400";

/// A row of controls.
#[component]
pub fn Row(children: Element) -> Element {
    rsx! { div { class: "flex flex-wrap items-center gap-2", {children} } }
}
