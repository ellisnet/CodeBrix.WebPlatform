//! Writes the block of answers: each answer the page was drawn from, with pointers in place of the
//! words the page shows (the format is in `block`).
//!
//! What is pointed at is any string of [`SHORTEST_POINTED`] bytes or more: the whole text of a
//! place, a part of one, or several places with other words between them (a sentence with an
//! emphasis in it). Shorter strings stay as they are: a pointer would be longer than the word.

use std::collections::{BTreeMap, HashMap};

use serde::de::IgnoredAny;

use super::page_html::Place;
use crate::prerender::block::{beginning, decode, Escapes, Part, Parts, END, MARK};

/// A string shorter than this stays in the block as it is.
const SHORTEST_POINTED: usize = 12;

/// Between the texts of two places. No text of a place holds it.
const NEVER_IN_A_TEXT: char = '\0';

/// The block for these answers, each the address of a request and what it was answered.
pub(super) fn write(answers: &[(String, String)], places: &[Place]) -> String {
    let index = Index::of(places);
    let written: Vec<String> = answers.iter().map(|(address, body)| answer(address, body, &index)).collect();
    // Nothing in the block can end its element, or begin a comment in it. JSON has neither character
    // outside its strings.
    let block = written.join(",").replace('<', "\\u003c").replace('>', "\\u003e");
    format!("{}{block}{END}", beginning())
}

fn answer(address: &str, body: &str, index: &Index) -> String {
    let address = in_quotes(address);
    // A carriage return between two parts would reach the application as a line feed.
    let is_json = !body.contains('\r') && serde_json::from_str::<IgnoredAny>(body).is_ok();
    if !is_json {
        return format!("{{\"get\":{address},\"text\":{}}}", in_quotes(&index.skeleton_of(body, &mut 0)));
    }
    let escapes = Escapes::of(body);
    let mut skeleton = String::with_capacity(body.len());
    let mut last_place = 0;
    for part in Parts(body).flatten() {
        match part {
            Part::Between(text) => skeleton.push_str(text),
            Part::String(written) => {
                let words = decode(written).filter(|words| {
                    let mut again = String::with_capacity(written.len());
                    escapes.write(words, &mut again);
                    again == written
                });
                skeleton.push_str(&in_quotes(&match words {
                    Some(words) => index.skeleton_of(&words, &mut last_place),
                    None => format!("{MARK}!{written}"),
                }));
            }
        }
    }
    let escapes = escapes.written().map(|escapes| format!(",\"escapes\":{}", in_quotes(&escapes))).unwrap_or_default();
    format!("{{\"get\":{address}{escapes},\"json\":{skeleton}}}")
}

/// A string as the block writes it.
fn in_quotes(text: &str) -> String {
    serde_json::to_string(text).expect("a string can always be written as JSON")
}

impl Escapes {
    /// How the backend that wrote this JSON escapes its characters: a character counts as it is
    /// written the first time. A string that does it another way is not lost, it is only kept as it
    /// was written.
    fn of(json: &str) -> Escapes {
        let mut seen: BTreeMap<u32, bool> = BTreeMap::new();
        let mut capitals = None;
        for part in Parts(json).flatten() {
            let Part::String(written) = part else { continue };
            let mut rest = written;
            while let Some(character) = rest.chars().next() {
                let length = match (character, rest.as_bytes().get(1)) {
                    ('\\', Some(b'u')) => {
                        let digits = |from: usize| rest.get(from..from + 4).unwrap_or_default();
                        let first = digits(2);
                        capitals = capitals.or_else(|| first.chars().find(char::is_ascii_alphabetic).map(|digit| digit.is_ascii_uppercase()));
                        // The two halves of a character that needs two.
                        let is_pair = matches!(first.get(..2).map(str::to_ascii_lowercase).as_deref(), Some("d8" | "d9" | "da" | "db"));
                        let length = if is_pair && rest.get(6..8) == Some("\\u") { 12 } else { 6 };
                        let character = rest.get(..length).and_then(decode).and_then(|text| text.chars().next());
                        if let Some(character) = character {
                            seen.entry(u32::from(character)).or_insert(true);
                        }
                        length
                    }
                    ('\\', _) => {
                        let character = rest.get(..2).and_then(decode).and_then(|text| text.chars().next());
                        if let Some(character) = character {
                            seen.entry(u32::from(character)).or_insert(false);
                        }
                        2
                    }
                    _ => {
                        seen.entry(u32::from(character)).or_insert(false);
                        character.len_utf8()
                    }
                };
                rest = rest.get(length..).unwrap_or_default();
            }
        }
        // As few ranges as there can be: one ends only where a character stands that is not escaped.
        let mut ranges: Vec<(u32, u32)> = Vec::new();
        let mut open = false;
        for (code, escaped) in seen {
            // JSON has no other way to write these, so they need not be named.
            if code < 0x20 && !matches!(code, 0x8..=0xa | 0xc | 0xd) {
                continue;
            }
            match ranges.last_mut() {
                Some(range) if escaped && open => range.1 = code,
                _ if escaped => ranges.push((code, code)),
                _ => {}
            }
            open = escaped;
        }
        Escapes { capitals: capitals.unwrap_or(false), ranges }
    }

    /// The text the block has for it; `None` when there is nothing to say.
    fn written(&self) -> Option<String> {
        if *self == Escapes::default() {
            return None;
        }
        let mut text = String::from(if self.capitals { "X" } else { "x" });
        for (first, last) in &self.ranges {
            text.push_str(&if first == last { format!(" {first:x}") } else { format!(" {first:x}-{last:x}") });
        }
        Some(text)
    }
}

/// The page's places, so arranged that the words of a string are found in them.
struct Index<'a> {
    places: &'a [Place],
    /// The text of every place, one after the other.
    all: String,
    /// Where each begins in `all`.
    begins: Vec<usize>,
    /// The places by their whole text, in the order of their numbers.
    whole: HashMap<&'a str, Vec<usize>>,
    /// The places long enough to be pointed at, by how their text begins.
    beginnings: HashMap<&'a str, Vec<usize>>,
}

/// The first bytes of a text, by which places that could fit are looked up.
fn beginning_of(text: &str) -> &str {
    &text[..text.floor_char_boundary(8)]
}

impl<'a> Index<'a> {
    fn of(places: &'a [Place]) -> Index<'a> {
        let mut index =
            Index { places, all: String::new(), begins: Vec::with_capacity(places.len()), whole: HashMap::new(), beginnings: HashMap::new() };
        for (at, place) in places.iter().enumerate() {
            let text = place.text.as_str();
            index.begins.push(index.all.len());
            index.all.push_str(text);
            index.all.push(NEVER_IN_A_TEXT);
            if text.len() >= SHORTEST_POINTED {
                index.whole.entry(text).or_default().push(at);
                index.beginnings.entry(beginning_of(text)).or_default().push(at);
            }
        }
        index
    }

    /// The string of the skeleton that stands for `words`.
    fn skeleton_of(&self, words: &str, last_place: &mut u32) -> String {
        if words.len() >= SHORTEST_POINTED {
            if let Some(pieces) = self.pieces(words, last_place) {
                return pieces;
            }
        }
        if words.starts_with(MARK) {
            return format!("{MARK}{words}");
        }
        words.to_string()
    }

    /// `words` as pieces, when the page shows any of them.
    fn pieces(&self, words: &str, last_place: &mut u32) -> Option<String> {
        if let Some(places) = self.whole.get(words) {
            return Some(self.pointer(self.nearest(places, *last_place), None, last_place));
        }
        if !words.contains(NEVER_IN_A_TEXT) {
            if let Some(found) = self.all.find(words) {
                let at = self.begins.partition_point(|begins| *begins <= found) - 1;
                return Some(self.pointer(at, Some((found - self.begins[at], words.len())), last_place));
            }
        }
        let mut pieces = String::new();
        let mut own = String::new();
        let mut any = false;
        let mut rest = words;
        while let Some(character) = rest.chars().next() {
            if rest.len() < SHORTEST_POINTED {
                own.push_str(rest);
                break;
            }
            let fitting = self.beginnings.get(beginning_of(rest)).into_iter().flatten().copied();
            let longest = fitting.filter(|at| rest.starts_with(self.places[*at].text.as_str())).max_by_key(|at| self.places[*at].text.len());
            let Some(at) = longest else {
                own.push(character);
                rest = &rest[character.len_utf8()..];
                continue;
            };
            write_own(&mut own, &mut pieces);
            let text = self.places[at].text.as_str();
            pieces.push_str(&self.pointer(self.nearest(&self.whole[text], *last_place), None, last_place));
            any = true;
            rest = &rest[text.len()..];
        }
        write_own(&mut own, &mut pieces);
        any.then_some(pieces)
    }

    /// Of several places with the same text, the one a pointer to is shortest: a text before an
    /// attribute, which has to be named, and then the one nearest to the place named last.
    fn nearest(&self, places: &[usize], last_place: u32) -> usize {
        let length = |at: &&usize| {
            let place = &self.places[**at];
            (place.attribute.is_some(), place.number.abs_diff(last_place))
        };
        *places.iter().min_by_key(length).expect("a text is listed with its places")
    }

    fn pointer(&self, at: usize, part: Option<(usize, usize)>, last_place: &mut u32) -> String {
        let place = &self.places[at];
        let away = i64::from(place.number) - i64::from(*last_place);
        *last_place = place.number;
        let attribute = place.attribute.as_ref().map(|name| format!("{name}@")).unwrap_or_default();
        let part = part.map(|(begins, length)| format!(".{begins}.{length}")).unwrap_or_default();
        format!("{MARK}{attribute}{away}{part}")
    }
}

/// Adds the words that no place has as a piece of their own, and forgets them.
fn write_own(own: &mut String, pieces: &mut String) {
    if !own.is_empty() {
        pieces.push(MARK);
        pieces.push('=');
        pieces.push_str(&own.replace(MARK, "~~"));
        own.clear();
    }
}

#[cfg(test)]
mod tests {
    use std::borrow::Cow;

    use super::*;
    use crate::prerender::block;

    fn page(texts: &[(u32, Option<&str>, &str)]) -> Vec<Place> {
        let place = |(number, attribute, text): &(u32, Option<&str>, &str)| Place {
            number: *number,
            attribute: attribute.map(str::to_string),
            text: text.to_string(),
        };
        texts.iter().map(place).collect()
    }

    /// Writes the answers, checks that every one comes back, and gives the block without its frame.
    fn there_and_back(bodies: &[&str], places: &[Place]) -> String {
        let answers: Vec<(String, String)> = bodies.iter().enumerate().map(|(at, body)| (format!("/api/{at}?q=<a>&b"), body.to_string())).collect();
        let written = write(&answers, places);
        assert!(!written.contains(['<', '>', '\r', '\n']), "{written}");
        serde_json::from_str::<IgnoredAny>(&written).expect("the block is JSON");
        let find = |number: u32, attribute: Option<&str>| {
            places.iter().find(|place| place.number == number && place.attribute.as_deref() == attribute).map(|place| Cow::Borrowed(place.text.as_str()))
        };
        let back = block::answers(&written, &find).expect("a block of this format");
        let back: Vec<(String, String)> = back.into_iter().map(|answer| (answer.address, answer.body.expect("the answer comes back"))).collect();
        assert_eq!(back, answers);
        written
    }

    fn json_of(block: &str) -> &str {
        let from = block.find("\"json\":").expect("JSON") + 7;
        &block[from..block.len() - 3]
    }

    #[test]
    fn strings_of_twelve_bytes_or_more_are_pointed_at() {
        let places = page(&[(3, None, "eleven byte"), (4, None, "twelve bytes"), (6, None, "thirteen byte"), (9, Some("alt"), "The \u{e9}l\u{e8}ve's own")]);
        let block = there_and_back(&[r#"{"twelve bytes":["eleven byte","twelve bytes","thirteen byte","twelve bytes","The élève's own"]}"#], &places);
        assert_eq!(json_of(&block), r#"{"~4":["eleven byte","~0","~2","~-2","~alt@5"]}"#);
    }

    #[test]
    fn a_part_of_a_place_and_several_places_with_words_between_are_pointed_at() {
        let places = page(&[(1, None, "The garden has a very old fig tree."), (2, None, "very old fig tree"), (5, None, "is ~ watered by hand")]);
        let block = there_and_back(&[r#"["has a very old","The garden has a very old fig tree. It **is ~ watered by hand** ~ 2","nothing of this"]"#], &places);
        assert_eq!(json_of(&block), r#"["~1.11.14","~0~= It **~4~=** ~~ 2","nothing of this"]"#);
    }

    #[test]
    fn of_equal_places_the_nearest_is_taken() {
        let places = page(&[(1, None, "the same words"), (8, None, "the same words"), (9, None, "other words here"), (15, None, "the same words")]);
        let block = there_and_back(&[r#"["other words here","the same words"]"#], &places);
        assert_eq!(json_of(&block), r#"["~9","~-1"]"#);
    }

    #[test]
    fn awkward_answers_come_back_byte_for_byte() {
        let places = page(&[
            (1, None, "</script><!-- <b>bold</b> -->"),
            (2, None, "It's \"quoted\" \\ and\nbroken"),
            (3, None, "\u{12000}\u{12001}\u{12002}\u{12003} h\u{e9}lio\u{a0}"),
        ]);
        let deep = format!("{}1{}", "[".repeat(100), "]".repeat(100));
        let deeper = format!("{}\"</script><!-- <b>bold</b> -->\"{}", "[".repeat(5000), "]".repeat(5000));
        there_and_back(
            &[
                "", " ", "{}", "[]", "null", "0", "-0.0", "1e5", "1E+05", "12345678901234567890123", "\"\"", "true",
                r#"{ "b" : 1.0,  "a" : null,"a":[ ] }"#,
                r#""</script><!-- <b>bold</b> -->""#,
                r#"["\u003C/script\u003E\u003C!-- \u003Cb\u003Ebold\u003C/b\u003E --\u003E","</script>"]"#,
                r#"{"k":"It's \"quoted\" \\ and\nbroken"}"#,
                r#"{"k":"It\u0027s \u0022quoted\u0022 \\ and\nbroken"}"#,
                "\"\u{12000}\u{12001}\u{12002}\u{12003} h\u{e9}lio\u{a0}\"",
                r#""\uD808\uDC00\uD808\uDC01\uD808\uDC02\uD808\uDC03 h\u00E9lio\u00A0""#,
                r#""\ud808\udc00\ud808\udc01\ud808\udc02\ud808\udc03 h\u00e9lio\u00a0""#,
                r#"["\u00E9","\u00e9","é","\/","/","\u002F","\ud800","\udc00\ud800","\u0000\u001F\u007F","~","~~","~!","~4","~="]"#,
                &deep,
                &deeper,
                "{\r\n  \"a\": \"</script><!-- <b>bold</b> -->\"\r\n}",
                "words, not JSON: </script><!-- <b>bold</b> --> ~",
                "~!no",
                "\"unfinished",
                "\u{feff}{}",
            ],
            &places,
        );
    }

    #[test]
    fn a_backend_that_escapes_more_than_it_must_costs_a_few_bytes_once() {
        let places = page(&[(3, None, "\u{12000}\u{12001}\u{12002}\u{12003} h\u{e9}lio\u{a0}"), (4, None, "a = b + 'c' & d")]);
        let block = there_and_back(&[r#"["\uD808\uDC00\uD808\uDC01\uD808\uDC02\uD808\uDC03 h\u00E9lio\u00A0","a = b \u002B \u0027c\u0027 \u0026 d","\u00EB","\u001F"]"#], &places);
        assert!(block.contains(r#""escapes":"X 26-2b a0-12003","json":["~3","~1","ë","\u001f"]"#), "{block}");
        let plain = there_and_back(&[r#"["a = b + 'c' & d","é"]"#], &places);
        assert!(!plain.contains("escapes"), "{plain}");
    }

    #[test]
    fn a_page_without_a_place_for_it_keeps_the_string() {
        let block = there_and_back(&[r#"{"note":"never shown on the page"}"#], &[]);
        assert_eq!(json_of(&block), r#"{"note":"never shown on the page"}"#);
    }
}
