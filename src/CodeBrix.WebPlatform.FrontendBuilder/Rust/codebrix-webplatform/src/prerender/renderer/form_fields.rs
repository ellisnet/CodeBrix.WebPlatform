//! What stands in the fields of a page's forms, said the way HTML says it.
//!
//! Dioxus's HTML renderer writes a field's content under Dioxus's own names, which no browser knows:
//! `<select value="pear">`, `<textarea value="...">`, `<input initial_value="...">`,
//! `initial_checked`, `initial_selected`. Until the application is attached the visitor would see a
//! list at its first entry and an empty field, and something else afterwards. So HTML's words are
//! written BESIDE Dioxus's, which the application still finds: the `selected` entry of the list, the
//! text of the `<textarea>`, the `value` and `checked` of an `<input>`.
//!
//! The application puts the same into a page it draws afresh in place (`fill_fields` in dioxus-web's
//! attach mode), so both end as the same page.

use super::html::{self, Piece, StartTag};

/// The page with its fields filled. A page that cannot be read is given back as it is: reading it for
/// the document says what is wrong.
pub(super) fn filled(content: &str) -> String {
    let Ok(pieces) = html::read(content) else {
        return content.to_string();
    };
    let mut page = String::with_capacity(content.len());
    let mut copied = 0;
    let mut add = |at: usize, words: &str| {
        page.push_str(&content[copied..at]);
        page.push_str(words);
        copied = at;
    };
    // Where a list is open: the entry that is chosen, by the place of its tag.
    let mut chosen = None;
    for (at, piece) in pieces.iter().enumerate() {
        let Piece::Start(tag) = piece else {
            continue;
        };
        // Behind the last attribute: a tag may end in "/>".
        let end = tag.attributes.last().map_or(tag.at.start + 1 + tag.name.len(), |attribute| attribute.at.end);
        match tag.name.as_str() {
            "input" => {
                if let (Some(value), None) = (as_written(tag, "initial_value"), tag.attribute("value")) {
                    add(end, &format!(" value=\"{value}\""));
                }
                if is_true(tag, "initial_checked") && tag.attribute("checked").is_none() {
                    add(end, " checked=\"\"");
                }
            }
            "textarea" if matches!(pieces.get(at + 1), Some(Piece::End { .. })) => {
                if let Some(text) = as_written(tag, "value").or_else(|| as_written(tag, "initial_value")) {
                    // A browser leaves out a line feed right behind the tag.
                    let line = if html::as_read(text).starts_with('\n') { "\n" } else { "" };
                    add(tag.at.end, &format!("{line}{text}"));
                }
            }
            "select" => chosen = entry_of(&pieces[at..]),
            "option" => {
                let is_chosen = chosen == Some(tag.at.start);
                if (is_chosen || is_true(tag, "initial_selected")) && tag.attribute("selected").is_none() {
                    add(end, " selected=\"\"");
                }
            }
            _ => {}
        }
    }
    page.push_str(&content[copied..]);
    page
}

/// The attribute of a tag, as it is written.
fn as_written<'a>(tag: &StartTag<'a>, name: &str) -> Option<&'a str> {
    tag.attributes.iter().find(|attribute| attribute.name == name).map(|attribute| attribute.written)
}

fn is_true(tag: &StartTag, name: &str) -> bool {
    as_written(tag, name) == Some("true")
}

/// The first entry whose value is that of the list the pieces begin with, by the place of its tag.
fn entry_of(list: &[Piece]) -> Option<usize> {
    let Piece::Start(select) = list.first()? else {
        return None;
    };
    let value = select.attribute("value")?;
    let end = list.iter().position(|piece| matches!(piece, Piece::End { name, .. } if name == "select"))?;
    list[..end].iter().enumerate().find_map(|(at, piece)| match piece {
        Piece::Start(tag) if tag.name == "option" => {
            let own = tag.attribute("value").map_or_else(|| text_of(&list[at + 1..end]), |own| own.into_owned());
            (own == value).then_some(tag.at.start)
        }
        _ => None,
    })
}

/// The text of the entry whose content the pieces begin with: its value when it names none.
fn text_of(entry: &[Piece]) -> String {
    let content = entry.iter().take_while(|piece| !matches!(piece, Piece::End { name, .. } if name == "option"));
    let text: String = content.filter_map(|piece| match piece { Piece::Text { text, .. } => Some(html::as_read(text)), _ => None }).collect();
    text.split_ascii_whitespace().collect::<Vec<_>>().join(" ")
}

#[cfg(test)]
mod tests {
    use super::filled;

    #[test]
    fn a_field_shows_its_content_before_the_application_is_there() {
        for (written, wanted) in [
            (r#"<input initial_value="a &#38; b" id="x"><b></b>"#, r#"<input initial_value="a &#38; b" id="x" value="a &#38; b"><b></b>"#),
            (r#"<input type="checkbox" initial_checked="true"/>"#, r#"<input type="checkbox" initial_checked="true" checked=""/>"#),
            (r#"<textarea value="a&#60;b"></textarea>"#, r#"<textarea value="a&#60;b">a&#60;b</textarea>"#),
            (r#"<textarea initial_value="own" value="held"></textarea>"#, r#"<textarea initial_value="own" value="held">held</textarea>"#),
            ("<textarea value=\"\nb\"></textarea>", "<textarea value=\"\nb\">\n\nb</textarea>"),
            (r#"<select><option>a</option><option initial_selected="true">b</option></select>"#,
             r#"<select><option>a</option><option initial_selected="true" selected="">b</option></select>"#),
        ] {
            assert_eq!(filled(written), wanted);
        }
    }

    #[test]
    fn a_list_shows_the_entry_of_its_value() {
        assert_eq!(
            filled(r#"<select value="b"><option value="a">b</option><optgroup><option value="b">x</option><option value="b">y</option></optgroup></select><option value="b">"#),
            r#"<select value="b"><option value="a">b</option><optgroup><option value="b" selected="">x</option><option value="b">y</option></optgroup></select><option value="b">"#
        );
        // The value of an entry that names none is its text, without the marks and the spaces around it.
        assert_eq!(
            filled("<select value=\"b &#38; c\" data-node-hydration=\"1\"><option> <!--node-id2-->b &#38;\n c<!--#--></option></select>"),
            "<select value=\"b &#38; c\" data-node-hydration=\"1\"><option selected=\"\"> <!--node-id2-->b &#38;\n c<!--#--></option></select>"
        );
    }

    #[test]
    fn what_html_says_already_stays_as_it_is() {
        for page in [
            r#"<input value="held" initial_value="own"><input checked="true" initial_checked="true"><input initial_checked="false">"#,
            r#"<textarea>own</textarea><textarea></textarea><select value="none"><option>a</option></select>"#,
            r#"<select value="a"><option selected="true">a</option></select><p>no field <!--node-id1-->x<!--#--></p>"#,
            "<p",
        ] {
            assert_eq!(filled(page), page);
        }
    }
}
