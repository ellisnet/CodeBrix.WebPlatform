//! Whether a page that has come to rest is one to publish: what the application did while it was
//! drawn, and what stands in it.
//!
//! A page is published for everyone who reads it before (or without) the application: visitors in
//! the first moments, search engines always. So a page that shows a failure, or something that is
//! true only on the build machine, is worse than none; it is served as an application page like any
//! other, and the developer is told why. Every reason is given, not only the first.

use dioxus::dioxus_core::{has_context, AttributeValue, DynamicNode, ErrorContext, ScopeState, TemplateAttribute, TemplateNode, VNode, VirtualDom};
use dioxus_history::History;
use serde::Serialize;

use super::draw::Drawn;
use super::html::{self, Piece};
use super::order::Order;
use crate::api::ApiError;
use crate::prerender::answers::{Asked, Failure};
use crate::prerender::document::PageDocument;
use crate::prerender::set_up;

/// Why there is no document.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub(super) struct Reason {
    /// A word for the kind of reason.
    pub code: &'static str,
    /// A finished sentence or more, for the developer: what is wrong and what to do.
    pub text: String,
}

impl Reason {
    pub(super) fn new(code: &'static str, text: String) -> Reason {
        Reason { code, text }
    }
}

/// How many of the same kind a sentence names.
const NAMED: usize = 3;

pub(super) fn problems(drawn: &Drawn, order: &Order, asked: &Asked, document: &PageDocument, made_up: &[&str]) -> Vec<Reason> {
    let mut problems = Vec::new();
    let mut problem = |code, why: &str| problems.push(order.reason(code, why));

    for failure in &asked.failures {
        let (code, why) = failed_request(failure);
        problem(code, &why);
    }
    for address in &asked.contradicted {
        problem(
            "answers_differ",
            &format!(
                "it asked for {address} more than once and was not answered the same each time, so the application in the browser \
                 could not draw the page again. Ask once, or have the backend give the same answer"
            ),
        );
    }

    let page = Page::of(&drawn.dom);
    for error in &page.errors {
        problem(
            "error",
            &format!(
                "a component of it ended with an error, and the page would show that instead of its content: {error}. Correct the \
                 component"
            ),
        );
    }
    if !page.styles.is_empty() && page.errors.is_empty() {
        problem(
            "inline_style",
            &format!(
                "it has a style attribute ({}), which the Content-Security-Policy of a platform site refuses in a page that arrives \
                 as HTML: the visitor would see the page without that style. Use a class of the stylesheet instead",
                some_of(&page.styles)
            ),
        );
    }
    if page.asks_for_a_password {
        problem(
            "password_field",
            "it has a field for a password (an input element whose type is password). Until the application is attached the \
             browser sends a form itself, and what was typed could reach the page's address, the browser's history and the \
             server's log. Mark the route #[pre_render(off)], so that the build does not report the page each time: it is served \
             as without prerendering, and the application handles the form from the start. When the rest of the page is to be \
             prerendered, wait for codebrix_webplatform::browser::attached() before you draw the field",
        );
    }

    if !made_up.is_empty() {
        let helpers: Vec<String> = made_up.iter().map(|helper| format!("codebrix_webplatform::{helper}()")).collect();
        problem(
            "unknown_answer",
            &format!(
                "it was drawn with an answer only the visitor's browser has, from {}. Draw the page without it until the application \
                 is attached: ask the helper's _if_known form, which can say that it does not know, or wait for \
                 codebrix_webplatform::browser::attached()",
                some_of(&helpers)
            ),
        );
    }
    let shown = drawn.history.current_route();
    if !same_address(&shown, &order.page) {
        problem(
            "moved",
            &format!(
                "the application went on from there to {}{shown}. That address is the page; list it instead of this one",
                order.base_path
            ),
        );
    }
    if asks_not_to_be_listed(document) {
        problem(
            "noindex",
            "the application says that it is not a page for search engines (a meta element named robots, with noindex), as a \
             page that says \"not found\" does. When the address is right, take that element out of its page",
        );
    }
    if !set_up() {
        problem(
            "not_set_up",
            "the application did not set the platform's client up, without which it cannot be attached to a page. Call the \
             generated configure_platform (or codebrix_webplatform::configure) with use_hook in the root component",
        );
    }
    problems
}

fn some_of(names: &[String]) -> String {
    let mut text = names[..names.len().min(NAMED)].join(", ");
    if names.len() > NAMED {
        text.push_str(&format!(" and {} more", names.len() - NAMED));
    }
    text
}

fn failed_request(failure: &Failure) -> (&'static str, String) {
    let Failure { address, error } = failure;
    let asked = "the backend's answer to";
    match error {
        ApiError::Problem { status: 404, title, .. } => (
            "not_found",
            format!(
                "{asked} {address} was 404 ({title:?}), so there is nothing to show at this address. Leave the address out of the \
                 page list (the backend's ISitePages class), or correct the request"
            ),
        ),
        _ if error.status() == Some(401) => (
            "request_failed",
            format!(
                "{asked} {address} was 401: it is for a visitor who is signed in, and nobody is where the page is drawn. Wait for \
                 codebrix_webplatform::browser::attached() before you ask"
            ),
        ),
        ApiError::Problem { status, title, code, .. } => (
            "request_failed",
            format!("{asked} {address} was {status} ({code}: {title:?}), and the page would show that failure. Correct the request or the backend"),
        ),
        ApiError::Decode => (
            "request_failed",
            format!(
                "{asked} {address} is not what the application expects, and could not be read. Build the frontend against the \
                 backend that answers"
            ),
        ),
        _ => (
            "request_failed",
            format!("the request for {address} got no answer ({}). The backend has to run while pages are drawn", error.cause().unwrap_or_default()),
        ),
    }
}

/// Whether two addresses are the same page: the router writes an address in its own form.
fn same_address(one: &str, other: &str) -> bool {
    let plain = |address: &str| {
        let path = address.split(['?', '#']).next().unwrap_or_default();
        percent_decoded(path.trim_end_matches('/'))
    };
    plain(one) == plain(other)
}

fn percent_decoded(text: &str) -> Vec<u8> {
    let bytes = text.as_bytes();
    let mut decoded = Vec::with_capacity(bytes.len());
    let mut at = 0;
    while at < bytes.len() {
        let number = (bytes[at] == b'%').then(|| text.get(at + 1..at + 3)).flatten().and_then(|digits| u8::from_str_radix(digits, 16).ok());
        decoded.push(number.unwrap_or(bytes[at]));
        at += if number.is_some() { 3 } else { 1 };
    }
    decoded
}

fn asks_not_to_be_listed(document: &PageDocument) -> bool {
    document.head.iter().filter(|element| element.name.eq_ignore_ascii_case("meta")).any(|meta| {
        let value = |name: &str| meta.attributes.iter().find(|(known, _)| known.eq_ignore_ascii_case(name)).map(|(_, value)| value.to_ascii_lowercase());
        value("name").as_deref() == Some("robots") && value("content").is_some_and(|content| content.contains("noindex") || content.contains("none"))
    })
}

/// What stands in the page that must not.
#[derive(Default)]
struct Page {
    /// The errors its components ended with, whoever draws them: Dioxus's own notice or a boundary
    /// of the application's.
    errors: Vec<String>,
    /// The style attributes, each as the start of its element.
    styles: Vec<String>,
    /// Whether it has a field for a password, which a browser without the application would send in
    /// the page's address.
    asks_for_a_password: bool,
}

impl Page {
    fn of(dom: &VirtualDom) -> Page {
        let mut page = Page::default();
        page.scope(dom, dom.base_scope());
        page
    }

    fn scope(&mut self, dom: &VirtualDom, scope: &ScopeState) {
        let error = dom.in_scope(scope.id(), has_context::<ErrorContext>).and_then(|errors| errors.error());
        self.errors.extend(error.map(|error| error.to_string()));
        self.vnode(dom, scope.root_node());
    }

    fn vnode(&mut self, dom: &VirtualDom, vnode: &VNode) {
        for root in vnode.template.roots {
            self.node(dom, vnode, root);
        }
    }

    fn node(&mut self, dom: &VirtualDom, vnode: &VNode, node: &TemplateNode) {
        match node {
            TemplateNode::Element { tag, attrs, children, .. } => {
                for attribute in *attrs {
                    match attribute {
                        TemplateAttribute::Static { name, value, namespace } => self.attribute(tag, name, *namespace, value),
                        TemplateAttribute::Dynamic { id } => {
                            for attribute in &*vnode.dynamic_attrs[*id] {
                                let value = match &attribute.value {
                                    AttributeValue::Text(text) => text.clone(),
                                    AttributeValue::Float(number) => number.to_string(),
                                    AttributeValue::Int(number) => number.to_string(),
                                    _ => continue,
                                };
                                self.attribute(tag, attribute.name, attribute.namespace, &value);
                            }
                        }
                    }
                }
                for child in *children {
                    self.node(dom, vnode, child);
                }
            }
            TemplateNode::Text { .. } => {}
            TemplateNode::Dynamic { id } => match &vnode.dynamic_nodes[*id] {
                DynamicNode::Component(component) => {
                    if let Some(scope) = component.mounted_scope(*id, vnode, dom) {
                        self.scope(dom, scope);
                    }
                }
                DynamicNode::Fragment(nodes) => {
                    for vnode in nodes {
                        self.vnode(dom, vnode);
                    }
                }
                DynamicNode::Text(_) | DynamicNode::Placeholder(_) => {}
            },
        }
    }

    fn attribute(&mut self, tag: &str, name: &str, namespace: Option<&str>, value: &str) {
        if namespace.is_none() {
            self.asks_for_a_password |= match name {
                "type" => tag.eq_ignore_ascii_case("input") && is_password(value),
                "dangerous_inner_html" => has_password_field(tag, value),
                _ => false,
            };
        }
        let style = match namespace {
            Some("style") => format!("{name}: {value}"),
            None if name == "style" => value.to_string(),
            _ => return,
        };
        let element = format!("<{tag} style=\"{style}\">");
        if !value.is_empty() && !self.styles.contains(&element) {
            self.styles.push(element);
        }
    }
}

/// Whether a browser takes this type of an input for a password's.
fn is_password(kind: &str) -> bool {
    kind.eq_ignore_ascii_case("password")
}

/// Whether HTML the application puts into an element as text has a field for a password. HTML that
/// cannot be read is no page either: reading the page for the document says so.
fn has_password_field(tag: &str, content: &str) -> bool {
    // With its element around it: in a <textarea> a tag is text.
    html::read(&format!("<{tag}>{content}</{tag}>")).is_ok_and(|pieces| {
        pieces.iter().any(|piece| matches!(piece, Piece::Start(tag) if tag.name == "input" && tag.attribute("type").is_some_and(|kind| is_password(&kind))))
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::prerender::document::HeadElement;

    #[test]
    fn an_address_in_the_routers_own_form_is_the_same_page() {
        for (one, other) in [("/", ""), ("/a/", "/a"), ("/a?x=1#y", "/a"), ("/caf%C3%A9", "/caf\u{e9}"), ("/a%2fb", "/a%2Fb"), ("/50%", "/50%")] {
            assert!(same_address(one, other), "{one} {other}");
        }
        for (one, other) in [("/a", "/b"), ("/A", "/a"), ("/", "/a"), ("/007", "/7")] {
            assert!(!same_address(one, other), "{one} {other}");
        }
    }

    #[test]
    fn a_page_that_is_not_for_search_engines_says_so_in_its_head() {
        let document = |name: &str, content: &str| PageDocument {
            head: vec![HeadElement {
                name: "meta".to_string(),
                attributes: vec![("name".to_string(), name.to_string()), ("content".to_string(), content.to_string())],
                contents: None,
            }],
            ..Default::default()
        };
        assert!(asks_not_to_be_listed(&document("robots", "NOINDEX, follow")));
        assert!(asks_not_to_be_listed(&document("Robots", "none")));
        assert!(!asks_not_to_be_listed(&document("robots", "nofollow")));
        assert!(!asks_not_to_be_listed(&document("description", "noindex")));
        assert!(!asks_not_to_be_listed(&PageDocument::default()));
    }

    #[test]
    fn a_field_for_a_password_is_found_in_html_that_is_put_in_as_text() {
        for content in ["<form><input name=\"key\" type=\"password\"></form>", "<INPUT TYPE=PassWord>", "<p>a</p><input type='&#112;assword'/>"] {
            assert!(has_password_field("div", content), "{content}");
        }
        for content in ["password", "<code>&lt;input type=\"password\"&gt;</code>", "<p title='<input type=\"password\">'>a</p>", "<input name=\"password\">", "<!--<input type=\"password\">-->"] {
            assert!(!has_password_field("div", content), "{content}");
        }
        assert!(!has_password_field("textarea", "<input type=\"password\">"));
    }

    #[test]
    fn each_failure_says_what_to_do() {
        let words = |status: u16, body: &str| failed_request(&Failure { address: "/api/x".to_string(), error: ApiError::from_response(status, body) });
        let (code, why) = words(404, "");
        assert!(code == "not_found" && why.contains("/api/x was 404") && why.contains("ISitePages"), "{why}");
        let (code, why) = words(401, "");
        assert!(code == "request_failed" && why.contains("attached()"), "{why}");
        let (_, why) = words(500, r#"{"title":"No.","code":"broken"}"#);
        assert!(why.contains("was 500 (broken: \"No.\")"), "{why}");
        let lost = ApiError::Network { cause: "connection refused".to_string() };
        let (_, why) = failed_request(&Failure { address: "/api/x".to_string(), error: lost });
        assert!(why.contains("connection refused"), "{why}");
    }
}
