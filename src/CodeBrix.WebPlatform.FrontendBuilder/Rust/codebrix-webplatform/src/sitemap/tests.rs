//! The derive on real route enums: the table the compiler writes is read back and compared with
//! the router itself - its own site map, and the page it shows for an address.

// The router's own derive writes code after a parse that cannot fail (a segment that is a text).
#![allow(unreachable_code)]

use dioxus::prelude::*;

use super::Sitemap;

/// A table, read as the frontend build reads it.
#[derive(Debug, Default)]
struct Table {
    name: String,
    site_map: Vec<String>,
    signed_in: Vec<String>,
    pre_render_off: Vec<String>,
    endpoints: Vec<Endpoint>,
}

/// An endpoint of a table; a child router's endpoints stand in its place.
#[derive(Clone, Debug, PartialEq)]
struct Endpoint {
    kind: u8,
    marking: u8,
    off: bool,
    name: String,
    path: String,
}

struct Reader<'a> {
    bytes: &'a [u8],
}

impl Reader<'_> {
    fn take(&mut self, count: usize) -> &[u8] {
        let (taken, rest) = self.bytes.split_at(count);
        self.bytes = rest;
        taken
    }

    fn byte(&mut self) -> u8 {
        self.take(1)[0]
    }

    fn count(&mut self) -> usize {
        u16::from_le_bytes(self.take(2).try_into().unwrap()).into()
    }

    fn text(&mut self) -> String {
        let length = self.count();
        String::from_utf8(self.take(length).to_vec()).unwrap()
    }

    fn texts(&mut self) -> Vec<String> {
        (0..self.count()).map(|_| self.text()).collect()
    }

    fn site_map(&mut self, above: &str, routes: &mut Vec<String>) {
        for _ in 0..self.count() {
            let tag = self.byte();
            let text = self.text();
            let here = match tag {
                1 => join(above, &format!("/{text}")),
                2 => join(above, &format!("/:{text}")),
                3 => join(above, &format!("/:..{text}")),
                4 => above.to_string(),
                _ => panic!("a segment of an unknown kind"),
            };
            let before = routes.len();
            self.site_map(&here, routes);
            if routes.len() == before {
                routes.push(here);
            }
        }
    }

    fn table(&mut self) -> Table {
        assert_eq!(self.take(4), b"CBSM");
        assert_eq!(self.count(), 1, "the format");
        let length = u32::from_le_bytes(self.take(4).try_into().unwrap()) as usize;
        let after = self.bytes.len() - length;
        let mut table = Table { name: self.text(), ..Table::default() };
        self.site_map("/", &mut table.site_map);
        table.signed_in = self.texts();
        table.pre_render_off = self.texts();
        for _ in 0..self.count() {
            let endpoint = Endpoint { kind: self.byte(), marking: self.byte(), off: self.byte() == 1, name: self.text(), path: self.text() };
            if endpoint.kind == 3 {
                let child = self.table();
                table.endpoints.extend(child.endpoints.into_iter().map(|one| Endpoint { path: join(&endpoint.path, &one.path), ..one }));
            } else {
                table.endpoints.push(endpoint);
            }
        }
        assert_eq!(self.bytes.len(), after, "the length covers the table");
        table
    }
}

fn join(above: &str, below: &str) -> String {
    match (above.trim_end_matches('/'), below.trim_end_matches('/')) {
        ("", "") => "/".to_string(),
        (above, below) => format!("{above}{below}"),
    }
}

fn read<T: Sitemap>() -> Table {
    let mut reader = Reader { bytes: T::TABLE };
    let table = reader.table();
    assert!(reader.bytes.is_empty());
    table
}

/// Whether a route's pattern takes the whole of an address (made of plain words; its query and
/// hash are no part of what is matched).
fn takes(path: &str, address: &str) -> bool {
    let address = address.split(['?', '#']).next().unwrap();
    let split = |text: &str| text.split('/').filter(|part| !part.is_empty()).map(str::to_string).collect::<Vec<_>>();
    let (pattern, parts) = (split(path), split(address));
    let mut at = 0;
    for segment in &pattern {
        if segment.starts_with(":..") {
            return true;
        }
        match parts.get(at) {
            Some(part) if segment.starts_with(':') || segment == part => at += 1,
            _ => return false,
        }
    }
    at == parts.len()
}

/// Checks that the router's own site map holds the table's pages and nothing else, and that for
/// each address the first endpoint of the table that takes it is the one the router leads to.
fn agrees_with_the_router<T: Sitemap + Routable + std::fmt::Debug>(addresses: &[&str]) {
    let table = read::<T>();
    let sorted = |mut routes: Vec<String>| {
        routes.sort();
        routes.dedup();
        routes
    };
    let pages = table.endpoints.iter().filter(|endpoint| endpoint.kind == 1).map(|endpoint| endpoint.path.clone()).collect();
    assert_eq!(sorted(pages), sorted(table.site_map.clone()));

    for address in addresses {
        let routed = address.parse::<T>().ok().map(|route| {
            let shown = format!("{route:?}");
            shown.split([' ', '{', '(']).next().unwrap().to_string()
        });
        let first = table.endpoints.iter().find(|endpoint| takes(&endpoint.path, address));
        match (routed, first) {
            (None, None) => {}
            (Some(variant), Some(endpoint)) if endpoint.kind == 2 => {
                assert_eq!(variant, "Moved", "{address}: every redirect of these enums leads to Moved");
            }
            (Some(variant), Some(endpoint)) => {
                // The variant of a child router is written inside its parent's.
                let shown = format!("{:?}", address.parse::<T>().ok().unwrap());
                let name = endpoint.name.rsplit("::").next().unwrap();
                assert!(variant == name || shown.contains(&format!("child: {name}")), "{address}: the router shows {shown}, the table says {endpoint:?}");
            }
            (routed, first) => panic!("{address}: the router says {routed:?}, the table says {first:?}"),
        }
    }
}

/// Components for the enums' variants: none is ever drawn.
macro_rules! pages {
    ($($page:ident { $($field:ident : $kind:ty),* })*) => {
        $(
            #[component]
            fn $page($($field: $kind),*) -> Element {
                $(let _ = $field;)*
                VNode::empty()
            }
        )*
    };
}

mod marked {
    use super::*;

    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
    #[sitemap(signed_in("/app"))]
    #[pre_render(off("/lab"))]
    #[rustfmt::skip]
    pub enum Route {
        #[route("/")]
        Home {},
        #[route("/sign-in?:next")]
        #[sitemap(leave_out)]
        SignIn { next: String },
        #[route("/app")]
        Dashboard {},
        #[route("/app/help")]
        #[sitemap(include)]
        Help {},
        #[route("/search?:..query#:part")]
        #[sitemap(disallow)]
        Search { query: String, part: String },
        #[route("/lab/:experiment")]
        Lab { experiment: String },
        #[route("/our-home")]
        #[pre_render(off)]
        OurHome {},
    }

    pages! {
        Home {}
        SignIn { next: String }
        Dashboard {}
        Help {}
        Search { query: String, part: String }
        Lab { experiment: String }
        OurHome {}
    }
}

#[test]
fn the_table_holds_the_enums_name_its_areas_and_every_route_with_its_marking() {
    let table = read::<marked::Route>();
    assert_eq!(table.name, "codebrix_webplatform::sitemap::tests::marked::Route");
    assert_eq!(table.signed_in, ["/app"]);
    assert_eq!(table.pre_render_off, ["/lab"]);
    let endpoint = |marking, off, name: &str, path: &str| Endpoint { kind: 1, marking, off, name: format!("Route::{name}"), path: path.to_string() };
    assert_eq!(
        table.endpoints,
        [
            endpoint(0, false, "Home", "/"),
            endpoint(2, false, "SignIn", "/sign-in"),
            // The router tries a longer fixed address first.
            endpoint(1, false, "Help", "/app/help"),
            endpoint(0, false, "Dashboard", "/app"),
            endpoint(3, false, "Search", "/search"),
            endpoint(0, false, "Lab", "/lab/:experiment"),
            endpoint(0, true, "OurHome", "/our-home"),
        ]
    );
    agrees_with_the_router::<marked::Route>(&["/", "/sign-in", "/sign-in?next=x", "/app", "/app/help", "/apple", "/lab", "/lab/one", "/lab/one/two", "/our-home", "/search?a=1#top"]);
}

/// Everything about an address a route enum can say: nests in nests with dynamic parts, a layout,
/// redirects (inside a nest and outside), child routers (one of them in a nest) and a catch-all.
mod nested {
    use super::*;

    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
    #[sitemap(signed_in("/shop/account"))]
    #[pre_render(off("/blog/about"))]
    #[rustfmt::skip]
    pub enum Route {
        #[layout(Frame)]
        #[nest("/blog")]
            #[redirect("/old/:id", |id: String| { let _ = id; Route::Moved {} })]
            #[route("/")]
            List {},
            #[nest("/:id")]
                #[route("/")]
                Post { id: String },
                #[route("/print")]
                Print { id: String },
                #[route("/:part")]
                Part { id: String, part: String },
            #[end_nest]
            #[child("/notes")]
            Notes { child: NotesRoute },
        #[end_nest]
        #[end_layout]
        #[route("/blog/about")]
        About {},
        #[redirect("/start", || Route::Moved {})]
        #[route("/moved")]
        #[sitemap(leave_out)]
        #[pre_render(off)]
        Moved {},
        #[child("/shop")]
        Shop { child: ShopRoute },
        #[route("/:..rest")]
        NotFound { rest: Vec<String> },
        #[route("/:one")]
        One { one: String },
        #[route("/")]
        Home {},
    }

    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
    #[sitemap(signed_in("/account"))]
    #[rustfmt::skip]
    pub enum ShopRoute {
        #[route("/:item")]
        Item { item: String },
        #[route("/")]
        ShopHome {},
        #[route("/account/help")]
        #[sitemap(include)]
        AccountHelp {},
        #[route("/account")]
        Account {},
    }

    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
    #[rustfmt::skip]
    pub enum NotesRoute {
        #[route("/:note")]
        Note { note: String },
        #[route("/all")]
        AllNotes {},
    }

    #[component]
    fn Frame() -> Element {
        rsx! { Outlet::<Route> {} }
    }

    pages! {
        List {}
        Post { id: String }
        Print { id: String }
        Part { id: String, part: String }
        About {}
        Moved {}
        NotFound { rest: Vec<String> }
        One { one: String }
        Home {}
        Item { item: String }
        ShopHome {}
        AccountHelp {}
        Account {}
        Note { note: String }
        AllNotes {}
    }
}

#[test]
fn nests_redirects_and_child_routers_are_in_the_table() {
    let table = read::<nested::Route>();
    let find = |name: &str| table.endpoints.iter().find(|endpoint| endpoint.name == name && endpoint.kind == 1).unwrap().clone();
    assert_eq!(find("Route::Part").path, "/blog/:id/:part");
    assert_eq!(find("NotesRoute::Note").path, "/blog/notes/:note");
    assert_eq!(find("ShopRoute::ShopHome").path, "/shop");
    assert_eq!(find("ShopRoute::AccountHelp").path, "/shop/account/help");
    assert_eq!(find("ShopRoute::AccountHelp").marking, 1);
    let redirects: Vec<_> = table.endpoints.iter().filter(|endpoint| endpoint.kind == 2).map(|endpoint| endpoint.path.as_str()).collect();
    assert_eq!(redirects, ["/blog/old/:id", "/start"]);
    assert_eq!(read::<nested::ShopRoute>().signed_in, ["/account"]);
}

#[test]
fn the_first_route_of_the_table_that_takes_an_address_is_the_one_the_router_shows() {
    agrees_with_the_router::<nested::Route>(&[
        "/", "/blog", "/blog/", "/blog/about", "/blog/one", "/blog/one/print", "/blog/one/more", "/blog/notes", "/blog/notes/all", "/blog/notes/two",
        "/blog/notes/two/three", "/blog/old/one", "/start", "/moved", "/shop", "/shop/basket", "/shop/account", "/shop/account/help", "/shop/account/other",
        "/anything", "/any/thing/else",
    ]);
}

/// Enums in which the order of the routes decides: the router tries fixed segments first and
/// catch-alls last, but shares only some of the fixed segments between routes.
mod ordered {
    use super::*;

    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
    #[rustfmt::skip]
    pub enum Route {
        #[route("/:..all")]
        All { all: Vec<String> },
        #[route("/:lang/:page")]
        Page { lang: String, page: String },
        #[route("/:lang/about")]
        About { lang: String },
        #[route("/docs/:..rest")]
        Docs { rest: Vec<String> },
        #[route("/docs/:chapter")]
        Chapter { chapter: String },
        #[route("/docs/a/b/:one")]
        Deep { one: String },
        #[route("/docs/a/:two/c")]
        Middle { two: String },
        #[route("/docs/a/b/c")]
        Deepest {},
        #[nest("/:lang")]
            #[route("/news/:..rest")]
            News { lang: String, rest: Vec<String> },
            #[route("/news")]
            NewsHome { lang: String },
        #[end_nest]
        #[nest("/docs")]
            #[route("/index")]
            Index {},
            #[route("/a")]
            A {},
        #[end_nest]
        #[route("/docs/index/")]
        IndexAgain {},
    }

    pages! {
        All { all: Vec<String> }
        Page { lang: String, page: String }
        About { lang: String }
        Docs { rest: Vec<String> }
        Chapter { chapter: String }
        Deep { one: String }
        Middle { two: String }
        Deepest {}
        News { lang: String, rest: Vec<String> }
        NewsHome { lang: String }
        Index {}
        A {}
        IndexAgain {}
    }
}

#[test]
fn the_order_of_the_table_is_the_order_in_which_the_router_tries_the_routes() {
    agrees_with_the_router::<ordered::Route>(&[
        "/", "/en", "/en/about", "/en/page", "/en/news", "/en/news/today", "/en/news/today/more", "/docs", "/docs/one", "/docs/a", "/docs/index", "/docs/index/more",
        "/docs/a/b/c", "/docs/a/b/d", "/docs/a/x/c", "/docs/a/x/d", "/docs/news",
    ]);
}

/// THE BYTES THEMSELVES of `nested::Route`'s table, which the frontend build's reader is tested with too
/// (SiteMapSectionTests.cs in the FrontendBuilder's tests has the same text): whoever changes the
/// format changes its version, the reader and both texts.
#[test]
fn the_table_is_written_in_the_format_the_frontend_build_reads() {
    let bytes: String = nested::Route::TABLE.iter().map(|byte| format!("{byte:02x}")).collect();
    assert_eq!(bytes, GOLDEN.split_whitespace().collect::<String>());
}

const GOLDEN: &str = "
    4342534d0100150400003300636f6465627269785f776562706c6174666f726d3a3a736974656d61703a3a74657374733a3a6e65737465643a3a526f
    7574650700010400626c6f67030001000000000202006964030001000000000105007072696e7400000204007061727400000105006e6f7465730100
    04000002000204006e6f74650000010300616c6c0000010400626c6f67010001050061626f757400000105006d6f766564000001040073686f700100
    04000004000204006974656d000001000000000107006163636f756e74010001040068656c7000000107006163636f756e7400000304007265737400
    000203006f6e650000010000000001000d002f73686f702f6163636f756e7401000b002f626c6f672f61626f75740d000100000c00526f7574653a3a
    41626f75740b002f626c6f672f61626f75740200000b00526f7574653a3a4c6973740d002f626c6f672f6f6c642f3a69640100000b00526f7574653a
    3a4c69737405002f626c6f670100000b00526f7574653a3a506f737409002f626c6f672f3a69640100000c00526f7574653a3a5072696e740f002f62
    6c6f672f3a69642f7072696e740100000b00526f7574653a3a506172740f002f626c6f672f3a69642f3a706172740300000c00526f7574653a3a4e6f
    7465730b002f626c6f672f6e6f7465734342534d01008f0000003800636f6465627269785f776562706c6174666f726d3a3a736974656d61703a3a74
    657374733a3a6e65737465643a3a4e6f746573526f75746502000204006e6f74650000010300616c6c000000000000020001000014004e6f74657352
    6f7574653a3a416c6c4e6f74657304002f616c6c01000010004e6f746573526f7574653a3a4e6f746506002f3a6e6f74650200000c00526f7574653a
    3a4d6f76656406002f73746172740102010c00526f7574653a3a4d6f76656406002f6d6f7665640300000b00526f7574653a3a53686f7005002f7368
    6f704342534d0100fc0000003700636f6465627269785f776562706c6174666f726d3a3a736974656d61703a3a74657374733a3a6e65737465643a3a
    53686f70526f75746504000204006974656d000001000000000107006163636f756e74010001040068656c7000000107006163636f756e7400000100
    08002f6163636f756e7400000400010000130053686f70526f7574653a3a53686f70486f6d6501002f010100160053686f70526f7574653a3a416363
    6f756e7448656c700d002f6163636f756e742f68656c70010000120053686f70526f7574653a3a4163636f756e7408002f6163636f756e740100000f
    0053686f70526f7574653a3a4974656d06002f3a6974656d0100000b00526f7574653a3a486f6d6501002f0100000a00526f7574653a3a4f6e650500
    2f3a6f6e650100000f00526f7574653a3a4e6f74466f756e6408002f3a2e2e72657374
";
