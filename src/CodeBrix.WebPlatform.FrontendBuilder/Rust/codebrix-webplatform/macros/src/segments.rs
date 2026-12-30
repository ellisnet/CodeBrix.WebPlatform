//! The segments of a route's text, read as the router's own derive reads them.

use std::fmt;

/// One segment of a route.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(crate) enum Segment {
    /// Text that stands in the address as it is written. Empty for the `/` of the site root, a
    /// `/` at the end of a route and a doubled `/`: such a segment takes nothing of an address.
    Fixed(String),
    /// `:name`, one segment of any text.
    Dynamic(String),
    /// `:..name`, every segment that is left (or none).
    CatchAll(String),
}

impl Segment {
    /// Whether two segments stand for the same part of an address: the same fixed text, or both
    /// any one segment (whatever the names), or both the rest.
    pub(crate) fn is_same_place(&self, other: &Segment) -> bool {
        match (self, other) {
            (Segment::Fixed(one), Segment::Fixed(two)) => one == two,
            (Segment::Dynamic(_), Segment::Dynamic(_)) | (Segment::CatchAll(_), Segment::CatchAll(_)) => true,
            _ => false,
        }
    }
}

impl fmt::Display for Segment {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Segment::Fixed(text) => write!(f, "/{text}"),
            Segment::Dynamic(name) => write!(f, "/:{name}"),
            Segment::CatchAll(name) => write!(f, "/:..{name}"),
        }
    }
}

/// The path of a route's text: without its hash (`#:name`) and its query (`?:name`), which are no
/// part of what is matched, cut off in the order in which the router cuts them.
pub(crate) fn path_of(route: &str) -> &str {
    let route = route.rsplit_once('#').map_or(route, |(path, _)| path);
    route.rsplit_once('?').map_or(route, |(path, _)| path)
}

/// The segments of a route's text (its path). `None` when it does not start with `/`.
pub(crate) fn parse(route: &str) -> Option<Vec<Segment>> {
    let mut parts = path_of(route).split('/');
    if parts.next() != Some("") {
        return None;
    }

    Some(
        parts
            .map(|part| match part.strip_prefix(':') {
                Some(name) => match name.strip_prefix("..") {
                    Some(name) => Segment::CatchAll(name.to_string()),
                    None => Segment::Dynamic(name.to_string()),
                },
                None => Segment::Fixed(part.to_string()),
            })
            .collect(),
    )
}

/// The segments that take a part of an address: without the empty ones.
pub(crate) fn without_empty(segments: &[Segment]) -> Vec<Segment> {
    segments.iter().filter(|segment| !matches!(segment, Segment::Fixed(text) if text.is_empty())).cloned().collect()
}

/// A route's text from its segments: `/` for none, and never a `/` at the end.
pub(crate) fn text_of(segments: &[Segment]) -> String {
    let text: String = without_empty(segments).iter().map(Segment::to_string).collect();
    if text.is_empty() {
        "/".to_string()
    } else {
        text
    }
}

/// Whether the first segments are the whole of an area's address (the route is at the area's
/// address or below it). Both without empty segments.
pub(crate) fn starts_with(route: &[Segment], area: &[Segment]) -> bool {
    route.len() >= area.len() && route.iter().zip(area).all(|(one, two)| one.is_same_place(two))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn text(route: &str) -> String {
        text_of(&parse(route).unwrap())
    }

    #[test]
    fn a_routes_text_is_its_path_without_query_hash_and_empty_segments() {
        assert_eq!(text("/"), "/");
        assert_eq!(text("/sources/:id"), "/sources/:id");
        assert_eq!(text("/sources/"), "/sources");
        assert_eq!(text("//sources"), "/sources");
        assert_eq!(text("/sign-in?:next"), "/sign-in");
        assert_eq!(text("/find?:..query"), "/find");
        assert_eq!(text("/find?:word&:page"), "/find");
        assert_eq!(text("/page#:part"), "/page");
        assert_eq!(text("/page?:word#:part"), "/page");
        assert_eq!(text("/docs/:..rest"), "/docs/:..rest");
        assert!(parse("sources").is_none());
        // The router takes an empty text for the site root (a nest or a child router may have one).
        assert_eq!(text(""), "/");
    }

    #[test]
    fn an_area_covers_the_route_at_its_address_and_below_but_not_a_longer_word() {
        let segments = |route: &str| without_empty(&parse(route).unwrap());
        assert!(starts_with(&segments("/app"), &segments("/app")));
        assert!(starts_with(&segments("/app/help"), &segments("/app")));
        assert!(starts_with(&segments("/anything"), &segments("/")));
        assert!(!starts_with(&segments("/apple"), &segments("/app")));
        assert!(!starts_with(&segments("/"), &segments("/app")));
        assert!(!starts_with(&segments("/:page"), &segments("/app")));
        assert!(starts_with(&segments("/teams/:id/edit"), &segments("/teams/:team")));
    }
}
