# CodeBrix.WebPlatform Blueprints: State and data flow

These recipes cover where a frontend application keeps its state and how data
from the backend reaches the page. Who is signed in lives in one global signal
that every component can read, that the platform's session hooks write, and
that tells the SignalR client when sign-in starts or ends; short notices live
in another global list any code can push to. Pages load their data with
`use_resource` through the generated client and render every state - loading,
failed with a retry, empty and full - while filter signals feed a memo that
builds the request or says why it cannot be sent, the page number goes back to
one when a filter changes, and the previous results stay on screen, dimmed,
while new ones load. Dates come from the browser once and turn into ranges
through pure functions with native tests. On a content site the layout fetches
the site's shared frame once and pages load their own words by slug, suspending
until they arrive.

The later recipes cover state that is not one page's: a cheap handle of signals
and engines shared through context with its background loops started once, a
frame-counter signal that redraws a read-out every frame, a shared cell a
canvas layer writes and its page reads, a page-wide registry that places deep
in the page reach through, and the plain-data bridges between a page, a lazily
loaded piece and a render loop - loading stages that only move forward,
`Copy` structs of signals, and one-shot commands sent as counters. Reach for
this file when you decide where a value should live, when a page loads data,
or when state has to cross from the page into a canvas layer or a lazily
loaded piece and back.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Keep who is signed in in one global signal and tell SignalR when it changes](#keep-who-is-signed-in-in-one-global-signal-and-tell-signalr-when-it-changes)
- [Explain why a session ended with a notice](#explain-why-a-session-ended-with-a-notice)
- [Update the profile and the session together](#update-the-profile-and-the-session-together)
- [Show different calls to action to signed-in visitors on public pages](#show-different-calls-to-action-to-signed-in-visitors-on-public-pages)
- [Keep short notices in a global list with a cap](#keep-short-notices-in-a-global-list-with-a-cap)
- [Load a list with use_resource and render all four states](#load-a-list-with-use_resource-and-render-all-four-states)
- [Build a list request from filter signals in a memo that can refuse](#build-a-list-request-from-filter-signals-in-a-memo-that-can-refuse)
- [Go back to the first page whenever a filter changes](#go-back-to-the-first-page-whenever-a-filter-changes)
- [Keep the old results on screen, dimmed, while new ones load](#keep-the-old-results-on-screen-dimmed-while-new-ones-load)
- [Fetch the site's shared frame once in the layout and hand it to every page](#fetch-the-sites-shared-frame-once-in-the-layout-and-hand-it-to-every-page)
- [Load a page's content by its slug and suspend until it arrives](#load-a-pages-content-by-its-slug-and-suspend-until-it-arrives)
- [Read today's date once from the browser](#read-todays-date-once-from-the-browser)
- [Describe date-range presets as an enum with keys, labels and ranges](#describe-date-range-presets-as-an-enum-with-keys-labels-and-ranges)
- [Show the periods with no data as well as the ones the API returns](#show-the-periods-with-no-data-as-well-as-the-ones-the-api-returns)
- [Keep a row of quantities in one signal and total them while rendering](#keep-a-row-of-quantities-in-one-signal-and-total-them-while-rendering)
- [Share one state object through context and start its loops once](#share-one-state-object-through-context-and-start-its-loops-once)
- [Redraw a component every frame from a frame-counter signal](#redraw-a-component-every-frame-from-a-frame-counter-signal)
- [Share mutable data between a layer and its page](#share-mutable-data-between-a-layer-and-its-page)
- [Let page elements ask for canvas effects through a page-wide registry](#let-page-elements-ask-for-canvas-effects-through-a-page-wide-registry)
- [Report a lazily loaded player's real loading stages to the page through one signal](#report-a-lazily-loaded-players-real-loading-stages-to-the-page-through-one-signal)
- [Share a page's state with its lazily loaded scene through a Copy struct of signals](#share-a-pages-state-with-its-lazily-loaded-scene-through-a-copy-struct-of-signals)
- [Read the page's controls into a plain frame state, and send one-shot commands as counters](#read-the-pages-controls-into-a-plain-frame-state-and-send-one-shot-commands-as-counters)

## Related blueprints

- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - the root component that makes the set-up call with the session hooks and provides the shared state
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the generated client calls and the ApiError these resources hold
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - hub messages that feed signals and change stamps that reload a resource
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - the routes and not-found pages that content loading falls back to
- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the toasts, skeletons, error and empty states these recipes render
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - the lazily loaded pieces whose state crosses through signals
- [BLUEPRINTS-BrowserInterop.md](BLUEPRINTS-BrowserInterop.md) - frames, timers and element positions read from Rust
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - state topics no sample shows yet, such as browser storage and localised text, dates and money

---

## Global state: who is signed in and short notices

### Keep who is signed in in one global signal and tell SignalR when it changes

**When you want this.** Every component needs to read the current user, the
REST client's hook and a hub handler must be able to sign the page out, and
the hubs that need sign-in must connect only while someone is signed in.

**The shape.** A `GlobalSignal<Session>` with `Loading`, `SignedOut` and
`SignedIn(UserResponse)`. Every change goes through one private `set`, which
works out from the old and new value whether the SignalR client must be told
(`signalr::session_started()` / `signalr::session_ended()`), writes the signal
only when the value differs, then tells the client. A pure function makes the
decision, so it is tested natively.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
//! Who is signed in. Held in one global signal so the REST client and the session hub can sign
//! the user out when a session ends, and every component can read the current user. Every change
//! of who is signed in is passed on to the SignalR client, so the hubs that need sign-in connect
//! only while someone is signed in.

use codebrix_webplatform::signalr;
use dioxus::dioxus_core::spawn_forever;
use dioxus::prelude::*;

use crate::api;
use crate::api::models::{SessionEndReason, UserResponse};
use crate::state::toast;

#[derive(Clone, Debug, PartialEq)]
pub enum Session {
    /// `GET /api/auth/me` has not answered yet.
    Loading,
    SignedOut,
    SignedIn(UserResponse),
}

pub static SESSION: GlobalSignal<Session> = Signal::global(|| Session::Loading);

/// The notice shown when a session ends because the REST client could not renew it.
const EXPIRED_NOTICE: &str = "Your session has ended. Sign in again to continue.";

/// What the SignalR client must be told when the session goes from `before` to `after`.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum HubSession {
    Started,
    Ended,
}

fn hub_session_change(before: &Session, after: &Session) -> Option<HubSession> {
    match (before, after) {
        (Session::SignedIn(_), Session::SignedIn(_)) => None,
        (_, Session::SignedIn(_)) => Some(HubSession::Started),
        (Session::SignedOut, Session::SignedOut) => None,
        (_, Session::SignedOut) => Some(HubSession::Ended),
        (_, Session::Loading) => None,
    }
}

/// Replaces the session and tells the SignalR client when sign-in starts or ends.
fn set(next: Session) {
    let change = hub_session_change(&SESSION.peek(), &next);
    if *SESSION.peek() != next {
        *SESSION.write() = next;
    }
    match change {
        Some(HubSession::Started) => signalr::session_started(),
        Some(HubSession::Ended) => signalr::session_ended(),
        None => {}
    }
}

/// The signed-in user, if any.
pub fn current_user() -> Option<UserResponse> {
    match &*SESSION.read() {
        Session::SignedIn(user) => Some(user.clone()),
        _ => None,
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
pub fn signed_in(user: UserResponse) {
    set(Session::SignedIn(user));
}

/// Replaces the stored user after a profile change or a session refresh (the platform's clients
/// call it with the refresh answer; see `main.rs`).
pub fn update_user(user: UserResponse) {
    let signed_in = matches!(*SESSION.peek(), Session::SignedIn(_));
    if signed_in {
        set(Session::SignedIn(user));
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
    #[test]
    fn hubs_hear_about_signing_in_and_out_but_not_profile_changes() {
        assert_eq!(hub_session_change(&Session::Loading, &user()), Some(HubSession::Started));
        assert_eq!(hub_session_change(&Session::SignedOut, &user()), Some(HubSession::Started));
        assert_eq!(hub_session_change(&user(), &user()), None);
        assert_eq!(hub_session_change(&user(), &Session::SignedOut), Some(HubSession::Ended));
        assert_eq!(hub_session_change(&Session::Loading, &Session::SignedOut), Some(HubSession::Ended));
        assert_eq!(hub_session_change(&Session::SignedOut, &Session::SignedOut), None);
    }
```

**Watch for.**
- `SESSION.peek()` reads without subscribing the caller; `set` is called from
  hooks and handlers, not from render.
- A profile change or a refresh replaces the user without telling the hubs
  (`SignedIn` to `SignedIn` is `None`): the connections stay up.
- `update_user` does nothing when nobody is signed in, so a late refresh answer
  cannot sign a page back in.

**See also.** "Start the frontend with one root component that sets the
platform up first" (where `update_user` and `session_ended` are handed to the
platform) and "Hold the router back behind a startup splash until the session
is known" in BLUEPRINTS-AppStructureAndStartup.md; AGENT-README.txt, SIGNING
IN AND OUT, under the SignalR client.

### Explain why a session ended with a notice

**Also seen in.** `samples/WorkSite/frontend/src/live/app_hubs.rs` (the session hub's handler calls `ended_elsewhere`)

**When you want this.** A page is signed out because its session could not be
renewed, or because the user signed out or changed the password in another tab,
and the user should be told which.

**The shape.** One private `end(notice)` shows an info toast only if someone
was signed in, then signs the page out. The REST client's `on_session_ended`
hook is `session_ended` (a fixed sentence); the session hub's handler calls
`ended_elsewhere(reason)`, whose sentence comes from a match on the generated
`SessionEndReason` enum. A test walks `SessionEndReason::ALL` so a new reason
needs a sentence.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
/// Signs this page out at once with `notice` (only if someone was signed in). The app shell then
/// goes to the sign-in page, which returns to where the user was.
fn end(notice: &str) {
    let was_signed_in = matches!(*SESSION.peek(), Session::SignedIn(_));
    if was_signed_in {
        toast::info(notice);
    }
    set(Session::SignedOut);
}

/// Called by the REST client when a request is still 401 after one refresh.
pub fn session_ended() {
    end(EXPIRED_NOTICE);
}

/// Called when the session hub says this session has ended somewhere else.
pub fn ended_elsewhere(reason: SessionEndReason) {
    end(end_notice(reason));
}

/// Why this page was signed out, as a sentence for the notice.
pub fn end_notice(reason: SessionEndReason) -> &'static str {
    match reason {
        SessionEndReason::SignedOut => "You signed out in another tab, so this page has been signed out too.",
        SessionEndReason::PasswordChanged => {
            "Your password was changed in another session, so this one has ended. Sign in with the new password."
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
    #[test]
    fn every_end_reason_has_its_own_sentence() {
        let signed_out = end_notice(SessionEndReason::SignedOut);
        let password = end_notice(SessionEndReason::PasswordChanged);
        assert_ne!(signed_out, password);
        assert!(password.contains("password"));
        for reason in SessionEndReason::ALL {
            assert!(end_notice(reason).ends_with('.'));
            assert_ne!(end_notice(reason), EXPIRED_NOTICE);
        }
    }
```

**Watch for.** The app shell's redirect (see "Send a signed-out visitor to
sign-in and bring them back" in BLUEPRINTS-SecurityAndAuth.md) does the
navigation; `end` only changes state. The notice itself is a toast (see "Keep
short notices in a global list with a cap").

### Update the profile and the session together

**Also seen in.** `samples/WorkSite/frontend/src/state/session.rs` (`update_user`)

**When you want this.** After the user edits their name or email, the frame's
initials, the greeting and every other reader of the session should show the
new values without reloading anything.

**The shape.** The profile form sends the generated `update_profile` call and
passes the returned user to `session::update_user`, which replaces the
signed-in user in the global signal (and, since the session stays signed in,
does not touch the hubs). The Save button is disabled while nothing has
changed. The section is keyed by the user's id.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/account.rs
#[component]
pub fn Account() -> Element {
    let Some(user) = current_user() else {
        return rsx! {};
    };
    let since = Date::parse_timestamp(&user.created_at).map(|d| d.format_medium());
    rsx! {
        PageTitle { title: "Account" }
        div { class: "space-y-6",
            PageHeader { title: "Account", description: "Your details, your password and your session." }
            div { class: "{CARD} flex items-center gap-4 p-5 sm:p-6",
                span { class: "flex size-14 shrink-0 items-center justify-center rounded-full bg-indigo-100 text-lg font-bold text-indigo-700", "aria-hidden": "true",
                    "{format::initials(&user.first_name, &user.last_name)}"
                }
                div { class: "min-w-0",
                    p { class: "truncate text-lg font-semibold text-slate-900", "{user.full_name()}" }
                    p { class: "truncate text-sm text-slate-500",
                        "@{user.username}"
                        if let Some(since) = since {
                            " \u{00b7} member since {since}"
                        }
                    }
                }
            }
            ProfileSection { key: "{user.id}", user: user.clone() }
            PasswordSection { username: user.username.clone() }
            SignOutSection {}
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/account.rs
const PROFILE_FIELDS: [&str; 3] = ["firstName", "lastName", "email"];

#[component]
fn ProfileSection(user: UserResponse) -> Element {
    let start = user.clone();
    let first_name = use_signal(|| start.first_name.clone());
    let start = user.clone();
    let last_name = use_signal(|| start.last_name.clone());
    let start = user.clone();
    let email = use_signal(|| start.email.clone());
    let mut busy = use_signal(|| false);
    let mut form_error = use_signal(|| None::<String>);
    let mut errors = use_signal(|| [None::<String>, None, None]);

    let unchanged = first_name().trim() == user.first_name
        && last_name().trim() == user.last_name
        && email().trim() == user.email;

    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let checks = [
            validate::required(&first_name(), "your first name", validate::NAME_MAX).err(),
            validate::required(&last_name(), "your last name", validate::NAME_MAX).err(),
            validate::email(&email()).err(),
        ];
        let ok = checks.iter().all(Option::is_none);
        errors.set(checks);
        form_error.set(None);
        if !ok {
            return;
        }
        let body = ProfileRequest {
            first_name: first_name().trim().to_string(),
            last_name: last_name().trim().to_string(),
            email: email().trim().to_string(),
        };
        busy.set(true);
        spawn(async move {
            let result = api::auth::update_profile(&body).await;
            busy.set(false);
            match result {
                Ok(updated) => {
                    toast::success("Your profile has been saved.");
                    session::update_user(updated);
                }
                Err(err) => {
                    let mut next = [None, None, None];
                    for (slot, field) in next.iter_mut().zip(PROFILE_FIELDS) {
                        *slot = err.field(field);
                    }
                    errors.set(next);
                    form_error.set(Some(err.form_message(&PROFILE_FIELDS)));
                }
            }
        });
    };
```

**Watch for.** `current_user()` returns `None` only in the moment between
sign-out and the redirect; the page renders nothing then.

### Show different calls to action to signed-in visitors on public pages

**Also seen in.** `samples/WorkSite/frontend/src/layouts/public.rs`

**When you want this.** A visitor who is already signed in should see "Open
your dashboard" on the marketing pages instead of "Create an account".

**The shape.** The page reads the global session signal while rendering;
reading it subscribes the page, so it re-renders when the session changes.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/home.rs
#[component]
pub fn Home() -> Element {
    let signed_in = matches!(*SESSION.read(), Session::SignedIn(_));
    rsx! {
        PageTitle { title: "Time tracking for client work" }

        // Hero.
        section { class: "relative isolate overflow-hidden",
            div { class: "absolute inset-x-0 top-0 -z-10 h-[36rem] bg-linear-to-b from-indigo-50/80 via-white to-white", "aria-hidden": "true" }
            div { class: "mx-auto max-w-6xl px-4 pt-14 pb-16 sm:px-6 sm:pt-20 lg:px-8 lg:pt-24",
                div { class: "mx-auto max-w-3xl text-center",
                    p { class: "inline-flex items-center gap-2 rounded-full bg-white px-3 py-1 text-xs font-semibold text-indigo-700 shadow-sm ring-1 ring-indigo-100",
                        Icon { name: IconName::Clock, class: "size-4" }
                        "Time tracking for client work"
                    }
                    h1 { class: "mt-6 text-4xl font-bold tracking-tight text-balance text-slate-900 sm:text-5xl lg:text-6xl",
                        "Know where your working hours go."
                    }
                    p { class: "mx-auto mt-6 max-w-2xl text-lg leading-8 text-pretty text-slate-600",
                        "WorkSite keeps a simple record of the time you spend for each client and project, and turns it into reports you can read at a glance and export when it is time to bill."
                    }
                    div { class: "mt-9 flex flex-col items-stretch justify-center gap-3 sm:flex-row sm:items-center",
                        if signed_in {
                            Link { to: Route::Dashboard {}, class: HERO_PRIMARY,
                                "Open your dashboard"
                                Icon { name: IconName::ArrowRight, class: "size-4" }
                            }
                        } else {
                            Link { to: Route::Register {}, class: HERO_PRIMARY,
                                "Create an account"
                                Icon { name: IconName::ArrowRight, class: "size-4" }
                            }
                        }
                        Link { to: Route::Tour {}, class: HERO_SECONDARY, "Take the tour" }
                    }
```

### Keep short notices in a global list with a cap

**When you want this.** Any code - a page, a hub handler, the session hook -
should be able to show "Saved" or "Could not save" without passing anything
around.

**The shape.** A `GlobalSignal<Vec<Toast>>` and free functions `success`,
`error`, `info` (and `show` with a kind). Ids come from a thread-local counter;
the oldest notices give way when more than four are on screen. `dismiss`
removes one by id.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/toast.rs
//! Short notices shown in the corner of the screen after an action succeeds or fails.

use std::cell::Cell;

use dioxus::prelude::*;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ToastKind {
    Success,
    Error,
    Info,
    /// Something to look at, though nothing failed (a notification from the server).
    Warning,
}

#[derive(Clone, Debug, PartialEq)]
pub struct Toast {
    pub id: u64,
    pub kind: ToastKind,
    pub message: String,
}

pub static TOASTS: GlobalSignal<Vec<Toast>> = Signal::global(Vec::new);

thread_local! {
    static NEXT_ID: Cell<u64> = const { Cell::new(1) };
}

/// The most notices on screen at once; older ones give way.
const MAX_VISIBLE: usize = 4;

/// Shows a notice of any kind.
pub fn show(kind: ToastKind, message: impl Into<String>) {
    let id = NEXT_ID.with(|next| {
        let id = next.get();
        next.set(id + 1);
        id
    });
    let mut toasts = TOASTS.write();
    toasts.push(Toast {
        id,
        kind,
        message: message.into(),
    });
    let excess = toasts.len().saturating_sub(MAX_VISIBLE);
    toasts.drain(..excess);
}

pub fn success(message: impl Into<String>) {
    show(ToastKind::Success, message);
}

pub fn error(message: impl Into<String>) {
    show(ToastKind::Error, message);
}

pub fn info(message: impl Into<String>) {
    show(ToastKind::Info, message);
}

pub fn dismiss(id: u64) {
    TOASTS.write().retain(|t| t.id != id);
}
```

**See also.** "Explain why a session ended with a notice" (a caller outside
any page); the `Toaster {}` the root component renders, in "Start the frontend
with one root component that sets the platform up first" in
BLUEPRINTS-AppStructureAndStartup.md.

## Loading data from the backend

### Load a list with use_resource and render all four states

**Also seen in.** `samples/WorkSite/frontend/src/pages/app/projects.rs`, `time.rs`, `dashboard.rs` and `reports.rs` in the same folder

**When you want this.** A page loads its data from the backend and must show
a placeholder while waiting, the error with a retry, an empty state with a call
to action, and the data.

**The shape.** `use_resource` runs the generated client call; it re-runs when
any signal it reads changes (a filter, the change stamp). The markup matches on
`&*resource.read()`: `None` (loading), `Some(Err(err))` (the `ApiError`'s
`message()` and `restart()` as the retry), `Some(Ok(list))` when empty, and
`Some(Ok(list))`. After a change the page made itself, `restart()` loads again.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
#[component]
pub fn Clients() -> Element {
    let mut show_archived = use_signal(|| false);
    let mut dialog = use_signal(|| Dialog::None);
    let mut busy_id = use_signal(|| None::<String>);
    let mut deleting = use_signal(|| false);
    let mut delete_error = use_signal(|| None::<String>);
    // Loads again when clients, their projects or their hours change elsewhere.
    let changes = use_change_stamp(CLIENTS_WITH_TOTALS);
    let mut clients = use_resource(move || {
        let _ = changes();
        let archived = show_archived();
        async move { api::clients::list(Some(archived)).await }
    });
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
            match &*clients.read() {
                None => rsx! { div { class: CARD, SkeletonRows { rows: 4 } } },
                Some(Err(err)) => rsx! {
                    div { class: CARD, ErrorState { message: err.message(), onretry: move |_| clients.restart() } }
                },
                Some(Ok(list)) if list.is_empty() => rsx! {
                    div { class: CARD,
                        EmptyState {
                            icon: IconName::Building,
                            title: if show_archived() { "No clients yet" } else { "No active clients" },
                            message: "Add the first client you work for. You can then create projects for it and record time.",
                            button { r#type: "button", class: BTN_PRIMARY, onclick: move |_| dialog.set(Dialog::Add),
                                Icon { name: IconName::Plus, class: "size-4" }
                                "New client"
                            }
                        }
                    }
                },
                Some(Ok(list)) => rsx! {
                    ul { class: "grid gap-4 sm:grid-cols-2 xl:grid-cols-3",
                        for client in list.iter().cloned() {
                            ClientCard {
                                key: "{client.id}",
                                client: client.clone(),
                                busy: busy_id() == Some(client.id.clone()),
                                onedit: move |c| dialog.set(Dialog::Edit(c)),
                                onarchive: move |(c, archived)| set_archived(c, archived),
                                ondelete: move |c| {
                                    delete_error.set(None);
                                    dialog.set(Dialog::Delete(c));
                                },
                            }
                        }
                    }
                },
            }
```

**Watch for.**
- `ApiError::message()` is always a sentence fit to show, whatever failed
  (server problem, network, offline).
- Read signals inside the resource's closure, not inside the `async` block, so
  the resource tracks them.

**See also.** "Build a list request from filter signals in a memo that can
refuse"; "Keep the old results on screen, dimmed, while new ones load".

### Build a list request from filter signals in a memo that can refuse

**Also seen in.** `samples/WorkSite/frontend/src/pages/app/reports.rs` (`ReportFilter`)

**When you want this.** A list depends on several filter controls, some of
which can be invalid (a custom range with the start after the end), and the
page should neither send a bad request nor show stale results as current.

**The shape.** A `use_memo` returns `Result<ListQuery, String>`: the generated
query type, built from the signals, or the sentence saying why it cannot be
sent. The resource maps it through the `Paged` helper and returns `None`
without a request when it is an error; the markup has a case for that. The
error also feeds the filter's `error` prop.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
    // The filter as the API sees it, or the reason it cannot be sent.
    let filter = use_memo(move || -> Result<ListQuery, String> {
        let (range_from, range_to) = match preset() {
            RangePreset::AllTime => (None, None),
            RangePreset::Custom => {
                let (f, t) = validate::date_range(&from(), &to())?;
                (Some(f), Some(t))
            }
            other => {
                let (f, t) = other.range(today).unwrap_or((today, today));
                (Some(f), Some(t))
            }
        };
        let some = |s: String| if s.is_empty() { None } else { Some(s) };
        Ok(ListQuery {
            from: range_from,
            to: range_to,
            client_id: some(client_id()),
            project_id: some(project_id()),
            billable: match billable().as_str() {
                "true" => Some(true),
                "false" => Some(false),
                _ => None,
            },
            page: None,
            page_size: None,
        })
    });
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
    let mut entries = use_resource(move || {
        let _ = entry_changes();
        let request = filter().map(|f| f.paged(page(), PAGE_SIZE));
        async move {
            match request {
                Ok(request) => Some(api::time_entries::list(&request).await),
                Err(_) => None,
            }
        }
    });
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
                match &*entries.read() {
                    None => rsx! {
                        ResultsHeader { range_text: range_text.clone(), count: None, hours: None }
                        SkeletonRows { rows: 6 }
                    },
                    Some(None) => rsx! {
                        ResultsHeader { range_text: range_text.clone(), count: None, hours: None }
                        p { class: "px-6 py-12 text-center text-sm text-slate-500", "Fix the date range to see entries." }
                    },
                    Some(Some(Err(err))) => rsx! {
                        ErrorState { message: err.message(), onretry: move |_| entries.restart() }
                    },
```

### Go back to the first page whenever a filter changes

**When you want this.** The user is on page 4 of the results and narrows the
filter; page 4 may no longer exist.

**The shape.** An effect reads the filter memo (so it runs when the filter
changes) and resets the page signal to 1, reading the page with `peek()` so the
effect does not also run on every page change.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
    // Any change to the filters goes back to the first page.
    use_effect(move || {
        let _ = filter();
        if *page.peek() != 1 {
            page.set(1);
        }
    });
```

### Keep the old results on screen, dimmed, while new ones load

**When you want this.** Paging or filtering should not flash a skeleton every
time; the previous page should stay, visibly out of date, until the next one
arrives.

**The shape.** `resource.state()` is `UseResourceState::Pending` while it
re-runs, and `resource.read()` still holds the previous value. When both hold,
the results section gets `opacity-60` and `aria-busy="true"`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
    // While new results load, the old ones stay in view, dimmed.
    let refreshing = *entries.state().read() == UseResourceState::Pending && entries.read().is_some();
    let fade = if refreshing { "opacity-60" } else { "opacity-100" };
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
            section {
                class: "{CARD} {fade} transition-opacity",
                "aria-labelledby": "results-heading",
                "aria-busy": if refreshing { "true" } else { "false" },
```

### Fetch the site's shared frame once in the layout and hand it to every page

**When you want this.** Every word of a content site comes from the backend: the
navigation, the footer, the skip-link text, the not-found page, the loading lines.
They should be fetched once per visit, not once per page, and the frame should
not jump when they arrive.

**The shape.** The layout starts `use_resource(content::site)` (a generated client
call) and puts the resource itself into context with `use_context_provider`. A
type alias names the resource; a `use_site()` helper reads it from context and
returns `Option<SiteContent>`. Until the answer comes the layout draws an empty
header of the bar's height and no footer. The `SuspenseBoundary` fallback takes
its label and a loading line from the frame.

**Code.**

```rust
// Pattern
use codebrix_webplatform::api::ApiResult;
use dioxus::prelude::*;

use crate::generated::models::SiteContent;

/// The site's frame as the layout asked for it.
pub type SiteResource = Resource<ApiResult<SiteContent>>;

/// The frame every page shares, once the backend has answered (None until then).
pub fn use_site() -> Option<SiteContent> {
    let site: SiteResource = use_context();
    let value = site.read();
    match &*value {
        Some(Ok(content)) => Some(content.clone()),
        _ => None,
    }
}

/// The browser tab's title for a page: "Page - Site"; the site's name alone on the home page.
pub fn page_title(title: &str, site: &Option<SiteContent>) -> String {
    match site {
        Some(site) if site.names.site != title => format!("{title} - {}", site.names.site),
        _ => title.to_string(),
    }
}
```

```rust
// Pattern
#[component]
pub fn SiteLayout() -> Element {
    let site: SiteResource = use_resource(content::site);
    use_context_provider(|| site);
    let current = use_route::<Route>().to_string();
    let data = match &*site.read() {
        Some(Ok(content)) => Some(content.clone()),
        _ => None,
    };
    let chrome = data.as_ref().map(|s| s.chrome.clone()).unwrap_or_default();
    let loading_label = chrome.loading_label.clone();
    rsx! {
        div { class: "flex min-h-dvh flex-col",
            if data.is_some() {
                NavBar { links: placed(data.as_ref().unwrap()), current: current.clone(), label: chrome.navigation_label.clone() }
            } else {
                // The bar's height, so nothing moves when the words arrive.
                header { class: "sticky top-0 z-40 h-16 border-b" }
            }
            main { id: "content", class: "flex-1", tabindex: "-1",
                SuspenseBoundary {
                    fallback: move |_| rsx! { LoadingMark { label: loading_label.clone() } },
                    Outlet::<Route> {}
                }
            }
            if let Some(site) = data.as_ref() {
                Footer { content: footer_text(site) }
            }
        }
    }
}
```

**Watch for.** Provide the RESOURCE, not its value: pages that read it through
`use_site()` re-render when it resolves. A page that needs a word before the frame
has arrived (the not-found page) renders nothing until then rather than inventing
a fallback text.

**See also.** "Load a page's content by its slug and suspend until it arrives";
"Share one state object through context and start its loops once" (context
from the root component instead of a layout).

### Load a page's content by its slug and suspend until it arrives

**When you want this.** Pages hold layout, not copy: each page asks the backend
for its words by slug. While they travel the layout's loading mark should show
(the same one that shows while the route's piece downloads), and a slug the
backend does not know should give the not-found page.

**The shape.** One helper, `use_page(slug)`, wraps the generated client call in
`use_resource(use_reactive!(...))` (so a new slug in a parameterised route fetches
again) and calls `suspend()?`, which hands the component's suspension to the
nearest `SuspenseBoundary`. It returns the client's `Result`; the page destructures
`Ok` and renders the not-found component on `Err`. A small `take_first` pulls the
first section of a kind out for a hand-placed part.

**Code.**

```rust
// Pattern
use codebrix_webplatform::api::ApiError;
use dioxus::prelude::*;

use crate::generated::models::{ContentPage, ContentSection, SectionKind};

/// A page's words by its slug. Suspends (the layout shows the loading mark) until they arrive.
pub fn use_page(slug: String) -> Result<Result<ContentPage, ApiError>, RenderError> {
    let page = use_resource(use_reactive!(|(slug,)| async move { crate::generated::api::content::page(&slug).await }));
    let value = page.suspend()?;
    let result = value.read().clone();
    Ok(result)
}

/// Takes the first section of a kind out of a page's sections.
pub fn take_first(sections: &mut Vec<ContentSection>, kind: SectionKind) -> Option<ContentSection> {
    let index = sections.iter().position(|s| s.kind == kind)?;
    Some(sections.remove(index))
}
```

```rust
// Pattern
#[component]
pub fn EntryPage(slug: Slug) -> Element {
    let Ok(page) = use_page(format!("entries/{slug}"))? else {
        return rsx! { Missing {} };
    };
    let mut sections = page.sections.clone();
    let opening = match take_first(&mut sections, SectionKind::Figure) {
        Some(figure) => Opening::Figure(figure),
        None => Opening::Heading,
    };
    rsx! {
        TitleOf { page: page.clone() }
        Part { block: Block::Opening { page: page.clone(), opening } }
        Part { block: Block::Sections { sections, hint: Hint::Standard } }
    }
}
```

**Watch for.** `suspend()?` must come before anything that depends on the value;
hooks after it still run in the same order on every render because the early
return happens only while suspended. A second list the page needs at once (the
entries of an index) can suspend the same way:
`let entries = use_resource(api::entries::list).suspend()?;`.

**See also.** "Show the not-found page for unknown content as well as unknown
addresses" in BLUEPRINTS-RoutingAndNavigation.md; "Fetch the site's shared
frame once in the layout and hand it to every page" (the `SuspenseBoundary`
that shows the loading mark).

## Dates, ranges and values worked out while rendering

### Read today's date once from the browser

**Also seen in.** `samples/WorkSite/frontend/src/pages/app/dashboard.rs`, `samples/WorkSite/frontend/src/pages/app/reports.rs`

**When you want this.** Filters and forms default to "this month" or "today"
in the user's own time zone.

**The shape.** `use_hook(browser::today)` reads the local calendar date once
per page mount, through the shared crate; the date ranges are then computed
with pure functions from it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
#[component]
pub fn TimeLog() -> Element {
    let today = use_hook(browser::today);
    let (start, end) = RangePreset::ThisMonth.range(today).unwrap_or((today, today));

    let preset = use_signal(|| RangePreset::ThisMonth);
    let from = use_signal(|| start.to_iso());
    let to = use_signal(|| end.to_iso());
    let client_id = use_signal(String::new);
    let mut project_id = use_signal(String::new);
    let billable = use_signal(String::new);
    let mut page = use_signal(|| 1i32);
```

**Watch for.** This is a signed-in page. On a public page that is prerendered,
ask `browser::today_if_known()` in the component's body instead ("Leave open
what only the visitor's browser knows" in BLUEPRINTS-PrerenderedPages.md).

**See also.** "Describe date-range presets as an enum with keys, labels and
ranges" (the `RangePreset` used here); AGENT-README.txt, THE SHARED RUST CRATE
(`browser::today`).

### Describe date-range presets as an enum with keys, labels and ranges

**Also seen in.** `samples/WorkSite/frontend/src/components/filters.rs` (the select built from `RangePreset::ALL`)

**When you want this.** Several pages offer "Today", "This week", "Last month"
and a custom range, and the menu, the filter and the request all need the same
dates.

**The shape.** A `Copy` enum with `ALL` in menu order, a `key` for the select's
value, a `label` for its text, `from_key`, and `range(today)` returning the
inclusive range (`None` for all time and custom). The calendar arithmetic comes
from the shared crate's `Date` (`start_of_week`, `add_months`,
`end_of_month`). Tested natively.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/dates.rs
//! The date ranges the time log and the reports page offer. The calendar date itself, its
//! arithmetic and its formatting come from the platform's shared crate. Pure logic: compiles and
//! is tested on the host.

use codebrix_webplatform::dates::Date;

/// The date-range choices offered by the time list and the reports page.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum RangePreset {
    Today,
    ThisWeek,
    LastWeek,
    ThisMonth,
    LastMonth,
    Last30Days,
    ThisYear,
    AllTime,
    Custom,
}

impl RangePreset {
    /// Every preset, in the order a menu shows them.
    pub const ALL: [RangePreset; 9] = [
        RangePreset::Today,
        RangePreset::ThisWeek,
        RangePreset::LastWeek,
        RangePreset::ThisMonth,
        RangePreset::LastMonth,
        RangePreset::Last30Days,
        RangePreset::ThisYear,
        RangePreset::AllTime,
        RangePreset::Custom,
    ];

    pub fn key(self) -> &'static str {
        match self {
            RangePreset::Today => "today",
            RangePreset::ThisWeek => "this-week",
            RangePreset::LastWeek => "last-week",
            RangePreset::ThisMonth => "this-month",
            RangePreset::LastMonth => "last-month",
            RangePreset::Last30Days => "last-30-days",
            RangePreset::ThisYear => "this-year",
            RangePreset::AllTime => "all-time",
            RangePreset::Custom => "custom",
        }
    }

    pub fn label(self) -> &'static str {
        match self {
            RangePreset::Today => "Today",
            RangePreset::ThisWeek => "This week",
            RangePreset::LastWeek => "Last week",
            RangePreset::ThisMonth => "This month",
            RangePreset::LastMonth => "Last month",
            RangePreset::Last30Days => "Last 30 days",
            RangePreset::ThisYear => "This year",
            RangePreset::AllTime => "All time",
            RangePreset::Custom => "Custom range",
        }
    }

    pub fn from_key(key: &str) -> Option<RangePreset> {
        RangePreset::ALL.iter().copied().find(|p| p.key() == key)
    }

    /// The inclusive range for `today`. `None` for `AllTime` (no limit) and `Custom` (the caller
    /// holds the dates).
    pub fn range(self, today: Date) -> Option<(Date, Date)> {
        match self {
            RangePreset::Today => Some((today, today)),
            RangePreset::ThisWeek => {
                let start = today.start_of_week();
                Some((start, start.add_days(6)))
            }
            RangePreset::LastWeek => {
                let start = today.start_of_week().add_days(-7);
                Some((start, start.add_days(6)))
            }
            RangePreset::ThisMonth => Some((today.start_of_month(), today.end_of_month())),
            RangePreset::LastMonth => {
                let last = today.start_of_month().add_months(-1);
                Some((last, last.end_of_month()))
            }
            RangePreset::Last30Days => Some((today.add_days(-29), today)),
            RangePreset::ThisYear => Some((
                today.start_of_year(),
                Date {
                    month: 12,
                    day: 31,
                    ..today
                },
            )),
            RangePreset::AllTime | RangePreset::Custom => None,
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/dates.rs
    #[test]
    fn presets_give_inclusive_ranges() {
        let today = d("2026-11-17");
        assert_eq!(RangePreset::Today.range(today), Some((today, today)));
        assert_eq!(RangePreset::ThisWeek.range(today), Some((d("2026-11-16"), d("2026-11-22"))));
        assert_eq!(RangePreset::LastWeek.range(today), Some((d("2026-11-09"), d("2026-11-15"))));
        assert_eq!(RangePreset::ThisMonth.range(today), Some((d("2026-11-01"), d("2026-11-30"))));
        assert_eq!(RangePreset::LastMonth.range(today), Some((d("2026-10-01"), d("2026-10-31"))));
        assert_eq!(RangePreset::Last30Days.range(today), Some((d("2026-10-19"), today)));
        assert_eq!(RangePreset::ThisYear.range(today), Some((d("2026-01-01"), d("2026-12-31"))));
        assert_eq!(RangePreset::AllTime.range(today), None);
        assert_eq!(RangePreset::LastMonth.range(d("2026-01-05")), Some((d("2025-12-01"), d("2025-12-31"))));
    }
```

### Show the periods with no data as well as the ones the API returns

**Also seen in.** `samples/WorkSite/frontend/src/pages/app/reports.rs` (joins the API's rows to these keys)

**When you want this.** The API lists only the days, weeks or months that have
entries, but a chart over a range should show the empty ones as zero-height
columns.

**The shape.** `period_keys` produces every period key from `from` to `to` in
the same form the API writes (days `yyyy-MM-dd`, weeks as their Monday, months
`yyyy-MM`), with a limit so a huge range gives `None` instead of thousands of
columns. The page joins the API's rows to these keys. `period_axis_label` and
`period_title` turn a key into a short label and a readable title with the
shared crate's `Date` helpers.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/report.rs
//! Report grouping and the arithmetic behind the SVG charts. Pure logic.

use codebrix_webplatform::dates::{month_name, month_short, Date};

/// How the reports page groups its rows (`groupBy` in the API).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum GroupBy {
    Client,
    Project,
    Day,
    Week,
    Month,
}

impl GroupBy {
    pub const ALL: [GroupBy; 5] = [
        GroupBy::Client,
        GroupBy::Project,
        GroupBy::Day,
        GroupBy::Week,
        GroupBy::Month,
    ];

    pub fn key(self) -> &'static str {
        match self {
            GroupBy::Client => "client",
            GroupBy::Project => "project",
            GroupBy::Day => "day",
            GroupBy::Week => "week",
            GroupBy::Month => "month",
        }
    }

    pub fn label(self) -> &'static str {
        match self {
            GroupBy::Client => "Client",
            GroupBy::Project => "Project",
            GroupBy::Day => "Day",
            GroupBy::Week => "Week",
            GroupBy::Month => "Month",
        }
    }

    pub fn from_key(key: &str) -> Option<GroupBy> {
        GroupBy::ALL.iter().copied().find(|g| g.key() == key)
    }

    /// Day, week and month rows are periods in time order; the others are ranked categories.
    pub fn is_period(self) -> bool {
        matches!(self, GroupBy::Day | GroupBy::Week | GroupBy::Month)
    }
}

/// The short axis label for a period row's `key`: "Nov 17" for days and weeks, "Nov" (or
/// "Nov 2026" when `with_year`) for months. Falls back to the key itself.
pub fn period_axis_label(group_by: GroupBy, key: &str, with_year: bool) -> String {
    match group_by {
        GroupBy::Day | GroupBy::Week => Date::parse(key)
            .map(Date::format_day_month)
            .unwrap_or_else(|| key.to_string()),
        GroupBy::Month => {
            let parsed = key
                .split_once('-')
                .and_then(|(y, m)| Some((y.parse::<i32>().ok()?, m.parse::<u32>().ok()?)))
                .filter(|(_, m)| (1..=12).contains(m));
            match parsed {
                Some((year, month)) if with_year => format!("{} {}", month_short(month), year),
                Some((_, month)) => month_short(month).to_string(),
                None => key.to_string(),
            }
        }
        GroupBy::Client | GroupBy::Project => key.to_string(),
    }
}

/// The key of every period from `from` to `to` (inclusive) as the API writes them: days as
/// `yyyy-MM-dd`, weeks as their Monday's date, months as `yyyy-MM`. The API lists only periods
/// that have entries; a chart uses these keys to show the empty ones too. `None` for client and
/// project grouping, a reversed range, or more than `limit` periods.
pub fn period_keys(group_by: GroupBy, from: Date, to: Date, limit: usize) -> Option<Vec<String>> {
    if from > to {
        return None;
    }
    let mut keys = Vec::new();
    match group_by {
        GroupBy::Day | GroupBy::Week => {
            let (mut day, step) = if group_by == GroupBy::Day { (from, 1) } else { (from.start_of_week(), 7) };
            while day <= to {
                keys.push(day.to_iso());
                if keys.len() > limit {
                    return None;
                }
                day = day.add_days(step);
            }
        }
        GroupBy::Month => {
            let mut month = from.start_of_month();
            while month <= to {
                keys.push(format!("{:04}-{:02}", month.year, month.month));
                if keys.len() > limit {
                    return None;
                }
                month = month.add_months(1);
            }
        }
        GroupBy::Client | GroupBy::Project => return None,
    }
    Some(keys)
}

/// A readable name for a period key: "Tue, Nov 17, 2026", "Week of Nov 16, 2026",
/// "November 2026". Falls back to the key.
pub fn period_title(group_by: GroupBy, key: &str) -> String {
    match group_by {
        GroupBy::Day => Date::parse(key)
            .map(|d| format!("{}, {}", d.weekday_short(), d.format_medium()))
            .unwrap_or_else(|| key.to_string()),
        GroupBy::Week => Date::parse(key)
            .map(|d| format!("Week of {}", d.format_medium()))
            .unwrap_or_else(|| key.to_string()),
        GroupBy::Month => Date::parse(&format!("{key}-01"))
            .map(|d| format!("{} {}", month_name(d.month), d.year))
            .unwrap_or_else(|| key.to_string()),
        GroupBy::Client | GroupBy::Project => key.to_string(),
    }
}
```

**Watch for.** Weeks start on the Monday on or before `from`
(`Date::start_of_week`), matching the backend's grouping.

### Keep a row of quantities in one signal and total them while rendering

**When you want this.** A form has one number field per product and a summary
that updates as the user types.

**The shape.** One `Signal<Vec<u32>>` holds every quantity, indexed like the
product list. Each input writes its own slot through `quantities.write()[i]`;
the subtotal, discount and total are computed at the top of the component
from `quantities.read()`, so every keystroke re-renders the summary.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
    let subtotal: i64 = PRODUCTS.iter().zip(quantities.read().iter()).map(|(p, q)| p.unit_price * *q as i64).sum();
    let reduction = subtotal * discount() as i64 / 100;
    let total = subtotal - reduction;
    let line_count = quantities.read().iter().filter(|q| **q > 0).count();
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
                                        input {
                                            id: "qty-{product.sku}",
                                            r#type: "number",
                                            min: "0",
                                            max: "999",
                                            inputmode: "numeric",
                                            class: "block min-h-10 w-24 rounded-lg border-0 px-3 py-2 text-right text-base text-gray-900 tabular-nums ring-1 ring-gray-300 ring-inset focus:ring-2 focus:ring-emerald-700 focus:outline-none focus:ring-inset sm:text-sm",
                                            value: "{quantities.read()[i]}",
                                            oninput: move |e| {
                                                let q = e.value().trim().parse::<u32>().unwrap_or(0).min(999);
                                                quantities.write()[i] = q;
                                            },
                                        }
```

## Shared state, context and every-frame state

### Share one state object through context and start its loops once

**Also seen in.** `samples/WorkSite/frontend/src/live/timer.rs` (`use_context_provider` with a `TimerControl`)

**When you want this.** Several pages and the layout need the same long-lived
things (here the audio engine, the canvas clock, the music stream and some
signals), and two background tasks must run for as long as the application
does.

**The shape.** A `Clone` struct of cheap handles (signals, `Rc`s, handle types
that are themselves shared) is made once in `App` with `use_hook`, provided
with `use_context_provider`, and read anywhere with a one-line `use_site()`
helper. The frame loop and the loader are spawned once, inside another
`use_hook`, each taking its own clone.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
/// The page's shared state (a cheap handle: the signals and the engine are shared).
#[derive(Clone)]
pub struct Site {
    /// The one engine; None when the application started at the graphics-only page.
    pub engine: Option<AudioEngine>,
    /// The ONE canvas clock of every canvas of the application; with an engine it controls the shared timeline (its
    /// pause, resume, seek and speed are the transport of picture and sound together).
    pub clock: CanvasClock,
    /// Counts the frames: a component that reads it is drawn again every frame.
    pub frame: Signal<u64>,
    /// The short sounds.
    pub sounds: Signal<SoundsState>,
    /// The music stream while the music is on.
    pub music: Signal<Option<OggStream>>,
    /// The engine's events so far, newest last (a short history, as text).
    pub events: Signal<Vec<String>>,
    /// Every engine event with the timeline time it was seen at (the self-test reads it).
    pub log: Rc<RefCell<Vec<(f64, EngineEvent)>>>,
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
/// The page's shared state.
pub fn use_site() -> Site {
    use_context::<Site>()
}
```

In `App`:

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/main.rs
    let made = use_hook(|| Site::new(web::start_path().trim_end_matches('/') != GRAPHICS_ONLY_PATH));
    let (site, problem) = made.clone();
    use_context_provider(|| site.clone());
    use_hook(|| {
        spawn(site.clone().run_frames());
        spawn(site.clone().load());
    });
```

**Watch for.**
- `spawn` inside `use_hook` runs once for the component's life; spawning in
  the component body would start a new task on every render.

**See also.** "Redraw a component every frame from a frame-counter signal";
"Decide at start-up, from the address, whether the page gets an audio engine"
in BLUEPRINTS-AppStructureAndStartup.md (the same `App`, seen from the
decision it makes).

### Redraw a component every frame from a frame-counter signal

**When you want this.** Read-outs of a clock, an engine or a stream change
every frame but are not signals themselves, and the panels showing them must
stay current.

**The shape.** The frame loop increments one `Signal<u64>` per animation
frame. Any component that reads it subscribes to it, so it renders again every
frame and reads the live values directly (`clock.elapsed()`,
`engine.status()`). The read is a bare statement whose value is thrown away.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/site.rs
    /// Counts the frames: a component that reads it is drawn again every frame.
    pub frame: Signal<u64>,
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/timeline.rs
/// The read-out of the shared timeline at the clock's last frame, and of the engine.
#[component]
pub fn TimelineReadout() -> Element {
    let site = use_site();
    let _ = (site.frame)();
    let clock = site.clock.clone();
    let line = match clock.timeline() {
        Some(t) => format!("timeline {:.3} s, state {:?}, following {}, controlling {}", t.time, t.state, t.following, t.controlling),
        None => "no frame timeline (no clock provider registered)".to_string(),
    };
    let engine = site.engine.as_ref().map(|e| format!("engine now {} ({:.3} s), {:?}, rate {:.2}, seek count {}, output delay {:.1} ms", clock_text(e.now()), e.now(), e.status(), e.rate(), e.seek_count(), e.output_delay() * 1000.0));
    let music = site.music.read().as_ref().map(|m| format!("music: {:?}, track position {}", m.state(), m.position().map(clock_text).unwrap_or_else(|| "-".to_string())));
```

**Watch for.**
- Only components that read the counter render every frame; the canvases
  themselves are driven by the canvas host, not by Dioxus renders.
- Keep the work in such a component small: it runs at the display's frame
  rate.

**See also.** "Drive the audio engine from the application's own frame loop
and keep its events" in BLUEPRINTS-SoundAndPictureInStep.md; "Wait for the
next animation frame or a timer from Rust, with no JavaScript" in
BLUEPRINTS-BrowserInterop.md.

### Share mutable data between a layer and its page

**When you want this.** A layer writes something every frame (what it saw,
where things are) that the page shows or another component uses, and the
page must hand it to the canvas component as a prop.

**The shape.** `Rc<RefCell<T>>` made once with `use_hook`, cloned into the
layer and into the props. Dioxus props need `PartialEq`, so a wrapper type
compares by pointer (`Rc::ptr_eq`): the same shared cell is the same prop.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
/// What a canvas saw: the events whose point its frames crossed, with the frame number they were crossed in.
#[derive(Clone, Default)]
pub struct Crossings(pub Rc<RefCell<Vec<(String, u64)>>>);
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/hits.rs
impl PartialEq for Crossings {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/pages/positional.rs
/// How many frames the scene's listener and source were handed to the engine, and how many the engine refused.
pub type Handed = Rc<RefCell<(u64, u64)>>;
```

**Watch for.**
- The page reads the shared cell on its every-frame render (it reads the
  frame counter); the cell itself is not reactive.
- Keep a bound on lists a layer appends to every frame (the crossings list
  keeps the last 200).

### Let page elements ask for canvas effects through a page-wide registry

**When you want this.** Places deep inside page components (a heading, a figure, a
rule) should ask the layout's ornament layer for an effect. They are not below
the layout's layer in the component tree (the layer is a sibling of the pages),
so a context it provides does not reach them.

**The shape.** The layer puts its `Copy` handle into a `thread_local!` `Cell` when it
mounts and takes it out in `use_drop`. A `Spot` component wraps the place in a
`div` with a page-unique `id` (from a counter in another `thread_local!`), marks
it with `data-` attributes the GPU side reads, and cues the registry from a
sentinel's `onvisible` and from `onmouseenter`. A `Cue` says where (the spot's
element id, or none for a page-wide effect), which kind of effect, and when.
Without the layer it is a plain `div`.

**Code.**

```rust
// Pattern
use std::cell::Cell;

thread_local! {
    /// The page's ornaments, once the layout's layer is on screen.
    static PAGE: Cell<Option<Ornaments>> = const { Cell::new(None) };
    /// The next spot's number (ids stay unique across pages).
    static NEXT_SPOT: Cell<u64> = const { Cell::new(1) };
}

pub fn page_ornaments() -> Option<Ornaments> {
    PAGE.with(|p| p.get())
}

/// One request for an effect: where (a spot's element id; None for the whole page), what, and when.
#[derive(Clone, Debug, PartialEq)]
pub struct Cue {
    pub spot: Option<String>,
    pub kind: Kind,
    pub at: f64,
}

// In OrnamentLayer:
//     let ornaments = use_hook(|| { let o = Ornaments { .. }; PAGE.with(|p| p.set(Some(o))); o });
//     use_drop(|| PAGE.with(|p| p.set(None)));

#[component]
pub fn Spot(kind: Kind, #[props(into, default)] class: String, #[props(into)] sentinel_class: String, children: Element) -> Element {
    let id = use_hook(|| {
        let n = NEXT_SPOT.with(|c| {
            let n = c.get();
            c.set(n + 1);
            n
        });
        format!("ornament-spot-{n}")
    });
    let arrive = {
        let id = id.clone();
        move |event: VisibleEvent| {
            if let (Some(ornaments), Ok(true)) = (page_ornaments(), event.is_intersecting()) {
                ornaments.cue(Cue { spot: Some(id.clone()), kind, at: now_ms() });
            }
        }
    };
    let hover = {
        let id = id.clone();
        move |_| {
            if let Some(ornaments) = page_ornaments() {
                ornaments.cue(Cue { spot: Some(id.clone()), kind, at: now_ms() });
            }
        }
    };
    rsx! {
        div { id: "{id}", class: "{class}", "data-ornament": kind.name(), onmouseenter: hover,
            {children}
            span { class: "pointer-events-none absolute size-px {sentinel_class}", "aria-hidden": "true", onvisible: arrive }
        }
    }
}

/// The page's clock in milliseconds.
pub fn now_ms() -> f64 {
    web_sys::window().and_then(|w| w.performance()).map_or(0.0, |p| p.now())
}
```

**Watch for.** A `Copy` struct of `Signal`s can sit in a `Cell` because signals are
`Copy` handles; the signals belong to the layer's scope, so clear the registry
when it drops. The id is how the GPU side finds the element again each frame
(`document.getElementById`); the `Performance` web-sys feature gives `now()`.

**See also.** "Start work when an element comes well into view with onvisible
and a sentinel" and "Draw over page elements from a fixed full-window canvas by
reading where they are each frame" in BLUEPRINTS-BrowserInterop.md.

## State across lazily loaded pieces and render loops

### Report a lazily loaded player's real loading stages to the page through one signal

**When you want this.** Opening an item downloads the engine piece and the
item's piece, fetches fonts, builds the scene and draws the first frame. The
page wants to show which of those is happening (a line of text, a progress
hairline) and to know when the first frame is on screen so its loading
animation can fade out - without importing anything from the engine.

**The shape.** A small `Copy` enum in the loader module lists the REAL stages in
order, then the ways loading can end. The page owns a `Signal` of it and puts
it in the request; the signal starts at the first stage (the engine piece
downloading), and inside the piece the engine and the player's canvas layer
move it on with one `advance` function that never goes back and never leaves
an end state. The engine root maps the state of its three resources to a stage
in a `use_effect`; the canvas layer sets `Ready` on its first `render`. The
page's overlay shows a line for the current stage and fades out when `done()`.

**Code.**

```rust
// Pattern
/// How far an item's loading has come: the real stages in order, then how it
/// ended.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum LoadStage {
    /// The engine piece is downloading.
    #[default]
    Engine,
    /// The item's own piece is downloading.
    Item,
    /// The fonts are arriving.
    Fonts,
    /// The scene is being built and its first frame drawn.
    Building,
    /// The first frame is on screen.
    Ready,
    /// The browser gave no GPU after all: the page shows its alternative.
    NoGpu,
    /// The engine found a problem it checks itself (no piece for the item,
    /// the fonts did not arrive, the scene did not build): the message is on
    /// screen.
    Failed,
}

impl LoadStage {
    /// True once loading is over.
    pub fn done(self) -> bool {
        matches!(self, LoadStage::Ready | LoadStage::NoGpu | LoadStage::Failed)
    }

    /// The fraction of the stages done (0..1), for a progress hairline.
    pub fn fraction(self) -> f32 {
        match self {
            LoadStage::Engine => 0.0,
            LoadStage::Item => 0.25,
            LoadStage::Fonts => 0.5,
            LoadStage::Building => 0.75,
            _ => 1.0,
        }
    }

    /// Moves `load` on to `next`, never back (and never out of an end).
    pub fn advance(mut load: Signal<LoadStage>, next: LoadStage) {
        let now = *load.peek();
        if !now.done() && (next.done() || (next as u8) > (now as u8)) {
            load.set(next);
        }
    }
}
```

The engine root turns its three resources into a stage:

```rust
// Pattern
let load = request.load;
use_effect(move || {
    let stage = match (gpu.read().as_ref().map(|g| g.is_ok()), piece(), fonts.read().as_ref().map(|f| f.is_ok())) {
        (Some(false), _, _) => LoadStage::NoGpu,
        (_, Some(false), _) | (_, _, Some(false)) => LoadStage::Failed,
        (_, None, _) => LoadStage::Item,
        (_, Some(true), None) => LoadStage::Fonts,
        _ => LoadStage::Building,
    };
    LoadStage::advance(load, stage);
});
```

The player's canvas layer says when the first frame is drawn:

```rust
// Pattern
impl CanvasRenderer for PlayerLayer {
    fn render(&mut self, frame: &mut CanvasFrame<'_>) {
        self.inner.render(frame);
        if !self.drawn {
            self.drawn = true;
            LoadStage::advance(self.load, LoadStage::Ready);
        }
        // ... the read-outs for the page
    }
    // prepare, resize and input pass through to `inner`
}
```

The page's overlay follows the stage:

```rust
// Pattern
let stage = match load() {
    LoadStage::Engine => lines.engine.clone(),
    LoadStage::Item => lines.item.clone(),
    LoadStage::Fonts => lines.fonts.clone(),
    _ => lines.building.clone(),
};
rsx! {
    SceneLoading { stage, fraction: load().fraction(), done: load().done(), backdrop }
}
```

**Watch for.**
- Read the signal with `peek()` inside `advance`: it is called from effects and
  from the render loop, which must not subscribe to it.
- The page can expose the stage as an attribute (`"data-stage": "{load():?}"`)
  so a browser test waits for `Ready` instead of sleeping.
- Because the engine piece is still downloading during `Engine`, nothing inside
  the engine can report that stage; it is the default the page starts from.
- A piece that does not download never reaches this signal: no error reaches
  the application's code, the stage stays where it was (`Engine`, or `Item`
  when the item's piece is the one missing) and the overlay stays up. The
  browser's console shows "Failed to load wasm-split module", and only a reload
  of the page tries again. `Failed` is for what the engine checks itself.
- The overlay component lives OUTSIDE the engine piece (markup and CSS
  keyframes only), so it plays before any engine code has arrived.
- `advance` never moves back, so resources finishing out of order cannot make
  the line jump backwards.
- `NoGpu` is an end state the PAGE acts on (it swaps to its alternative); keep
  that decision in the page, not the engine.
- A still of the item, very faint behind the overlay, makes the wait feel like
  part of the item; the page already has the still's address.

**See also.** "Put the whole GPU player behind one lazy loader" in
BLUEPRINTS-CodeSplittingAndLazyLoading.md; "Show the loading overlay only after
a short delay, and in full only once per visit" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Show a loading overlay only when
loading is slow" in BLUEPRINTS-ComponentsAndForms.md; "Report real loading
stages to an overlay the page lays over the scene window" in
BLUEPRINTS-Building3DApplications.md (a 3D scene's stages as keys with counts);
"Share a page's state with its lazily loaded scene through a Copy struct of
signals".

### Share a page's state with its lazily loaded scene through a Copy struct of signals

**When you want this.** The page around a scene needs to know what the scene is doing - which
time of day it shows (to show the matching note), whether the camera rides (to fade a title off
the canvas), how far loading has got, whether the first frame is drawn - and the scene needs a
few things from the page (the wide view, the stills to show without WebGPU). The scene lives in
another WebAssembly piece, so plain data and signals are the only things that cross.

**The shape.** The page creates `PageLink`, a `Copy` struct of signals, and hands it to the
lazy scene component as a prop. Both sides read and write it. The scene writes only after
render (in `use_effect`), and checks with `peek` before writing so nothing loops.

**Code.**

```rust
// Pattern
#[derive(Clone, Copy, PartialEq)]
pub struct PageLink {
    /// The time of day shown ("" until the scene has said which it starts with).
    pub time_of_day: Signal<String>,
    /// True while the camera rides along (or glides into a ride).
    pub riding: Signal<bool>,
    /// True when the scene window fills the screen's height.
    pub wide: Signal<bool>,
    /// Where loading is (the page's loading overlay reads it).
    pub stage: Signal<LoadProgress>,
    /// True once the first frame is drawn, or once stills stand in its place.
    pub ready: Signal<bool>,
    /// The stills to show where the browser has no WebGPU.
    pub stills: Signal<Vec<Still>>,
}

// The page.
let link = PageLink {
    time_of_day: use_signal(String::new),
    riding: use_signal(|| false),
    wide: use_signal(|| false),
    stage: use_signal(|| LoadProgress::at("engine", 0, 0)),
    ready: use_signal(|| false),
    stills: use_signal(Vec::new),
};
// Hand a resource's result to the link reactively, without a write loop.
{
    let stills = stills.clone();
    let mut held = link.stills;
    use_effect(use_reactive!(|stills| {
        if *held.peek() != stills {
            held.set(stills);
        }
    }));
}
let riding = (link.riding)();
let title_class = if riding { "opacity-0" } else { "opacity-100" };
```

```rust
// Pattern - the scene side, after its first render.
{
    let start_time = start_time.clone();
    use_effect(move || {
        if let Some(mut link) = link {
            if *link.time_of_day.peek() != start_time {
                link.time_of_day.set(start_time.clone());
            }
            if *link.riding.peek() != starts_riding {
                link.riding.set(starts_riding);
            }
        }
    });
}
let ready = controls.ready;
use_effect(move || {
    if ready() {
        if let Some(mut link) = link {
            link.ready.set(true);
            link.stage.set(LoadProgress::at("ready", 1, 1));
        }
    }
});
```

**Watch for.**
- Make the link an `Option` on the scene side when the same scene component is also used on
  pages without the page furniture (test pages).
- The scene's own control signals (read by the layer every frame) are separate from the link;
  the bar's handlers write both when the page must know (`set_time` sets the control and
  `link.time_of_day`).

**See also.** "Report real loading stages to an overlay the page lays over the scene window"
in BLUEPRINTS-Building3DApplications.md; "Report a lazily loaded player's real loading stages
to the page through one signal"; "Read the page's controls into a plain frame state, and send
one-shot commands as counters" (the scene's own control signals).

### Read the page's controls into a plain frame state, and send one-shot commands as counters

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/graphics/src/lit_scene.rs` and `lit_shapes.rs` (a `resume_requests` counter and the `resumes_seen` value the renderer keeps)

**When you want this.** A control bar changes things the render loop must see: the time of day,
whether the camera rides, the speed, and one-off actions such as "start orbiting again" or "turn
the orbit a step left". Reading signals inside the frame with `peek` costs nothing and
re-renders nothing; but a one-off action cannot be a bool the layer resets (the layer must not
write the page's signals every frame). Send actions as counters and running totals instead.

**The shape.** `ControlSignals` is a `Copy` struct of `Signal`s, made by the scene component and
moved into the layer. Each frame the layer copies them with `peek()` into `FrameControls`. A
counter (`resume_orbit: u64`) is bumped by the page; the core remembers the last value it acted
on. A running total (`orbit_nudge: (f32, f32)`, degrees) grows with each key press; the core
applies the difference from what it has applied so far, eased.

**Code.**

```rust
// Pattern
use dioxus::prelude::*;

#[derive(Clone, Copy, PartialEq)]
pub struct ControlSignals {
    pub time_of_day: Signal<String>,
    pub ride_along: Signal<Option<usize>>,
    /// Each increase starts the auto-orbit again.
    pub resume_orbit: Signal<u64>,
    /// The orbit turns asked for so far, in all (yaw, pitch, degrees).
    pub orbit_nudge: Signal<(f32, f32)>,
    /// Set by the layer once its first frame is drawn.
    pub ready: Signal<bool>,
}

fn frame_controls(c: &ControlSignals) -> FrameControls {
    FrameControls {
        time_of_day: c.time_of_day.peek().clone(),
        ride_along: *c.ride_along.peek(),
        resume_orbit: *c.resume_orbit.peek(),
        orbit_nudge: *c.orbit_nudge.peek(),
        ..FrameControls::default()
    }
}
```

The page side: a button bumps the counter, a key adds to the total.

```rust
// Pattern
let mut resume_orbit = controls.resume_orbit;
let mut orbit_nudge = controls.orbit_nudge;
let on_orbit = move |_| resume_orbit.set(resume_orbit() + 1);
let on_left_key = move || {
    let (yaw, pitch) = orbit_nudge();
    orbit_nudge.set((yaw + 8.0, pitch));
};
```

The core side: act once per new counter value; ease through the remaining difference of the
total, holding the pitch inside the controller's limits.

```rust
// Pattern
if controls.resume_orbit != self.resumes_seen {
    self.resumes_seen = controls.resume_orbit;
    self.controller.set_auto_orbit(true);
}
let nudge = controls.orbit_nudge;
if nudge != self.nudged {
    self.controller.set_auto_orbit(false);
    let remaining = (nudge.0 - self.nudged.0, nudge.1 - self.nudged.1);
    let k = if remaining.0.abs() < 0.02 && remaining.1.abs() < 0.02 { 1.0 } else { 1.0 - (-real_dt / 0.18).exp() };
    let (dy, dp) = (remaining.0 * k, remaining.1 * k);
    self.nudged = if k >= 1.0 { nudge } else { (self.nudged.0 + dy, self.nudged.1 + dp) };
    self.controller.orbit.yaw += dy.to_radians();
    let pitch = (self.controller.orbit.pitch() + dp.to_radians()).clamp(self.controller.limits.min_pitch, self.controller.limits.max_pitch);
    self.controller.orbit.set_pitch(pitch);
}
```

**Watch for.**
- Start the core's "seen" values from the controls as the page starts (a page opened with a
  nudge already in the total must not replay it).
- `real_dt` is real time between frames (clamped, for example to 0.25 s), not the clock's delta:
  a paused clock still answers the keys.
- The layer writes exactly one signal from the frame (`ready`), once, after checking it with
  `peek`.

**See also.** "Keep the frame's drawing free of browser code and wrap it in a thin canvas layer"
in BLUEPRINTS-Building3DApplications.md; "Drive a camera with the OrbitController: orbit, pan,
zoom, touch and auto-orbit" in CodeBrix.WebPlatform.WebGpu's BLUEPRINTS-ScenesAndModels.md;
"Share a page's state with its lazily loaded scene through a Copy struct of signals".
