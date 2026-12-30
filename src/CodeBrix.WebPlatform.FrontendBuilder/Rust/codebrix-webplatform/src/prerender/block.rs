//! THE BLOCK OF ANSWERS: how a prerendered page carries what the application asked the backend for
//! while the page was drawn, without carrying its text a second time.
//!
//! The block is data, in an element behind the page's root:
//! `<script type="application/json" id="codebrix-prerender">`. Each answer is in it as a SKELETON:
//! the JSON as the backend sent it, with a pointer in place of every longer string that the page
//! shows anyway, in one of its texts or attributes. Skeleton and page together give the answer back,
//! byte for byte.
//!
//! This module holds the format and THE ONE READER of it ([`answers`]). The browser reads the page it
//! finds with it, and the build machine's renderer proves with it, before a page is written, that
//! every answer comes back (`renderer`, which also holds the writer).
//!
//! # Format 1
//!
//! ```json
//! {"format":1,"answers":[{"get":"/api/trees?tall=true","escapes":"X 22 a0","json":["~14~= and ~1", "oak"]},
//!                        {"get":"/api/motto","text":"not JSON"}]}
//! ```
//!
//! The block is JSON, written without a space between its parts and with these names in this order,
//! so that it can be read in one pass. A `<` or `>` in it is always `\u003c` or `\u003e`: nothing in
//! it can end the element or be read as markup.
//!
//! - `get`: the address of the GET request, with its query, as the application gave it.
//! - `json`: the skeleton of an answer that is JSON. What stands between its strings is as it was.
//! - `text`: an answer that is anything else (nothing at all, too), as one string.
//! - `escapes`, only when it is needed: which characters the backend wrote as `\uXXXX` though JSON
//!   does not ask for it. `X` when it writes those numbers with capital letters, `x` when not, then
//!   the characters, as ranges of code points in hexadecimal (`a0`, `10000-10ffff`).
//!
//! A string, name or value, stands for itself unless it begins with `~`:
//!
//! | In the skeleton | Stands for |
//! |---|---|
//! | `~~rest` | the string `~rest` |
//! | `~!raw` | a string as the backend wrote it between its quotes (`raw`), escapes and all |
//! | `~` and pieces, with `~` between them | the pieces, one after the other |
//!
//! | A piece | Stands for |
//! |---|---|
//! | `5` | the whole text of a place |
//! | `5.10.20` | 20 bytes of it, from byte 10 |
//! | `alt@5`, `alt@5.10.20` | the same of the attribute `alt` of an element |
//! | `=words` | these words (a `~` in them is written `~~`) |
//!
//! A place is named by the number Dioxus's HTML renderer gave the text or the element, written as
//! the difference from the place named before it in the same answer (the first: from 0): neighbours
//! in an answer are neighbours in the page, so the same few small numbers come again and again, which
//! compresses well.
//!
//! A CHANGE TO ANY OF THIS IS ANOTHER FORMAT: raise [`FORMAT`]. An application that finds a format it
//! does not know asks the backend, as it does on any other page.

use std::borrow::Cow;

/// The `id` of the element that holds the block.
pub const ID: &str = "codebrix-prerender";

/// The number of the format this module reads.
pub const FORMAT: u32 = 1;

/// Begins a string of a skeleton that does not stand for itself, and parts its pieces.
pub(super) const MARK: char = '~';

/// How a block begins, up to its first answer.
pub(super) fn beginning() -> String {
    format!("{{\"format\":{FORMAT},\"answers\":[")
}

/// How a block ends.
pub(super) const END: &str = "]}";

/// What the page has at a place: the text with this number, or the attribute with this name of the
/// element with this number. `None` for a place that is not there.
pub(super) type Places<'a> = dyn Fn(u32, Option<&str>) -> Option<Cow<'a, str>> + 'a;

/// An answer the page carries.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct Answer {
    /// The address of the GET request.
    pub address: String,
    /// Its answer, or `None` when the page does not have what the skeleton points to.
    pub body: Option<String>,
}

/// Every answer of a block, put together from the page's own texts. `None` when it is not a block
/// of [`FORMAT`].
pub(super) fn answers(block: &str, places: &Places) -> Option<Vec<Answer>> {
    let mut rest = block.trim().strip_prefix(beginning().as_str())?.strip_suffix(END)?;
    let mut answers = Vec::new();
    while !rest.is_empty() {
        if !answers.is_empty() {
            rest = rest.strip_prefix(',')?;
        }
        let (address, after) = literal(rest.strip_prefix("{\"get\":")?)?;
        rest = after;
        let mut escapes = Escapes::default();
        if let Some(after) = rest.strip_prefix(",\"escapes\":") {
            let (written, after) = literal(after)?;
            escapes = Escapes::parse(&decode(written)?)?;
            rest = after;
        }
        let body = if let Some(after) = rest.strip_prefix(",\"json\":") {
            let (skeleton, after) = value(after)?;
            rest = after;
            fill(skeleton, &escapes, places)
        } else {
            let (text, after) = literal(rest.strip_prefix(",\"text\":")?)?;
            rest = after;
            decode(text).and_then(|text| string(text, &mut 0, places)).and_then(|text| match text {
                Filled::Words(words) => Some(words),
                Filled::AsWritten(_) => None,
            })
        };
        rest = rest.strip_prefix('}')?;
        answers.push(Answer { address: decode(address)?, body });
    }
    Some(answers)
}

/// A skeleton with every string put back.
fn fill(skeleton: &str, escapes: &Escapes, places: &Places) -> Option<String> {
    let mut body = String::with_capacity(skeleton.len() * 2);
    let mut last_place = 0;
    for part in Parts(skeleton) {
        match part? {
            Part::Between(text) => body.push_str(text),
            Part::String(written) => {
                body.push('"');
                match string(decode(written)?, &mut last_place, places)? {
                    Filled::Words(words) => escapes.write(&words, &mut body),
                    Filled::AsWritten(raw) => body.push_str(&raw),
                }
                body.push('"');
            }
        }
    }
    Some(body)
}

/// What a string of a skeleton stands for.
enum Filled {
    Words(String),
    /// What stood between the quotes, escapes and all.
    AsWritten(String),
}

fn string(written: String, last_place: &mut u32, places: &Places) -> Option<Filled> {
    let Some(marked) = written.strip_prefix(MARK) else {
        return Some(Filled::Words(written));
    };
    if marked.starts_with(MARK) {
        return Some(Filled::Words(marked.to_string()));
    }
    if let Some(raw) = marked.strip_prefix('!') {
        return Some(Filled::AsWritten(raw.to_string()));
    }
    let mut words = String::new();
    let mut rest = marked;
    loop {
        if let Some(literal) = rest.strip_prefix('=') {
            rest = own_words(literal, &mut words);
        } else {
            let end = rest.find(MARK).unwrap_or(rest.len());
            words.push_str(&pointed(&rest[..end], last_place, places)?);
            rest = &rest[end..];
        }
        if rest.is_empty() {
            return Some(Filled::Words(words));
        }
        rest = rest.strip_prefix(MARK)?;
    }
}

/// Takes the words of a piece `=words` up to the mark that ends it; returns the rest from there on.
fn own_words<'a>(mut rest: &'a str, words: &mut String) -> &'a str {
    while let Some(at) = rest.find(MARK) {
        words.push_str(&rest[..at]);
        rest = &rest[at..];
        let Some(after) = rest[1..].strip_prefix(MARK) else {
            return rest;
        };
        words.push(MARK);
        rest = after;
    }
    words.push_str(rest);
    ""
}

/// The words of a piece `5`, `5.10.20`, `alt@5` or `alt@5.10.20`.
fn pointed<'a>(piece: &str, last_place: &mut u32, places: &Places<'a>) -> Option<Cow<'a, str>> {
    let (attribute, numbers) = match piece.split_once('@') {
        Some((attribute, numbers)) => (Some(attribute), numbers),
        None => (None, piece),
    };
    let mut numbers = numbers.split('.');
    let place = last_place.checked_add_signed(numbers.next()?.parse().ok()?)?;
    *last_place = place;
    let text = places(place, attribute)?;
    let Some(start) = numbers.next() else {
        return Some(text);
    };
    let start: usize = start.parse().ok()?;
    let end = start.checked_add(numbers.next()?.parse().ok()?)?;
    if numbers.next().is_some() {
        return None;
    }
    Some(match text {
        Cow::Borrowed(text) => Cow::Borrowed(text.get(start..end)?),
        Cow::Owned(text) => Cow::Owned(text.get(start..end)?.to_string()),
    })
}

// ---- JSON as it is written ---------------------------------------------------------------------

/// A part of a JSON text.
pub(super) enum Part<'a> {
    /// What stands between two strings: numbers, brackets, spaces.
    Between(&'a str),
    /// What stands between the quotes of a string, as it is written.
    String(&'a str),
}

/// The parts of a JSON text in their order; `None` in place of a string that does not end.
pub(super) struct Parts<'a>(pub &'a str);

impl<'a> Iterator for Parts<'a> {
    type Item = Option<Part<'a>>;

    fn next(&mut self) -> Option<Self::Item> {
        match self.0.find('"') {
            None if self.0.is_empty() => None,
            Some(0) => {
                let string = literal(self.0);
                self.0 = string.map(|(_, rest)| rest).unwrap_or_default();
                Some(string.map(|(written, _)| Part::String(written)))
            }
            quote => {
                let (between, rest) = self.0.split_at(quote.unwrap_or(self.0.len()));
                self.0 = rest;
                Some(Some(Part::Between(between)))
            }
        }
    }
}

/// The string `text` begins with: what stands between its quotes, and what follows it.
fn literal(text: &str) -> Option<(&str, &str)> {
    let inner = text.strip_prefix('"')?;
    let mut escaped = false;
    for (at, byte) in inner.bytes().enumerate() {
        match byte {
            _ if escaped => escaped = false,
            b'\\' => escaped = true,
            b'"' => return Some((&inner[..at], &inner[at + 1..])),
            _ => {}
        }
    }
    None
}

/// The JSON value `text` begins with, and what follows it: up to the bracket that belongs to what
/// the value is in.
fn value(text: &str) -> Option<(&str, &str)> {
    let mut depth = 0usize;
    let mut at = 0;
    while at < text.len() {
        match text.as_bytes()[at] {
            b'"' => {
                let (written, _) = literal(&text[at..])?;
                at += written.len() + 1;
            }
            b'{' | b'[' => depth += 1,
            b'}' | b']' if depth == 0 => return Some(text.split_at(at)),
            b'}' | b']' => depth -= 1,
            _ => {}
        }
        at += 1;
    }
    None
}

/// What a string's text means, `None` when it is not one that Rust can hold (half of a surrogate
/// pair).
pub(super) fn decode(written: &str) -> Option<String> {
    if !written.contains('\\') {
        return Some(written.to_string());
    }
    serde_json::from_str(&format!("\"{written}\"")).ok()
}

/// Which characters a backend writes as `\uXXXX` though JSON does not ask for it, and how.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub(super) struct Escapes {
    /// Whether the numbers have capital letters.
    pub capitals: bool,
    /// The characters, as ranges of code points, both ends included.
    pub ranges: Vec<(u32, u32)>,
}

impl Escapes {
    fn parse(text: &str) -> Option<Escapes> {
        let mut parts = text.split(' ');
        let capitals = match parts.next()? {
            "X" => true,
            "x" => false,
            _ => return None,
        };
        let number = |text: &str| u32::from_str_radix(text, 16).ok();
        let ranges = parts.map(|range| match range.split_once('-') {
            Some((first, last)) => Some((number(first)?, number(last)?)),
            None => number(range).map(|only| (only, only)),
        });
        Some(Escapes { capitals, ranges: ranges.collect::<Option<_>>()? })
    }

    /// Writes `words` as they stand between the quotes of a JSON string of this backend.
    pub(super) fn write(&self, words: &str, into: &mut String) {
        for character in words.chars() {
            let code = u32::from(character);
            if self.ranges.iter().any(|(first, last)| (*first..=*last).contains(&code)) {
                self.write_number(character, into);
                continue;
            }
            match character {
                '"' => into.push_str("\\\""),
                '\\' => into.push_str("\\\\"),
                '\u{8}' => into.push_str("\\b"),
                '\t' => into.push_str("\\t"),
                '\n' => into.push_str("\\n"),
                '\u{c}' => into.push_str("\\f"),
                '\r' => into.push_str("\\r"),
                '\0'..='\u{1f}' => self.write_number(character, into),
                _ => into.push(character),
            }
        }
    }

    fn write_number(&self, character: char, into: &mut String) {
        const SMALL: &[u8; 16] = b"0123456789abcdef";
        const CAPITAL: &[u8; 16] = b"0123456789ABCDEF";
        let digits = if self.capitals { CAPITAL } else { SMALL };
        for unit in character.encode_utf16(&mut [0; 2]) {
            into.push_str("\\u");
            for shift in [12, 8, 4, 0] {
                into.push(char::from(digits[usize::from(*unit >> shift & 0xf)]));
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A page with two texts, 4 and 9, and an element, 7, with an `alt`.
    fn page(place: u32, attribute: Option<&str>) -> Option<Cow<'static, str>> {
        match (place, attribute) {
            (4, None) => Some("The fig tree by the gate".into()),
            (9, None) => Some("h\u{e9}lio\u{2003}\u{12000}".into()),
            (7, Some("alt")) => Some("A drawing of the tree".into()),
            _ => None,
        }
    }

    fn only_body(answer: &str) -> Option<String> {
        let block = format!("{}{answer}{END}", beginning());
        serde_json::from_str::<serde_json::Value>(&block).expect("the block is JSON");
        let answers = answers(&block, &page).expect("a block");
        assert_eq!((answers.len(), answers[0].address.as_str()), (1, "/api/a"));
        answers[0].body.clone()
    }

    fn of_json(skeleton: &str) -> Option<String> {
        only_body(&format!("{{\"get\":\"/api/a\",\"json\":{skeleton}}}"))
    }

    #[test]
    fn what_stands_between_the_strings_comes_back_as_it_was() {
        for json in ["{}", "[]", "null", "-1.50e+3", "[ 1,\n  {\"a\" : [true, {}]} ]", "\"\"", "{\"a\":\"\",\"a\":0}"] {
            assert_eq!(of_json(json).as_deref(), Some(json));
        }
    }

    #[test]
    fn pointers_give_the_words_of_the_page() {
        assert_eq!(of_json(r#"["~4","~3.4.8","~alt@0","~alt@0.2.7","~-3"]"#), None, "7 is an element, not a text");
        assert_eq!(
            of_json(r#"["~4","~0.4.8","~alt@3","~alt@0.2.7","~-3"]"#).as_deref(),
            Some(r#"["The fig tree by the gate","fig tree","A drawing of the tree","drawing","The fig tree by the gate"]"#)
        );
        assert_eq!(
            of_json(r#"{"~4":"~=**~0~=** ~~ \"~0.4.3~= \"~alt@3"}"#).as_deref(),
            Some(r#"{"The fig tree by the gate":"**The fig tree by the gate** ~ \"fig \"A drawing of the tree"}"#),
        );
    }

    #[test]
    fn a_string_that_begins_with_the_mark_is_itself() {
        assert_eq!(of_json(r#"["~~4","~~~","a~4"]"#).as_deref(), Some(r#"["~4","~~","a~4"]"#));
    }

    #[test]
    fn a_string_can_be_given_as_the_backend_wrote_it() {
        assert_eq!(of_json(r#"["~!caf\\u00E9 \\/ \\ud800"]"#).as_deref(), Some(r#"["caf\u00E9 \/ \ud800"]"#));
    }

    #[test]
    fn the_characters_a_backend_escapes_are_escaped_again() {
        let body = only_body(r#"{"get":"/api/a","escapes":"X 22 27 e9 2003 10000-10ffff","json":["~9","it's \"so\" \n\u001f","\u003cb\u003e"]}"#);
        assert_eq!(body.as_deref(), Some(r#"["h\u00E9lio\u2003\uD808\uDC00","it\u0027s \u0022so\u0022 \n\u001F","<b>"]"#));
        let small = only_body(r#"{"get":"/api/a","escapes":"x 80-10ffff","json":"~9"}"#);
        assert_eq!(small.as_deref(), Some(r#""h\u00e9lio\u2003\ud808\udc00""#));
    }

    #[test]
    fn an_answer_that_is_not_json_is_a_text() {
        assert_eq!(only_body(r#"{"get":"/api/a","text":""}"#).as_deref(), Some(""));
        assert_eq!(only_body(r#"{"get":"/api/a","text":"~=a \"b\"\r\n~4"}"#).as_deref(), Some("a \"b\"\r\nThe fig tree by the gate"));
        assert_eq!(only_body(r#"{"get":"/api/a","text":"~!a"}"#), None);
    }

    #[test]
    fn a_pointer_to_what_the_page_lacks_costs_that_answer_only() {
        for skeleton in [r#""~5""#, r#""~4.0.999""#, r#""~4.0""#, r#""~4.0.1.1""#, r#""~9.2.1""#, r#""~title@7""#, r#""~-1""#, r#""~x""#, r#""~""#, r#""~4~""#] {
            assert_eq!(of_json(skeleton), None, "{skeleton}");
        }
        let block = format!(r#"{}{{"get":"/a","json":"~5"}},{{"get":"/b","json":"~4"}}{END}"#, beginning());
        let answers = answers(&block, &page).unwrap();
        assert_eq!(answers[0].body, None);
        assert_eq!(answers[1].body.as_deref(), Some("\"The fig tree by the gate\""));
    }

    #[test]
    fn a_block_of_another_format_or_a_damaged_one_is_not_read() {
        let block = format!(r#"{}{{"get":"/a","json":[1]}},{{"get":"/b","text":"x"}}{END}"#, beginning());
        assert_eq!(answers(&format!(" {block}\n"), &page).unwrap().len(), 2);
        assert_eq!(answers(&format!("{}{END}", beginning()), &page), Some(Vec::new()));
        assert_eq!(answers(&block.replace("\"format\":1", "\"format\":2"), &page), None);
        for (end, _) in block.char_indices() {
            assert_eq!(answers(&block[..end], &page), None, "{}", &block[..end]);
        }
        for other in ["{}", "null", "words"] {
            assert_eq!(answers(other, &page), None);
        }
    }
}
