//! The page's own texts, in the browser: what the pointers of its block of answers point at.
//!
//! Dioxus's HTML renderer writes a number before each text that can change, as a comment
//! (`<!--node-id14-->`, and `<!--#-->` after the text), and on each element the application will bind
//! (`data-node-hydration="14,..."`).

use std::borrow::Cow;
use std::cell::OnceCell;
use std::collections::HashMap;

use wasm_bindgen::JsCast;
use web_sys::{Document, Element, Node};

use super::{block, page_code};

/// NodeFilter.SHOW_COMMENT.
const COMMENTS_ONLY: u32 = 128;

/// The answers the page carries, by the address of their requests. None when it carries no block, or
/// one of another format: they are then asked of the backend. The same for an answer that points at
/// something the page lacks.
pub(super) fn answers() -> HashMap<String, String> {
    read().unwrap_or_default()
}

fn read() -> Option<HashMap<String, String>> {
    let document = web_sys::window()?.document()?;
    let block = document.get_element_by_id(block::ID)?.text_content()?;
    let root = document.query_selector(&format!("[{}]", page_code::ATTRIBUTE)).ok()??;
    let texts = numbered_texts(&document, &root).unwrap_or_default();
    // Most pages point at no attribute.
    let elements = OnceCell::new();
    let places = |number: u32, attribute: Option<&str>| match attribute {
        None => texts.get(&number).map(text_after).map(Cow::Owned),
        Some(name) => elements.get_or_init(|| numbered_elements(&root)).get(&number)?.get_attribute(name).map(Cow::Owned),
    };
    let answers = block::answers(&block, &places)?;
    Some(answers.into_iter().filter_map(|answer| Some((answer.address, answer.body?))).collect())
}

/// The comments that number a text, by their numbers.
fn numbered_texts(document: &Document, root: &Element) -> Option<HashMap<u32, Node>> {
    let comments = document.create_tree_walker_with_what_to_show(root, COMMENTS_ONLY).ok()?;
    let mut texts = HashMap::new();
    while let Some(comment) = comments.next_node().ok()? {
        let number = comment.node_value().and_then(|mark| mark.strip_prefix("node-id")?.parse().ok());
        if let Some(number) = number {
            texts.insert(number, comment);
        }
    }
    Some(texts)
}

/// The text that follows a comment. A browser may have made several nodes of a very long one.
fn text_after(comment: &Node) -> String {
    let mut text = String::new();
    let mut next = comment.next_sibling();
    while let Some(node) = next.filter(|node| node.node_type() == Node::TEXT_NODE) {
        text.push_str(&node.node_value().unwrap_or_default());
        next = node.next_sibling();
    }
    text
}

fn numbered_elements(root: &Element) -> HashMap<u32, Element> {
    const NUMBER: &str = "data-node-hydration";
    let mut elements = HashMap::new();
    let Ok(marked) = root.query_selector_all(&format!("[{NUMBER}]")) else {
        return elements;
    };
    for at in 0..marked.length() {
        let element = marked.item(at).and_then(|node| node.dyn_into::<Element>().ok());
        let number = element.as_ref().and_then(|element| element.get_attribute(NUMBER)?.split(',').next()?.parse().ok());
        if let (Some(element), Some(number)) = (element, number) {
            elements.insert(number, element);
        }
    }
    elements
}
