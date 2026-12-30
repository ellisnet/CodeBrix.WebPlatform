# CodeBrix.WebPlatform Blueprints: Routing and navigation

These recipes cover how a frontend application decides which page to show and
how the visitor moves between pages and between applications. Every
application has one `Routable` route enum: the simplest wraps every route in
one layout, a larger one groups public and signed-in pages under two layouts,
and the last route catches every unknown address with a segment type of its
own so the not-found page can show what was typed. A route may carry a query
string into a field, which keeps a search in the address; the query the page
was opened with is kept before the router rewrites the address. Links inside
an application go through the router's `Link`; a link to another application
of the same site, or to a page that must start the application afresh, is a
plain anchor and a full page load.

The later recipes come from content-driven sites, where the backend decides
what exists: a not-found page shown in place when the backend has no item for
a well-formed address, a shared link component that knows whether an address
belongs to the current application's router, the current page marked in a
navigation several applications share, one page component serving a fixed set
of scenes by id, the next and previous pages of a list the backend sends, and
a layout that reacts once to each page turn. Reach for this file when you add
a page, a layout or a second application, when an address must survive a
reload or a shared link, or when a link crosses from one application into
another.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Put every page inside one layout with a route enum](#put-every-page-inside-one-layout-with-a-route-enum)
- [Declare the routes with two layouts and a catch-all not-found page](#declare-the-routes-with-two-layouts-and-a-catch-all-not-found-page)
- [Catch every unknown address with a typed catch-all route](#catch-every-unknown-address-with-a-typed-catch-all-route)
- [Show a not-found page for an unknown address](#show-a-not-found-page-for-an-unknown-address)
- [Show the not-found page in place when the backend has no item for the route's id](#show-the-not-found-page-in-place-when-the-backend-has-no-item-for-the-routes-id)
- [Show the not-found page for unknown content as well as unknown addresses](#show-the-not-found-page-for-unknown-content-as-well-as-unknown-addresses)
- [Keep the address the page was opened at before the router rewrites it](#keep-the-address-the-page-was-opened-at-before-the-router-rewrites-it)
- [Carry a search in the address and follow it from the page](#carry-a-search-in-the-address-and-follow-it-from-the-page)
- [Mark the active tab whatever the route's query](#mark-the-active-tab-whatever-the-routes-query)
- [Link between frontend applications with a plain anchor](#link-between-frontend-applications-with-a-plain-anchor)
- [Link to a page with a full page load when it must start the application afresh](#link-to-a-page-with-a-full-page-load-when-it-must-start-the-application-afresh)
- [Link to content addresses through the router or as a full page load](#link-to-content-addresses-through-the-router-or-as-a-full-page-load)
- [Let a shared link know whether it goes through the router or loads another application](#let-a-shared-link-know-whether-it-goes-through-the-router-or-loads-another-application)
- [Mark the current page in a navigation shared by several applications](#mark-the-current-page-in-a-navigation-shared-by-several-applications)
- [Serve many scenes of one kind from one page component keyed by an id](#serve-many-scenes-of-one-kind-from-one-page-component-keyed-by-an-id)
- [Offer the next and previous pages of a list fetched from the backend](#offer-the-next-and-previous-pages-of-a-list-fetched-from-the-backend)
- [React once to each new page in the layout and stop the previous page's timers](#react-once-to-each-new-page-in-the-layout-and-stop-the-previous-pages-timers)

## Related blueprints

- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - the root component that renders the router, and the start address kept before it starts
- [BLUEPRINTS-RobotsAndSitemap.md](BLUEPRINTS-RobotsAndSitemap.md) - the derive and the markings on this enum that tell search engines which pages there are
- [BLUEPRINTS-PrerenderedPages.md](BLUEPRINTS-PrerenderedPages.md) - the routes' pages in the HTML the server sends, and a real 404 for an unknown address
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the content a page loads by its slug and the site frame a layout fetches once
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - several frontend applications behind one backend, each under its own base path
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - each route's code as a piece the browser downloads when the page is first opened
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - sending a signed-out visitor to sign-in and back, the guard on the signed-in layout
- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the navigation bars, tabs and buttons these links sit in
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - routing topics no sample shows yet

---

## Declaring the routes

### Put every page inside one layout with a route enum

**Also seen in.** `samples/WorkSite/frontend/src/routes.rs` (two layouts), `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo`

**When you want this.** Every page shares the same header (navigation and a
transport) and only the body changes.

**The shape.** One `Routable` enum; `#[layout(SiteLayout)]` wraps every
route, and the layout renders `Outlet::<Route> {}` where the page goes.
`#[rustfmt::skip]` keeps the indentation that shows which routes the layout
holds.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/routes.rs
/// The pages.
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(SiteLayout)]
        #[route("/")]
        Timeline {},
        #[route("/visualizer")]
        Visualizer {},
        #[route("/hits")]
        Hits {},
        #[route("/positional")]
        Positional {},
        #[route("/graphics-only")]
        GraphicsOnly {},
        #[route("/self-test")]
        SelfTest {},
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
            main { class: "mx-auto max-w-5xl px-4 py-6", Outlet::<Route> {} }
```

**See also.** "Link to a page with a full page load when it must start the
application afresh".

### Declare the routes with two layouts and a catch-all not-found page

**When you want this.** The site has public pages in one frame and signed-in
pages in another, a query parameter on one route, and a friendly page for any
address nobody declared.

**The shape.** One `Routable` enum. `#[layout(...)]` / `#[end_layout]` wrap
groups of routes in a layout component that renders `Outlet::<Route>`. A route
with `?:next` takes a query parameter into a field. `/:..segments` catches
everything else.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/routes.rs
/// `SignIn::next` is where to go after signing in (only `/app...` paths are honoured).
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(PublicLayout)]
        #[route("/")]
        Home {},
        #[route("/features")]
        Features {},
        #[route("/tour")]
        Tour {},
        #[route("/about")]
        About {},
        #[route("/sign-in?:next")]
        SignIn { next: String },
        #[route("/register")]
        Register {},
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
    #[end_layout]
    #[layout(AppShell)]
        #[route("/app")]
        Dashboard {},
        #[route("/app/time")]
        TimeLog {},
        #[route("/app/clients")]
        Clients {},
        #[route("/app/projects")]
        Projects {},
        #[route("/app/reports")]
        Reports {},
        #[route("/app/account")]
        Account {},
}
```

**Watch for.**
- `#[rustfmt::skip]` keeps the indentation that shows which routes sit in
  which layout.
- The catch-all is inside the public layout, so a mistyped `/app/...` address
  also gets the public frame.
- A route that declares no query loses the query string the page was opened
  with when the router starts (AGENT-README.txt, THE QUERY THE PAGE WAS
  OPENED WITH); `SignIn` declares `next` so it keeps it.

**See also.** "Put every page inside one layout with a route enum" (the
one-layout form); "Catch every unknown address with a typed catch-all route".

## Not-found pages

### Catch every unknown address with a typed catch-all route

**Also seen in.** `samples/WorkSite/frontend/src/routes.rs` (the same `UnknownPath` type, beside the route enum)

**When you want this.** An address inside your application that no page has
should show your own not-found page, saying what was typed.

**The shape.** The last route is `#[route("/:..segments")]` with a field of a
type of your own rather than `Vec<String>`: it implements
`FromRouteSegments` (which may fail - here on control characters, which keeps
the router's generated code free of unreachable branches) and
`IntoIterator for &T` (so the router can write the segments back). The page
shows the address; a named application adds its own prefix back.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/not_found.rs
/// The segments of a path that no other route matches. A type of its own (rather than
/// `Vec<String>`) so that reading it can fail, which keeps the router's generated code free of
/// unreachable branches.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct UnknownPath(pub Vec<String>);

impl UnknownPath {
    /// The path as it was typed, such as `/no/such/page`.
    pub fn display(&self) -> String {
        format!("/{}", self.0.join("/"))
    }
}

impl<'a> IntoIterator for &'a UnknownPath {
    type Item = &'a String;
    type IntoIter = std::slice::Iter<'a, String>;

    fn into_iter(self) -> Self::IntoIter {
        self.0.iter()
    }
}

impl FromRouteSegments for UnknownPath {
    type Err = String;

    fn from_route_segments(segments: &[&str]) -> Result<Self, Self::Err> {
        if segments.iter().any(|s| s.chars().any(char::is_control)) {
            return Err("The path contains control characters.".to_string());
        }
        Ok(UnknownPath(segments.iter().map(|s| s.to_string()).collect()))
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/not_found.rs
            p { class: "mt-3 text-gray-600",
                "The sales application has no page at "
                code { class: "rounded bg-gray-100 px-1.5 py-0.5 text-sm text-gray-800", "/sales{segments.display()}" }
                "."
            }
```

**Watch for.**
- `FromRouteSegments` is imported from `dioxus::router::routable`.
- The backend falls back to an application's `index.html` for every address
  below it that is not a file, so a deep link to an unknown page reaches this
  route. The status is 200, or 404 once a release build has recorded the
  application's routes ("Answer unknown addresses with a real 404" in
  BLUEPRINTS-PrerenderedPages.md); the page is the same.
- In the root application the catch-all only sees addresses outside the named
  applications; `/sales/...` belongs to sales.

**See also.** "Show a not-found page for an unknown address" (the page that
shows the typed address); "Show the not-found page in place when the backend
has no item for the route's id".

### Show a not-found page for an unknown address

**Also seen in.** `samples/WorkSite/frontend/src/routes.rs`

**When you want this.** A mistyped or stale address should land on a helpful
page that says which address was not found and offers a way on.

**The shape.** The catch-all route's component receives the typed
`UnknownPath` and shows its `display()` form in a `code` element, with links
to the home page and the application.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/not_found.rs
//! Any path no route matches.

use dioxus::prelude::*;

use crate::components::ui::{PageTitle, BTN_PRIMARY, BTN_SECONDARY};
use crate::routes::{Route, UnknownPath};

#[component]
pub fn NotFound(segments: UnknownPath) -> Element {
    let path = segments.display();
    rsx! {
        PageTitle { title: "Page not found" }
        section { class: "mx-auto flex max-w-xl flex-col items-center px-4 py-24 text-center sm:py-32",
            p { class: "text-sm font-semibold text-indigo-600", "404" }
            h1 { class: "mt-3 text-3xl font-bold tracking-tight text-slate-900 sm:text-4xl", "Page not found" }
            p { class: "mt-4 text-base leading-7 break-all text-slate-600",
                "There is no page at "
                code { class: "rounded bg-slate-100 px-1.5 py-0.5 font-mono text-sm text-slate-800", "{path}" }
                "."
            }
            div { class: "mt-8 flex flex-col gap-3 sm:flex-row",
                Link { to: Route::Home {}, class: BTN_PRIMARY, "Go to the home page" }
                Link { to: Route::Dashboard {}, class: BTN_SECONDARY, "Open the app" }
            }
        }
    }
}
```

**Watch for.** This page is rendered by the frontend. An unknown address
reaches it because `UsePlatformBackend()` answers every path the API does not
with the application's `index.html`, so the router sees the address. With
`RobotsTxt`, `Sitemap` or `PreRender` on, a release build also records the
application's routes, and the backend sends this page with the status 404. On a
site with public pages, add a robots meta element with `noindex` ("Mark
not-found pages with noindex" in BLUEPRINTS-PrerenderedPages.md).

**See also.** "Catch every unknown address with a typed catch-all route" (the
`UnknownPath` type this page receives).

### Show the not-found page in place when the backend has no item for the route's id

**Also seen in.** `samples/WorkSite/frontend/src/pages/app/time.rs` (`is_not_found` on a delete)

**When you want this.** A route like `/item/:id` accepts any well-formed id,
but only the backend knows which ids exist. An unknown id should show the same
not-found page as an unknown path - with the address the visitor typed - not a
generic error line.

**The shape.** The route component loads the item through the generated
client in a `use_resource` keyed by the id. The `match` on the result renders
the body on success, the application's not-found component (the one the
catch-all route uses) on a 404, the error's message on any other failure, and
the loading mark while waiting.

**Code.**

```rust
// Pattern
#[component]
pub fn ItemPage(id: ItemSlug) -> Element {
    let item = {
        let id = id.0.clone();
        use_resource(use_reactive!(|id| async move { api::item_content::item(&id).await }))
    };
    let labels = use_resource(api::item_content::labels);
    let state = (item.read().clone(), labels.read().clone());
    match state {
        (Some(Ok(item)), Some(Ok(labels))) => rsx! { ItemBody { item, labels } },
        (Some(Err(error)), _) if error.status() == Some(404) => rsx! {
            NotFound { segments: UnknownPath(vec!["item".to_string(), id.0.clone()]) }
        },
        (Some(Err(error)), _) | (_, Some(Err(error))) => rsx! { p { role: "alert", "{error.message()}" } },
        _ => rsx! { LoadingMark {} },
    }
}
```

**Watch for.**
- `use_reactive!` makes the resource follow the id: moving from one item's
  page to another is the same component with a new prop.
- `error.is_not_found()` is the same test as `status() == Some(404)`.
- The backend should answer an unknown id with the platform's problem body and
  status 404, not 200 with an empty object.
- The catch-all route's segment type (here `UnknownPath`) needs a public
  constructor so the page can build one.
- An id whose text has a dot (`/item/a4.landscape`) works from a link inside the
  application and is a 404 when the address is opened directly or reloaded: the
  backend takes a last segment with a dot for a file's name. Use an id without
  one ("Check the addresses of the page class in a test" in
  BLUEPRINTS-RobotsAndSitemap.md).

**See also.** "Catch every unknown address with a typed catch-all route"
(ApplicationSplitter); "Show the not-found page for unknown content as well as
unknown addresses"; AGENT-README.txt on the standard error body.

### Show the not-found page for unknown content as well as unknown addresses

**Also seen in.** `samples/WorkSite/frontend/src/routes.rs` and `samples/ApplicationSplitter/frontends/sales/src/pages/not_found.rs` (the catch-all route only)

**When you want this.** In a content site an address can be well-formed and still
name nothing: `/entries/no-such-entry` matches the `:slug` route, but the backend
answers "not found". The visitor should see the same page as for an address no
route matches, in the site's own words.

**The shape.** One `Missing` component draws the not-found page from the site
frame's words. The catch-all route's component renders it; so does every page
whose content call returned an error. The route enum ends with the catch-all.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(SiteLayout)]
        #[route("/")]
        Home {},
        #[route("/entries/:slug")]
        EntryPage { slug: Slug },
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
}
```

```rust
// Pattern
#[component]
pub fn NotFound(segments: UnknownPath) -> Element {
    rsx! { Missing {} }
}

/// The not-found page itself, in the words of the site's frame.
#[component]
pub fn Missing() -> Element {
    let site = use_site();
    let Some(content) = site.clone() else {
        return rsx! {};
    };
    let words = content.not_found.clone();
    rsx! {
        PageTitle { title: page_title(&words.title, &site) }
        section { class: "mx-auto max-w-3xl px-6 pt-16",
            h1 { id: "page-title", class: "text-4xl font-semibold", "{words.heading}" }
            p { class: "mt-6 text-lg", "{words.text}" }
            Link { to: "/", "{words.link_text}" }
        }
    }
}
```

**Watch for.** Any error from the content call shows this page; a site that wants
a different message for a failed request can match on the `ApiError` before
falling back to `Missing`. `Missing` renders nothing until the site frame has
arrived, so it never shows words of its own.

**See also.** "Show the not-found page in place when the backend has no item
for the route's id"; "Load a page's content by its slug and suspend until it
arrives" and "Fetch the site's shared frame once in the layout and hand it to
every page" in BLUEPRINTS-StateAndDataFlow.md.

## Query strings and the start address

### Keep the address the page was opened at before the router rewrites it

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/frontend/src/web.rs` and the `web.rs` of the CodeBrix.WebPlatform.GameEngine samples (the query string only); `CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/main.rs` and `CodeBrix.WebPlatform.Plotter/samples/PlotterDemo/frontend/src/main.rs` (the shared crate's `browser::capture_opened_query`)

**When you want this.** The application reads switches from the address it
was opened at (`?selftest`, `&click`) or decides something from the start
path, on any page and without declaring a query on every route. But when the
router starts it replaces the address with its route's own form, and a route
that declares no query drops the query string.

**The shape.** A thread-local `OnceCell` keeps the path and query string the
first time it is asked - called first thing in `main`, before
`dioxus::launch`. The readers call it too (so they work whenever they are
first called), then read from the kept copy, never the live address: the start
path, a value by name (`""` for a name without a value, through the shared
crate's `codebrix_webplatform::query::value`), and a flag.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/web.rs
thread_local! {
    static START: std::cell::OnceCell<(String, String)> = const { std::cell::OnceCell::new() };
}

/// Keeps the page's path and query string as they were when the application started (call it first thing in main:
/// the router rewrites the address to its route, which drops the query string).
pub fn keep_start_address() {
    START.with(|s| {
        s.get_or_init(|| {
            let location = window().location();
            (location.pathname().unwrap_or_default(), location.search().unwrap_or_default())
        });
    });
}

/// The page's path at start-up (such as "/graphics-only").
pub fn start_path() -> String {
    keep_start_address();
    START.with(|s| s.get().map(|(path, _)| path.clone()).unwrap_or_default())
}

/// The value of `name` in the page's query string at start-up, decoded ("" for a name given without a value); None
/// when it is absent.
pub fn query_value(name: &str) -> Option<String> {
    keep_start_address();
    let search = START.with(|s| s.get().map(|(_, query)| query.clone()).unwrap_or_default());
    codebrix_webplatform::query::value(&search, name)
}

/// True when the query string names `name`.
pub fn query_flag(name: &str) -> bool {
    query_value(name).is_some()
}
```

**Watch for.**
- When only the query string is needed, the shared crate keeps it for you:
  call `codebrix_webplatform::browser::capture_opened_query()` first in
  `main`, then read `opened_query()` or `opened_query_value(name)` anywhere.
  The sample keeps its own copy because it also needs the start PATH, which
  the shared crate does not keep.
- `codebrix_webplatform::query::{parse, value}` read any query string;
  `value(query, name)` returns `Some("")` for a name without a value.
- A switch that takes a list (`?trial=fast,keep`) is best parsed by a pure
  function of the kept string, which a native test can cover. Switches that
  change cost or behaviour are for viewing and measuring; keep them off the
  visible interface.

**See also.** "Decide at start-up, from the address, whether the page gets an
audio engine" in BLUEPRINTS-AppStructureAndStartup.md; AGENT-README.txt, THE
SHARED RUST CRATE (`codebrix_webplatform::browser`, THE QUERY THE PAGE WAS
OPENED WITH, and `codebrix_webplatform::query`).

### Carry a search in the address and follow it from the page

**When you want this.** A search box in the header (on every page) opens the
orders page filtered by what was typed, and the filter is part of the address
so it can be shared or reloaded.

**The shape.** The route declares a query field, `#[route("/orders?:query")]`
with `Orders { query: String }`. The header's form calls
`navigator().push(Route::Orders { query })`. The page starts its own search
signal from the prop and follows later changes of the prop with
`use_effect(use_reactive!(|query| search.set(query)))`, so a new header search
while the page is open updates it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/search.rs
#[component]
pub fn HeaderSearch() -> Element {
    let mut text = use_signal(String::new);
    rsx! {
        form {
            class: "relative hidden lg:block",
            role: "search",
            onsubmit: move |e: FormEvent| {
                e.prevent_default();
                navigator().push(Route::Orders { query: text().trim().to_string() });
            },
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs
#[component]
pub fn Orders(query: String) -> Element {
    let mut orders = use_resource(|| async { sales::orders().await });
    let mut status = use_signal(|| None::<OrderStatus>);
    // Starts with the text from the address (the header's search), and follows it when the
    // header searches again while this page is open.
    let mut search = use_signal(|| query.clone());
    use_effect(use_reactive!(|query| search.set(query)));
    let mut selected = use_signal(|| None::<Order>);
```

**Watch for.**
- Links to the page without a search pass `query: String::new()`.
- The header search is in the layout, so in a split application it is in the
  main file, available before the orders page's piece is downloaded.

### Mark the active tab whatever the route's query

**Also seen in.** `samples/ApplicationSplitter/frontends/admin/src/layout.rs` (compares whole routes; its routes carry no query)

**When you want this.** A tab navigation should highlight the current page,
but a route with a query field (`Orders { query }`) never compares equal to
the tab's own `Orders { query: "" }`.

**The shape.** The navigation items are a function returning an array of
(route, label, icon). The layout reads `use_route::<Route>()` and compares
with `std::mem::discriminant`, which ignores the fields.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
/// Whether two routes are the same page, whatever their query (the orders page carries the
/// search text in its address).
fn same_page(a: &Route, b: &Route) -> bool {
    std::mem::discriminant(a) == std::mem::discriminant(b)
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
                nav { class: "mx-auto max-w-7xl px-1 sm:px-3 lg:px-5", "aria-label": "Sales",
                    div { class: "-mb-px flex overflow-x-auto",
                        for item in nav_items() {
                            Link {
                                key: "{item.label}",
                                to: item.route.clone(),
                                class: if same_page(&route, &item.route) { TAB_ACTIVE } else { TAB },
                                Icon { name: item.icon, class: if same_page(&route, &item.route) { "size-4 text-emerald-700" } else { "size-4 text-gray-500" } }
                                "{item.label}"
                            }
                        }
                    }
                }
```

**Watch for.**
- The admin application shows the same list twice from one `nav_items()` - a
  sidebar on large screens and a row of tabs on small ones.

## Links within and between applications

### Link between frontend applications with a plain anchor

**Also seen in.** `samples/ApplicationSplitter/frontends/admin/src/layout.rs`, `samples/ApplicationSplitter/frontends/sales/src/layout.rs` ("All applications" back to `/`)

**When you want this.** A page in one application should take the visitor to
another application of the same site - from the landing page into sales, or
from admin back to the landing page.

**The shape.** Each application is its own WebAssembly with its own router, so
moving between them is a full page load: use an ordinary `a { href: ... }`,
never the router's `Link` (which only knows its own application's `Route`
enum). Links inside an application stay `Link { to: Route::... }`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/src/layout.rs
                    div { class: "order-last flex w-full items-center justify-between gap-2 sm:order-none sm:w-auto",
                        nav { class: "flex flex-wrap items-center gap-1", "aria-label": "Site",
                            Link { to: Route::Home {}, class: if route == (Route::Home {}) { NAV_ACTIVE } else { NAV }, "Overview" }
                            Link { to: Route::HowItWorks {}, class: if route == (Route::HowItWorks {}) { NAV_ACTIVE } else { NAV }, "How it works" }
                            span { class: "mx-1 hidden h-5 w-px bg-slate-200 sm:block", "aria-hidden": "true" }
                            a { href: "/sales", class: NAV, "Sales" }
                            a { href: "/admin", class: NAV, "Admin" }
                        }
                    }
```

And back to the root application from a named one:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
                        a {
                            href: "/",
                            class: "hidden min-h-10 items-center gap-1.5 rounded-lg px-3 text-sm font-medium text-gray-700 hover:bg-gray-100 hover:text-gray-900 focus-visible:outline-2 focus-visible:outline-emerald-700 md:inline-flex",
                            Icon { name: IconName::Grid, class: "size-4" }
                            "All applications"
                        }
```

**Watch for.**
- The API at `/api` and the session cookie are shared by all applications;
  what each application shows about a session is its own code.
- The link's address is the application's name as the build program gives it;
  it is the one other place, besides index.html, where a frontend writes it.

**See also.** "Let a shared link know whether it goes through the router or
loads another application" (when the link component is shared between
applications); AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS (EVERYTHING IS
SHARED).

### Link to a page with a full page load when it must start the application afresh

**When you want this.** Most navigation should stay inside the running
application (Dioxus `Link`), but one page must be reached by loading the
application again, because what the application made at start-up depends on
the address it started at.

**The shape.** The navigation builds its entries from a list of routes and
labels. With an engine, each is a `Link` with an `active_class`; without one
(the application was started at the graphics-only page), each is a plain
`a { href }` built from the route's `Display`, so following it starts the
application again with its engine. The graphics-only entry is always a plain
anchor.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
/// The navigation entries: route and label (the graphics-only page is a full page load: see its own page).
fn entries() -> Vec<(Route, &'static str)> {
    vec![
        (Route::Timeline {}, "One timeline"),
        (Route::Visualizer {}, "Visualizer"),
        (Route::Hits {}, "Sounds at points"),
        (Route::Positional {}, "Positional"),
        (Route::SelfTest {}, "Self-test"),
    ]
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/layout.rs
                nav { class: "mx-auto flex max-w-5xl flex-wrap gap-x-4 gap-y-1 px-4 py-3 text-sm",
                    span { class: "font-semibold text-sky-300", "SoundAndPicture" }
                    for (route, label) in entries() {
                        if has_engine {
                            Link { to: route, class: "text-slate-300 hover:text-sky-300", active_class: "font-semibold text-sky-300", "{label}" }
                        } else {
                            // Started at the graphics-only page (no engine): a full page load, so that the application
                            // starts again with its engine.
                            a { href: "{route}", class: "text-slate-300 hover:text-sky-300", "{label}" }
                        }
                    }
                    // A full page load: the application then starts without an engine.
                    a { href: GRAPHICS_ONLY_PATH, class: "text-slate-300 hover:text-sky-300", "Graphics only" }
                }
```

**Watch for.**
- `"{route}"` works because a `Routable` enum displays as its path.
- The page that needs the full load also says so when it is reached from
  inside the application, with its own plain link (see "Run the same picture
  with no audio engine and check that nothing breaks" in
  BLUEPRINTS-SoundAndPictureInStep.md).

**See also.** "Decide at start-up, from the address, whether the page gets an
audio engine" in BLUEPRINTS-AppStructureAndStartup.md.

### Link to content addresses through the router or as a full page load

**When you want this.** Links come from the backend's content - a callout's target,
a row of an index - and some lead to pages of this application while others lead
into a sibling application served under its own base path (`/park`, `/studio`).
The router must handle the first kind; the second needs a plain anchor, a full
page load.

**The shape.** One function decides from the address: it is internal when it starts
with `/` and is neither a sibling application's base path nor below one. One
component, `Go`, renders `Link` for an internal address and `a` otherwise. The
sibling base paths are constants in the shared crate all frontends use.

**Code.**

```rust
// Pattern
// In the shared crate every frontend uses:
pub mod addresses {
    /// The root site.
    pub const SITE: &str = "/";
    /// The park application.
    pub const PARK: &str = "/park";
    /// The studio application.
    pub const STUDIO: &str = "/studio";
}
```

```rust
// Pattern
/// True for an address of this application; false for the sibling applications and anything
/// below them (a full page load).
pub fn is_internal(href: &str) -> bool {
    let other = |base: &str| href == base || href.starts_with(&format!("{base}/"));
    href.starts_with('/') && !other(addresses::PARK) && !other(addresses::STUDIO)
}

/// A link: through the router for a page of this application, a plain anchor otherwise.
#[component]
pub fn Go(#[props(into)] href: String, #[props(into, default)] class: String, #[props(into, default)] label: String, children: Element) -> Element {
    let aria = if label.is_empty() { None } else { Some(label) };
    if is_internal(&href) {
        rsx! { Link { to: href, class, "aria-label": aria, {children} } }
    } else {
        rsx! { a { href: "{href}", class, "aria-label": aria, {children} } }
    }
}
```

**Watch for.** The root application has no base path, so the router would happily
take `/park/...` and show its not-found page; the check must run before the link
is made. A navigation component shared between applications carries the choice
per link instead (an `internal` flag set by `NavLink::internal` or
`NavLink::external` style constructors), because "internal" means a different set
of addresses in each application.

**See also.** "Link between frontend applications with a plain anchor" (fixed
links written in a layout); "Let a shared link know whether it goes through the
router or loads another application".

### Let a shared link know whether it goes through the router or loads another application

**Also seen in.** `samples/ApplicationSplitter/frontends/home/src/layout.rs` (plain anchors between applications, written in each application's own layout)

**When you want this.** A link component lives in the shared crate and is used
by several applications. Some of its addresses belong to the current
application's router; others are another application (a full page load) or a
file. The component cannot know which application it is in.

**The shape.** The link value carries `internal: bool`. Constructors make the
choice readable at the call site: `NavLink::internal(label, href)` for the
current application's router, `NavLink::external(label, href)` for everything
else. The component renders the router's `Link { to }` for an internal link and
an `a { href }` otherwise. Router `Link` takes a string address here, so the
shared crate does not need any application's `Route` enum. The addresses of the
applications themselves are constants in the shared crate.

**Code.**

```rust
// Pattern
// shared/src/components/nav_bar.rs
use dioxus::prelude::*;

/// One link.
#[derive(Clone, Debug, PartialEq)]
pub struct NavLink {
    /// The visible label.
    pub label: String,
    /// The address.
    pub href: String,
    /// True only for an address of the CURRENT application's router; every other address is a
    /// plain anchor (a full page load).
    pub internal: bool,
}

impl NavLink {
    /// A link of the current application (through its router).
    pub fn internal(label: &str, href: &str) -> NavLink {
        NavLink { label: label.to_string(), href: href.to_string(), internal: true }
    }

    /// A link to another application or a file (a plain anchor).
    pub fn external(label: &str, href: &str) -> NavLink {
        NavLink { label: label.to_string(), href: href.to_string(), internal: false }
    }
}

/// One link, through the router or as a plain anchor.
#[component]
fn BarLink(link: NavLink, #[props(into)] class: String, #[props(default = false)] current: bool, onclick: Option<EventHandler<MouseEvent>>, children: Element) -> Element {
    let aria = if current { Some("page") } else { None };
    if link.internal {
        rsx! { Link { to: link.href.clone(), class, "aria-current": aria, onclick: move |e| if let Some(h) = &onclick { h.call(e) }, {children} } }
    } else {
        rsx! { a { href: "{link.href}", class, "aria-current": aria, onclick: move |e| if let Some(h) = &onclick { h.call(e) }, {children} } }
    }
}
```

```rust
// Pattern
// shared/src/components/mod.rs
/// The addresses of the applications. Moving between them is a full page load, so they are
/// always plain anchors.
pub mod addresses {
    /// The root application.
    pub const SITE: &str = "/";
    /// The park application.
    pub const PARK: &str = "/park";
    /// The studio application.
    pub const STUDIO: &str = "/studio";
}
```

```rust
// Pattern
// park/src/layout.rs: inside the park, "/" is the park's own home (its router's base
// path is /park); the root application's "/" is an external link
fn links() -> Vec<NavLink> {
    vec![
        NavLink::internal("All rides", "/"),
        NavLink::internal("First ride", "/ride/first-ride"),
        NavLink::external("Tickets", "/tickets"),
    ]
}

NavBar { home: NavLink::external("Home", addresses::SITE), links: links(), tone: Tone::Dark }
```

**Watch for.**
- An internal address is relative to the current application's base path
  (`"/"` inside the park is `/park/`); an external one is a full address from
  the site root. The same string means different places in the two kinds.
- The application names in `addresses` must match the names the build
  program gives the applications.

**See also.** "Link to content addresses through the router or as a full page
load" (deciding from the address instead of a flag); "Mark the current page in
a navigation shared by several applications".

### Mark the current page in a navigation shared by several applications

**When you want this.** A shared navigation bar should mark the page being
shown - and its section when a page below it is shown - without knowing any
application's `Route` enum.

**The shape.** The layout of each application passes `current`: the current
route as a string (`use_route::<Route>().to_string()`, the address within the
application). Each link answers `is_current(current)`: equal, or the current
address lies below the link's address; the home link `/` is current only on
`/`. The current link gets `aria-current="page"` and a visible marker.

**Code.**

```rust
// Pattern
impl NavLink {
    /// True when this link leads to `current` or to a page below it ("/guides" for
    /// "/guides/first"). The home link ("/") is current only on "/".
    pub fn is_current(&self, current: &str) -> bool {
        let here = current.trim_end_matches('/');
        let href = self.href.trim_end_matches('/');
        if href.is_empty() {
            return here.is_empty();
        }
        here == href || here.starts_with(&format!("{href}/"))
    }
}
```

```rust
// Pattern
// in NavBar: the marker is a short rule under the label
for link in links.iter() {
    BarLink { key: "{link.href}", link: link.clone(), class: link_class.clone(), current: link.is_current(&current),
        span { "{link.label}" }
        span { class: if link.is_current(&current) { "absolute -bottom-0.5 left-0 h-px w-6 bg-accent" } else { "hidden" }, "aria-hidden": "true" }
    }
}
```

```rust
// Pattern
// park/src/layout.rs
let route: Route = use_route();
let current = route.to_string();
rsx! {
    NavBar { home: NavLink::external("Home", "/"), links: links(), tone: Tone::Dark, current }
}
```

**Watch for.**
- `current` is the address inside the application; compare it only with the
  application's internal links. An external link whose address happens to
  equal an internal route (`"/tickets"` in the root application and a park
  route `/tickets`) would be marked too.
- The `format!("{href}/")` check stops `/guides` from matching `/guidesmore`.

## Content-driven routes and page turns

### Serve many scenes of one kind from one page component keyed by an id

**When you want this.** You have a fixed set of scenes that all look and behave the same - a
page per item, each with its own 3D scene and words - and you want adding one to need no page
code. One page component takes the id; the backend serves the item's words and the scene
description under the same id.

**The shape.** `routes.rs` declares one route per item (not a parametrised `/item/:id`): with
bundle splitting each route is its own small piece, and a fixed set costs nothing extra. Each
route's component is one line that renders the generic page with its id. A list of open ids
decides what is linked and what is shown as "coming soon".

**Code.**

```rust
// Pattern
#![allow(non_snake_case)]

use dioxus::prelude::*;

#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(SiteLayout)]
        #[route("/")]
        Home {},
        #[route("/ride/first-ride")]
        FirstRide {},
        #[route("/ride/second-ride")]
        SecondRide {},
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
}

// pages/first_ride.rs - the whole page.
#[component]
pub fn FirstRide() -> Element {
    rsx! { RidePage { id: "first-ride" } }
}

// pages/mod.rs
/// The items that have a route and a scene. The index and the neighbours link these.
pub const RIDE_IDS: &[&str] = &["first-ride", "second-ride"];

pub fn ride_address(id: &str) -> Option<String> {
    RIDE_IDS.contains(&id).then(|| format!("/ride/{id}"))
}
```

The generic page reads everything else by id: its words through the generated client, the scene
through the lazy scene component, its stills, and its neighbours in the list.

```rust
// Pattern
#[component]
pub fn RidePage(#[props(into)] id: String) -> Element {
    let words = {
        let id = id.clone();
        use_resource(move || {
            let id = id.clone();
            async move { ride_words::ride(&id).await }
        })
        .suspend()?
    };
    let all = use_resource(ride_words::list).suspend()?;
    let words = match &*words.read() {
        Ok(words) => words.clone(),
        Err(error) => return rsx! { p { role: "alert", "{error.message()}" } },
    };
    let all = all.read().clone().unwrap_or_default();
    // The previous and next items, round the list.
    let index = all.iter().position(|r| r.id == words.id);
    let neighbour = |step: isize| index.and_then(|i| all.get(((i as isize + step).rem_euclid(all.len().max(1) as isize)) as usize)).cloned();
    rsx! {
        PageTitle { title: words.name.clone() }
        LazyRideScene { id: words.id.clone(), label: words.name.clone(), labels: SceneLabels::default(), link: use_page_link(), waiting: "Loading" }
        // ...the item's words, then the neighbours: a Link when ride_address(..) is Some,
        // a "coming soon" label otherwise.
    }
}
```

**Watch for.**
- A parametrised route would be ONE piece holding every scene's page; that is fine when the page
  is generic, but the fixed routes keep each piece minimal and let a scene page differ later.
- A suspended resource inside an index route can leave dynamic text as placeholders; the home
  page here reads its resources without `suspend()` and shows a loading mark until they arrive.
- Adding an item is: the backend's scene description and words, one route, one id in the
  list.

**See also.** "Put every WebGPU crate behind one lazy piece that all scene pages share" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md; "Share a page's state with its lazily loaded scene
through a Copy struct of signals" (the `use_page_link()` handed to the scene) in
BLUEPRINTS-StateAndDataFlow.md.

### Offer the next and previous pages of a list fetched from the backend

**When you want this.** A page belongs to a series the backend lists (the entries of
a news list, the items of a group), and the page should end with a way on to the
next one and, for a dated series, back to the previous one.

**The shape.** The page fetches the list beside its own content with a second
`use_resource` that does NOT suspend (the page shows without the way on until the
list arrives). Pure functions find the neighbours by slug; the "next" of a group
wraps round to the first. Labels ("Next", "Previous") come from the site frame.

**Code.**

```rust
// Pattern
/// The page after this one in its list (the first after the last).
fn next_of(list: &[PageSummary], page: &ContentPage) -> Option<PageSummary> {
    let at = list.iter().position(|p| p.slug == page.slug)?;
    list.get((at + 1) % list.len()).cloned().filter(|p| p.slug != page.slug)
}

/// The entries before (older) and after (newer) one, in a newest-first list.
fn neighbours(list: &[PageSummary], slug: &str) -> (Option<PageSummary>, Option<PageSummary>) {
    match list.iter().position(|e| e.slug == slug) {
        Some(at) => (if at > 0 { list.get(at - 1).cloned() } else { None }, list.get(at + 1).cloned()),
        None => (None, None),
    }
}

#[component]
pub fn GroupItemPage(#[props(into)] group: String, slug: Slug) -> Element {
    let Ok(page) = use_page(format!("{group}/{slug}"))? else {
        return rsx! { Missing {} };
    };
    let siblings = use_resource(use_reactive!(|(group,)| async move { content::items(Some(&group)).await }));
    let next = match &*siblings.read() {
        Some(Ok(list)) => next_of(list, &page),
        _ => None,
    };
    let label = use_site().map(|s| s.chrome.next).unwrap_or_default();
    rsx! {
        Part { block: Block::Sections { sections: page.sections.clone(), hint: Hint::Standard } }
        if let Some(next) = next {
            nav { class: "border-t",
                Link { to: "/{next.slug}", class: "group block px-6 py-12",
                    span { class: "text-sm uppercase", "{label}" }
                    p { class: "text-2xl font-semibold group-hover:underline", "{next.title}" }
                }
            }
        }
    }
}
```

**Watch for.** The list's slugs are full paths below the site root (`group/item`),
so the link is `/{slug}`; keep that convention in the backend so the frontend
never builds paths from parts.

**See also.** "Load a page's content by its slug and suspend until it arrives"
(`use_page`) and "Fetch the site's shared frame once in the layout and hand it
to every page" (`use_site`) in BLUEPRINTS-StateAndDataFlow.md.

### React once to each new page in the layout and stop the previous page's timers

**When you want this.** The layout should do something on every page turn (a brief
transition effect, a timer that offers something after the visitor has stayed a
while) and must stop the previous page's timer when the visitor moves on.

**The shape.** The layout passes `use_route::<Route>().to_string()` down as a prop.
A `use_effect(use_reactive!(|(page, wanted)| ...))` runs once per new address. A
generation number in a `thread_local!` memory increments on each arrival; the
spawned timer loop captures its generation and returns as soon as the memory's
number has moved on. Waiting uses a `Promise` resolved by `setTimeout` (the
shared crate's `codebrix_webplatform::browser::sleep_ms` is the same wait,
ready-made).

**Code.**

```rust
// Pattern
use web_sys::js_sys::Promise;

/// Waits `ms` milliseconds (the browser's timer).
pub async fn sleep(ms: f64) {
    let promise = Promise::new(&mut |resolve, _| {
        if let Some(window) = web_sys::window() {
            let _ = window.set_timeout_with_callback_and_timeout_and_arguments_0(&resolve, ms.max(0.0) as i32);
        }
    });
    let _ = promise.await;
}

thread_local! {
    static MEMORY: RefCell<Memory> = RefCell::new(Memory::default());
}

pub fn use_page_turns(effects: Ornaments, wanted: bool, page: String) {
    use_effect(use_reactive!(|(page, wanted)| {
        let _ = &page;
        if !wanted {
            return;
        }
        let (turned, stay) = MEMORY.with(|m| {
            let mut m = m.borrow_mut();
            m.pages += 1;
            m.stay += 1;
            (m.pages > 1, m.stay)
        });
        if turned {
            effects.cue(Cue { spot: None, kind: Kind::Turn, at: now_ms() });
        }
        spawn(async move {
            loop {
                sleep(40_000.0).await;
                // A later page ends this page's timer.
                if MEMORY.with(|m| m.borrow().stay) != stay {
                    return;
                }
                // ... offer something to a visitor who has stayed
            }
        });
    }));
}
```

```rust
// Pattern
let route = use_route::<Route>();
// A page that takes no part in the effects.
let decorated = !matches!(route, Route::Specimen {});
let current = route.to_string();
```

**Watch for.** `use_reactive!` re-runs the effect when a captured prop changes; the
`let _ = &page;` keeps the page in the closure even when the body does not read
it. A task spawned in the layout lives as long as the layout, which is the whole
visit, so the generation check is what ends it. A request made on a page turn
should carry its time and be dropped if it is served late (a lazily loaded piece
that arrived after the moment had passed).

**See also.** "Let page elements ask for canvas effects through a page-wide
registry" in BLUEPRINTS-StateAndDataFlow.md (the same `Ornaments` registry and
`Cue`; a page turn names no spot).
