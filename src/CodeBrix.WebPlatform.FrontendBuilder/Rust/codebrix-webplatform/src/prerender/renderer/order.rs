//! What the program is told to do: its arguments.

use std::ffi::OsString;
use std::path::PathBuf;
use std::time::Duration;

use super::checks::Reason;
use super::LIMIT_SECONDS;

/// One page to draw.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct Order {
    /// Its address inside the application.
    pub page: String,
    /// The name the application is served below, with its slash (`/sales`); empty at the site root.
    pub base_path: String,
    pub index_html: PathBuf,
    pub document: PathBuf,
    pub report: PathBuf,
    /// How long the page may take to come to rest.
    pub limit: Duration,
}

impl Order {
    /// Reads the arguments; or says what is wrong with them.
    pub(super) fn from(arguments: impl IntoIterator<Item = OsString>) -> Result<Order, String> {
        let mut arguments = arguments.into_iter();
        let (mut page, mut base_path, mut limit) = (None, None, None);
        let (mut index_html, mut document, mut report) = (None, None, None);
        while let Some(name) = arguments.next() {
            let name = name.to_string_lossy().into_owned();
            let place: &mut Option<OsString> = match name.as_str() {
                "--page" => &mut page,
                "--base-path" => &mut base_path,
                "--limit-seconds" => &mut limit,
                "--index-html" => &mut index_html,
                "--document" => &mut document,
                "--report" => &mut report,
                _ => return Err(wrong(&format!("{name:?} is not one of its arguments"))),
            };
            let value = arguments.next().ok_or_else(|| wrong(&format!("{name} has no value")))?;
            if place.replace(value).is_some() {
                return Err(wrong(&format!("{name} is given twice")));
            }
        }
        let text = |name: &str, value: Option<OsString>| match value.map(OsString::into_string) {
            None => Ok(None),
            Some(Ok(value)) => Ok(Some(value)),
            Some(Err(_)) => Err(wrong(&format!("the value of {name} is not text"))),
        };
        let file = |name: &str, value: Option<OsString>| {
            value.filter(|value| !value.is_empty()).map(PathBuf::from).ok_or_else(|| wrong(&format!("{name} is missing")))
        };

        let page = text("--page", page)?.ok_or_else(|| wrong("--page is missing"))?;
        if !page.starts_with('/') || page.contains(['?', '#']) {
            return Err(wrong(&format!("--page is {page:?}, and an address begins with a slash and has no query")));
        }
        let base_path = text("--base-path", base_path)?.unwrap_or_default();
        if !base_path.is_empty() && (!base_path.starts_with('/') || base_path.len() == 1 || base_path.ends_with('/')) {
            return Err(wrong(&format!("--base-path is {base_path:?}, and it begins with a slash and does not end with one")));
        }
        let limit = match text("--limit-seconds", limit)? {
            None => LIMIT_SECONDS,
            Some(number) => number
                .parse()
                .ok()
                .filter(|seconds| (1..=3600).contains(seconds))
                .ok_or_else(|| wrong(&format!("--limit-seconds is {number:?}, and it is a whole number from 1 to 3600")))?,
        };
        Ok(Order {
            page,
            base_path,
            index_html: file("--index-html", index_html)?,
            document: file("--document", document)?,
            report: file("--report", report)?,
            limit: Duration::from_secs(limit),
        })
    }

    /// The page's address on the site.
    pub(super) fn address(&self) -> String {
        if self.page == "/" && !self.base_path.is_empty() {
            return self.base_path.clone();
        }
        format!("{}{}", self.base_path, self.page)
    }

    /// Why this page is not prerendered. `why` goes on after "is not prerendered: ", without the
    /// stop at the end.
    pub(super) fn reason(&self, code: &'static str, why: &str) -> Reason {
        Reason::new(code, format!("The page {} is not prerendered: {why}.", self.address()))
    }
}

fn wrong(what: &str) -> String {
    format!(
        "This program is a frontend compiled for the machine that builds the site. It draws one page of the application and \
         writes it as a file; the frontend build runs it for each page that is prerendered (the PreRender setting). It is not \
         started by hand. {what}.\n\
         Arguments: --page </address> [--base-path </name>] --index-html <file> --document <file> --report <file> \
         [--limit-seconds <number>]"
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    fn read(arguments: &str) -> Result<Order, String> {
        Order::from(arguments.split_whitespace().map(OsString::from))
    }

    #[test]
    fn an_order_is_read_from_its_names() {
        let order = read("--report r --page /orders/caf%C3%A9 --base-path /sales --document d --index-html i --limit-seconds 5").unwrap();
        assert_eq!(
            order,
            Order {
                page: "/orders/caf%C3%A9".to_string(),
                base_path: "/sales".to_string(),
                index_html: "i".into(),
                document: "d".into(),
                report: "r".into(),
                limit: Duration::from_secs(5),
            }
        );
        assert_eq!(order.address(), "/sales/orders/caf%C3%A9");
        let order = read("--page / --index-html i --document d --report r").unwrap();
        assert_eq!((order.address().as_str(), order.limit), ("/", Duration::from_secs(LIMIT_SECONDS)));
        assert_eq!(Order { base_path: "/sales".to_string(), ..order }.address(), "/sales");
    }

    #[test]
    fn an_order_that_cannot_be_read_says_what_is_wrong_and_what_the_program_is() {
        const FILES: &str = "--index-html i --document d --report r";
        for (arguments, said) in [
            (String::new(), "--page is missing"),
            ("--page /".to_string(), "--index-html is missing"),
            (format!("--page / {FILES} --page /"), "--page is given twice"),
            (format!("{FILES} --page"), "--page has no value"),
            (format!("{FILES} --verbose"), "\"--verbose\" is not one of its arguments"),
            (format!("{FILES} --page orders"), "an address begins with a slash"),
            (format!("{FILES} --page /orders?x"), "has no query"),
            (format!("{FILES} --page / --base-path /sales/"), "does not end with one"),
            (format!("{FILES} --page / --limit-seconds 0"), "a whole number from 1 to 3600"),
        ] {
            let message = read(&arguments).expect_err(&arguments);
            assert!(message.contains(said) && message.contains("It is not started by hand"), "{message}");
        }
    }
}
