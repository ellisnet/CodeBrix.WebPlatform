//! Reads HTML as it is written: its tags, comments and texts in their order, each with the place it
//! has in the source. It is for the two kinds of HTML the renderer has to understand - the
//! application's built `index.html`, and the page Dioxus's HTML renderer has written - and it goes by
//! the rules a browser's parser goes by for them. What it cannot be sure to read as a browser would
//! is an error in words, never a guess.
//!
//! It does not build a tree. Where a browser would make another tree than the tags say, that is for
//! `page_html` to notice.

use std::borrow::Cow;
use std::ops::Range;

/// A piece of HTML.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) enum Piece<'a> {
    Start(StartTag<'a>),
    /// An end tag, by its name in small letters.
    End { name: String, at: Range<usize> },
    /// A comment: what stands between `<!--` and `-->`.
    Comment { text: &'a str, at: Range<usize> },
    /// Text, as it is written. `raw` when it is the content of an element in which a browser reads
    /// neither tags nor comments, given by that element's name.
    Text { text: &'a str, raw: Option<String>, at: Range<usize> },
    /// The document type.
    Doctype { at: Range<usize> },
}

/// A start tag.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct StartTag<'a> {
    /// Its name in small letters.
    pub name: String,
    pub attributes: Vec<Attribute<'a>>,
    /// Whether nothing can stand in the element: `<br>`, or `<path/>` in a drawing.
    pub empty: bool,
    pub at: Range<usize>,
}

/// An attribute of a start tag.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct Attribute<'a> {
    /// Its name as it is written.
    pub name: &'a str,
    /// Its value as it is written, without its quotes.
    pub written: &'a str,
    /// The place of all of it.
    pub at: Range<usize>,
}

impl StartTag<'_> {
    /// The value of an attribute as a browser reads it. When a tag names one twice, the first counts.
    pub(super) fn attribute(&self, name: &str) -> Option<Cow<'_, str>> {
        self.attributes.iter().find(|attribute| attribute.name.eq_ignore_ascii_case(name)).map(|attribute| as_read(attribute.written))
    }
}

/// The elements that never have content.
const VOID: &[&str] =
    &["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"];

/// The elements whose content a browser that runs scripts reads as text to their end tag.
const RAW: &[&str] = &["iframe", "noembed", "noframes", "noscript", "script", "style", "textarea", "title", "xmp"];

pub(super) fn is_void(name: &str) -> bool {
    VOID.contains(&name)
}

/// Reads `source` whole.
pub(super) fn read(source: &str) -> Result<Vec<Piece<'_>>, String> {
    let mut reader = Reader { source, at: 0, foreign: Vec::new() };
    let mut pieces = Vec::new();
    while reader.at < source.len() {
        let piece = reader.piece()?;
        let raw = match &piece {
            Piece::Start(tag) if !tag.empty => reader.raw_content(&tag.name),
            _ => None,
        };
        pieces.push(piece);
        if let Some(name) = raw {
            pieces.extend(reader.raw_text(name)?);
        }
    }
    Ok(pieces)
}

struct Reader<'a> {
    source: &'a str,
    at: usize,
    /// The elements open here that say whether the rules of HTML hold in them: a drawing (`svg`,
    /// `math`) switches them off, what a drawing holds in HTML (`foreignobject`) on again.
    foreign: Vec<String>,
}

impl<'a> Reader<'a> {
    fn rest(&self) -> &'a str {
        &self.source[self.at..]
    }

    fn in_drawing(&self) -> bool {
        self.foreign.last().is_some_and(|name| matches!(name.as_str(), "svg" | "math"))
    }

    /// The text up to `end`, which is passed over too; or what is wrong.
    fn up_to(&mut self, end: &str, what: &str) -> Result<&'a str, String> {
        let rest = self.rest();
        let Some(length) = rest.find(end) else {
            return Err(format!("{what} that begins with {:?} does not end", beginning_of(rest)));
        };
        self.at += length + end.len();
        Ok(&rest[..length])
    }

    fn piece(&mut self) -> Result<Piece<'a>, String> {
        let begins = self.at;
        let rest = self.rest();
        if !rest.starts_with('<') || !begins_markup(rest) {
            // A "<" that begins nothing is text.
            let mut end = rest.len();
            let mut from = usize::from(rest.starts_with('<'));
            while let Some(found) = rest[from..].find('<') {
                if begins_markup(&rest[from + found..]) {
                    end = from + found;
                    break;
                }
                from += found + 1;
            }
            self.at += end;
            return Ok(Piece::Text { text: &rest[..end], raw: None, at: begins..self.at });
        }
        if rest.starts_with("<!--") {
            self.at += 4;
            if self.rest().starts_with('>') || self.rest().starts_with("->") {
                return Err("a comment is written \"<!-->\", which ends at once".to_string());
            }
            let text = self.up_to("-->", "a comment")?;
            return Ok(Piece::Comment { text, at: begins..self.at });
        }
        if rest.len() >= 9 && rest.is_char_boundary(9) && rest[..9].eq_ignore_ascii_case("<!doctype") {
            self.up_to(">", "a document type")?;
            return Ok(Piece::Doctype { at: begins..self.at });
        }
        if rest.starts_with("<!") || rest.starts_with("<?") {
            return Err(format!("{:?} is neither a tag nor a comment", beginning_of(rest)));
        }
        if rest.starts_with("</") {
            self.at += 2;
            let name = self.name();
            self.up_to(">", "an end tag")?;
            if self.foreign.last() == Some(&name) {
                self.foreign.pop();
            }
            return Ok(Piece::End { name, at: begins..self.at });
        }
        self.start_tag(begins).map(Piece::Start)
    }

    /// The name of a tag, in small letters.
    fn name(&mut self) -> String {
        let rest = self.rest();
        let end = rest.find(|character: char| character.is_ascii_whitespace() || matches!(character, '/' | '>')).unwrap_or(rest.len());
        self.at += end;
        rest[..end].to_ascii_lowercase()
    }

    fn start_tag(&mut self, begins: usize) -> Result<StartTag<'a>, String> {
        self.at += 1;
        let name = self.name();
        let mut attributes = Vec::new();
        let closed = loop {
            let rest = self.rest();
            let spaces = rest.len() - rest.trim_start_matches(|character: char| character.is_ascii_whitespace()).len();
            self.at += spaces;
            let rest = &rest[spaces..];
            if rest.starts_with('>') {
                self.at += 1;
                break false;
            }
            if rest.starts_with("/>") {
                self.at += 2;
                break true;
            }
            if rest.starts_with('/') {
                self.at += 1;
                continue;
            }
            if rest.is_empty() {
                return Err(format!("the tag <{name}> does not end"));
            }
            attributes.push(self.attribute(&name)?);
        };
        let drawing = self.in_drawing() || matches!(name.as_str(), "svg" | "math");
        let empty = if drawing { closed } else { is_void(&name) };
        if !empty && (matches!(name.as_str(), "svg" | "math") || (drawing && name == "foreignobject")) {
            self.foreign.push(name.clone());
        }
        Ok(StartTag { name, attributes, empty, at: begins..self.at })
    }

    fn attribute(&mut self, tag: &str) -> Result<Attribute<'a>, String> {
        let begins = self.at;
        let rest = self.rest();
        let end = rest
            .char_indices()
            .find(|(at, character)| character.is_ascii_whitespace() || matches!(character, '/' | '>') || (*character == '=' && *at > 0))
            .map_or(rest.len(), |(at, _)| at);
        let name = &rest[..end];
        self.at += end;
        let after = rest[end..].trim_start_matches(|character: char| character.is_ascii_whitespace());
        let Some(value) = after.strip_prefix('=') else {
            return Ok(Attribute { name, written: "", at: begins..self.at });
        };
        let value = value.trim_start_matches(|character: char| character.is_ascii_whitespace());
        self.at = self.source.len() - value.len();
        let written = match value.chars().next() {
            Some(quote @ ('"' | '\'')) => {
                self.at += 1;
                self.up_to(if quote == '"' { "\"" } else { "'" }, &format!("in the tag <{tag}>, a value"))?
            }
            _ => {
                let end = value.find(|character: char| character.is_ascii_whitespace() || character == '>').unwrap_or(value.len());
                self.at += end;
                &value[..end]
            }
        };
        Ok(Attribute { name, written, at: begins..self.at })
    }

    /// The name of an element whose content is to be read as text, when `name` is one here.
    fn raw_content(&self, name: &str) -> Option<String> {
        (!self.in_drawing() && RAW.contains(&name)).then(|| name.to_string())
    }

    /// The content of an element without tags. Its end tag is the next piece.
    fn raw_text(&mut self, name: String) -> Result<Option<Piece<'a>>, String> {
        let begins = self.at;
        let rest = self.rest();
        let end = rest.match_indices("</").map(|(at, _)| at).find(|at| {
            let after = &rest.as_bytes()[at + 2..];
            after.len() > name.len()
                && after[..name.len()].eq_ignore_ascii_case(name.as_bytes())
                && matches!(after[name.len()], b'>' | b'/' | b' ' | b'\t' | b'\n' | b'\r' | b'\x0c')
        });
        let Some(end) = end else {
            return Err(format!("the element <{name}> does not end"));
        };
        let text = &rest[..end];
        if name == "script" && text.contains("<!--") {
            return Err("a script holds \"<!--\", after which a browser looks for its end in another way".to_string());
        }
        self.at += end;
        Ok((!text.is_empty()).then(|| Piece::Text { text, raw: Some(name), at: begins..self.at }))
    }
}

/// Whether a text that begins with "<" begins a tag, a comment or the like.
fn begins_markup(text: &str) -> bool {
    let mut characters = text.chars().skip(1);
    match characters.next() {
        Some('/') => characters.next().is_some_and(|character| character.is_ascii_alphabetic()),
        Some('!' | '?') => true,
        Some(character) => character.is_ascii_alphabetic(),
        None => false,
    }
}

/// The first few characters of a text, for a message.
pub(super) fn beginning_of(text: &str) -> String {
    let mut beginning: String = text.chars().take(40).collect();
    if beginning.len() < text.len() {
        beginning.push_str("...");
    }
    beginning
}

/// What a browser makes of a text or an attribute's value: the character references resolved - those
/// Dioxus's renderer and careful authors write, by number or by the names that every HTML has - and
/// each end of a line one line feed.
pub(super) fn as_read(written: &str) -> Cow<'_, str> {
    if !written.contains(['&', '\r']) {
        return Cow::Borrowed(written);
    }
    // The ends of lines first: a browser puts them right before it reads anything, so a carriage
    // return written as a reference stays one.
    let written = written.replace("\r\n", "\n").replace('\r', "\n");
    let mut text = String::with_capacity(written.len());
    let mut rest = written.as_str();
    while let Some(at) = rest.find('&') {
        text.push_str(&rest[..at]);
        rest = &rest[at..];
        match reference(rest) {
            Some((character, length)) => {
                text.push(character);
                rest = &rest[length..];
            }
            None => {
                text.push('&');
                rest = &rest[1..];
            }
        }
    }
    text.push_str(rest);
    Cow::Owned(text)
}

/// The character a text that begins with a reference stands for, and the length of the reference.
fn reference(text: &str) -> Option<(char, usize)> {
    let end = text.bytes().take(12).position(|byte| byte == b';')?;
    let name = &text[1..end];
    let character = match name {
        "amp" => '&',
        "lt" => '<',
        "gt" => '>',
        "quot" => '"',
        "apos" => '\'',
        "nbsp" => '\u{a0}',
        _ => {
            let number = name.strip_prefix('#')?;
            let code = match number.strip_prefix(['x', 'X']) {
                Some(hexadecimal) => u32::from_str_radix(hexadecimal, 16).ok()?,
                None => number.parse().ok()?,
            };
            // The numbers 80 to 9F mean other characters in HTML, and nobody has to write them.
            char::from_u32(code).filter(|_| code != 0 && !(0x80..0xa0).contains(&code))?
        }
    };
    Some((character, end + 1))
}

/// A text written so that a browser reads it back, in an element or as an attribute's value between
/// double quotes.
pub(super) fn escaped(text: &str) -> String {
    let mut written = String::with_capacity(text.len());
    for character in text.chars() {
        match character {
            '&' => written.push_str("&#38;"),
            '<' => written.push_str("&#60;"),
            '>' => written.push_str("&#62;"),
            '"' => written.push_str("&#34;"),
            '\'' => written.push_str("&#39;"),
            '\r' => written.push_str("&#13;"),
            _ => written.push(character),
        }
    }
    written
}

#[cfg(test)]
mod tests {
    use super::*;

    /// The pieces in a short form, one a line.
    fn shape(source: &str) -> String {
        let pieces = read(source).expect("HTML that can be read");
        let mut at = 0;
        let mut lines = Vec::new();
        for piece in &pieces {
            let (line, place) = match piece {
                Piece::Start(tag) => {
                    let attributes: String = tag.attributes.iter().map(|one| format!(" {}={}", one.name, as_read(one.written))).collect();
                    (format!("<{}{attributes}{}", tag.name, if tag.empty { " empty" } else { "" }), &tag.at)
                }
                Piece::End { name, at } => (format!("</{name}"), at),
                Piece::Comment { text, at } => (format!("comment {text}"), at),
                Piece::Text { text, raw, at } => (format!("{} {text}", raw.as_deref().unwrap_or("text")), at),
                Piece::Doctype { at } => ("doctype".to_string(), at),
            };
            assert_eq!(place.start, at, "nothing is left out");
            at = place.end;
            lines.push(line);
        }
        assert_eq!(at, source.len());
        lines.join("\n")
    }

    #[test]
    fn tags_comments_and_texts_come_in_their_order() {
        assert_eq!(
            shape("<!DOCTYPE html><P Class=a id='b' hidden data-x = \"1 > 0\">1 < 2 <br/><!--node-id3-->x<!--#--></p >"),
            "doctype\n<p Class=a id=b hidden= data-x=1 > 0\ntext 1 < 2 \n<br empty\ncomment node-id3\ntext x\ncomment #\n</p"
        );
        assert_eq!(shape("<div/>a"), "<div\ntext a", "a browser does not take the slash for an end");
    }

    #[test]
    fn what_a_browser_reads_as_text_is_text() {
        assert_eq!(
            shape("<title>a <b></title><noscript><div id=\"main\"></noscript><script>if (a</b) \"</scripts\"</script>"),
            "<title\ntitle a <b>\n</title\n<noscript\nnoscript <div id=\"main\">\n</noscript\n<script\nscript if (a</b) \"</scripts\"\n</script"
        );
        assert_eq!(shape("<textarea><!--x--></textarea>"), "<textarea\ntextarea <!--x-->\n</textarea");
    }

    #[test]
    fn in_a_drawing_other_rules_hold() {
        assert_eq!(
            shape("<svg><title><!--x-->a</title><path d=\"\"/><foreignObject><style>b</style></foreignObject><style><g/></style></svg><style>a</style>"),
            "<svg\n<title\ncomment x\ntext a\n</title\n<path d= empty\n<foreignobject\n<style\nstyle b\n</style\n</foreignobject\n<style\n<g empty\n</style\n</svg\n<style\nstyle a\n</style"
        );
    }

    #[test]
    fn what_is_not_finished_is_said_in_words() {
        for (source, said) in [
            ("<p>a<!-- b", "a comment that begins with"),
            ("<p", "the tag <p> does not end"),
            ("<p class=\"a>", "in the tag <p>, a value"),
            ("<style>a", "the element <style> does not end"),
            ("<script>a<!--b</script>", "looks for its end in another way"),
            ("</p", "an end tag"),
            ("<!-->", "ends at once"),
            ("<![CDATA[a]]>", "neither a tag nor a comment"),
        ] {
            let message = read(source).expect_err(source);
            assert!(message.contains(said), "{message}");
        }
    }

    #[test]
    fn text_is_read_as_a_browser_reads_it() {
        assert_eq!(as_read("a &#38;&#60;&#x3E; &quot;&apos;&nbsp;&amp;lt; &unknown; & &#0; &#x1F600;"), "a &<> \"'\u{a0}&lt; &unknown; & &#0; \u{1f600}");
        assert_eq!(as_read("one\r\ntwo\rthree&#13;"), "one\ntwo\nthree\r");
        let awkward = "<a href=\"x\">'&amp;'</a>\r\n\u{12000}";
        assert_eq!(as_read(&escaped(awkward)), awkward);
        assert!(matches!(as_read("plain"), Cow::Borrowed("plain")));
    }
}
