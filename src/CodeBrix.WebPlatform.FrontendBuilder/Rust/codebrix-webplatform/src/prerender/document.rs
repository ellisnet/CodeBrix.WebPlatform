//! What a page asks of the document around it while it is drawn: its title, the classes of `<html>`
//! and `<body>`, and the elements for its head.
//!
//! On the build machine there is no document, so all of it is kept for the renderer, which writes
//! it into the page ([`take`]). The title and the classes come from [`crate::browser`]; the head
//! elements (and a title asked for through Dioxus) from Dioxus's `document` components, which hand
//! them to the [`Document`](dioxus_document::Document) the renderer put into the application's root
//! context: [`KeptDocument`].
//!
//! In a browser the title and the classes are kept while the application is being attached, and set
//! once it is live: the page arrived with the right ones, and a page that is still loading asks for
//! others first. (Head elements asked for meanwhile are dioxus-web's business.)

use std::cell::RefCell;

/// What a page has asked of its document.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct PageDocument {
    /// The title it set last.
    pub title: Option<String>,
    /// The classes it set last.
    pub classes: Option<PageClasses>,
    /// The elements it asked for in the head, in the order it asked.
    #[cfg(not(target_arch = "wasm32"))]
    pub head: Vec<HeadElement>,
}

/// The classes of the two elements an application does not draw itself, each as the value of a
/// `class` attribute; empty for none.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct PageClasses {
    /// Those of `<html>`.
    pub html: String,
    /// Those of `<body>`.
    pub body: String,
}

/// An element for the page's head, as Dioxus described it: neither escaped nor checked.
#[cfg(not(target_arch = "wasm32"))]
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct HeadElement {
    /// The element's name: `link`, `meta`, `script`, `style`.
    pub name: String,
    /// Its attributes. The names are those of the DOM (`crossOrigin`); in HTML their case does not
    /// matter.
    pub attributes: Vec<(String, String)>,
    /// What stands in it: a script's or style's text.
    pub contents: Option<String>,
}

thread_local! {
    static KEPT: RefCell<PageDocument> = const {
        RefCell::new(PageDocument {
            title: None,
            classes: None,
            #[cfg(not(target_arch = "wasm32"))]
            head: Vec::new(),
        })
    };
}

/// Hands over what has been kept, and keeps nothing of it.
pub fn take() -> PageDocument {
    KEPT.try_with(RefCell::take).unwrap_or_default()
}

/// Keeps the title instead of its being set. False when it is to be set now.
pub(crate) fn keep_title(title: &str) -> bool {
    keep(|kept| kept.title = Some(title.to_string()))
}

/// Keeps the classes instead of their being set. False when they are to be set now.
pub(crate) fn keep_classes(html: &str, body: &str) -> bool {
    keep(|kept| kept.classes = Some(PageClasses { html: html.to_string(), body: body.to_string() }))
}

fn keep(change: impl FnOnce(&mut PageDocument)) -> bool {
    super::gate::attaching() && KEPT.try_with(|kept| change(&mut kept.borrow_mut())).is_ok()
}

/// The document of an application whose pages are drawn on the build machine: it keeps every head
/// element and title it is asked for. The renderer gives it to the application's root context:
///
/// ```ignore
/// dom.provide_root_context(Rc::new(KeptDocument) as Rc<dyn dioxus_document::Document>);
/// ```
///
/// It runs no script: `eval` answers that it is not supported, as where there is no document.
#[cfg(all(not(target_arch = "wasm32"), any(feature = "prerender", test)))]
#[derive(Clone, Copy, Debug, Default)]
pub struct KeptDocument;

#[cfg(all(not(target_arch = "wasm32"), any(feature = "prerender", test)))]
impl dioxus_document::Document for KeptDocument {
    fn eval(&self, js: String) -> dioxus_document::Eval {
        dioxus_document::NoOpDocument.eval(js)
    }

    fn set_title(&self, title: String) {
        keep_title(&title);
    }

    // The other `create_` functions of the trait all come here.
    fn create_head_element(&self, name: &str, attributes: &[(&str, String)], contents: Option<String>) {
        let element = HeadElement {
            name: name.to_string(),
            attributes: attributes.iter().map(|(name, value)| (name.to_string(), value.clone())).collect(),
            contents,
        };
        keep(|kept| kept.head.push(element));
    }
}
