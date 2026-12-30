//! The derive macros of the CodeBrix.WebPlatform web application platform.
//!
//! [`Sitemap`] stands beside `Routable` on a router's route enum. It reads the enum the way the
//! router's own derive does ([`route_enum`]), reads and checks the application's markings
//! ([`markings`]), works out the order in which the router tries the routes ([`matching_order`]),
//! and writes the ROUTE TABLE ([`table`]): the bytes the frontend build reads from the compiled
//! file. The table is data of the build only. A browser build holds it in a custom section that
//! the frontend build takes out of the files that ship, and a native build plants nothing.
//!
//! The crate is used through the shared crate, which re-exports the macro and holds the trait and
//! the helpers the generated code names (`codebrix_webplatform::sitemap`).

mod markings;
mod matching_order;
mod route_enum;
mod segments;
mod table;
#[cfg(test)]
mod tests;

use proc_macro::TokenStream;
use quote::ToTokens;

/// Makes a route enum's routes, with their markings, known to the frontend build, for
/// `robots.txt`, the sitemap, prerendered pages and the addresses the backend answers with 404.
/// It stands beside `Routable`:
///
/// ```ignore
/// use codebrix_webplatform::Sitemap;
/// use dioxus::prelude::*;
///
/// #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
/// #[sitemap(signed_in("/app"))]
/// #[pre_render(off("/lab"))]
/// enum Route {
///     #[route("/")]
///     Home {},
///     #[route("/sign-in?:next")]
///     #[sitemap(leave_out)]
///     SignIn { next: String },
///     #[route("/app")]
///     Dashboard {},
///     #[route("/app/help")]
///     #[sitemap(include)]
///     Help {},
///     #[route("/lab")]
///     Lab {},
///     #[route("/our-home")]
///     #[pre_render(off)]
///     OurHome {},
/// }
/// ```
///
/// On the enum, each repeatable:
///
/// - `#[sitemap(signed_in("/app"))]` - the routes at or below the address need a signed-in user.
///   They are not listed in the sitemap, `robots.txt` disallows the area, and they are never
///   prerendered. `signed_in("/")` is the whole application.
/// - `#[pre_render(off("/lab"))]` - the routes at or below the address are not prerendered.
///
/// On a route:
///
/// - `#[sitemap(include)]` - a page inside a signed-in area that is public: listed, and allowed in
///   `robots.txt`. It is not prerendered; it follows its area in that.
/// - `#[sitemap(leave_out)]` - not listed; nothing in `robots.txt`; still prerendered, unless it
///   is in a signed-in area.
/// - `#[sitemap(disallow)]` - not listed, disallowed in `robots.txt`, never prerendered.
/// - `#[pre_render(off)]` - not prerendered; the sitemap and `robots.txt` are not changed.
///
/// A route's own marking beats the area it is in. A route with no marking, outside every
/// signed-in area, is public: listed and prerendered. The enum of a child router (`#[child(..)]`)
/// derives `Sitemap` too and marks its own routes; the addresses of its areas are written as its
/// own routes are, without the parent's part.
///
/// A mistake in a marking stops the compiler with the route named and what to do. What only the
/// whole table can show (an `include` outside every signed-in area, an area below a child router
/// that matches none of its routes) stops the frontend build when it reads the table.
#[proc_macro_derive(Sitemap, attributes(sitemap, pre_render))]
pub fn sitemap(input: TokenStream) -> TokenStream {
    let input = syn::parse_macro_input!(input as syn::DeriveInput);
    match expand(&input) {
        Ok(tokens) => tokens.into(),
        Err(error) => error.into_compile_error().into_token_stream().into(),
    }
}

/// The derive, over the compiler-independent token types, so that it runs in unit tests.
fn expand(input: &syn::DeriveInput) -> syn::Result<proc_macro2::TokenStream> {
    let routes = route_enum::RouteEnum::parse(input)?;
    routes.check_areas()?;
    Ok(table::generate(&routes))
}
