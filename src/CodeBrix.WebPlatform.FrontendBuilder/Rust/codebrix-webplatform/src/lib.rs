//! The shared frontend code of the CodeBrix.WebPlatform web application platform.
//!
//! Every platform frontend compiles this crate in. The Rust client code that is generated from an
//! application's backend calls into [`api`] (one function per REST endpoint) and [`signalr`] (one
//! type per SignalR hub); an application's own pages use [`dates`], [`query`] and [`browser`]
//! directly, and [`signalr`] for anything the generated hub types do not offer.
//!
//! An application starts with [`launch`], in the browser and on the machine that draws its pages ahead
//! of time alike. It sets the crate up once, on its first render, with ONE call: the generated
//! `configure_platform` (in the client code generated from its backend), which fills in what the
//! backend declares - its request marker and where an expired session is renewed - and calls
//! [`configure`] with a [`PlatformConfig`]. That sets up the REST client and the SignalR client
//! together. Code the crate runs on its own tasks (hub handlers, the session refresh) runs inside
//! the application's Dioxus runtime; the application need do nothing for it.
//!
//! [`browser`] holds what every platform page needs from the browser and cannot get from Dioxus
//! under the platform's Content-Security-Policy, the page title above all ([`browser::set_title`]).
//!
//! [`timeline`] is the shared timeline pictures and sound follow: the clock and sound provider
//! traits and the registry through which the platform's family packages (an audio library, a
//! graphics library) find each other without naming each other. Nothing is registered unless an
//! application uses such a package, and then nothing else in the platform changes. Like [`dates`],
//! it is the module of the browser-free types crate, re-exported: one module, one registry.
//!
//! [`attach`] says whether the application is still being attached to a prerendered page: a page
//! the application itself drew ahead of time, on the machine that built the site ([`browser`] has
//! the rule for such pages, [`prerender`] the crate's part). It is the types crate's module too, so
//! the family's packages wait for the same moment.
//!
//! [`macro@Sitemap`] is a derive for the router's route enum, beside `Routable`: it makes the
//! routes, with the application's markings, known to the frontend build ([`sitemap`]).

pub mod api;
mod app_runtime;
pub mod browser;
mod launch;
#[cfg(any(feature = "prerender", not(target_arch = "wasm32")))]
pub mod prerender;
#[cfg(not(any(feature = "prerender", not(target_arch = "wasm32"))))]
#[path = "prerender/off.rs"]
mod prerender;
pub mod query;
pub mod setup;
pub mod signalr;
pub mod sitemap;

pub use codebrix_webplatform_types::{attach, dates, timeline};
pub use launch::launch;
pub use setup::{configure, PlatformConfig};
pub use sitemap::Sitemap;

// The derive names this crate from outside; the tests in this crate use the derive.
#[cfg(test)]
extern crate self as codebrix_webplatform;

#[cfg(test)]
mod tests {
    use crate::dates::Date;

    /// The date of the browser-free types crate is the one the shared crate offers as `dates`,
    /// and its JSON is the text `yyyy-MM-dd` (a .NET `DateOnly`).
    #[test]
    fn dates_is_the_types_crate_and_its_json_is_the_iso_text() {
        let date = Date::new(2026, 11, 17).unwrap();
        let same: codebrix_webplatform_types::dates::Date = date;
        assert_eq!(same, date);
        assert_eq!(serde_json::to_string(&date).unwrap(), "\"2026-11-17\"");
        assert_eq!(serde_json::from_str::<Date>("\"2026-11-17\"").unwrap(), date);
        assert_eq!(serde_json::from_str::<Date>("\"2026-11-17T08:00:00Z\"").unwrap(), date);
        assert!(serde_json::from_str::<Date>("\"17/11/2026\"").is_err());
        assert!(serde_json::from_str::<Date>("20261117").is_err());
    }

    /// A sound provider that knows no sound.
    struct Silence;

    impl crate::timeline::AudioProvider for Silence {
        fn play(&self, _name: &str, _at: f64) -> Option<crate::timeline::SoundId> {
            None
        }

        fn stop(&self, _sound: crate::timeline::SoundId, _at: f64) {}

        fn analysis(&self, _at: f64, _request: &crate::timeline::AnalysisRequest) -> Option<crate::timeline::AudioAnalysis> {
            None
        }
    }

    /// The timeline of the shared crate is the types crate's module: a provider registered
    /// through one path is the one looked up through the other.
    #[test]
    fn timeline_is_the_types_crate_and_shares_its_registry() {
        crate::timeline::register_audio_provider(std::rc::Rc::new(Silence));
        assert!(codebrix_webplatform_types::timeline::audio_provider().is_some());
        codebrix_webplatform_types::timeline::unregister_audio_provider();
        assert!(crate::timeline::audio_provider().is_none());
        assert!(crate::timeline::clock_provider().is_none());
    }
}
