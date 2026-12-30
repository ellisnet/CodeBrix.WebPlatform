//! The code the derive writes: the enum's ROUTE TABLE, as bytes the compiler works out.
//!
//! THE FORMAT. Numbers are little-endian; a text is its length in bytes (2 bytes) and its UTF-8
//! bytes. The first three entries stand in EVERY version of the format, so that a reader can step
//! over a table it does not know and say so. `FORMAT` and the reader in the FrontendBuilder
//! (`SiteMapSection.cs`) change together.
//!
//! ```text
//! table    := "CBSM"  version:u16 (1)  length:u32 (of the rest)  name  site-map  areas  areas  count:u16 endpoint*
//! name     := text                      the enum, as crate::module::Route
//! site-map := count:u16 node*           the router's own Routable::SITE_MAP, unchanged
//! node     := tag:u8 text site-map      tag 1 fixed, 2 dynamic, 3 catch-all, 4 child router
//!                                       (no text), 0 a kind this derive does not know
//! areas    := count:u16 text*           first signed_in, then pre_render(off): the addresses
//! endpoint := kind:u8 marking:u8 off:u8 name:text path:text [table]
//!                                       kind 1 page, 2 redirect, 3 child router (its enum's own
//!                                       table follows); marking 0 none, 1 include, 2 leave_out,
//!                                       3 disallow; off 1 for #[pre_render(off)]; the name is
//!                                       Route::Home, the path the route as written, with its
//!                                       nests', without query and hash
//! ```
//!
//! The endpoints stand in the order in which the router tries them ([`matching_order`]). The
//! router's own table beside them is what they are checked against.
//!
//! WHERE IT GOES. The enum implements the shared crate's trait `Sitemap`, whose `TABLE` these
//! bytes are, so that a parent router's table can hold them. For the browser they are also planted
//! in the custom section `codebrix_site_map` of the compiled file, one table after the other when
//! there are several enums. The section is no part of the program. The frontend build reads it from
//! cargo's own output and takes it out of the files that ship (`CompiledRouteTable.cs`).

use proc_macro2::{Literal, TokenStream};
use quote::{quote, quote_spanned};
use syn::spanned::Spanned;

use crate::markings::{Area, Marking};
use crate::matching_order;
use crate::route_enum::{EndpointKind, RouteEnum};
use crate::segments;

/// The version of the format.
const FORMAT: u16 = 1;

/// The code beside the enum.
pub(crate) fn generate(routes: &RouteEnum) -> TokenStream {
    let name = &routes.name;
    let own_name = format!("::{name}");
    let parts = parts(routes);
    let format = Literal::u16_suffixed(FORMAT);
    quote! {
        #[doc(hidden)]
        const _: () = {
            // The router's own table, walked where its types can be named: with the paths the
            // router's derive writes.
            const fn describe(segment: &dioxus_router::routable::SiteMapSegment) -> (u8, &'static str) {
                match &segment.segment_type {
                    dioxus_router::routable::SegmentType::Static(text) => (1, *text),
                    dioxus_router::routable::SegmentType::Dynamic(name) => (2, *name),
                    dioxus_router::routable::SegmentType::CatchAll(name) => (3, *name),
                    dioxus_router::routable::SegmentType::Child => (4, ""),
                    _ => (0, ""),
                }
            }

            const fn size_of_site_map(list: &[dioxus_router::routable::SiteMapSegment]) -> usize {
                let mut size = 2;
                let mut at = 0;
                while at < list.len() {
                    size += 1 + 2 + describe(&list[at]).1.len() + size_of_site_map(list[at].children);
                    at += 1;
                }
                size
            }

            const fn write_site_map(list: &[dioxus_router::routable::SiteMapSegment], out: &mut [u8], at: usize) -> usize {
                let mut at = ::codebrix_webplatform::sitemap::write_count(out, at, list.len());
                let mut index = 0;
                while index < list.len() {
                    let (tag, text) = describe(&list[index]);
                    at = ::codebrix_webplatform::sitemap::write_bytes(out, at, &[tag]);
                    at = ::codebrix_webplatform::sitemap::write_text(out, at, text);
                    at = write_site_map(list[index].children, out, at);
                    index += 1;
                }
                at
            }

            const NAME: &str = ::core::concat!(::core::module_path!(), #own_name);
            const SITE_MAP: &[dioxus_router::routable::SiteMapSegment] = <#name as dioxus_router::routable::Routable>::SITE_MAP;
            const PARTS: &[&[u8]] = &[#(#parts),*];
            const SIZE: usize = ::codebrix_webplatform::sitemap::size_of_table(NAME, size_of_site_map(SITE_MAP), PARTS);
            const TABLE: [u8; SIZE] = {
                let mut out = [0u8; SIZE];
                let at = ::codebrix_webplatform::sitemap::start_table(&mut out, #format, NAME);
                let at = write_site_map(SITE_MAP, &mut out, at);
                ::codebrix_webplatform::sitemap::finish_table(&mut out, at, PARTS);
                out
            };

            #[automatically_derived]
            impl ::codebrix_webplatform::sitemap::Sitemap for #name {
                const TABLE: &'static [u8] = &TABLE;
            }

            // No #[used]: the compiler would then keep the bytes in the program's own data too, which
            // ships. The section is written without it.
            #[cfg(target_arch = "wasm32")]
            #[allow(dead_code)]
            #[unsafe(link_section = "codebrix_site_map")]
            static PLANTED: [u8; SIZE] = TABLE;
        };
    }
}

/// What follows the router's table, as constant byte strings with the child routers' tables
/// between them.
fn parts(routes: &RouteEnum) -> Vec<TokenStream> {
    let mut parts = Vec::new();
    let mut bytes = Vec::new();
    for areas in [&routes.markings.signed_in, &routes.markings.pre_render_off] {
        write_areas(&mut bytes, areas);
    }

    let order = matching_order::of(routes);
    write_count(&mut bytes, order.len());
    for index in order {
        let endpoint = &routes.endpoints[index];
        bytes.push(match endpoint.kind {
            EndpointKind::Route => 1,
            EndpointKind::Redirect => 2,
            EndpointKind::Child(_) => 3,
        });
        bytes.push(match endpoint.markings.sitemap {
            Marking::None => 0,
            Marking::Include => 1,
            Marking::LeaveOut => 2,
            Marking::Disallow => 3,
        });
        bytes.push(u8::from(endpoint.markings.pre_render_off));
        write_text(&mut bytes, &endpoint.name);
        write_text(&mut bytes, &segments::text_of(&routes.segments_of(endpoint)));
        if let EndpointKind::Child(child) = &endpoint.kind {
            let literal = Literal::byte_string(&std::mem::take(&mut bytes));
            parts.push(quote! { #literal });
            parts.push(quote_spanned! { child.span() => <#child as ::codebrix_webplatform::sitemap::Sitemap>::TABLE });
        }
    }

    let literal = Literal::byte_string(&bytes);
    parts.push(quote! { #literal });
    parts
}

fn write_areas(bytes: &mut Vec<u8>, areas: &[Area]) {
    write_count(bytes, areas.len());
    for area in areas {
        write_text(bytes, &segments::text_of(&area.segments));
    }
}

/// A count or a length. A route enum with more than 65,535 of anything does not compile long
/// before this is reached, so a larger one is a panic of the macro (a compiler error), not a
/// wrong table.
fn write_count(bytes: &mut Vec<u8>, count: usize) {
    let count = u16::try_from(count).expect("a route table holds at most 65535 entries, and texts of at most 65535 bytes");
    bytes.extend_from_slice(&count.to_le_bytes());
}

fn write_text(bytes: &mut Vec<u8>, text: &str) {
    write_count(bytes, text.len());
    bytes.extend_from_slice(text.as_bytes());
}
