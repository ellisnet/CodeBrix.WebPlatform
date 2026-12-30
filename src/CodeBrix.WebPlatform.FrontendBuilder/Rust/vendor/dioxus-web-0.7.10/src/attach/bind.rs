// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: the places of the application's page and their binding.

use dioxus_core::{
    AttributeValue, DynamicNode, ElementId, TemplateAttribute, TemplateNode, VNode, VirtualDom,
    WriteMutations,
};
use wasm_bindgen::JsCast;
use web_sys::{Element, HtmlSelectElement, HtmlTextAreaElement};

// CodeBrix change: for a number that two nodes have (`settle_shared`).
use dioxus_interpreter_js::minimal_bindings;
use js_sys::Reflect;
use wasm_bindgen::JsValue;

use super::drawn::{Drawn, Kind, Shared};
use crate::dom::WebsysDom;

/// Bound to nothing: the table's index that no node of an application ever has.
const NOBODY: u32 = u32::MAX;

/// An attribute that has to be set on its element once more, the way an ordinary draw sets it
/// ([`is_set_again`]).
struct Property {
    // CodeBrix change: which place it belongs to, for a number that two nodes have.
    place: usize,
    id: ElementId,
    name: &'static str,
    namespace: Option<&'static str>,
    value: AttributeValue,
}

/// Every node of the page the application has drawn that is to be bound to a node of the browser's
/// page, in the order in which Dioxus's HTML renderer numbers them.
///
/// The walk is the one of `hydration/hydrate.rs`, without what streaming needs. It has to be in
/// step with `Renderer::render_template` of dioxus-ssr, which writes the numbers.
#[derive(Default)]
pub(super) struct Places {
    // CodeBrix change: with what each node is, for a number that two nodes have.
    /// The application's number of each node, and what the node is.
    nodes: Vec<(u32, Kind)>,
    /// How many of them are elements.
    pub(super) elements: u32,
    /// How many are texts. The renderer stands a comment before each and one behind it.
    pub(super) texts: u32,
    /// How many are empty places. The renderer writes a comment for each.
    pub(super) placeholders: u32,
    /// The elements that want to hear that they are there.
    #[cfg_attr(not(feature = "mounted"), allow(dead_code))]
    // CodeBrix change: with its place, for a number that two nodes have.
    mounted: Vec<(usize, ElementId)>,
    properties: Vec<Property>,
    /// Whether a field of a form has a content that HTML has other words for ([`fill_fields`]).
    fields: bool,
}

impl Places {
    /// The places of the page `virtual_dom` has drawn; none while a part of it is not there.
    pub(super) fn of(virtual_dom: &VirtualDom) -> Option<Places> {
        let mut places = Places::default();
        places.add_vnode(virtual_dom, virtual_dom.base_scope().root_node())?;
        Some(places)
    }

    fn add_vnode(&mut self, dom: &VirtualDom, vnode: &VNode) -> Option<()> {
        for (index, root) in vnode.template.roots.iter().enumerate() {
            self.add_template_node(dom, vnode, root, Some(vnode.mounted_root(index, dom)?))?;
        }
        Some(())
    }

    fn add_template_node(
        &mut self,
        dom: &VirtualDom,
        vnode: &VNode,
        node: &TemplateNode,
        root_id: Option<ElementId>,
    ) -> Option<()> {
        match node {
            TemplateNode::Element {
                tag,
                attrs,
                children,
                ..
            } => {
                let mut own_id = root_id;
                // CodeBrix change: the place of this element, if it has a number.
                let place = self.nodes.len();
                for attr in *attrs {
                    let index = match attr {
                        // Its element may have no number.
                        TemplateAttribute::Static { name, .. } => {
                            self.fields |= is_content_of_a_field(tag, name);
                            continue;
                        }
                        TemplateAttribute::Dynamic { id: index } => index,
                    };
                    // Also when the list is empty now: it may be filled later.
                    let id = vnode.mounted_dynamic_attribute(*index, dom)?;
                    own_id = Some(id);
                    for attribute in &*vnode.dynamic_attrs[*index] {
                        if matches!(attribute.value, AttributeValue::Listener(_)) {
                            if attribute.name == "onmounted" {
                                // CodeBrix change: with its place.
                                self.mounted.push((place, id));
                            }
                        } else if is_set_again(tag, attribute.name, attribute.namespace)
                            && is_plain(&attribute.value)
                        {
                            self.properties.push(Property {
                                // CodeBrix change: its place.
                                place,
                                id,
                                name: attribute.name,
                                namespace: attribute.namespace,
                                value: attribute.value.clone(),
                            });
                        }
                        self.fields |= is_content_of_a_field(tag, attribute.name);
                    }
                }
                if let Some(id) = own_id {
                    // CodeBrix change: with what it is.
                    self.nodes.push((id.0 as u32, Kind::Element));
                    self.elements += 1;
                }
                for child in *children {
                    self.add_template_node(dom, vnode, child, None)?;
                }
            }
            TemplateNode::Text { .. } => {
                if let Some(id) = root_id {
                    // CodeBrix change: with what it is.
                    self.nodes.push((id.0 as u32, Kind::Text));
                    self.texts += 1;
                }
            }
            TemplateNode::Dynamic { id: index } => match &vnode.dynamic_nodes[*index] {
                DynamicNode::Text(_) => {
                    let id = vnode.mounted_dynamic_node(*index, dom)?;
                    // CodeBrix change: with what it is.
                    self.nodes.push((id.0 as u32, Kind::Text));
                    self.texts += 1;
                }
                DynamicNode::Placeholder(_) => {
                    let id = vnode.mounted_dynamic_node(*index, dom)?;
                    // CodeBrix change: with what it is.
                    self.nodes.push((id.0 as u32, Kind::Placeholder));
                    self.placeholders += 1;
                }
                DynamicNode::Component(component) => {
                    let scope = component.mounted_scope(*index, vnode, dom)?;
                    self.add_vnode(dom, scope.root_node())?;
                }
                DynamicNode::Fragment(nodes) => {
                    for vnode in nodes {
                        self.add_vnode(dom, vnode)?;
                    }
                }
            },
        }
        Some(())
    }

    /// Binds the application to the page in the root element, which holds its page as Dioxus's HTML
    /// renderer writes it, with the interpreter's own routine. The properties and the mounted
    /// events are queued; [`WebsysDom::flush_edits`] carries them out.
    // CodeBrix change: `suspended`: whether a part of the application is behind a fallback.
    pub(super) fn bind(self, dom: &mut WebsysDom, suspended: bool) {
        let root = dom.root.clone();
        // CodeBrix change: the numbers that two nodes have, and who keeps each.
        let drawn = std::mem::take(&mut dom.drawn);
        let shared = drawn.shared(&self.nodes);
        let ids = numbers_to_bind(&self.nodes, &shared);
        // A browser's parser may make several nodes of one very long text (some begin another after
        // 65,536 characters), and the interpreter's routine takes what follows the first of them
        // for the mark behind the text, and removes it. This makes one node of them again.
        root.normalize();
        // CodeBrix change: a number that two nodes have goes to the one an ordinary draw leaves it with.
        dom.interpreter.base().hydrate(ids, vec![root.clone()]);
        settle_shared(dom, &self.nodes, &shared);
        if suspended {
            stand_ins_for(dom, drawn.gone(&self.nodes));
        }
        // CodeBrix change: a place that does not keep its number cannot be reached by it.
        let lost = |place: usize| shared.iter().any(|one| one.others.contains(&place));
        if let (true, Some(root)) = (self.fields, root.dyn_ref::<Element>()) {
            fill_fields(root);
        }
        for property in self.properties {
            // CodeBrix change: by its place then.
            if lost(property.place) {
                if let Some(element) = element_at(&root, property.place) {
                    set_on(element, property);
                }
                continue;
            }
            dom.set_attribute(
                property.name,
                property.namespace,
                &property.value,
                property.id,
            );
        }
        #[cfg(feature = "mounted")]
        // CodeBrix change: the event of a place that lost its number would reach the other one's handler.
        for (_, id) in self.mounted.into_iter().filter(|(place, _)| !lost(*place)) {
            dom.send_mount_event(id);
        }
    }
}

// CodeBrix change: new, from here to the end of `set_on`: a number that two nodes have.
//
// Dioxus's core can give two nodes of a page one number, when a suspense boundary goes behind its
// fallback again and comes back. Everything that is written later for the one or the other carries
// that number, and reaches the node the interpreter's table holds. In an ordinary draw that is the
// node that got the number last; a binding in the order of the page would often leave it with the
// other one. A comment for an empty place is bound after every element, so an element would lose its
// number to it, and the first attribute set on the element would stop the application.

/// The numbers as the interpreter's `hydrate` gets them, which binds the elements in the order of
/// the page and then the texts and empty places: only what is to keep a shared number has it among
/// the latter. An element always has its own, because its listeners are registered under it.
fn numbers_to_bind(nodes: &[(u32, Kind)], shared: &[Shared]) -> Vec<u32> {
    let mut numbers: Vec<u32> = nodes.iter().map(|(number, _)| *number).collect();
    for place in shared.iter().flat_map(|one| &one.others) {
        if nodes[*place].1 != Kind::Element {
            numbers[*place] = NOBODY;
        }
    }
    numbers
}

/// Gives every shared number that an element keeps to that element, when another element behind it
/// on the page has the number too, and so was bound last.
fn settle_shared(dom: &WebsysDom, nodes: &[(u32, Kind)], shared: &[Shared]) {
    for one in shared {
        let bound_later = |place: &usize| *place > one.keeps && nodes[*place].1 == Kind::Element;
        if nodes[one.keeps].1 == Kind::Element && one.others.iter().any(bound_later) {
            if let Some(element) = element_at(&dom.root, one.keeps) {
                put_into_table(dom, one.number, &element);
            }
        }
    }
}

/// Fills the interpreter's table where an ordinary draw has a node that is not on the page any more:
/// Dioxus's core goes on writing for some of what is behind a fallback, and a number without a node
/// would stop the application. The nodes are empty and never shown.
fn stand_ins_for(dom: &WebsysDom, gone: Vec<(u32, Kind)>) {
    for (number, kind) in gone {
        let node: web_sys::Node = match kind {
            Kind::Element => match dom.document.create_element("div") {
                Ok(element) => element.into(),
                Err(_) => continue,
            },
            Kind::Text => dom.document.create_text_node("").into(),
            Kind::Placeholder => dom.document.create_comment("").into(),
        };
        put_into_table(dom, number, &node);
    }
}

/// Writes one entry of the interpreter's table of nodes.
fn put_into_table(dom: &WebsysDom, number: u32, node: &JsValue) {
    let interpreter: &JsValue = dom.interpreter.base().as_ref();
    if let Ok(table) = Reflect::get(interpreter, &JsValue::from_str("nodes")) {
        let _ = Reflect::set_u32(&table, number, node);
    }
}

/// The element of a place, by the mark the page's HTML has for it.
fn element_at(root: &web_sys::Node, place: usize) -> Option<Element> {
    let mark = "data-node-hydration";
    let selector = format!("[{mark}=\"{place}\"],[{mark}^=\"{place},\"]");
    let root = root.dyn_ref::<Element>()?;
    root.query_selector(&selector).ok().flatten()
}

/// Sets an attribute on its element, not by the element's number.
fn set_on(element: Element, property: Property) {
    let value = match property.value {
        AttributeValue::Text(text) => text,
        AttributeValue::Float(number) => number.to_string(),
        AttributeValue::Int(number) => number.to_string(),
        AttributeValue::Bool(value) => value.to_string(),
        _ => return,
    };
    minimal_bindings::setAttributeInner(
        element.into(),
        property.name,
        JsValue::from_str(&value),
        property.namespace,
    );
}

/// Whether an attribute that can change has to be set on the element once more, because the element
/// may show something else than the page's HTML says:
///
/// - what the application holds of a form's field: a visitor may have changed the field before the
///   application was there to hear of it, and a browser gives a field its old content back when a
///   page is loaded again. The application would go on with a content the visitor does not see;
/// - a single style: a Content-Security-Policy without `'unsafe-inline'` refuses a `style` attribute
///   in HTML, but not a style that is set on the element.
fn is_set_again(tag: &str, name: &str, namespace: Option<&str>) -> bool {
    match name {
        _ if namespace == Some("style") => true,
        "value" => matches!(tag, "input" | "select" | "textarea"),
        "checked" => tag == "input",
        "selected" => tag == "option",
        _ => false,
    }
}

/// Whether an attribute is a content of a form's field that Dioxus names in its own way, so that the
/// page's HTML does not say it: a list and a many-line field have no attribute for their value, and
/// `initial_value` and its like are Dioxus's names for what HTML calls something else.
fn is_content_of_a_field(tag: &str, name: &str) -> bool {
    match name {
        "value" => matches!(tag, "select" | "textarea"),
        "initial_value" | "initial_checked" | "initial_selected" => true,
        _ => false,
    }
}

/// Gives the fields of forms the contents the application has for them, and says each the way HTML
/// says it. The HTML carries them under Dioxus's names ([`is_content_of_a_field`]), so they are
/// found there: also those whose value is fixed in the application's code, whose elements have no
/// number. Whoever writes the page may have written HTML's way beside Dioxus's, so that a field
/// shows its content before the application is there; then nothing changes here. What a visitor has
/// typed into a field with an `initial_value` stays.
fn fill_fields(root: &Element) {
    // (Dioxus's name, HTML's name, the elements that have it)
    for (name, html, tag) in [
        ("initial_value", "value", "input"),
        ("initial_checked", "checked", "input"),
        ("initial_selected", "selected", "option"),
    ] {
        for (field, content) in with_attribute(root, tag, name) {
            let is_text = html == "value";
            if (is_text || content == "true") && !field.has_attribute(html) {
                let _ = field.set_attribute(html, if is_text { &content } else { "" });
            }
        }
    }
    // The value last: it counts when a field has both.
    for name in ["initial_value", "value"] {
        for (field, content) in with_attribute(root, "textarea", name) {
            if let Some(field) = field.dyn_ref::<HtmlTextAreaElement>() {
                if field.default_value().ok().as_ref() != Some(&content) {
                    let _ = field.set_default_value(&content);
                }
                if name == "value" && field.value() != content {
                    field.set_value(&content);
                }
            }
        }
    }
    for (field, content) in with_attribute(root, "select", "value") {
        if let Some(list) = field.dyn_ref::<HtmlSelectElement>() {
            if list.value() != content {
                list.set_value(&content);
            }
        }
        if let Ok(Some(chosen)) = field.query_selector("option:checked") {
            if !chosen.has_attribute("selected") {
                let _ = chosen.set_attribute("selected", "");
            }
        }
    }
}

/// The elements of a kind that have an attribute, each with the attribute's value.
fn with_attribute(root: &Element, tag: &str, name: &str) -> Vec<(Element, String)> {
    let Ok(found) = root.query_selector_all(&format!("{tag}[{name}]")) else {
        return Vec::new();
    };
    (0..found.length())
        .filter_map(|index| found.get(index)?.dyn_into::<Element>().ok())
        .filter_map(|element| {
            let value = element.get_attribute(name)?;
            Some((element, value))
        })
        .collect()
}

/// Whether a value is one that is written on an element.
fn is_plain(value: &AttributeValue) -> bool {
    matches!(
        value,
        AttributeValue::Text(_)
            | AttributeValue::Float(_)
            | AttributeValue::Int(_)
            | AttributeValue::Bool(_)
    )
}
