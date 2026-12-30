//! THE PROOF that a document gives the application everything the page was drawn from.
//!
//! The document is read back as a browser reads it, and every answer is put together from it by the
//! very code that will do so in the browser (`block`). Only when each is the answer the backend
//! gave, byte for byte, is the document one to publish. The marks are counted again too, as the
//! application will count them before it binds itself to the page.

use std::borrow::Cow;
use std::collections::HashMap;

use super::html::{self, Piece};
use super::index_html::Written;
use super::page_html;
use crate::prerender::block;

/// Proves the document. What is wrong comes with the code of the reason, and completes "the page ...
/// is not prerendered: ".
pub(super) fn prove(document: &Written, nodes: usize, answers: &[(String, String)]) -> Result<(), (&'static str, String)> {
    let page = page_html::read(&document.text[document.content.clone()]).map_err(|problem| ("html", problem))?;
    if page.marks != nodes {
        return Err((
            "html",
            format!(
                "the application has {nodes} nodes to bind, and a browser would find {} of them marked in the page. HTML that is put \
                 into it as text (dangerous_inner_html) must not hold marks of Dioxus's own",
                page.marks
            ),
        ));
    }
    if answers.is_empty() {
        return Ok(());
    }
    let texts: HashMap<(u32, Option<&str>), &str> =
        page.places.iter().map(|place| ((place.number, place.attribute.as_deref()), place.text.as_str())).collect();
    let places = |number: u32, attribute: Option<&str>| texts.get(&(number, attribute)).map(|text| Cow::Borrowed(*text));
    let carried = block_of(&document.text).and_then(|block| block::answers(block, &places));
    let carried = carried.ok_or_else(|| ("answers_not_proved", "the backend's answers cannot be read back from it".to_string()))?;
    for (at, (address, body)) in answers.iter().enumerate() {
        let back = carried.get(at).filter(|answer| answer.address == *address).and_then(|answer| answer.body.as_ref());
        if back != Some(body) {
            return Err((
                "answers_not_proved",
                format!(
                    "the backend's answer to {address} does not come back from it exactly, so the application in the browser would \
                     not draw the same page"
                ),
            ));
        }
    }
    Ok(())
}

/// The content of the element that holds the block, as a browser gives it.
fn block_of(document: &str) -> Option<&str> {
    let pieces = html::read(document).ok()?;
    let mut pieces = pieces.iter().skip_while(|piece| match piece {
        Piece::Start(tag) => tag.attribute("id").as_deref() != Some(block::ID),
        _ => true,
    });
    match pieces.nth(1)? {
        Piece::Text { text, .. } => Some(text),
        _ => None,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    const ANSWER: &str = r#"{"name":"The old fig tree"}"#;

    fn document(content: &str, block: &str) -> Written {
        let before = "<head></head><div data-attach=\"1:0\">";
        let text = format!("{before}{content}</div><script type=\"application/json\" id=\"codebrix-prerender\">{block}</script>");
        Written { text, content: before.len()..before.len() + content.len() }
    }

    fn proved(content: &str, block: &str) -> Result<(), String> {
        let answers = [("/api/a".to_string(), ANSWER.to_string())];
        prove(&document(content, block), 1, &answers).map_err(|(_, problem)| problem)
    }

    const BLOCK: &str = r#"{"format":1,"answers":[{"get":"/api/a","json":{"name":"~3"}}]}"#;

    #[test]
    fn a_document_that_gives_every_answer_back_is_proved() {
        assert_eq!(proved("<!--node-id3-->The old fig tree<!--#-->", BLOCK), Ok(()));
    }

    #[test]
    fn a_document_that_does_not_show_the_words_is_not() {
        for content in ["<!--node-id3-->The old oak tree<!--#-->", "<!--node-id4-->The old fig tree<!--#-->"] {
            let problem = proved(content, BLOCK).unwrap_err();
            assert!(problem.contains("answer to /api/a does not come back from it exactly"), "{problem}");
        }
        for block in ["", "{}", r#"{"format":1,"answers":[]}"#, &BLOCK.replace("api/a", "api/b")] {
            assert!(proved("<!--node-id3-->The old fig tree<!--#-->", block).is_err(), "{block}");
        }
    }

    #[test]
    fn a_mark_too_many_is_noticed() {
        let problem = proved("<!--node-id3-->The old fig tree<!--#--><div><!--placeholder7--></div>", BLOCK).unwrap_err();
        assert!(problem.contains("has 1 nodes to bind, and a browser would find 2"), "{problem}");
    }
}
