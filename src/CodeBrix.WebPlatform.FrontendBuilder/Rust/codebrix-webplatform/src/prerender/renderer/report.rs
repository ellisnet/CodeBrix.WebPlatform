//! What became of the order, and the one place from which the program ends.
//!
//! The program can end in three ways: the page is done (or refused); the application panics, which
//! ends the page there and then; or the application never returns from drawing, which only another
//! thread can notice. Whoever is first writes the report, and the program ends with it.

use std::backtrace::Backtrace;
use std::panic::PanicHookInfo;
use std::path::Path;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;

use serde::Serialize;

use super::checks::Reason;
use super::order::Order;

/// The number of the report's format.
const FORMAT: u32 = 1;

/// What became of a page.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) enum Outcome {
    Prerendered(Prerendered),
    /// This page is not one to publish.
    Skipped(Vec<Reason>),
    /// No page of the application can be written.
    Failed(Reason),
}

/// A page that is fit to be published.
#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct Prerendered {
    pub document: String,
    /// How many nodes the application will bind.
    pub nodes: usize,
    /// How many answers the page carries, and the bytes of the block they are in.
    pub answers: usize,
    pub answers_bytes: usize,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct Report<'a> {
    format: u32,
    outcome: &'a str,
    page: String,
    reasons: Vec<Reason>,
    document_bytes: usize,
    nodes: usize,
    answers: usize,
    answers_bytes: usize,
}

#[derive(Clone)]
pub(super) struct Reporter {
    order: Order,
    ending: Arc<AtomicBool>,
}

impl Reporter {
    /// Watches over the page from now on.
    pub(super) fn begin(order: &Order) -> Reporter {
        // A report from an earlier run must not speak for this one.
        let _ = std::fs::remove_file(&order.report);
        let reporter = Reporter { order: order.clone(), ending: Arc::default() };

        // In place of the application's own hook, which would as a rule write to the browser's
        // console, and panic itself for want of one.
        let on_panic = reporter.clone();
        std::panic::set_hook(Box::new(move |panic| {
            if on_panic.ending.load(Ordering::SeqCst) {
                eprintln!("{panic}");
                std::process::exit(101);
            }
            on_panic.end(Outcome::Skipped(vec![on_panic.order.reason("panic", &what_panicked(panic))]))
        }));

        let on_limit = reporter.clone();
        std::thread::spawn(move || {
            // The drawing notices the limit itself, unless it does not get so far.
            std::thread::sleep(on_limit.order.limit + on_limit.order.limit / 6);
            let why = "the application does not return from drawing it: something in it runs on and on. Look for a loop that \
                       waits for what only happens in a browser";
            on_limit.end(Outcome::Skipped(vec![on_limit.order.reason("never_at_rest", why)]))
        });
        reporter
    }

    /// Writes the document and the report, and ends the program.
    pub(super) fn end(&self, outcome: Outcome) -> ! {
        if self.ending.swap(true, Ordering::SeqCst) {
            // Another thread is ending the program.
            loop {
                std::thread::park();
            }
        }
        match self.write(outcome) {
            Ok(()) => std::process::exit(0),
            Err(problem) => {
                eprintln!("{problem}");
                std::process::exit(1)
            }
        }
    }

    fn write(&self, outcome: Outcome) -> Result<(), String> {
        let outcome = match outcome {
            Outcome::Prerendered(page) => match write_file(&self.order.document, &page.document) {
                Ok(()) => Outcome::Prerendered(page),
                Err(problem) => Outcome::Failed(Reason::new("document", format!("No page can be written: {problem}."))),
            },
            other => other,
        };
        write_file(&self.order.report, &in_words(&outcome, &self.order))
    }
}

/// The report as it is written.
pub(super) fn in_words(outcome: &Outcome, order: &Order) -> String {
    let report = Report {
        format: FORMAT,
        outcome: "",
        page: order.address(),
        reasons: Vec::new(),
        document_bytes: 0,
        nodes: 0,
        answers: 0,
        answers_bytes: 0,
    };
    let report = match outcome {
        Outcome::Prerendered(page) => Report {
            outcome: "prerendered",
            document_bytes: page.document.len(),
            nodes: page.nodes,
            answers: page.answers,
            answers_bytes: page.answers_bytes,
            ..report
        },
        Outcome::Skipped(reasons) => Report { outcome: "skipped", reasons: reasons.clone(), ..report },
        Outcome::Failed(reason) => Report { outcome: "failed", reasons: vec![reason.clone()], ..report },
    };
    serde_json::to_string(&report).expect("the report is made of texts and numbers")
}

fn write_file(file: &Path, text: &str) -> Result<(), String> {
    std::fs::write(file, text).map_err(|error| format!("{} cannot be written: {error}", file.display()))
}

/// A panic in the application, in words.
fn what_panicked(panic: &PanicHookInfo) -> String {
    let payload = panic.payload();
    let message = payload.downcast_ref::<&str>().copied().or_else(|| payload.downcast_ref::<String>().map(String::as_str));
    let message = message.unwrap_or("no message");
    let place = panic.location().map(|place| format!(" ({}:{})", place.file(), place.line())).unwrap_or_default();
    let caller = application_code(&Backtrace::force_capture().to_string());
    let caller = caller.map(|caller| format!(", in {caller}")).unwrap_or_default();
    let mut words = format!("the application panicked while it was drawn{caller}: {message}{place}");
    if message.contains("non-wasm") {
        words.push_str(
            ". It asked the browser for something, and there is none on the machine that draws the page. Ask through \
             codebrix_webplatform::browser, or wait for codebrix_webplatform::browser::attached() before you ask",
        );
    }
    words
}

/// The innermost function of a backtrace that is the application's own: none of the language's, of
/// Dioxus's, of the browser bindings' or of the platform's.
fn application_code(backtrace: &str) -> Option<String> {
    const OTHERS: &[&str] = &[
        "__", "_start", "_main", "alloc", "codebrix_webplatform", "core", "dioxus", "futures", "generational_box", "gloo", "js_sys",
        "main", "rust_", "std", "tokio", "wasm_bindgen", "web_sys",
    ];
    let functions = backtrace.lines().filter_map(|line| line.trim_start().split_once(": ")).filter(|(number, _)| number.parse::<u32>().is_ok());
    functions
        .map(|(_, function)| function.trim())
        // A method of a trait is written `<Type as Trait>::method`.
        .find(|function| {
            let krate = function.trim_start_matches(['<', '&', '(', '[', '*']);
            krate.contains("::") && !OTHERS.iter().any(|other| krate.starts_with(other))
        })
        .map(|function| {
            // Without the compiler's own marks: `shop::Clock::{{closure}}::h1b3e49ce9e7294f1`.
            let function = function.split("::{{closure}}").next().unwrap_or(function);
            match function.rsplit_once("::h") {
                Some((name, hash)) if hash.len() == 16 && hash.bytes().all(|digit| digit.is_ascii_hexdigit()) => name.to_string(),
                _ => function.to_string(),
            }
        })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn order() -> Order {
        let arguments = ["--page", "/7", "--base-path", "/shop", "--index-html", "i", "--document", "d", "--report", "r"];
        Order::from(arguments.map(Into::into)).unwrap()
    }

    #[test]
    fn the_report_has_the_names_the_build_reads() {
        let page = Prerendered { document: "abc".to_string(), nodes: 2, answers: 1, answers_bytes: 9 };
        assert_eq!(
            in_words(&Outcome::Prerendered(page), &order()),
            r#"{"format":1,"outcome":"prerendered","page":"/shop/7","reasons":[],"documentBytes":3,"nodes":2,"answers":1,"answersBytes":9}"#
        );
        assert_eq!(
            in_words(&Outcome::Skipped(vec![order().reason("html", "it is \"odd\"")]), &order()),
            r#"{"format":1,"outcome":"skipped","page":"/shop/7","reasons":[{"code":"html","text":"The page /shop/7 is not prerendered: it is \"odd\"."}],"documentBytes":0,"nodes":0,"answers":0,"answersBytes":0}"#
        );
        let failed = in_words(&Outcome::Failed(Reason::new("index_html", "No.".to_string())), &order());
        assert!(failed.contains(r#""outcome":"failed""#) && failed.contains(r#"[{"code":"index_html","text":"No."}]"#), "{failed}");
    }

    #[test]
    fn the_applications_own_function_is_found_in_a_backtrace() {
        let backtrace = "   0: codebrix_webplatform::prerender::renderer::report::what_panicked\n             at ./a.rs:1:2\n   \
                         1: std::panicking::rust_panic_with_hook\n   2: core::panicking::panic_fmt\n   3: js_sys::Date::new_0\n   \
                         4: <shop::Clock as dioxus_core::Properties>::x\n   5: shop::clock::Clock::{{closure}}::h1b3e49ce9e7294f1\n";
        assert_eq!(application_code(backtrace).as_deref(), Some("<shop::Clock as dioxus_core::Properties>::x"));
        let backtrace = backtrace.replace("<shop::Clock as dioxus_core::Properties>::x", "dioxus_core::x");
        assert_eq!(application_code(&backtrace).as_deref(), Some("shop::clock::Clock"));
        assert_eq!(application_code("   0: std::a\n   1: main\n   2: <unknown>\n"), None);
    }
}
