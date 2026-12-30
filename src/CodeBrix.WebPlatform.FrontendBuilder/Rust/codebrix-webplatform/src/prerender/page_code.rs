//! THE CODE OF A PAGE, by which an application recognises the page it finds already drawn.
//!
//! A prerendered page is drawn by the application itself, compiled for the machine that builds the
//! site. The browser's copy of the application then draws the same page in its own memory and is
//! attached to the elements that are already on screen. That is only right when both drew the same
//! page, so the build machine writes what it drew into the page's root element, as
//! `data-attach="<nodes>:<code>"`, and the browser works out its own and compares. THE SAME LINES
//! are compiled into both: this module is the only place that knows what goes into the code and how
//! the mark is written.
//!
//! What goes into the code is WHAT IS IN THE PAGE: every element's name, every attribute's name and
//! value, every text and every empty place, in the order they stand in the page. What the page does
//! not show stays out: what a handler does (that there is one is in the page's marks, and goes in),
//! the numbers Dioxus gives its nodes, and where a component or a list begins and ends. The last
//! matters: the browser's application has a component around a lazily loaded piece that the build
//! machine's has not, and the page is the same.
//!
//! Not seen by the comparison, by its nature: a change to the TEXT of the page after it was
//! written, because the application takes that text as its data.
//!
//! Pure logic: compiles and is tested on the host.

use std::fmt;

use dioxus::dioxus_core::{
    Attribute, AttributeValue, DynamicNode, TemplateAttribute, TemplateNode, VNode, VirtualDom,
};

/// The attribute of the root element that carries a page's mark (the same name as
/// `dioxus_web::attach::ATTRIBUTE`).
pub const ATTRIBUTE: &str = "data-attach";

/// A page as an application has drawn it, in two numbers. Its text form is the value of
/// [`ATTRIBUTE`].
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct PageCode {
    /// How many nodes of the page the application binds itself to.
    pub nodes: usize,
    /// The code of everything in the page.
    pub code: u64,
}

impl PageCode {
    /// The code of the page `dom` has drawn, or `None` while a part of it is not there.
    pub fn of(dom: &VirtualDom) -> Option<PageCode> {
        let mut writer = Writer { nodes: 0, code: FNV_OFFSET };
        writer.vnode(dom, dom.base_scope().root_node())?;
        Some(PageCode { nodes: writer.nodes, code: writer.code })
    }

    /// Reads a mark; `None` when it is not one.
    pub fn parse(mark: &str) -> Option<PageCode> {
        let (nodes, code) = mark.split_once(':')?;
        Some(PageCode { nodes: nodes.parse().ok()?, code: u64::from_str_radix(code, 16).ok()? })
    }
}

impl fmt::Display for PageCode {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(formatter, "{}:{:016x}", self.nodes, self.code)
    }
}

/// What to do about a page that is drawn differently in the browser.
const RULE: &str = "What the application draws before it is attached must be what it drew when the page was prerendered: whatever only a \
                    browser can answer (the window's size, the time, WebGPU, who is signed in) has to wait for \
                    codebrix_webplatform::browser::attached(). When that cannot be done, do not prerender the page.";

/// Whether the page `dom` has drawn is the one `mark` was written for; when not, why, in words.
/// (`dioxus_web::attach::Hooks::check_page`.)
pub fn check(dom: &VirtualDom, mark: &str) -> Result<(), String> {
    let Some(written) = PageCode::parse(mark) else {
        return Err(format!("the page that arrived says {mark:?} of itself, which is not the mark of a prerendered page"));
    };
    let Some(own) = PageCode::of(dom) else {
        return Err("a part of the application's page is not there yet".to_string());
    };
    if own.nodes != written.nodes {
        return Err(format!(
            "the application's page has {} nodes to bind, the page that arrived has {}. {RULE}",
            own.nodes, written.nodes
        ));
    }
    if own.code != written.code {
        return Err(format!(
            "the application's page is not the one that was prerendered: as many nodes, but another element, attribute or \
             text (its code is {:016x}, the page that arrived says {:016x}). {RULE}",
            own.code, written.code
        ));
    }
    Ok(())
}

// The code is FNV-1a over 64 bits: it guards against a mistake, not against an attacker, and it is
// a few instructions of WebAssembly.
const FNV_OFFSET: u64 = 0xcbf2_9ce4_8422_2325;
const FNV_PRIME: u64 = 0x0000_0100_0000_01b3;

/// What the next piece is. Each piece is written with its kind, so that two pages differ in their
/// codes also where the same words stand in another role.
#[repr(u8)]
enum Piece {
    Element = 1,
    StaticAttribute,
    DynamicAttribute,
    Children,
    ElementEnd,
    StaticText,
    DynamicText,
    EmptyPlace,
    Text,
    Float,
    Int,
    True,
    False,
    Listener,
    Any,
    None,
}

struct Writer {
    nodes: usize,
    code: u64,
}

impl Writer {
    fn bytes(&mut self, bytes: &[u8]) {
        for byte in bytes {
            self.code = (self.code ^ u64::from(*byte)).wrapping_mul(FNV_PRIME);
        }
    }

    fn piece(&mut self, piece: Piece) {
        self.bytes(&[piece as u8]);
    }

    /// A text with its length, so that where one ends and the next begins is part of the code.
    fn text(&mut self, text: &str) {
        self.bytes(&(text.len() as u64).to_le_bytes());
        self.bytes(text.as_bytes());
    }

    fn name(&mut self, name: &str, namespace: Option<&str>) {
        self.text(name);
        self.text(namespace.unwrap_or_default());
    }

    fn vnode(&mut self, dom: &VirtualDom, vnode: &VNode) -> Option<()> {
        for root in vnode.template.roots {
            self.template_node(dom, vnode, root, true)?;
        }
        Some(())
    }

    fn template_node(&mut self, dom: &VirtualDom, vnode: &VNode, node: &TemplateNode, is_root: bool) -> Option<()> {
        match node {
            TemplateNode::Element { tag, namespace, attrs, children } => {
                // Bound: the first elements of a template, and those with attributes that change.
                let bound = is_root || attrs.iter().any(|attr| matches!(attr, TemplateAttribute::Dynamic { .. }));
                self.nodes += usize::from(bound);
                self.piece(Piece::Element);
                self.name(tag, *namespace);
                for attr in *attrs {
                    match attr {
                        TemplateAttribute::Static { name, value, namespace } => {
                            self.piece(Piece::StaticAttribute);
                            self.name(name, *namespace);
                            self.text(value);
                        }
                        TemplateAttribute::Dynamic { id } => {
                            for attribute in &*vnode.dynamic_attrs[*id] {
                                self.dynamic_attribute(attribute);
                            }
                        }
                    }
                }
                self.piece(Piece::Children);
                for child in *children {
                    self.template_node(dom, vnode, child, false)?;
                }
                self.piece(Piece::ElementEnd);
            }
            TemplateNode::Text { text } => {
                self.nodes += usize::from(is_root);
                self.piece(Piece::StaticText);
                self.text(text);
            }
            TemplateNode::Dynamic { id } => match &vnode.dynamic_nodes[*id] {
                DynamicNode::Text(text) => {
                    self.nodes += 1;
                    self.piece(Piece::DynamicText);
                    self.text(&text.value);
                }
                DynamicNode::Placeholder(_) => {
                    self.nodes += 1;
                    self.piece(Piece::EmptyPlace);
                }
                DynamicNode::Component(component) => {
                    self.vnode(dom, component.mounted_scope(*id, vnode, dom)?.root_node())?;
                }
                DynamicNode::Fragment(nodes) => {
                    for vnode in nodes {
                        self.vnode(dom, vnode)?;
                    }
                }
            },
        }
        Some(())
    }

    fn dynamic_attribute(&mut self, attribute: &Attribute) {
        self.piece(Piece::DynamicAttribute);
        self.name(attribute.name, attribute.namespace);
        match &attribute.value {
            AttributeValue::Text(text) => {
                self.piece(Piece::Text);
                self.text(text);
            }
            AttributeValue::Float(number) => {
                self.piece(Piece::Float);
                self.text(&number.to_string());
            }
            AttributeValue::Int(number) => {
                self.piece(Piece::Int);
                self.text(&number.to_string());
            }
            AttributeValue::Bool(true) => self.piece(Piece::True),
            AttributeValue::Bool(false) => self.piece(Piece::False),
            AttributeValue::Listener(_) => self.piece(Piece::Listener),
            AttributeValue::Any(_) => self.piece(Piece::Any),
            AttributeValue::None => self.piece(Piece::None),
        }
    }
}

#[cfg(test)]
mod tests {
    use dioxus::prelude::*;

    use super::*;

    fn drawn(app: fn() -> Element) -> VirtualDom {
        let mut dom = VirtualDom::new(app);
        dom.rebuild_in_place();
        dom
    }

    fn code(app: fn() -> Element) -> PageCode {
        PageCode::of(&drawn(app)).expect("a page that has been drawn")
    }

    #[component]
    fn Wrapper(children: Element) -> Element {
        children
    }

    fn page() -> Element {
        let word = "words";
        rsx! {
            h1 { class: "title", "A title" }
            p { id: "{word}", onclick: |_| {}, "Some {word}" }
            for number in 0..3 {
                li { key: "{number}", "{number}" }
            }
            if word.is_empty() {
                hr {}
            }
            "and a text of its own"
        }
    }

    fn page_in_a_component() -> Element {
        rsx! {
            Wrapper { {page()} }
        }
    }

    fn page_with_another_word() -> Element {
        let word = "a word";
        rsx! {
            h1 { class: "title", "A title" }
            p { id: "words", onclick: |_| {}, "Some {word}" }
        }
    }

    fn page_with_the_word() -> Element {
        let word = "words";
        rsx! {
            h1 { class: "title", "A title" }
            p { id: "words", onclick: |_| {}, "Some {word}" }
        }
    }

    #[test]
    fn the_same_page_has_the_same_code_every_time() {
        assert_eq!(code(page), code(page));
    }

    #[test]
    fn a_component_around_a_part_of_the_page_changes_nothing() {
        assert_eq!(code(page), code(page_in_a_component));
    }

    #[test]
    fn another_word_is_another_code_with_as_many_nodes() {
        let (one, other) = (code(page_with_the_word), code(page_with_another_word));
        assert_eq!(one.nodes, other.nodes);
        assert_ne!(one.code, other.code);
    }

    #[test]
    fn the_nodes_are_those_dioxus_marks_in_the_page() {
        for app in [page, page_in_a_component, page_with_the_word] as [fn() -> Element; 3] {
            let html = dioxus_ssr::pre_render(&drawn(app));
            let marks = [" data-node-hydration=\"", "<!--node-id", "<!--placeholder"];
            let marked: usize = marks.iter().map(|mark| html.matches(mark).count()).sum();
            assert_eq!(code(app).nodes, marked, "{html}");
        }
    }

    #[test]
    fn a_mark_is_read_as_it_was_written() {
        let code = code(page);
        assert_eq!(PageCode::parse(&code.to_string()), Some(code));
        for not_a_mark in ["", "12", "12:", ":00", "x:00", "12:xyz"] {
            assert_eq!(PageCode::parse(not_a_mark), None, "{not_a_mark}");
        }
    }

    #[test]
    fn a_page_is_recognised_by_its_own_mark_only() {
        let dom = drawn(page_with_the_word);
        let own = PageCode::of(&dom).expect("a page that has been drawn");
        assert_eq!(check(&dom, &own.to_string()), Ok(()));
        let said = |mark: String| check(&dom, &mark).expect_err("another page");
        assert!(said(code(page).to_string()).contains("nodes to bind"));
        assert!(said(code(page_with_another_word).to_string()).contains("another element, attribute or text"));
        assert!(said("yes".to_string()).contains("not the mark of a prerendered page"));
    }
}
