//! The frontend of the sample site: a fixed page, pages of articles, a page that is switched off, a
//! signed-in area, and a page that cannot be prerendered (its style attribute).

#[rustfmt::skip]
mod generated;

use codebrix_webplatform::{PlatformConfig, Sitemap, browser, configure};
use dioxus::prelude::*;

const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");

#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[sitemap(signed_in("/account"))]
#[rustfmt::skip]
enum Route {
    #[layout(Frame)]
        #[route("/")] Home {},
        #[route("/articles/:id")] Article { id: String },
        #[route("/plain")] #[pre_render(off)] Plain {},
        #[route("/styled")] Styled {},
        #[route("/account")] Account {},
        #[route("/:..segments")] NotFound { segments: Vec<String> },
}

fn main() {
    codebrix_webplatform::launch(App);
}

#[component]
fn App() -> Element {
    use_hook(|| configure(PlatformConfig::default()));
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        Router::<Route> {}
    }
}

#[component]
fn Frame() -> Element {
    let mut open = use_signal(|| false);
    rsx! {
        nav { class: "flex gap-4 p-4",
            Link { to: Route::Home {}, "Home" }
            button { id: "menu", onclick: move |_| open.toggle(), "Menu" }
            if open() {
                span { id: "opened", "The menu is open" }
            }
        }
        main { class: "p-4", Outlet::<Route> {} }
    }
}

#[component]
fn Home() -> Element {
    browser::set_title("The sample site");
    let articles = use_resource(generated::api::articles::list);
    let start = use_resource(generated::api::articles::start);
    rsx! {
        h1 { class: "text-2xl", "Articles" }
        if let Some(Ok(articles)) = &*articles.read() {
            ul {
                for article in articles {
                    li { key: "{article.id}",
                        Link { to: Route::Article { id: article.id.clone() }, "{article.title}" }
                    }
                }
            }
        } else {
            p { "Loading the articles" }
        }
        if let Some(Ok(start)) = &*start.read() {
            p { id: "start", "The backend was {start}." }
        }
    }
}

#[component]
fn Article(id: String) -> Element {
    let article = use_resource(use_reactive!(|id| async move { generated::api::articles::get(&id).await }));
    let page = match &*article.read() {
        Some(Ok(article)) => {
            browser::set_title(&article.title);
            rsx! {
                article {
                    h1 { class: "text-2xl", "{article.title}" }
                    p { "{article.text}" }
                }
            }
        }
        Some(Err(_)) => rsx! { p { "There is no such article" } },
        None => rsx! { p { "Loading the article" } },
    };
    page
}

#[component]
fn Plain() -> Element {
    rsx! { h1 { "A page that is only drawn in the browser" } }
}

#[component]
fn Styled() -> Element {
    rsx! { p { style: "color: green", "A page with a style of its own" } }
}

#[component]
fn Account() -> Element {
    rsx! { h1 { "Your account" } }
}

#[component]
fn NotFound(segments: Vec<String>) -> Element {
    rsx! {
        document::Meta { name: "robots", content: "noindex" }
        h1 { "There is no page here" }
        p { "{segments.join(\"/\")}" }
    }
}
