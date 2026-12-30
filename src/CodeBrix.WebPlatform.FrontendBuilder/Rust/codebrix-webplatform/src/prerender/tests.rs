//! What the crate does while a page is drawn on the build machine, and while an application is
//! attached to such a page: outside a browser both are the same state, begun and (for the browser's
//! side) ended by hand.

use std::cell::Cell;
use std::future::Future;
use std::pin::pin;
use std::rc::Rc;
use std::task::{Context, Poll, Waker};

use dioxus::dioxus_core::NoOpMutations;
use dioxus::prelude::*;
use dioxus_document::Document;

use super::document::{HeadElement, KeptDocument, PageClasses, PageDocument};
use super::{answers, document, gate, stand_ins};
use crate::dates::Date;
use crate::{attach, browser};

/// The application is being attached (or a page is being drawn on the build machine) until this is
/// dropped or [`Attaching::end`] is called.
pub(crate) struct Attaching;

impl Attaching {
    pub(crate) fn begin() -> Attaching {
        attach::begin();
        Attaching
    }

    /// The application is live: what the browser's side does when its attach is over.
    pub(crate) fn end(self) {
        attach::end();
        gate::ask_again();
    }
}

impl Drop for Attaching {
    fn drop(&mut self) {
        attach::end();
        document::take();
        answers::take();
        stand_ins::forget_for_tests();
    }
}

/// What `future` says when it is asked once.
pub(crate) fn asked_once<F: Future>(future: F) -> Poll<F::Output> {
    pin!(future).poll(&mut Context::from_waker(Waker::noop()))
}

fn html(dom: &VirtualDom) -> String {
    dioxus_ssr::render(dom)
}

/// Draws what wants to be drawn again.
fn draw_again(dom: &mut VirtualDom) {
    assert!(asked_once(dom.wait_for_work()).is_ready(), "nothing asks to be drawn");
    dom.render_immediate(&mut NoOpMutations);
}

// ---- The gates ---------------------------------------------------------------------------------

#[test]
fn what_can_wait_for_its_answer_waits_until_the_application_is_attached() {
    let attaching = Attaching::begin();
    let mut sleep = pin!(browser::sleep_ms(1));
    let mut webgpu = pin!(browser::has_webgpu_adapter());
    let mut cx = Context::from_waker(Waker::noop());
    assert!(sleep.as_mut().poll(&mut cx).is_pending());
    assert!(webgpu.as_mut().poll(&mut cx).is_pending());
    attaching.end();
    // Outside a browser there is nothing to wait for after that, and no WebGPU.
    assert_eq!(sleep.poll(&mut cx), Poll::Ready(()));
    assert_eq!(webgpu.poll(&mut cx), Poll::Ready(false));
}

#[test]
fn what_cannot_wait_is_not_known_until_the_application_is_attached() {
    let _attaching = Attaching::begin();
    assert!(browser::attaching());
    assert_eq!(browser::origin(), "");
    assert_eq!(browser::today_if_known(), None);
    assert_eq!(browser::local_hour_if_known(), None);
    assert_eq!(browser::local_time("2026-11-18T13:05:00Z"), "");
}

#[test]
fn no_helper_needs_a_browser_and_none_answers_differently_on_another_machine() {
    assert!(!browser::attaching());
    assert_eq!(asked_once(browser::attached()), Poll::Ready(()));
    assert_eq!(asked_once(browser::sleep_ms(1000)), Poll::Ready(()));
    assert_eq!(asked_once(browser::has_webgpu_adapter()), Poll::Ready(false));
    assert_eq!(browser::origin(), "");
    assert_eq!(browser::today_if_known(), None);
    assert_eq!(browser::today(), Date { year: 1970, month: 1, day: 1 });
    assert_eq!(browser::local_hour_if_known(), None);
    assert_eq!(browser::local_hour(), 0);
    assert_eq!(browser::local_time("2026-11-18T13:05:00Z"), "");
    assert_eq!(browser::opened_query(), "");
    assert_eq!(browser::opened_query_value("view"), None);
    browser::capture_opened_query();
    browser::navigate("/somewhere");
    browser::set_title("A title");
    browser::set_document_classes("light", "wide");
    assert_eq!(document::take(), PageDocument::default(), "nothing is kept when nobody is drawing for a renderer");
}

thread_local! {
    static DRAWN: Cell<usize> = const { Cell::new(0) };
}

/// Draws "?" while the browser's answer is not known, and "!" once it is.
fn page_that_asks() -> Element {
    DRAWN.with(|drawn| drawn.set(drawn.get() + 1));
    let answer = if browser::attaching() { "?" } else { "!" };
    rsx! {
        p { "{answer}" }
        PartThatAsksNothing {}
        PartWithAMemo {}
    }
}

#[component]
fn PartThatAsksNothing() -> Element {
    rsx! { "-" }
}

#[component]
fn PartWithAMemo() -> Element {
    let known = use_memo(|| !browser::attaching());
    rsx! { "{known}" }
}

#[test]
fn a_component_that_was_told_not_known_is_drawn_again_with_the_answer() {
    DRAWN.with(|drawn| drawn.set(0));
    let attaching = Attaching::begin();
    let mut dom = VirtualDom::new(page_that_asks);
    dom.rebuild_in_place();
    assert_eq!(html(&dom), "<p>?</p>-false");
    assert!(asked_once(dom.wait_for_work()).is_pending(), "the page has come to rest");
    attaching.end();
    draw_again(&mut dom);
    assert_eq!(html(&dom), "<p>!</p>-true");
    assert_eq!(DRAWN.with(Cell::get), 2);
    // It is not asked for a third time.
    gate::ask_again();
    assert!(asked_once(dom.wait_for_work()).is_pending());
}

#[test]
fn on_an_ordinary_page_the_answer_is_there_at_once_and_nothing_is_drawn_again() {
    let mut dom = VirtualDom::new(page_that_asks);
    dom.rebuild_in_place();
    assert_eq!(html(&dom), "<p>!</p>-true");
    gate::ask_again();
    assert!(asked_once(dom.wait_for_work()).is_pending());
}

#[test]
fn a_component_that_is_gone_is_not_asked_again() {
    let attaching = Attaching::begin();
    let mut dom = VirtualDom::new(page_that_asks);
    dom.rebuild_in_place();
    drop(dom);
    attaching.end();
}

// ---- Answers that are made up ------------------------------------------------------------------

#[test]
fn a_helper_that_makes_its_answer_up_on_the_build_machine_is_noted_once() {
    let _attaching = Attaching::begin();
    browser::today_if_known();
    browser::local_hour_if_known();
    browser::local_time("2026-11-18T13:05:00Z");
    browser::origin();
    assert_eq!(stand_ins::noted(), Vec::<&str>::new());
    browser::today();
    browser::local_hour();
    browser::today();
    assert_eq!(stand_ins::noted(), vec!["browser::today", "browser::local_hour"]);
}

#[test]
fn nothing_is_noted_when_no_page_is_being_drawn_for_a_renderer() {
    browser::today();
    assert_eq!(stand_ins::noted(), Vec::<&str>::new());
}

// ---- What the page asks of its document --------------------------------------------------------

#[test]
fn the_title_and_the_classes_a_page_sets_last_are_kept() {
    let _attaching = Attaching::begin();
    browser::set_title("Loading");
    browser::set_document_classes("light", "");
    browser::set_title("The garden");
    browser::set_document_classes("light", "wide");
    let kept = document::take();
    assert_eq!(kept.title.as_deref(), Some("The garden"));
    assert_eq!(kept.classes, Some(PageClasses { html: "light".to_string(), body: "wide".to_string() }));
    assert_eq!(document::take(), PageDocument::default());
}

fn page_with_a_head() -> Element {
    rsx! {
        dioxus_document::Title { "The garden" }
        dioxus_document::Link { rel: "stylesheet", href: "/assets/garden.css" }
        // The same one again: Dioxus asks for it once.
        dioxus_document::Link { rel: "stylesheet", href: "/assets/garden.css" }
        dioxus_document::Meta { name: "description", content: "Fig trees & roses" }
        dioxus_document::Style { "p {{ margin: 0 }}" }
        h1 { "The garden" }
    }
}

#[test]
fn the_head_elements_a_page_asks_dioxus_for_are_kept_in_their_order() {
    let _attaching = Attaching::begin();
    let mut dom = VirtualDom::new(page_with_a_head);
    dom.provide_root_context(Rc::new(KeptDocument) as Rc<dyn Document>);
    dom.rebuild_in_place();
    let element = |name: &str, attributes: &[(&str, &str)], contents: Option<&str>| HeadElement {
        name: name.to_string(),
        attributes: attributes.iter().map(|(name, value)| (name.to_string(), value.to_string())).collect(),
        contents: contents.map(str::to_string),
    };
    let kept = document::take();
    assert_eq!(kept.title.as_deref(), Some("The garden"));
    assert_eq!(
        kept.head,
        vec![
            element("link", &[("rel", "stylesheet"), ("href", "/assets/garden.css")], None),
            element("meta", &[("name", "description"), ("content", "Fig trees & roses")], None),
            element("style", &[], Some("p { margin: 0 }")),
        ]
    );
    assert_eq!(html(&dom), "<h1>The garden</h1>");
}

// ---- A lazily loaded piece outside a browser ----------------------------------------------------

/// Two numbers a C function takes in floating-point registers and a Rust function in another.
#[derive(Clone, Copy)]
struct Place {
    x: f32,
    y: f32,
}

/// Larger than what is passed in registers, and with a part that owns memory: what a component's
/// properties look like to the function that draws it.
struct Properties {
    name: String,
    numbers: [u64; 6],
}

static SUM: wasm_splitter::LazyLoader<Place, f32> = wasm_splitter::LazyLoader::preloaded(|place| place.x + 10.0 * place.y);

static LENGTHS: wasm_splitter::LazyLoader<Properties, usize> =
    wasm_splitter::LazyLoader::preloaded(|properties| properties.name.len() + properties.numbers.iter().sum::<u64>() as usize);

/// The platform's wasm-splitter carries a correction for this: a piece that is there already is an
/// ordinary Rust function, and has to be called as one, or its argument arrives damaged.
#[test]
fn a_lazily_loaded_piece_gets_its_argument_whole_outside_a_browser() {
    assert_eq!(asked_once(SUM.load()), Poll::Ready(true));
    for (x, y) in [(1.0, 2.0), (3.5, 4.0), (0.25, -8.0)] {
        assert_eq!(SUM.call(Place { x, y }).ok(), Some(x + 10.0 * y));
    }
    assert_eq!(asked_once(LENGTHS.load()), Poll::Ready(true));
    let properties = Properties { name: "a room".to_string(), numbers: [1, 2, 3, 5, 8, 13] };
    assert_eq!(LENGTHS.call(properties).ok(), Some(38));
    assert_eq!(wasm_splitter::loads_under_way(), 0);
}
