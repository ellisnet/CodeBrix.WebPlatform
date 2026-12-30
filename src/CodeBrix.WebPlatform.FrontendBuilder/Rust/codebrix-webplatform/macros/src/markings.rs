//! The application's markings: the `#[sitemap(..)]` and `#[pre_render(..)]` attributes of a route
//! enum and of its routes. Every mistake is a compiler error that says what is wrong and what to
//! write instead.

use proc_macro2::Span;
use syn::spanned::Spanned;
use syn::{Attribute, LitStr};

use crate::segments::{self, Segment};

/// What the markings of the sitemap are, for messages.
const ROUTE_WORDS: &str = "include, leave_out and disallow";

/// An area of the enum: every route at an address or below it.
#[derive(Clone, Debug)]
pub(crate) struct Area {
    /// The address, as its segments (without empty ones).
    pub(crate) segments: Vec<Segment>,
    /// How the marking is written, for messages: `#[sitemap(signed_in("/app"))]`.
    pub(crate) written: String,
    /// Where it is written.
    pub(crate) span: Span,
}

/// The markings of the enum itself.
#[derive(Clone, Debug, Default)]
pub(crate) struct EnumMarkings {
    /// `#[sitemap(signed_in("/app"))]`, in order.
    pub(crate) signed_in: Vec<Area>,
    /// `#[pre_render(off("/lab"))]`, in order.
    pub(crate) pre_render_off: Vec<Area>,
}

/// What a route's own `#[sitemap(..)]` says.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub(crate) enum Marking {
    /// No marking.
    #[default]
    None,
    /// `include`.
    Include,
    /// `leave_out`.
    LeaveOut,
    /// `disallow`.
    Disallow,
}

/// The markings of one route.
#[derive(Clone, Copy, Debug, Default)]
pub(crate) struct RouteMarkings {
    /// The route's `#[sitemap(..)]`.
    pub(crate) sitemap: Marking,
    /// Whether the route has `#[pre_render(off)]`.
    pub(crate) pre_render_off: bool,
    /// Where the first marking is written, when there is one.
    pub(crate) span: Option<Span>,
}

/// Whether an attribute is one of this derive's.
pub(crate) fn is_marking(attribute: &Attribute) -> bool {
    attribute.path().is_ident("sitemap") || attribute.path().is_ident("pre_render")
}

/// Reads the markings of the enum.
pub(crate) fn read_enum(attributes: &[Attribute]) -> syn::Result<EnumMarkings> {
    let mut markings = EnumMarkings::default();
    for attribute in attributes.iter().filter(|attribute| is_marking(attribute)) {
        if attribute.path().is_ident("sitemap") {
            const EXPECTED: &str = "on the enum, write #[sitemap(signed_in(\"/address\"))], with the address of the area that needs a signed-in user (\"/\" for the whole application)";
            require_list(attribute, EXPECTED)?;
            attribute.parse_nested_meta(|meta| {
                let word = word_of(&meta.path);
                match word.as_str() {
                    "signed_in" => {
                        let area = read_area(&meta, "sitemap(signed_in", EXPECTED)?;
                        push_area(&mut markings.signed_in, area)
                    }
                    "include" | "leave_out" | "disallow" => Err(meta.error(format!(
                        "`{word}` is a marking of one route: put #[sitemap({word})] on the route's variant, under its #[route(..)]; {EXPECTED}"
                    ))),
                    "" => Err(meta.error(EXPECTED)),
                    _ => Err(meta.error(format!("`{word}` is not a marking; {EXPECTED}"))),
                }
            })?;
        } else {
            const EXPECTED: &str = "on the enum, write #[pre_render(off(\"/address\"))], with the address of the area whose pages are not to be prerendered (\"/\" for the whole application)";
            require_list(attribute, EXPECTED)?;
            attribute.parse_nested_meta(|meta| {
                let word = word_of(&meta.path);
                match word.as_str() {
                    "off" => {
                        let area = read_area(&meta, "pre_render(off", EXPECTED)?;
                        push_area(&mut markings.pre_render_off, area)
                    }
                    "" => Err(meta.error(EXPECTED)),
                    _ => Err(meta.error(format!("`{word}` is not a marking; {EXPECTED}"))),
                }
            })?;
        }
    }

    Ok(markings)
}

/// Reads the markings of one route. `route` names it in messages.
pub(crate) fn read_route(attributes: &[Attribute], route: &str) -> syn::Result<RouteMarkings> {
    let mut markings = RouteMarkings::default();
    let mut written: Option<String> = None;
    for attribute in attributes.iter().filter(|attribute| is_marking(attribute)) {
        markings.span.get_or_insert_with(|| attribute.span());
        if attribute.path().is_ident("sitemap") {
            let expected = format!("on a route, the markings of the sitemap are {ROUTE_WORDS}, as in #[sitemap(leave_out)]");
            require_list(attribute, &expected)?;
            attribute.parse_nested_meta(|meta| {
                let word = word_of(&meta.path);
                let marking = match word.as_str() {
                    "include" => Marking::Include,
                    "leave_out" => Marking::LeaveOut,
                    "disallow" => Marking::Disallow,
                    "signed_in" => {
                        return Err(meta.error(format!(
                            "`signed_in` marks an area and stands on the enum, as in #[sitemap(signed_in(\"/address\"))] above `enum`, not on {route}; {expected}"
                        )))
                    }
                    "" => return Err(meta.error(&expected)),
                    _ => return Err(meta.error(format!("`{word}` is not a marking; {expected}"))),
                };
                require_no_value(&meta, &word)?;
                if let Some(first) = &written {
                    return Err(meta.error(if *first == word {
                        format!("{route} is marked `{word}` twice; write it once")
                    } else {
                        format!("{route} is marked both `{first}` and `{word}`, which say different things; a route has one of {ROUTE_WORDS}")
                    }));
                }

                written = Some(word);
                markings.sitemap = marking;
                Ok(())
            })?;
        } else {
            const EXPECTED: &str = "on a route, write #[pre_render(off)]";
            require_list(attribute, EXPECTED)?;
            attribute.parse_nested_meta(|meta| {
                let word = word_of(&meta.path);
                match word.as_str() {
                    "off" if meta.input.peek(syn::token::Paren) => Err(meta.error(format!(
                        "`off(\"/address\")` marks an area and stands on the enum, above `enum`, not on {route}; {EXPECTED}"
                    ))),
                    "off" => {
                        require_no_value(&meta, "off")?;
                        if markings.pre_render_off {
                            return Err(meta.error(format!("{route} is marked #[pre_render(off)] twice; write it once")));
                        }

                        markings.pre_render_off = true;
                        Ok(())
                    }
                    "" => Err(meta.error(EXPECTED)),
                    _ => Err(meta.error(format!("`{word}` is not a marking; {EXPECTED}"))),
                }
            })?;
        }
    }

    Ok(markings)
}

/// Refuses an attribute without a marking in parentheses (`#[sitemap]`, `#[sitemap()]`,
/// `#[sitemap = ".."]`), and a marking written as a text (`#[sitemap("leave_out")]`).
fn require_list(attribute: &Attribute, expected: &str) -> syn::Result<()> {
    let syn::Meta::List(list) = &attribute.meta else {
        return Err(syn::Error::new(attribute.span(), format!("the marking is missing: {expected}")));
    };
    match list.tokens.clone().into_iter().next() {
        None => Err(syn::Error::new(attribute.span(), format!("the marking is missing: {expected}"))),
        Some(proc_macro2::TokenTree::Ident(_)) => Ok(()),
        Some(other) => Err(syn::Error::new(other.span(), format!("a marking is a word, without quotes: {expected}"))),
    }
}

/// Refuses `word = ..` and `word(..)`.
fn require_no_value(meta: &syn::meta::ParseNestedMeta<'_>, word: &str) -> syn::Result<()> {
    if meta.input.is_empty() || meta.input.peek(syn::Token![,]) {
        Ok(())
    } else {
        Err(meta.error(format!("`{word}` stands alone, with nothing after it")))
    }
}

/// A marking's word, or an empty text when it is no single word.
fn word_of(path: &syn::Path) -> String {
    path.get_ident().map(|word| word.to_string()).unwrap_or_default()
}

/// Reads the address in `signed_in("/app")` or `off("/lab")`. `opening` is how the attribute
/// starts, for messages.
fn read_area(meta: &syn::meta::ParseNestedMeta<'_>, opening: &str, expected: &str) -> syn::Result<Area> {
    if !meta.input.peek(syn::token::Paren) {
        return Err(meta.error(format!("the area's address is missing: {expected}")));
    }

    let content;
    syn::parenthesized!(content in meta.input);
    let address: LitStr = content.parse().map_err(|error| syn::Error::new(error.span(), format!("the area's address is a text in quotes: {expected}")))?;
    if !content.is_empty() {
        return Err(content.error(format!("an area has one address; write the marking again for another area: {expected}")));
    }

    let text = address.value();
    let written = format!("#[{opening}({text:?}))]");
    let refuse = |problem: &str| Err(syn::Error::new(address.span(), format!("{written} {problem}")));
    if text.contains(['?', '#']) {
        return refuse("has a query or a hash; an area is an address without them");
    }

    let Some(parsed) = segments::parse(&text).filter(|_| !text.is_empty()) else {
        return refuse("does not start with `/`; write the address of the area as the routes write theirs, as in \"/app\"");
    };
    let segments = segments::without_empty(&parsed);
    if segments.iter().any(|segment| matches!(segment, Segment::CatchAll(_))) {
        return refuse("has a catch-all part (`:..`); an area holds everything below its address already, so leave that part out");
    }

    Ok(Area { segments, written, span: address.span() })
}

/// Adds an area, unless it is there.
fn push_area(areas: &mut Vec<Area>, area: Area) -> syn::Result<()> {
    if areas.iter().any(|one| one.segments == area.segments) {
        return Err(syn::Error::new(area.span, format!("{} is written twice; write it once", area.written)));
    }

    areas.push(area);
    Ok(())
}
