//! Writes a page into the application's built `index.html`.
//!
//! The file is the developer's own (or dx's default one), with what dx added to it: the script that
//! starts the application, preloads and stylesheet links. It is read as a browser reads it, the few
//! places the page goes into are found, and everything else stays byte for byte as it was. A file in
//! which a place cannot be found for certain is refused, with what is wrong and what to do.

use std::ops::Range;

use super::html::{self, escaped, Piece, StartTag};
use crate::prerender::document::{HeadElement, PageDocument};
use crate::prerender::{block, page_code};

/// The `id` of the element an application draws its page in: the one Dioxus takes when it is told
/// nothing else, which [`crate::launch`] sees to.
const ROOT: &str = "main";

/// A document: the file with a page in it.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct Written {
    pub text: String,
    /// Where the content of the root element stands in it.
    pub content: Range<usize>,
}

/// The parts of a page that the build machine drew.
pub(super) struct Page<'a> {
    /// What it asked of the document around it.
    pub document: &'a PageDocument,
    /// The mark of the root element (`page_code::PageCode`).
    pub mark: String,
    /// The content of the root element, exactly as Dioxus's renderer wrote it.
    pub content: &'a str,
    /// The block of answers; `None` for a page that asked for nothing.
    pub block: Option<String>,
}

/// A built `index.html` that a page can be written into.
#[derive(Debug)]
pub(super) struct IndexHtml<'a> {
    source: &'a str,
    /// The tags of `<html>` and `<body>`, when the file has them.
    html: Option<StartTag<'a>>,
    body: Option<StartTag<'a>>,
    /// What stands between `<title>` and `</title>`.
    title: Option<Range<usize>>,
    /// Where `</head>` begins.
    head_ends: usize,
    /// The root element's start tag, and its end tag.
    root: StartTag<'a>,
    root_ends: Range<usize>,
}

impl<'a> IndexHtml<'a> {
    /// Finds the places of a page in the file; or says what is wrong with it.
    pub(super) fn read(source: &'a str) -> Result<IndexHtml<'a>, String> {
        let pieces = html::read(source).map_err(|problem| format!("it cannot be read as a browser would read it: {problem}. Correct the frontend's index.html"))?;
        let mut html = None;
        let mut body = None;
        let mut title = None;
        let mut head_ends = None;
        let mut root = None;
        for (at, piece) in pieces.iter().enumerate() {
            match piece {
                Piece::Start(tag) => {
                    if tag.attribute(page_code::ATTRIBUTE).is_some() || tag.attribute("id").is_some_and(|id| id == block::ID) {
                        return Err("a page has been written into it already. Give the renderer the index.html as dx built it".to_string());
                    }
                    match tag.name.as_str() {
                        "html" => _ = html.get_or_insert_with(|| tag.clone()),
                        "body" => _ = body.get_or_insert_with(|| tag.clone()),
                        "title" if head_ends.is_none() && title.is_none() => {
                            // Its content is one text, if there is any; its end tag is next.
                            let ends = pieces[at + 1..].iter().find_map(|piece| match piece {
                                Piece::End { at, .. } => Some(at.start),
                                _ => None,
                            });
                            title = ends.map(|ends| tag.at.end..ends);
                        }
                        _ => {}
                    }
                    if root.is_none() && tag.attribute("id").is_some_and(|id| id == ROOT) {
                        root = Some((tag.clone(), root_ends(tag, &pieces[at + 1..])?));
                    }
                }
                Piece::End { name, at } if name == "head" => _ = head_ends.get_or_insert(at.start),
                _ => {}
            }
        }
        let head_ends = head_ends.ok_or_else(|| {
            "it has no </head>, before which the page's title and stylesheet links would go. Write the frontend's \
             index.html with <head> and </head>"
                .to_string()
        })?;
        let (root, root_ends) = root.ok_or_else(|| {
            format!(
                "it has no element with the id \"{ROOT}\", which is where the application draws its page. Put <div id=\"{ROOT}\"></div> \
                 into the <body> of the frontend's index.html"
            )
        })?;
        if root.at.start < head_ends {
            return Err(format!("its element with the id \"{ROOT}\" stands before </head>. Put it into the <body> of the frontend's index.html"));
        }
        Ok(IndexHtml { source, html, body, title, head_ends, root, root_ends })
    }

    /// The file with the page in it; or why the page cannot be written, as the end of the sentence
    /// "the page ...".
    pub(super) fn with_page(&self, page: &Page) -> Result<Written, String> {
        let mut changes: Vec<(Range<usize>, String)> = Vec::new();
        if let Some(classes) = &page.document.classes {
            for (name, tag, classes) in [("html", &self.html, &classes.html), ("body", &self.body, &classes.body)] {
                changes.extend(set_classes(name, tag.as_ref(), classes)?);
            }
        }
        let mut head = String::new();
        if let Some(title) = &page.document.title {
            match &self.title {
                Some(place) => changes.push((place.clone(), escaped(title))),
                None => head.push_str(&format!("<title>{}</title>", escaped(title))),
            }
        }
        for element in &page.document.head {
            write_head_element(element, &mut head)?;
        }
        changes.push((self.head_ends..self.head_ends, head));
        let end_of_tag = self.root.at.end - 1;
        changes.push((end_of_tag..end_of_tag, format!(" {}=\"{}\"", page_code::ATTRIBUTE, page.mark)));
        changes.push((self.root.at.end..self.root_ends.start, page.content.to_string()));
        if let Some(block) = &page.block {
            let script = format!("<script type=\"application/json\" id=\"{}\">{block}</script>", block::ID);
            changes.push((self.root_ends.end..self.root_ends.end, script));
        }
        changes.sort_by_key(|(place, _)| (place.start, place.end));
        let mut written = String::with_capacity(self.source.len() + page.content.len() * 2);
        let mut done = 0;
        let mut content = 0..0;
        for (place, text) in changes {
            written.push_str(&self.source[done..place.start]);
            if place.start == self.root.at.end {
                content = written.len()..written.len() + text.len();
            }
            written.push_str(&text);
            done = place.end;
        }
        written.push_str(&self.source[done..]);
        Ok(Written { text: written, content })
    }
}

/// The end tag of the root element, which must hold nothing.
fn root_ends(root: &StartTag, after: &[Piece]) -> Result<Range<usize>, String> {
    let inside = after.iter().find(|piece| match piece {
        Piece::Comment { .. } => false,
        Piece::Text { text, .. } => !text.trim().is_empty(),
        _ => true,
    });
    match inside {
        Some(Piece::End { name, at }) if *name == root.name && !root.empty => Ok(at.clone()),
        _ => Err(format!(
            "its element with the id \"{ROOT}\" is not an empty one, such as <div id=\"{ROOT}\"></div>. Take out of it what the \
             frontend's index.html puts there: the page goes in its place"
        )),
    }
}

/// What gives `<html>` or `<body>` these classes, in place of those it has.
fn set_classes(name: &str, tag: Option<&StartTag>, classes: &str) -> Result<Option<(Range<usize>, String)>, String> {
    let Some(tag) = tag else {
        if classes.is_empty() {
            return Ok(None);
        }
        return Err(format!("sets classes on <{name}>, and the frontend's index.html has no <{name}> tag. Write one into it"));
    };
    let attribute = format!("class=\"{}\"", escaped(classes));
    Ok(match tag.attributes.iter().find(|attribute| attribute.name.eq_ignore_ascii_case("class")) {
        Some(old) => Some((old.at.clone(), attribute)),
        None if classes.is_empty() => None,
        None => {
            let after_the_name = tag.at.start + 1 + tag.name.len();
            Some((after_the_name..after_the_name, format!(" {attribute}")))
        }
    })
}

/// Writes an element for the head as the browser's side of Dioxus would make it.
fn write_head_element(element: &HeadElement, into: &mut String) -> Result<(), String> {
    let name = element.name.to_ascii_lowercase();
    into.push_str(&format!("<{name}"));
    for (attribute, value) in &element.attributes {
        into.push_str(&format!(" {attribute}=\"{}\"", escaped(value)));
    }
    into.push('>');
    if html::is_void(&name) {
        return Ok(());
    }
    let contents = element.contents.as_deref().unwrap_or_default();
    if matches!(name.as_str(), "script" | "style") {
        // Written as it is; there is no other way to write it.
        let ends_early = contents.to_ascii_lowercase().contains(&format!("</{name}"));
        if ends_early || contents.contains("<!--") {
            return Err(format!(
                "puts a <{name}> into its head whose text holds \"</{name}\" or \"<!--\", which HTML cannot say. Put it into a \
                 file and name the file instead"
            ));
        }
        into.push_str(contents);
    } else {
        into.push_str(&escaped(contents));
    }
    into.push_str(&format!("</{name}>"));
    Ok(())
}

#[cfg(test)]
pub(super) mod tests {
    use super::*;
    use crate::prerender::document::PageClasses;

    /// What dx makes of a frontend's own index.html in a Release build, for an application served
    /// below a name.
    pub(crate) const AS_BUILT: &str = "<!DOCTYPE html>\n<html lang=\"en-GB\">\n    <head>\n        <title>\u{d8}rnen &amp; Co</title>\n        \
        <meta content=\"text/html;charset=utf-8\" http-equiv=\"Content-Type\">\n        \
        <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n        <meta charset=\"UTF-8\">\n        \
        <!-- The page icon: <div id=\"main\"></div> is not here. -->\n        \
        <link rel=\"icon\" type=\"image/x-icon\" href=\"/assets/favicon.ico\">\n    \
        <link rel=\"preload\" as=\"script\" href=\"/sales/assets/sales-dxhb74fa79aeddfcf67.js\" crossorigin></head>\n    <body>\n        \
        <div id=\"main\"></div>\n    <script type=\"module\" async src=\"/sales/assets/sales-dxhb74fa79aeddfcf67.js\"></script>\n            \
        </body>\n</html>\n";

    fn written(source: &str, page: &Page) -> String {
        let written = IndexHtml::read(source).unwrap().with_page(page).unwrap();
        assert_eq!(&written.text[written.content], page.content);
        written.text
    }

    fn page<'a>(document: &'a PageDocument, content: &'a str, block: Option<&str>) -> Page<'a> {
        Page { document, mark: "2:00ff".to_string(), content, block: block.map(str::to_string) }
    }

    fn head_element(name: &str, attributes: &[(&str, &str)], contents: Option<&str>) -> HeadElement {
        HeadElement {
            name: name.to_string(),
            attributes: attributes.iter().map(|(name, value)| (name.to_string(), value.to_string())).collect(),
            contents: contents.map(str::to_string),
        }
    }

    #[test]
    fn a_page_goes_into_its_places_and_the_rest_stays_as_it_was() {
        let document = PageDocument {
            title: Some("Fig <trees>".to_string()),
            classes: Some(PageClasses { html: "light \"wide\"".to_string(), body: String::new() }),
            head: vec![
                head_element("link", &[("rel", "stylesheet"), ("href", "/a.css?x=1&y=2"), ("crossOrigin", "anonymous")], None),
                head_element("style", &[], Some("p > a { }")),
            ],
        };
        let content = "<h1 data-node-hydration=\"0\">a</h1><!--node-id1-->b<!--#-->";
        let written = written(AS_BUILT, &page(&document, content, Some("{}")));
        let expected = AS_BUILT
            .replace("<html lang", "<html class=\"light &#34;wide&#34;\" lang")
            .replace("\u{d8}rnen &amp; Co", "Fig &#60;trees&#62;")
            .replace("</head>", "<link rel=\"stylesheet\" href=\"/a.css?x=1&#38;y=2\" crossOrigin=\"anonymous\"><style>p > a { }</style></head>")
            .replace(
                "\n        <div id=\"main\"></div>",
                &format!("\n        <div id=\"main\" data-attach=\"2:00ff\">{content}</div><script type=\"application/json\" id=\"codebrix-prerender\">{{}}</script>"),
            );
        assert_eq!(written, expected);
        let again = IndexHtml::read(&written).unwrap_err();
        assert!(again.contains("written into it already"), "{again}");
    }

    #[test]
    fn a_page_that_asks_for_nothing_changes_only_the_root() {
        let written = written(AS_BUILT, &page(&PageDocument::default(), "", None));
        assert_eq!(written, AS_BUILT.replace("\n        <div id=\"main\">", "\n        <div id=\"main\" data-attach=\"2:00ff\">"));
    }

    #[test]
    fn a_file_written_in_another_way_is_read_as_a_browser_reads_it() {
        let source = "\u{feff}<!doctype HTML><HTML CLASS='a b'><HEAD><noscript><div id=main></div></noscript></HEAD><Body\tclass=dark data-x>\
                      <main ID=main data-y = 1 >\n <!-- here --> </main></Body></HTML>";
        let document = PageDocument {
            title: Some("T".to_string()),
            classes: Some(PageClasses { html: String::new(), body: "light".to_string() }),
            head: Vec::new(),
        };
        let written = written(source, &page(&document, "x", None));
        assert_eq!(
            written,
            "\u{feff}<!doctype HTML><HTML class=\"\"><HEAD><noscript><div id=main></div></noscript><title>T</title></HEAD><Body\tclass=\"light\" data-x>\
             <main ID=main data-y = 1  data-attach=\"2:00ff\">x</main></Body></HTML>"
        );
    }

    #[test]
    fn a_file_without_a_place_for_the_page_is_refused_with_what_to_do() {
        let without = |what: &str, with: &str| IndexHtml::read(&AS_BUILT.replace(what, with)).map(|_| ()).expect_err(what);
        for (what, with, said) in [
            ("</head>", "", "it has no </head>"),
            ("\n        <div id=\"main\"></div>", "", "it has no element with the id \"main\""),
            ("\n        <div id=\"main\"></div>", "<div id=\"main\">Loading</div>", "is not an empty one"),
            ("\n        <div id=\"main\"></div>", "<div id=\"main\"><img></div>", "is not an empty one"),
            ("\n        <div id=\"main\"></div>", "<div id=\"main\"/>", "is not an empty one"),
            ("<title>", "<div id=\"main\"></div><title>", "stands before </head>"),
            ("</title>", "", "the element <title> does not end"),
            ("-->", "", "a comment"),
        ] {
            let message = without(what, with);
            assert!(message.contains(said), "{message}");
        }
        assert!(IndexHtml::read("").is_err());
    }

    #[test]
    fn what_html_cannot_say_is_not_written() {
        let index = IndexHtml::read("<head></head><div id=\"main\"></div>").unwrap();
        let with = |document: PageDocument| index.with_page(&page(&document, "", None));
        let classes = |body: &str| Some(PageClasses { html: String::new(), body: body.to_string() });
        assert!(with(PageDocument { classes: classes(""), ..Default::default() }).is_ok());
        let said = with(PageDocument { classes: classes("wide"), ..Default::default() }).unwrap_err();
        assert!(said.contains("no <body> tag"), "{said}");
        let said = with(PageDocument { head: vec![head_element("script", &[], Some("a = '</SCRIPT>'"))], ..Default::default() }).unwrap_err();
        assert!(said.contains("which HTML cannot say"), "{said}");
    }
}
