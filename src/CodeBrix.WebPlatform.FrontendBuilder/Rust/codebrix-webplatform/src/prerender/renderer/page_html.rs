//! The page as a browser will find it: read back from the HTML that Dioxus's renderer wrote.
//!
//! Three things come from here. THE PLACES of the page - its numbered texts, and the attributes of
//! its numbered elements - are what the block of answers points at, so they must be what the
//! browser's bindings give for them. THE NUMBER OF MARKS is what the application in the browser
//! compares with the nodes it wants to bind. And THE TREE: an application makes its page node by
//! node, which allows what HTML cannot say (a `<div>` in a `<p>`); a browser that reads such HTML
//! makes another page of it. The visitor would see one page before the application is attached and
//! another after its next change, so such a page is refused, with the two elements named.

use std::borrow::Cow;

use super::html::{self, Piece, StartTag};

/// The attribute by which Dioxus's renderer numbers an element.
const NUMBER: &str = "data-node-hydration";

/// A place of the page that an answer can point at.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct Place {
    /// The number of the text or of the element.
    pub number: u32,
    /// The attribute of the element; `None` for a text.
    pub attribute: Option<String>,
    /// What a browser gives for it.
    pub text: String,
}

/// What the content of the page's root element holds.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub(super) struct PageHtml {
    /// The texts in their order, then the attributes.
    pub places: Vec<Place>,
    /// How many elements, texts and empty places are marked.
    pub marks: usize,
}

/// Reads the content of the root element. What is wrong with it completes the sentence "the page ...".
pub(super) fn read(content: &str) -> Result<PageHtml, String> {
    let pieces = html::read(content).map_err(|problem| format!("cannot be read as a browser would read it: {problem}"))?;
    let mut page = PageHtml::default();
    let mut attributes = Vec::new();
    let mut tree = Tree::default();
    let mut pieces = pieces.into_iter().peekable();
    while let Some(piece) = pieces.next() {
        match piece {
            Piece::Start(tag) => {
                tree.start(&tag)?;
                if let Some(number) = tag.attribute(NUMBER) {
                    page.marks += 1;
                    let number = number.split(',').next().and_then(|number| number.parse().ok());
                    let number = number.ok_or_else(|| format!("has an element <{}> whose number cannot be read", tag.name))?;
                    attributes.extend(places_of(&tag, number));
                }
            }
            Piece::End { name, .. } => tree.end(&name)?,
            Piece::Comment { text, .. } if text.starts_with("placeholder") => page.marks += 1,
            Piece::Comment { text, .. } => {
                let Some(number) = text.strip_prefix("node-id").and_then(|number| number.parse().ok()) else {
                    continue;
                };
                page.marks += 1;
                let mut words = Cow::Borrowed("");
                if let Some(Piece::Text { text, .. }) = pieces.next_if(|piece| matches!(piece, Piece::Text { .. })) {
                    tree.text(text)?;
                    words = html::as_read(text);
                }
                // The parser of a browser leaves this character out, or puts another in its place.
                if !words.contains('\0') {
                    page.places.push(Place { number, attribute: None, text: words.into_owned() });
                }
            }
            Piece::Text { text, raw: Some(element), .. } if text.contains("<!--node-id") || text.contains("<!--placeholder") => {
                return Err(format!(
                    "has a text that can change in a <{element}> element, where a browser shows the marks around it as text. \
                     Give the element its content another way (an attribute, such as `value` of a textarea, or \
                     `dangerous_inner_html`)"
                ));
            }
            Piece::Text { text, raw, .. } => {
                if raw.is_none() {
                    tree.text(text)?;
                }
            }
            Piece::Doctype { .. } => return Err("holds a document type".to_string()),
        }
    }
    tree.finish()?;
    page.places.append(&mut attributes);
    Ok(page)
}

/// The attributes of an element that an answer can point at. An attribute with a capital letter in
/// its name (`viewBox`) is found under that name in some elements and in small letters in others.
fn places_of(tag: &StartTag, number: u32) -> Vec<Place> {
    let mut places: Vec<Place> = Vec::new();
    for attribute in &tag.attributes {
        let name = attribute.name;
        let plain = name.bytes().all(|byte| byte.is_ascii_lowercase() || byte.is_ascii_digit() || byte == b'-');
        let seen = places.iter().any(|place| place.attribute.as_deref() == Some(name));
        let text = html::as_read(attribute.written);
        if plain && name != NUMBER && !seen && !text.contains('\0') {
            places.push(Place { number, attribute: Some(name.to_string()), text: text.into_owned() });
        }
    }
    places
}

/// The elements a browser ends a paragraph for.
const END_A_PARAGRAPH: &[&str] = &[
    "address", "article", "aside", "blockquote", "center", "dd", "details", "dialog", "dir", "div", "dl", "dt", "fieldset",
    "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup", "hr", "li", "main", "menu",
    "nav", "ol", "p", "plaintext", "pre", "search", "section", "summary", "table", "ul", "xmp",
];

/// Where the search for an open paragraph (or button) ends.
const A_WORLD_OF_ITS_OWN: &[&str] = &["button", "caption", "foreignobject", "object", "table", "td", "template", "th"];

/// The parts of a table that hold other parts and nothing else, and what may stand in them.
const TABLE_PARTS: &[&str] = &["table", "tbody", "tfoot", "thead", "tr"];
const IN_TABLE_PARTS: &[&str] =
    &["caption", "col", "colgroup", "script", "style", "tbody", "td", "template", "tfoot", "th", "thead", "tr"];

/// The elements HTML may leave open.
const MAY_STAY_OPEN: &[&str] = &[
    "colgroup", "dd", "dt", "li", "optgroup", "option", "p", "rp", "rt", "tbody", "td", "tfoot", "th", "thead", "tr",
];

/// The elements open at a point of the page, as a browser keeps them.
#[derive(Default)]
struct Tree {
    open: Vec<String>,
    /// The element for which a browser has ended a paragraph.
    ended_a_paragraph: Option<String>,
}

impl Tree {
    /// Where `name` is open, looking no further out than an element that is a world of its own.
    fn nearest(&self, name: &str) -> Option<usize> {
        for (at, open) in self.open.iter().enumerate().rev() {
            if open == name {
                return Some(at);
            }
            if A_WORLD_OF_ITS_OWN.contains(&open.as_str()) {
                return None;
            }
        }
        None
    }

    fn in_drawing(&self) -> bool {
        let decides = self.open.iter().rev().find(|name| matches!(name.as_str(), "svg" | "math" | "foreignobject"));
        decides.is_some_and(|name| name != "foreignobject")
    }

    fn start(&mut self, tag: &StartTag) -> Result<(), String> {
        let name = tag.name.as_str();
        if !self.in_drawing() {
            if END_A_PARAGRAPH.contains(&name) {
                if let Some(paragraph) = self.nearest("p") {
                    self.open.truncate(paragraph);
                    self.ended_a_paragraph = Some(name.to_string());
                }
            }
            let in_itself = match name {
                "a" | "form" => self.open.iter().any(|open| open == name),
                "button" => self.nearest(name).is_some(),
                _ => false,
            };
            if in_itself {
                return Err(format!("has a <{name}> inside a <{name}>, which HTML cannot say: {ANOTHER_PAGE}"));
            }
            self.only_parts_of_a_table(IN_TABLE_PARTS.contains(&name), &format!("a <{name}>"))?;
        }
        if !tag.empty {
            self.open.push(tag.name.clone());
        }
        Ok(())
    }

    fn text(&self, text: &str) -> Result<(), String> {
        let blank = text.trim_matches(|character: char| character.is_ascii_whitespace()).is_empty();
        self.only_parts_of_a_table(blank, "text")
    }

    fn only_parts_of_a_table(&self, is_one: bool, what: &str) -> Result<(), String> {
        match self.open.last() {
            Some(part) if !is_one && TABLE_PARTS.contains(&part.as_str()) => {
                Err(format!("has {what} directly inside a <{part}>, which HTML cannot say: {ANOTHER_PAGE}"))
            }
            _ => Ok(()),
        }
    }

    fn end(&mut self, name: &str) -> Result<(), String> {
        if let Some(at) = self.open.iter().rposition(|open| open == name) {
            self.open.truncate(at);
            return Ok(());
        }
        match &self.ended_a_paragraph {
            Some(inner) => {
                Err(format!("has a <{inner}> inside a <p>, which HTML cannot say: {ANOTHER_PAGE}"))
            }
            _ => Err(format!("has an end tag </{name}> without its start tag: {ANOTHER_PAGE}")),
        }
    }

    fn finish(&self) -> Result<(), String> {
        match self.open.iter().find(|name| !MAY_STAY_OPEN.contains(&name.as_str())) {
            Some(name) => Err(format!("has a <{name}> that is not ended: {ANOTHER_PAGE}")),
            None => Ok(()),
        }
    }
}

const ANOTHER_PAGE: &str = "a browser makes another page of it than the application draws. Correct the elements";

#[cfg(test)]
mod tests {
    use super::*;

    fn place(number: u32, attribute: Option<&str>, text: &str) -> Place {
        Place { number, attribute: attribute.map(str::to_string), text: text.to_string() }
    }

    #[test]
    fn the_places_are_the_numbered_texts_and_the_attributes_of_numbered_elements() {
        let page = read(
            "<p title=\"not numbered\">a</p><img alt=\"A &#38; B\" viewBox=\"0 0\" alt=\"b\" data-node-hydration=\"3,click:1\">\
             <!--node-id4-->x &#60; y<!--#--><!--node-id5--><!--#--><!--placeholder6--><!--node-id7-->\0<!--#--><!--else-->",
        )
        .unwrap();
        assert_eq!(page.marks, 5);
        assert_eq!(page.places, vec![place(4, None, "x < y"), place(5, None, ""), place(3, Some("alt"), "A & B")]);
    }

    #[test]
    fn marks_a_browser_would_show_are_noticed() {
        let said = read("<textarea><!--node-id1-->x<!--#--></textarea>").unwrap_err();
        assert!(said.contains("in a <textarea> element"), "{said}");
        assert!(read("<svg><title><!--node-id1-->x<!--#--></title></svg><style>p{}</style>").is_ok());
    }

    #[test]
    fn a_page_html_can_say_is_taken() {
        for page in [
            "<table><tr><td><div>a</div><p>b</p></td></tr> <tbody><!--node-id1--> <!--#--></tbody></table>",
            "<ul><li>a<li>b</ul><p>a<p>b",
            "<p><button><div>a</div></button></p><p><svg><a><p></p></a></svg></p>",
            "<a>a</a><a>b</a><div><p>a</p><ul><li><p>b</p></li></ul></div>",
        ] {
            assert_eq!(read(page).err(), None, "{page}");
        }
    }

    #[test]
    fn a_page_html_cannot_say_is_refused_with_its_elements() {
        for (page, said) in [
            ("<p>a<span><div>b</div></span></p>", "a <div> inside a <p>"),
            ("<a><b><a>b</a></b></a>", "a <a> inside a <a>"),
            ("<button><button></button></button>", "a <button> inside a <button>"),
            ("<table><div></div></table>", "a <div> directly inside a <table>"),
            ("<table><tr><!--node-id1-->x<!--#--></tr></table>", "text directly inside a <tr>"),
            ("<div></div></div>", "an end tag </div> without its start tag"),
            ("<div><b>", "a <div> that is not ended"),
            ("<p", "cannot be read as a browser would read it: the tag <p> does not end"),
        ] {
            let message = read(page).expect_err(page);
            assert!(message.contains(said), "{message}");
        }
    }
}
