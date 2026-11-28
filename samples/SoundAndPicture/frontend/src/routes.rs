//! The pages, inside the one layout (`SiteLayout`), in the order of the navigation.

use dioxus::prelude::*;

use crate::layout::SiteLayout;
use crate::pages::graphics_only::GraphicsOnly;
use crate::pages::hits::Hits;
use crate::pages::positional::Positional;
use crate::pages::timeline::Timeline;
use crate::pages::visualizer::Visualizer;
use crate::selftest::SelfTest;

/// The pages.
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(SiteLayout)]
        #[route("/")]
        Timeline {},
        #[route("/visualizer")]
        Visualizer {},
        #[route("/hits")]
        Hits {},
        #[route("/positional")]
        Positional {},
        #[route("/graphics-only")]
        GraphicsOnly {},
        #[route("/self-test")]
        SelfTest {},
}
