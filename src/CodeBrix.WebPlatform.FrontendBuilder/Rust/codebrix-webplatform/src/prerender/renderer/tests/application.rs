//! An application whose pages do, one each, what a page may and may not do while it is drawn.

// The router's own derive writes code after a parse that cannot fail (a segment that is a text).
#![allow(unreachable_code)]

use dioxus::prelude::*;
use serde_json::Value;

use crate::api::{client, ApiError, Auth, Method};
use crate::{browser, PlatformConfig};

#[derive(Clone, Debug, PartialEq, Routable)]
enum Route {
    #[route("/")]
    Home {},
    #[route("/orders/:number")]
    Order { number: u32 },
    #[route("/quiet")]
    Quiet {},
    #[route("/fields")]
    Fields {},
    #[route("/signs")]
    Signs {},
    #[route("/fails/:how")]
    Fails { how: String },
    #[route("/asks/:what")]
    Asks { what: String },
    #[route("/:..rest")]
    NotFound { rest: Vec<String> },
}

pub(super) fn app() -> Element {
    use_hook(|| crate::configure(PlatformConfig::default()));
    rsx! { Router::<Route> {} }
}

pub(super) fn app_that_is_not_set_up() -> Element {
    rsx! { p { "A page" } }
}

fn use_answer(address: String) -> Option<Result<Value, ApiError>> {
    let answer = use_resource(move || {
        let address = address.clone();
        async move { client::send_json::<Value>(Method::GET, &address, None, Auth::Public).await }
    });
    let answer = answer.read().clone();
    answer
}

#[component]
fn Home() -> Element {
    browser::set_title("Trees & shrubs");
    browser::set_document_classes("light", "wide");
    let trees = use_answer("/api/trees?tall=true".to_string());
    // Asked by another part of the page as well.
    let again = use_answer("/api/trees?tall=true".to_string());
    let gpu = use_resource(browser::has_webgpu_adapter);
    rsx! {
        dioxus_document::Link { rel: "stylesheet", href: "/assets/trees.css" }
        h1 { "Trees" }
        match trees {
            Some(Ok(trees)) => rsx! {
                for tree in trees.as_array().cloned().unwrap_or_default() {
                    article { key: "{tree[\"id\"]}",
                        h2 { "{tree[\"name\"].as_str().unwrap_or_default()}" }
                        img { src: "/pictures/{tree[\"id\"]}.webp", alt: "{tree[\"picture\"].as_str().unwrap_or_default()}" }
                    }
                }
            },
            _ => rsx! { "Loading" },
        }
        p { "again {again.is_some()}, gpu {gpu.read().is_some()}" }
        Link { to: Route::Order { number: 7 }, "Order 7" }
    }
}

#[component]
fn Order(number: u32) -> Element {
    match use_answer(format!("/api/orders/{number}")) {
        Some(Ok(order)) => rsx! { p { "{order}" } },
        Some(Err(error)) => rsx! { p { "{error.message()}" } },
        None => rsx! { "Loading" },
    }
}

#[component]
fn Quiet() -> Element {
    rsx! { p { "Nothing is asked for here." } }
}

/// Contents that change, and contents fixed in the code.
#[component]
fn Fields() -> Element {
    let fruit = use_signal(|| "pear".to_string());
    rsx! {
        select { value: "{fruit}", for one in ["apple", "pear"] { option { value: one, "{one}s" } } }
        textarea { value: "Many {fruit}s" }
        p { input { initial_value: "of our own" } }
    }
}

/// Speaks of passwords in every way, and asks for none.
#[component]
fn Signs() -> Element {
    let kind = use_signal(|| "text".to_string());
    let example = "<input type=\"password\">";
    rsx! {
        p { "The type of the field is \"password\": type=\"password\"." }
        code { "{example}" }
        p { title: example, "data-type": "password", "Hover for an example." }
        label { r#for: "password", "Password" }
        input { id: "password", name: "password", r#type: "{kind}", placeholder: "password", autocomplete: "current-password" }
        input { r#type: "email" }
        input { value: "password" }
        button { r#type: "submit", "password" }
        div { dangerous_inner_html: "<code>&lt;input type=\"password\"&gt;</code>" }
    }
}

#[component]
fn NotFound(rest: Vec<String>) -> Element {
    rsx! { "There is no {rest:?}." }
}

#[component]
fn Asks(what: String) -> Element {
    let answer = use_answer(format!("/api/{what}"));
    rsx! { "{answer.is_some()}" }
}

#[component]
fn Fails(how: String) -> Element {
    match how.as_str() {
        "panic" => panic!("a drawer that is not there"),
        "panic-in-a-task" => {
            use_future(|| async { panic!("a task that cannot go on") });
        }
        "browser" => {
            let hour = js_sys::Date::new_0().get_hours();
            return rsx! { "{hour}" };
        }
        "error" => return Err(anyhow_error("no such drawer")),
        "error-caught" => {
            return rsx! {
                ErrorBoundary { handle_error: |_| rsx! { "Something went wrong here." }, Broken {} }
            }
        }
        "restless" => {
            let mut turns = use_signal(|| 0);
            use_future(move || async move {
                loop {
                    turns += 1;
                    tokio::time::sleep(std::time::Duration::from_millis(1)).await;
                }
            });
            return rsx! { "{turns}" };
        }
        "endless" => loop {
            std::thread::yield_now();
        },
        "draws-itself" => {
            // Its answer has to arrive all the same.
            let _ = use_answer("/api/orders/7".to_string());
            let mut turns = use_signal(|| 0);
            let turn = turns();
            turns.set(turn + 1);
            return rsx! { "{turns}" };
        }
        "clock" => return rsx! { "{browser::today()} {browser::local_hour()}" },
        "style" => return rsx! { p { width: "10px", "narrow" } b { style: "color:{how}", "coloured" } i { style: None::<String>, "plain" } },
        "password" => return rsx! { form { input { name: "user" } label { "Password" input { name: "key", r#type: "password" } } } },
        "password-in-capitals" => return rsx! { input { r#type: "PASSWORD" } },
        "password-by-value" => {
            let kind = use_signal(|| "Password".to_string());
            return rsx! { Panel { for _ in 0..1 { input { r#type: "{kind}" } } } };
        }
        "password-in-html" => return rsx! { div { dangerous_inner_html: "<form><input type=\"password\" name=\"key\"></form>" } },
        "noindex" => return rsx! { dioxus_document::Meta { name: "robots", content: "noindex" } "Not found" },
        "moved" => {
            navigator().replace(Route::Quiet {});
        }
        // What an asset's address is before dx has filled it in.
        "asset" => return rsx! { img { src: "/assets/{super::super::NO_ASSET_ADDRESS}. If you see this error" } },
        "nesting" => return rsx! { p { div { "a block in a paragraph" } } },
        "textarea" => return rsx! { textarea { "{how}" } },
        "answers" => {
            // One after the other: the counter has gone on.
            use_resource(|| async {
                for _ in 0..2 {
                    let _ = client::send_json::<Value>(Method::GET, "/api/count", None, Auth::Public).await;
                }
            });
        }
        _ => {}
    }
    rsx! { "{how}" }
}

fn anyhow_error(text: &'static str) -> RenderError {
    dioxus::dioxus_core::anyhow!(text).into()
}

#[component]
fn Panel(children: Element) -> Element {
    rsx! { section { {children} } }
}

#[component]
fn Broken() -> Element {
    Err(anyhow_error("a broken part"))
}
