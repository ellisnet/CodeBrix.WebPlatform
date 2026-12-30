//! The renderer as the frontend build runs it: a program of its own for each page, with an order in
//! its arguments, a backend that answers over HTTP, and a report. The program is this test program,
//! started again for the test `the_program` alone.

use std::ffi::OsString;
use std::io::{Read, Write};
use std::net::TcpListener;
use std::path::{Path, PathBuf};
use std::process::{Command, Output};
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::OnceLock;

use serde_json::Value;

use self::application::{app, app_that_is_not_set_up};
use super::index_html::tests::AS_BUILT;

mod application;

// ---- The program, and who starts it --------------------------------------------------------------

/// The program's arguments, one a line, when this test program is started as the renderer.
const ORDER: &str = "CODEBRIX_TEST_RENDERER_ORDER";
const NOT_SET_UP: &str = "CODEBRIX_TEST_RENDERER_NOT_SET_UP";

/// Not a test when it is run with the others.
#[test]
fn the_program() {
    let Ok(order) = std::env::var(ORDER) else {
        return;
    };
    println!("the application prints {{\"outcome\":\"what it likes\"}}");
    let app = if std::env::var_os(NOT_SET_UP).is_some() { app_that_is_not_set_up } else { app };
    super::carry_out(app, order.lines().map(OsString::from));
}

const TREES: &str = "[{\"id\":1,\"name\":\"The fig tree by the gate\",\"picture\":\"A \\u003Cdrawing\\u003E of the fig tree\"},\n \
                      {\"id\":2,\"name\":\"H\\u00E9l\\u00E8ne\\u0027s pear tree\",\"picture\":\"\",\"height\":4.50}]";

/// A backend, on a port of its own.
fn backend() -> &'static str {
    static ADDRESS: OnceLock<String> = OnceLock::new();
    ADDRESS.get_or_init(|| {
        let listener = TcpListener::bind("127.0.0.1:0").expect("a port");
        let address = format!("http://{}", listener.local_addr().expect("an address"));
        std::thread::spawn(move || {
            static COUNT: AtomicUsize = AtomicUsize::new(0);
            for connection in listener.incoming() {
                let mut connection = connection.expect("a connection");
                std::thread::spawn(move || {
                    let mut request = [0; 2048];
                    let length = connection.read(&mut request).unwrap_or(0);
                    let request = String::from_utf8_lossy(&request[..length]).into_owned();
                    let (status, body) = match request.split(' ').nth(1).unwrap_or_default() {
                        "/api/trees?tall=true" => (200, TREES.to_string()),
                        "/api/orders/7" => (200, "{\"total\":12}".to_string()),
                        "/api/count" => (200, COUNT.fetch_add(1, Ordering::SeqCst).to_string()),
                        "/api/words" => (200, "not JSON".to_string()),
                        "/api/me" => (401, String::new()),
                        "/api/slow" => {
                            std::thread::sleep(std::time::Duration::from_secs(20));
                            return;
                        }
                        _ => (404, "{\"title\":\"No such thing.\",\"status\":404,\"code\":\"not_found\"}".to_string()),
                    };
                    let _ = write!(connection, "HTTP/1.1 {status} X\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{body}", body.len());
                });
            }
        });
        address
    })
}

/// A folder for one run, removed with it.
struct Run {
    folder: PathBuf,
}

impl Run {
    fn new() -> Run {
        static NUMBER: AtomicUsize = AtomicUsize::new(0);
        let name = format!("codebrix-renderer-{}-{}", std::process::id(), NUMBER.fetch_add(1, Ordering::SeqCst));
        let folder = std::env::temp_dir().join(name);
        std::fs::create_dir_all(&folder).expect("a folder");
        std::fs::write(folder.join("index.html"), AS_BUILT).expect("a file");
        Run { folder }
    }

    fn file(&self, name: &str) -> String {
        self.folder.join(name).to_string_lossy().into_owned()
    }

    fn read(&self, name: &str) -> Option<String> {
        std::fs::read_to_string(self.folder.join(name)).ok()
    }

    fn start(&self, order: &[&str], set_up: impl FnOnce(&mut Command)) -> Output {
        let files = [("--index-html", "index.html"), ("--document", "page.html"), ("--report", "report.json")];
        let files = files.map(|(name, file)| format!("{name}\n{}", self.file(file)));
        let mut program = Command::new(std::env::current_exe().expect("this program"));
        program.args(["--exact", "prerender::renderer::tests::the_program", "--nocapture"]);
        program.env(ORDER, format!("{}\n{}", order.join("\n"), files.join("\n")));
        program.env(crate::prerender::backend::ADDRESS_VARIABLE, backend());
        set_up(&mut program);
        program.output().expect("the program runs")
    }

    fn report(&self) -> Value {
        serde_json::from_str(&self.read("report.json").expect("a report")).expect("a report is JSON")
    }
}

impl Drop for Run {
    fn drop(&mut self) {
        let _ = std::fs::remove_dir_all(&self.folder);
    }
}

/// Draws a page that is not to be published, and gives the codes and the sentences.
fn refused(order: &[&str]) -> (Vec<String>, String) {
    let run = Run::new();
    let output = run.start(order, |_| {});
    let report = run.report();
    assert_eq!((output.status.code(), &report["outcome"]), (Some(0), &Value::from("skipped")), "{report}");
    assert_eq!(run.read("page.html"), None);
    let text = |value: &Value| value.as_str().expect("a text").to_string();
    let reasons = report["reasons"].as_array().expect("reasons");
    let sentences: Vec<String> = reasons.iter().map(|reason| text(&reason["text"])).collect();
    for sentence in &sentences {
        assert!(sentence.starts_with(&format!("The page {} is not prerendered: ", order[1])) && sentence.ends_with('.'), "{sentence}");
    }
    (reasons.iter().map(|reason| text(&reason["code"])).collect(), sentences.join("\n"))
}

// ---- The tests ------------------------------------------------------------------------------------

#[test]
fn a_page_is_drawn_from_the_backends_answers_and_written_into_the_index_html() {
    let run = Run::new();
    let output = run.start(&["--page", "/", "--base-path", "/garden"], |_| {});
    let report = run.report();
    assert_eq!((output.status.code(), &report["outcome"], &report["page"]), (Some(0), &Value::from("prerendered"), &Value::from("/garden")), "{report}");
    let page = run.read("page.html").expect("the document");
    for part in [
        "<html class=\"light\" lang=\"en-GB\">",
        "<title>Trees &#38; shrubs</title>",
        "<link rel=\"stylesheet\" href=\"/assets/trees.css\"></head>",
        "<body class=\"wide\">",
        ">H\u{e9}l\u{e8}ne&#39;s pear tree<",
        " alt=\"A &#60;drawing&#62; of the fig tree\"",
        "href=\"/garden/orders/7\"",
        // Neither of the two that only a browser can answer.
        ">again true, gpu false<",
    ] {
        assert!(page.contains(part), "{part}\n{page}");
    }
    assert!(!page.contains("Loading"));
    // The words are in the page once, and each answer once, although it was asked for twice.
    let block = &page[page.find("{\"format\":1").expect("a block")..];
    let block = &block[..block.find("</script>").expect("its end")];
    assert_eq!(block.matches("\"get\":").count(), 1);
    assert!(block.contains("\"escapes\":\"X "), "{block}");
    assert_eq!(page.matches("fig tree by the gate").count(), 1);
    assert_eq!(page.matches("pear tree").count(), 1);
    assert_eq!(report["answers"], 1);
    assert_eq!(report["answersBytes"], block.len());
    assert_eq!(report["documentBytes"], page.len());
    let mark = format!("data-attach=\"{}:", report["nodes"]);
    assert!(page.contains(&mark), "{mark}");
}

#[test]
fn a_page_that_asks_for_nothing_carries_no_block() {
    let run = Run::new();
    run.start(&["--page", "/quiet"], |_| {});
    assert_eq!(run.report()["outcome"], "prerendered");
    let page = run.read("page.html").expect("the document");
    assert!(page.contains("Nothing is asked for here.") && !page.contains(crate::prerender::block::ID), "{page}");
}

#[test]
fn the_fields_of_a_page_show_their_contents_before_the_application_is_there() {
    let run = Run::new();
    run.start(&["--page", "/fields"], |_| {});
    assert_eq!(run.report()["outcome"], "prerendered", "{}", run.report());
    let page = run.read("page.html").expect("the document");
    assert_eq!(page.matches(" selected=\"\"").count(), 1, "{page}");
    let entry = &page[page.find(" selected=\"\"").expect("an entry")..];
    assert!(entry.starts_with(" selected=\"\"><!--node-id") && entry[..entry.find("</option>").expect("its end")].contains("pears"), "{page}");
    assert!(page.contains(">Many pears</textarea>") && page.contains("initial_value=\"of our own\" value=\"of our own\"/>"), "{page}");
}

#[test]
fn a_page_that_must_not_be_published_is_skipped_with_the_reason() {
    for (how, code, said) in [
        ("panic", "panic", "a drawer that is not there"),
        ("panic-in-a-task", "panic", "a task that cannot go on"),
        ("browser", "panic", "codebrix_webplatform::browser::attached() before you ask"),
        ("error", "error", "no such drawer"),
        ("error-caught", "error", "a broken part"),
        ("clock", "unknown_answer", "from codebrix_webplatform::browser::today(), codebrix_webplatform::browser::local_hour(). Draw"),
        ("style", "inline_style", "(<p style=\"width: 10px\">, <b style=\"color:style\">)"),
        ("password", "password_field", "Mark the route #[pre_render(off)]"),
        ("password-in-capitals", "password_field", "has a field for a password"),
        ("password-by-value", "password_field", "has a field for a password"),
        ("password-in-html", "password_field", "has a field for a password"),
        ("noindex", "noindex", "named robots"),
        ("moved", "moved", "went on from there to /quiet."),
        ("nesting", "html", "has a <div> inside a <p>"),
        ("textarea", "html", "in a <textarea> element"),
        ("answers", "answers_differ", "/api/count"),
    ] {
        let (codes, sentences) = refused(&["--page", &format!("/fails/{how}")]);
        assert_eq!(codes, [code], "{sentences}");
        assert!(sentences.contains(said), "{sentences}");
    }
}

#[test]
fn a_page_that_only_speaks_of_passwords_is_published() {
    let run = Run::new();
    run.start(&["--page", "/signs"], |_| {});
    assert_eq!(run.report()["outcome"], "prerendered", "{}", run.report());
    let page = run.read("page.html").expect("the document");
    assert!(page.contains("&#60;input type=&#34;password&#34;&#62;"), "{page}");
}

#[test]
fn a_page_whose_request_fails_is_skipped_with_the_request() {
    for (what, code, said) in [
        ("missing", "not_found", "/api/missing was 404 (\"No such thing.\")"),
        ("me", "request_failed", "/api/me was 401"),
        ("words", "request_failed", "/api/words is not what the application expects"),
    ] {
        let (codes, sentences) = refused(&["--page", &format!("/asks/{what}")]);
        assert_eq!(codes, [code], "{sentences}");
        assert!(sentences.contains(said), "{sentences}");
    }
    let run = Run::new();
    // A port nobody listens at.
    run.start(&["--page", "/orders/7"], |program| _ = program.env(crate::prerender::backend::ADDRESS_VARIABLE, "http://127.0.0.1:1"));
    let reason = run.report()["reasons"][0].clone();
    assert_eq!(reason["code"], "request_failed");
    assert!(reason["text"].as_str().is_some_and(|text| text.contains("/api/orders/7 got no answer")), "{reason}");
}

#[test]
fn a_page_that_does_not_come_to_rest_is_given_up() {
    let limited = |page: &str| refused(&["--page", page, "--limit-seconds", "1"]);
    for page in ["/fails/restless", "/fails/draws-itself"] {
        let (codes, sentences) = limited(page);
        assert_eq!(codes, ["never_at_rest"]);
        assert!(sentences.contains("asks to be drawn again and again"), "{sentences}");
    }
    let (codes, sentences) = limited("/asks/slow");
    assert_eq!(codes, ["never_at_rest"]);
    assert!(sentences.contains("after 1 seconds it was still waiting for the backend's answer to /api/slow"), "{sentences}");
}

#[test]
fn a_page_whose_drawing_never_returns_is_given_up() {
    let (codes, sentences) = refused(&["--page", "/fails/endless", "--limit-seconds", "1"]);
    assert_eq!(codes, ["never_at_rest"]);
    assert!(sentences.contains("does not return from drawing it"), "{sentences}");
}

#[test]
fn an_application_that_is_not_set_up_cannot_be_attached() {
    let run = Run::new();
    run.start(&["--page", "/"], |program| _ = program.env(NOT_SET_UP, "1"));
    let reason = run.report()["reasons"][0].clone();
    assert_eq!(reason["code"], "not_set_up");
    assert!(reason["text"].as_str().is_some_and(|text| text.contains("configure_platform")), "{reason}");
}

#[test]
fn what_would_fail_for_every_page_is_said_once_and_differently() {
    let failed = |change: &dyn Fn(&Path), order: &[&str], set_up: fn(&mut Command)| {
        let run = Run::new();
        // A report of an earlier run.
        std::fs::write(run.folder.join("report.json"), "{\"outcome\":\"prerendered\"}").expect("a file");
        change(&run.folder);
        let output = run.start(order, set_up);
        let report = run.report();
        assert_eq!((output.status.code(), &report["outcome"]), (Some(0), &Value::from("failed")), "{report}");
        (report["reasons"][0]["code"].as_str().unwrap().to_string(), report["reasons"][0]["text"].as_str().unwrap().to_string())
    };
    let page = ["--page", "/quiet"];
    let index = |text: &'static str| move |folder: &Path| std::fs::write(folder.join("index.html"), text).expect("a file");
    let (code, text) = failed(&index("<html>"), &page, |_| {});
    assert!(code == "index_html" && text.contains("index.html: it has no </head>"), "{text}");
    let (code, text) = failed(&|folder| std::fs::remove_file(folder.join("index.html")).unwrap(), &page, |_| {});
    assert!(code == "index_html" && text.contains("cannot be read"), "{text}");
    let (code, text) = failed(&|folder| std::fs::create_dir(folder.join("page.html")).unwrap(), &page, |_| {});
    assert!(code == "document" && text.contains("cannot be written"), "{text}");
    let (code, text) = failed(&|_| {}, &["--page", "/fails/asset"], |_| {});
    assert!(code == "assets" && text.contains("dx tools assets"), "{text}");
    let (code, text) = failed(&|_| {}, &page, |program| _ = program.env_remove(crate::prerender::backend::ADDRESS_VARIABLE));
    assert!(code == "backend_address" && text.contains("set the environment variable"), "{text}");
}

#[test]
fn an_order_that_cannot_be_read_gets_no_report() {
    let run = Run::new();
    let output = run.start(&["--page", "quiet"], |_| {});
    assert_eq!(output.status.code(), Some(2));
    assert_eq!(run.read("report.json"), None);
    assert!(String::from_utf8_lossy(&output.stderr).contains("an address begins with a slash"));
}
