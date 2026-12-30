//! A route enum, read as the router's own derive (`dioxus-router-macro`) reads it: nests apply
//! from the variant they stand on to their `#[end_nest]`, a redirect is an endpoint of its own in
//! the nests that are open where it stands, and a child router continues the address with the
//! routes of another enum. Layouts change nothing about an address and are passed over.

use syn::parse::ParseStream;
use syn::{Data, DeriveInput, Fields, LitStr, Type, Variant};

use crate::markings::{self, Area, EnumMarkings, RouteMarkings};
use crate::segments::{self, Segment};

/// What an address of the enum leads to.
pub(crate) enum EndpointKind {
    /// A page (`#[route(..)]`).
    Route,
    /// A redirect (`#[redirect(..)]`).
    Redirect,
    /// The routes of a child router's enum (`#[child(..)]`), of this type.
    Child(Box<Type>),
}

/// One endpoint of the router: a page, a redirect or a child router.
pub(crate) struct Endpoint {
    /// What it leads to.
    pub(crate) kind: EndpointKind,
    /// The variant it stands on, as `Route::Home`.
    pub(crate) name: String,
    /// The nests it is in, outermost first (indexes into [`RouteEnum::nests`]).
    pub(crate) nests: Vec<usize>,
    /// Its own segments, as written, without those of its nests.
    pub(crate) segments: Vec<Segment>,
    /// Its markings (none for a redirect).
    pub(crate) markings: RouteMarkings,
}

/// A router's route enum.
pub(crate) struct RouteEnum {
    /// The enum's name.
    pub(crate) name: syn::Ident,
    /// The segments of every nest, in the order in which they stand.
    pub(crate) nests: Vec<Vec<Segment>>,
    /// The endpoints, in the order in which the router's derive collects them.
    pub(crate) endpoints: Vec<Endpoint>,
    /// The enum's own markings.
    pub(crate) markings: EnumMarkings,
}

impl RouteEnum {
    /// Reads the enum.
    pub(crate) fn parse(input: &DeriveInput) -> syn::Result<Self> {
        let name = input.ident.clone();
        let Data::Enum(data) = &input.data else {
            return Err(syn::Error::new(
                name.span(),
                format!("Sitemap is derived on the router's route enum, beside Routable, and `{name}` is no enum; remove it here"),
            ));
        };

        let mut routes = RouteEnum { name, nests: Vec::new(), endpoints: Vec::new(), markings: markings::read_enum(&input.attrs)? };
        let mut open = Vec::new();
        for variant in &data.variants {
            routes.read_variant(variant, &mut open)?;
        }

        Ok(routes)
    }

    fn read_variant(&mut self, variant: &Variant, open: &mut Vec<usize>) -> syn::Result<()> {
        let name = format!("{}::{}", self.name, variant.ident);
        for attribute in &variant.attrs {
            let path = attribute.path();
            if path.is_ident("nest") {
                let segments = read_address(attribute, "nest")?;
                open.push(self.nests.len());
                self.nests.push(segments);
            } else if path.is_ident("end_nest") {
                open.pop();
            } else if path.is_ident("redirect") {
                let segments = read_address(attribute, "redirect")?;
                self.endpoints.push(Endpoint {
                    kind: EndpointKind::Redirect,
                    name: name.clone(),
                    nests: open.clone(),
                    segments,
                    markings: RouteMarkings::default(),
                });
            }
        }

        for field in &variant.fields {
            if let Some(attribute) = field.attrs.iter().find(|attribute| markings::is_marking(attribute)) {
                return Err(syn::Error::new(
                    syn::spanned::Spanned::span(attribute),
                    format!("a marking stands on the route, not on one of its fields; move it above `{}`, under its #[route(..)]", variant.ident),
                ));
            }
        }

        let find = |word: &str| variant.attrs.iter().find(|attribute| attribute.path().is_ident(word));
        let (kind, segments) = if let Some(route) = find("route") {
            (EndpointKind::Route, read_address(route, "route")?)
        } else if let Some(child) = find("child") {
            let segments = read_address(child, "child")?;
            (EndpointKind::Child(Box::new(child_type(variant)?)), segments)
        } else {
            return Err(syn::Error::new(
                variant.ident.span(),
                format!("`{name}` has no #[route(\"/address\")] and no #[child(\"/address\")]; Sitemap is derived beside Routable, on the enum whose variants are the router's routes"),
            ));
        };

        let mut endpoint = Endpoint { kind, name, nests: open.clone(), segments, markings: RouteMarkings::default() };
        let text = segments::text_of(&self.segments_of(&endpoint));
        let markings = markings::read_route(&variant.attrs, &format!("the route \"{text}\" (`{}`)", endpoint.name))?;
        if let (EndpointKind::Child(child), Some(span)) = (&endpoint.kind, markings.span) {
            let child = quote::ToTokens::to_token_stream(child).to_string().replace(' ', "");
            return Err(syn::Error::new(
                span,
                format!(
                    "`{}` is a child router with routes of its own: mark those in `{child}`, or mark the whole of it on this enum with #[sitemap(signed_in({text:?}))] or #[pre_render(off({text:?}))]",
                    endpoint.name
                ),
            ));
        }

        endpoint.markings = markings;
        self.endpoints.push(endpoint);
        Ok(())
    }

    /// An endpoint's whole address inside the enum: its nests' segments, then its own (without
    /// empty ones).
    pub(crate) fn segments_of(&self, endpoint: &Endpoint) -> Vec<Segment> {
        let nests = endpoint.nests.iter().flat_map(|&nest| self.nests[nest].iter());
        segments::without_empty(&nests.chain(&endpoint.segments).cloned().collect::<Vec<_>>())
    }

    /// Refuses an area no route is in. An area below a child router's address is not judged here:
    /// the child's routes are in another enum, and the build looks at them when it reads the
    /// whole table.
    pub(crate) fn check_areas(&self) -> syn::Result<()> {
        let mut problems: Option<syn::Error> = None;
        for area in self.markings.signed_in.iter().chain(&self.markings.pre_render_off) {
            if !self.holds_a_route(area) {
                let error = syn::Error::new(area.span, self.describe_empty_area(area));
                match &mut problems {
                    Some(all) => all.combine(error),
                    None => problems = Some(error),
                }
            }
        }

        problems.map_or(Ok(()), Err)
    }

    fn holds_a_route(&self, area: &Area) -> bool {
        self.endpoints.iter().any(|endpoint| {
            let address = self.segments_of(endpoint);
            match endpoint.kind {
                EndpointKind::Route => segments::starts_with(&address, &area.segments),
                EndpointKind::Child(_) => segments::starts_with(&address, &area.segments) || segments::starts_with(&area.segments, &address),
                EndpointKind::Redirect => false,
            }
        })
    }

    fn describe_empty_area(&self, area: &Area) -> String {
        const LISTED: usize = 12;
        let routes: Vec<String> = self
            .endpoints
            .iter()
            .filter(|endpoint| !matches!(endpoint.kind, EndpointKind::Redirect))
            .map(|endpoint| format!("{:?}", segments::text_of(&self.segments_of(endpoint))))
            .collect();
        let more = if routes.len() > LISTED { format!(" and {} more", routes.len() - LISTED) } else { String::new() };
        format!(
            "{} matches no route of `{}`: none is at {:?} or below it. Write the address as the routes are written, or remove the marking. The routes are {}{more}",
            area.written,
            self.name,
            segments::text_of(&area.segments),
            routes.iter().take(LISTED).cloned().collect::<Vec<_>>().join(", "),
        )
    }
}

/// The address an attribute of the router starts with; what follows it (a component, a
/// function) is the router's business.
fn read_address(attribute: &syn::Attribute, word: &str) -> syn::Result<Vec<Segment>> {
    let address = attribute.parse_args_with(|input: ParseStream<'_>| {
        let address: LitStr = input.parse()?;
        let _rest: proc_macro2::TokenStream = input.parse()?;
        Ok(address)
    })?;
    segments::parse(&address.value())
        .ok_or_else(|| syn::Error::new(address.span(), format!("the address in #[{word}({:?})] does not start with `/`", address.value())))
}

/// The type of a child router's field: the one marked `#[child]`, or the one named `child`.
fn child_type(variant: &Variant) -> syn::Result<Type> {
    if let Fields::Named(fields) = &variant.fields {
        let field = fields
            .named
            .iter()
            .find(|field| field.attrs.iter().any(|attribute| attribute.path().is_ident("child")) || field.ident.as_ref().is_some_and(|name| name == "child"));
        if let Some(field) = field {
            return Ok(field.ty.clone());
        }
    }

    Err(syn::Error::new(
        variant.ident.span(),
        format!("the child router `{}` has no field named `child` and none marked #[child]", variant.ident),
    ))
}
