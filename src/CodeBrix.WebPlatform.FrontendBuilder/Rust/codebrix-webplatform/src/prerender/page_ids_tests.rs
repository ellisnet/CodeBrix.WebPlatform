//! The numbers Dioxus gives the nodes of a page (`ElementId`), while suspense boundaries show their
//! fallback, go away and come back: no two nodes on the page ever have one number, and no change is
//! written to the page's root element or to a node that is not there. The platform's `dioxus-core`
//! is patched for this (its PATCH-NOTES.txt); an application that is attached to a page depends on
//! it, because the attach finds every node by its number.
//!
//! What a part waits for comes in one of a few steps here, and the tests go through every
//! combination, because which parts wait at the same time is what matters.

use std::cell::{Cell, RefCell};
use std::collections::HashMap;
use std::future::poll_fn;
use std::task::{Poll, Waker};

use dioxus::dioxus_core::{
    AttributeValue, DynamicNode, ElementId, Template, TemplateAttribute, TemplateNode, VNode,
    WriteMutations,
};
use dioxus::prelude::*;

use super::tests::asked_once;

// ---- Waiting, step by step ----------------------------------------------------------------------

const WAITS: usize = 6;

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

/// Ready from the step on that the combination under test says for wait number `i`, counted from
/// the step `from`.
async fn wait(i: usize, from: u32) {
    step(from + COMES_AT.get()[i]).await
}

/// Every combination of the steps at which the waits come.
fn combinations(steps: &[u32]) -> impl Iterator<Item = [u32; WAITS]> + '_ {
    (0..steps.len().pow(WAITS as u32)).map(|mut n| {
        std::array::from_fn(|_| {
            let step = steps[n % steps.len()];
            n /= steps.len();
            step
        })
    })
}

// ---- The page -----------------------------------------------------------------------------------

/// Looks at the changes Dioxus writes, and says which could not be carried out as meant.
#[derive(Default)]
struct Page {
    wrong: Vec<String>,
}

impl Page {
    fn at(&mut self, change: &str, id: ElementId) {
        if id.0 == 0 {
            self.wrong
                .push(format!("{change} aimed at the root element"));
        } else if id.0 == usize::MAX {
            self.wrong.push(format!("{change} aimed at no node"));
        }
    }
}

impl WriteMutations for Page {
    // The application's first nodes are put into the root element: the one change meant for it.
    fn append_children(&mut self, _: ElementId, _: usize) {}
    fn assign_node_id(&mut self, _: &'static [u8], id: ElementId) {
        self.at("a new number", id);
    }
    fn create_placeholder(&mut self, id: ElementId) {
        self.at("a new placeholder", id);
    }
    fn create_text_node(&mut self, _: &str, id: ElementId) {
        self.at("a new text", id);
    }
    fn load_template(&mut self, _: Template, _: usize, id: ElementId) {
        self.at("a new element", id);
    }
    fn replace_node_with(&mut self, id: ElementId, _: usize) {
        self.at("a replacement", id);
    }
    fn replace_placeholder_with_nodes(&mut self, _: &'static [u8], _: usize) {}
    fn insert_nodes_after(&mut self, id: ElementId, _: usize) {
        self.at("an insertion", id);
    }
    fn insert_nodes_before(&mut self, id: ElementId, _: usize) {
        self.at("an insertion", id);
    }
    fn set_attribute(
        &mut self,
        _: &'static str,
        _: Option<&'static str>,
        _: &AttributeValue,
        id: ElementId,
    ) {
        self.at("an attribute", id);
    }
    fn set_node_text(&mut self, _: &str, id: ElementId) {
        self.at("a text", id);
    }
    fn create_event_listener(&mut self, _: &'static str, id: ElementId) {
        self.at("a listener", id);
    }
    fn remove_event_listener(&mut self, _: &'static str, id: ElementId) {
        self.at("the end of a listener", id);
    }
    fn remove_node(&mut self, id: ElementId) {
        self.at("a removal", id);
    }
    fn push_root(&mut self, id: ElementId) {
        self.at("a move", id);
    }
}

/// The numbers of the nodes on the page, with what each belongs to.
fn numbers(dom: &VirtualDom, node: &VNode, found: &mut Vec<(ElementId, String)>) {
    fn one(
        dom: &VirtualDom,
        v: &VNode,
        n: &TemplateNode,
        root: Option<ElementId>,
        found: &mut Vec<(ElementId, String)>,
    ) {
        match n {
            TemplateNode::Element {
                tag,
                attrs,
                children,
                ..
            } => {
                let of_attribute = attrs.iter().find_map(|a| match a {
                    TemplateAttribute::Dynamic { id } => v.mounted_dynamic_attribute(*id, dom),
                    TemplateAttribute::Static { .. } => None,
                });
                found.extend(root.or(of_attribute).map(|id| (id, format!("<{tag}>"))));
                children
                    .iter()
                    .for_each(|child| one(dom, v, child, None, found));
            }
            TemplateNode::Text { text } => found.extend(root.map(|id| (id, format!("{text:?}")))),
            TemplateNode::Dynamic { id } => match &v.dynamic_nodes[*id] {
                DynamicNode::Text(text) => found.push((
                    v.mounted_dynamic_node(*id, dom).unwrap(),
                    format!("{:?}", text.value),
                )),
                DynamicNode::Placeholder(_) => found.push((
                    v.mounted_dynamic_node(*id, dom).unwrap(),
                    "an empty place".to_string(),
                )),
                DynamicNode::Component(c) => numbers(
                    dom,
                    c.mounted_scope(*id, v, dom).unwrap().root_node(),
                    found,
                ),
                DynamicNode::Fragment(nodes) => {
                    nodes.iter().for_each(|node| numbers(dom, node, found))
                }
            },
        }
    }
    for (i, root) in node.template.roots.iter().enumerate() {
        one(dom, node, root, node.mounted_root(i, dom), found);
    }
}

/// Runs the application through every step, and says what was wrong on the way.
fn run(app: fn() -> Element, comes_at: [u32; WAITS], last_step: u32) -> Vec<String> {
    COMES_AT.set(comes_at);
    STEP.set(0);
    WAITING.take();
    let mut page = Page::default();
    let mut dom = VirtualDom::new(app);
    dom.rebuild(&mut page);
    for now in 0..=last_step {
        STEP.set(now);
        WAITING.take().into_iter().for_each(Waker::wake);
        while asked_once(dom.wait_for_work()).is_ready() {
            dom.render_immediate(&mut page);
        }
        let mut found = Vec::new();
        numbers(&dom, dom.base_scope().root_node(), &mut found);
        let mut of = HashMap::new();
        for (id, what) in found {
            if let Some(other) = of.insert(id, what.clone()) {
                page.wrong.push(format!(
                    "step {now}: {other} and {what} have one number, {}",
                    id.0
                ));
            }
        }
    }
    page.wrong
}

fn assert_right_in_every_combination(app: fn() -> Element, steps: &[u32], last_step: u32) {
    let all = combinations(steps).count();
    let wrong = combinations(steps)
        .map(|c| (c, run(app, c, last_step)))
        .filter(|(_, w)| !w.is_empty())
        .collect::<Vec<_>>();
    if let Some((comes_at, what)) = wrong.first() {
        panic!(
            "{} of {all} combinations are wrong; the first, {comes_at:?}: {}",
            wrong.len(),
            what.join("; ")
        );
    }
}

// ---- An application that comes to rest ------------------------------------------------------------

/// Suspends until its piece has come, as a lazily loaded component does.
#[component]
fn Piece(n: usize) -> Element {
    let there = use_resource(|| wait(1, 0));
    there.suspend()?;
    rsx! { header { class: "piece-{n}", p { "piece {n}" } } }
}

#[component]
fn Article() -> Element {
    let text = use_resource(|| wait(2, 0));
    text.suspend()?;
    let aside = use_resource(|| wait(3, 0));
    let shown = aside().is_some();
    rsx! {
        Nothing {}
        Piece { n: 1 }
        Piece { n: 2 }
        p { "{shown}" }
        if shown { p { class: "aside-{shown}", "{shown}" } }
    }
}

#[component]
fn Nothing() -> Element {
    rsx! {}
}

#[component]
fn Lazy() -> Element {
    let there = use_resource(|| wait(0, 0));
    there.suspend()?;
    rsx! { Article {} }
}

#[component]
fn Loading(known: bool) -> Element {
    rsx! { div { class: "{known}", if known { b { "{known}" } } else { span { "{known}" } } } }
}

#[component]
fn After() -> Element {
    let there = use_resource(|| wait(1, 0));
    let more = use_resource(|| wait(5, 0));
    rsx! { if there().is_some() { div { class: "after-{more().is_some()}", "{more().is_some()}" } } }
}

fn a_page_with_pieces() -> Element {
    let site = use_resource(|| wait(4, 0));
    let known = site().is_some();
    rsx! {
        if known { nav { class: "{known}", "{known}" } }
        SuspenseBoundary { fallback: move |_| rsx! { Loading { known } }, Lazy {} }
        if known { footer { class: "{known}", "{known}" } }
        After {}
    }
}

#[test]
fn no_two_nodes_have_one_number_however_the_parts_of_a_page_come() {
    assert_right_in_every_combination(a_page_with_pieces, &[0, 1, 3], 4);
}

// ---- A boundary that goes behind the fallback of one further out ----------------------------------

/// The step at which everything that is drawn asks for something new.
const AGAIN: u32 = 4;

/// Outside the application's boundary: Dioxus's own, round the whole application, shows its fallback
/// while this waits, for the second time after `AGAIN`.
#[component]
fn Outer() -> Element {
    let mut question = use_signal(|| 0);
    use_future(move || async move {
        step(AGAIN).await;
        question.set(1);
    });
    let answer = use_resource(move || {
        let asked = question();
        async move {
            if asked == 0 {
                wait(0, 0).await
            } else {
                wait(1, AGAIN).await
            }
        }
    });
    answer.suspend()?;
    rsx! { h1 { class: "outer-{question}", "{question}" } }
}

#[component]
fn Inner() -> Element {
    let mut question = use_signal(|| 0);
    use_future(move || async move {
        wait(2, AGAIN).await;
        question.set(1);
    });
    let answer = use_resource(move || {
        let from = if question() == 0 { 0 } else { AGAIN };
        async move { wait(3, from).await }
    });
    answer.suspend()?;
    rsx! { h2 { class: "inner-{question}", "{question}" } }
}

/// Changes a text, a class, and which nodes there are.
#[component]
fn Changing(at: usize) -> Element {
    let mut count = use_signal(|| 0);
    use_future(move || async move {
        wait(at, AGAIN).await;
        count.set(1);
        wait(at, AGAIN + 1).await;
        count.set(2);
    });
    rsx! {
        p { class: "count-{count}", b { id: "b-{count}", "{count}" } }
        if count() == 1 { i { "one" } }
        for n in 0..count() { u { class: "n-{n}", "{n}" } }
    }
}

fn a_boundary_behind_another() -> Element {
    rsx! {
        Outer {}
        SuspenseBoundary { fallback: |_| rsx! { em { "waiting" } }, Inner {} Changing { at: 4 } }
        Changing { at: 5 }
    }
}

#[test]
fn nothing_is_written_for_what_is_behind_the_fallback_of_an_outer_boundary() {
    assert_right_in_every_combination(a_boundary_behind_another, &[0, 1, 3], 2 * AGAIN + 4);
}
