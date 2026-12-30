//! THE RENDERER: draws one page of the application on the machine that builds the site, and writes it
//! as the document a visitor is sent.
//!
//! An application starts it with [`crate::launch`], the same call that starts it in the browser. The
//! frontend build compiles the application for its own machine and runs that program ONCE FOR EACH
//! PAGE: whatever an application keeps for the length of a visit is then as fresh as for a visitor
//! who opens that page first. The program draws the application's own components as a browser drives
//! them (`draw`), asks the backend through the application's own client, decides whether the page is
//! fit to be published (`checks`), writes it into the application's built `index.html`
//! (`index_html`) with the answers it was drawn from (`block_writer`), and proves that the browser
//! will find in it what the application needs (`proof`).
//!
//! # What the build and the program say to each other
//!
//! The program is given its order as arguments, each a name and a value:
//!
//! | Argument | |
//! |---|---|
//! | `--page <address>` | the page to draw: the address inside the application, percent-encoded, without a query, such as `/orders/7` |
//! | `--base-path </name>` | the name the application is served below; left out at the site root |
//! | `--index-html <file>` | the application's built `index.html`; it is only read |
//! | `--document <file>` | where the page goes; its folder must be there |
//! | `--report <file>` | where the outcome goes; its folder must be there |
//! | `--limit-seconds <number>` | how long the page may take to come to rest; [`LIMIT_SECONDS`] when left out |
//!
//! and the backend's address in the environment variable [`backend::ADDRESS_VARIABLE`]. Before its first
//! page the packaged dx has to fill the addresses of the application's assets in (`dx tools assets
//! <program> <folder>`); they are then those of the browser's build.
//!
//! It answers with THE REPORT, a JSON file (the application may print what it likes, so nothing on
//! the console counts):
//!
//! ```json
//! {"format":1,"outcome":"skipped","page":"/shop/orders/7","reasons":[{"code":"not_found","text":"The page ..."}],
//!  "documentBytes":0,"nodes":0,"answers":0,"answersBytes":0}
//! ```
//!
//! | `outcome` | |
//! |---|---|
//! | `prerendered` | the document has been written; `reasons` is empty and the numbers tell its weight |
//! | `skipped` | this page is not one to publish; `reasons` says why, each in a finished sentence |
//! | `failed` | the order cannot be carried out, and it would be the same for every page of the application (its `index.html` has no place for a page, the document cannot be written); one reason |
//!
//! `code` is a word for the kind of reason, for counting; the sentence is for the developer. The exit
//! code is 0 whenever there is a report. Without one - 2 for an order that cannot be read, anything
//! else when the program was ended from outside or stopped before it reached [`crate::launch`] - the
//! page is not prerendered either, and what the program wrote to its error output says why. A document
//! counts only when the report says `prerendered`.
//!
//! The program writes the two files it is told to write and nothing else, so any number of them can
//! run at the same time. It ends by itself: a page that does not come to rest is given up after the
//! limit, and so is one that never returns from drawing, a little later.

mod block_writer;
mod checks;
mod draw;
mod form_fields;
mod html;
mod index_html;
mod order;
mod page_html;
mod proof;
mod report;
#[cfg(test)]
mod tests;

use std::ffi::OsString;

use dioxus::prelude::Element;

use self::checks::Reason;
use self::index_html::{IndexHtml, Page};
use self::order::Order;
use self::report::{Outcome, Prerendered, Reporter};
use super::page_code::PageCode;
use super::{answers, backend, document, stand_ins};
use crate::attach;

/// How long a page may take to come to rest, in seconds, when the order does not say.
pub const LIMIT_SECONDS: u64 = 30;

/// How the text begins that Dioxus gives for an asset's address until dx has filled it in
/// (`manganis_core::BundledAsset::PLACEHOLDER_HASH`).
const NO_ASSET_ADDRESS: &str = "This should be replaced by dx as part of the build process";

/// Carries out the order in the program's arguments, and ends the program.
// The tests start the program with arguments of their own.
#[cfg_attr(not(feature = "prerender"), allow(dead_code))]
pub(crate) fn run(app: fn() -> Element) -> ! {
    // Where this is set, as in whatever cargo runs, Dioxus gives an asset the path of its source file
    // instead of its address on the site.
    std::env::remove_var("CARGO_MANIFEST_DIR");
    carry_out(app, std::env::args_os().skip(1))
}

fn carry_out(app: fn() -> Element, arguments: impl IntoIterator<Item = OsString>) -> ! {
    let order = Order::from(arguments).unwrap_or_else(|problem| {
        eprintln!("{problem}");
        std::process::exit(2)
    });
    let reporter = Reporter::begin(&order);
    // The page is drawn as it will be in the browser before the application is attached to it, for
    // good: nothing ends it.
    attach::begin();
    let outcome = match std::fs::read_to_string(&order.index_html) {
        Ok(index_html) => prerender(app, &order, &index_html),
        Err(error) => Outcome::Failed(Reason::new(
            "index_html",
            format!("The application's built index.html, {}, cannot be read: {error}.", order.index_html.display()),
        )),
    };
    reporter.end(outcome)
}

/// Draws the page and makes its document, or says why there is none.
fn prerender(app: fn() -> Element, order: &Order, index_html: &str) -> Outcome {
    let failed = |code, text: String| Outcome::Failed(Reason::new(code, text));
    if let Err(problem) = backend::address() {
        return failed("backend_address", format!("No page can be prerendered: {problem}."));
    }
    let index_html = match IndexHtml::read(index_html) {
        Ok(index_html) => index_html,
        Err(problem) => {
            return failed("index_html", format!("No page can be written into the application's built index.html, {}: {problem}.", order.index_html.display()));
        }
    };
    let runtime = match tokio::runtime::Builder::new_current_thread().enable_all().build() {
        Ok(runtime) => runtime,
        Err(error) => return failed("machine", format!("No page can be prerendered on this machine: {error}.")),
    };
    let drawn = match runtime.block_on(draw::draw(app, order)) {
        Ok(drawn) => drawn,
        Err(problem) => return Outcome::Skipped(vec![order.reason("never_at_rest", &problem)]),
    };
    let asked = answers::take();
    let page_document = document::take();
    let mut problems = checks::problems(&drawn, order, &asked, &page_document, &stand_ins::noted());
    let code = PageCode::of(&drawn.dom);
    if code.is_none() {
        problems.push(order.reason("incomplete", "a part of it was not there when it came to rest"));
    }
    let (Some(code), true) = (code, problems.is_empty()) else {
        return Outcome::Skipped(problems);
    };

    let content = form_fields::filled(&dioxus_ssr::pre_render(&drawn.dom));
    let written = page_html::read(&content).map_err(|problem| ("html", problem)).and_then(|page| {
        let block = (!asked.answers.is_empty()).then(|| block_writer::write(&asked.answers, &page.places));
        let answers_bytes = block.as_ref().map_or(0, String::len);
        let page = Page { document: &page_document, mark: code.to_string(), content: &content, block };
        let written = index_html.with_page(&page).map_err(|problem| ("html", problem))?;
        proof::prove(&written, code.nodes, &asked.answers)?;
        Ok(Prerendered { document: written.text, nodes: code.nodes, answers: asked.answers.len(), answers_bytes })
    });
    match written {
        Ok(page) if page.document.contains(NO_ASSET_ADDRESS) => failed(
            "assets",
            "No page can be prerendered: the addresses of the application's assets are not in this program. Run `dx tools assets` on \
             it after it has been compiled (without its symbols removed), and before it draws a page."
                .to_string(),
        ),
        Ok(page) => Outcome::Prerendered(page),
        Err((code, problem)) => Outcome::Skipped(vec![order.reason(code, &problem)]),
    }
}
