# CodeBrix.WebPlatform Blueprints: Lists, filters and dashboards

These recipes cover the pages that show many items of one kind: a shared
date-range filter with presets and a custom range, a filter whose choices
narrow with another, a pager over a list the backend returns a page at a time,
a list that is stacked cards on a phone and a table on a wider screen with
one row-actions component for both, an action on one row with a busy marker
on that row only, and an empty list that points at the thing it is missing.
Two recipes drive the add, edit and delete dialogs of a list from one enum
signal and offer a softer action when the server refuses a delete. The last
two build a dashboard from one summary request with a quick-add form, and show
a figure against the previous period without dividing by zero.

Reach for this file when a page lists, filters and edits records from the
backend. The components these pages are made of - fields, cards, badges,
modals, loading and error states, and the charts - are in the components and
forms file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Share a date-range filter with presets and a custom range](#share-a-date-range-filter-with-presets-and-a-custom-range)
- [Narrow one filter's choices by another and clear it when the other changes](#narrow-one-filters-choices-by-another-and-clear-it-when-the-other-changes)
- [Page through a long list with a shared pager](#page-through-a-long-list-with-a-shared-pager)
- [Show stacked cards on phones and a table on wider screens](#show-stacked-cards-on-phones-and-a-table-on-wider-screens)
- [Share one row-actions component between the card and table layouts](#share-one-row-actions-component-between-the-card-and-table-layouts)
- [Act on one row of a list with a per-row busy marker](#act-on-one-row-of-a-list-with-a-per-row-busy-marker)
- [Point an empty list at the missing prerequisite](#point-an-empty-list-at-the-missing-prerequisite)
- [Drive add, edit and delete dialogs from one enum signal](#drive-add-edit-and-delete-dialogs-from-one-enum-signal)
- [Offer "Archive instead" when the server refuses a delete](#offer-archive-instead-when-the-server-refuses-a-delete)
- [Build a dashboard from one summary request and a quick-add form](#build-a-dashboard-from-one-summary-request-and-a-quick-add-form)
- [Show a trend against the previous period without dividing by zero](#show-a-trend-against-the-previous-period-without-dividing-by-zero)

## Related blueprints

- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the fields, dialogs, loading states and charts these pages are built from
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the resources and change stamps that load and reload the lists
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the generated client the lists call, paging helpers, and the error body behind a refused delete
- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - following the items on screen as other people change them
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - keeping a wide table inside its card on a narrow screen
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - list topics no sample shows yet, such as optimistic updates and filter choices remembered between visits

---

## Filters and paging

### Share a date-range filter with presets and a custom range

**Also seen in.** the time log and the reports page

**When you want this.** Several pages filter by dates: "This week", "Last
month" and so on, plus a custom range with two date inputs.

**The shape.** `DateRangeFilter` takes the page's `preset`, `from` and `to`
signals, today's date and whether "All time" is offered. A select of presets
writes the chosen preset's dates into `from` and `to`, so switching to custom
starts from them. The two `type="date"` inputs appear only for the custom
preset, limit each other with `min`/`max`, and share one error. An effect keeps
the select in step when the preset changes from outside. It renders as
`class: "contents"` so its parts become cells of the page's own filter grid.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/filters.rs
//! Filter controls shared by the time list and the reports page.

use codebrix_webplatform::dates::Date;
use dioxus::prelude::*;

use crate::components::form::{SelectField, SelectOption};
use crate::components::icons::{Icon, IconName};
use crate::components::ui::{BTN_SECONDARY, INPUT, INPUT_INVALID, LABEL};
use crate::util::dates::RangePreset;

/// A date-range choice: a preset menu, plus two date inputs when "Custom range" is chosen.
/// Choosing a preset fills `from` / `to` with its dates so switching to custom starts from them.
#[component]
pub fn DateRangeFilter(
    id: String,
    preset: Signal<RangePreset>,
    from: Signal<String>,
    to: Signal<String>,
    today: Date,
    /// Whether "All time" is offered (the time list has it, reports need a range).
    #[props(default)]
    allow_all_time: bool,
    error: Option<String>,
) -> Element {
    let mut preset = preset;
    let mut from = from;
    let mut to = to;
    let mut preset_key = use_signal(|| preset.peek().key().to_string());
    // Keep the menu in step if the preset is changed from outside.
    use_effect(move || {
        let key = preset().key().to_string();
        if *preset_key.peek() != key {
            preset_key.set(key);
        }
    });
    let options: Vec<SelectOption> = RangePreset::ALL
        .iter()
        .filter(|p| allow_all_time || **p != RangePreset::AllTime)
        .map(|p| SelectOption::new(p.key(), p.label()))
        .collect();
    let custom = preset() == RangePreset::Custom;
    let invalid = error.is_some();
    rsx! {
        div { class: "contents",
            SelectField {
                id: "{id}-preset",
                label: "Dates",
                value: preset_key,
                options,
                on_change: move |key: String| {
                    if let Some(next) = RangePreset::from_key(&key) {
                        if let Some((start, end)) = next.range(today) {
                            from.set(start.to_iso());
                            to.set(end.to_iso());
                        }
                        preset.set(next);
                    }
                },
            }
            if custom {
                div {
                    label { r#for: "{id}-from", class: LABEL, "From" }
                    input {
                        id: "{id}-from",
                        r#type: "date",
                        class: if invalid { INPUT_INVALID } else { INPUT },
                        value: "{from}",
                        max: "{to}",
                        "aria-invalid": if invalid { "true" } else { "false" },
                        "aria-describedby": if invalid { Some(format!("{id}-range-error")) } else { None },
                        oninput: move |e: FormEvent| from.set(e.value()),
                    }
                }
                div {
                    label { r#for: "{id}-to", class: LABEL, "To" }
                    input {
                        id: "{id}-to",
                        r#type: "date",
                        class: if invalid { INPUT_INVALID } else { INPUT },
                        value: "{to}",
                        min: "{from}",
                        "aria-invalid": if invalid { "true" } else { "false" },
                        "aria-describedby": if invalid { Some(format!("{id}-range-error")) } else { None },
                        oninput: move |e: FormEvent| to.set(e.value()),
                    }
                }
                if let Some(error) = error {
                    p { id: "{id}-range-error", class: "col-span-full -mt-2 text-sm text-red-600", role: "alert", "{error}" }
                }
            }
        }
    }
}
```

**Watch for.** `preset.peek()` in the initializer reads without subscribing;
the effect then follows `preset()`.

**See also.** "Describe date-range presets as an enum with keys, labels and
ranges" in BLUEPRINTS-StateAndDataFlow.md (`util/dates.rs`).

### Narrow one filter's choices by another and clear it when the other changes

**Also seen in.** the reports page

**When you want this.** A project filter should list only the chosen client's
projects, and choosing another client should not leave an impossible project
selected.

**The shape.** The project options are built in render from the client
signal; the client select's `on_change` clears the project signal. Archived
items stay in the filter lists with "(archived)" so old entries remain
findable.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
    let mut client_options = vec![SelectOption::new("", "All clients")];
    client_options.extend(client_list.iter().map(|c| {
        SelectOption::new(c.id.clone(), if c.is_archived { format!("{} (archived)", c.name) } else { c.name.clone() })
    }));
    let selected_client = client_id();
    let mut project_options = vec![SelectOption::new("", "All projects")];
    project_options.extend(
        project_list
            .iter()
            .filter(|p| selected_client.is_empty() || p.client_id == selected_client)
            .map(|p| {
                let name = if selected_client.is_empty() { format!("{} \u{2014} {}", p.client_name, p.name) } else { p.name.clone() };
                SelectOption::new(p.id.clone(), if p.is_archived { format!("{name} (archived)") } else { name })
            }),
    );
    let billable_options = vec![
        SelectOption::new("", "Billable and non-billable"),
        SelectOption::new("true", "Billable only"),
        SelectOption::new("false", "Non-billable only"),
    ];
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
            // Filters.
            section { class: "{CARD} p-4 sm:p-5", "aria-label": "Filters",
                div { class: "grid gap-4 sm:grid-cols-2 lg:grid-cols-4",
                    DateRangeFilter {
                        id: "time-range",
                        preset,
                        from,
                        to,
                        today,
                        allow_all_time: true,
                        error: range_error.clone(),
                    }
                    SelectField {
                        id: "time-client",
                        label: "Client",
                        value: client_id,
                        options: client_options,
                        on_change: move |_| project_id.set(String::new()),
                    }
                    SelectField { id: "time-project", label: "Project", value: project_id, options: project_options }
                    SelectField { id: "time-billable", label: "Billable", value: billable, options: billable_options }
                }
            }
```

### Page through a long list with a shared pager

**Also seen in.** the time log

**When you want this.** A list the backend returns a page at a time.

**The shape.** `Pager` takes the page, the page count, the total and the page
size, works out "Showing 26-50 of 120", and calls `onpage` with the new page
number. The buttons are disabled at either end and keep their accessible names
when the words are hidden on phones.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/components/filters.rs
/// Previous / next page buttons with "Showing 26-50 of 120".
#[component]
pub fn Pager(page: i64, page_count: i64, total: i64, page_size: i64, onpage: EventHandler<i64>) -> Element {
    let first = if total == 0 { 0 } else { (page - 1) * page_size + 1 };
    let last = (page * page_size).min(total);
    rsx! {
        nav { class: "flex items-center justify-between gap-3 border-t border-slate-200 px-4 py-3 sm:px-6", "aria-label": "Pages",
            p { class: "text-sm text-slate-600",
                "Showing "
                span { class: "font-medium text-slate-900", "{first}\u{2013}{last}" }
                " of "
                span { class: "font-medium text-slate-900", "{total}" }
            }
            div { class: "flex gap-2",
                button {
                    r#type: "button",
                    class: "{BTN_SECONDARY} px-3",
                    disabled: page <= 1,
                    "aria-label": "Previous page",
                    onclick: move |_| onpage.call(page - 1),
                    Icon { name: IconName::ChevronLeft, class: "size-4" }
                    span { class: "hidden sm:inline", "Previous" }
                }
                button {
                    r#type: "button",
                    class: "{BTN_SECONDARY} px-3",
                    disabled: page >= page_count,
                    "aria-label": "Next page",
                    onclick: move |_| onpage.call(page + 1),
                    span { class: "hidden sm:inline", "Next" }
                    Icon { name: IconName::ChevronRight, class: "size-4" }
                }
            }
        }
    }
}
```

**See also.** "Add the application's own helpers to generated contract types
with traits" in BLUEPRINTS-BackendContractAndClient.md (`PageCount`, `Paged`).

## Lists and tables

### Show stacked cards on phones and a table on wider screens

**When you want this.** A list with several columns reads well as a table on a
desktop and as cards on a phone.

**The shape.** The component renders both: a `ul` with `md:hidden` and a
table inside `hidden md:block`. The table has `scope="col"` headers and
visually hidden header text for the columns that hold only a pill or buttons.
Per-row handlers clone the entry into a block so each closure owns its copy.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
#[component]
fn EntryTable(
    entries: Vec<TimeEntry>,
    clients: Vec<Client>,
    today: Date,
    onedit: EventHandler<TimeEntry>,
    ondelete: EventHandler<TimeEntry>,
) -> Element {
    rsx! {
        // Phones: stacked cards.
        ul { class: "divide-y divide-slate-100 md:hidden",
            for entry in entries.iter() {
                li { key: "{entry.id}", class: "px-4 py-4",
                    div { class: "flex items-start justify-between gap-3",
                        div { class: "min-w-0",
                            p { class: "text-xs font-medium text-slate-500",
                                "{entry.work_date.format_with_weekday(today.year)}"
                            }
                            p { class: "mt-0.5 truncate text-sm font-semibold text-slate-900", "{entry.project_name}" }
                            div { class: "mt-1",
                                ClientBadge { name: entry.client_name.clone(), color: client_color(&clients, &entry.client_id) }
                            }
                        }
                        p { class: "shrink-0 text-base font-bold text-slate-900 tabular-nums", "{format::hours_label(entry.hours)}" }
                    }
                    if !entry.description.is_empty() {
                        p { class: "mt-2 text-sm break-words text-slate-600", "{entry.description}" }
                    }
                    div { class: "mt-2 flex items-center justify-between gap-2",
                        BillablePill { billable: entry.is_billable }
                        div { class: "flex",
                            {
                                let edit = entry.clone();
                                let remove = entry.clone();
                                rsx! {
                                    button { r#type: "button", class: BTN_GHOST, onclick: move |_| onedit.call(edit.clone()),
                                        Icon { name: IconName::Pencil, class: "size-4" }
                                        "Edit"
                                    }
                                    button { r#type: "button", class: BTN_ICON_DANGER, "aria-label": "Delete entry", onclick: move |_| ondelete.call(remove.clone()),
                                        Icon { name: IconName::Trash, class: "size-5" }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        // Wider screens: a table.
        div { class: "hidden overflow-x-auto md:block",
            table { class: "min-w-full text-left text-sm",
                thead { class: "bg-slate-50 text-xs font-semibold tracking-wide text-slate-500 uppercase",
                    tr {
                        th { scope: "col", class: "py-3 pr-3 pl-6 font-semibold", "Date" }
                        th { scope: "col", class: "px-3 py-3 font-semibold", "Project" }
                        th { scope: "col", class: "px-3 py-3 font-semibold", "Description" }
                        th { scope: "col", class: "px-3 py-3 text-right font-semibold", "Hours" }
                        th { scope: "col", class: "px-3 py-3 font-semibold", span { class: "sr-only", "Billable" } }
                        th { scope: "col", class: "py-3 pr-6 pl-3 text-right", span { class: "sr-only", "Actions" } }
                    }
                }
                tbody { class: "divide-y divide-slate-100",
```

### Share one row-actions component between the card and table layouts

**Also seen in.** `src/pages/app/time.rs` (inline blocks instead)

**When you want this.** Edit, archive and delete buttons appear in both the
phone cards and the desktop table, and should behave identically.

**The shape.** A `RowActions` component takes the item, its busy flag and the
three `EventHandler`s, which are `Copy` and pass straight through from the list
component. Each button names the item in its `aria-label`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/projects.rs
#[component]
fn RowActions(
    project: Project,
    busy: bool,
    onedit: EventHandler<Project>,
    onarchive: EventHandler<(Project, bool)>,
    ondelete: EventHandler<Project>,
) -> Element {
    let edit = project.clone();
    let archive = project.clone();
    let remove = project.clone();
    rsx! {
        div { class: "inline-flex",
            button { r#type: "button", class: BTN_ICON, "aria-label": "Edit {project.name}", title: "Edit", onclick: move |_| onedit.call(edit.clone()),
                Icon { name: IconName::Pencil, class: "size-5" }
            }
            button {
                r#type: "button",
                class: BTN_ICON,
                disabled: busy,
                "aria-label": if project.is_archived { format!("Unarchive {}", project.name) } else { format!("Archive {}", project.name) },
                title: if project.is_archived { "Unarchive" } else { "Archive" },
                onclick: move |_| onarchive.call((archive.clone(), !archive.is_archived)),
                if busy {
                    Spinner { class: "size-5" }
                } else if project.is_archived {
                    Icon { name: IconName::Unarchive, class: "size-5" }
                } else {
                    Icon { name: IconName::Archive, class: "size-5" }
                }
            }
            button { r#type: "button", class: BTN_ICON_DANGER, "aria-label": "Delete {project.name}", title: "Delete", onclick: move |_| ondelete.call(remove.clone()),
                Icon { name: IconName::Trash, class: "size-5" }
            }
        }
    }
}
```

### Act on one row of a list with a per-row busy marker

**Also seen in.** the projects page

**When you want this.** A quick action on one card (archive, unarchive) should
show a spinner on that card only and block a second click while it runs.

**The shape.** A `busy_id: Signal<Option<String>>` holds the id being worked
on. The handler returns if anything is busy, sets the id, `spawn`s the update
(the request body built with the `ArchiveToggle` helper), clears the id, then
shows a toast and restarts the list, or shows the error as a toast. Each card
gets `busy: busy_id() == Some(client.id.clone())` and swaps its icon for a
spinner.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
    let mut set_archived = move |client: Client, archived: bool| {
        if busy_id().is_some() {
            return;
        }
        busy_id.set(Some(client.id.clone()));
        spawn(async move {
            let result = api::clients::update(&client.id, &ClientRequest::archive_toggle(&client, archived)).await;
            busy_id.set(None);
            match result {
                Ok(updated) => {
                    toast::success(if archived {
                        format!("{} archived.", updated.name)
                    } else {
                        format!("{} is active again.", updated.name)
                    });
                    clients.restart();
                }
                Err(err) => toast::error(err.message()),
            }
        });
    };
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
                    button {
                        r#type: "button",
                        class: BTN_ICON,
                        disabled: busy,
                        "aria-label": if client.is_archived { format!("Unarchive {}", client.name) } else { format!("Archive {}", client.name) },
                        title: if client.is_archived { "Unarchive" } else { "Archive" },
                        onclick: move |_| onarchive.call((archive.clone(), !archive.is_archived)),
                        if busy {
                            Spinner { class: "size-5" }
                        } else if client.is_archived {
                            Icon { name: IconName::Unarchive, class: "size-5" }
                        } else {
                            Icon { name: IconName::Archive, class: "size-5" }
                        }
                    }
```

**Watch for.** Every icon button carries an `aria-label` that names the item
("Archive Acme"), so a list of identical icons is still navigable.

### Point an empty list at the missing prerequisite

**Also seen in.** the time entry form ("Add a client and a project first"), the
timer panel

**When you want this.** A list is empty because something it depends on does
not exist yet (no projects because there is no client), and the call to action
should lead there rather than to a button that cannot work.

**The shape.** The empty arm checks the prerequisite (clients loaded, no
active client) and shows an `EmptyState` with a `Link` to the page that fixes
it; otherwise the usual "New" button. The page header's "New" button is
disabled while the prerequisite is missing.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/projects.rs
            div { class: CARD,
                match &*projects.read() {
                    None => rsx! { SkeletonRows { rows: 5 } },
                    Some(Err(err)) => rsx! { ErrorState { message: err.message(), onretry: move |_| projects.restart() } },
                    Some(Ok(list)) if list.is_empty() => rsx! {
                        if clients_loaded && !has_active_clients {
                            EmptyState {
                                icon: IconName::Building,
                                title: "Add a client first",
                                message: "Every project belongs to a client. Create a client, then come back to add its projects.",
                                Link { to: Route::Clients {}, class: BTN_PRIMARY, "Go to clients" }
                            }
                        } else {
                            EmptyState {
                                icon: IconName::Folder,
                                title: "No projects here",
                                message: "Create a project to start recording time against it.",
                                button { r#type: "button", class: BTN_PRIMARY, disabled: !has_active_clients, onclick: move |_| dialog.set(Dialog::Add),
                                    Icon { name: IconName::Plus, class: "size-4" }
                                    "New project"
                                }
                            }
                        }
                    },
                    Some(Ok(list)) => rsx! {
                        ProjectList {
                            projects: list.clone(),
                            clients: client_list.clone(),
                            busy_id: busy_id(),
                            onedit: move |p| dialog.set(Dialog::Edit(p)),
                            onarchive: move |(p, archived)| set_archived(p, archived),
                            ondelete: move |p| {
                                delete_error.set(None);
                                dialog.set(Dialog::Delete(p));
                            },
                        }
                    },
                }
            }
            ProjectActivityFeed { project_ids: shown_ids }
        }
```

**See also.** "Join and leave server groups as the list on screen changes" in
BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md - the `ProjectActivityFeed` at the end follows the
ids of the projects listed.

## Dialogs over a list

### Drive add, edit and delete dialogs from one enum signal

**Also seen in.** the projects and time pages

**When you want this.** A list page opens one of several dialogs, each for a
particular item, and only one may be open at a time.

**The shape.** A private `Dialog` enum (`None`, `Add`, `Edit(item)`,
`Delete(item)`) in one signal. Buttons set it; the end of the page's markup
matches on it and renders the `Modal` or `ConfirmDialog` for that case. The
edit form is keyed by the item's id, so its signals start again for another
item.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
#[derive(Clone, Debug, PartialEq)]
enum Dialog {
    None,
    Add,
    Edit(Client),
    Delete(Client),
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
        match dialog() {
            Dialog::None => rsx! {},
            Dialog::Add => rsx! {
                Modal { title: "New client", onclose: move |_| dialog.set(Dialog::None),
                    ClientForm {
                        client: None,
                        onsaved: move |_| {
                            dialog.set(Dialog::None);
                            clients.restart();
                        },
                        oncancel: move |_| dialog.set(Dialog::None),
                    }
                }
            },
            Dialog::Edit(client) => rsx! {
                Modal { title: "Edit client", onclose: move |_| dialog.set(Dialog::None),
                    ClientForm {
                        key: "{client.id}",
                        client: client.clone(),
                        onsaved: move |_| {
                            dialog.set(Dialog::None);
                            clients.restart();
                        },
                        oncancel: move |_| dialog.set(Dialog::None),
                    }
                }
            },
```

**Watch for.** Without `key: "{client.id}"`, Dioxus could reuse the form
component for a different item and keep the first item's field values (a
`use_signal` initializer runs once).

### Offer "Archive instead" when the server refuses a delete

**Also seen in.** the projects page

**When you want this.** The server refuses to delete something that others
depend on (409, "Archive it instead."), and the user should be able to take the
suggested action from the same dialog.

**The shape.** The delete handler keeps the server's message in
`delete_error`. The `ConfirmDialog` shows it and, once there is an error and
the item is not archived yet, an "Archive instead" button that closes the
dialog and archives. The message explains up front when a delete cannot work.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
    let mut confirm_delete = move |client: Client| {
        deleting.set(true);
        delete_error.set(None);
        spawn(async move {
            let result = api::clients::delete(&client.id).await;
            deleting.set(false);
            match result {
                Ok(()) => {
                    toast::success(format!("{} deleted.", client.name));
                    dialog.set(Dialog::None);
                    clients.restart();
                }
                Err(err) => delete_error.set(Some(err.message())),
            }
        });
    };
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
            Dialog::Delete(client) => {
                let target = client.clone();
                let archive_target = client.clone();
                let can_archive = delete_error().is_some() && !client.is_archived;
                rsx! {
                    ConfirmDialog {
                        title: "Delete {client.name}?",
                        message: if client.project_count > 0 {
                            format!("{} has {}. A client with projects cannot be deleted; archive it instead to hide it from lists.", client.name, format::count(i64::from(client.project_count), "project", "projects"))
                        } else {
                            format!("{} will be removed for good. This cannot be undone.", client.name)
                        },
                        confirm_label: "Delete client",
                        busy: deleting(),
                        error: delete_error(),
                        onconfirm: move |_| confirm_delete(target.clone()),
                        oncancel: move |_| dialog.set(Dialog::None),
                        alternative_label: if can_archive { Some("Archive instead".to_string()) } else { None },
                        onalternative: move |_| {
                            dialog.set(Dialog::None);
                            set_archived(archive_target.clone(), true);
                        },
                    }
                }
            }
```

## Dashboards

### Build a dashboard from one summary request and a quick-add form

**When you want this.** The landing page of the signed-in application: a
greeting, headline figures, a chart, top items, recent entries, the timer, and
a way to add time without leaving.

**The shape.** One `use_resource` for the backend's dashboard summary (passing
the browser's `today`, so "today" is the user's day) and one for the projects
the forms offer, each tied to its change stamp. The greeting uses the session's
first name and the shared crate's `browser::local_hour()`. The compact
`TimeEntryForm` restarts the summary when it saves.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/dashboard.rs
#[component]
pub fn Dashboard() -> Element {
    let today = use_hook(browser::today);
    // Each list loads again when data it is built from changes elsewhere.
    let summaries = use_change_stamp(SUMMARIES);
    let project_choices = use_change_stamp(PROJECT_CHOICES);
    let mut data = use_resource(move || {
        let _ = summaries();
        async move { api::dashboard::get(Some(today)).await }
    });
    let mut projects = use_resource(move || {
        let _ = project_choices();
        async { api::projects::list(None, Some(false)).await }
    });
    let timer_projects: Vec<_> = match &*projects.read() {
        Some(Ok(list)) => list.clone(),
        _ => Vec::new(),
    };
    let first_name = current_user().map(|u| u.first_name).unwrap_or_default();
    let greeting = format::greeting(browser::local_hour());

    rsx! {
        PageTitle { title: "Dashboard" }
        div { class: "space-y-6 lg:space-y-8",
            div { class: "flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between",
                div {
                    p { class: "text-sm font-medium text-slate-500", "{today.format_with_weekday(today.year)}" }
                    h1 { class: "mt-1 text-2xl font-bold tracking-tight text-slate-900 sm:text-3xl",
                        if first_name.is_empty() { "{greeting}" } else { "{greeting}, {first_name}" }
                    }
                }
                div { class: "flex gap-2",
                    Link { to: Route::TimeLog {}, class: BTN_SECONDARY,
                        Icon { name: IconName::Clock, class: "size-4" }
                        "Time log"
                    }
                    Link { to: Route::Reports {}, class: BTN_SECONDARY,
                        Icon { name: IconName::Chart, class: "size-4" }
                        "Reports"
                    }
                }
            }

            TimerPanel { projects: timer_projects }

            match &*data.read() {
                None => rsx! {
                    div { class: CARD, LoadingState { label: "Loading your dashboard\u{2026}" } }
                },
                Some(Err(err)) => rsx! {
                    div { class: CARD, ErrorState { message: err.message(), onretry: move |_| data.restart() } }
                },
                Some(Ok(dashboard)) => rsx! {
                    StatCards { data: dashboard.clone() }
                    div { class: "grid gap-6 lg:grid-cols-3 lg:gap-8",
                        div { class: "min-w-0 lg:col-span-2",
                            DailyChart { data: dashboard.clone(), today }
                        }
                        TopProjects { data: dashboard.clone() }
                    }
                    div { class: "grid gap-6 lg:grid-cols-5 lg:gap-8",
                        section { class: "min-w-0 lg:col-span-3", "aria-labelledby": "recent-heading",
                            RecentEntries { entries: dashboard.recent_entries.clone(), today }
                        }
                        section { class: "min-w-0 lg:col-span-2", "aria-labelledby": "quick-add-heading",
                            div { class: "{CARD} p-5 sm:p-6",
                                h2 { id: "quick-add-heading", class: "text-base font-semibold text-slate-900", "Add time" }
                                p { class: "mt-1 mb-5 text-sm text-slate-500", "Record an entry without leaving the dashboard." }
                                match &*projects.read() {
                                    None => rsx! { LoadingState { label: "Loading projects\u{2026}" } },
                                    Some(Err(err)) => rsx! {
                                        ErrorState { message: err.message(), onretry: move |_| projects.restart() }
                                    },
                                    Some(Ok(list)) => rsx! {
                                        TimeEntryForm {
                                            projects: list.clone(),
                                            today,
                                            compact: true,
                                            id_prefix: "quick",
                                            onsaved: move |_| data.restart(),
                                        }
                                    },
                                }
                            }
                        }
                    }
                },
            }
        }
    }
}
```

**Watch for.** `current_user()` reads the global session signal, so the
greeting changes if the profile's first name is edited on the account page.

### Show a trend against the previous period without dividing by zero

**Also seen in.** `src/util/format.rs` (`percent_change`, `percent_of`)

**When you want this.** A headline figure compared with last week: up, down,
the same, or nothing to compare with.

**The shape.** `format::percent_change` returns `None` when the previous value
is zero; the stat card matches on the result with guards for up and down, and
each arm renders its own icon, colour and sentence.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/dashboard.rs
#[component]
fn StatCards(data: DashboardData) -> Element {
    let change = format::percent_change(data.hours_this_week, data.hours_last_week);
    let billable_share = format::percent_of(data.billable_hours_this_month, data.hours_this_month);
    rsx! {
        div { class: "grid gap-4 sm:grid-cols-2 xl:grid-cols-4",
            StatCard { label: "Today", value: format::hours(data.hours_today), unit: "hours", icon: IconName::Clock,
                if data.hours_today > 0.0 { "Keep going." } else { "Nothing recorded yet today." }
            }
            StatCard { label: "This week", value: format::hours(data.hours_this_week), unit: "hours", icon: IconName::Calendar,
                match change {
                    Some(pct) if pct > 0 => rsx! {
                        span { class: "inline-flex items-center gap-1 font-medium text-emerald-700",
                            Icon { name: IconName::TrendUp, class: "size-4" }
                            "{pct}%"
                        }
                        " up on last week "
                        span { class: "whitespace-nowrap", "({format::hours_compact(data.hours_last_week)} h)" }
                    },
                    Some(pct) if pct < 0 => rsx! {
                        span { class: "inline-flex items-center gap-1 font-medium text-amber-700",
                            Icon { name: IconName::TrendDown, class: "size-4" }
                            "{-pct}%"
                        }
                        " down on last week "
                        span { class: "whitespace-nowrap", "({format::hours_compact(data.hours_last_week)} h)" }
                    },
                    Some(_) => rsx! {
                        "The same as last week "
                        span { class: "whitespace-nowrap", "({format::hours_compact(data.hours_last_week)} h)" }
                    },
                    None => rsx! { "No hours last week to compare with" },
                }
            }
            StatCard { label: "This month", value: format::hours(data.hours_this_month), unit: "hours", icon: IconName::Chart,
                "{format::hours_compact(data.billable_hours_this_month)} h billable ({billable_share}%)"
            }
            StatCard { label: "Billable this month", value: format::money(data.amount_this_month), unit: "", icon: IconName::Dollar,
                "{format::count(i64::from(data.active_project_count), \"active project\", \"active projects\")} for {format::count(i64::from(data.active_client_count), \"client\", \"clients\")}"
            }
        }
    }
}
```
