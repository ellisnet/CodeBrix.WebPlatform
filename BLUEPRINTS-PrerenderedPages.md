# CodeBrix.WebPlatform Blueprints: Prerendered pages

These recipes cover pages whose text is already in the HTML the server sends.
A CodeBrix.WebPlatform application is a C#/.NET backend and one or more
frontends written in Rust and compiled to WebAssembly, with as little
JavaScript as possible and no Node.js. Without prerendering, every address of
such a frontend is answered with the same nearly empty page, and the text
appears when the WebAssembly has been loaded and has asked the backend for it.
A search engine that does not run the application sees nothing.

With prerendering switched on, a release build draws each public page once, on
the machine that builds the site, with the application's own components and the
answers of its own backend, and writes it as an HTML document. The backend
sends that document for the page's address. In the browser the application
starts as always, draws the same page in its own memory and is then attached
to the elements that are already on screen. Nothing is drawn twice, no browser
is needed on the build machine, no code runs on the server for it, and every
visitor and every crawler is sent the same document.

That works on one condition, and most of these recipes are about it: THE PAGE
THE APPLICATION DRAWS BEFORE IT IS ATTACHED MUST BE THE PAGE THE BUILD MACHINE
DREW. The build machine does not know how wide the window is, what time it is
for the visitor, whether the browser has WebGPU or who is signed in, so a page
leaves those questions open until the application is attached. The shared
crate's helpers do that by themselves. Reach for this file when a site lives
from being found and read, when you make an existing application ready for
prerendering, or when a build or a browser says that a page was not
prerendered or was drawn afresh in place.

Blocks introduced by `// Pattern` (`# Pattern`, `<!-- Pattern -->` in other
kinds of file) show a technique no application in this repository
demonstrates; they are illustrative and name no source file. In a file or a
report a build writes, that line is this document's and not the file's.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Prerender the public pages of an application](#prerender-the-public-pages-of-an-application)
- [Start the frontend so that the build machine can run it](#start-the-frontend-so-that-the-build-machine-can-run-it)
- [Leave one page or an area out of prerendering](#leave-one-page-or-an-area-out-of-prerendering)
- [Leave open what only the visitor's browser knows](#leave-open-what-only-the-visitors-browser-knows)
- [Ask the browser something of your own after the attach](#ask-the-browser-something-of-your-own-after-the-attach)
- [Read a visitor's kept setting after the attach](#read-a-visitors-kept-setting-after-the-attach)
- [Hold the place of what depends on the visitor's day](#hold-the-place-of-what-depends-on-the-visitors-day)
- [Make the ids of a drawing from its content](#make-the-ids-of-a-drawing-from-its-content)
- [Show who is signed in on a public page](#show-who-is-signed-in-on-a-public-page)
- [Load the page's text through the generated client](#load-the-pages-text-through-the-generated-client)
- [Set the title, the classes and the head elements](#set-the-title-the-classes-and-the-head-elements)
- [Keep browser-only code out of the build machine's program](#keep-browser-only-code-out-of-the-build-machines-program)
- [Give a WebGPU area its words and its space](#give-a-webgpu-area-its-words-and-its-space)
- [Replace inline styles with classes](#replace-inline-styles-with-classes)
- [Write HTML that a browser reads as you wrote it](#write-html-that-a-browser-reads-as-you-wrote-it)
- [Mark not-found pages with noindex](#mark-not-found-pages-with-noindex)
- [Start the backend quietly for the build](#start-the-backend-quietly-for-the-build)
- [Give the backend its settings while the site is built](#give-the-backend-its-settings-while-the-site-is-built)
- [Slow the drawing down for a backend that cannot follow](#slow-the-drawing-down-for-a-backend-that-cannot-follow)
- [Prerender a site with very many pages](#prerender-a-site-with-very-many-pages)
- [Read why a page was not prerendered](#read-why-a-page-was-not-prerendered)
- [Know what stops a build with prerendered pages](#know-what-stops-a-build-with-prerendered-pages)
- [Fail the build when a page is skipped](#fail-the-build-when-a-page-is-skipped)
- [Know what a visitor gets with a prerendered page](#know-what-a-visitor-gets-with-a-prerendered-page)
- [Find out why a page was drawn afresh in place](#find-out-why-a-page-was-drawn-afresh-in-place)
- [Answer unknown addresses with a real 404](#answer-unknown-addresses-with-a-real-404)
- [Keep a prerendered page light](#keep-a-prerendered-page-light)
- [Test that the application attaches to every prerendered page](#test-that-the-application-attaches-to-every-prerendered-page)
- [Look at one page as a crawler gets it](#look-at-one-page-as-a-crawler-gets-it)
- [Check the not-known state in a native test](#check-the-not-known-state-in-a-native-test)

## Related blueprints

- [BLUEPRINTS-RobotsAndSitemap.md](BLUEPRINTS-RobotsAndSitemap.md) - the derive and the markings on the route enum, and the backend's page class, which prerendering uses too
- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - the frontend's main.rs and the backend's Program these recipes change
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - the catch-all route and the not-found pages
- [BLUEPRINTS-BrowserInterop.md](BLUEPRINTS-BrowserInterop.md) - asking the browser directly from Rust, which has to wait for the attach on these pages
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - loading a page's data through the generated client
- [BLUEPRINTS-GpuInContentPages.md](BLUEPRINTS-GpuInContentPages.md) - WebGPU pictures in pages that are mostly text
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - the release build these steps are a part of, and its sizes
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Switching it on

### Prerender the public pages of an application

**When you want this.** The site's pages are mostly text, and that text should
be in the page a search engine, a link preview or an impatient visitor gets.

**The shape.** `PreRender` on `PlatformFrontendOptions` for every application
of the build, or on one `FrontendApplicationOptions`. The pages are the public
ones of the route enum, and for a route with a dynamic segment those the
backend's page class returns: the same derive, markings and class as for the
sitemap, though neither `Sitemap` nor `BaseUrl` has to be set for it. It acts
in release builds into a backend project folder only.

**Code.**

```csharp
// Pattern
var options = new PlatformFrontendOptions
{
    BackendProjectPath = "backend/Journal.Api/Journal.Api.csproj",
    RobotsTxt = true,
    Sitemap = true,
    BaseUrl = "https://www.example.com/",
    Output = Console.Out,
};
options.Applications.Add(new FrontendApplicationOptions
    { FrontendDirectory = "frontends/site", PreRender = true });
options.Applications.Add(new FrontendApplicationOptions
    { Name = "orders", FrontendDirectory = "frontends/orders", Sitemap = false });
```

What the release build then does for the site, one step after the other: dx
builds the frontend for the browser; cargo compiles it a second time, for the
build machine; the build starts the backend it has just built, draws each page
in a process of its own, several at once, and stops the backend; and it writes
the documents into `frontend-built/`, with `.br` and `.gz` copies.

**Watch for.**
- The machine needs nothing more than before: no browser, no extra tool.
- What the backend needs to answer the public pages - its database, another
  service - must be running and reachable while the site is built.
- A site with one application may set `WebPlatformPreRender` in the build
  program's project file instead (see "Set the settings in the build program's
  project file" in BLUEPRINTS-RobotsAndSitemap.md).
- Without a backend project folder there is no place for the documents, and
  the build says that nothing is prerendered.
- Pages that need a signed-in visitor are never prerendered.

**See also.** "Start the frontend so that the build machine can run it";
"Mark the routes and read what the build writes" in
BLUEPRINTS-RobotsAndSitemap.md; AGENT-README.txt, PRERENDERED PAGES.

### Start the frontend so that the build machine can run it

**When you want this.** The build says that the application "does not start
through the platform", or you are writing a new `main.rs`.

**The shape.** `main` ends in `codebrix_webplatform::launch(App)`. In a browser
that is `dioxus::launch(App)` and nothing else. In the program the build makes
for its own machine, the same line draws the one page it is asked for, writes
it and ends the program. The route enum derives `Sitemap`, and the root
component makes the one set-up call on its first draw.

**Code.**

```rust
// Pattern
use codebrix_webplatform::browser;
use dioxus::prelude::*;

fn main() {
    browser::capture_opened_query();
    codebrix_webplatform::launch(App);
}

#[component]
fn App() -> Element {
    use_hook(|| generated::configure_platform(session::update_user, session::session_ended));
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        Router::<Route> {}
    }
}
```

```toml
# Pattern
[dependencies]
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
```

**Watch for.**
- What `main` does before the last line runs on the build machine too. The
  helpers of `codebrix_webplatform::browser` do nothing there. Anything else
  that needs a browser goes behind `#[cfg(target_arch = "wasm32")]`. A panic
  hook that writes to the console may stay.
- `launch` takes the root component only. An application that gave Dioxus's
  `LaunchBuilder` contexts provides them in the root component
  (`use_context_provider`).
- The application draws into `<div id="main"></div>`. In a frontend with an
  `index.html` of its own that element must be there and be EMPTY: a loading
  text in it is where the page goes.
- An application that is not prerendered may start with either line.

**See also.** "Start each frontend from a small main.rs" in
BLUEPRINTS-AppStructureAndStartup.md.

### Leave one page or an area out of prerendering

**When you want this.** A page is mostly a game, a tool or a large drawing:
its HTML would be heavy and would tell a reader nothing.

**The shape.** `#[pre_render(off)]` on the route, or
`#[pre_render(off("/lab"))]` on the enum for everything at and below an
address. The sitemap and `robots.txt` do not change; the page is served as it
would be without prerendering.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[pre_render(off("/lab"))]
#[rustfmt::skip]
enum Route {
    #[route("/")]
    Home {},
    #[route("/map-room")]
    #[pre_render(off)]
    MapRoom {},
    #[route("/lab")]
    Lab {},
    #[route("/lab/:experiment")]
    Experiment { experiment: String },
}
```

**Watch for.** Pages in a signed-in area and pages marked `disallow` are never
prerendered and need no second marking. A page marked `leave_out` is. A page
with a password field, such as a sign-in page, is never published: mark its
route `#[pre_render(off)]`, or the build reports it each time.

The marking leaves out the PAGE and not its code: the whole application is
compiled for the build machine all the same. When a marked page does not compile
there, no page of the application can be prerendered (see "Keep browser-only code
out of the build machine's program").

## Drawing the same page on both machines

### Leave open what only the visitor's browser knows

**When you want this.** A component asks for the date, the hour, the site's
address or a timer, and its page is prerendered.

**The shape.** Before the application is attached, each helper of
`codebrix_webplatform::browser` behaves on the build machine and in the browser
alike. Some wait, some say "not known", and a component that was told "not
known" while it was drawn is drawn again by itself, with the answer, once the
application is attached.

| Helper | Before the attach |
|---|---|
| `sleep_ms`, `has_webgpu_adapter` | wait; on the build machine they never go on |
| `today_if_known`, `local_hour_if_known` | `None` |
| `origin`, `local_time` | an empty text |
| `today`, `local_hour` | cannot say "not known": a page that asks one while it is drawn is not prerendered. Use the `_if_known` form |
| `set_title`, `set_document_classes` | kept: written into the prerendered page, and in the browser set at the attach |
| `opened_query`, `opened_query_value` | the query, as always; on the build machine there is none |

**Code.**

```rust
// Pattern
#[component]
fn Greeting() -> Element {
    let greeting = match browser::local_hour_if_known() {
        Some(0..12) => "Good morning",
        Some(12..18) => "Good afternoon",
        Some(_) => "Good evening",
        None => "Welcome",
    };
    rsx! {
        h1 { class: "text-2xl font-semibold", "{greeting}" }
        if let Some(today) = browser::today_if_known() {
            p { class: "text-sm", "{today.format_medium()}" }
        }
    }
}
```

**Watch for.**
- Choose the "not known" state so that it is true for everybody and good to
  read: it is what a search engine reads. "Welcome", not "Loading".
- Ask in the component's body, in a memo, an effect or a resource. A value that
  is only kept - `use_hook(browser::today_if_known)`, or read once in a spawned
  task - stays "not known". On a page that is never prerendered
  `use_hook(browser::today)` is as good as ever.
- A page opened with a query is sent the document of its address without the
  query. If it draws something else for the query, it is drawn afresh in place.
  When the query only marks something on the page - a line of a text, a word
  that was searched for - ask for it once `browser::attaching()` is false: then
  the application is attached to the page as it arrived, and the mark follows.
- On any other page nothing is ever being attached, and the helpers answer at
  once.

### Ask the browser something of your own after the attach

**When you want this.** A page shows a map beside the text in a wide window and
a list in a narrow one, or reads a preference from the browser's storage.

**The shape.** Code that asks the browser itself, through web-sys, waits for
`browser::attached()`. It returns once the application is attached, at once on
a page that did not arrive prerendered, and never on the build machine, so what
stands after it does not run there. Code that cannot wait asks
`browser::attaching()`; the component is then drawn again after the attach.

**Code.**

```rust
// Pattern
/// Reached in a browser only: nothing calls it before the attach.
fn window_is_wide() -> bool {
    web_sys::window()
        .and_then(|window| window.match_media("(min-width: 64rem)").ok().flatten())
        .is_some_and(|query| query.matches())
}

#[component]
fn Places() -> Element {
    let wide = use_resource(|| async {
        browser::attached().await;
        window_is_wide()
    });
    rsx! {
        PlaceList {}
        if wide() == Some(true) {
            PlaceMap {}
        }
    }
}
```

The same question without a task:

```rust
// Pattern
#[component]
fn Places() -> Element {
    let wide = (!browser::attaching()).then(window_is_wide);
    rsx! {
        PlaceList {}
        if wide == Some(true) {
            PlaceMap {}
        }
    }
}
```

**Watch for.**
- Prefer a CSS media query where one will do: the stylesheet is right from the
  first paint, and the page's elements are the same for everybody.
- `web_sys::window()` panics on the build machine. A page that calls it while
  it is drawn is not prerendered, and the report names the panic. An
  application with many such calls gets rid of the panic in one place, with the
  helper below. WHEN a component may ask stays the question of this recipe.
- Less motion is a media query too (`prefers-reduced-motion`): ask it in the
  stylesheet, or after the attach.
- An effect (`use_effect`) and a spawned task run on the build machine as well;
  let them wait too. A timer or a loop that runs for ever must begin with
  `browser::attached().await`, or the page never comes to rest.
- A random number is an answer of one machine too. Draw it after the attach.
- A piece of code or a file the page's text does not need - the engine behind a
  picture, a font, a sound - is asked for after `browser::attached().await`. The
  attach waits for every piece and every request that is under way, so what is
  asked for earlier keeps the page's buttons waiting.

```rust
// Pattern
/// The browser's window; none on the build machine, where asking for it panics.
pub fn window() -> Option<web_sys::Window> {
    if cfg!(target_arch = "wasm32") { web_sys::window() } else { None }
}
```

### Read a visitor's kept setting after the attach

**When you want this.** The size of the text, a quality or an opened panel is
kept in the browser's storage, and the page starts with it. The build machine
has no such storage, and every visitor is sent the same document.

**The shape.** The signal starts with the default everybody gets. A task waits
for the attach, reads what is kept and sets the signal. From then on the signal
is the setting, and the visitor's own changes go into it as always.

**Code.**

```rust
// Pattern
#[component]
fn Reader() -> Element {
    let mut text_size = use_signal(TextSize::default);
    use_future(move || async move {
        browser::attached().await;
        if let Some(kept) = storage::read_text_size() {
            text_size.set(kept);
        }
    });
    rsx! {
        article { class: text_size().class(), StoryText {} }
        button { onclick: move |_| text_size.set(TextSize::Large), "Larger" }
    }
}
```

**Watch for.**
- `use_signal(storage::read_text_size)` is how one writes it on any other page.
  Here it has the page drawn afresh in place for every visitor who has changed
  the setting, and not for the developer who has not: try the page with a value
  in the storage.
- On a page that did not arrive prerendered `attached()` goes on at once, so the
  same component serves both.
- The page changes a moment after it can be read. Keep settings that move the
  whole page few.

### Hold the place of what depends on the visitor's day

**When you want this.** A page lists the evenings of the week that begins today,
or marks today's opening hours. The build machine knows neither the visitor's
day nor the day on which the page is read.

**The shape.** Everything that is the same every day is drawn from the start:
the heading, the table's caption, its columns, and as many rows as there will
be. What is in the rows follows when `today_if_known` has an answer. A search
engine reads what the table is about, the page is prerendered and attached to,
and nothing below the table moves when the rows are filled.

**Code.**

```rust
// Pattern
#[component]
fn EveningSky() -> Element {
    let today = browser::today_if_known();
    rsx! {
        table { "aria-busy": today.is_none(),
            caption { "The next seven evenings" }
            tbody {
                for day in 0..7 {
                    tr { key: "{day}", class: "h-12",
                        th { scope: "row",
                            if let Some(today) = today {
                                "{today.add_days(day).format_medium()}"
                            }
                        }
                    }
                }
            }
        }
    }
}
```

**Watch for.** With `browser::today()` in its place the page is skipped, and the
report says `unknown_answer`. The backend's clock is no way round it: its answer
would be the day of the build, in every visitor's page until the next build.

### Make the ids of a drawing from its content

**When you want this.** A page has several drawings with a pattern, a gradient or
a clip path, and each needs an `id` no other drawing on the page has.

**The shape.** The id is made from what is drawn: the slug, the number of the
room, the place in the list. A counter that goes up with each drawing gives them
numbers in the order in which they are drawn; and when each drawing waits for an
answer of its own, that is the order in which the answers arrive. On the build
machine they arrive as the network brings them, in the browser the page itself
gives them, and the numbers are others.

**Code.**

```rust
// Pattern
#[component]
fn FloorPlan(slug: String) -> Element {
    let plan = use_resource(use_reactive!(|slug| async move { generated::api::plans::get(&slug).await }));
    let hatch = format!("hatch-{slug}");     // not: "hatch-{NEXT.fetch_add(1, Ordering::Relaxed)}"
    match &*plan.read() {
        Some(Ok(plan)) => rsx! {
            svg { view_box: "0 0 100 60",
                defs { pattern { id: "{hatch}", width: "4", height: "4", path { d: "M0 4L4 0" } } }
                path { d: "{plan.walls}", fill: "url(#{hatch})" }
            }
        },
        _ => rsx! { LoadingMark {} },
    }
}
```

**Watch for.**
- The same holds for every number, label or `aria-describedby` that is handed
  out in the order of drawing, also by a crate you use.
- Where nothing in the content is unique, let the component that draws the list
  hand each drawing its place as a property.
- Such a page is prerendered without a word: the build machine sees nothing
  wrong. The browser draws it afresh in place, after one build and perhaps not
  after the next, by the order in which the build's answers came. See "Test that
  the application attaches to every prerendered page".

### Show who is signed in on a public page

**When you want this.** The frame of every page says "Sign in" or the visitor's
name.

**The shape.** The prerendered page is everybody's, so it shows the state of
nobody signed in. A request that needs sign-in waits for the attach by itself
and is never sent from the build machine. A PUBLIC endpoint that tells who is
signed in looks like content to the platform, so the component waits before it
asks.

**Code.**

```rust
// Pattern
#[component]
fn VisitorName() -> Element {
    let visitor = use_resource(|| async {
        browser::attached().await;
        generated::api::visitors::current().await
    });
    let visitor = visitor.read();
    rsx! {
        if let Some(Ok(visitor)) = &*visitor {
            span { "Signed in as {visitor.name}" }
        } else {
            Link { to: Route::SignIn { next: String::new() }, "Sign in" }
        }
    }
}
```

**Watch for.**
- Without the wait the build machine's answer ("nobody") would be written into
  the page, and handed to every visitor's application as the answer.
- Requests that change something (POST, PUT, PATCH, DELETE), session refreshes
  and hub connections wait as well. Text that comes from a POST is therefore
  not in a prerendered page: offer it through a GET.

### Load the page's text through the generated client

**When you want this.** A page shows an article, a list or an opening-hours
table from the backend, and that text is what should be in the HTML.

**The shape.** Nothing special: the page loads its data as every page does. On
the build machine the client asks the backend the build has started, and the
page is finished when no request is under way and nothing asks to be drawn. In
the browser the answers come out of the page itself: each public GET that the
page was drawn from is answered without a request until the application is
attached. From then on every call goes to the backend.

**Code.**

```rust
// Pattern
#[component]
fn Article(slug: String) -> Element {
    let article = use_resource(use_reactive!(|slug| async move { generated::api::articles::get(&slug).await }));
    match &*article.read() {
        Some(Ok(article)) => {
            browser::set_title(&article.title);
            rsx! {
                article {
                    h1 { "{article.title}" }
                    p { "{article.text}" }
                }
            }
        }
        Some(Err(error)) if error.is_not_found() => rsx! {
            NotFound { segments: vec!["articles".to_string(), slug.clone()] }
        },
        Some(Err(error)) => rsx! { p { role: "alert", "{error.message()}" } },
        None => rsx! { LoadingMark {} },
    }
}
```

**Watch for.**
- A page whose public request fails is not prerendered: a document with an
  error in it would be read by search engines for weeks.
- That holds for every PART of the page. An endpoint that answers 404 because
  there is nothing to show beside the text - no drawing of this room, no related
  articles - keeps the whole page out (`not_found`), also when the component
  draws nothing in that case. "There is none" is an ordinary answer: send 200,
  with a member that may be absent (`[WireOptional]`) or an empty list, and keep
  the 404 for an address that has no page.
- One address asked twice must be answered the same both times. An endpoint
  that answers with the time or a random pick makes its page unfit.
- A file (`<name>_bytes`, `_stream`, `_range`) is not carried in the page. The
  browser asks for it, and the attach waits for the answer.
- While it is drawn, a page can fetch from `/api` and from the files of
  `wwwroot/`, and not a file of its own built site (`/assets/...`).

**See also.** "Keep a prerendered page light".

### Set the title, the classes and the head elements

**When you want this.** The tab's title, the background of `<body>` and a
description for search engines should be right in the HTML that arrives.

**The shape.** The title goes through `browser::set_title`, the classes of
`<html>` and `<body>` through `browser::set_document_classes`, and head
elements through Dioxus's `document::Meta`, `document::Link` and
`document::Stylesheet`. All of them are written into the document.

**Code.**

```rust
// Pattern
#[component]
fn Frame() -> Element {
    browser::set_document_classes("h-full scroll-smooth", "h-full bg-white text-slate-900");
    rsx! {
        SiteHeader {}
        main { Outlet::<Route> {} }
    }
}

#[component]
fn About() -> Element {
    browser::set_title("About the museum");
    rsx! {
        document::Meta { name: "description", content: "Where the museum is, when it is open, and who looks after it." }
        h1 { "About the museum" }
    }
}
```

**Watch for.**
- Classes set through web-sys (`set_class_name`) are not in the prerendered
  page: the build machine has no `<body>` to set them on.
- `set_document_classes` puts its two texts in place of all classes the two
  elements have.
- Do not set the title with Dioxus's `document::Title`: in the browser the
  Content-Security-Policy refuses the script it runs.

### Keep browser-only code out of the build machine's program

**When you want this.** The build says that the application "compiles for the
browser, but not for this machine".

**The shape.** The frontend is compiled twice, so every module and crate in it -
those of pages marked `#[pre_render(off)]` too - must compile for the build
machine, or be left out there. Code that only calls
web-sys compiles as it is; it must just not RUN before the attach. A crate that
exists for WebAssembly alone goes under the browser's target in `Cargo.toml`,
and the module that uses it gets a stand-in that draws what a visitor sees at
first.

**Code.**

```toml
# Pattern
[target.'cfg(target_arch = "wasm32")'.dependencies]
page-turner = { path = "../crates/page-turner" }
```

```rust
// Pattern
#[cfg(target_arch = "wasm32")]
#[component]
fn PageTurner(book: String) -> Element {
    rsx! { page_turner::Reader { book } }
}

/// On the machine that draws the prerendered page: the frame the reader appears in.
#[cfg(not(target_arch = "wasm32"))]
#[component]
fn PageTurner(book: String) -> Element {
    let _ = book;
    rsx! { div { class: "aspect-video w-full" } }
}
```

**Watch for.**
- The browser's version must draw the SAME elements as the stand-in until the
  application is attached. Here the reader itself has to begin with that empty
  frame.
- `cargo check` in the frontend folder compiles for the machine it runs on, so
  it shows such errors long before a release build.
- One unguarded use of such a crate, on whatever page, keeps EVERY page of the
  application from being prerendered, because the program does not compile.

THE FAMILY'S ADD-INS NEED NONE OF THIS. The WebGpu, Audio, GameEngine and Plotter
add-ins compile for the build machine. The application names their canvases,
their hosts and the audio engine as on any page, with no `cfg` and no stand-in:

- A canvas - a WebGPU boundary, a game's `GameCanvas`, a plot's `PlotCanvas` -
  draws its waiting state: its `pending` element, or nothing (next recipe). It
  starts once the application is attached.
- A `GameHost` or an `AudioEngine` may be made in the first draw (`use_hook`).
  On the build machine the audio engine reports what it reports in a browser
  before the visitor's first action, so a page may show its status at once. Its
  clock and its sample rate differ from machine to machine: show those after the
  attach.
- The loaders of these add-ins wait for the attach by themselves. What the
  application fetches itself, and sets on the page from it, still awaits
  `browser::attached()`.

The AGENT-READMEs of Audio, GameEngine and Plotter say under PRERENDERED PAGES
what their names do before the attach.

**See also.** "Give a WebGPU area its words and its space"; "Ask the browser
something of your own after the attach".

### Give a WebGPU area its words and its space

**When you want this.** A page has a picture, a game or a plot drawn with
WebGPU, and in the prerendered page there would be a hole where it stands.

**The shape.** `WebGpuBoundary` of the WebGpu add-in takes `pending`, what
stands in the area while the browser has not answered whether WebGPU is there.
That is the state the build machine draws, so it is what a search engine reads
and what holds the area's space. The boundary asks the browser only once the
application is attached, so the application is attached to the page as it
arrived, and the canvas appears afterwards. `WebGpuPending` is a ready-made
notice for the area. The WebGpu repository's AGENT-README documents both, with
the texts, under WHILE THE BROWSER HAS NOT ANSWERED.

**Code.**

```rust
// Pattern
WebGpuBoundary {
    pending: rsx! {
        div { class: "aspect-video w-full",
            p { "The pyramid at dawn, seen from the river." }
            WebGpuPending { heading_class: "font-semibold", text_class: "text-sm" }
        }
    },
    fallback: |reason| rsx! {
        div { class: "aspect-video w-full", WebGpuUnavailable { reason } }
    },
    PyramidAtDawn {}
}
```

The canvases of the family's add-ins have the boundary inside, and take the same
`pending`: `GameCanvas` of the GameEngine add-in (a CardsAndDice table is drawn
by it too) and `PlotCanvas` of the Plotter add-in. The component stands in the
page as always, with no `cfg`:

```rust
// Pattern
#[component]
fn GamePage() -> Element {
    let host = use_hook(|| GameHost::new(engine_configuration(), HarbourGame::new()));
    rsx! {
        h1 { "The lamps of the harbour" }
        GameCanvas {
            host,
            canvas_class: "aspect-video w-full",
            unavailable_class: "aspect-video w-full",
            pending: rsx! {
                div { class: "aspect-video w-full",
                    p { "Light every lamp before the ships come in. For one player, with a keyboard or a gamepad." }
                    WebGpuPending {}
                }
            },
        }
    }
}
```

Without `pending` the place is empty in the HTML, and the page is attached to
just the same. The other properties, and what a host or a plot does before the
attach, are in the AGENT-READMEs of the two add-ins, PRERENDERED PAGES.

An application that asks about WebGPU itself, to choose which piece to load,
has the same three states, and `has_webgpu_adapter` waits for the attach too:

```rust
// Pattern
let has_webgpu = use_resource(browser::has_webgpu_adapter);
match has_webgpu() {
    None => rsx! { WebGpuPending { class: "aspect-video w-full" } },
    Some(true) => rsx! { PyramidPiece {} },
    Some(false) => rsx! { PyramidStill {} },
}
```

**Watch for.** Give all three states the same size through their classes, so
that nothing on the page moves when the canvas arrives: the classes of the canvas
do not size the element that waits for it. The words of `pending` go when the
canvas comes; what is to stay stands beside it. `WebGpuPending` has an id, so it
stands once in a page: a second area gets a sentence alone. A sentence of your own
about what the picture shows is worth more to a reader than the notice. An area
with a loading mark of its own keeps it: give the words the class `sr-only`
beside the mark, and search engines and screen readers have them while the page
looks as before.

**See also.** "Show the pictures only where WebGPU works" in
BLUEPRINTS-GpuInContentPages.md.

### Replace inline styles with classes

**When you want this.** The report says `inline_style`, with the element.

**The shape.** The Content-Security-Policy of a platform site refuses a `style`
attribute in HTML that arrives from the server. The same attribute set by the
running application is allowed, which is why nobody noticed it before. A page
with one is not prerendered; a class of the stylesheet says the same thing.

**Code.**

```rust
// Pattern
// Not on a prerendered page:  div { style: "width: 60%", ... }  or  div { width: "60%", ... }
rsx! {
    div { class: "h-2 rounded bg-slate-200",
        div { class: "h-2 rounded bg-emerald-500 {filled_class(share)}" }
    }
}
```

```rust
// Pattern
/// Written out in full, so that Tailwind finds the class names.
fn filled_class(share: f64) -> &'static str {
    match (share * 5.0).round() as i32 {
        0 => "w-0",
        1 => "w-1/5",
        2 => "w-2/5",
        3 => "w-3/5",
        4 => "w-4/5",
        _ => "w-full",
    }
}
```

**Watch for.** For a value with no class - a bar's exact width - draw the bar
in SVG: `width: "60"` on a `rect` is an attribute of the drawing and no style.
An empty `style` does no harm. A style that is added after the attach is fine.

**See also.** BLUEPRINTS-StylingAndTheming.md, on class names written out in
full; BLUEPRINTS-ComponentsAndForms.md, on charts drawn in markup.

### Write HTML that a browser reads as you wrote it

**When you want this.** The report says `html`: the elements stand in an order
a browser does not accept.

**The shape.** Dioxus builds elements one by one and can put a `div` into a
`p`. A browser that reads the same thing as HTML ends the paragraph first, and
has another page than the application. The build checks for it.

| Not possible in HTML | Write |
|---|---|
| a `div`, a list or a heading inside a `p` | `div` in place of the `p`, or `span` inside it |
| a link inside a link, a button inside a button, a form inside a form | the two beside each other |
| text or a `div` directly inside `table`, `tbody` or `tr` | put it into a `td`, a `th` or the `caption` |
| changing text between the tags of a `textarea` | the `value` attribute |

**Code.**

```rust
// Pattern
rsx! {
    // a card that is one link, with the second link beside it and not inside it
    article { class: "relative",
        Link { to: Route::Room { number }, class: "block p-4", h2 { "{title}" } }
        a { class: "absolute top-4 right-4", href: "{plan_address}", "Floor plan" }
    }
}
```

**Watch for.** Most of these are faults of the page anyway: keyboards and
screen readers trip over the same places.

### Mark not-found pages with noindex

**When you want this.** A route takes any id, and for an unknown one the page
says that there is nothing.

**The shape.** The component that says "not found" also asks for a robots meta
element with `noindex`. The build never prerenders a page that carries it, and
a search engine that finds the address through an old link drops it.

**Code.**

```rust
// Pattern
#[component]
fn NotFound(segments: Vec<String>) -> Element {
    browser::set_title("Page not found");
    rsx! {
        document::Meta { name: "robots", content: "noindex" }
        h1 { "Page not found" }
        p { "There is nothing at /{segments.join(\"/\")}." }
    }
}
```

**Watch for.**
- When the backend answers the page's request with 404, the build notices
  without the element. It cannot notice when no request fails, for example when
  the page looks an id up in a list it has loaded.
- The page class should not return such an address in the first place.
- An address NO route takes is answered with a real 404: see "Answer unknown
  addresses with a real 404".

## The backend while the site is built

### Start the backend quietly for the build

**When you want this.** The backend migrates its database, starts workers or
calls other services when it starts, and none of that should happen because
somebody builds the site.

**The shape.** `PlatformBackendStart.IsForPreRendering`
(`CodeBrix.WebPlatform.Backend`) is true in a start the frontend build makes.
`Program.cs` leaves out of such a start what the pages do not need. The
platform's own part is quiet by itself: the backend listens at the address the
build gives it and at no other, no other machine can reach it, the built
frontend and an offline file are not looked at, and it ends with the build.

**Code.**

```csharp
// Pattern
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddPlatformBackend(options => options.ContentSecurityPolicy = SitePolicy.Text);
builder.Services.AddJournalData(builder.Configuration);
if (!PlatformBackendStart.IsForPreRendering)
{
    builder.Services.AddHostedService<NewsletterSender>();
    builder.Services.AddRateLimiter(RateLimits.Configure);
}

var app = builder.Build();
if (!PlatformBackendStart.IsForPreRendering)
{
    await JournalDatabase.MigrateAsync(app.Services);
}

app.UsePlatformBackend();
app.UseRouting();
if (!PlatformBackendStart.IsForPreRendering)
{
    app.UseRateLimiter();
}

app.MapControllers();
app.Run();
```

**Watch for.**
- Rate limits: every page's requests come from the same address, all at once.
- `AddPlatformBackend` must be called; the build learns from it that the
  backend is ready.
- `UseHttpsRedirection`, `AllowedHosts` and an address in the settings or in
  `Run(url)` need nothing: the platform sees to them.
- An answer that holds the backend's own address, made from the request's host,
  would publish the build machine's (`127.0.0.1`). Send addresses without a
  host (`/files/plan.pdf`), or take the host from a setting.
- To try such a start by hand, set the environment variable
  `CODEBRIX_WEBPLATFORM_PRERENDERING` to `http://127.0.0.1:5001` and run the
  backend. It ends when its standard input ends (Ctrl+D).

### Give the backend its settings while the site is built

**When you want this.** The build says that the backend "ended before it
answered", or that not one page could be prerendered because every request
failed.

**The shape.** The build starts the built backend in the project's folder with
the build program's own environment. ASP.NET Core then runs in its `Production`
environment, unless that environment says otherwise, and so reads neither
`appsettings.Development.json` nor user secrets. What it needs goes into
`BackendEnvironmentVariables`; the page class gets the same variables.

**Code.**

```csharp
// Pattern
options.BackendEnvironmentVariables["ASPNETCORE_ENVIRONMENT"] = "Development";
options.BackendEnvironmentVariables["ConnectionStrings__Journal"] = settings.JournalConnection;
```

**Watch for.**
- Look at what the `Production` settings name before the first release build:
  it may be the real database. The build only reads through public GET
  requests, but the backend's own start-up code does what it does.
- The values are never written to the build's output.
- The build decides about the address, and nothing here changes that.

### Slow the drawing down for a backend that cannot follow

**When you want this.** Some pages fail with "too many connections", or a slow
report page is given up.

**The shape.** Pages are drawn several at a time, as many as the machine has
processors up to a limit (`MostPreRenderPagesAtOnce`). Each page has its own
time limit, its requests included, and so has the backend's start.

**Code.**

```csharp
// Pattern
options.PreRenderPagesAtOnce = 4;
options.PreRenderPageTimeLimit = TimeSpan.FromSeconds(60);    // whole seconds, up to an hour
options.BackendStartTimeLimit = TimeSpan.FromMinutes(3);
options.SitePagesTimeLimit = TimeSpan.FromMinutes(10);
```

**Watch for.** A page that reaches its limit is skipped and reported, and one
that keeps drawing without waiting for an answer after a third of it; a
backend that does not start in time stops the build.

### Prerender a site with very many pages

**When you want this.** The page class returns thousands or tens of thousands of
addresses - a catalogue, a library of texts - and you want them all to be found,
without paying for it in every build of a working day.

**The shape.** Nothing else is needed for many pages than for few: each is drawn
by itself, several at once, and compressed. What grows is the time of a release
build (drawing, and compressing, which can take longer than the drawing), the
size of `frontend-built/` and of every copy of it, and the time of a check in a
browser. So the build program gets a switch for daily work, the backend project
keeps the documents out of its build output, and the test opens a part of the
pages.

**Code.** A switch of your own in the build program. Without the setting there is
no second compile, no page is drawn, and the documents of an earlier build are
removed:

```csharp
// Pattern
PreRender = !args.Contains("--no-prerender"),
```

The Backend library copies `frontend-built/` into the backend's build output as
well as into its publish output, and so does each project that references the
backend, its tests for example. A backend that is run from its project folder
(`dotnet run`) or from a publish folder does not need those copies. This in the
backend's project file leaves them out, and the publish output as it is:

```xml
<!-- Pattern -->
<Target Name="KeepBuiltFrontendOutOfBuildOutput" BeforeTargets="AssignTargetPaths">
  <ItemGroup>
    <None Condition="$([System.String]::Copy('%(None.Link)').StartsWith('frontend-built/'))" CopyToOutputDirectory="Never" />
  </ItemGroup>
</Target>
```

And in the test, every page of the few kinds and some of the many:

```csharp
// Pattern
var addresses = PreRenderedPages.ReadList(built, FrontendApplication.Default)
    .Where((address, index) => !address.StartsWith("/texts/", StringComparison.Ordinal) || index % 50 == 0)
    .ToList();
```

**Watch for.**
- `frontend-built/` holds what the LAST build left. Publish after a build without
  the switch, or the site goes out without its documents.
- With the target above, a backend that is started with `bin/<Configuration>/...`
  as its current folder serves no frontend.
- Pages with next to nothing on them are not worth a document. Not returning
  their addresses takes them out of the sitemap too; `#[pre_render(off)]` on
  their route keeps them there, and holds for all pages of the route.
- Open all of them in a browser once before the site goes out the first time, and
  after a change of what every page has in common.

**See also.** "Test that the application attaches to every prerendered page";
"List the pages of dynamic routes from one class in the backend" in
BLUEPRINTS-RobotsAndSitemap.md; AGENT-README.txt, THE BUILT FRONTEND FOLDER AND
wwwroot/, PUBLISHING.

## The build's report

### Read why a page was not prerendered

**When you want this.** The build says that some pages are not prerendered.

**The shape.** Skipping a page is not an error. The page is served as it would
be without prerendering, the sitemap is not changed by it, and the build
succeeds. The report groups the pages by their first reason, a word, and gives
a few of each kind in full; the build result has them all.

**Code.**

```text
# Pattern
Compiling the frontend for this machine, to prerender 5 pages (cargo) ...
Starting the backend for the data of the pages ...
Prerendered 3 of 5 pages of the frontend in 0.2 s: 4585 bytes of HTML.
Warning: 2 pages are not prerendered. They are served as without prerendering; this changes nothing in a sitemap:
  1 inline_style:
    The page /opening-hours is not prerendered: it has a style attribute (<p style="color: green">), which the Content-Security-Policy of a platform site refuses in a page that arrives as HTML: the visitor would see the page without that style. Use a class of the stylesheet instead.
  1 not_found:
    The page /articles/lost is not prerendered: the backend's answer to /api/articles/lost was 404 ("Not found."), so there is nothing to show at this address. Leave the address out of the page list (the backend's ISitePages class), or correct the request.
```

| Reason | What happened | What to do |
|---|---|---|
| `not_found` | the backend answered a request of the page with 404 | do not return the address in `ListPages`, or correct the request; a part of the page for which there is nothing is answered 200 |
| `request_failed` | another public request failed: 401, a server error, no answer, an answer that cannot be read | correct it; a question about the signed-in visitor waits for `browser::attached()` |
| `answers_differ` | one address was asked twice and answered differently | ask once, or make the answer stable |
| `error` | a component ended with an error, also one an error boundary caught | correct the component |
| `panic` | the application panicked; the text names the message and the place | most often a call to the browser before the attach |
| `never_at_rest` | the page was not finished within its limit | the text names the request it waited for, or says that something draws for ever |
| `inline_style` | an element has a `style` attribute | "Replace inline styles with classes" |
| `password_field` | the page has an `input` whose `type` is `password` | mark the route `#[pre_render(off)]`, or draw the field after `browser::attached()` |
| `unknown_answer` | `browser::today()` or `local_hour()` was asked | the `_if_known` form |
| `moved` | the application went on to another address | return that address instead |
| `noindex` | the page asks not to be listed | nothing, on a not-found page |
| `not_set_up` | the set-up call was not made on the first draw | call the generated `configure_platform` with `use_hook` in the root component |
| `html` | HTML cannot say the page | "Write HTML that a browser reads as you wrote it" |
| `ended` | the program that draws the page broke off or had to be stopped | look for a component that draws itself without an end |
| `answers_not_proved`, `incomplete` | the page could not be proved to work in the browser | leave the page out, and report it to the platform |

**Watch for.** Work from the first reason down: a panic or a failed request
often causes the others. `NOT ONE page could be prerendered, each for the same
reason` with `request_failed` means that the backend runs and cannot answer: its
database is not there, or its settings are not the ones you think.

### Know what stops a build with prerendered pages

**When you want this.** The build ended with an error that no page of an
application can be prerendered.

**The shape.** What is wrong with one page skips that page. What is wrong with
EVERY page stops the build, because the site would look right and lack what was
switched on. It always stops before `frontend-built/` is touched.

| The message says | What to do |
|---|---|
| `Name the backend in the options` | set `BackendProjectPath` |
| `... does not name the platform's shared crate in [dependencies]` | add the line it gives |
| `The routes of ... are not known to the build` | derive `Sitemap` on the route enum |
| `... compiles for the browser, but not for this machine` | the compiler's errors follow: "Keep browser-only code out of the build machine's program". `#[pre_render(off)]` on the page does not help |
| `... does not start through the platform` | "Start the frontend so that the build machine can run it" |
| `The backend ... ended before it answered` or `did not answer within` | its last lines follow: "Give the backend its settings while the site is built" |
| `The backend ended` or `stopped answering while the pages ... were being prerendered` | the same, and "Slow the drawing down for a backend that cannot follow" |
| `The pages of ... cannot be prerendered, not one of them` | one sentence says why, for example that `index.html` has no empty root element |

**Code.** To get a site out while you look for the reason, build it without:

```csharp
// Pattern
PreRender = !args.Contains("--no-prerender"),
```

**Watch for.** A debug build never prerenders, so it neither finds nor suffers
from any of this. Make a release build part of what you do before you hand work
over.

### Fail the build when a page is skipped

**When you want this.** On the build server a page that has silently stopped
being prerendered should be noticed.

**The shape.** `FrontendBuildResult.PreRendering` of each application has the
prerendered pages, the skipped ones with their reasons, and the size of the
documents. It is null for an application that is not prerendered.

**Code.**

```csharp
// Pattern
foreach (var application in built.Applications.Where(a => a.PreRendering != null))
{
    var pages = application.PreRendering;
    Console.WriteLine($"{application.ApplicationName}: {pages.Pages.Count} prerendered pages, {pages.DocumentBytes / 1024} KB of HTML.");
    foreach (var skipped in pages.SkippedPages)
    {
        Console.Error.WriteLine(skipped);                     // /articles/lost (not_found)
        foreach (var reason in skipped.Reasons)
        {
            Console.Error.WriteLine("  " + reason.Text);
        }
    }
}

return built.Applications.Any(a => a.PreRendering?.SkippedPages.Count > 0) ? 1 : 0;
```

**Watch for.** `reason.Code` is the word of the table above, for a build that
accepts some kinds and not others.

## In the visitor's browser

### Know what a visitor gets with a prerendered page

**When you want this.** You want to know what changes for the visitor, what
stays, and what to look at when something seems odd.

**The shape.** The page can be read as soon as its HTML is there. A moment
later the WebAssembly has been loaded, and the application is attached: it
binds itself to the elements on screen and changes none of them. From then on
it is as live as any other page, and moving on inside the application asks the
API as always.

**Code.** This is what a small document looks like. Its text is in it once: the
block of answers at the end points at the text above it.

```html
<!-- Pattern -->
<!DOCTYPE html><html class="h-full scroll-smooth"><head><title>The old lighthouse</title></head>
<body class="h-full bg-white text-slate-900"><div id="main" data-attach="6:4ce381a25b3604ce">
...<h1><!--node-id4-->The old lighthouse<!--#--></h1><p><!--node-id5-->It was lit by hand ...<!--#--></p>...
</div><script type="application/json" id="codebrix-prerender">{"format":1,"answers":[
{"get":"/api/articles/the-old-lighthouse","json":{"title":"~4","text":"~1"}}]}</script></body></html>
```

**Watch for.**
- Until the attach a button does nothing, and a link is an ordinary link that
  loads its page. What a visitor clicked before is not played back.
- A form that is sent before the attach is sent by the browser itself: the page
  is loaded again, with the contents of the fields that have a `name` in its
  address. A page with a password field is therefore not prerendered: the build
  says so (`password_field`), and its route should be marked
  `#[pre_render(off)]`. For any other form whose fields should not reach the
  address, mark its page the same way, or give its fields no `name`.
- A picture that finished loading, or failed, before the attach tells its
  `onload` or `onerror` handler again. Write such a handler so that hearing
  twice does no harm.
- The fields of a form show their contents from the start. At the attach a field
  whose content the application holds (`value`, `checked`, `selected`) gets that
  content, and what a visitor typed or chose there before is replaced. A field
  with only an `initial_value` keeps it, though the application has not heard of
  it.
- The window stays where the visitor is, also at a part of the page the address
  names (`/prices#may`): the attach does not scroll.
- On a very slow connection the attach comes late, and the page waits for it as
  it is. When the application still waits for an answer or a piece of its code
  after 30 seconds, the console has a warning that begins
  "The application is not attached to this page yet:". The attach goes on when
  what it waits for is there; with a piece that cannot be downloaded at all,
  buttons do nothing until the visitor opens the next page.
- The comments and the `data-` attributes are how the application finds its
  way. A proxy that strips HTML comments has every page of the site drawn
  afresh in place: switch that off there.
- The `<script type="application/json">` block is data. Nothing in it runs, and
  the Content-Security-Policy needs no exception for it.

### Find out why a page was drawn afresh in place

**When you want this.** The browser's console has a warning that begins "The
page was drawn afresh in place, not attached to as it arrived:".

**The shape.** Before it binds itself, the application compares the page it has
drawn with the page that arrived. When they differ it puts its own page in the
place of the one that arrived, at once and without a reload. The visitor has a
page that works; what is lost is the work of having prerendered it. It is never
chance: the same visitor gets it on every load until the page is mended.

| The warning goes on | What it means |
|---|---|
| `the application's page has ... nodes to bind, the page that arrived has ...` | something drew more or less in the browser: a value that only the browser knows |
| `... as many nodes, but another element, attribute or text` | the same, with another text: a date, a name, a random pick; or an id or a number that is given in the order in which answers arrive ("Make the ids of a drawing from its content") |
| `the page that arrived holds ... of the ... elements` (or `comments`) | something changed the page on its way: a proxy that shortens HTML, an add-on of the browser |
| `the application kept drawing and did not come to rest` | something draws in a loop |

**Code.** The usual cause, and the correction:

```rust
// Pattern
// Drawn afresh in place: the build machine said "None", the browser says something else at once.
let saved = use_hook(|| storage::read("text-size"));

// Attached: both say "not known" until then, and the component is drawn again afterwards.
let saved = (!browser::attaching()).then(|| storage::read("text-size")).flatten();
```

**Watch for.**
- An error that begins "The application could not be attached to this page, and
  has been stopped" is another matter: nothing on the page works. Leave that
  page out with `#[pre_render(off)]`.
- A warning that begins "The application is not attached to this page yet:" is
  another matter too, and nothing has been drawn: see "Know what a visitor gets
  with a prerendered page".
- The page looks right to a person and passes ordinary tests. Only the console,
  or the check of "Test that the application attaches to every prerendered
  page", tells.
- A TEXT that something changed on the page's way, with the elements and the
  comments left as they are, is not noticed: the application takes the page's
  text as its data.

### Answer unknown addresses with a real 404

**When you want this.** `/no-such-page` should be a 404 for a search engine,
and still show the application's own not-found page.

**The shape.** The backend answers an address that is no page's with the status
404 and the application's `index.html`, so the application starts and shows its
catch-all route. It knows the routes from the last release build with any of
`RobotsTxt`, `Sitemap` or `PreRender` on, so nothing is written in the backend.
An address that only the top-level catch-all route (`/:..segments`) takes
counts as no page's. For an application whose catch-all is a real page - a
wiki - one option says so.

**Code.**

```csharp
// Pattern
builder.Services.AddPlatformBackend(options =>
{
    options.ContentSecurityPolicy = SitePolicy.Text;
    options.TreatCatchAllRouteAsNotFound = false;     // every address below / is a page of the wiki
});
```

**Watch for.**
- Letters count: `/About` is not the route `/about`, and is a 404.
- A route that takes any id still answers 200 for an id that does not exist;
  the page should carry `noindex` (see "Mark not-found pages with noindex").
- The option is one for the whole site. A catch-all below a fixed address
  (`/docs/:..path`) is always a page.
- After a debug build every address answers 200, as it does without these
  features. Restart the backend after a frontend build.

**See also.** "Show a not-found page for an unknown address" in
BLUEPRINTS-RoutingAndNavigation.md.

### Keep a prerendered page light

**When you want this.** A page's document is much larger than its text.

**The shape.** A document holds the page's elements, its text, and the
structure of every answer it was drawn from, with whatever of those answers the
page does not show. The build result has the size of all documents together;
the browser's network view has that of one page.

**Code.** An endpoint for the list that returns what the list shows, and not
whole articles:

```csharp
// Pattern
/// <summary>One line of the list of articles.</summary>
[WireRequired]
public sealed class ArticleTitle
{
    /// <summary>What its address ends with.</summary>
    public string Slug { get; set; }

    /// <summary>The headline.</summary>
    public string Title { get; set; }
}
```

**Watch for.**
- Text the page shows in another form - shortened, formatted, in capitals - in
  a `textarea`, or through `dangerous_inner_html` is in the document twice. So
  are very short strings, on purpose: pointing at them would take more room.
- A drawing compiled into the application (a large inline SVG) is in the
  document and in the WebAssembly. An `img` with an address is in neither.
- An answer the page does not show, or not at once - a table a tool of the page
  works with, the texts behind closed panels - is in the document as data. Ask
  for it after `browser::attached().await`, and it is not.
- The attach is code of its own, so a prerendered application's main file is
  somewhat larger. An application that is not prerendered pays nothing. A test
  that holds the main file to a budget fails when prerendering is switched on:
  measure and set the budget anew, once ("Hold each application's downloads to
  budgets in a test" in BLUEPRINTS-DeploymentAndSize.md).
- There is no limit on the size. A page that is not worth it takes
  `#[pre_render(off)]`.

## Testing

### Test that the application attaches to every prerendered page

**When you want this.** Nobody sees that a page is drawn afresh in place, so a
test has to.

**The shape.** `PrerenderCheck` of the PlayTest add-in opens every prerendered
page in a real browser and fails, with the application's own reason, when one
was not attached to. The build writes the list of pages it prerendered beside
the documents, one file for each application: in the folder
`_codebrix-prerendered` of the application's part of `frontend-built/`, named
`pages.txt`. `PreRenderedPages.ReadList` in the Core library reads it.

| Application | The list |
|---|---|
| at the site's root | `backend/Journal.Api/frontend-built/_codebrix-prerendered/pages.txt` |
| `orders` | `backend/Journal.Api/frontend-built/orders/_codebrix-prerendered/pages.txt` |

**Code.**

```csharp
// Pattern
using System.IO;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.Core.Applications;
using CodeBrix.WebPlatform.Core.PreRendering;
using CodeBrix.WebPlatform.PlayTest;
using Xunit;

public sealed class PrerenderedPagesTests(AppFixture fixture) : IClassFixture<AppFixture>
{
    [PlayTestFact]
    [PlayTestBrowser(Browser.Chrome)]
    public async Task The_application_attaches_to_every_prerendered_page()
    {
        //Arrange
        var built = Path.Combine(AppFixture.BackendProjectFolder, BuiltFrontend.FolderName);
        var addresses = PreRenderedPages.ReadList(built, FrontendApplication.Default);

        //Act and assert
        await PrerenderCheck.ExpectAttachedAsync(fixture.Application, addresses);
    }
}
```

`AppFixture.BackendProjectFolder` stands for the path of the backend project's
folder, which the test project knows. For a named application pass
`FrontendApplication.Named("orders")`.

**Watch for.**
- The list is there after a release build that prerendered at least one page.
  Without it `ReadList` gives an empty list, and the check fails rather than
  pass with nothing checked.
- Start the backend after the frontend build.
- A page whose application still waits for something at the check's time limit
  fails too, as not attached in time.
- One address a line, from the site's root, percent-encoded. The file is never
  served.
- It proves the attach and nothing after it. That a page opened by its address
  then works - a menu opens, a link leads on, the console stays silent - is an
  ordinary test with a click in it; have one for each kind of page.
- For a site with thousands of pages see "Prerender a site with very many pages".
- Run it on each browser you support; the PlayTest repository's AGENT-README,
  PRERENDERED PAGES, has the options and the outcomes.

### Look at one page as a crawler gets it

**When you want this.** You want to see with your own eyes that the text is
there.

**The shape.** Start the backend on a release build and ask for the page
without a browser. The documents have names no person can read, and are never
served under them: ask for the page's own address.

**Code.**

```bash
# Pattern
curl -s http://localhost:5210/articles/the-old-lighthouse | grep -o '<h1>.*</h1>'
curl -s -o /dev/null -w '%{http_code}\n' http://localhost:5210/no-such-page     # 404
```

**Watch for.** A page without its text in this answer was skipped (the build's
report says why), is marked, or the backend was started before the build. In a
browser, "View source" shows what arrived; the element inspector shows what the
application has made of it since.

### Check the not-known state in a native test

**When you want this.** The state a component shows before the attach is what
search engines read, and it should not change unnoticed.

**The shape.** Outside a browser the helpers of `codebrix_webplatform::browser`
answer "not known" and never fail, so a plain `cargo test` reaches that state.
Put the decision into a function of its own.

**Code.**

```rust
// Pattern
fn greeting(hour: Option<u32>) -> &'static str {
    match hour {
        Some(0..12) => "Good morning",
        Some(12..18) => "Good afternoon",
        Some(_) => "Good evening",
        None => "Welcome",
    }
}

#[test]
fn a_page_without_a_clock_welcomes_everybody() {
    assert_eq!(greeting(browser::local_hour_if_known()), "Welcome");
}
```

**Watch for.** Outside a browser `browser::today()` is 1 January 1970 and
`local_hour()` is 0; a test that needs a date passes one in.
