# CodeBrix.WebPlatform Blueprints: Components and forms

These recipes cover the pieces a page is built from. They start with the
frames the pages sit in - a signed-in frame with a sidebar on large screens and
a tab bar on phones, a console frame with tabs, a public frame with a phone
menu and a footer, and the skip link every frame carries - and go on to the
small shared components every page uses: cards with an actions slot, page
headers, badges, icons and a logo drawn as inline SVG, loading, empty and error
states, toasts in a live region, a one-line notice, a modal and a confirmation
dialog. The form recipes tie each field to its label, hint and error for
screen readers, check a form on submit, and build password fields, selects,
check boxes, radio groups, a colour picker, a segmented control and an on/off
switch; then one form serves both "new" and "edit", inline and in a dialog.
The charts are drawn in markup under a Content-Security-Policy that refuses
inline styles, and the display formatting they use is plain Rust tested
natively.

The later sections are for a site of several frontend applications: shared
components that take a tone and every word as a prop (a navigation bar, a
footer, a section renderer), loading marks and overlays drawn in markup and
CSS so they play before any WebAssembly piece has arrived, a carousel of
stills for browsers without WebGPU, the controls laid around a GPU canvas,
and pictures drawn in code from one geometry. Reach for this file when you
are building the screens of an application, when a control must work with a
keyboard and a screen reader, or when several applications must share one
look. Blocks introduced by `// Pattern` show a technique no application in
this repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Hold the signed-in pages in a responsive frame: sidebar, top bar and tab bar](#hold-the-signed-in-pages-in-a-responsive-frame-sidebar-top-bar-and-tab-bar)
- [Lay out a console with a sidebar on large screens and tabs on small ones](#lay-out-a-console-with-a-sidebar-on-large-screens-and-tabs-on-small-ones)
- [Frame the public pages with a navigation bar, a phone menu and a footer](#frame-the-public-pages-with-a-navigation-bar-a-phone-menu-and-a-footer)
- [Add a skip link and a focusable main region to every layout](#add-a-skip-link-and-a-focusable-main-region-to-every-layout)
- [Keep the page pieces and class strings in one ui module](#keep-the-page-pieces-and-class-strings-in-one-ui-module)
- [Build a card with an optional heading row and an actions slot](#build-a-card-with-an-optional-heading-row-and-an-actions-slot)
- [Put a page header, an error alert and badges in shared components](#put-a-page-header-an-error-alert-and-badges-in-shared-components)
- [Map an enum to a coloured badge](#map-an-enum-to-a-coloured-badge)
- [Pass a block of markup to a component as a prop](#pass-a-block-of-markup-to-a-component-as-a-prop)
- [Drive a long content page from constant data with in-page anchors](#drive-a-long-content-page-from-constant-data-with-in-page-anchors)
- [Draw a consistent icon set as inline SVG from an enum](#draw-a-consistent-icon-set-as-inline-svg-from-an-enum)
- [Draw each icon as one SVG path looked up from its name](#draw-each-icon-as-one-svg-path-looked-up-from-its-name)
- [Draw the logo as inline SVG coloured with Tailwind classes](#draw-the-logo-as-inline-svg-coloured-with-tailwind-classes)
- [Show loading, empty and error states with small shared components](#show-loading-empty-and-error-states-with-small-shared-components)
- [Show the notices in a live region that dismisses each one by itself](#show-the-notices-in-a-live-region-that-dismisses-each-one-by-itself)
- [Announce a confirmation or an error with the right live role](#announce-a-confirmation-or-an-error-with-the-right-live-role)
- [Write a modal that closes on Escape, the backdrop and its close button](#write-a-modal-that-closes-on-escape-the-backdrop-and-its-close-button)
- [Ask before deleting, show the server's refusal and offer an alternative](#ask-before-deleting-show-the-servers-refusal-and-offer-an-alternative)
- [Tie each form field to its label, hint and error for screen readers](#tie-each-form-field-to-its-label-hint-and-error-for-screen-readers)
- [Check a form on submit and tie each message to its field](#check-a-form-on-submit-and-tie-each-message-to-its-field)
- [Add a password field with a show and hide button](#add-a-password-field-with-a-show-and-hide-button)
- [Help password managers on a change-password form](#help-password-managers-on-a-change-password-form)
- [Offer a select field and a checkbox that write into signals](#offer-a-select-field-and-a-checkbox-that-write-into-signals)
- [Group a select's options under headings with optgroup](#group-a-selects-options-under-headings-with-optgroup)
- [Build a check box with a hint and a set of radio choices](#build-a-check-box-with-a-hint-and-a-set-of-radio-choices)
- [Build a colour picker as a radio group of swatches](#build-a-colour-picker-as-a-radio-group-of-swatches)
- [Offer a choice of grouping as a segmented radio group](#offer-a-choice-of-grouping-as-a-segmented-radio-group)
- [Make an accessible on/off switch with a busy state](#make-an-accessible-onoff-switch-with-a-busy-state)
- [Fill a form's signals from an optional existing item](#fill-a-forms-signals-from-an-optional-existing-item)
- [Reuse one form inline and in a dialog](#reuse-one-form-inline-and-in-a-dialog)
- [Keep an archived parent selectable only for the item that already uses it](#keep-an-archived-parent-selectable-only-for-the-item-that-already-uses-it)
- [Frame the sign-in and register pages in one shared card](#frame-the-sign-in-and-register-pages-in-one-shared-card)
- [Lay a settings page out as titled sections](#lay-a-settings-page-out-as-titled-sections)
- [Draw a column chart in inline SVG without inline styles](#draw-a-column-chart-in-inline-svg-without-inline-styles)
- [Draw charts with Tailwind classes instead of inline styles](#draw-charts-with-tailwind-classes-instead-of-inline-styles)
- [Chart a report's periods including the empty ones, with the figures in a table too](#chart-a-reports-periods-including-the-empty-ones-with-the-figures-in-a-table-too)
- [Summarise a report in tiles, a ranked bar list and a table with a total row](#summarise-a-report-in-tiles-a-ranked-bar-list-and-a-table-with-a-total-row)
- [Keep display formatting in pure functions](#keep-display-formatting-in-pure-functions)
- [Format and parse times as m:ss.mmm](#format-and-parse-times-as-mssmmm)
- [Give a ticking value a spoken form for screen readers](#give-a-ticking-value-a-spoken-form-for-screen-readers)
- [Leave motion out for visitors who ask for reduced motion](#leave-motion-out-for-visitors-who-ask-for-reduced-motion)
- [Give shared components a tone instead of letting them guess the application](#give-shared-components-a-tone-instead-of-letting-them-guess-the-application)
- [Build one navigation bar every application can use, with every word a prop](#build-one-navigation-bar-every-application-can-use-with-every-word-a-prop)
- [Share one footer between applications, with words passed in or a default](#share-one-footer-between-applications-with-words-passed-in-or-a-default)
- [Render backend content sections through one renderer that varies their layout](#render-backend-content-sections-through-one-renderer-that-varies-their-layout)
- [Draw a loading mark that animates in CSS and stands still under reduced motion](#draw-a-loading-mark-that-animates-in-css-and-stands-still-under-reduced-motion)
- [Cover a GPU canvas with a loading overlay that follows the real stages and fades into the first frame](#cover-a-gpu-canvas-with-a-loading-overlay-that-follows-the-real-stages-and-fades-into-the-first-frame)
- [Show a carousel of still pictures where the browser has no WebGPU](#show-a-carousel-of-still-pictures-where-the-browser-has-no-webgpu)
- [Lay out a player's controls in page markup around the canvas](#lay-out-a-players-controls-in-page-markup-around-the-canvas)
- [Build one scene window with a control bar, keys and stable heights](#build-one-scene-window-with-a-control-bar-keys-and-stable-heights)
- [Define a mark's geometry once and draw it as SVG at any size](#define-a-marks-geometry-once-and-draw-it-as-svg-at-any-size)
- [Organise vector illustrations as code: a data model, primitives, scenes and a key registry](#organise-vector-illustrations-as-code-a-data-model-primitives-scenes-and-a-key-registry)
- [Turn a drawing into inline SVG in one component, with gradient ids no two drawings share](#turn-a-drawing-into-inline-svg-in-one-component-with-gradient-ids-no-two-drawings-share)

## Related blueprints

- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - the packaged Tailwind, the class-name rule these components follow, and the shared theme the shared components consume
- [BLUEPRINTS-ListsFiltersAndDashboards.md](BLUEPRINTS-ListsFiltersAndDashboards.md) - the list pages, filters, pager and dashboard built from these components
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the signals, resources and toasts behind the loading states and forms
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the standard error body whose field messages the forms show
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - the routes the frames and navigation bars link to
- [BLUEPRINTS-BrowserInterop.md](BLUEPRINTS-BrowserInterop.md) - the browser calls behind reduced motion, focus and scroll locking
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - the shared crate the cross-application components live in
- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - the lazily loaded pieces the loading marks and overlays stand in for
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - component topics no sample shows yet, such as a focus trap in a dialog and optimistic updates

---

## Page frames and navigation

### Hold the signed-in pages in a responsive frame: sidebar, top bar and tab bar

**When you want this.** The signed-in part of the site works on phones and on
large screens: a fixed sidebar from the `lg` width up, a sticky top bar and a
bottom tab bar below it.

**The shape.** A `NavItem` list (route, long label, short label, icon) drives
both the sidebar and the tab bar. `use_route::<Route>()` gives the current
route, compared with each item's route to pick the active classes. The page
itself renders through `Outlet::<Route>` inside `main`. The tab bar takes the
first five items; Account is reached from the top bar.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
struct NavItem {
    route: Route,
    label: &'static str,
    short: &'static str,
    icon: IconName,
}

fn nav_items() -> [NavItem; 6] {
    [
        NavItem { route: Route::Dashboard {}, label: "Dashboard", short: "Home", icon: IconName::Dashboard },
        NavItem { route: Route::TimeLog {}, label: "Time", short: "Time", icon: IconName::Clock },
        NavItem { route: Route::Clients {}, label: "Clients", short: "Clients", icon: IconName::Building },
        NavItem { route: Route::Projects {}, label: "Projects", short: "Projects", icon: IconName::Folder },
        NavItem { route: Route::Reports {}, label: "Reports", short: "Reports", icon: IconName::Chart },
        NavItem { route: Route::Account {}, label: "Account", short: "Account", icon: IconName::User },
    ]
}

const SIDE_LINK: &str = "group flex min-h-10 items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium text-slate-600 transition-colors hover:bg-slate-100 hover:text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600";
const SIDE_LINK_ACTIVE: &str = "group flex min-h-10 items-center gap-3 rounded-lg bg-indigo-50 px-3 py-2 text-sm font-semibold text-indigo-700 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600";
const TAB_LINK: &str = "flex min-h-14 flex-col items-center justify-center gap-1 text-[11px] font-medium text-slate-500 hover:text-slate-800 focus-visible:outline-2 focus-visible:outline-offset-[-4px] focus-visible:outline-indigo-600";
const TAB_LINK_ACTIVE: &str = "flex min-h-14 flex-col items-center justify-center gap-1 text-[11px] font-semibold text-indigo-700 focus-visible:outline-2 focus-visible:outline-offset-[-4px] focus-visible:outline-indigo-600";
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
/// The frame itself, mounted only while someone is signed in, so the hubs it holds connect only
/// then.
#[component]
fn SignedInShell(user: UserResponse) -> Element {
    let route = use_route::<Route>();
    let changes = use_app_hubs();
    let live = changes.use_state();
    let initials = format::initials(&user.first_name, &user.last_name);
    let full_name = user.full_name();

    rsx! {
        div { class: "min-h-dvh bg-slate-50",
            a {
                href: "#app-content",
                class: "sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-[70] focus:rounded-lg focus:bg-white focus:px-4 focus:py-2 focus:text-sm focus:font-semibold focus:text-indigo-700 focus:shadow-lg",
                "Skip to content"
            }
            // Sidebar (large screens).
            aside { class: "hidden border-r border-slate-200 bg-white lg:fixed lg:inset-y-0 lg:flex lg:w-64 lg:flex-col",
                div { class: "flex h-16 shrink-0 items-center border-b border-slate-100 px-5",
                    Link {
                        to: Route::Dashboard {},
                        class: "-m-1 rounded-lg p-1 focus-visible:outline-2 focus-visible:outline-indigo-600",
                        Logo {}
                    }
                }
                TimerChip { class: "mx-3 mt-4" }
                nav { class: "flex-1 space-y-1 overflow-y-auto px-3 py-5", "aria-label": "App",
                    p { class: "px-3 pb-2 text-xs font-semibold tracking-wide text-slate-400 uppercase", "Workspace" }
                    for item in nav_items() {
                        Link {
                            key: "{item.label}",
                            class: if route == item.route { SIDE_LINK_ACTIVE } else { SIDE_LINK },
                            to: item.route.clone(),
                            Icon {
                                name: item.icon,
                                class: if route == item.route { "size-5 text-indigo-600" } else { "size-5 text-slate-400 group-hover:text-slate-600" },
                            }
                            "{item.label}"
                        }
                    }
                }
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
            main { id: "app-content", class: "lg:pl-64", tabindex: "-1",
                div { class: "mx-auto max-w-6xl px-4 pt-6 pb-28 sm:px-6 lg:px-8 lg:pt-10 lg:pb-12",
                    Outlet::<Route> {}
                }
            }
            // Bottom tab bar (phones and tablets). Account is reached from the top bar.
            nav {
                class: "fixed inset-x-0 bottom-0 z-30 border-t border-slate-200 bg-white/95 pb-[env(safe-area-inset-bottom)] backdrop-blur lg:hidden",
                "aria-label": "App",
                div { class: "mx-auto grid max-w-lg grid-cols-5",
                    for item in nav_items().into_iter().take(5) {
                        Link {
                            key: "{item.label}",
                            class: if route == item.route { TAB_LINK_ACTIVE } else { TAB_LINK },
                            to: item.route.clone(),
                            Icon {
                                name: item.icon,
                                class: if route == item.route { "size-6 text-indigo-600" } else { "size-6 text-slate-400" },
                            }
                            "{item.short}"
                        }
                    }
                }
            }
```

**Watch for.**
- The tab bar adds `pb-[env(safe-area-inset-bottom)]` for phones with a home
  indicator, and the content gets bottom padding (`pb-28`) so the bar never
  covers it.
- The class strings are whole literals (no string building), so Tailwind finds
  every class in the source.

### Lay out a console with a sidebar on large screens and tabs on small ones

**When you want this.** An administration application wants a fixed sidebar
on a desktop and, on a phone, the same navigation as a scrolling row of tabs
under the top bar.

**The shape.** One `nav_items()` list feeds both. The sidebar is an `aside`
hidden below `lg` and fixed at `lg` with a set width; the content column is
padded by that width at `lg`; the top bar holds a brand only below `lg` and a
second `nav` of tabs only below `lg`. The active item is the one whose route
equals `use_route::<Route>()`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/layout.rs
            aside { class: "hidden border-r border-white/10 bg-zinc-900 lg:fixed lg:inset-y-0 lg:flex lg:w-64 lg:flex-col",
                div { class: "flex h-16 shrink-0 items-center border-b border-white/10 px-5", Brand {} }
                nav { class: "flex-1 space-y-1 overflow-y-auto px-3 py-5", "aria-label": "Admin",
                    p { class: "px-3 pb-2 text-xs font-semibold tracking-widest text-zinc-400 uppercase", "Manage" }
                    for item in nav_items() {
                        Link {
                            key: "{item.label}",
                            to: item.route.clone(),
                            class: if route == item.route { SIDE_LINK_ACTIVE } else { SIDE_LINK },
                            Icon { name: item.icon, class: if route == item.route { "size-5 text-cyan-400" } else { "size-5 text-zinc-500 group-hover:text-zinc-300" } }
                            "{item.label}"
                        }
                    }
                }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/layout.rs
                    nav { class: "border-t border-white/5 px-2 sm:px-4 lg:hidden", "aria-label": "Admin",
                        div { class: "-mb-px flex overflow-x-auto",
                            for item in nav_items() {
                                Link {
                                    key: "{item.label}",
                                    to: item.route.clone(),
                                    class: if route == item.route { TAB_ACTIVE } else { TAB },
                                    "{item.label}"
                                }
                            }
                        }
                    }
```

**Watch for.**
- Both navs carry `aria-label: "Admin"`; only one is visible at a time.
- The "All applications" link back to the root application is a plain anchor
  in both places (an icon-only one with an `aria-label` on small screens).

### Frame the public pages with a navigation bar, a phone menu and a footer

**When you want this.** The marketing side of the site has a top navigation
with sign-in on the right, a menu button on phones, and a footer.

**The shape.** `PublicLayout` reads the session to show either "Open the app"
or "Sign in" and "Register". A `menu_open` signal shows the phone menu; the
toggle button carries `aria-expanded`, `aria-controls` and a label that says
what it will do. Each phone menu link closes the menu in its `onclick`. The
footer links the site's third-party notices file at a fixed address.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/public.rs
#[component]
pub fn PublicLayout() -> Element {
    let route = use_route::<Route>();
    let mut menu_open = use_signal(|| false);
    let signed_in = matches!(*SESSION.read(), Session::SignedIn(_));

    let links = [
        (Route::Features {}, "Features"),
        (Route::Tour {}, "Tour"),
        (Route::About {}, "About"),
    ];

    rsx! {
        div { class: "flex min-h-dvh flex-col bg-white",
            a {
                href: "#main-content",
                class: "sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-[70] focus:rounded-lg focus:bg-white focus:px-4 focus:py-2 focus:text-sm focus:font-semibold focus:text-indigo-700 focus:shadow-lg",
                "Skip to content"
            }
            header { class: "sticky top-0 z-40 border-b border-slate-200/80 bg-white/90 backdrop-blur",
                div { class: "mx-auto flex h-16 max-w-6xl items-center justify-between gap-3 px-4 sm:px-6 lg:px-8",
                    Link {
                        to: Route::Home {},
                        class: "-m-1 rounded-lg p-1 focus-visible:outline-2 focus-visible:outline-indigo-600",
                        Logo {}
                        span { class: "sr-only", " home" }
                    }
                    nav { class: "hidden items-center gap-1 md:flex", "aria-label": "Main",
                        for (target, label) in links.iter().cloned() {
                            Link {
                                key: "{label}",
                                class: if route == target { NAV_LINK_ACTIVE } else { NAV_LINK },
                                to: target,
                                "{label}"
                            }
                        }
                    }
                    div { class: "flex items-center gap-1 sm:gap-2",
                        if signed_in {
                            Link { to: Route::Dashboard {}, class: BTN_PRIMARY,
                                "Open the app"
                                Icon { name: IconName::ArrowRight, class: "size-4" }
                            }
                        } else {
                            Link { to: "/sign-in", class: BTN_GHOST, "Sign in" }
                            Link { to: Route::Register {}, class: REGISTER_BUTTON, "Register" }
                        }
                        button {
                            r#type: "button",
                            class: "{BTN_ICON} md:hidden",
                            "aria-expanded": if menu_open() { "true" } else { "false" },
                            "aria-controls": "mobile-menu",
                            "aria-label": if menu_open() { "Close menu" } else { "Open menu" },
                            onclick: move |_| menu_open.toggle(),
                            Icon { name: if menu_open() { IconName::Close } else { IconName::Menu }, class: "size-6" }
                        }
                    }
                }
                if menu_open() {
                    div { id: "mobile-menu", class: "border-t border-slate-200 bg-white px-4 pt-2 pb-4 shadow-lg md:hidden",
                        nav { class: "flex flex-col gap-1", "aria-label": "Main",
                            Link {
                                class: if route == (Route::Home {}) { MOBILE_LINK_ACTIVE } else { MOBILE_LINK },
                                to: Route::Home {},
                                onclick: move |_| menu_open.set(false),
                                "Home"
                            }
                            for (target, label) in links.iter().cloned() {
                                Link {
                                    key: "{label}",
                                    class: if route == target { MOBILE_LINK_ACTIVE } else { MOBILE_LINK },
                                    to: target,
                                    onclick: move |_| menu_open.set(false),
                                    "{label}"
                                }
                            }
                        }
                        if !signed_in {
                            div { class: "mt-3 grid grid-cols-2 gap-2 border-t border-slate-100 pt-4",
                                Link { to: "/sign-in", onclick: move |_| menu_open.set(false), class: "inline-flex min-h-10 items-center justify-center rounded-lg px-4 text-sm font-semibold text-slate-700 ring-1 ring-slate-300 ring-inset hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-indigo-600", "Sign in" }
                                Link { to: Route::Register {}, onclick: move |_| menu_open.set(false), class: BTN_PRIMARY, "Register" }
                            }
                        }
                    }
                }
            }
            main { id: "main-content", class: "flex-1", tabindex: "-1",
                Outlet::<Route> {}
            }
            WorldClocks {}
            Footer {}
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/public.rs
                div {
                    h2 { class: "text-sm font-semibold text-slate-900", "About" }
                    ul { class: "mt-3 space-y-1 text-sm",
                        li { Link { to: Route::About {}, class: "inline-flex min-h-10 items-center text-slate-600 hover:text-slate-900", "How it is built" } }
                        li { a { href: "/THIRD-PARTY-NOTICES.txt", class: "inline-flex min-h-10 items-center text-slate-600 hover:text-slate-900", "Third-party notices" } }
                    }
                }
```

**Watch for.**
- `Link { to: "/sign-in" }` uses a plain path where the route needs a field
  (`SignIn { next }`) the link has no value for.
- The world clocks band in the layout holds a public hub for as long as a
  public page is shown (see "Declare a public hub that answers once and
  pushes a message" in BLUEPRINTS-LiveUpdates-HubsAndClients.md).
- The footer's link to `/THIRD-PARTY-NOTICES.txt` is a plain anchor: the
  notices file is served by the site, not a route of the frontend.

### Add a skip link and a focusable main region to every layout

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
and `public.rs` (`#app-content` and `#main-content`); all three
ApplicationSplitter layouts

**When you want this.** Keyboard and screen-reader users should be able to
jump past the header and navigation straight to the page content.

**The shape.** The first element of the layout is an anchor to `#content`,
visually hidden until focused (`sr-only focus:not-sr-only ...`); the page area
is `main { id: "content", tabindex: "-1" }` with the focus outline removed.
The `tabindex` lets `main` take the focus when the link is followed. WorkSite
does the same in both of its frames, with an id per frame; its signed-in frame
is shown in "Hold the signed-in pages in a responsive frame: sidebar, top bar
and tab bar".

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/layout.rs
            a {
                href: "#content",
                class: "sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50 focus:rounded-md focus:bg-cyan-400 focus:px-4 focus:py-2 focus:text-sm focus:font-semibold focus:text-zinc-950",
                "Skip to content"
            }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/layout.rs
                main { id: "content", tabindex: "-1", class: "focus:outline-none",
                    div { class: "mx-auto max-w-6xl px-4 py-8 sm:px-6 lg:px-8", Outlet::<Route> {} }
                }
```

**Watch for.**
- A plain `href: "#content"` anchor inside a named application stays on the
  page; it is not a route.

## Reusable components

### Keep the page pieces and class strings in one ui module

**Also seen in.** WorkSite's `frontend/src/components/` folder.

**When you want this.** Every page repeats a heading, titled panels, rows of
controls and the same button and read-out styles, and the site allows only
Tailwind classes (no inline styles).

**The shape.** Small `#[component]` functions taking `children: Element`
(`PageHead`, `Panel`, `Row`), and `pub const` class strings for buttons,
read-outs and canvases. Keeping the class strings whole in the Rust source is
also what lets Tailwind find them.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/ui.rs
/// A page's title and what it shows.
#[component]
pub fn PageHead(title: String, children: Element) -> Element {
    rsx! {
        h1 { class: "text-2xl font-semibold text-white", "{title}" }
        div { class: "mt-2 max-w-3xl space-y-2 text-sm text-slate-300", {children} }
    }
}

/// A titled group of controls and read-outs.
#[component]
pub fn Panel(title: String, children: Element) -> Element {
    rsx! {
        section { class: "mt-4 rounded-lg bg-slate-900 p-4 ring-1 ring-white/10",
            h2 { class: "text-base font-semibold text-white", "{title}" }
            div { class: "mt-2 space-y-1", {children} }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/ui.rs
/// The class of a button.
pub const BUTTON: &str = "rounded-md bg-sky-700 px-3 py-1 text-sm text-white hover:bg-sky-600 disabled:bg-slate-600";

/// The class of a quieter button.
pub const BUTTON_QUIET: &str = "rounded-md bg-slate-800 px-3 py-1 text-sm text-slate-100 ring-1 ring-white/10 hover:bg-slate-700";

/// The class of a line of numbers.
pub const READOUT: &str = "font-mono text-xs text-slate-300";

/// The class of a canvas: a size from the page's CSS (the surface follows the displayed size).
pub const CANVAS: &str = "aspect-video w-full touch-none select-none rounded-lg ring-1 ring-white/10 focus-visible:outline-2 focus-visible:outline-sky-400";

/// A row of controls.
#[component]
pub fn Row(children: Element) -> Element {
    rsx! { div { class: "flex flex-wrap items-center gap-2", {children} } }
}
```

**Watch for.**
- The canvas class gives the canvas its size from CSS (`aspect-video w-full`);
  the drawing surface follows the displayed size. `touch-none select-none`
  keep touch drags and selection from scrolling or selecting while the canvas
  takes input, and `focus-visible:` shows keyboard focus.

**See also.** "Show the pictures only where WebGPU works" in
BLUEPRINTS-Building3DApplications.md; "Keep the design's class lists as named
constants written out in full" in BLUEPRINTS-StylingAndTheming.md.

### Build a card with an optional heading row and an actions slot

**Also seen in.** ApplicationSplitter's `frontends/admin/src/components/ui.rs`
(`Panel`, the same shape in the dark look)

**When you want this.** Most blocks of a page are cards with a title, a line
of description and controls at the right of the heading; some have none of
these.

**The shape.** The component takes `Option<String>` title and description, a
`#[props(default)]` extra class, an `actions: Option<Element>` slot and
`children`. The heading row is drawn only when there is a title or actions.
Callers pass actions as `actions: rsx! { ... }`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/ui.rs
/// A white card with an optional heading row.
#[component]
pub fn Card(
    title: Option<String>,
    description: Option<String>,
    #[props(default)] class: String,
    /// Controls shown at the right of the heading row.
    actions: Option<Element>,
    children: Element,
) -> Element {
    rsx! {
        section { class: "{CARD} {class}",
            if title.is_some() || actions.is_some() {
                div { class: "flex flex-wrap items-start justify-between gap-3 border-b border-gray-100 px-4 py-4 sm:px-6",
                    div { class: "min-w-0",
                        if let Some(title) = title {
                            h2 { class: "text-base font-semibold text-gray-900", "{title}" }
                        }
                        if let Some(description) = description {
                            p { class: "mt-0.5 text-sm text-gray-600", "{description}" }
                        }
                    }
                    if let Some(actions) = actions {
                        div { class: "flex flex-wrap items-center gap-2", {actions} }
                    }
                }
            }
            {children}
        }
    }
}
```

A caller with an actions slot:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/overview.rs
        Card {
            title: "Latest orders",
            description: "The five most recent; all of them are on the Orders page.",
            actions: rsx! {
                Link { to: Route::Orders { query: String::new() }, class: "{LINK} inline-flex items-center gap-1 text-sm",
                    "View all orders"
                    Icon { name: IconName::ArrowRight, class: "size-4" }
                }
            },
```

### Put a page header, an error alert and badges in shared components

**Also seen in.** every signed-in page

**When you want this.** Signed-in pages share a title row with actions on the
right, forms share an error box, and lists show small coloured labels.

**The shape.** `PageHeader` takes a title, an optional description and
children (the actions). `FormAlert` is a `role="alert"` box above a form.
`ColorDot`, `ClientBadge`, `MutedPill` and `BillablePill` are tiny components
over the colour helpers; the colour classes come from `util::colors`, never
from string building.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/ui.rs
/// An error message above a form.
#[component]
pub fn FormAlert(message: String) -> Element {
    rsx! {
        div {
            class: "flex gap-3 rounded-lg bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200 ring-inset",
            role: "alert",
            Icon { name: IconName::Alert, class: "mt-0.5 size-5 text-red-500" }
            p { "{message}" }
        }
    }
}

/// The title row of an app page, with optional actions on the right.
#[component]
pub fn PageHeader(title: String, description: Option<String>, children: Element) -> Element {
    rsx! {
        div { class: "flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between",
            div { class: "min-w-0",
                h1 { class: "text-2xl font-bold tracking-tight text-slate-900 sm:text-3xl", "{title}" }
                if let Some(description) = description {
                    p { class: "mt-1 text-sm text-slate-500", "{description}" }
                }
            }
            div { class: "flex shrink-0 flex-wrap items-center gap-2", {children} }
        }
    }
}

/// A dot in a client's colour.
#[component]
pub fn ColorDot(color: String) -> Element {
    rsx! {
        span {
            class: "{colors::dot_class(&color)} inline-block size-2.5 shrink-0 rounded-full",
            "aria-hidden": "true",
        }
    }
}

/// A client's name in a badge of the client's colour.
#[component]
pub fn ClientBadge(name: String, color: String) -> Element {
    rsx! {
        span {
            class: "{colors::badge_classes(&color)} inline-flex max-w-full items-center gap-1.5 truncate rounded-md px-2 py-0.5 text-xs font-medium ring-1 ring-inset",
            ColorDot { color: color.clone() }
            span { class: "truncate", "{name}" }
        }
    }
}

/// A small grey label such as "Archived".
#[component]
pub fn MutedPill(label: String) -> Element {
    rsx! {
        span { class: "inline-flex items-center rounded-md bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600 ring-1 ring-slate-500/10 ring-inset",
            "{label}"
        }
    }
}

/// "Billable" / "Non-billable" label.
#[component]
pub fn BillablePill(billable: bool) -> Element {
    rsx! {
        if billable {
            span { class: "inline-flex items-center gap-1 rounded-md bg-emerald-50 px-2 py-0.5 text-xs font-medium text-emerald-700 ring-1 ring-emerald-600/20 ring-inset",
                Icon { name: IconName::Dollar, class: "size-3" }
                "Billable"
            }
        } else {
            span { class: "inline-flex items-center rounded-md bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600 ring-1 ring-slate-500/10 ring-inset",
                "Non-billable"
            }
        }
    }
}
```

### Map an enum to a coloured badge

**Also seen in.** ApplicationSplitter's `frontends/admin/src/components/ui.rs`
(`Badge` with a `Tone` enum) and the admin `pages/audit.rs` and `users.rs`

**When you want this.** A status from the backend should show as a small
coloured label, the colours chosen in one place.

**The shape.** A component takes the generated enum, matches it to a complete
class string, and shows the enum's `Display` text; a dot in `bg-current`
repeats the colour without adding meaning by colour alone.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/ui.rs
/// An order's status as a coloured badge.
#[component]
pub fn StatusBadge(status: OrderStatus) -> Element {
    let class = match status {
        OrderStatus::Pending => "bg-amber-50 text-amber-800 ring-amber-600/30",
        OrderStatus::Paid => "bg-sky-50 text-sky-800 ring-sky-600/30",
        OrderStatus::Shipped => "bg-emerald-50 text-emerald-800 ring-emerald-600/30",
        OrderStatus::Cancelled => "bg-gray-100 text-gray-700 ring-gray-500/30",
    };
    rsx! {
        span { class: "inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-medium ring-1 ring-inset {class}",
            span { class: "size-1.5 rounded-full bg-current", "aria-hidden": "true" }
            "{status}"
        }
    }
}
```

### Pass a block of markup to a component as a prop

**Also seen in.** `src/pages/public/auth_frame.rs` (`footer`)

**When you want this.** A repeated layout (a tour stop: number, title, text,
then a figure with a caption) whose one varying part is arbitrary markup.

**The shape.** The component declares a prop of type `Element` besides
`children`; the caller fills it with `rsx! { ... }`. The component places it
inside a `figure` with a `figcaption`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/tour.rs
#[component]
fn TourStop(number: u32, title: String, text: String, figure: Element, caption: String) -> Element {
    rsx! {
        section { class: "grid items-center gap-8 lg:grid-cols-[1fr_1.8fr] lg:gap-12",
            div {
                span { class: "flex size-9 items-center justify-center rounded-full bg-indigo-600 text-sm font-bold text-white", "{number}" }
                h2 { class: "mt-4 text-2xl font-bold tracking-tight text-slate-900 sm:text-3xl", "{title}" }
                p { class: "mt-4 text-base leading-7 text-slate-600", "{text}" }
            }
            figure {
                {figure}
                figcaption { class: "mt-4 text-center text-sm text-slate-500", "{caption}" }
            }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/tour.rs
            TourStop {
                number: 5,
                title: "On a phone",
                text: "The same app on a small screen. A tab bar at the bottom reaches every section, lists turn into cards, and forms slide up from the bottom of the screen.",
                figure: rsx! {
                    PhoneShot {
                        src: SHOT_MOBILE.to_string(),
                        alt: "WorkSite on a phone: the dashboard in a single column with the tab bar at the bottom.",
                    }
                },
                caption: "The dashboard on a phone.",
            }
            Estimator {}
```

### Drive a long content page from constant data with in-page anchors

**When you want this.** A features page with many similar sections and a row
of links to jump to each one.

**The shape.** A `const` array of plain structs holds the content; the page
loops over it twice, once for a `nav` of `#fragment` links and once for the
sections, each with an `id` made by a small `anchor` function.
`scroll-mt-24` keeps a section's heading clear of the sticky header when
jumped to, and the `scroll-smooth` class on `<html>` (put there at startup)
animates the jump.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/features.rs
struct Feature {
    icon: IconName,
    title: &'static str,
    summary: &'static str,
    points: &'static [&'static str],
}

const FEATURES: [Feature; 7] = [
    Feature {
        icon: IconName::Clock,
        title: "Time log",
        summary: "The heart of WorkSite: a list of what you worked on, when, and for how long.",
        points: &[
            "Add an entry with a project, a date, the hours and a description.",
            "Type hours as a decimal (1.5) or as hours and minutes (1:30).",
            "Each entry is billable or not, starting from the project's default.",
            "Filter by preset or custom date range, by client, by project and by billable status.",
            "See the total hours of everything that matches, not just the page in view.",
            "Edit an entry in place, or delete it after a confirmation.",
        ],
    },
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/features.rs
#[component]
pub fn Features() -> Element {
    rsx! {
        PageTitle { title: "Features" }
        section { class: "bg-linear-to-b from-indigo-50/70 to-white",
            div { class: "mx-auto max-w-6xl px-4 pt-14 pb-10 sm:px-6 sm:pt-20 lg:px-8",
                p { class: "text-sm font-semibold text-indigo-600", "Features" }
                h1 { class: "mt-2 max-w-3xl text-4xl font-bold tracking-tight text-balance text-slate-900 sm:text-5xl",
                    "What WorkSite can do"
                }
                p { class: "mt-5 max-w-2xl text-lg leading-8 text-slate-600",
                    "A complete, focused time log for client work: record hours, keep clients and projects in order, and report on any period."
                }
                nav { class: "mt-8 flex flex-wrap gap-2", "aria-label": "Features on this page",
                    for feature in FEATURES.iter() {
                        a {
                            key: "{feature.title}",
                            href: "#{anchor(feature.title)}",
                            class: "inline-flex min-h-10 items-center gap-2 rounded-full bg-white px-4 text-sm font-medium text-slate-700 shadow-sm ring-1 ring-slate-200 hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-indigo-600",
                            Icon { name: feature.icon, class: "size-4 text-indigo-600" }
                            "{feature.title}"
                        }
                    }
                }
            }
        }
        div { class: "mx-auto max-w-6xl space-y-6 px-4 pb-20 sm:px-6 lg:px-8",
            for feature in FEATURES.iter() {
                section {
                    key: "{feature.title}",
                    id: "{anchor(feature.title)}",
                    class: "scroll-mt-24 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm sm:p-8 lg:grid lg:grid-cols-[1fr_1.4fr] lg:gap-10",
                    div {
                        div { class: "flex size-11 items-center justify-center rounded-xl bg-indigo-600 text-white shadow-sm",
                            Icon { name: feature.icon, class: "size-6" }
                        }
                        h2 { class: "mt-4 text-xl font-semibold text-slate-900", "{feature.title}" }
                        p { class: "mt-2 text-sm leading-6 text-slate-600", "{feature.summary}" }
                    }
                    ul { class: "mt-6 space-y-3 text-sm leading-6 text-slate-700 lg:mt-0",
                        for point in feature.points.iter() {
                            CheckItem { key: "{point}", text: *point }
                        }
                    }
                }
            }
            div { class: "flex flex-col items-center gap-3 pt-8 text-center sm:flex-row sm:justify-center",
                Link { to: Route::Register {}, class: BTN_PRIMARY, "Create an account" }
                Link { to: Route::Tour {}, class: BTN_SECONDARY, "Take the tour" }
            }
        }
    }
}

/// A fragment id such as `accounts-and-security`.
fn anchor(title: &str) -> String {
    title
        .to_lowercase()
        .split(|c: char| !c.is_ascii_alphanumeric())
        .filter(|s| !s.is_empty())
        .collect::<Vec<_>>()
        .join("-")
}
```

**Watch for.** These are plain `a { href: "#..." }` links, not router
`Link`s: they move within the page.

## Icons and marks drawn in markup

### Draw a consistent icon set as inline SVG from an enum

**Also seen in.** every layout, page and component

**When you want this.** The application needs a few dozen line icons, sized
and coloured by the surrounding text, with no icon font and no extra requests.

**The shape.** An `IconName` enum and one `Icon` component that draws the
24 x 24 SVG frame (stroke `currentColor`, `aria-hidden`, `focusable="false"`)
and asks a private `icon_body(name)` function for the paths. The size and
colour come in as Tailwind classes.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/icons.rs
//! Line icons drawn as inline SVG (24 x 24, stroked with the current text colour). Decorative
//! by default: give the surrounding control an accessible name.

use dioxus::prelude::*;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum IconName {
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/icons.rs
/// Renders an icon. `class` sets its size and colour, for example `"size-5 text-slate-400"`.
#[component]
pub fn Icon(name: IconName, #[props(default = "size-5".to_string())] class: String) -> Element {
    rsx! {
        svg {
            class: "{class} shrink-0",
            view_box: "0 0 24 24",
            fill: "none",
            stroke: "currentColor",
            "stroke-width": "1.75",
            "stroke-linecap": "round",
            "stroke-linejoin": "round",
            "aria-hidden": "true",
            "focusable": "false",
            {icon_body(name)}
        }
    }
}

fn icon_body(name: IconName) -> Element {
    match name {
        IconName::Dashboard => rsx! {
            rect { x: "3", y: "3", width: "7", height: "9", rx: "1.5" }
            rect { x: "14", y: "3", width: "7", height: "5", rx: "1.5" }
            rect { x: "14", y: "12", width: "7", height: "9", rx: "1.5" }
            rect { x: "3", y: "16", width: "7", height: "5", rx: "1.5" }
        },
        IconName::Clock => rsx! {
            circle { cx: "12", cy: "12", r: "9" }
            path { d: "M12 7v5l3.5 2" }
        },
```

**Watch for.** Icons are decorative: give the button or link around them an
accessible name (`"aria-label": "Sign out"`), as the layouts do.

**See also.** "Draw each icon as one SVG path looked up from its name" (the
same component with a table of path strings, for icons of one path each).

### Draw each icon as one SVG path looked up from its name

**Also seen in.** the `components/icons.rs` of each ApplicationSplitter frontend
(each with its own set)

**When you want this.** An application needs a small set of line icons with no
icon font, no image files and no JavaScript.

**The shape.** An `IconName` enum lists the icons; a function maps each to an
SVG path string; an `Icon` component draws a 24 x 24 `svg` stroked with
`currentColor`, sized and coloured by a class prop with a default. Icons are
decorative (`aria-hidden`, `focusable="false"`): the control around them carries
the accessible name.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/src/components/icons.rs
/// Draws an icon; `class` sets its size and colour, for example `"size-5 text-slate-500"`.
#[component]
pub fn Icon(name: IconName, #[props(default = "size-5".to_string())] class: String) -> Element {
    rsx! {
        svg {
            class: "{class} shrink-0",
            view_box: "0 0 24 24",
            fill: "none",
            stroke: "currentColor",
            "stroke-width": "1.75",
            "stroke-linecap": "round",
            "stroke-linejoin": "round",
            "aria-hidden": "true",
            "focusable": "false",
            path { d: path_of(name) }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/src/components/icons.rs
fn path_of(name: IconName) -> &'static str {
    match name {
        IconName::Layers => "M12 3 2 8l10 5 10-5-10-5zM2 13l10 5 10-5M2 17.5l10 5 10-5",
        IconName::Server => "M4 4h16v6H4zM4 14h16v6H4zM8 7h.01M8 17h.01",
        IconName::Scissors => "M6 9a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM6 21a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM20 4 8.1 15.9M14.5 14.5 20 20M8.1 8.1 12 12",
        IconName::ArrowRight => "M5 12h14M13 6l6 6-6 6",
        IconName::Check => "M5 12.5l4.5 4.5L19 7",
        IconName::Home => "M3 10.5 12 3l9 7.5M5 9v11h14V9",
        IconName::Chart => "M5 20V11M12 20V5M19 20v-6M3 20h18",
        IconName::Shield => "M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6l8-3z",
    }
}
```

**See also.** "Draw a consistent icon set as inline SVG from an enum" (icons of
several elements each, drawn by a function that returns markup).

### Draw the logo as inline SVG coloured with Tailwind classes

**Also seen in.** `assets/favicon.svg` (the same mark as a file)

**When you want this.** A logo that follows the theme's colours, scales with a
size class and costs no request.

**The shape.** A component renders `svg` with `fill-*` and `stroke-*` Tailwind
classes instead of colour attributes, `aria-hidden` and `focusable: "false"`;
the size comes in as a class with a default. A second component pairs it with
the word mark.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/logo.rs
//! The WorkSite mark (a clock face on a rounded square) and word mark.

use dioxus::prelude::*;

#[component]
pub fn LogoMark(#[props(default = "size-8".to_string())] class: String) -> Element {
    rsx! {
        svg {
            class,
            view_box: "0 0 32 32",
            "aria-hidden": "true",
            "focusable": "false",
            rect { x: "0", y: "0", width: "32", height: "32", rx: "8", class: "fill-indigo-600" }
            path { d: "M0 20h32v4a8 8 0 0 1-8 8H8a8 8 0 0 1-8-8z", class: "fill-indigo-700" }
            circle {
                cx: "16",
                cy: "16",
                r: "9",
                fill: "none",
                class: "stroke-white",
                "stroke-width": "2.5",
            }
            path {
                d: "M16 11.5V16l3.25 2",
                fill: "none",
                class: "stroke-white",
                "stroke-width": "2.5",
                "stroke-linecap": "round",
                "stroke-linejoin": "round",
            }
        }
    }
}

/// Mark and name side by side.
#[component]
pub fn Logo(#[props(default)] inverted: bool) -> Element {
    rsx! {
        span { class: "inline-flex items-center gap-2.5",
            LogoMark { class: "size-8" }
            span {
                class: if inverted { "text-lg font-bold tracking-tight text-white" } else { "text-lg font-bold tracking-tight text-slate-900" },
                "WorkSite"
            }
        }
    }
}
```

## Loading states, notices and dialogs

### Show loading, empty and error states with small shared components

**Also seen in.** every list page (`src/pages/app/*.rs`)

**When you want this.** Every section that loads data has the same four
states: waiting, nothing there, failed, and the data. They should look and
announce themselves the same everywhere.

**The shape.** `LoadingState` (a polite live region with a spinner),
`SkeletonRows` (pulsing placeholders shaped like the list), `EmptyState` (an
icon, a sentence and an optional call to action passed as children) and
`ErrorState` (`role="alert"`, the error's sentence and a "Try again" button
that calls the page's retry handler, usually a resource's `restart`).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/ui.rs
/// A small spinning ring in the current text colour.
#[component]
pub fn Spinner(#[props(default = "size-4".to_string())] class: String) -> Element {
    rsx! {
        svg {
            class: "{class} animate-spin",
            view_box: "0 0 24 24",
            fill: "none",
            "aria-hidden": "true",
            circle {
                class: "opacity-25",
                cx: "12",
                cy: "12",
                r: "9.5",
                stroke: "currentColor",
                "stroke-width": "3",
            }
            path {
                class: "opacity-90",
                d: "M12 2.5a9.5 9.5 0 0 1 9.5 9.5",
                stroke: "currentColor",
                "stroke-width": "3",
                "stroke-linecap": "round",
            }
        }
    }
}

/// A centred spinner with a caption, for a section that is waiting for data.
#[component]
pub fn LoadingState(#[props(default = "Loading\u{2026}".to_string())] label: String) -> Element {
    rsx! {
        div {
            class: "flex flex-col items-center justify-center gap-3 px-6 py-14 text-sm text-slate-500",
            role: "status",
            "aria-live": "polite",
            Spinner { class: "size-6 text-indigo-600" }
            span { "{label}" }
        }
    }
}

/// Grey placeholder blocks shaped like a list, shown while a list loads.
#[component]
pub fn SkeletonRows(#[props(default = 4)] rows: usize) -> Element {
    rsx! {
        div { class: "divide-y divide-slate-100", role: "status", "aria-label": "Loading",
            for i in 0..rows {
                div { key: "{i}", class: "flex items-center gap-4 px-4 py-4 sm:px-6",
                    div { class: "size-9 shrink-0 animate-pulse rounded-full bg-slate-100" }
                    div { class: "flex-1 space-y-2",
                        div { class: "h-3 w-2/5 animate-pulse rounded bg-slate-100" }
                        div { class: "h-3 w-1/4 animate-pulse rounded bg-slate-100" }
                    }
                    div { class: "h-3 w-12 animate-pulse rounded bg-slate-100" }
                }
            }
        }
    }
}

/// Shown when a list has nothing in it. `children` is an optional call to action.
#[component]
pub fn EmptyState(icon: IconName, title: String, message: String, children: Element) -> Element {
    rsx! {
        div { class: "flex flex-col items-center px-6 py-14 text-center",
            div { class: "flex size-12 items-center justify-center rounded-full bg-indigo-50 text-indigo-600",
                Icon { name: icon, class: "size-6" }
            }
            h3 { class: "mt-4 text-base font-semibold text-slate-900", "{title}" }
            p { class: "mt-1 max-w-sm text-sm text-slate-500", "{message}" }
            div { class: "mt-6 flex flex-wrap justify-center gap-3", {children} }
        }
    }
}

/// Shown when loading failed, with a retry button.
#[component]
pub fn ErrorState(message: String, onretry: EventHandler<()>) -> Element {
    rsx! {
        div { class: "flex flex-col items-center px-6 py-14 text-center", role: "alert",
            div { class: "flex size-12 items-center justify-center rounded-full bg-red-50 text-red-600",
                Icon { name: IconName::Alert, class: "size-6" }
            }
            h3 { class: "mt-4 text-base font-semibold text-slate-900", "Could not load this" }
            p { class: "mt-1 max-w-sm text-sm text-slate-500", "{message}" }
            button {
                r#type: "button",
                class: "{BTN_SECONDARY} mt-6",
                onclick: move |_| onretry.call(()),
                "Try again"
            }
        }
    }
}
```

**See also.** "Load a list with use_resource and render all four states" in
BLUEPRINTS-StateAndDataFlow.md.

### Show the notices in a live region that dismisses each one by itself

**When you want this.** The toasts should be announced by screen readers,
stay out of the way of clicks, and go after a few seconds.

**The shape.** `Toaster` is rendered once by the root component, outside the
router. It is a polite live region with `pointer-events-none`; each toast
re-enables pointer events. Each `ToastItem` spawns, in `use_hook`, a task that
sleeps with the shared crate's `browser::sleep_ms` and then dismisses it; the
task is the component's, so it ends if the toast is dismissed first. An error
toast takes `role="alert"`, the others `role="status"`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/toaster.rs
//! Renders the toast notices from `state::toast` in a polite live region.

use codebrix_webplatform::browser;
use dioxus::prelude::*;

use crate::components::icons::{Icon, IconName};
use crate::state::toast::{self, Toast, ToastKind, TOASTS};

/// How long a notice stays before it goes by itself.
const TOAST_MS: i32 = 5000;

#[component]
pub fn Toaster() -> Element {
    let toasts = TOASTS.read().clone();
    rsx! {
        div {
            class: "pointer-events-none fixed inset-x-0 top-0 z-[60] flex flex-col items-center gap-2 px-4 pt-4 sm:items-end sm:px-6 sm:pt-6",
            "aria-live": "polite",
            "aria-atomic": "false",
            for item in toasts {
                ToastItem { key: "{item.id}", toast: item.clone() }
            }
        }
    }
}

#[component]
fn ToastItem(toast: Toast) -> Element {
    let id = toast.id;
    use_hook(move || {
        spawn(async move {
            browser::sleep_ms(TOAST_MS).await;
            toast::dismiss(id);
        })
    });
    let (icon, icon_class, role) = match toast.kind {
        ToastKind::Success => (IconName::Check, "size-5 text-emerald-600", "status"),
        ToastKind::Error => (IconName::Alert, "size-5 text-red-600", "alert"),
        ToastKind::Info => (IconName::Info, "size-5 text-indigo-600", "status"),
        ToastKind::Warning => (IconName::Alert, "size-5 text-amber-600", "status"),
    };
    rsx! {
        div {
            class: "pointer-events-auto flex w-full max-w-sm items-start gap-3 rounded-xl bg-white p-4 shadow-lg ring-1 ring-slate-900/10",
            role,
            div {
                class: match toast.kind {
                    ToastKind::Success => "flex size-8 shrink-0 items-center justify-center rounded-full bg-emerald-50",
                    ToastKind::Error => "flex size-8 shrink-0 items-center justify-center rounded-full bg-red-50",
                    ToastKind::Info => "flex size-8 shrink-0 items-center justify-center rounded-full bg-indigo-50",
                    ToastKind::Warning => "flex size-8 shrink-0 items-center justify-center rounded-full bg-amber-50",
                },
                Icon { name: icon, class: icon_class }
            }
            p { class: "flex-1 pt-1 text-sm font-medium text-slate-800", "{toast.message}" }
            button {
                r#type: "button",
                class: "-m-1 flex size-10 shrink-0 cursor-pointer items-center justify-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-600 focus-visible:outline-2 focus-visible:outline-indigo-600",
                "aria-label": "Dismiss",
                onclick: move |_| toast::dismiss(id),
                Icon { name: IconName::Close, class: "size-4" }
            }
        }
    }
}
```

### Announce a confirmation or an error with the right live role

**When you want this.** After an action, one line under the page header says
what happened - quietly for a confirmation, urgently for an error.

**The shape.** One `Notice` component with an `error` flag switches its id,
classes, icon and `role` (`"status"` or `"alert"`). The page keeps the notice
as `Option<(String, bool)>` in a signal.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/components/ui.rs
/// A one-line confirmation or error under a page header.
#[component]
pub fn Notice(message: String, #[props(default)] error: bool) -> Element {
    rsx! {
        div {
            id: if error { "notice-error" } else { "notice" },
            class: if error { "flex items-start gap-3 rounded-lg bg-red-400/10 px-4 py-3 text-sm text-red-200 ring-1 ring-red-400/30 ring-inset" } else { "flex items-start gap-3 rounded-lg bg-cyan-400/10 px-4 py-3 text-sm text-cyan-100 ring-1 ring-cyan-400/30 ring-inset" },
            role: if error { "alert" } else { "status" },
            Icon { name: if error { IconName::Alert } else { IconName::Check }, class: if error { "mt-0.5 size-5 text-red-300" } else { "mt-0.5 size-5 text-cyan-300" } }
            p { "{message}" }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/users.rs
            if let Some((message, error)) = notice() {
                Notice { message, error }
            }
```

### Write a modal that closes on Escape, the backdrop and its close button

**Also seen in.** every page that edits something (`src/pages/app/*.rs`)

**When you want this.** Forms for adding and editing, and confirmations: a
bottom sheet on phones and a centred dialog on larger screens.

**The shape.** `Modal` takes a title, an optional description, an `onclose`
handler, the children and an optional `wide` flag. The outer element handles
`Escape`; the backdrop's click and the close button call `onclose` too. It
locks page scrolling for as long as it is mounted. Focus moves in from the
content (a field with `autofocus`, or the confirmation's Cancel button).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/modal.rs
//! Dialogs: a general modal (a bottom sheet on phones, centred on larger screens) and a
//! confirmation dialog for destructive actions.

use dioxus::prelude::*;

use crate::components::icons::{Icon, IconName};
use crate::components::ui::{FormAlert, Spinner, BTN_DANGER, BTN_ICON, BTN_SECONDARY};
use crate::platform;

/// A modal dialog. Escape, the close button and a click on the backdrop all call `onclose`.
/// The page behind does not scroll while it is open. The content moves focus into the dialog
/// (form fields with `autofocus`, the confirmation dialog's Cancel button).
#[component]
pub fn Modal(
    title: String,
    description: Option<String>,
    onclose: EventHandler<()>,
    children: Element,
    #[props(default)] wide: bool,
) -> Element {
    use_hook(|| platform::set_scroll_lock(true));
    use_drop(|| platform::set_scroll_lock(false));
    rsx! {
        div {
            class: "fixed inset-0 z-50 flex items-end justify-center sm:items-center sm:p-6",
            onkeydown: move |e: KeyboardEvent| {
                if e.key() == Key::Escape {
                    e.stop_propagation();
                    onclose.call(());
                }
            },
            div {
                class: "absolute inset-0 bg-slate-900/50 backdrop-blur-[2px]",
                "aria-hidden": "true",
                onclick: move |_| onclose.call(()),
            }
            div {
                class: if wide { "relative flex max-h-[92dvh] w-full flex-col overflow-hidden rounded-t-2xl bg-white shadow-2xl ring-1 ring-slate-900/5 focus:outline-none sm:max-w-2xl sm:rounded-2xl" } else { "relative flex max-h-[92dvh] w-full flex-col overflow-hidden rounded-t-2xl bg-white shadow-2xl ring-1 ring-slate-900/5 focus:outline-none sm:max-w-lg sm:rounded-2xl" },
                role: "dialog",
                "aria-modal": "true",
                "aria-labelledby": "modal-title",
                tabindex: "-1",
                div { class: "flex items-start justify-between gap-4 border-b border-slate-100 px-5 py-4 sm:px-6",
                    div { class: "min-w-0",
                        h2 { id: "modal-title", class: "text-lg font-semibold text-slate-900", "{title}" }
                        if let Some(description) = description {
                            p { class: "mt-0.5 text-sm text-slate-500", "{description}" }
                        }
                    }
                    button {
                        r#type: "button",
                        class: "{BTN_ICON} -mt-1 -mr-2",
                        "aria-label": "Close",
                        onclick: move |_| onclose.call(()),
                        Icon { name: IconName::Close }
                    }
                }
                div { class: "overflow-y-auto px-5 py-5 pb-[max(1.25rem,env(safe-area-inset-bottom))] sm:px-6", {children} }
            }
        }
    }
}
```

**Watch for.** The dialog is `role="dialog"` with `aria-modal` and
`aria-labelledby` pointing at the title's id; only one modal is open at a time
in WorkSite, so the fixed id `modal-title` is enough.

### Ask before deleting, show the server's refusal and offer an alternative

**Also seen in.** the clients and projects pages (409 "Archive it instead.")

**When you want this.** A destructive action needs a confirmation, the server
may refuse it with a reason worth showing, and a softer action (archive) should
be one click away when it does.

**The shape.** `ConfirmDialog` wraps `Modal`. It takes the busy flag and the
error text from the page, disables every button while busy, refuses to close
while busy, and shows an extra button only when both an
`alternative_label` and an `onalternative` handler are given. The Cancel button
takes the focus when it mounts, so Enter never deletes by accident.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/modal.rs
/// Asks before something is deleted. Shows the server's answer (for example the 409 "Archive it
/// instead.") when the action fails.
#[component]
pub fn ConfirmDialog(
    title: String,
    message: String,
    confirm_label: String,
    busy: bool,
    error: Option<String>,
    onconfirm: EventHandler<()>,
    oncancel: EventHandler<()>,
    /// An extra action offered when the action failed, such as "Archive instead".
    alternative_label: Option<String>,
    onalternative: Option<EventHandler<()>>,
) -> Element {
    rsx! {
        Modal { title: title.clone(), onclose: move |_| if !busy { oncancel.call(()) },
            div { class: "space-y-4",
                div { class: "flex gap-4",
                    div { class: "flex size-10 shrink-0 items-center justify-center rounded-full bg-red-50 text-red-600",
                        Icon { name: IconName::Trash, class: "size-5" }
                    }
                    p { class: "pt-2 text-sm text-slate-600", "{message}" }
                }
                if let Some(error) = error {
                    FormAlert { message: error }
                }
                div { class: "flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end",
                    button {
                        r#type: "button",
                        class: BTN_SECONDARY,
                        disabled: busy,
                        onmounted: move |e: MountedEvent| async move {
                            let _ = e.set_focus(true).await;
                        },
                        onclick: move |_| oncancel.call(()),
                        "Cancel"
                    }
                    if let (Some(label), Some(handler)) = (alternative_label, onalternative) {
                        button {
                            r#type: "button",
                            class: BTN_SECONDARY,
                            disabled: busy,
                            onclick: move |_| handler.call(()),
                            Icon { name: IconName::Archive, class: "size-4" }
                            "{label}"
                        }
                    }
                    button {
                        r#type: "button",
                        class: BTN_DANGER,
                        disabled: busy,
                        "aria-busy": if busy { "true" } else { "false" },
                        onclick: move |_| onconfirm.call(()),
                        if busy {
                            Spinner {}
                        }
                        "{confirm_label}"
                    }
                }
            }
        }
    }
}
```

**Watch for.** `onmounted` with `set_focus(true)` needs the `mounted` feature of
`dioxus` in `Cargo.toml`.

**See also.** "Offer "Archive instead" when the server refuses a delete" in
BLUEPRINTS-ListsFiltersAndDashboards.md (the page that fills `alternative_label`
and `onalternative`).

## Form fields tied to their labels and errors

### Tie each form field to its label, hint and error for screen readers

**Also seen in.** every form page

**When you want this.** Forms whose fields show a hint or an error under them,
announce the error, and mark themselves invalid, without repeating that markup
in every form.

**The shape.** Field components (`TextField`, `PasswordField`, `TextArea`,
`SelectField`, `CheckboxField`) take an `id`, a `label` and a `Signal` of the
value, plus an optional `error` and `hint`. A private helper picks the id of
the describing element (`<id>-error` wins over `<id>-hint`); `FieldFooter`
renders that element. The input carries `aria-invalid` and
`aria-describedby`, and switches to the invalid class list. Each field writes
straight into the signal it was handed on `oninput`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/form.rs
//! Labelled form fields. Each ties its label to its input, shows a hint or an error under it,
//! and marks itself `aria-invalid` with the message as its description when there is an error.

use dioxus::prelude::*;

use crate::components::icons::{Icon, IconName};
use crate::components::ui::{INPUT, INPUT_INVALID, LABEL};
use crate::util::colors;

/// The id of the element that describes field `id` (its error or its hint).
fn described_by(id: &str, error: &Option<String>, hint: &Option<String>) -> Option<String> {
    if error.is_some() {
        Some(format!("{id}-error"))
    } else if hint.is_some() {
        Some(format!("{id}-hint"))
    } else {
        None
    }
}

#[component]
fn FieldFooter(id: String, error: Option<String>, hint: Option<String>) -> Element {
    rsx! {
        if let Some(error) = error {
            p { id: "{id}-error", class: "mt-1.5 flex items-start gap-1.5 text-sm text-red-600",
                Icon { name: IconName::Alert, class: "mt-0.5 size-4" }
                span { "{error}" }
            }
        } else if let Some(hint) = hint {
            p { id: "{id}-hint", class: "mt-1.5 text-sm text-slate-500", "{hint}" }
        }
    }
}

/// A single-line text input.
#[component]
pub fn TextField(
    id: String,
    label: String,
    value: Signal<String>,
    #[props(default = "text".to_string())] input_type: String,
    error: Option<String>,
    hint: Option<String>,
    autocomplete: Option<String>,
    placeholder: Option<String>,
    inputmode: Option<String>,
    #[props(default)] required: bool,
    #[props(default)] disabled: bool,
    #[props(default)] autofocus: bool,
    /// Text after the label, such as "(optional)".
    label_note: Option<String>,
) -> Element {
    let mut value = value;
    let describedby = described_by(&id, &error, &hint);
    let invalid = error.is_some();
    let input_class = if invalid { INPUT_INVALID } else { INPUT };
    rsx! {
        div {
            label { r#for: "{id}", class: LABEL,
                "{label}"
                if let Some(note) = label_note {
                    span { class: "ml-1 font-normal text-slate-400", "{note}" }
                }
            }
            input {
                id: "{id}",
                name: "{id}",
                r#type: "{input_type}",
                class: input_class,
                value: "{value}",
                autocomplete,
                placeholder,
                inputmode,
                required,
                disabled,
                "aria-invalid": if invalid { "true" } else { "false" },
                "aria-describedby": describedby,
                onmounted: move |e: MountedEvent| async move {
                    if autofocus {
                        let _ = e.set_focus(true).await;
                    }
                },
                oninput: move |e: FormEvent| value.set(e.value()),
            }
            FieldFooter { id: id.clone(), error, hint }
        }
    }
}
```

**Watch for.**
- `autofocus` is done in `onmounted` with `set_focus(true)` rather than the
  HTML attribute, so focus moves when a modal's content mounts.
- The `value` prop is a `Signal<String>` owned by the page; the field only
  writes to it. The page reads all its signals when it submits.

### Check a form on submit and tie each message to its field

**Also seen in.** ApplicationSplitter's `frontends/admin/src/pages/users.rs`
(`InviteForm`) and `settings.rs`, and `frontends/home/src/pages/how_it_works.rs`
(`Feedback`)

**When you want this.** A form should check what was typed when it is
submitted, mark the fields that are wrong, and let a screen reader announce
each message with its field.

**The shape.** A `Problems` struct holds an `Option<String>` per field and is
produced by a plain `check` function. The form is `novalidate` (the page's own
messages, not the browser's) and its `onsubmit` calls `prevent_default()`,
stores the problems and only then acts. Each field switches between the
normal and invalid class lists, sets `aria-invalid`, and points
`aria-describedby` at the message's id only when there is a message (an
`Option` attribute is left out when `None`). A small `FieldError` component
renders the message.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
/// What is wrong with the form, per field.
#[derive(Clone, Debug, Default, PartialEq)]
struct Problems {
    customer: Option<String>,
    email: Option<String>,
    lines: Option<String>,
}

impl Problems {
    fn any(&self) -> bool {
        self.customer.is_some() || self.email.is_some() || self.lines.is_some()
    }
}

fn check(customer: &str, email: &str, quantities: &[u32]) -> Problems {
    Problems {
        customer: customer.is_empty().then(|| "Choose the customer the quote is for.".to_string()),
        email: if email.trim().is_empty() {
            Some("Enter the address the quote is sent to.".to_string())
        } else if !email.contains('@') || email.trim().ends_with('@') {
            Some("Enter an e-mail address such as name@example.com.".to_string())
        } else {
            None
        },
        lines: quantities.iter().all(|q| *q == 0).then(|| "Give at least one product a quantity.".to_string()),
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
    let submit = move |e: FormEvent| {
        e.prevent_default();
        let found = check(&customer(), &email(), &quantities.read());
        let failed = found.any();
        problems.set(found);
        if failed {
            saved.set(None);
        } else {
            saved.set(Some(format!("Q-{}-0142", browser::today().year)));
        }
    };
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
                            div {
                                label { r#for: "quote-email", class: LABEL, "Send to" }
                                input {
                                    id: "quote-email",
                                    r#type: "email",
                                    autocomplete: "email",
                                    class: if p.email.is_some() { INPUT_INVALID } else { INPUT },
                                    placeholder: "name@example.com",
                                    "aria-invalid": if p.email.is_some() { "true" } else { "false" },
                                    "aria-describedby": p.email.as_ref().map(|_| "quote-email-error"),
                                    value: "{email}",
                                    oninput: move |e| email.set(e.value()),
                                }
                                FieldError { id: "quote-email-error", message: p.email.clone() }
                            }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
/// The message under a field that is not right, or nothing.
#[component]
fn FieldError(id: String, message: Option<String>) -> Element {
    rsx! {
        if let Some(message) = message {
            p { id: "{id}", class: "mt-1.5 flex items-start gap-1.5 text-sm text-red-700",
                Icon { name: IconName::Alert, class: "mt-0.5 size-4" }
                span { "{message}" }
            }
        }
    }
}
```

**Watch for.**
- The sample's forms send nothing; a real one would call a generated POST
  where the sample sets `saved`.

**See also.** "Tie each form field to its label, hint and error for screen
readers" (the same ties made once inside reusable field components).

### Add a password field with a show and hide button

**Also seen in.** the sign-in, register and account pages

**When you want this.** Let the user check what they typed into a password
field.

**The shape.** A local `visible` signal switches the input's type between
`password` and `text`. The toggle button sits inside the field, carries
`aria-pressed` and a label that says what it will do, and swaps its icon.
`autocomplete` defaults to `current-password`; the register page passes
`new-password`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/form.rs
/// A password input with a button to show or hide what was typed.
#[component]
pub fn PasswordField(
    id: String,
    label: String,
    value: Signal<String>,
    error: Option<String>,
    hint: Option<String>,
    #[props(default = "current-password".to_string())] autocomplete: String,
    #[props(default)] disabled: bool,
) -> Element {
    let mut value = value;
    let mut visible = use_signal(|| false);
    let describedby = described_by(&id, &error, &hint);
    let invalid = error.is_some();
    let input_class = if invalid { INPUT_INVALID } else { INPUT };
    rsx! {
        div {
            label { r#for: "{id}", class: LABEL, "{label}" }
            div { class: "relative",
                input {
                    id: "{id}",
                    name: "{id}",
                    r#type: if visible() { "text" } else { "password" },
                    class: "{input_class} pr-12",
                    value: "{value}",
                    autocomplete: "{autocomplete}",
                    required: true,
                    disabled,
                    "aria-invalid": if invalid { "true" } else { "false" },
                    "aria-describedby": describedby,
                    oninput: move |e: FormEvent| value.set(e.value()),
                }
                button {
                    r#type: "button",
                    class: "absolute inset-y-0 right-0 flex w-11 cursor-pointer items-center justify-center rounded-r-lg text-slate-400 hover:text-slate-600 focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-indigo-600",
                    "aria-label": if visible() { "Hide password" } else { "Show password" },
                    "aria-pressed": if visible() { "true" } else { "false" },
                    onclick: move |_| visible.toggle(),
                    Icon { name: if visible() { IconName::EyeOff } else { IconName::Eye }, class: "size-5" }
                }
            }
            FieldFooter { id: id.clone(), error, hint }
        }
    }
}
```

### Help password managers on a change-password form

**Also seen in.** `src/components/form.rs` (`PasswordField`'s `autocomplete`)

**When you want this.** A change-password form should let a password manager
offer to save the new password for the right account.

**The shape.** A hidden, read-only `username` input with
`autocomplete="username"` and the user's name as its value, taken out of the
tab order and hidden from assistive technology; the new-password fields use
`autocomplete: "new-password"`. On success the fields are cleared.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/account.rs
const PASSWORD_FIELDS: [&str; 2] = ["currentPassword", "newPassword"];

#[component]
fn PasswordSection(username: String) -> Element {
    let mut current = use_signal(String::new);
    let mut new_password = use_signal(String::new);
    let mut confirm = use_signal(String::new);
    let mut busy = use_signal(|| false);
    let mut form_error = use_signal(|| None::<String>);
    let mut errors = use_signal(|| [None::<String>, None, None]);

    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let checks = [
            if current().is_empty() { Some("Enter your current password.".to_string()) } else { None },
            validate::password(&new_password()).err(),
            validate::password_confirmation(&new_password(), &confirm()).err(),
        ];
        let ok = checks.iter().all(Option::is_none);
        errors.set(checks);
        form_error.set(None);
        if !ok {
            return;
        }
        let body = ChangePasswordRequest { current_password: current(), new_password: new_password() };
        busy.set(true);
        spawn(async move {
            let result = api::auth::change_password(&body).await;
            busy.set(false);
            match result {
                Ok(()) => {
                    toast::success("Password changed. Your other sessions have been signed out.");
                    current.set(String::new());
                    new_password.set(String::new());
                    confirm.set(String::new());
                    errors.set([None, None, None]);
                }
                Err(err) => {
                    let mut next = [None, None, None];
                    for (slot, field) in next.iter_mut().zip(PASSWORD_FIELDS) {
                        *slot = err.field(field);
                    }
                    errors.set(next);
                    form_error.set(Some(err.form_message(&PASSWORD_FIELDS)));
                }
            }
        });
    };

    let err = errors();
    rsx! {
        Section { title: "Password", description: "Changing your password signs you out everywhere else.",
            form { class: "space-y-5", novalidate: true, onsubmit: submit,
                // Tells password managers which account the new password belongs to.
                input {
                    r#type: "text",
                    name: "username",
                    class: "hidden",
                    autocomplete: "username",
                    value: "{username}",
                    readonly: true,
                    tabindex: "-1",
                    "aria-hidden": "true",
                }
                if let Some(message) = form_error() {
                    FormAlert { message }
                }
                PasswordField { id: "current-password", label: "Current password", value: current, error: err[0].clone() }
                div { class: "grid gap-5 sm:grid-cols-2",
                    PasswordField { id: "new-password", label: "New password", value: new_password, autocomplete: "new-password", error: err[1].clone(), hint: "At least 6 characters." }
                    PasswordField { id: "confirm-new-password", label: "Confirm new password", value: confirm, autocomplete: "new-password", error: err[2].clone() }
                }
```

**Watch for.** The server signs out the user's other sessions when the
password changes; they hear it through the session hub (see "Sign the page out
at once when the session ends in another tab" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md).

## Choices: selects, check boxes, radios and switches

### Offer a select field and a checkbox that write into signals

**Also seen in.** the time, projects and reports pages

**When you want this.** Choices from a list (a project, a grouping) and on/off
settings (billable) in forms and filter bars.

**The shape.** `SelectOption` is a value and a label. `SelectField` marks the
option equal to the signal's value as `selected`, writes the new value into
the signal on `onchange`, then calls an optional `on_change` handler, which
lets a page react (fill other fields, reset a page number). `hide_label` keeps
the label for screen readers only, for compact filter bars. `CheckboxField`
writes `e.checked()` into a `Signal<bool>`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/form.rs
/// One `<option>`: value and visible text.
#[derive(Clone, Debug, PartialEq)]
pub struct SelectOption {
    pub value: String,
    pub label: String,
}

impl SelectOption {
    pub fn new(value: impl Into<String>, label: impl Into<String>) -> Self {
        SelectOption {
            value: value.into(),
            label: label.into(),
        }
    }
}

/// A `<select>`. `on_change` runs after the value signal is updated.
#[component]
pub fn SelectField(
    id: String,
    label: String,
    value: Signal<String>,
    options: Vec<SelectOption>,
    error: Option<String>,
    hint: Option<String>,
    #[props(default)] disabled: bool,
    #[props(default)] hide_label: bool,
    on_change: Option<EventHandler<String>>,
) -> Element {
    let mut value = value;
    let describedby = described_by(&id, &error, &hint);
    let invalid = error.is_some();
    let input_class = if invalid { INPUT_INVALID } else { INPUT };
    let current = value();
    rsx! {
        div {
            label {
                r#for: "{id}",
                class: if hide_label { "sr-only" } else { LABEL },
                "{label}"
            }
            select {
                id: "{id}",
                name: "{id}",
                class: "{input_class} cursor-pointer pr-8",
                disabled,
                "aria-invalid": if invalid { "true" } else { "false" },
                "aria-describedby": describedby,
                onchange: move |e: FormEvent| {
                    let next = e.value();
                    value.set(next.clone());
                    if let Some(handler) = on_change {
                        handler.call(next);
                    }
                },
                for option in options {
                    option {
                        key: "{option.value}",
                        value: "{option.value}",
                        selected: option.value == current,
                        "{option.label}"
                    }
                }
            }
            FieldFooter { id: id.clone(), error, hint }
        }
    }
}

/// A checkbox with its label to the right and an optional description.
#[component]
pub fn CheckboxField(
    id: String,
    label: String,
    checked: Signal<bool>,
    description: Option<String>,
    #[props(default)] disabled: bool,
) -> Element {
    let mut checked = checked;
    rsx! {
        div { class: "flex items-start gap-3",
            div { class: "flex h-6 items-center",
                input {
                    id: "{id}",
                    name: "{id}",
                    r#type: "checkbox",
                    class: "size-4 cursor-pointer rounded border-slate-300 accent-indigo-600 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600",
                    checked: checked(),
                    disabled,
                    "aria-describedby": description.as_ref().map(|_| format!("{id}-description")),
                    onchange: move |e: FormEvent| checked.set(e.checked()),
                }
            }
            div { class: "text-sm leading-6",
                label { r#for: "{id}", class: "cursor-pointer font-medium text-slate-800", "{label}" }
                if let Some(ref description) = description {
                    p { id: "{id}-description", class: "text-slate-500", "{description}" }
                }
            }
        }
    }
}
```

### Group a select's options under headings with optgroup

**When you want this.** A project list is long and each project belongs to a
client; grouping by client makes it scannable.

**The shape.** A pure function groups the projects (already ordered by client
name by the API) into runs; the select renders an `optgroup` per client. When a
new entry's project changes, the billable box follows the project's default.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/entry_form.rs
const FIELDS: [&str; 5] = ["projectId", "workDate", "hours", "description", "isBillable"];

/// Projects grouped by client name, in the API's order (client name, then project name).
pub fn group_by_client(projects: &[Project]) -> Vec<(String, Vec<Project>)> {
    let mut groups: Vec<(String, Vec<Project>)> = Vec::new();
    for project in projects {
        match groups.last_mut() {
            Some((client, list)) if *client == project.client_name => list.push(project.clone()),
            _ => groups.push((project.client_name.clone(), vec![project.clone()])),
        }
    }
    groups
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/entry_form.rs
                div { class: "sm:col-span-2",
                    label { r#for: "{project_field_id}", class: LABEL, "Project" }
                    select {
                        id: "{project_field_id}",
                        class: "{project_select_class} cursor-pointer",
                        "aria-invalid": if err[0].is_some() { "true" } else { "false" },
                        onchange: move |e: FormEvent| {
                            let id = e.value();
                            if is_new {
                                if let Some(project) = projects_for_change.iter().find(|p| p.id == id) {
                                    billable.set(project.is_billable);
                                }
                            }
                            project_id.set(id);
                        },
                        for (client, list) in groups {
                            optgroup { key: "{client}", label: "{client}",
                                for project in list {
                                    option {
                                        key: "{project.id}",
                                        value: "{project.id}",
                                        selected: project.id == project_id(),
                                        if project.is_archived {
                                            "{project.name} (archived)"
                                        } else {
                                            "{project.name}"
                                        }
                                    }
                                }
                            }
                        }
                    }
                    if let Some(message) = err[0].clone() {
                        p { class: "mt-1.5 text-sm text-red-600", "{message}" }
                    }
                }
```

### Build a check box with a hint and a set of radio choices

**When you want this.** A settings form has yes/no options each with a line
of explanation, and one choice among a few values shown as selectable
labels.

**The shape.** A `Check` component takes an id, a label, a hint, the checked
state and an `EventHandler<bool>`; it ties the hint to the box with
`aria-describedby="{id}-hint"` and passes `e.checked()` up. Radio choices are a
`fieldset` with an `sr-only` legend, one `label` per value wrapping a radio
`input` that shares a `name`; the label's classes show which is chosen.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/settings.rs
/// A check box with its label and a line of explanation.
#[component]
fn Check(id: String, label: String, hint: String, checked: bool, onchange: EventHandler<bool>) -> Element {
    rsx! {
        div { class: "flex items-start gap-3",
            input {
                id: "{id}",
                r#type: "checkbox",
                class: CHECKBOX,
                checked,
                "aria-describedby": "{id}-hint",
                onchange: move |e| onchange.call(e.checked()),
            }
            div {
                label { r#for: "{id}", class: "cursor-pointer text-sm font-medium text-zinc-100", "{label}" }
                p { id: "{id}-hint", class: "text-sm text-zinc-400", "{hint}" }
            }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/settings.rs
                    fieldset { class: "border-t border-white/10 px-4 py-5 sm:px-6",
                        legend { class: "sr-only", "Keep the audit log for" }
                        p { class: "text-sm font-medium text-zinc-200", "aria-hidden": "true", "Keep the audit log for" }
                        div { class: "mt-3 flex flex-wrap gap-3",
                            for (value, text) in RETENTION {
                                label {
                                    key: "{value}",
                                    class: if retention() == value { "flex min-h-10 cursor-pointer items-center gap-2 rounded-md bg-cyan-400/10 px-3 text-sm text-cyan-100 ring-1 ring-cyan-400/50 ring-inset" } else { "flex min-h-10 cursor-pointer items-center gap-2 rounded-md bg-white/5 px-3 text-sm text-zinc-300 ring-1 ring-white/10 ring-inset hover:bg-white/10" },
                                    input {
                                        r#type: "radio",
                                        name: "retention",
                                        value: "{value}",
                                        class: "size-4 accent-cyan-400 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cyan-300",
                                        checked: retention() == value,
                                        onchange: move |_| { retention.set(value.to_string()); saved.set(false); },
                                    }
                                    "{text}"
                                }
                            }
                        }
                    }
```

**Watch for.**
- Every change also clears the "saved" notice (`saved.set(false)`), so the
  confirmation never describes values that have since changed.
- A dangerous action that the sample does not support is shown as a disabled
  button in a red section rather than left out.

### Build a colour picker as a radio group of swatches

**Also seen in.** the clients page (client colour)

**When you want this.** The user picks one of a fixed set of colours and the
choice should be keyboard-accessible like any radio group.

**The shape.** A `fieldset` with a `legend`; each swatch is a `label` holding
a visually hidden radio input (`peer sr-only`) and a coloured `span` that
draws the selection ring and a check mark. The focus outline is drawn on the
swatch with `peer-focus-visible:`. The colour's name is the swatch's `title`
and its hidden text.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/form.rs
fn swatch_ring(color: &str, selected: bool) -> &'static str {
    if selected {
        colors::selected_ring_class(color)
    } else {
        "ring-transparent"
    }
}

/// The client colour picker: a radio group of swatches.
#[component]
pub fn ColorPicker(id: String, label: String, value: Signal<String>) -> Element {
    let mut value = value;
    let current = value();
    rsx! {
        fieldset {
            legend { class: LABEL, "{label}" }
            div { class: "flex flex-wrap gap-2", role: "radiogroup",
                for color in colors::CLIENT_COLORS {
                    label {
                        key: "{color}",
                        class: "relative flex size-10 cursor-pointer items-center justify-center rounded-full",
                        title: colors::color_label(color),
                        input {
                            r#type: "radio",
                            name: "{id}",
                            value: color,
                            class: "peer sr-only",
                            checked: current == color,
                            onchange: move |_| value.set(color.to_string()),
                        }
                        span {
                            class: "{colors::dot_class(color)} {swatch_ring(color, current == color)} flex size-8 items-center justify-center rounded-full ring-2 ring-offset-2 ring-offset-white peer-focus-visible:outline-2 peer-focus-visible:outline-offset-4 peer-focus-visible:outline-indigo-600",
                            if current == color {
                                Icon { name: IconName::Check, class: "size-4 text-white" }
                            }
                        }
                        span { class: "sr-only", "{colors::color_label(color)}" }
                    }
                }
            }
        }
    }
}
```

### Offer a choice of grouping as a segmented radio group

**When you want this.** A small set of mutually exclusive views (group by
client, project, day, week, month) shown as one row of buttons.

**The shape.** A container with `role="radiogroup"` labelled by a visible
caption; each option is a `button` with `role="radio"` and `aria-checked`,
styled with one of two complete class constants. The options come from the
enum's `ALL` and its labels.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
const SEGMENT: &str = "inline-flex min-h-10 flex-1 cursor-pointer items-center justify-center rounded-md px-2 text-sm font-medium text-slate-600 sm:px-3 transition-colors hover:text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-indigo-600 sm:flex-none";
const SEGMENT_ACTIVE: &str = "inline-flex min-h-10 flex-1 cursor-pointer items-center justify-center rounded-md bg-white px-2 text-sm font-semibold text-indigo-700 sm:px-3 shadow-sm ring-1 ring-slate-200 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-indigo-600 sm:flex-none";
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
            section { class: "{CARD} space-y-5 p-4 sm:p-5", "aria-label": "Report settings",
                div {
                    p { id: "group-by-label", class: "mb-1.5 text-sm font-medium text-slate-700", "Group by" }
                    div { class: "flex w-full gap-1 overflow-x-auto rounded-lg bg-slate-100 p-1 sm:inline-flex sm:w-auto", role: "radiogroup", "aria-labelledby": "group-by-label",
                        for option in GroupBy::ALL {
                            button {
                                key: "{option.key()}",
                                r#type: "button",
                                role: "radio",
                                "aria-checked": if group_by() == option { "true" } else { "false" },
                                class: if group_by() == option { SEGMENT_ACTIVE } else { SEGMENT },
                                onclick: move |_| group_by.set(option),
                                "{option.label()}"
                            }
                        }
                    }
                }
```

### Make an accessible on/off switch with a busy state

**When you want this.** A table row has an on/off control that calls the
server; while the call runs, the control should be disabled and say so.

**The shape.** A `button` with `role="switch"`, `aria-checked` and an
`aria-label` naming what it does; `disabled` while busy (with a wait cursor);
a visible word beside the knob so the state is not shown by colour alone. The
click is forwarded through an `EventHandler<MouseEvent>`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/components/ui.rs
/// An on/off switch with a visible word beside the knob. `id` is the button's id.
#[component]
pub fn Switch(id: String, on: bool, label: String, #[props(default)] busy: bool, onclick: EventHandler<MouseEvent>) -> Element {
    rsx! {
        button {
            id: "{id}",
            r#type: "button",
            role: "switch",
            "aria-checked": if on { "true" } else { "false" },
            "aria-label": "{label}",
            disabled: busy,
            class: "group inline-flex min-h-9 cursor-pointer items-center gap-2.5 rounded-md px-1.5 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cyan-300 disabled:cursor-wait disabled:opacity-60",
            onclick: move |e| onclick.call(e),
            span { class: if on { "relative inline-flex h-5 w-9 shrink-0 items-center rounded-full bg-cyan-400 transition-colors" } else { "relative inline-flex h-5 w-9 shrink-0 items-center rounded-full bg-zinc-700 transition-colors" },
                span { class: if on { "inline-block size-4 translate-x-4.5 rounded-full bg-zinc-950 shadow transition-transform" } else { "inline-block size-4 translate-x-0.5 rounded-full bg-zinc-300 shadow transition-transform" } }
            }
            span { class: if on { "w-16 text-left font-medium text-cyan-300" } else { "w-16 text-left font-medium text-zinc-400" },
                if on { "Enabled" } else { "Disabled" }
            }
        }
    }
}
```

## New and edit forms, and form pages

### Fill a form's signals from an optional existing item

**Also seen in.** the projects page and the time entry form

**When you want this.** One form component serves both "New" and "Edit", and
each field starts from the item's value or a default.

**The shape.** The form takes `Option<Item>`. Each field's `use_signal`
initializer reads from a fresh clone of it (the closure moves what it
captures). A value from the server that the form constrains (the colour) is
normalised on the way in. The form also keeps a clone of the item
(`existing`), so the request it sends can carry what the form does not show
(`is_archived`) from the existing item.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
const FIELDS: [&str; 5] = ["name", "contactName", "contactEmail", "notes", "color"];

#[component]
fn ClientForm(client: Option<Client>, onsaved: EventHandler<Client>, oncancel: EventHandler<()>) -> Element {
    let existing = client.clone();
    let start = client.clone();
    let name = use_signal(|| start.as_ref().map(|c| c.name.clone()).unwrap_or_default());
    let start = client.clone();
    let contact_name = use_signal(|| start.as_ref().map(|c| c.contact_name.clone()).unwrap_or_default());
    let start = client.clone();
    let contact_email = use_signal(|| start.as_ref().map(|c| c.contact_email.clone()).unwrap_or_default());
    let start = client.clone();
    let notes = use_signal(|| start.as_ref().map(|c| c.notes.clone()).unwrap_or_default());
    let start = client.clone();
    let color = use_signal(|| {
        start
            .as_ref()
            .map(|c| colors::normalise(&c.color).to_string())
            .unwrap_or_else(|| colors::DEFAULT_CLIENT_COLOR.to_string())
    });
    let mut busy = use_signal(|| false);
    let mut form_error = use_signal(|| None::<String>);
    let mut errors = use_signal(|| [None::<String>, None, None, None, None]);
```

**Watch for.** The repeated `let start = client.clone();` is there because each
initializer closure takes its own copy.

### Reuse one form inline and in a dialog

**Also seen in.** the dashboard's quick-add (compact) and the time log's dialog

**When you want this.** The same entry form appears in a modal on one page and
inline on another, possibly twice on one page.

**The shape.** Props `compact` (inline layout, clears itself after each save)
and `id_prefix` (so element ids stay unique), and an optional `oncancel` (no
Cancel button inline). When editing an entry whose project is archived, the
form adds that project to the choices so the entry can still be saved.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/entry_form.rs
/// `projects` is every project the user may pick (active ones; the entry's own project is
/// added by the form when editing an entry of an archived project).
#[component]
pub fn TimeEntryForm(
    projects: Vec<Project>,
    entry: Option<TimeEntry>,
    today: Date,
    onsaved: EventHandler<TimeEntry>,
    oncancel: Option<EventHandler<()>>,
    /// The dashboard's inline layout, which also clears itself after each save.
    #[props(default)]
    compact: bool,
    /// Prefix for element ids, so two forms can be on one page.
    #[props(default = "entry".to_string())]
    id_prefix: String,
) -> Element {
    let editing = entry.clone();
    let available: Vec<Project> = projects.iter().filter(|p| !p.is_archived).cloned().collect();
    let mut choices = available.clone();
    if let Some(entry) = &editing {
        if !choices.iter().any(|p| p.id == entry.project_id) {
            if let Some(own) = projects.iter().find(|p| p.id == entry.project_id) {
                choices.push(own.clone());
            }
        }
    }

    let initial = editing.clone();
    let first_project = available.first().cloned();
    let mut project_id = use_signal(|| {
        initial
            .as_ref()
            .map(|e| e.project_id.clone())
            .or_else(|| first_project.as_ref().map(|p| p.id.clone()))
            .unwrap_or_default()
    });
    let initial = editing.clone();
    let work_date = use_signal(|| initial.as_ref().map(|e| e.work_date.to_iso()).unwrap_or_else(|| today.to_iso()));
    let initial = editing.clone();
    let mut hours = use_signal(|| initial.as_ref().map(|e| format::hours_compact(e.hours)).unwrap_or_default());
    let initial = editing.clone();
    let mut description = use_signal(|| initial.as_ref().map(|e| e.description.clone()).unwrap_or_default());
    let initial = editing.clone();
    let first_billable = first_project.as_ref().map(|p| p.is_billable).unwrap_or(true);
    let mut billable = use_signal(|| initial.as_ref().map(|e| e.is_billable).unwrap_or(first_billable));
    let mut busy = use_signal(|| false);
    let mut form_error = use_signal(|| None::<String>);
    let mut errors = use_signal(|| [None::<String>, None, None, None]);

    if choices.is_empty() {
        return rsx! {
            div { class: "rounded-lg border border-dashed border-slate-300 px-4 py-6 text-center text-sm text-slate-600",
                p { "Time is recorded against a project. Add a client and a project first." }
                p { class: "mt-2",
                    Link { to: Route::Projects {}, class: LINK, "Go to projects" }
                }
            }
        };
    }
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/entry_form.rs
    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let project_check = if project_id().is_empty() { Some("Choose a project.".to_string()) } else { None };
        let date = validate::work_date(&work_date(), today);
        let parsed_hours = validate::parse_hours(&hours());
        let description_check = validate::optional(&description(), validate::DESCRIPTION_MAX).err();
        errors.set([
            project_check.clone(),
            date.clone().err(),
            parsed_hours.clone().err(),
            description_check.clone(),
        ]);
        form_error.set(None);
        let (Ok(date), Ok(parsed_hours), None, None) = (date, parsed_hours, project_check, description_check) else {
            return;
        };
        let body = TimeEntryRequest {
            project_id: project_id(),
            work_date: date,
            hours: parsed_hours,
            description: description().trim().to_string(),
            is_billable: billable(),
        };
        let entry_id = entry_id.clone();
        busy.set(true);
        spawn(async move {
            let result = match &entry_id {
                Some(id) => api::time_entries::update(id, &body).await,
                None => api::time_entries::create(&body).await,
            };
            busy.set(false);
            match result {
                Ok(saved) => {
                    toast::success(if entry_id.is_some() {
                        "Entry updated.".to_string()
                    } else {
                        format!("Added {} to {}.", format::hours_label(saved.hours), saved.project_name)
                    });
                    if compact {
                        hours.set(String::new());
                        description.set(String::new());
                        errors.set([None, None, None, None]);
                    }
                    onsaved.call(saved);
                }
                Err(err) => {
                    let mut next = [None, None, None, None];
                    for (slot, field) in next.iter_mut().zip(FIELDS) {
                        *slot = err.field(field);
                    }
                    errors.set(next);
                    form_error.set(Some(err.form_message(&FIELDS[..4])));
                }
            }
        });
    };
```

**Watch for.**
- The local checks are gathered first, shown all at once, then destructured
  with `let (Ok(date), Ok(parsed_hours), None, None) = (...) else { return; }`
  so the request is built only from checked values.
- `form_message(&FIELDS[..4])` names only the fields the form shows; an error
  on `isBillable` goes to the alert.

### Keep an archived parent selectable only for the item that already uses it

**Also seen in.** `src/pages/app/entry_form.rs` and `src/pages/app/time.rs`
(an archived project for an existing entry)

**When you want this.** New items may only be created under active parents,
but editing an item whose parent was archived must still show and keep that
parent.

**The shape.** The form filters the choices to active parents plus the
item's current one, marks archived ones "(archived)", and picks the initial
choice from a default (the page's client filter) or the first choice.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/projects.rs
const FIELDS: [&str; 5] = ["clientId", "name", "description", "hourlyRate", "isBillable"];

#[component]
fn ProjectForm(
    project: Option<Project>,
    clients: Vec<Client>,
    default_client: String,
    onsaved: EventHandler<Project>,
    oncancel: EventHandler<()>,
) -> Element {
    let existing = project.clone();
    // Active clients, plus the project's own client if that one is archived.
    let current_client = project.as_ref().map(|p| p.client_id.clone()).unwrap_or_default();
    let choices: Vec<Client> = clients
        .iter()
        .filter(|c| !c.is_archived || c.id == current_client)
        .cloned()
        .collect();
    let first_choice = choices
        .iter()
        .find(|c| c.id == default_client)
        .or_else(|| choices.first())
        .map(|c| c.id.clone())
        .unwrap_or_default();

    let client_id = use_signal(|| first_choice);
    let start = project.clone();
    let name = use_signal(|| start.as_ref().map(|p| p.name.clone()).unwrap_or_default());
    let start = project.clone();
    let description = use_signal(|| start.as_ref().map(|p| p.description.clone()).unwrap_or_default());
    let start = project.clone();
    let rate = use_signal(|| start.as_ref().map(|p| format::rate_input(p.hourly_rate)).unwrap_or_default());
    let start = project.clone();
    let billable = use_signal(|| start.as_ref().map(|p| p.is_billable).unwrap_or(true));
    let mut busy = use_signal(|| false);
    let mut form_error = use_signal(|| None::<String>);
    let mut errors = use_signal(|| [None::<String>, None, None, None, None]);
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/projects.rs
    let err = errors();
    let is_new = project.is_none();
    let options: Vec<SelectOption> = choices
        .iter()
        .map(|c| SelectOption::new(c.id.clone(), if c.is_archived { format!("{} (archived)", c.name) } else { c.name.clone() }))
        .collect();
    rsx! {
        form { class: "space-y-5", novalidate: true, onsubmit: submit,
            if let Some(message) = form_error() {
                FormAlert { message }
            }
            SelectField { id: "project-client", label: "Client", value: client_id, options, error: err[0].clone() }
            TextField { id: "project-name", label: "Name", value: name, error: err[1].clone(), autofocus: true, required: true }
            TextArea { id: "project-description", label: "Description", label_note: "(optional)", value: description, error: err[2].clone() }
            TextField {
                id: "project-rate",
                label: "Hourly rate (USD)",
                label_note: "(optional)",
                value: rate,
                inputmode: "decimal",
                placeholder: "e.g. 95",
                error: err[3].clone(),
                hint: "Leave empty for no rate: hours on this project then carry no amount.",
            }
            CheckboxField {
                id: "project-billable",
                label: "Billable by default",
                checked: billable,
                description: "New time entries on this project start as billable. Each entry can still be changed.",
            }
```

**Watch for.** `let (true, Ok(hourly_rate)) = (ok, parsed_rate) else { return; }`
(in the submit handler between the two blocks) keeps the parsed rate for the request only when
every check passed.

### Frame the sign-in and register pages in one shared card

**Also seen in.** `src/pages/public/register.rs`

**When you want this.** Authentication pages share a look: a logo, a title, a
subtitle, the form in a card and a line underneath linking to the other page.

**The shape.** `AuthFrame` takes the title, subtitle, children (the form) and
a second `Element` prop, `footer`, which each page fills with `rsx!`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/auth_frame.rs
//! The centred card the sign-in and register pages share.

use dioxus::prelude::*;

use crate::components::logo::LogoMark;

#[component]
pub fn AuthFrame(title: String, subtitle: String, children: Element, footer: Element) -> Element {
    rsx! {
        section { class: "relative isolate overflow-hidden bg-slate-50 px-4 py-12 sm:py-20",
            div { class: "absolute inset-x-0 top-0 -z-10 h-72 bg-linear-to-b from-indigo-50 to-transparent", "aria-hidden": "true" }
            div { class: "mx-auto w-full max-w-md",
                div { class: "flex flex-col items-center text-center",
                    LogoMark { class: "size-11" }
                    h1 { class: "mt-5 text-2xl font-bold tracking-tight text-slate-900 sm:text-3xl", "{title}" }
                    p { class: "mt-2 text-sm text-slate-600", "{subtitle}" }
                }
                div { class: "mt-8 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm sm:p-8", {children} }
                div { class: "mt-6 text-center text-sm text-slate-600", {footer} }
            }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/register.rs
    rsx! {
        PageTitle { title: "Create an account" }
        AuthFrame {
            title: "Create your account",
            subtitle: "It takes a minute. You can start recording time straight away.",
            footer: rsx! {
                "Already have an account? "
                Link { to: "/sign-in", class: LINK, "Sign in" }
            },
            form { class: "space-y-5", novalidate: true, onsubmit: submit,
                if let Some(message) = form_error() {
                    FormAlert { message }
                }
```

### Lay a settings page out as titled sections

**When you want this.** An account page with several independent forms
(profile, password, sign out), each explained.

**The shape.** A small `Section` component: a card with the title and
description in the first column and the children in the other two on wide
screens. Each form is its own component with its own signals and busy flag.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/account.rs
/// A titled card with a description column on wide screens.
#[component]
fn Section(title: String, description: String, children: Element) -> Element {
    rsx! {
        section { class: "{CARD} grid gap-6 p-5 sm:p-6 lg:grid-cols-3 lg:gap-10",
            div {
                h2 { class: "text-base font-semibold text-slate-900", "{title}" }
                p { class: "mt-1 text-sm text-slate-500", "{description}" }
            }
            div { class: "min-w-0 lg:col-span-2", {children} }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/account.rs
#[component]
fn SignOutSection() -> Element {
    rsx! {
        Section { title: "Sign out", description: "End your session on this device.",
            div { class: "flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between",
                p { class: "text-sm text-slate-600", "You will need your username or email and password to sign in again." }
                button {
                    r#type: "button",
                    class: BTN_SECONDARY,
                    onclick: move |_| session::sign_out(),
                    Icon { name: IconName::SignOut, class: "size-4" }
                    "Sign out"
                }
            }
        }
    }
}
```

## Charts drawn in markup

### Draw a column chart in inline SVG without inline styles

**Also seen in.** the dashboard (daily hours) and the reports page (hours per
period)

**When you want this.** A small bar chart that fills any width, keeps its text
crisp and works under a Content-Security-Policy that forbids inline styles.

**The shape.** HTML flex columns carry the layout; inside each column a
stretched SVG (`preserveAspectRatio="none"`, `viewBox="0 0 10 100"`) draws the
bars with numeric attributes. Gridlines use `vector-effect:
non-scaling-stroke` so they stay one pixel wide. Hover tips are plain HTML
shown with `group-hover:block`, anchored left or right near the edges. Axis
labels thin out on phones with `invisible`/`sm:visible` classes so labels stay
lined up with their columns. The chart is `role="img"` with an `aria-label`;
its parts are `aria-hidden`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/charts.rs
//! Charts drawn as inline SVG with numeric attributes (no inline styles, which the
//! Content-Security-Policy forbids). Bars use a stretched SVG (`preserveAspectRatio="none"`)
//! inside flexible HTML columns, so the chart fills any width while its text stays HTML and
//! crisp.

use dioxus::prelude::*;

use crate::util::colors;
use crate::util::format;
use crate::util::report::{bar_length, nice_axis_max, show_axis_label};

/// One column of a column chart.
#[derive(Clone, Debug, PartialEq)]
pub struct Column {
    /// The text under the column.
    pub label: String,
    /// A second, smaller line under the label (for example the weekday).
    pub sublabel: String,
    /// The full description used in the hover tip, such as "Tue, Nov 17".
    pub title: String,
    /// The column's total.
    pub value: f64,
    /// The part of the total drawn in the strong colour (billable hours).
    pub highlight: f64,
    /// Marks the column (today) with a stronger label.
    pub emphasise: bool,
}

/// The hover tip, anchored so tips near the edges stay inside the chart.
fn tip_class(index: usize, count: usize) -> &'static str {
    if count >= 4 && index < count / 4 {
        "pointer-events-none absolute top-0 left-0 z-10 hidden -translate-y-full rounded-lg bg-slate-900 px-2.5 py-1.5 text-xs whitespace-nowrap text-white shadow-lg group-hover:block"
    } else if count >= 4 && index >= count - count / 4 {
        "pointer-events-none absolute top-0 right-0 z-10 hidden -translate-y-full rounded-lg bg-slate-900 px-2.5 py-1.5 text-xs whitespace-nowrap text-white shadow-lg group-hover:block"
    } else {
        "pointer-events-none absolute top-0 left-1/2 z-10 hidden -translate-x-1/2 -translate-y-full rounded-lg bg-slate-900 px-2.5 py-1.5 text-xs whitespace-nowrap text-white shadow-lg group-hover:block"
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/charts.rs
/// A column chart of hours: the strong part is `highlight`, the pale part the rest of `value`.
#[component]
pub fn ColumnChart(
    columns: Vec<Column>,
    /// The chart's accessible description (the chart itself is hidden from screen readers; give
    /// them the data some other way, such as a table).
    aria_label: String,
    #[props(default = 14)] max_labels: usize,
    #[props(default = 7)] max_labels_phone: usize,
    highlight_name: String,
    rest_name: String,
) -> Element {
    let count = columns.len();
    let max_value = columns.iter().map(|c| c.value).fold(0.0, f64::max);
    let axis = nice_axis_max(max_value);
    let ticks = [axis, axis * 0.75, axis * 0.5, axis * 0.25];
    rsx! {
        div { class: "flex gap-2 sm:gap-3", role: "img", "aria-label": "{aria_label}",
            // Y axis.
            div { class: "relative h-44 w-7 shrink-0 text-right text-[11px] text-slate-400 tabular-nums sm:h-52 sm:w-8", "aria-hidden": "true",
                span { class: "absolute right-0 top-0 -translate-y-1/2", "{format::hours_compact(ticks[0])}" }
                span { class: "absolute right-0 top-1/4 -translate-y-1/2", "{format::hours_compact(ticks[1])}" }
                span { class: "absolute right-0 top-1/2 -translate-y-1/2", "{format::hours_compact(ticks[2])}" }
                span { class: "absolute right-0 top-3/4 -translate-y-1/2", "{format::hours_compact(ticks[3])}" }
                span { class: "absolute right-0 bottom-0 translate-y-1/2", "0" }
            }
            div { class: "min-w-0 flex-1", "aria-hidden": "true",
                div { class: "relative h-44 sm:h-52",
                    svg {
                        class: "absolute inset-0 h-full w-full overflow-visible",
                        view_box: "0 0 100 100",
                        preserve_aspect_ratio: "none",
                        for y in ["0", "25", "50", "75"] {
                            line {
                                key: "{y}",
                                x1: "0",
                                x2: "100",
                                y1: y,
                                y2: y,
                                class: "stroke-slate-200",
                                "stroke-dasharray": "4 4",
                                "vector-effect": "non-scaling-stroke",
                            }
                        }
                        line {
                            x1: "0",
                            x2: "100",
                            y1: "100",
                            y2: "100",
                            class: "stroke-slate-300",
                            "vector-effect": "non-scaling-stroke",
                        }
                    }
                    div { class: "relative flex h-full items-end gap-px sm:gap-1",
                        for (index, column) in columns.iter().enumerate() {
                            div {
                                key: "{index}",
                                class: "group relative flex h-full min-w-0 flex-1 cursor-default flex-col justify-end",
                                svg {
                                    class: "h-full w-full",
                                    view_box: "0 0 10 100",
                                    preserve_aspect_ratio: "none",
                                    // Hover band.
                                    rect {
                                        x: "0",
                                        y: "0",
                                        width: "10",
                                        height: "100",
                                        class: "fill-transparent group-hover:fill-slate-100/70",
                                    }
                                    {
                                        let total = bar_length(column.value, axis, 100.0);
                                        let strong = bar_length(column.highlight.min(column.value), axis, 100.0);
                                        rsx! {
                                            rect {
                                                x: "1.5",
                                                width: "7",
                                                y: "{100.0 - total}",
                                                height: "{total}",
                                                class: "fill-indigo-200 transition-colors group-hover:fill-indigo-300",
                                            }
                                            rect {
                                                x: "1.5",
                                                width: "7",
                                                y: "{100.0 - strong}",
                                                height: "{strong}",
                                                class: "fill-indigo-500 transition-colors group-hover:fill-indigo-600",
                                            }
                                        }
                                    }
                                }
                                div {
                                    class: tip_class(index, count),
                                    p { class: "font-semibold", "{column.title}" }
                                    p { class: "text-slate-300",
                                        "{format::hours_label(column.value)} total"
                                    }
                                    p { class: "text-slate-300",
                                        "{format::hours_label(column.highlight)} {highlight_name}, {format::hours_label((column.value - column.highlight).max(0.0))} {rest_name}"
                                    }
                                }
                            }
                        }
                    }
                }
                div { class: "mt-2 flex gap-px sm:gap-1",
                    for (index, column) in columns.iter().enumerate() {
                        div {
                            key: "{index}",
                            class: axis_label_class(index, count, max_labels, max_labels_phone),
                            p {
                                class: if column.emphasise { "text-[11px] font-semibold whitespace-nowrap text-indigo-700" } else { "text-[11px] whitespace-nowrap text-slate-500" },
                                "{column.label}"
                            }
                            if !column.sublabel.is_empty() {
                                p { class: "text-[10px] whitespace-nowrap text-slate-400", "{column.sublabel}" }
                            }
                        }
                    }
                }
            }
        }
    }
}
```

A horizontal bar for a share of a total, in a client colour:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/charts.rs
/// A horizontal bar track filled to `value / max`, in a client colour (or indigo when `color`
/// is empty).
#[component]
pub fn BarTrack(value: f64, max: f64, color: String) -> Element {
    let width = bar_length(value, max, 100.0);
    rsx! {
        div { class: "h-2 w-full overflow-hidden rounded-full bg-slate-100", "aria-hidden": "true",
            svg {
                class: "block h-full w-full",
                view_box: "0 0 100 10",
                preserve_aspect_ratio: "none",
                rect {
                    x: "0",
                    y: "0",
                    height: "10",
                    width: "{width}",
                    class: colors::fill_class(&color),
                }
            }
        }
    }
}
```

**Watch for.**
- No `style` attribute anywhere: heights and widths are SVG attributes
  (`height: "{total}"`), which the Content-Security-Policy allows.
- Screen readers get only the `aria-label`; give them the numbers another way
  (the pages show a table or list beside the chart).

**See also.** "Draw charts with Tailwind classes instead of inline styles" (the
other way round the same policy: stepped size classes instead of SVG
attributes).

### Draw charts with Tailwind classes instead of inline styles

**Also seen in.** frontends/admin/src/pages/system.rs (the same stepped width classes for gauges)

**When you want this.** A column chart or a progress bar needs a height or
width per value, but the site's Content-Security-Policy forbids inline
`style` attributes.

**The shape.** A value is rounded to one of twenty-one steps of five percent,
and each step is a complete arbitrary-value class literal (`"h-[45%]"`) in an
array, so Tailwind generates all of them. A `Meter` component draws a
horizontal bar with `role="meter"` and the `aria-value*` attributes; the column
chart lists its values in a screen-reader-only caption.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/charts.rs
const HEIGHTS: [&str; 21] = [
    "h-[0%]", "h-[5%]", "h-[10%]", "h-[15%]", "h-[20%]", "h-[25%]", "h-[30%]", "h-[35%]", "h-[40%]", "h-[45%]",
    "h-[50%]", "h-[55%]", "h-[60%]", "h-[65%]", "h-[70%]", "h-[75%]", "h-[80%]", "h-[85%]", "h-[90%]", "h-[95%]",
    "h-[100%]",
];

const WIDTHS: [&str; 21] = [
    "w-[0%]", "w-[5%]", "w-[10%]", "w-[15%]", "w-[20%]", "w-[25%]", "w-[30%]", "w-[35%]", "w-[40%]", "w-[45%]",
    "w-[50%]", "w-[55%]", "w-[60%]", "w-[65%]", "w-[70%]", "w-[75%]", "w-[80%]", "w-[85%]", "w-[90%]", "w-[95%]",
    "w-[100%]",
];

fn step(percent: u32) -> usize {
    ((percent.min(100) + 2) / 5) as usize
}

/// The height class for a share of the chart's height, in percent.
pub fn height_class(percent: u32) -> &'static str {
    HEIGHTS[step(percent)]
}

/// The width class for a share of the track's width, in percent.
pub fn width_class(percent: u32) -> &'static str {
    WIDTHS[step(percent)]
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/charts.rs
/// A horizontal bar showing a share, in percent, with an accessible meter role.
#[component]
pub fn Meter(percent: u32, label: String, #[props(default = "bg-emerald-600".to_string())] bar: String) -> Element {
    let shown = percent.min(100);
    let width = width_class(shown);
    rsx! {
        div {
            class: "h-2 w-full overflow-hidden rounded-full bg-gray-100",
            role: "meter",
            "aria-valuemin": "0",
            "aria-valuemax": "100",
            "aria-valuenow": "{shown}",
            "aria-label": "{label}",
            div { class: "h-full rounded-full {bar} {width}" }
        }
    }
}
```

The column chart's bars are hidden from assistive technology and its values
read out in the caption:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/charts.rs
    rsx! {
        figure { class: "px-4 pt-6 pb-4 sm:px-6",
            div { class: "flex h-56 items-end gap-1.5 sm:gap-3", "aria-hidden": "true",
                for (label, text, bar) in bars {
                    div { key: "{label}", class: "group flex h-full min-w-0 flex-1 flex-col items-center justify-end gap-2",
                        span { class: "invisible text-[10px] font-medium text-gray-700 tabular-nums group-hover:visible sm:text-xs", "{text}" }
                        div { class: "{bar}" }
                        span { class: "text-[10px] text-gray-600 sm:text-xs", "{label}" }
                    }
                }
            }
            figcaption { class: "sr-only",
                "{caption}: "
                for column in columns.iter() {
                    "{column.label} {column.text}; "
                }
            }
        }
    }
```

**Watch for.**
- The `bar` colour passed to `Meter` must itself be a complete literal
  somewhere in the sources (`"bg-violet-600"`, `"bg-sky-600"`).

**See also.** "Draw a column chart in inline SVG without inline styles" (bars
as SVG attributes instead of stepped classes).

### Chart a report's periods including the empty ones, with the figures in a table too

**Also seen in.** the dashboard (`DailyChart`, with an `sr-only` table)

**When you want this.** A report grouped by day, week or month should show
gaps in time as gaps, mark the current period, add the year to month labels
only when the range spans years, and give screen-reader users the same
figures.

**The shape.** `PeriodChart` asks `period_keys` for every key in the range
(falling back to the rows the API sent when the range is too long), joins each
key to its row, and builds the chart's `Column`s. The chart's `aria_label`
points at the details table below it. The dashboard does the same with a
visually hidden table.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
/// The most columns a period chart draws (a year of days); longer ranges show only the periods
/// that have entries.
const MAX_PERIOD_COLUMNS: usize = 370;

/// A column chart of the periods in the report's range. The API lists only periods with entries;
/// the empty ones are drawn too, so gaps in time look like gaps.
#[component]
fn PeriodChart(rows: Vec<ReportRow>, group: GroupBy, from: Date, to: Date, today: Date) -> Element {
    let keys: Vec<String> = period_keys(group, from, to, MAX_PERIOD_COLUMNS)
        .unwrap_or_else(|| rows.iter().map(|r| r.key.clone()).collect());
    let spans_years = keys.first().map(|k| k.get(..4)) != keys.last().map(|k| k.get(..4));
    let current_month = format!("{:04}-{:02}", today.year, today.month);
    let columns: Vec<Column> = keys
        .iter()
        .map(|key| {
            let row = rows.iter().find(|r| &r.key == key);
            Column {
                label: period_axis_label(group, key, spans_years && group == GroupBy::Month),
                sublabel: String::new(),
                title: period_title(group, key),
                value: row.map(|r| r.hours).unwrap_or(0.0),
                highlight: row.map(|r| r.billable_hours).unwrap_or(0.0),
                emphasise: match group {
                    GroupBy::Day => Date::parse(key) == Some(today),
                    GroupBy::Week => Date::parse(key) == Some(today.start_of_week()),
                    _ => *key == current_month,
                },
            }
        })
        .collect();
    rsx! {
        ColumnChart {
            columns,
            aria_label: "Hours per {group.label().to_lowercase()}; the table below lists the same figures.",
            max_labels: 12,
            max_labels_phone: 6,
            highlight_name: "billable",
            rest_name: "non-billable",
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/dashboard.rs
            // The same figures for screen readers.
            table { class: "sr-only",
                caption { "Hours per day, last 14 days" }
                thead { tr { th { scope: "col", "Date" } th { scope: "col", "Hours" } th { scope: "col", "Billable hours" } } }
                tbody {
                    for column in columns.iter() {
                        tr { key: "{column.title}",
                            th { scope: "row", "{column.title}" }
                            td { "{format::hours(column.value)}" }
                            td { "{format::hours(column.highlight)}" }
                        }
                    }
                }
            }
```

**Watch for.** The table under the report lists only the periods with
recorded time and says so; the chart shows all of them.

### Summarise a report in tiles, a ranked bar list and a table with a total row

**Also seen in.** the dashboard (`StatCards`, `TopProjects`)

**When you want this.** A summary page with headline figures, a visual
comparison and the exact numbers.

**The shape.** `Tile`s inside a `dl` (each tile a `dt` and two `dd`s);
`RankedBars` as an ordered list with `BarTrack` bars scaled to the largest
row; `ReportTable` with `scope="row"` headers in the body and a `tfoot` total
row, scrolling sideways on phones (`overflow-x-auto` with a minimum width).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
#[component]
fn Tile(label: String, value: String, note: String) -> Element {
    rsx! {
        div { class: "{CARD} min-w-0 p-4 sm:p-5",
            dt { class: "text-sm font-medium text-slate-500", "{label}" }
            dd { class: "mt-2 text-xl font-bold tracking-tight break-words text-slate-900 tabular-nums sm:text-2xl", "{value}" }
            dd { class: "mt-1 text-xs text-slate-500", "{note}" }
        }
    }
}

#[component]
fn ReportBody(report: ReportSummary, range_text: String, today: Date) -> Element {
    let group = GroupBy::from_key(&report.group_by).unwrap_or(GroupBy::Client);
    let billable_share = format::percent_of(report.billable_hours, report.total_hours);
    rsx! {
        dl { class: "grid grid-cols-2 gap-4 lg:grid-cols-4",
            Tile { label: "Total hours", value: format::hours(report.total_hours), note: format::count(i64::from(report.entry_count), "entry", "entries") }
            Tile { label: "Billable hours", value: format::hours(report.billable_hours), note: format!("{billable_share}% of the total") }
            Tile { label: "Non-billable hours", value: format::hours(report.non_billable_hours), note: format!("{}% of the total", if report.total_hours > 0.0 { 100 - billable_share } else { 0 }) }
            Tile { label: "Amount", value: format::money(report.total_amount), note: "Billable hours at project rates" }
        }
        if report.rows.is_empty() {
            div { class: CARD,
                EmptyState {
                    icon: IconName::Chart,
                    title: "No time in this period",
                    message: "No entries match these settings. Choose a wider date range or clear the filters.",
                }
            }
        } else {
            section { class: "{CARD} p-5 sm:p-6", "aria-labelledby": "chart-heading",
                div { class: "flex flex-wrap items-start justify-between gap-3",
                    div {
                        h2 { id: "chart-heading", class: "text-base font-semibold text-slate-900", "Hours by {group.label().to_lowercase()}" }
                        p { class: "mt-1 text-sm text-slate-500", "{range_text}" }
                    }
                    if group.is_period() {
                        ChartLegend { highlight_name: "Billable", rest_name: "Non-billable" }
                    }
                }
                div { class: "mt-8",
                    if group.is_period() {
                        PeriodChart { rows: report.rows.clone(), group, from: report.from, to: report.to, today }
                    } else {
                        RankedBars { rows: report.rows.clone(), group }
                    }
                }
            }
            ReportTable { report: report.clone(), group }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
#[component]
fn RankedBars(rows: Vec<ReportRow>, group: GroupBy) -> Element {
    let max = rows.iter().map(|r| r.hours).fold(0.0, f64::max);
    rsx! {
        ol { class: "space-y-4", "aria-label": "Hours per {group.label().to_lowercase()}",
            for row in rows.iter() {
                li { key: "{row.key}",
                    div { class: "flex items-baseline justify-between gap-3",
                        div { class: "flex min-w-0 items-center gap-2",
                            ColorDot { color: row.color.clone() }
                            span { class: "truncate text-sm font-medium text-slate-900", "{row.label}" }
                            if !row.sublabel.is_empty() {
                                span { class: "hidden truncate text-xs text-slate-500 sm:inline", "{row.sublabel}" }
                            }
                        }
                        span { class: "shrink-0 text-sm font-semibold text-slate-700 tabular-nums", "{format::hours_label(row.hours)}" }
                    }
                    div { class: "mt-2",
                        BarTrack { value: row.hours, max, color: row.color.clone() }
                    }
                }
            }
        }
    }
}
```

## Display formatting and accessibility

### Keep display formatting in pure functions

**Also seen in.** every page

**When you want this.** Hours, money, percentages, counts, initials and a
greeting appear all over the interface and must be formatted the same way.

**The shape.** `util/format.rs` is plain Rust with no browser or Dioxus
dependency, so it is tested natively. Pages call `format::money(...)`,
`format::hours_label(...)`, `format::count(n, "entry", "entries")`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/format.rs
//! Formatting of hours, money, percentages and names for display. Pure logic.

/// Rounds to two decimals, the precision the API uses for hours and money.
pub fn round2(value: f64) -> f64 {
    (value * 100.0).round() / 100.0
}

/// Hours with two decimals: `7.50`.
pub fn hours(value: f64) -> String {
    format!("{:.2}", round2(value))
}

/// Hours without trailing zeros: `7.5`, `8`, `0.25`.
pub fn hours_compact(value: f64) -> String {
    let text = format!("{:.2}", round2(value));
    let text = text.trim_end_matches('0').trim_end_matches('.');
    if text.is_empty() || text == "-0" {
        "0".to_string()
    } else {
        text.to_string()
    }
}

/// "7.5 h" style label for charts and compact places.
pub fn hours_label(value: f64) -> String {
    format!("{} h", hours_compact(value))
}

/// Inserts thousands separators into a string of ASCII digits.
fn group_thousands(digits: &str) -> String {
    let mut out = String::with_capacity(digits.len() + digits.len() / 3);
    for (i, ch) in digits.chars().enumerate() {
        if i > 0 && (digits.len() - i) % 3 == 0 {
            out.push(',');
        }
        out.push(ch);
    }
    out
}

/// US dollars with cents: `$1,234.50`, `-$3.00`.
pub fn money(value: f64) -> String {
    let cents = (value * 100.0).round() as i64;
    let negative = cents < 0;
    let cents = cents.unsigned_abs();
    let whole = group_thousands(&(cents / 100).to_string());
    let sign = if negative { "-" } else { "" };
    format!("{sign}${whole}.{:02}", cents % 100)
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/format.rs
/// Up to two capital initials from a first and last name.
pub fn initials(first: &str, last: &str) -> String {
    let mut out = String::new();
    for part in [first, last] {
        if let Some(ch) = part.trim().chars().next() {
            out.extend(ch.to_uppercase());
        }
    }
    if out.is_empty() {
        "?".to_string()
    } else {
        out
    }
}

/// "Good morning" / "Good afternoon" / "Good evening" for a local hour 0-23.
pub fn greeting(hour: u32) -> &'static str {
    match hour {
        5..=11 => "Good morning",
        12..=17 => "Good afternoon",
        _ => "Good evening",
    }
}
```

**Watch for.** The local hour for the greeting comes from the shared crate's
`browser::local_hour()`; the function itself takes the hour, so it can be
tested.

### Format and parse times as m:ss.mmm

**When you want this.** Read-outs show positions on a timeline, and a text box
lets the user type a time to seek to as `1:10`, `1:10.5` or plain seconds.

**The shape.** Two small free functions in the shared-state module: one
formats seconds (with a sign, and `-` for a value that is not finite), one
parses an `m:ss` or a plain number into seconds.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
/// Seconds as m:ss.mmm.
pub fn clock_text(seconds: f64) -> String {
    if !seconds.is_finite() {
        return "-".to_string();
    }
    let sign = if seconds < 0.0 { "-" } else { "" };
    let s = seconds.abs();
    let minutes = (s / 60.0).floor();
    format!("{sign}{}:{:06.3}", minutes as u64, s - minutes * 60.0)
}

/// A time typed as "m:ss", "m:ss.s" or plain seconds.
pub fn parse_time(text: &str) -> Option<f64> {
    let text = text.trim();
    match text.split_once(':') {
        Some((m, s)) => Some(m.trim().parse::<f64>().ok()? * 60.0 + s.trim().parse::<f64>().ok()?),
        None => text.parse::<f64>().ok(),
    }
}
```

**See also.** "Build a transport that moves picture and sound together" in
BLUEPRINTS-SoundAndPictureInStep.md.

### Give a ticking value a spoken form for screen readers

**Also seen in.** `src/live/clocks.rs` (`role: "timer"`)

**When you want this.** A clock-style value (`0:04:09`) is updated every
second; a screen reader should hear "4 minutes, 9 seconds", not digits and
colons.

**The shape.** Two pure functions: one for the display form and one for the
spoken form. The element carries `role: "timer"` and an `aria-label` built from
the spoken form.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
/// Elapsed time as `h:mm:ss`, such as `0:04:09` or `12:30:00`.
pub fn format_elapsed(seconds: i32) -> String {
    let seconds = seconds.max(0);
    format!("{}:{:02}:{:02}", seconds / 3600, seconds / 60 % 60, seconds % 60)
}

/// The same in words, for screen readers: "1 hour, 4 minutes, 9 seconds".
pub fn spoken_elapsed(seconds: i32) -> String {
    let seconds = seconds.max(0);
    let (h, m, s) = (seconds / 3600, seconds / 60 % 60, seconds % 60);
    let mut parts = Vec::new();
    if h > 0 {
        parts.push(format::count(i64::from(h), "hour", "hours"));
    }
    if m > 0 || h > 0 {
        parts.push(format::count(i64::from(m), "minute", "minutes"));
    }
    parts.push(format::count(i64::from(s), "second", "seconds"));
    parts.join(", ")
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/timer.rs
            if let Some(state) = running {
                div { class: "mt-5 flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between",
                    div { class: "min-w-0",
                        p {
                            class: "text-3xl font-bold tracking-tight text-slate-900 tabular-nums",
                            role: "timer",
                            "aria-label": "Elapsed: {spoken_elapsed(state.elapsed_seconds)}",
                            "{format_elapsed(state.elapsed_seconds)}"
                        }
                        p { class: "mt-1 truncate text-sm font-medium text-slate-800", "{state.project_name}" }
                        p { class: "truncate text-xs text-slate-500",
                            "{state.client_name}"
                            if !state.description.is_empty() {
                                " \u{00b7} {state.description}"
                            }
                        }
                    }
```

### Leave motion out for visitors who ask for reduced motion

**Also seen in.** CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/frontend/src/pages/environment.rs (match_media in general)

**When you want this.** A site with animated pictures and moving touches must honour
the visitor's "reduce motion" setting: not just slower, but none of it - and the
GPU code should not even be downloaded for it.

**The shape.** Two halves. In CSS, every transition and animation class gets its
Tailwind `motion-reduce:` counterpart (`motion-reduce:transition-none`,
`motion-reduce:animate-none`), so hovers and the loading mark stand still. In
Rust, one function asks `matchMedia("(prefers-reduced-motion: reduce)")`; each
component that would ask for an animated part reads it once with `use_hook` and
returns early, so the lazy GPU piece is never requested.

**Code.**

```rust
// Pattern
/// True when the visitor asked for reduced motion.
pub fn reduced_motion() -> bool {
    web_sys::window().and_then(|w| w.match_media("(prefers-reduced-motion: reduce)").ok().flatten()).is_some_and(|m| m.matches())
}

#[component]
fn AnimatedOverlay() -> Element {
    let still = use_hook(reduced_motion);
    if still {
        return rsx! {};
    }
    // ... the sentinel and the GpuPiece
    rsx! {}
}
```

```rust
// Pattern
rsx! {
    span { class: "transition-colors duration-500 group-hover:text-accent motion-reduce:transition-none", "{title}" }
    p { class: "animate-fade-up motion-reduce:animate-none", "{message}" }
}
```

**Watch for.** Web-sys needs the `MediaQueryList` feature. Reading the preference
once per component life is enough for a page; a page that must follow a change
while open listens to the media query's `change` event as the ControlGallery
sample does.

**See also.** "Read prefers-reduced-motion from CSS through a probe element" in
BLUEPRINTS-BrowserInterop.md (the same answer without a web-sys call); "Keep
motion in the theme: one easing, named animations, reduced motion respected"
in BLUEPRINTS-StylingAndTheming.md.

## Shared components for several applications

### Give shared components a tone instead of letting them guess the application

**When you want this.** The same shared component appears on a light ground in
one application and on a dark ground in another (or in a dark section of a
light page), and its ink, rules and hover colours must change with the ground.

**The shape.** The shared crate declares a small `Tone` enum with a default.
Components take `#[props(default)] tone: Tone` and map it to a tuple of literal
class strings in one `match`. The application passes the tone; the component
never inspects the page or the route.

**Code.**

```rust
// Pattern
// shared/src/components/mod.rs
/// The ground a component sits on, which decides its ink.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Tone {
    /// Dark text on the light ground.
    #[default]
    Light,
    /// Light text on the dark ground.
    Dark,
}
```

```rust
// Pattern
// shared/src/components/text_link.rs
#[component]
pub fn TextLink(
    #[props(into)] href: String,
    #[props(into)] text: String,
    #[props(default = false)] internal: bool,
    #[props(default)] tone: Tone,
    #[props(into, default)] class: String,
) -> Element {
    let ink = match tone {
        Tone::Light => "text-text decoration-accent/60 hover:decoration-highlight",
        Tone::Dark => "text-surface decoration-accent-soft/60 hover:decoration-highlight",
    };
    let classes = format!("group type-label inline-flex items-center gap-3 underline-thin transition-colors duration-500 ease-soft motion-reduce:transition-none {ink} {class}");
    // ... rendered as a router Link (internal) or a plain anchor (to another application)
}
```

**Watch for.**
- Keep each arm's classes as complete literals so Tailwind finds them in the
  shared crate's source.
- Use the same enum everywhere (bar, footer, links, page parts) so a dark
  section of a light application passes one value down.

### Build one navigation bar every application can use, with every word a prop

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/public.rs (a phone menu
in one application)

**When you want this.** Every application shows the same bar - the wordmark,
its own links, quiet links to the other applications, a full-screen menu on a
phone - and each passes its own words and links.

**The shape.** `NavBar` takes `home` (where the wordmark leads), `links` (the
bar), and optional props with defaults: `tone`, `menu` (the overlay's links,
the bar's when absent), `aside` (the quiet links to the other applications,
from the shared addresses when absent), `current`, `menu_always` (show the menu
button on wide screens too when the application has more links than the bar
shows) and the labels (`open_label`, `close_label`, `label`). A signal opens a
full-screen overlay; open and closed are two literal class sets on the same
element, so there is no inline style and no script. Escape closes it; the
close button and every overlay link close it.

**Code.**

```rust
// Pattern
/// The quiet links on the far right when the application names none.
fn default_aside() -> Vec<NavLink> {
    vec![NavLink::external("Park", addresses::PARK), NavLink::external("Studio", addresses::STUDIO)]
}

#[component]
pub fn NavBar(
    home: NavLink,
    links: Vec<NavLink>,
    #[props(default)] tone: Tone,
    #[props(default)] menu: Option<Vec<NavLink>>,
    #[props(default)] aside: Option<Vec<NavLink>>,
    #[props(into, default)] current: String,
    #[props(default = false)] menu_always: bool,
    #[props(into, default = "Menu".to_string())] open_label: String,
    #[props(into, default = "Close".to_string())] close_label: String,
    #[props(into, default = "Site".to_string())] label: String,
) -> Element {
    let mut open = use_signal(|| false);
    let menu_links = menu.unwrap_or_else(|| links.clone());
    let aside_links = aside.unwrap_or_else(default_aside);
    // With a wider menu than bar, the bar's links need the room of a wide screen.
    let (bar_shown, menu_hidden) = if menu_always { ("hidden 2xl:flex", "") } else { ("hidden lg:flex", "lg:hidden") };
    let overlay = if open() { "pointer-events-auto opacity-100 visible" } else { "pointer-events-none opacity-0 invisible" };
    let close = move |_| open.set(false);
    rsx! {
        header { class: "sticky top-0 z-40 border-b",
            // ... wordmark (BarLink to `home`), the bar's links, the aside links
            button {
                r#type: "button",
                class: "type-label {menu_hidden}",
                "aria-expanded": if open() { "true" } else { "false" },
                "aria-controls": "app-menu",
                onclick: move |_| open.set(true),
                "{open_label}"
            }
        }
        div {
            id: "app-menu",
            class: "fixed inset-0 z-50 flex flex-col overflow-y-auto bg-surface-dark text-surface transition-[opacity,visibility] duration-700 ease-soft motion-reduce:transition-none {overlay}",
            role: "dialog",
            "aria-modal": "true",
            "aria-label": "{label}",
            "aria-hidden": if open() { "false" } else { "true" },
            onkeydown: move |e: KeyboardEvent| if e.key() == Key::Escape { open.set(false) },
            button { r#type: "button", class: "type-label", tabindex: if open() { "0" } else { "-1" }, onclick: close, "{close_label}" }
            nav { "aria-label": "{label}",
                for (n, link) in menu_links.iter().enumerate() {
                    BarLink { key: "menu-{link.href}", link: link.clone(), class: "group flex items-baseline gap-4", current: link.is_current(&current), onclick: close,
                        span { class: "type-mono", "{n + 1:02}" }
                        span { class: "type-display-m", "{link.label}" }
                    }
                }
            }
        }
    }
}
```

**Watch for.**
- `visibility: hidden` (the `invisible` class) takes the closed overlay's
  links out of the tab order; opacity alone would leave them focusable.
- The overlay's `id` is fixed: two bars on one page (a specimen page that
  shows the bar on both grounds, say) give two elements the same id and point
  both buttons' `aria-controls` at the first. Take the id from a prop, or make
  it unique per instance with a counter in `use_hook`.
- Defaults for every word let a quick page use the bar with two props; a
  translated application passes all of them.

### Share one footer between applications, with words passed in or a default

**When you want this.** Every application ends its pages with the same footer:
columns of links to all applications, a statement, a closing line. One
application loads those words from the backend's content; the others are happy
with defaults.

**The shape.** The footer's words are a plain struct (`FooterText`, with
`FooterColumn { heading, links: Vec<(label, href)> }`) with a constructor that
returns the default words. The component takes `Option<FooterText>` and falls
back to the default. Every footer link is a plain anchor, because the footer is
the same in every application and most of its links leave the current one.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq)]
pub struct FooterColumn {
    pub heading: String,
    /// The links: label and address.
    pub links: Vec<(String, String)>,
}

#[derive(Clone, Debug, PartialEq)]
pub struct FooterText {
    pub statement: String,
    pub closing_line: String,
    pub columns: Vec<FooterColumn>,
}

impl FooterText {
    /// The default words (used until an application passes its own).
    pub fn default_words() -> FooterText {
        let column = |heading: &str, links: [(&str, &str); 2]| FooterColumn { heading: heading.to_string(), links: links.iter().map(|(l, h)| (l.to_string(), h.to_string())).collect() };
        FooterText {
            statement: "A short statement.".to_string(),
            closing_line: "A closing line.".to_string(),
            columns: vec![
                column("About", [("About us", "/about"), ("Contact", "/contact")]),
                column("Play", [("Park", addresses::PARK), ("Studio", addresses::STUDIO)]),
            ],
        }
    }
}

#[component]
pub fn Footer(#[props(default)] content: Option<FooterText>) -> Element {
    let text = content.unwrap_or_else(FooterText::default_words);
    rsx! {
        footer { class: "relative isolate overflow-hidden bg-surface-dark text-surface",
            div { class: "mx-auto max-w-page px-gutter pt-24 pb-10",
                p { class: "type-display-s max-w-[24ch] text-surface/90", "{text.statement}" }
                for column in text.columns.iter() {
                    div { key: "{column.heading}",
                        p { class: "type-label text-accent-soft", "{column.heading}" }
                        ul { class: "mt-4 space-y-2",
                            for (label, href) in column.links.iter() {
                                li { key: "{href}",
                                    a { href: "{href}", class: "type-small text-surface/70 hover:text-highlight", "{label}" }
                                }
                            }
                        }
                    }
                }
                p { class: "font-display text-surface/60", "{text.closing_line}" }
            }
        }
    }
}
```

The application that owns the content turns its loaded content into a
`FooterText` and passes it; the others write `Footer {}`.

**Watch for.**
- A plain anchor to a page of the current application reloads it; that is the
  price of one footer for all, and footer links are rarely followed within an
  application.

### Render backend content sections through one renderer that varies their layout

**When you want this.** The backend sends a page as a list of typed sections
(prose, figure, quote, list, facts, index, callout). Rendering each kind the same
way gives a page that is one stack of identical blocks. You want the page's
rhythm decided in one place: chapters alternating sides, a chapter followed by its
figure set as a spread, a quote as a full-width band on most pages.

**The shape.** Three small enums steer one renderer: `Hint` (the page's character,
chosen by the page code), `Variant` (for a section the page places by hand), and
the section's own `kind`. `SectionRun` walks the sections once, groups a headed
prose section with a following figure into one spread, and keeps counters so
consecutive chapters and figures alternate. `SectionView` maps one section, hint
and variant to a component. Page code only arranges: it pulls out sections it
places itself and hands the rest to the run.

**Code.**

```rust
// Pattern
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Hint {
    #[default]
    Standard,
    Entry,
    Landscape,
    Dark,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Variant {
    #[default]
    Auto,
    Dark,
    Wide,
    Left,
    Right,
    Compact,
    Plain,
}

#[component]
pub fn SectionRun(sections: Vec<ContentSection>, hint: Hint) -> Element {
    // Group what is drawn: a headed chapter and the figure after it become one spread.
    let mut parts: Vec<(Vec<ContentSection>, usize)> = Vec::new();
    let mut i = 0;
    while i < sections.len() {
        let here = &sections[i];
        let next = sections.get(i + 1);
        let pairs = hint != Hint::Entry && here.kind == SectionKind::Prose && !here.heading.is_empty() && next.map(|n| n.kind == SectionKind::Figure).unwrap_or(false);
        if pairs {
            parts.push((vec![here.clone(), next.cloned().unwrap_or_default()], i));
            i += 2;
        } else {
            parts.push((vec![here.clone()], i));
            i += 1;
        }
    }
    let mut chapter = 0usize;
    let mut figure = 0usize;
    let mut out: Vec<Element> = Vec::with_capacity(parts.len());
    for (part, index) in parts.into_iter() {
        let element = if part.len() == 2 {
            chapter += 1;
            rsx! { Spread { key: "{index}", prose: part[0].clone(), figure: part[1].clone(), left: chapter % 2 == 1 } }
        } else {
            let section = part[0].clone();
            match section.kind {
                SectionKind::Prose if !section.heading.is_empty() => {
                    chapter += 1;
                    rsx! { Chapter { key: "{index}", section, form: chapter % 2, hint } }
                }
                SectionKind::Figure => {
                    figure += 1;
                    let variant = if hint == Hint::Landscape { Variant::Wide } else if figure % 2 == 1 { Variant::Right } else { Variant::Left };
                    rsx! { FigureBlock { key: "{index}", section, variant, hint } }
                }
                _ => rsx! { SectionView { key: "{index}", section, hint, variant: Variant::Auto } },
            }
        };
        out.push(element);
    }
    rsx! { {out.into_iter()} }
}

#[component]
pub fn SectionView(section: ContentSection, hint: Hint, variant: Variant) -> Element {
    match section.kind {
        SectionKind::Prose => rsx! { Chapter { section, form: if variant == Variant::Right { 0 } else { 1 }, hint } },
        SectionKind::Figure => rsx! { FigureBlock { section, variant: if variant == Variant::Auto { Variant::Right } else { variant }, hint } },
        SectionKind::Quote => {
            let dark = variant == Variant::Dark || (variant == Variant::Auto && hint == Hint::Standard);
            if dark { rsx! { DarkQuote { section } } } else { rsx! { PullQuote { section } } }
        }
        SectionKind::Facts if variant == Variant::Compact => rsx! { CompactFacts { items: section.items.clone() } },
        SectionKind::Facts => rsx! { FactsGrid { section, hint } },
        SectionKind::List => rsx! { PlainList { section, hint } },
        SectionKind::Index => rsx! { IndexSection { section, hint } },
        SectionKind::Callout => rsx! { Callout { section, dark: hint == Hint::Dark || variant == Variant::Dark } },
    }
}
```

**Watch for.** Key every element of the run by its index in the original list so a
re-fetch of the same page keeps the components. Write every Tailwind class of the
alternating layouts out in full (a constant array of literal classes per step),
or Tailwind does not find them. Decorative marks inside sections take
`aria-hidden="true"`; a numeral that only decorates a heading is hidden too.

## Loading marks, overlays and stills

### Draw a loading mark that animates in CSS and stands still under reduced motion

**When you want this.** A quiet loading indicator for the moment a piece of
WebAssembly downloads: it must move with no script of its own (the code that
would drive it is what is downloading), announce itself to assistive
technology, and stand still for a visitor who asks for reduced motion.

**The shape.** An inline SVG whose strokes have `pathLength="1"` and the
theme's self-drawing animation, staggered by one literal
`[animation-delay:...]` class per stroke (written out in a const array so
Tailwind finds each); the whole mark swells with a second animation. The
outer block is `role="status"` with `aria-live="polite"` and a screen-reader
label; an optional line of text sits under the mark.

**Code.**

```rust
// Pattern
use dioxus::prelude::*;

use crate::emblem;

/// One stagger class per stroke, as literals so Tailwind sees each in the source.
const DELAYS: [&str; emblem::STROKE_COUNT] = [
    "[animation-delay:0ms]",
    "[animation-delay:250ms]",
    "[animation-delay:500ms]",
    "[animation-delay:750ms]",
    "[animation-delay:1000ms]",
];

#[component]
pub fn LoadingMark(#[props(into, default)] class: String, #[props(into, default = "Loading".to_string())] label: String, #[props(into, default)] line: String) -> Element {
    rsx! {
        div { class: "flex min-h-[30vh] flex-col items-center justify-center gap-6 text-accent {class}", role: "status", "aria-live": "polite",
            svg {
                class: "size-10 origin-center animate-swell motion-reduce:animate-none",
                view_box: "0 0 100 100",
                xmlns: "http://www.w3.org/2000/svg",
                "aria-hidden": "true",
                g { fill: "none", stroke: "currentColor", "stroke-width": "1",
                    for index in 0..emblem::STROKE_COUNT {
                        path {
                            key: "{index}",
                            d: emblem::stroke_path(index, 50.0, 50.0, 44.0),
                            "pathLength": "1",
                            "vector-effect": "non-scaling-stroke",
                            class: "stroke-drawable animate-stroke-draw {DELAYS[index]} motion-reduce:animate-none motion-reduce:[stroke-dashoffset:0]",
                        }
                    }
                }
            }
            if line.is_empty() {
                span { class: "sr-only", "{label}" }
            } else {
                span { class: "type-body opacity-80 animate-fade-up motion-reduce:animate-none", span { class: "sr-only", "{label}: " } "{line}" }
            }
        }
    }
}
```

**Watch for.**
- `vector-effect="non-scaling-stroke"` keeps the line one pixel wide however
  small the mark is drawn.
- The array's length is the stroke count constant, so adding a stroke without
  a delay class is a compile error.

### Cover a GPU canvas with a loading overlay that follows the real stages and fades into the first frame

**When you want this.** A WebGPU scene takes a while to arrive and set up (its
piece downloads, models load, pipelines compile). The visitor should see a
calm overlay that says what is happening now, a fine bar for how far along it
is, and a soft fade into the live picture when the first frame is ready.

**The shape.** `SceneLoading` is markup and stylesheet only, so it plays before
any GPU code has arrived and in browsers without WebGPU. It fills its
positioned parent. Props: `stage` (the line under the mark), `fraction`
(`Option<f32>`; `None` hides the bar), `done` (fades it out), `backdrop` (an
optional faint still behind it). The bar's width is one of eleven literal
width classes picked from the fraction. `done` switches between two literal
opacity class sets with a long transition.

**Code.**

```rust
// Pattern
/// The bar's width for each tenth done (literal classes, so Tailwind sees every one).
const WIDTHS: [&str; 11] = [
    "w-[0%]", "w-[10%]", "w-[20%]", "w-[30%]", "w-[40%]", "w-[50%]",
    "w-[60%]", "w-[70%]", "w-[80%]", "w-[90%]", "w-[100%]",
];

#[component]
pub fn SceneLoading(#[props(into)] stage: String, #[props(default)] fraction: Option<f32>, #[props(default = false)] done: bool, #[props(into, default)] backdrop: String, #[props(into, default)] class: String) -> Element {
    let state = if done { "pointer-events-none opacity-0" } else { "opacity-100" };
    let ground = if class.contains("bg-") { "" } else { "bg-surface-dark" };
    let width = fraction.map(|f| WIDTHS[((f.clamp(0.0, 1.0) * 10.0).round() as usize).min(10)]);
    rsx! {
        div {
            class: "absolute inset-0 z-10 flex flex-col items-center justify-center overflow-hidden transition-opacity duration-1000 ease-soft motion-reduce:transition-none {ground} {state} {class}",
            role: "status",
            "aria-live": "polite",
            "aria-busy": "{!done}",
            if !backdrop.is_empty() {
                img { src: "{backdrop}", alt: "", "aria-hidden": "true", class: "pointer-events-none absolute inset-0 size-full object-cover opacity-25 blur" }
            }
            // ... the animated mark (as in the loading mark)
            p { class: "type-label relative mt-6 min-h-[1.5em] text-surface/80", "{stage}" }
            if let Some(width) = width {
                div { class: "relative mt-4 h-0.5 w-32 bg-surface/20", "aria-hidden": "true",
                    div { class: "absolute inset-y-0 left-0 bg-highlight transition-[width] duration-700 ease-soft motion-reduce:transition-none {width}" }
                }
            }
        }
    }
}
```

```rust
// Pattern
// the page: the canvas and the overlay share one positioned box
div { class: "relative aspect-video w-full",
    // ... the WebGPU canvas
    SceneLoading { stage: stage(), fraction: fraction(), done: first_frame_drawn() }
}
```

**Watch for.**
- `pointer-events-none` on the faded overlay lets clicks reach the canvas
  underneath while it is still in the page.
- With reduced motion the fade is a cut (`motion-reduce:transition-none`).
- Keep the stage line's height fixed (`min-h-[1.5em]`) so changing text does
  not shift the bar.

### Show a carousel of still pictures where the browser has no WebGPU

**When you want this.** A scene or film page should still show something
worth seeing in a browser without WebGPU: pictures rendered from the scene,
one at a time, cross-fading, with accessible controls.

**The shape.** The page's GPU area is a `WebGpuBoundary` whose fallback shows
`StillsSlideshow` with the page's stills. The carousel keeps `index`, `paused`,
`held` (pointer over it or focus inside it) and `elapsed` in signals; a loop
spawned once in `use_hook` ticks with the timer the frontend hands in and
advances when enough time has passed, unless paused, held or reduced motion is
on. Every still is an `img` stacked in the same box; the current one has the
opaque class, the rest the transparent one, and a CSS transition cross-fades.
Previous, Pause/Play and Next are text buttons; the arrow keys step it while it
has the focus.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq)]
pub struct Still {
    pub src: String,
    pub alt: String,
    pub caption: String,
}

const STILL_MS: i32 = 7000;
const TICK_MS: i32 = 250;

#[component]
pub fn StillsSlideshow(stills: Vec<Still>, sleep: Sleep, #[props(into, default)] class: String) -> Element {
    let probe = use_hook(|| format!("carousel-motion-{}", NEXT_PROBE.fetch_add(1, Ordering::Relaxed)));
    let mut index = use_signal(|| 0usize);
    let mut paused = use_signal(|| false);
    let mut held = use_signal(|| false);
    let mut elapsed = use_signal(|| 0i32);
    let count = stills.len();
    {
        let probe = probe.clone();
        use_hook(move || {
            spawn(async move {
                loop {
                    (sleep.0)(TICK_MS).await;
                    if count < 2 || paused() || held() || reduced_motion(&probe) {
                        continue;
                    }
                    let next = elapsed() + TICK_MS;
                    if next >= STILL_MS {
                        elapsed.set(0);
                        index.set((index() + 1) % count);
                    } else {
                        elapsed.set(next);
                    }
                }
            });
        });
    }
    let mut step = move |by: isize| {
        if count > 0 {
            index.set(((index() as isize + by).rem_euclid(count as isize)) as usize);
            elapsed.set(0);
        }
    };
    let current = index().min(count.saturating_sub(1));
    rsx! {
        section {
            class: "relative overflow-hidden {class}",
            "aria-roledescription": "carousel",
            "aria-label": "Pictures",
            tabindex: "0",
            onmouseenter: move |_| held.set(true),
            onmouseleave: move |_| held.set(false),
            onfocusin: move |_| held.set(true),
            onfocusout: move |_| held.set(false),
            onkeydown: move |event: KeyboardEvent| match event.key() {
                Key::ArrowLeft => { event.prevent_default(); step(-1); }
                Key::ArrowRight => { event.prevent_default(); step(1); }
                _ => {}
            },
            span { id: "{probe}", class: "pointer-events-none absolute hidden size-px motion-reduce:block", "aria-hidden": "true" }
            for (n, still) in stills.iter().enumerate() {
                img {
                    key: "{still.src}",
                    src: "{still.src}",
                    alt: "{still.alt}",
                    "aria-hidden": if n == current { "false" } else { "true" },
                    class: if n == current { "absolute inset-0 size-full object-cover opacity-100 transition-opacity duration-1000 motion-reduce:transition-none" } else { "absolute inset-0 size-full object-cover opacity-0 transition-opacity duration-1000 motion-reduce:transition-none" },
                }
            }
            // ... caption (aria-live="polite"), position marks, and the buttons:
            button { r#type: "button", class: "type-label", onclick: move |_| step(-1), "Previous" }
            button { r#type: "button", "aria-pressed": "{paused()}", class: "type-label", onclick: move |_| paused.set(!paused()), if paused() { "Play" } else { "Pause" } }
            button { r#type: "button", class: "type-label", onclick: move |_| step(1), "Next" }
        }
    }
}
```

```rust
// Pattern
// park/src/gpu.rs: the stills stand in the scene window's place
WebGpuBoundary {
    fallback: move |_reason| rsx! {
        StillsSlideshow { stills: stills.clone(), sleep: Sleep(|ms| Box::pin(codebrix_webplatform::browser::sleep_ms(ms))), class: "h-[65vh]" }
    },
    {children}
}
```

**Watch for.**
- Pausing while the pointer is over it or the focus is inside it, and a
  visible Pause button, are what make an auto-advancing carousel acceptable.
- The tick is short (a quarter of a second) and `elapsed` resets on every manual
  step, so a step never lands just before an automatic one.
- Pictures for this fallback can be rendered from the live scene ahead of time
  and served by the backend.

**See also.** "Read prefers-reduced-motion from CSS through a probe element" in
BLUEPRINTS-BrowserInterop.md (the `probe` span and `reduced_motion(&probe)`);
"Hand the platform's timer into a shared component instead of naming the
platform crate" in BLUEPRINTS-SplittingIntoSeveralApplications.md (the `Sleep`
prop).

## Controls around a canvas

### Lay out a player's controls in page markup around the canvas

**Also seen in.** CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/demo/page.rs (transport buttons and a range scrubber on one clock)

**When you want this.** The controls under an animation are ordinary page
markup - text the page's fonts set, buttons a screen reader names - not shapes
drawn into the canvas: play and pause, restart, a timecode in frames, a line
you click to go to a moment, and one button per version with a fine progress
line showing which version is on screen and how far a wipe has come.

**The shape.** The canvas layer writes a small `Progress` value into a signal
each frame - but only when it changes, with the time rounded to whole frames
and the wipe fraction to coarse steps, so the controls re-render a few dozen
times a second at most. The markup reads it. Buttons act on the shared
`CanvasClock`. The seek line gets its own size from `onmounted` +
`get_client_rect` and maps the click's element coordinates to a time. Version
buttons carry `aria_pressed`; versions not reached yet are text, not buttons.

**Code.**

```rust
// Pattern
const FPS: f64 = 30.0;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
struct Progress {
    t: f64,
    duration: f64,
    target: Variant,
    wipe: Option<(Variant, f64)>,
    paused: bool,
}

/// A timecode: minutes, seconds and frames.
fn timecode(seconds: f64) -> String {
    let frames = (seconds * FPS).floor() as i64;
    let (m, s, f) = (frames / (FPS as i64 * 60), (frames / FPS as i64) % 60, frames % FPS as i64);
    format!("{m:02}:{s:02}:{f:02}")
}
```

In the layer's `render`, after drawing:

```rust
// Pattern
let now = frame.info.time;
let look = self.last_look.get().unwrap_or(Look::Steady(self.stage.borrow().shown));
let (t, duration) = {
    let scene = self.scene.borrow();
    (scene.local(now), scene.duration())
};
let next = Progress {
    t: (t * FPS).floor() / FPS,
    duration,
    target: look.target(),
    wipe: match look {
        Look::Wipe { from, fraction, .. } => Some((from, (fraction * 100.0).round() / 100.0)),
        Look::Steady(_) => None,
    },
    paused: self.clock.is_paused(),
};
if *self.progress.peek() != next {
    self.progress.set(next);
}
```

The click-to-seek line and the transport:

```rust
// Pattern
let mut seek_line = use_signal(|| None::<Rc<MountedData>>);
let seek_to = {
    let clock = clock.clone();
    move |e: MouseEvent| {
        let x = e.element_coordinates().x;
        let clock = clock.clone();
        spawn(async move {
            let Some(element) = seek_line() else { return };
            if let Ok(rect) = element.get_client_rect().await {
                if rect.width() > 0.0 {
                    clock.seek((x / rect.width()).clamp(0.0, 0.999) * duration);
                }
            }
        });
    }
};
let played = (p.t / p.duration.max(0.1) * 1000.0).clamp(0.0, 1000.0);
rsx! {
    div { id: "seek-line", class: "relative h-5 cursor-pointer",
        onmounted: move |e| seek_line.set(Some(e.data())),
        onclick: seek_to,
        svg { class: "absolute inset-x-0 top-0 block h-px w-full", view_box: "0 0 1000 1", preserve_aspect_ratio: "none", "aria-hidden": "true",
            rect { x: "0", y: "0", width: "1000", height: "1", class: "fill-white/15" }
            rect { x: "0", y: "0", width: "{played}", height: "1", class: "fill-white/80" }
        }
    }
    div { class: "flex items-center gap-6",
        button { id: "play-toggle", r#type: "button", onclick: toggle, if p.paused { "{words.play}" } else { "{words.pause}" } }
        button { id: "restart", r#type: "button", onclick: restart, "{words.restart}" }
        p { class: "font-mono", span { id: "timecode", "{timecode(p.t)}" } " / {timecode(p.duration)}" }
    }
}
```

The version buttons, each with its share of the progress line:

```rust
// Pattern
ol { id: "versions", class: "grid grid-cols-3 gap-x-3",
    for (i, variant) in Variant::ALL.into_iter().enumerate() {
        li { key: "{variant.id()}",
            if i < available {
                button {
                    id: "variant-{variant.id()}",
                    r#type: "button",
                    aria_pressed: variant == p.target,
                    onclick: {
                        let (clock, stage) = (clock.clone(), stage.clone());
                        move |_| {
                            let animate = !clock.is_paused() && !reduced;
                            stage.borrow_mut().choose(variant, clock.elapsed(), animate);
                        }
                    },
                    "{words.variants[i]}"
                }
            } else {
                p { id: "variant-{variant.id()}", class: "opacity-30", "{words.variants[i]}" }
            }
            svg { class: "block h-0.5 w-full", view_box: "0 0 100 2", preserve_aspect_ratio: "none", "aria-hidden": "true",
                rect { x: "0", y: "0", width: "{fill(i) * 100.0}", height: "2", class: "fill-current" }
            }
        }
    }
}
```

where `fill(i)` is 1 for the version on screen, the wipe's fraction for the
version washing in and one minus it for the version going out.

**Watch for.**
- Compare before you `set`: writing an equal value still re-renders the
  controls every frame.
- Draw progress lines as SVG `rect` widths, not inline `style` widths, under a
  strict Content-Security-Policy.
- Keep a hidden line with the GPU error count (`p { class: "sr-only", ... }`)
  and stable ids on the controls; browser tests read them.
- At phone width the version buttons can show numerals and keep their names
  for assistive technology (`max-sm:sr-only` on the name).

**See also.** "Feed the page a signal from the render loop" (in the
CodeBrix.WebPlatform.WebGpu blueprints, BLUEPRINTS-ApplicationAndBuild.md) and
"Drive playback from buttons and a scrubber on the same clock" (in the
CodeBrix.WebPlatform.WebGpu blueprints,
BLUEPRINTS-Animation-SessionsLayersAndTime.md), both from the GraphicsDemo
sample.

### Build one scene window with a control bar, keys and stable heights

**Also seen in.** CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo (a scene's controls declared
as data and rendered by one component)

**When you want this.** Every scene page gets the same window: a full-bleed canvas, a thin
translucent toolbar over its foot built from the scene's description (one button per lighting
preset, a follow-a-vehicle toggle when the scene has vehicles, Pause or Play, a cycling Speed,
Wide), keyboard shortcuts while the window has the focus, and loading and failure states at the
same height so the page never jumps.

**The shape.** Two height constants hold the window's size, so the canvas, the loading state
and the failure state all use the same literal classes. A small `BarButton` component carries
`aria-pressed` and `aria-keyshortcuts`. The window's wrapper takes `onkeydown` and maps keys to
the same actions the buttons call; the bar is a `role="toolbar"` laid over the canvas.

**Code.**

```rust
// Pattern
pub const WINDOW_HEIGHT: &str = "h-[72svh] min-h-[24rem] md:h-[min(78svh,50vw)]";
pub const WIDE_HEIGHT: &str = "h-[100svh] min-h-[24rem]";

#[component]
fn BarButton(#[props(into)] text: String, pressed: bool, #[props(into)] id: String, #[props(into, default)] keys: String, onclick: EventHandler<MouseEvent>) -> Element {
    let keys = if keys.is_empty() { None } else { Some(keys) };
    rsx! {
        button { id: "{id}", r#type: "button", "aria-pressed": "{pressed}", "aria-keyshortcuts": keys,
            class: if pressed { "text-white" } else { "text-white/60" },
            onclick: move |e| onclick.call(e),
            "{text}"
        }
    }
}

// In the scene window:
let on_key = move |event: KeyboardEvent| {
    if event.modifiers().intersects(Modifiers::CONTROL | Modifiers::ALT | Modifiers::META) {
        return;
    }
    let handled = match event.key() {
        Key::Character(c) if c == " " => { toggle_clock(); true }
        Key::Character(c) if c.eq_ignore_ascii_case("r") && vehicles > 0 => { set_riding(if riding { None } else { Some(first_vehicle) }); true }
        Key::Character(c) if c.eq_ignore_ascii_case("w") => { toggle_wide(); true }
        Key::Character(c) if c.len() == 1 && c.chars().all(|ch| ('1'..='9').contains(&ch)) => {
            if let Some((name, _)) = times.get(c.parse::<usize>().unwrap_or(1) - 1) {
                set_time(name.clone());
            }
            true
        }
        _ => false,
    };
    if handled {
        event.prevent_default();
    }
};
rsx! {
    div { id: "scene-window", class: "relative", "data-scene-ready": "{(controls.ready)()}", onkeydown: on_key,
        WebGpuCanvas { context: context.clone(), layers, clock: clock.clone(), clear_color: wgpu::Color { r: 0.0, g: 0.0, b: 0.0, a: 1.0 }, id: "scene-canvas", label: "{label}", class: "block w-full touch-none select-none {height}" }
        div { role: "toolbar", hidden: picture, "aria-label": "{labels.bar}", class: "absolute inset-x-0 bottom-0 backdrop-blur-sm",
            div { class: "flex flex-wrap items-center justify-center md:flex-nowrap md:justify-start",
                for (n, (name, text)) in times.iter().enumerate() {
                    BarButton { key: "{name}", id: "time-{name}", text: text.clone(), keys: format!("{}", n + 1), pressed: time_of_day() == *name,
                        onclick: { let name = name.clone(); move |_| set_time(name.clone()) } }
                }
                BarButton { id: "pause-button", text: if paused() { labels.play.clone() } else { labels.pause.clone() }, keys: "Space", pressed: paused(), onclick: move |_| toggle_clock_button() }
                BarButton { id: "wide-button", text: labels.wide.clone(), keys: "W", pressed: wide, onclick: move |_| toggle_wide() }
            }
        }
    }
}
```

`toggle_clock` is `move || paused.set(clock.toggle())` on the canvas's `CanvasClock`; the button
texts come from the page's words, so nothing is written per scene.

**Watch for.**
- Put `onkeydown` on the window's wrapper: the canvas takes the focus when pressed, and the bar's
  buttons are inside the wrapper too.
- On a phone let the bar WRAP onto a second line rather than scroll sideways out of sight.
- `data-scene-ready` on the window tells a browser test or a screenshot tool when the first frame
  is drawn.
- The failure state covers what the page can see fail (no GPU, a scene that cannot be built). A
  lazily loaded scene piece that never downloads is not reported: the loading state stays at its
  height until the page is loaded again.

**See also.** "Declare a scene's controls as data and render them from one component" (in the
CodeBrix.WebPlatform.WebGpu blueprints, BLUEPRINTS-ApplicationAndBuild.md).

## Pictures drawn in code

### Define a mark's geometry once and draw it as SVG at any size

**When you want this.** A logo mark or ornament appears everywhere - tiny in
the bar, large as a watermark, as a loading animation, inside GPU drawings -
and it must be exactly the same shape every time.

**The shape.** A module of the shared crate defines the geometry as numbers
and functions: the outline of each stroke as points (y up), an SVG path builder
that places it in a view box (y down, rounded to two decimals), constants for
the joins. A component draws it with presentation attributes only (`fill`,
`stroke`, `stroke-linejoin`, `vector-effect`): its line is `currentColor`, so a
text colour class colours it; `hairline` keeps the line one screen pixel wide
for marks a few pixels across; `filled` adds fills from the palette; a `label`
makes it an image for assistive technology, otherwise it is hidden.

**Code.**

```rust
// Pattern
// shared/src/emblem.rs
use std::fmt::Write;

/// The number of strokes.
pub const STROKE_COUNT: usize = 5;
/// The SVG join of the outlines (mitred, so every tip comes to a point).
pub const SVG_LINEJOIN: &str = "miter";
pub const SVG_MITERLIMIT: &str = "2";

/// The closed outline of stroke `index` (y UP).
pub fn stroke_outline(index: usize, radius: f64, samples: usize) -> Vec<(f64, f64)> {
    // ... the shape's formula
}

/// The SVG path data of stroke `index` centred at (cx, cy) in SVG coordinates (y DOWN).
pub fn stroke_path(index: usize, cx: f64, cy: f64, radius: f64) -> String {
    let mut d = String::new();
    for (n, (x, y)) in stroke_outline(index, radius, 24).into_iter().enumerate() {
        let command = if n == 0 { 'M' } else { 'L' };
        let _ = write!(d, "{command}{} {}", round(cx + x), round(cy - y));
    }
    d.push('Z');
    d
}

/// A number for SVG path data: two decimals, without trailing zeros.
fn round(value: f64) -> String {
    let rounded = (value * 100.0).round() / 100.0;
    let text = format!("{:.2}", if rounded == 0.0 { 0.0 } else { rounded });
    text.trim_end_matches('0').trim_end_matches('.').to_string()
}
```

```rust
// Pattern
// shared/src/components/emblem_mark.rs
#[component]
pub fn EmblemMark(
    #[props(into, default)] class: String,
    #[props(default = false)] hairline: bool,
    #[props(default = false)] filled: bool,
    #[props(into, default)] label: String,
) -> Element {
    let (width, scaling) = if hairline { (1.0, "non-scaling-stroke") } else { (0.9, "none") };
    rsx! {
        svg {
            class: "{class}",
            view_box: "0 0 100 100",
            xmlns: "http://www.w3.org/2000/svg",
            role: if label.is_empty() { "presentation" } else { "img" },
            "aria-hidden": if label.is_empty() { "true" } else { "false" },
            "aria-label": if label.is_empty() { None } else { Some(label.clone()) },
            if filled {
                g { stroke: "none",
                    for index in 0..emblem::STROKE_COUNT {
                        path { key: "f{index}", d: emblem::stroke_path(index, 50.0, 50.0, 47.0), fill: palette::EMBLEM_FILLS[index % 2].hex }
                    }
                }
            }
            g { fill: "none", stroke: "currentColor", "stroke-width": "{width}", "stroke-linejoin": emblem::SVG_LINEJOIN, "stroke-miterlimit": emblem::SVG_MITERLIMIT,
                for index in 0..emblem::STROKE_COUNT {
                    path { key: "s{index}", d: emblem::stroke_path(index, 50.0, 50.0, 47.0), "vector-effect": scaling }
                }
            }
        }
    }
}
```

```rust
// Pattern
rsx! {
    EmblemMark { class: "size-5 text-accent", hairline: true }
    EmblemMark { class: "size-24 text-accent", filled: true }
}
```

**Watch for.**
- A Content-Security-Policy that refuses inline styles refuses a `style`
  attribute on SVG too; presentation attributes are not styles.
- Keep the y-up geometry and the y-down SVG conversion in one place, so GPU
  code (y up) and markup read the same numbers.
- The same functions serve the loading mark, the watermark and the GPU code;
  only the component decides size and colour.

### Organise vector illustrations as code: a data model, primitives, scenes and a key registry

**When you want this.** Every illustration in the applications is drawn in
code (no raster images), in one house style, and pages refer to them by name
from their content. The body of drawing code grows large; it needs an
arrangement that keeps it testable and lets GPU code reuse it.

**The shape.** A module `art` in the shared crate:

- `shape.rs`, the data model: `Frame` (the view box, with named presets such
  as a tall frame, a wide band and a square, and helpers for positions as
  shares), `Paint` (none, a palette hex, or a gradient by local id), `Shape`
  (path data, fill, stroke, opacity, a hairline flag, round or mitred joins),
  `Gradient` (linear or radial, in shares of the shape's box), `Drawing` (a
  frame, its gradients once per id, its shapes back to front), a `PathData`
  builder that writes numbers to one decimal, and `Seeded`, a small
  deterministic random source so a drawing is the same every time.
- `elements.rs`, the primitives every scene is built from (a gradient
  background, a soft glow, a band of hills, a repeated motif...), each taking a seed,
  positions in the drawing's units and palette colours.
- `scenes_*.rs`, one file per group of illustrations, each a
  `pub fn name(frame: Frame) -> Drawing`, composed for the tall frame first and
  recomposed for others.
- `mod.rs`, the registry: `ART_KEYS`, the list of every name, and
  `draw(key, frame) -> Option<Drawing>`, one `match` from name to scene.
- `view.rs`, the one component that turns a `Drawing` into SVG (see "Turn a
  drawing into inline SVG in one component, with gradient ids no two drawings
  share").

**Code.**

```rust
// Pattern
// shared/src/art/mod.rs
pub mod elements;
pub mod scenes_land;
pub mod scenes_park;
pub mod shape;
pub mod view;

pub use shape::{Drawing, Frame};

/// Every art key that can be drawn (content tests read this list).
pub const ART_KEYS: [&str; 3] = [
    "hillside",
    "lake-at-dusk",
    "first-ride",
];

/// The drawing named `key` in `frame`, or None for a key no one can draw.
pub fn draw(key: &str, frame: Frame) -> Option<Drawing> {
    let drawing = match key {
        "hillside" => scenes_land::hillside(frame, false),
        "lake-at-dusk" => scenes_land::lake(frame),
        "first-ride" => scenes_park::first_ride(frame),
        _ => return None,
    };
    Some(drawing)
}
```

```rust
// Pattern
// shared/src/art/shape.rs (parts)
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Frame {
    pub w: f64,
    pub h: f64,
}

impl Frame {
    /// The tall frame (3:4), in which every illustration is first composed.
    pub const PORTRAIT: Frame = Frame { w: 900.0, h: 1200.0 };
    /// A wide band for full-bleed figures.
    pub const WIDE: Frame = Frame { w: 1800.0, h: 800.0 };

    /// A horizontal position as a share of the width.
    pub fn x(&self, share: f64) -> f64 {
        self.w * share
    }
}

#[derive(Clone, Debug, PartialEq)]
pub enum Paint {
    None,
    /// One colour (a palette hex value).
    Solid(&'static str),
    /// A gradient of the drawing, by its local id.
    Gradient(&'static str),
}

/// A whole drawing: its frame, its gradients, its shapes in painting order.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Drawing {
    pub w: f64,
    pub h: f64,
    pub gradients: Vec<Gradient>,
    pub shapes: Vec<Shape>,
}

impl Drawing {
    /// Adds a gradient (once per id).
    pub fn gradient(&mut self, gradient: Gradient) {
        if !self.gradients.iter().any(|g| g.id == gradient.id) {
            self.gradients.push(gradient);
        }
    }
}

/// A small deterministic random source (SplitMix64): the same seed always draws the same picture.
#[derive(Clone, Debug)]
pub struct Seeded {
    state: u64,
}

impl Seeded {
    pub fn new(seed: u64) -> Seeded {
        Seeded { state: seed }
    }

    /// The next number in 0..1.
    pub fn next(&mut self) -> f64 {
        self.state = self.state.wrapping_add(0x9E37_79B9_7F4A_7C15);
        let mut z = self.state;
        z = (z ^ (z >> 30)).wrapping_mul(0xBF58_476D_1CE4_E5B9);
        z = (z ^ (z >> 27)).wrapping_mul(0x94D0_49BB_1331_11EB);
        z ^= z >> 31;
        (z >> 11) as f64 / (1u64 << 53) as f64
    }
}
```

**Watch for.**
- Drawings are data, not markup: the same `Drawing` can be read by GPU code
  in a lazy piece (path data parsed into the animation library's paths) and
  drawn at any place and size, so the canvas and the page show the same art.
- Everything varied comes from `Seeded` with a fixed seed: no `rand`, no
  clock, so a test or a reload gets the same picture.
- Content refers to drawings by key; a test that reads `ART_KEYS` can check
  every key the content names exists.
- The registry `match` and the key list are written by hand side by side;
  keep them in the same order so a missing arm is easy to see.

### Turn a drawing into inline SVG in one component, with gradient ids no two drawings share

**When you want this.** Several drawings on one page each define gradients
with short local ids (`sky`, `glow`); SVG ids are page-wide, so two drawings
would share a gradient by accident.

**The shape.** `ArtView` is the one place a `Drawing` becomes markup. It takes a
prefix from a global counter in `use_hook` (once per instance), writes the
gradients into `<defs>` as `{prefix}-{id}`, resolves `Paint::Gradient` to
`url(#{prefix}-{id})`, and writes each shape as a `path` with presentation
attributes only. `slice` crops to fill the box; otherwise the drawing fits. An
empty `label` makes it decoration, hidden from assistive technology.

**Code.**

```rust
// Pattern
use std::sync::atomic::{AtomicUsize, Ordering};

use dioxus::prelude::*;

use crate::art::draw;
use crate::art::shape::{Drawing, Frame, GradientKind, Paint};

static NEXT_PREFIX: AtomicUsize = AtomicUsize::new(1);

fn paint(value: &Paint, prefix: &str) -> String {
    match value {
        Paint::None => "none".to_string(),
        Paint::Solid(hex) => hex.to_string(),
        Paint::Gradient(id) => format!("url(#{prefix}-{id})"),
    }
}

#[component]
pub fn ArtView(#[props(into)] art: String, #[props(default)] frame: Option<Frame>, #[props(into, default)] class: String, #[props(into, default)] label: String, #[props(default = true)] slice: bool) -> Element {
    let prefix = use_hook(|| format!("art{}", NEXT_PREFIX.fetch_add(1, Ordering::Relaxed)));
    let frame = frame.unwrap_or(Frame::PORTRAIT);
    let drawing = draw(&art, frame).unwrap_or_else(|| Drawing::new(frame));
    let ratio = if slice { "xMidYMid slice" } else { "xMidYMid meet" };
    let decorative = label.is_empty();
    rsx! {
        svg {
            class: "{class}",
            view_box: "0 0 {drawing.w} {drawing.h}",
            xmlns: "http://www.w3.org/2000/svg",
            "preserveAspectRatio": ratio,
            role: if decorative { "presentation" } else { "img" },
            "aria-hidden": if decorative { "true" } else { "false" },
            "aria-label": if decorative { None } else { Some(label.clone()) },
            defs {
                for gradient in drawing.gradients.iter() {
                    match gradient.kind {
                        GradientKind::Linear { x1, y1, x2, y2 } => rsx! {
                            linearGradient { key: "{gradient.id}", id: "{prefix}-{gradient.id}", x1: "{x1}", y1: "{y1}", x2: "{x2}", y2: "{y2}",
                                for (n, (offset, colour, opacity)) in gradient.stops.iter().enumerate() {
                                    stop { key: "{n}", offset: "{offset}", "stop-color": *colour, "stop-opacity": "{opacity}" }
                                }
                            }
                        },
                        GradientKind::Radial { cx, cy, r } => rsx! {
                            radialGradient { key: "{gradient.id}", id: "{prefix}-{gradient.id}", cx: "{cx}", cy: "{cy}", r: "{r}",
                                // ... the same stops
                            }
                        },
                    }
                }
            }
            for (n, shape) in drawing.shapes.iter().enumerate() {
                path {
                    key: "{n}",
                    d: "{shape.d}",
                    fill: paint(&shape.fill, &prefix),
                    "fill-opacity": "{shape.fill_opacity}",
                    stroke: paint(&shape.stroke, &prefix),
                    "stroke-width": "{shape.width}",
                    "stroke-linejoin": if shape.round { "round" } else { "miter" },
                    "vector-effect": if shape.hairline { "non-scaling-stroke" } else { "none" },
                }
            }
        }
    }
}
```

```rust
// Pattern
rsx! {
    ArtView { art: "lake-at-dusk", class: "aspect-[3/4] w-full rounded-lg", label: "A lake at dusk" }
    ArtView { art: "hillside", frame: Frame::WIDE, class: "h-64 w-full" }
}
```

**Watch for.**
- An unknown key draws an empty frame rather than failing; a content test
  against `ART_KEYS` is what catches a misspelt key.
- `use_hook` keeps the prefix for the component's life, so a re-render does
  not rename the gradients.
