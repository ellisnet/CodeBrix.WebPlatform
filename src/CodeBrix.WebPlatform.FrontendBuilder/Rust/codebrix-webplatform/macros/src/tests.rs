//! Tests of the derive over route enums as text: what each marking becomes, and every mistake
//! with its message. That the generated code compiles, and that its table is the router's, is
//! tested in the shared crate, with real route enums.

use crate::markings::Marking;
use crate::route_enum::{Endpoint, EndpointKind, RouteEnum};
use crate::segments;

const ROUTES: &str = r#"
    #[route("/")]
    Home {},
    #[route("/sign-in?:next")]
    SignIn { next: String },
    #[route("/app")]
    Dashboard {},
    #[route("/app/help")]
    Help {},
"#;

fn read(source: &str) -> syn::Result<RouteEnum> {
    let routes = RouteEnum::parse(&syn::parse_str(source).expect("the test's enum is Rust"))?;
    routes.check_areas()?;
    Ok(routes)
}

/// The messages the derive gives for an enum, one per line.
fn refusal(source: &str) -> String {
    let input = syn::parse_str(source).expect("the test's enum is Rust");
    let error = crate::expand(&input).expect_err("the derive takes this enum");
    error.into_iter().map(|one| one.to_string()).collect::<Vec<_>>().join("\n")
}

/// The refusal of a mark on the enum with [`ROUTES`].
fn refused_on_enum(marking: &str) -> String {
    refusal(&format!("{marking} enum Route {{ {ROUTES} }}"))
}

/// The refusal of markings on the route `/app/help`.
fn refused_on_route(marking: &str) -> String {
    refusal(&format!("enum Route {{ {} }}", ROUTES.replace("Help {}", &format!("{marking} Help {{}}"))))
}

fn address(routes: &RouteEnum, endpoint: &Endpoint) -> String {
    segments::text_of(&routes.segments_of(endpoint))
}

#[test]
fn an_enum_without_markings_has_every_route_unmarked() {
    let routes = read(&format!("enum Route {{ {ROUTES} }}")).unwrap();
    assert!(routes.markings.signed_in.is_empty() && routes.markings.pre_render_off.is_empty());
    let addresses: Vec<_> = routes.endpoints.iter().map(|endpoint| (endpoint.name.clone(), address(&routes, endpoint))).collect();
    assert_eq!(
        addresses,
        [("Route::Home", "/"), ("Route::SignIn", "/sign-in"), ("Route::Dashboard", "/app"), ("Route::Help", "/app/help")]
            .map(|(name, address)| (name.to_string(), address.to_string()))
    );
    assert!(routes.endpoints.iter().all(|endpoint| endpoint.markings.sitemap == Marking::None && !endpoint.markings.pre_render_off));
}

#[test]
fn every_marking_is_read() {
    let routes = read(
        r#"
        #[sitemap(signed_in("/app"))]
        #[sitemap(signed_in("/members/"), signed_in("/teams/:team"))]
        #[pre_render(off("/lab"))]
        #[pre_render(off("/members"))]
        enum Route {
            #[route("/app/help")]
            #[sitemap(include)]
            Help {},
            #[route("/sign-in")]
            #[sitemap(leave_out)]
            #[pre_render(off)]
            SignIn {},
            #[route("/search")]
            #[sitemap(disallow)]
            Search {},
            #[route("/lab/one")]
            Lab {},
            #[route("/members")]
            Members {},
            #[route("/teams/:id/edit")]
            Team { id: String },
        }"#,
    )
    .unwrap();
    let areas = |areas: &[crate::markings::Area]| areas.iter().map(|area| segments::text_of(&area.segments)).collect::<Vec<_>>();
    assert_eq!(areas(&routes.markings.signed_in), ["/app", "/members", "/teams/:team"]);
    assert_eq!(areas(&routes.markings.pre_render_off), ["/lab", "/members"]);
    let markings: Vec<_> = routes.endpoints.iter().map(|endpoint| (endpoint.markings.sitemap, endpoint.markings.pre_render_off)).collect();
    assert_eq!(
        markings,
        [
            (Marking::Include, false),
            (Marking::LeaveOut, true),
            (Marking::Disallow, false),
            (Marking::None, false),
            (Marking::None, false),
            (Marking::None, false)
        ]
    );
}

#[test]
fn a_whole_signed_in_application_is_the_area_of_the_site_root() {
    let routes = read(&format!("#[sitemap(signed_in(\"/\"))] enum Route {{ {ROUTES} }}")).unwrap();
    assert!(routes.markings.signed_in[0].segments.is_empty());
}

#[test]
fn nests_layouts_and_redirects_are_followed_as_the_router_follows_them() {
    let routes = read(
        r#"enum Route {
            #[layout(Frame)]
            #[nest("/blog")]
                #[redirect("/old/:id", |id: usize| Route::Post { id })]
                #[route("/", BlogList)]
                List {},
                #[nest("/:id")]
                    #[route("/")]
                    Post { id: usize },
                    #[end_layout]
                    #[route("/print?:size")]
                    Print { id: usize, size: String },
                #[end_nest]
            #[end_nest]
            #[redirect("/start", || Route::Home {})]
            #[route("/")]
            Home {},
            #[child("/shop")]
            Shop { child: ShopRoute },
            #[child("/more")]
            More { #[child] inner: other::Routes },
            #[route("/:..rest")]
            NotFound { rest: Vec<String> },
        }"#,
    )
    .unwrap();
    let found: Vec<_> = routes
        .endpoints
        .iter()
        .map(|endpoint| {
            let kind = match &endpoint.kind {
                EndpointKind::Route => "route".to_string(),
                EndpointKind::Redirect => "redirect".to_string(),
                EndpointKind::Child(child) => quote::ToTokens::to_token_stream(child).to_string(),
            };
            format!("{kind} {} {}", endpoint.name, address(&routes, endpoint))
        })
        .collect();
    assert_eq!(
        found,
        [
            "redirect Route::List /blog/old/:id",
            "route Route::List /blog",
            "route Route::Post /blog/:id",
            "route Route::Print /blog/:id/print",
            "redirect Route::Home /start",
            "route Route::Home /",
            "ShopRoute Route::Shop /shop",
            "other :: Routes Route::More /more",
            "route Route::NotFound /:..rest",
        ]
    );
}

#[test]
fn an_area_no_route_is_in_is_refused_with_the_routes_named() {
    assert_eq!(
        refused_on_enum(r#"#[sitemap(signed_in("/ap"))]"#),
        "#[sitemap(signed_in(\"/ap\"))] matches no route of `Route`: none is at \"/ap\" or below it. Write the address as the routes are written, or remove the marking. The routes are \"/\", \"/sign-in\", \"/app\", \"/app/help\""
    );
    let both = refused_on_enum(r#"#[sitemap(signed_in("/application"))] #[pre_render(off("/lab"))]"#);
    assert!(both.contains("#[sitemap(signed_in(\"/application\"))] matches no route"), "{both}");
    assert!(both.contains("\n#[pre_render(off(\"/lab\"))] matches no route"), "{both}");
}

#[test]
fn an_area_that_holds_only_a_redirect_is_refused() {
    let message = refusal(r#"#[sitemap(signed_in("/old"))] enum Route { #[redirect("/old", || Route::Home {})] #[route("/")] Home {} }"#);
    assert!(message.contains("matches no route of `Route`"), "{message}");
}

#[test]
fn an_area_at_above_or_below_a_child_router_is_left_to_the_build() {
    for area in ["/shop", "/", "/shop/basket"] {
        let source = format!("#[sitemap(signed_in({area:?}))] enum Route {{ #[child(\"/shop\")] Shop {{ child: ShopRoute }} }}");
        assert!(read(&source).is_ok(), "{area}");
    }
    let message = refusal(r#"#[sitemap(signed_in("/shopping"))] enum Route { #[child("/shop")] Shop { child: ShopRoute } }"#);
    assert!(message.contains("The routes are \"/shop\""), "{message}");
}

#[test]
fn a_malformed_area_is_refused_with_what_to_write() {
    let cases = [
        (r#"#[sitemap(signed_in)]"#, "the area's address is missing: on the enum, write #[sitemap(signed_in(\"/address\"))]"),
        (r#"#[sitemap(signed_in())]"#, "the area's address is a text in quotes"),
        (r#"#[sitemap(signed_in(app))]"#, "the area's address is a text in quotes"),
        (r#"#[sitemap(signed_in("/app", "/help"))]"#, "an area has one address; write the marking again for another area"),
        (r#"#[sitemap(signed_in("app"))]"#, "#[sitemap(signed_in(\"app\"))] does not start with `/`"),
        (r#"#[sitemap(signed_in(""))]"#, "#[sitemap(signed_in(\"\"))] does not start with `/`"),
        (r#"#[sitemap(signed_in("/app?:x"))]"#, "has a query or a hash"),
        (r#"#[sitemap(signed_in("/app/:..rest"))]"#, "has a catch-all part"),
        (r#"#[sitemap(signed_in("/app"), signed_in("/app/"))]"#, "#[sitemap(signed_in(\"/app/\"))] is written twice"),
        (r#"#[pre_render(off)]"#, "the area's address is missing: on the enum, write #[pre_render(off(\"/address\"))]"),
        (r#"#[pre_render(off("lab"))]"#, "#[pre_render(off(\"lab\"))] does not start with `/`"),
    ];
    for (marking, expected) in cases {
        let message = refused_on_enum(marking);
        assert!(message.contains(expected), "{marking}: {message}");
    }
}

#[test]
fn a_word_that_is_no_marking_of_the_enum_is_refused() {
    let cases = [
        ("#[sitemap]", "the marking is missing: on the enum, write #[sitemap(signed_in("),
        ("#[sitemap()]", "the marking is missing: on the enum"),
        ("#[sitemap = \"/app\"]", "the marking is missing: on the enum"),
        ("#[sitemap(signedin(\"/app\"))]", "`signedin` is not a marking; on the enum, write"),
        ("#[sitemap(leave_out)]", "`leave_out` is a marking of one route: put #[sitemap(leave_out)] on the route's variant"),
        ("#[sitemap(\"/app\")]", "a marking is a word, without quotes: on the enum, write #[sitemap(signed_in("),
        ("#[pre_render(on)]", "`on` is not a marking; on the enum, write #[pre_render(off("),
    ];
    for (marking, expected) in cases {
        let message = refused_on_enum(marking);
        assert!(message.contains(expected), "{marking}: {message}");
    }
}

#[test]
fn a_mistake_on_a_route_is_refused_with_the_route_named() {
    let route = "the route \"/app/help\" (`Route::Help`)";
    let cases = [
        ("#[sitemap]", "the marking is missing: on a route, the markings of the sitemap are include, leave_out and disallow".to_string()),
        ("#[sitemap()]", "the marking is missing: on a route".to_string()),
        ("#[sitemap(leaveout)]", "`leaveout` is not a marking; on a route, the markings of the sitemap are include, leave_out and disallow".to_string()),
        ("#[sitemap(\"leave_out\")]", "a marking is a word, without quotes: on a route, the markings of the sitemap are".to_string()),
        ("#[sitemap(leave_out = true)]", "`leave_out` stands alone".to_string()),
        ("#[sitemap(signed_in(\"/app\"))]", format!("`signed_in` marks an area and stands on the enum, as in #[sitemap(signed_in(\"/address\"))] above `enum`, not on {route}")),
        ("#[sitemap(include, disallow)]", format!("{route} is marked both `include` and `disallow`, which say different things; a route has one of")),
        ("#[sitemap(include)] #[sitemap(leave_out)]", format!("{route} is marked both `include` and `leave_out`")),
        ("#[sitemap(leave_out)] #[sitemap(leave_out)]", format!("{route} is marked `leave_out` twice; write it once")),
        ("#[pre_render]", "the marking is missing: on a route, write #[pre_render(off)]".to_string()),
        ("#[pre_render(no)]", "`no` is not a marking; on a route, write #[pre_render(off)]".to_string()),
        ("#[pre_render(off(\"/app\"))]", format!("`off(\"/address\")` marks an area and stands on the enum, above `enum`, not on {route}")),
        ("#[pre_render(off = 1)]", "`off` stands alone".to_string()),
        ("#[pre_render(off, off)]", format!("{route} is marked #[pre_render(off)] twice")),
    ];
    for (marking, expected) in cases {
        let message = refused_on_route(marking);
        assert!(message.contains(&expected), "{marking}: {message}");
    }
}

#[test]
fn a_marking_where_it_has_no_meaning_is_refused() {
    let child = refusal(r#"enum Route { #[child("/shop")] #[sitemap(leave_out)] Shop { child: shop::Routes } }"#);
    assert!(child.contains("`Route::Shop` is a child router with routes of its own: mark those in `shop::Routes`, or mark the whole of it on this enum with #[sitemap(signed_in(\"/shop\"))]"), "{child}");
    let field = refusal(r#"enum Route { #[route("/:id")] Page { #[sitemap(leave_out)] id: String } }"#);
    assert!(field.contains("a marking stands on the route, not on one of its fields; move it above `Page`"), "{field}");
}

#[test]
fn what_is_no_route_enum_is_refused() {
    let structure = refusal("struct Route;");
    assert!(structure.contains("Sitemap is derived on the router's route enum, beside Routable, and `Route` is no enum"), "{structure}");
    let plain = refusal("enum Colour { Red }");
    assert!(plain.contains("`Colour::Red` has no #[route(\"/address\")] and no #[child(\"/address\")]"), "{plain}");
    let relative = refusal(r#"enum Route { #[route("home")] Home {} }"#);
    assert!(relative.contains("the address in #[route(\"home\")] does not start with `/`"), "{relative}");
    let childless = refusal(r#"enum Route { #[child("/shop")] Shop { inner: ShopRoute } }"#);
    assert!(childless.contains("the child router `Shop` has no field named `child`"), "{childless}");
}
