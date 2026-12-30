//! Which node a number reaches after an attach, when Dioxus's core has given two nodes of a page one
//! number (it can, when what is behind a suspense fallback comes back): the one an ordinary draw
//! would have left it with. The rule is `attach::drawn` of the platform's `dioxus-web`; here it is
//! held against a small model of the page, in which every change is carried out as the browser's
//! side of Dioxus carries it out.
//!
//! What a part waits for comes in one of a few steps, and the test goes through every combination,
//! because which parts wait at the same time is what matters.

use std::cell::{Cell, RefCell};
use std::collections::{BTreeMap, HashMap};
use std::future::poll_fn;
use std::task::{Poll, Waker};

use dioxus::dioxus_core::{
    AttributeValue, DynamicNode, ElementId, Template, TemplateAttribute, TemplateNode, VNode,
    WriteMutations,
};
use dioxus::prelude::*;
use dioxus_web::attach::drawn::{Drawn, Kind, Shared};

use super::tests::asked_once;

// ---- The page ----------------------------------------------------------------------------------

#[derive(Clone, Debug)]
enum What {
    Element(&'static str, BTreeMap<String, String>),
    Text(String),
    Placeholder,
}

#[derive(Debug)]
struct Node {
    what: What,
    parent: Option<usize>,
    children: Vec<usize>,
}

/// A page and the interpreter's hold on it: the table of the nodes' numbers, in which the last
/// entry counts, and the stack.
struct Page {
    nodes: Vec<Node>,
    table: HashMap<usize, usize>,
    stack: Vec<usize>,
    /// How many changes would have stopped the application: one for a number nobody has, or an
    /// attribute set on what is no element.
    stopped: usize,
}

impl Page {
    fn new() -> Page {
        let mut page = Page {
            nodes: Vec::new(),
            table: HashMap::new(),
            stack: Vec::new(),
            stopped: 0,
        };
        let root = page.add(What::Element("main", BTreeMap::new()), Vec::new());
        page.table.insert(0, root);
        page
    }

    fn add(&mut self, what: What, children: Vec<usize>) -> usize {
        let node = self.nodes.len();
        for child in &children {
            self.nodes[*child].parent = Some(node);
        }
        self.nodes.push(Node {
            what,
            parent: None,
            children,
        });
        node
    }

    fn template(&mut self, template: &TemplateNode) -> usize {
        match template {
            TemplateNode::Element {
                tag,
                attrs,
                children,
                ..
            } => {
                let attrs = attrs.iter().filter_map(|attr| match attr {
                    TemplateAttribute::Static { name, value, .. } => {
                        Some((name.to_string(), value.to_string()))
                    }
                    TemplateAttribute::Dynamic { .. } => None,
                });
                let attrs = attrs.collect();
                let children = children.iter().map(|child| self.template(child)).collect();
                self.add(What::Element(tag, attrs), children)
            }
            TemplateNode::Text { text } => self.add(What::Text(text.to_string()), Vec::new()),
            TemplateNode::Dynamic { .. } => self.add(What::Placeholder, Vec::new()),
        }
    }

    fn create(&mut self, node: usize, id: ElementId) {
        self.table.insert(id.0, node);
        self.stack.push(node);
    }

    fn at(&mut self, id: ElementId) -> Option<usize> {
        let node = self.table.get(&id.0).copied();
        self.stopped += usize::from(node.is_none());
        node
    }

    fn child(&self, path: &[u8]) -> usize {
        let top = *self.stack.last().unwrap();
        path.iter().fold(top, |node, index| {
            self.nodes[node].children[*index as usize]
        })
    }

    fn pop(&mut self, many: usize) -> Vec<usize> {
        self.stack.split_off(self.stack.len() - many)
    }

    fn detach(&mut self, node: usize) {
        if let Some(parent) = self.nodes[node].parent.take() {
            self.nodes[parent].children.retain(|child| *child != node);
        }
    }

    /// Puts nodes where `beside` stands, before or behind it.
    fn put(&mut self, beside: usize, behind: bool, nodes: Vec<usize>) {
        let Some(parent) = self.nodes[beside].parent else {
            return;
        };
        nodes.iter().for_each(|node| self.detach(*node));
        let siblings = &mut self.nodes[parent].children;
        let at = siblings.iter().position(|node| *node == beside).unwrap();
        let at = at + usize::from(behind);
        siblings.splice(at..at, nodes.iter().copied());
        nodes
            .iter()
            .for_each(|node| self.nodes[*node].parent = Some(parent));
    }

    fn says(&self, node: usize) -> String {
        let inside = self.nodes[node].children.iter();
        let inside: String = inside.map(|child| self.says(*child)).collect();
        match &self.nodes[node].what {
            What::Element(tag, attrs) => format!("<{tag} {attrs:?}>{inside}</{tag}>"),
            What::Text(text) => format!("[{text}]"),
            What::Placeholder => "!".to_string(),
        }
    }
}

impl WriteMutations for Page {
    fn append_children(&mut self, id: ElementId, m: usize) {
        let nodes = self.pop(m);
        if let Some(parent) = self.at(id) {
            for node in nodes {
                self.detach(node);
                self.nodes[node].parent = Some(parent);
                self.nodes[parent].children.push(node);
            }
        }
    }
    fn assign_node_id(&mut self, path: &'static [u8], id: ElementId) {
        let node = self.child(path);
        self.table.insert(id.0, node);
    }
    fn create_placeholder(&mut self, id: ElementId) {
        let node = self.add(What::Placeholder, Vec::new());
        self.create(node, id);
    }
    fn create_text_node(&mut self, value: &str, id: ElementId) {
        let node = self.add(What::Text(value.to_string()), Vec::new());
        self.create(node, id);
    }
    fn load_template(&mut self, template: Template, index: usize, id: ElementId) {
        let node = self.template(&template.roots[index]);
        self.create(node, id);
    }
    fn replace_node_with(&mut self, id: ElementId, m: usize) {
        let nodes = self.pop(m);
        if let Some(node) = self.at(id) {
            self.put(node, false, nodes);
            self.detach(node);
        }
    }
    fn replace_placeholder_with_nodes(&mut self, path: &'static [u8], m: usize) {
        let nodes = self.pop(m);
        let node = self.child(path);
        self.put(node, false, nodes);
        self.detach(node);
    }
    fn insert_nodes_after(&mut self, id: ElementId, m: usize) {
        let nodes = self.pop(m);
        if let Some(node) = self.at(id) {
            self.put(node, true, nodes);
        }
    }
    fn insert_nodes_before(&mut self, id: ElementId, m: usize) {
        let nodes = self.pop(m);
        if let Some(node) = self.at(id) {
            self.put(node, false, nodes);
        }
    }
    fn set_attribute(
        &mut self,
        name: &'static str,
        _: Option<&'static str>,
        value: &AttributeValue,
        id: ElementId,
    ) {
        let Some(node) = self.at(id) else { return };
        match (&mut self.nodes[node].what, value) {
            (What::Element(_, attrs), AttributeValue::Text(value)) => {
                attrs.insert(name.to_string(), value.clone());
            }
            (What::Element(..), _) => {}
            _ => self.stopped += 1,
        }
    }
    fn set_node_text(&mut self, value: &str, id: ElementId) {
        if let Some(node) = self.at(id) {
            if let What::Text(text) = &mut self.nodes[node].what {
                *text = value.to_string();
            }
        }
    }
    fn create_event_listener(&mut self, _: &'static str, _: ElementId) {}
    fn remove_event_listener(&mut self, _: &'static str, _: ElementId) {}
    fn remove_node(&mut self, id: ElementId) {
        // The one change that asks whether there is a node.
        if let Some(node) = self.table.get(&id.0) {
            self.detach(*node);
        }
    }
    fn push_root(&mut self, id: ElementId) {
        if let Some(node) = self.at(id) {
            self.stack.push(node);
        }
    }
}

// ---- The attach --------------------------------------------------------------------------------

/// A place of the application's page: its number, what it is, and its node of the page.
type Place = (u32, Kind, usize);

/// Writes the application's page, as the build machine does, and lists its places in order.
fn write(dom: &VirtualDom, vnode: &VNode, page: &mut Page, places: &mut Vec<Place>) -> Vec<usize> {
    let roots = vnode.template.roots.iter().enumerate();
    roots
        .flat_map(|(index, root)| {
            let id = vnode.mounted_root(index, dom);
            write_node(dom, vnode, root, id, page, places)
        })
        .collect()
}

fn write_node(
    dom: &VirtualDom,
    vnode: &VNode,
    node: &TemplateNode,
    mut id: Option<ElementId>,
    page: &mut Page,
    places: &mut Vec<Place>,
) -> Vec<usize> {
    let mut one = |page: &mut Page, what: What, kind: Kind, id: Option<ElementId>| {
        let node = page.add(what, Vec::new());
        places.extend(id.map(|id| (id.0 as u32, kind, node)));
        node
    };
    match node {
        TemplateNode::Element {
            tag,
            attrs,
            children,
            ..
        } => {
            let mut all = BTreeMap::new();
            for attr in *attrs {
                match attr {
                    TemplateAttribute::Static { name, value, .. } => {
                        all.insert(name.to_string(), value.to_string());
                    }
                    TemplateAttribute::Dynamic { id: index } => {
                        id = vnode.mounted_dynamic_attribute(*index, dom);
                        for attr in &*vnode.dynamic_attrs[*index] {
                            if let AttributeValue::Text(value) = &attr.value {
                                all.insert(attr.name.to_string(), value.clone());
                            }
                        }
                    }
                }
            }
            let element = one(page, What::Element(tag, all), Kind::Element, id);
            for child in *children {
                for child in write_node(dom, vnode, child, None, page, places) {
                    page.nodes[child].parent = Some(element);
                    page.nodes[element].children.push(child);
                }
            }
            vec![element]
        }
        TemplateNode::Text { text } => {
            vec![one(page, What::Text(text.to_string()), Kind::Text, id)]
        }
        TemplateNode::Dynamic { id: index } => {
            let id = vnode.mounted_dynamic_node(*index, dom);
            match &vnode.dynamic_nodes[*index] {
                DynamicNode::Text(text) => {
                    vec![one(page, What::Text(text.value.clone()), Kind::Text, id)]
                }
                DynamicNode::Placeholder(_) => {
                    vec![one(page, What::Placeholder, Kind::Placeholder, id)]
                }
                DynamicNode::Component(component) => {
                    let scope = component.mounted_scope(*index, vnode, dom).unwrap();
                    write(dom, scope.root_node(), page, places)
                }
                DynamicNode::Fragment(nodes) => nodes
                    .iter()
                    .flat_map(|vnode| write(dom, vnode, page, places))
                    .collect(),
            }
        }
    }
}

fn written(dom: &VirtualDom) -> (Page, Vec<Place>) {
    let (mut page, mut places) = (Page::new(), Vec::new());
    for node in write(dom, dom.base_scope().root_node(), &mut page, &mut places) {
        page.nodes[node].parent = Some(0);
        page.nodes[0].children.push(node);
    }
    (page, places)
}

/// The page of `dom` as it arrives, and as the attach leaves it: every place has its number, and a
/// number that two places have is where `drawn` says.
fn attached(dom: &VirtualDom, drawn: &Drawn) -> Page {
    let (mut page, places) = written(dom);
    let numbers: Vec<_> = places
        .iter()
        .map(|(number, kind, _)| (*number, *kind))
        .collect();
    for (number, _, node) in &places {
        page.table.insert(*number as usize, *node);
    }
    for shared in drawn.shared(&numbers) {
        page.table
            .insert(shared.number as usize, places[shared.keeps].2);
    }
    if dom.suspended_tasks_remaining() {
        for (number, kind) in drawn.gone(&numbers) {
            let node = page.add(
                match kind {
                    Kind::Element => What::Element("div", BTreeMap::new()),
                    Kind::Text => What::Text(String::new()),
                    Kind::Placeholder => What::Placeholder,
                },
                Vec::new(),
            );
            page.table.insert(number as usize, node);
        }
    }
    page
}

/// Hands every change to an ordinary page, to the account of what is skipped while the application
/// is not attached, and to the attached page after that.
struct Writer {
    ordinary: Page,
    drawn: Option<Drawn>,
    attached: Option<Page>,
}

macro_rules! to_all {
    ($(fn $name:ident($($arg:ident: $type:ty),*) $skipped:expr;)*) => {
        impl WriteMutations for Writer {
            $(fn $name(&mut self, $($arg: $type),*) {
                self.ordinary.$name($($arg),*);
                if let Some(page) = &mut self.attached {
                    page.$name($($arg),*);
                }
                if let Some(drawn) = &mut self.drawn {
                    let skipped: fn(&mut Drawn, $($type),*) = $skipped;
                    skipped(drawn, $($arg),*);
                }
            })*
        }
    };
}

to_all! {
    fn append_children(id: ElementId, m: usize) |d, id, m| d.append_children(id.0 as u32, m);
    fn assign_node_id(path: &'static [u8], id: ElementId) |d, path, id| d.assign_node_id(path, id.0 as u32);
    fn create_placeholder(id: ElementId) |d, id| d.create_placeholder(id.0 as u32);
    fn create_text_node(value: &str, id: ElementId) |d, _, id| d.create_text_node(id.0 as u32);
    fn load_template(template: Template, index: usize, id: ElementId) |d, template, index, id| d.load_template(&template.roots[index], id.0 as u32);
    fn replace_node_with(id: ElementId, m: usize) |d, id, m| d.replace_node_with(id.0 as u32, m);
    fn replace_placeholder_with_nodes(path: &'static [u8], m: usize) |d, path, m| d.replace_placeholder_with_nodes(path, m);
    fn insert_nodes_after(id: ElementId, m: usize) |d, id, m| d.insert_nodes_after(id.0 as u32, m);
    fn insert_nodes_before(id: ElementId, m: usize) |d, id, m| d.insert_nodes_before(id.0 as u32, m);
    fn set_attribute(name: &'static str, ns: Option<&'static str>, value: &AttributeValue, id: ElementId) |_, _, _, _, _| ();
    fn set_node_text(value: &str, id: ElementId) |_, _, _| ();
    fn create_event_listener(name: &'static str, id: ElementId) |_, _, _| ();
    fn remove_event_listener(name: &'static str, id: ElementId) |_, _, _| ();
    fn remove_node(id: ElementId) |d, id| d.remove_node(id.0 as u32);
    fn push_root(id: ElementId) |d, id| d.push_root(id.0 as u32);
}

// ---- Waiting, step by step ---------------------------------------------------------------------

const WAITS: usize = 6;
/// The steps from which on everything on the page changes: the first change, and another page.
const CHANGES: [u32; 2] = [10, 11];
const LAST_STEP: u32 = 12;

thread_local! {
    static STEP: Cell<u32> = const { Cell::new(0) };
    static COMES_AT: Cell<[u32; WAITS]> = const { Cell::new([0; WAITS]) };
    static WAITING: RefCell<Vec<Waker>> = const { RefCell::new(Vec::new()) };
}

/// Ready from the given step on.
async fn step(at: u32) {
    poll_fn(|cx| {
        if STEP.get() >= at {
            return Poll::Ready(());
        }
        WAITING.with_borrow_mut(|waiting| waiting.push(cx.waker().clone()));
        Poll::Pending
    })
    .await
}

/// Ready from the step on that the combination under test says for wait number `i`.
async fn wait(i: usize) {
    step(COMES_AT.get()[i]).await
}

/// Brings the application to rest at one step.
fn go_to(now: u32, dom: &mut VirtualDom, to: &mut Writer) {
    STEP.set(now);
    WAITING.take().into_iter().for_each(Waker::wake);
    while asked_once(dom.wait_for_work()).is_ready() {
        dom.render_immediate(to);
    }
}

// ---- An application whose parts come one by one ------------------------------------------------

/// How often everything has changed since the page came to rest.
#[derive(Clone, Copy)]
struct Changed(Signal<u32>);

fn changed() -> u32 {
    use_context::<Changed>().0()
}

/// Suspends until its piece has come, as a lazily loaded component does.
#[component]
fn Piece(n: usize) -> Element {
    let there = use_resource(|| wait(1));
    there.suspend()?;
    let changed = changed();
    rsx! { header { class: "piece-{n}-{changed}", p { "piece {n} {changed}" } } }
}

#[component]
fn Nothing() -> Element {
    rsx! {}
}

#[component]
fn Article() -> Element {
    let text = use_resource(|| wait(2));
    text.suspend()?;
    let aside = use_resource(|| wait(3));
    let changed = changed();
    if changed >= 2 {
        return rsx! { h1 { "another page" } };
    }
    rsx! {
        Nothing {}
        Piece { n: 1 }
        Piece { n: 2 }
        p { "{changed}" }
        if aside().is_some() { p { class: "aside-{changed}", "{changed}" } }
    }
}

#[component]
fn Lazy() -> Element {
    let there = use_resource(|| wait(0));
    there.suspend()?;
    rsx! { Article {} }
}

#[component]
fn Loading(known: bool) -> Element {
    rsx! { div { class: "{known}", if known { b { "{known}" } } else { span { "{known}" } } } }
}

#[component]
fn After() -> Element {
    let there = use_resource(|| wait(1));
    let more = use_resource(|| wait(5));
    let (more, changed) = (more().is_some(), changed());
    rsx! { if there().is_some() { div { id: "after-{changed}", class: "after-{more}", "{more}" } } }
}

fn app() -> Element {
    let mut changes = use_context_provider(|| Changed(Signal::new(0))).0;
    use_future(move || async move {
        for at in CHANGES {
            step(at).await;
            changes += 1;
        }
    });
    let site = use_resource(|| wait(4));
    let known = site().is_some();
    rsx! {
        if known { nav { class: "{known}", "{known}" } }
        SuspenseBoundary { fallback: move |_| rsx! { Loading { known } }, Lazy {} }
        if known { footer { class: "{known}", "{known}" } }
        After {}
    }
}

/// Whether the page is the application's own after all changes, and none stopped the application.
fn is_right(page: &Page, dom: &VirtualDom) -> bool {
    page.stopped == 0 && page.says(0) == written(dom).0.says(0)
}

#[test]
fn an_attached_page_follows_the_application_wherever_an_ordinarily_drawn_one_does() {
    const STEPS: [u32; 3] = [0, 1, 3];
    for mut n in 0..STEPS.len().pow(WAITS as u32) {
        let comes_at = std::array::from_fn(|_| {
            let step = STEPS[n % STEPS.len()];
            n /= STEPS.len();
            step
        });
        COMES_AT.set(comes_at);
        STEP.set(0);
        WAITING.take();

        let mut dom = VirtualDom::new(app);
        let mut to = Writer {
            ordinary: Page::new(),
            drawn: Some(Drawn::default()),
            attached: None,
        };
        dom.rebuild(&mut to);
        (0..CHANGES[0]).for_each(|now| go_to(now, &mut dom, &mut to));
        to.attached = Some(attached(&dom, &to.drawn.take().unwrap()));
        (CHANGES[0]..=LAST_STEP).for_each(|now| go_to(now, &mut dom, &mut to));

        let after_the_attach = to.attached.unwrap();
        assert!(
            is_right(&after_the_attach, &dom) || !is_right(&to.ordinary, &dom),
            "the attached page is wrong and one drawn ordinarily is not, when what the parts wait \
             for comes at the steps {comes_at:?}:\n{}",
            after_the_attach.says(0)
        );
    }
}

// ---- The rule, by hand -------------------------------------------------------------------------

#[test]
fn a_number_given_twice_stays_with_the_node_that_got_it_last() {
    let mut drawn = Drawn::default();
    drawn.create_text_node(1);
    drawn.create_placeholder(7);
    drawn.create_text_node(7);
    drawn.append_children(0, 3);
    let as_drawn = [(1, Kind::Text), (7, Kind::Placeholder), (7, Kind::Text)];
    let shared = |keeps: usize, others: Vec<usize>| Shared {
        number: 7,
        keeps,
        others,
    };
    assert_eq!(drawn.shared(&as_drawn), [shared(2, vec![1])]);

    // Moved to the front it is the first on the page, and still the one that got it last.
    drawn.push_root(7);
    drawn.insert_nodes_before(1, 1);
    let as_moved = [(7, Kind::Text), (1, Kind::Text), (7, Kind::Placeholder)];
    assert_eq!(drawn.shared(&as_moved), [shared(0, vec![2])]);
    assert_eq!(drawn.shared(&as_moved[..2]), []);
}

#[test]
fn a_number_of_a_node_that_is_gone_is_named_with_what_the_node_was() {
    let mut drawn = Drawn::default();
    drawn.create_text_node(1);
    drawn.create_placeholder(2);
    drawn.append_children(0, 2);
    drawn.remove_node(1);
    assert_eq!(drawn.gone(&[(2, Kind::Placeholder)]), [(1, Kind::Text)]);
}
