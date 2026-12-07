# CodeBrix.WebPlatform Blueprints: Kinds of endpoint - requests and answers

These recipes are a catalogue of the kinds of REST action a CodeBrix.WebPlatform
backend can declare and what the generated Rust client makes of each, shown
end to end: the controller action, the function BackendMapper writes for it,
and where it helps, the page that calls it. They cover the ways a success
answer is declared (`ActionResult<T>`, a plain or asynchronous `T`, or
`[ProducesResponseType]`), anonymous reads, query values - optional ones, a
whole filter class, a required text that may be empty, an enum read as words,
the browser's own date, a defaulted date range, and the option that decides
when they are gathered into a query struct - route values and route
templates, the create, replace, patch and delete set with their 201, 200 and
204 answers, and the file answers: a whole file, a file read in parts, and
the functions the generator writes for both.

Each recipe is about one kind, so a developer adding an action can find the
closest match and copy its shape, including the small rules that decide what
the generated function looks like: which parameters become `Option`, when a
value travels in the path, what an empty query value arrives as, and which
names a file action takes in its controller. Many of the kinds come from the
WorkSite, ApplicationSplitter and SoundAndPicture samples; the rest are shown
with WorkSite-flavoured examples.

Reach for this file when you are writing a new action and want to know how to
declare it so the frontend gets the function you want. The models those
actions carry are in the companion file. Blocks introduced by `// Pattern`
show a technique no application in this repository demonstrates; they are
illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Declare the answer by the return type with ActionResult](#declare-the-answer-by-the-return-type-with-actionresult)
- [Declare the success answer with a Task or ValueTask return type](#declare-the-success-answer-with-a-task-or-valuetask-return-type)
- [Answer anonymous facts about the application, its version included](#answer-anonymous-facts-about-the-application-its-version-included)
- [Serve the content through declared actions, with a slug as a query value](#serve-the-content-through-declared-actions-with-a-slug-as-a-query-value)
- [Page a list with optional query values the generator gathers into a struct](#page-a-list-with-optional-query-values-the-generator-gathers-into-a-struct)
- [Read a filter class from the query string](#read-a-filter-class-from-the-query-string)
- [Pass query values one by one with MaxSeparateQueryArguments](#pass-query-values-one-by-one-with-maxseparatequeryarguments)
- [Take the browser's local date as an optional query value](#take-the-browsers-local-date-as-an-optional-query-value)
- [Accept an enum as optional text in the query string](#accept-an-enum-as-optional-text-in-the-query-string)
- [Take a required text query value that may be empty](#take-a-required-text-query-value-that-may-be-empty)
- [Default a missing date range and check its order in one helper](#default-a-missing-date-range-and-check-its-order-in-one-helper)
- [Change state with a POST that takes only a route value](#change-state-with-a-post-that-takes-only-a-route-value)
- [Name routes with the controller token and a route that stands alone](#name-routes-with-the-controller-token-and-a-route-that-stands-alone)
- [Create, replace and delete with 201, 200 and 204 answers](#create-replace-and-delete-with-201-200-and-204-answers)
- [Create an item with the generic ProducesResponseType and an Async action name](#create-an-item-with-the-generic-producesresponsetype-and-an-async-action-name)
- [Keep a value unchanged when a PUT leaves it out](#keep-a-value-unchanged-when-a-put-leaves-it-out)
- [Change only the fields the frontend sends with HttpPatch](#change-only-the-fields-the-frontend-sends-with-httppatch)
- [Declare a CSV export as a [WireFile] action](#declare-a-csv-export-as-a-wirefile-action)
- [Serve a small file whole from a [WireFile] action, from disk, with an entity tag](#serve-a-small-file-whole-from-a-wirefile-action-from-disk-with-an-entity-tag)
- [Serve a long file in parts from a [WireFile(CanSeek = true)] action](#serve-a-long-file-in-parts-from-a-wirefilecanseek--true-action)
- [Know what the generated client offers for a file action](#know-what-the-generated-client-offers-for-a-file-action)

## Related blueprints

- [BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md) - the contract classes these actions take and answer, and the .NET-to-Rust type mapping
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - declaring controllers, calling the client, the standard error body and validation
- [BLUEPRINTS-FilesAndFileSources.md](BLUEPRINTS-FilesAndFileSources.md) - file sources, the other way the backend serves files, and their caching
- [BLUEPRINTS-BackendGeneratedDocuments.md](BLUEPRINTS-BackendGeneratedDocuments.md) - the CSV export in full, and the zip, PDF and workbook files built per request
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - hub methods and their answers, the live counterpart of these actions
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - who may call an action, and the request marker every state change carries
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Reading data

### Declare the answer by the return type with ActionResult

**Also seen in.** `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo` (ModelsController.Scene); `CodeBrix.WebPlatform/samples/ApplicationSplitter` (SalesController)

**When you want this.** You would rather the method signature say what it
answers than add a `[ProducesResponseType]` attribute to every action.

**The shape.** An action returning `ActionResult<T>` (or `T`, `Task<T>`,
`ValueTask<T>`) declares a 200 answer of `T` by itself. A collection type
becomes `Vec<T>` in Rust. `return NotFound();` still produces the standard
problem body below /api, because the Backend library adds one to every
bodiless 4xx.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Controllers/AdminController.cs
    /// <summary>Every account.</summary>
    /// <returns>The accounts, by number.</returns>
    [HttpGet("users")]
    public ActionResult<IReadOnlyList<TeamMember>> Users()
    {
        lock (Gate)
        {
            return Members.Select(Copy).ToArray();
        }
    }
```

What the generator writes for it (generated):

```rust
// Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/generated/api.rs
/// `ApplicationSplitter.Api.Controllers.AdminController`
pub mod admin {
    use super::*;

    /// `GET /api/admin/users` (open to everyone).
    pub async fn users() -> ApiResult<Vec<TeamMember>> {
        client::send_json(Method::GET, "/api/admin/users", None, Auth::Public).await
    }
```

The page loads the list when it opens and keeps the error's sentence:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/users.rs
    let mut load = move || {
        accounts.set(Accounts::Loading);
        spawn(async move {
            accounts.set(match admin::users().await {
                Ok(list) => Accounts::Ready(list),
                Err(e) => Accounts::Failed(e.message()),
            });
        });
    };
    use_hook(load);
```

**Watch for.** An action has one success shape: returning two different body
types, or a body on one path and none on another, is a mapping problem.

**See also.** "Declare the success answer with a Task or ValueTask return
type"; "Call a state-changing action and put the answer in its place in the
list" in BLUEPRINTS-BackendContractAndClient.md (the whole page around the
load); AGENT-README: DECLARING A REST ACTION ("The success answer").

### Declare the success answer with a Task or ValueTask return type

**When you want this.** An action that always succeeds with a body (a list, a
total, a fixed set of choices). Returning the model itself, asynchronously,
needs no attribute: the mapper reads `Task<T>` and `ValueTask<T>` as the 200
answer.

**The shape.** `Task<Page<Expense>>`, `Task<ExpenseTotals>` and
`ValueTask<IReadOnlyList<string>>` each give the generated function its
`ApiResult<T>`. An action that can also answer a problem (404, 400) still needs
`IActionResult` and the attribute, because a `Task<T>` cannot return an
`ApiProblem`.

**Code.**

```csharp
// Pattern
/// <summary>The categories an expense may have.</summary>
/// <returns>The categories.</returns>
[HttpGet("categories")]
[AllowAnonymous]
public ValueTask<IReadOnlyList<string>> Categories() => ValueTask.FromResult(ExpenseCategories.All);
```

```csharp
// Pattern
[HttpGet("/api/expense-totals")]
public async Task<ExpenseTotals> Totals(CancellationToken cancellationToken)
{
    var all = await _book.FindAsync(CurrentUserId, new ExpenseFilter(), cancellationToken);
    return new ExpenseTotals
    {
        ByCategory = all.GroupBy(e => e.Category, StringComparer.Ordinal).ToDictionary(
            g => g.Key,
            g => new CategoryTotal { Count = g.Count(), Amount = g.Sum(e => e.Amount) },
            StringComparer.Ordinal),
        Total = all.Sum(e => e.Amount),
    };
}
```

What the generator writes for them:

```rust
// Pattern
/// `GET /api/Expenses/categories` (open to everyone).
pub async fn categories() -> ApiResult<Vec<String>> {
    client::send_json(Method::GET, "/api/Expenses/categories", None, Auth::Public).await
}

/// `GET /api/expense-totals` (needs sign-in).
pub async fn totals() -> ApiResult<ExpenseTotals> {
    client::send_json(Method::GET, "/api/expense-totals", None, Auth::Session).await
}
```

**Watch for.** `[AllowAnonymous]` on one action of an `[Authorize]` controller
makes that one function `Auth::Public`.

**See also.** "Declare the answer by the return type with ActionResult" (the
form the samples use); "Answer a dictionary of models" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md (`ExpenseTotals`);
AGENT-README: DECLARING A REST ACTION ("The success answer").

### Answer anonymous facts about the application, its version included

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs` (calls
`api::meta::get()`)

**When you want this.** A public page (the sign-in page) shows the
application's name and version and whether a demo account can be used, and it
must be able to ask before anyone signs in.

**The shape.** A controller with `[AllowAnonymous]` on the class and one
`[HttpGet]` action that declares its answer type. The version is read once from
the assembly's informational version, with the source-revision suffix after
`+` cut off, and falls back to the assembly version.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/MetaController.cs
/// <summary>Facts about the application the sign-in page shows.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/meta")]
public sealed class MetaController : WorkSiteControllerBase
{
    private static readonly string Version = ReadVersion();

    private readonly DemoAccountState _demo;

    /// <summary>Creates the controller.</summary>
    /// <param name="demo">Whether the demo account was seeded.</param>
    public MetaController(DemoAccountState demo)
    {
        _demo = demo;
    }

    /// <summary>The application name, version and demo account; never the demo password.</summary>
    /// <returns>200 with the facts.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(MetaResponse), StatusCodes.Status200OK)]
    public IActionResult Get() => Ok(new MetaResponse
    {
        Name = "WorkSite",
        Version = Version,
        DemoAccount = new DemoAccountResponse
        {
            Enabled = _demo.Enabled,
            Username = _demo.Enabled ? _demo.Username : string.Empty,
        },
    });

    private static string ReadVersion()
    {
        var assembly = typeof(MetaController).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(informational))
        {
            return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        var plus = informational.IndexOf('+');
        return plus < 0 ? informational : informational.Substring(0, plus);
    }
}
```

The frontend gets one generated function for it and calls it from a resource
(the generated file is build output, shown here to show what the generator
produces):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/api.rs
/// `GET /api/meta` (open to everyone).
pub async fn get() -> ApiResult<MetaResponse> {
    client::send_json(Method::GET, "/api/meta", None, Auth::Public).await
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
    let meta = use_resource(|| async { api::meta::get().await.ok() });
```

**Watch for.** Only the username of the demo account is sent, and only when
the demo account is enabled; the password stays a server setting.

**See also.** "Read public settings from the backend before the user signs
in" in BLUEPRINTS-BackendContractAndClient.md (the page that uses the
answer).

### Serve the content through declared actions, with a slug as a query value

**When you want this.** Every page of the site fetches its words from the
backend: one call for the frame every page shares, one for the page, and a few
for lists. A page's address may be nested ("guides/first-steps"), so the slug
cannot be a single route segment.

**The shape.** Plain controllers over the static `ContentLibrary.Embedded`
(nothing to inject). The frame is one GET; a page is a GET whose slug is a
required query value; a list may take an optional group; an item of a
collection whose ids never hold a slash is a route segment. An unknown slug or
id answers the standard not-found body. Each controller becomes one module of
the generated client.

**Code.**

```csharp
// Pattern
[ApiController]
[AllowAnonymous]
[Route("api/content")]
public sealed class ContentController : ControllerBase
{
    /// <summary>The frame every page shares: names, navigation, footer, loading lines.</summary>
    [HttpGet("site")]
    public ActionResult<SiteContent> Site() => ContentLibrary.Embedded.Site;

    /// <summary>One page by its slug, given as a query value because a slug may hold a slash ("" for Home).</summary>
    [HttpGet("page")]
    [ProducesResponseType(typeof(ContentPage), StatusCodes.Status200OK)]
    public IActionResult Page([FromQuery][WireRequired] string slug)
    {
        ContentPage page = ContentLibrary.Embedded.FindPage(slug ?? "");
        if (page == null) return new ApiProblemResult(ApiProblems.NotFound());
        return Ok(page);
    }

    /// <summary>The articles of one group, or of every group, in index order.</summary>
    [HttpGet("articles")]
    public ActionResult<IReadOnlyList<PageSummary>> Articles([FromQuery][WireOptional] string group) =>
        new ActionResult<IReadOnlyList<PageSummary>>(ContentLibrary.Embedded.Articles(group));
}
```

In a frontend, the generated module is named after the controller and takes the
values in the same order:

```rust
// Pattern
use crate::generated::api::content;

let page = content::page("guides/first-steps").await?;   // ApiResult<ContentPage>
let all = content::articles(None).await?;                 // ApiResult<Vec<PageSummary>>
```

**Watch for.**
- An action that returns `IActionResult` needs
  `[ProducesResponseType(typeof(T), 200)]` so the generator knows its model;
  an action that returns `ActionResult<T>` does not.
- The Home page's slug is the empty text, and an empty query value arrives as
  a missing one (the generated client does not send it, and ASP.NET Core
  binds `slug=` as null), so the action reads null as "" before the lookup
  (see "Take a required text query value that may be empty"). This holds with
  nullable reference annotations off, as in every CodeBrix backend.
- Keep a separate controller per part of the site (the shared frame and
  pages; each area's own texts), so each frontend's generated module is small
  and named for what it serves.

**See also.** "Keep one API for every application and say which application
each part serves" in BLUEPRINTS-BackendContractAndClient.md.

## Query values

### Page a list with optional query values the generator gathers into a struct

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs` (`Summary`: `SummaryQuery`, with a `[WireOptional]` string); `Controllers/ProjectsController.cs` (`List`, two optional filters passed one by one)

**When you want this.** A list endpoint with filters and paging, where the
page sends only the filters the user set, and the backend supplies the
defaults and rejects nonsense.

**The shape.** Every filter is a nullable value type (`DateOnly?`, `Guid?`,
`bool?`, `int?`) with `[FromQuery]`, so every one is optional. The action
validates the combination (page at least 1, page size 1 to 100, end not
before start), answers 400 with every problem, then builds the data
library's filter with the defaults filled in. The answer is a page model: the
items plus the page number, the size and totals over the whole filtered set.
With more query values than `RustClientOptions.MaxSeparateQueryArguments`
(two by default) the generator gathers them into one `<Action>Query` struct
with a `Default`, so a call names only what it sets.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
    /// <summary>Lists one page of entries, newest work date first.</summary>
    /// <param name="from">The first work date, inclusive.</param>
    /// <param name="to">The last work date, inclusive.</param>
    /// <param name="clientId">Only this client's entries.</param>
    /// <param name="projectId">Only this project's entries.</param>
    /// <param name="billable">Only billable (true) or non-billable (false) entries.</param>
    /// <param name="page">The 1-based page (default 1).</param>
    /// <param name="pageSize">The page size, 1 to 100 (default 25).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the page; 400 for invalid filters.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(TimeEntryPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? clientId,
        [FromQuery] Guid? projectId, [FromQuery] bool? billable, [FromQuery] int? page, [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        if (page.HasValue && page.Value < 1)
        {
            errors.Add("page", "The page must be 1 or more.");
        }

        if (pageSize.HasValue && (pageSize.Value < 1 || pageSize.Value > 100))
        {
            errors.Add("pageSize", "The page size must be between 1 and 100.");
        }

        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            errors.Add("to", "The end date must be on or after the start date.");
        }

        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        var result = await _entries.QueryAsync(CurrentUserId, new TimeEntryFilter
        {
            From = from,
            To = to,
            ClientId = clientId,
            ProjectId = projectId,
            Billable = billable,
            Page = page ?? 1,
            PageSize = pageSize ?? 25,
        }, cancellationToken);
        return Ok(result);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/TimeEntryPage.cs
/// <summary>One page of time entries, with totals over the whole filtered set.</summary>
[WireRequired]
public sealed class TimeEntryPage
{
    /// <summary>The entries on this page, newest work date first.</summary>
    public IReadOnlyList<TimeEntry> Items { get; set; } = [];

    /// <summary>The 1-based page number.</summary>
    public int Page { get; set; }

    /// <summary>The page size.</summary>
    public int PageSize { get; set; }

    /// <summary>How many entries match the filter in total.</summary>
    public int TotalCount { get; set; }

    /// <summary>The hours of every matching entry, not just this page.</summary>
    public decimal TotalHours { get; set; }
}
```

Generated (`ListQuery` lives in the controller's module):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/api.rs
/// `WorkSite.Api.Controllers.TimeEntriesController`
pub mod time_entries {
    use super::*;

    /// The query-string values of [`list`].
    #[derive(Clone, Debug, Default, PartialEq)]
    pub struct ListQuery {
        pub from: Option<Date>,
        pub to: Option<Date>,
        pub client_id: Option<String>,
        pub project_id: Option<String>,
        pub billable: Option<bool>,
        pub page: Option<i32>,
        pub page_size: Option<i32>,
    }

    /// `GET /api/time-entries` (needs sign-in).
    pub async fn list(query: &ListQuery) -> ApiResult<TimeEntryPage> {
        let query_string = QueryString::new().push_opt("from", query.from).push_opt("to", query.to).push_opt("clientId", query.client_id.as_ref()).push_opt("projectId", query.project_id.as_ref()).push_opt("billable", query.billable).push_opt("page", query.page).push_opt("pageSize", query.page_size).build();
        client::send_json(Method::GET, &format!("/api/time-entries{}", query_string), None, Auth::Session).await
    }
```

The frontend keeps the filter as a `ListQuery` and adds the page with a small
trait of its own:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
pub trait Paged {
    /// The same query for page `page` (at least 1) of `page_size` entries (1 to 100).
    fn paged(self, page: i32, page_size: i32) -> Self;
}

impl Paged for ListQuery {
    fn paged(self, page: i32, page_size: i32) -> ListQuery {
        ListQuery {
            page: Some(page.max(1)),
            page_size: Some(page_size.clamp(1, MAX_PAGE_SIZE)),
            ..self
        }
    }
}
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

**Watch for.**
- `Guid?` and `DateOnly?` become `Option<String>` and `Option<Date>` (the
  shared crate's `codebrix_webplatform::dates::Date`); the struct's fields
  are `Option` for every optional value.
- An empty text value in the query arrives as a missing one; a
  `[WireOptional]` string (the summary's `groupBy`) is `None` or text.
- The page-size limit is the backend's; the frontend keeps the same number
  as a constant (`MAX_PAGE_SIZE` in `frontend/src/api/ext.rs`), so a change
  here must be made there too.
- A collection in the query string is not supported by the mapper.

**See also.** "Read a filter class from the query string" (one `[FromQuery]`
class instead of separate parameters); "Pass query values one by one with
MaxSeparateQueryArguments"; "Page any list with one generic page model" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md; AGENT-README: DECLARING A
REST ACTION ("Parameters"); WHAT THE GENERATED CODE LOOKS LIKE
(`MaxSeparateQueryArguments`).

### Read a filter class from the query string

**When you want this.** A list action with several optional filters (dates, a
category, paging). One class keeps them together on the backend, the same class
can be passed on to a repository, and the frontend still sees plain query
values.

**The shape.** The action takes `[FromQuery] ExpenseFilter filter`. The mapper
spreads the class into one query value per settable single-value property
(DECLARING A REST ACTION), each optional by the usual rules (a nullable value
type, or a reference type marked `[WireOptional]`). With more query values than
`RustClientOptions.MaxSeparateQueryArguments` (2 by default) the generator
gathers them into a `ListQuery` struct in the controller's module.

**Code.**

```csharp
// Pattern
/// <summary>The query of <c>GET /api/expenses</c>, read with <c>[FromQuery]</c>: one query value per property.</summary>
public sealed class ExpenseFilter
{
    /// <summary>The first day, inclusive; none for no lower bound.</summary>
    public DateOnly? From { get; set; }

    /// <summary>The last day, inclusive; none for no upper bound.</summary>
    public DateOnly? To { get; set; }

    /// <summary>Only this category; none for every category.</summary>
    [WireOptional]
    public string Category { get; set; }

    /// <summary>The 1-based page; 1 when absent.</summary>
    public int? Page { get; set; }

    /// <summary>The page size, 1 to 100; 25 when absent.</summary>
    public int? PageSize { get; set; }
}
```

```csharp
// Pattern
[HttpGet]
public async Task<Page<Expense>> List([FromQuery] ExpenseFilter filter, CancellationToken cancellationToken)
{
    var size = Math.Clamp(filter.PageSize ?? 25, 1, MaxPageSize);
    var number = Math.Max(filter.Page ?? 1, 1);
    var matching = await _book.FindAsync(CurrentUserId, filter, cancellationToken);
    return new Page<Expense>
    {
        Items = matching.Skip((number - 1) * size).Take(size).ToList(),
        Number = number,
        Size = size,
        TotalCount = matching.Count,
    };
}
```

This is what the generator writes for it in `src/generated/api.rs` (build
output, shown here only to show its shape):

```rust
// Pattern
/// The query-string values of [`list`].
#[derive(Clone, Debug, Default, PartialEq)]
pub struct ListQuery {
    pub from: Option<Date>,
    pub to: Option<Date>,
    pub category: Option<String>,
    pub page: Option<i32>,
    pub page_size: Option<i32>,
}

/// `GET /api/Expenses` (needs sign-in).
pub async fn list(query: &ListQuery) -> ApiResult<PageOfExpense> {
    let query_string = QueryString::new().push_opt("from", query.from).push_opt("to", query.to).push_opt("category", query.category.as_ref()).push_opt("page", query.page).push_opt("pageSize", query.page_size).build();
    client::send_json(Method::GET, &format!("/api/Expenses{}", query_string), None, Auth::Session).await
}
```

The frontend fills the fields it cares about and lets `Default` do the rest:

```rust
// Pattern
use crate::generated::api::expenses::{self, ListQuery};

/// How many expenses one page of the list asks for.
pub const PAGE_SIZE: i32 = 25;

pub fn page_query(category: Option<&str>, page: i32) -> ListQuery {
    ListQuery {
        category: category.map(str::to_string),
        page: Some(page.max(1)),
        page_size: Some(PAGE_SIZE),
        ..Default::default()
    }
}

/// One page of the user's expenses.
pub async fn load_page(category: Option<&str>, page: i32) -> Result<PageOfExpense, ApiError> {
    expenses::list(&page_query(category, page)).await
}
```

**Watch for.** The query keys are the camelCase property names (`pageSize`); a
property must be settable and single-valued to be spread (a collection in the
query string is not supported). Only a nullable value type or a `[WireOptional]`
reference type comes out as `Option`; a plain `int` property would be a value
the frontend must always send.

**See also.** "Page a list with optional query values the generator gathers
into a struct" (WorkSite's time log, which takes the same kind of filter as
separate nullable parameters); "Page any list with one generic page model" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md; AGENT-README: DECLARING A
REST ACTION ("Parameters"); WHAT THE GENERATED CODE LOOKS LIKE (the
`<Action>Query` struct).

### Pass query values one by one with MaxSeparateQueryArguments

**When you want this.** You prefer `list(from, to, category, page, page_size)`
to a query struct for actions with a few more query values than two.

**The shape.** `RustClientOptions.MaxSeparateQueryArguments` (default 2) is
the most query values a generated function takes one by one; above it they are
gathered into `<Action>Query`. The option is part of the client options the
build program writes the code with.

**Code.**

```csharp
// Pattern
[Fact]
public void a_higher_MaxSeparateQueryArguments_passes_the_filter_values_one_by_one()
{
    //Act
    var api = Generated(MapBackend(), "api.rs", new RustClientOptions { MaxSeparateQueryArguments = 5 });

    //Assert
    api.Should().Contain("pub async fn list(from: Option<Date>, to: Option<Date>, category: Option<&str>, page: Option<i32>, page_size: Option<i32>) -> ApiResult<PageOfExpense> {");
    api.Should().NotContain("pub struct ListQuery {\n        pub from: Option<Date>,\n        pub to: Option<Date>,\n        pub category");
}
```

The helpers that test uses: the build program's own type map, the compiled
backend beside the test, and the generator:

```csharp
// Pattern
private static string BackendAssembly => System.IO.Path.Combine(System.AppContext.BaseDirectory, "WorkSite.Api.dll");

private static BackendMap MapBackend(RustTypeMap types = null)
    => BackendMapper.Map(new BackendMapOptions { AssemblyPath = BackendAssembly, Types = types ?? WorkSiteFrontend.CreateTypeMap() });

private static string Generated(BackendMap map, string file, RustClientOptions options = null)
    => RustClientGenerator.Generate(map, options).Single(f => f.RelativePath == file).Content;
```

**Watch for.** The option changes every controller's functions at once, and
every call site that uses a query struct stops compiling (the compiler points
at each). Separate optional arguments make calls long (`list(None, None,
Some("travel"), Some(2), None)`); the struct with `..Default::default()` reads
better past two or three values, which is why the default is 2.

**See also.** "Check what the generator writes for the contract in the build
program's tests" in BLUEPRINTS-BackendContractAndClient.md (more tests built
on the same helpers).

### Take the browser's local date as an optional query value

**When you want this.** "Today" for the user is not "today" on a UTC server.
An endpoint whose figures depend on the day lets the browser say which day it
is, with the server's UTC date as the fallback.

**The shape.** One optional `DateOnly?` query parameter. The action uses
`today` when the browser sent it, and otherwise the server's UTC date, read
from the `TimeProvider` the backend registers. The page passes
`browser::today()`, the browser's local calendar date.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/DashboardController.cs
/// <summary>The signed-in user's dashboard figures.</summary>
[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController : WorkSiteControllerBase
{
    private readonly IDashboardRepository _dashboard;
    private readonly TimeProvider _time;

    /// <summary>Creates the controller.</summary>
    /// <param name="dashboard">Computes the figures.</param>
    /// <param name="time">The clock the server's UTC date is read from.</param>
    public DashboardController(IDashboardRepository dashboard, TimeProvider time)
    {
        _dashboard = dashboard;
        _time = time;
    }

    /// <summary>The dashboard as seen on <paramref name="today"/>.</summary>
    /// <param name="today">The browser's local date; the server's UTC date when absent.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the dashboard.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(Dashboard), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] DateOnly? today, CancellationToken cancellationToken)
        => Ok(await _dashboard.GetAsync(CurrentUserId, today ?? DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime), cancellationToken));
}
```

The frontend passes the browser's date:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/dashboard.rs
    let today = use_hook(browser::today);
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/dashboard.rs
    let mut data = use_resource(move || {
        let _ = summaries();
        async move { api::dashboard::get(Some(today)).await }
    });
```

**Watch for.** Rules that must not be fooled by the client's clock (the work
date may be at most one day in the future) use the server's UTC date instead;
see `InputRules.WorkDate` and its caller in `TimeEntriesController`.

**See also.** "Send calendar dates and instants" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md.

### Accept an enum as optional text in the query string

**When you want this.** A query value picks one of a fixed set
(`client`, `project`, `day`, `week`, `month`), and you want the URL to read as
words, a default when it is absent, and a 400 with a sentence for anything
else - numbers included.

**The shape.** The parameter is a `string` marked `[WireOptional]` (a
reference-type query value is optional only when marked). The action parses it
case-insensitively with `Enum.TryParse` and refuses a numeric string, which
`Enum.TryParse` would otherwise accept.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
    /// <summary>Totals and grouped rows over a date range.</summary>
    /// <param name="from">The first work date, inclusive; the first of the current month when absent.</param>
    /// <param name="to">The last work date, inclusive; the end of the current month when absent.</param>
    /// <param name="groupBy">client (default), project, day, week or month.</param>
    /// <param name="clientId">Only this client's entries.</param>
    /// <param name="projectId">Only this project's entries.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the summary; 400 for invalid parameters.</returns>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ReportSummary), StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery, WireOptional] string groupBy, [FromQuery] Guid? clientId, [FromQuery] Guid? projectId,
        CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        var (start, end) = Range(errors, from, to);
        var grouping = ReportGroupBy.Client;
        if (!string.IsNullOrWhiteSpace(groupBy)
            && (!Enum.TryParse(groupBy.Trim(), ignoreCase: true, out grouping) || int.TryParse(groupBy, out _)))
        {
            errors.Add("groupBy", "Group by client, project, day, week or month.");
        }

        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        var summary = await _reports.GetSummaryAsync(CurrentUserId, new ReportQuery
        {
            From = start,
            To = end,
            GroupBy = grouping,
            ClientId = clientId,
            ProjectId = projectId,
        }, cancellationToken);
        return Ok(summary);
    }
```

**Watch for.**
- An empty `groupBy=` arrives as null (ASP.NET Core binds an empty query value
  as missing), and the generated client never sends an empty one, so blank
  and absent mean the same: the default.
- The generated `SummaryQuery.group_by` is `Option<String>`; the frontend
  writes the word itself (`self.group_by.key()` in
  `frontend/src/api/ext.rs`).

**See also.** "Take a required text query value that may be empty";
"Send an enum as its number or as its name" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md (an enum inside a model).

### Take a required text query value that may be empty

**When you want this.** A search box: the frontend always has a text (so the
generated function should take `&str`, not `Option<&str>`), and an empty text
is a real value meaning "everything".

**The shape.** `[FromQuery, WireRequired] string text`. AN EMPTY TEXT VALUE
ARRIVES AS A MISSING ONE: ASP.NET Core binds `text=` as null, and the generated
client does not even send an empty value (its `QueryString` skips empty
values). So the action reads null as empty.

**Code.**

```csharp
// Pattern
[HttpGet("search")]
[ProducesResponseType(typeof(IReadOnlyList<Expense>), StatusCodes.Status200OK)]
public async Task<IActionResult> Search([FromQuery, WireRequired] string text, CancellationToken cancellationToken)
{
    //An empty text arrives as null (ASP.NET Core binds "text=" as missing): treat both as "everything".
    var words = (text ?? string.Empty).Trim();
    var all = await _book.FindAsync(CurrentUserId, new ExpenseFilter(), cancellationToken);
    return Ok(all.Where(e => words.Length == 0
        || e.Description.Contains(words, StringComparison.OrdinalIgnoreCase)
        || (e.ReceiptNumber ?? string.Empty).Contains(words, StringComparison.OrdinalIgnoreCase)).ToList());
}
```

What the generator writes (note `push`, not `push_opt`):

```rust
// Pattern
/// `GET /api/Expenses/search` (needs sign-in).
pub async fn search(text: &str) -> ApiResult<Vec<Expense>> {
    let query_string = QueryString::new().push("text", text).build();
    client::send_json(Method::GET, &format!("/api/Expenses/search{}", query_string), None, Auth::Session).await
}
```

```rust
// Pattern
/// Searches the user's expenses; an empty text finds them all.
pub async fn search(text: &str) -> Result<Vec<Expense>, ApiError> {
    expenses::search(text.trim()).await
}
```

**Watch for.** This works because the backend has nullable reference
annotations off (as every CodeBrix backend does). With them on, a
non-nullable `string` query parameter answers 400 for an empty value, so it
could never be empty: declare it `[WireOptional]` instead.

**See also.** "Accept an enum as optional text in the query string"
(WorkSite's report summary, whose text value is `[WireOptional]`).

### Default a missing date range and check its order in one helper

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/ReportPeriods.cs` (the month
helpers)

**When you want this.** Two actions take the same optional `from`/`to` pair and
must agree on the default period and on the error for a reversed range.

**The shape.** A private helper takes the collector and the two optional
dates, fills the current month (from the server's UTC date, read from the
registered `TimeProvider`) through a shared period helper, records a message
under `to` when the range is reversed, and returns the pair. Both the summary
and the CSV export call it before anything else.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
    private (DateOnly From, DateOnly To) Range(ValidationErrors errors, DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var start = from ?? ReportPeriods.StartOfMonth(today);
        var end = to ?? ReportPeriods.EndOfMonth(today);
        if (start > end)
        {
            errors.Add("to", "The end date must be on or after the start date.");
        }

        return (start, end);
    }
```

**See also.** "Export the signed-in user's data as a CSV download" in
BLUEPRINTS-BackendGeneratedDocuments.md (the other caller); "Declare a CSV
export as a [WireFile] action"; "Answer a bad request with the error body,
never with a half-made file" in BLUEPRINTS-BackendContractAndClient.md.

## Route values and route templates

### Change state with a POST that takes only a route value

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs` (`Logout` and `Refresh`: POST, no body)

**When you want this.** An action on one thing, named by its id in the
address: toggle, archive, approve.

**The shape.** The route token `{id:int}` matches the parameter name, so `id`
travels in the path; the constraint is dropped from the generated path. There
is no body, so the generated call sends none. Because the request is a POST,
the shared client adds the `X-Requested-With` marker the backend demands.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Controllers/AdminController.cs
    /// <summary>Switches an account between enabled and disabled.</summary>
    /// <param name="id">The account's number.</param>
    /// <returns>The account as it is now, or 404.</returns>
    [HttpPost("users/{id:int}/toggle")]
    public ActionResult<TeamMember> Toggle(int id)
    {
        lock (Gate)
        {
            var member = Members.FirstOrDefault(m => m.Id == id);
            if (member == null)
            {
                return NotFound();
            }

            member.Enabled = !member.Enabled;
            return Copy(member);
        }
    }
```

Generated (an `int` route value is taken by value and encoded):

```rust
// Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/generated/api.rs
    /// `POST /api/admin/users/{id}/toggle` (open to everyone).
    pub async fn toggle(id: i32) -> ApiResult<TeamMember> {
        client::send_json(Method::POST, &format!("/api/admin/users/{}/toggle", encode(&id.to_string())), None, Auth::Public).await
    }
```

The page puts the server's answer in the list in place of the old row:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/users.rs
    // Switches one account and puts the server's answer in its place in the list.
    let toggle = move |id: i32| {
        spawn(async move {
            busy.set(Some(id));
            match admin::toggle(id).await {
                Ok(member) => {
                    let word = if member.enabled { "enabled" } else { "disabled" };
                    notice.set(Some((format!("{} is now {word}.", member.name), false)));
                    if let Accounts::Ready(list) = &mut *accounts.write() {
                        if let Some(slot) = list.iter_mut().find(|m| m.id == member.id) {
                            *slot = member;
                        }
                    }
                }
                Err(e) => notice.set(Some((e.message(), true))),
            }
            busy.set(None);
        });
    };
```

**Watch for.** `return NotFound();` has no body of its own; the Backend
library's `AddProblemBodiesToStatusCodes` option gives it the standard 404
body below /api, so the page's `e.message()` is a sentence.

**See also.** "Write an anonymous REST controller over in-memory data" and
"Call a state-changing action and put the answer in its place in the list" in
BLUEPRINTS-BackendContractAndClient.md.

### Name routes with the controller token and a route that stands alone

**When you want this.** Controllers whose base route follows their class name,
or one action that belongs with a controller's code but lives at an address of
its own.

**The shape.** `[Route("api/[controller]")]` is resolved by the mapper as
ASP.NET Core resolves it. An action template that starts with "/" (or "~/")
does not join the controller's route. `[FromRoute]` may be written out; a
parameter named like a route token is a route value either way. All of them
stay in the controller's generated module.

**Code.**

```csharp
// Pattern
[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class ExpensesController : WorkSiteControllerBase
{
    // ...
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(Expense), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiProblem), StatusCodes.Status404NotFound)]
    public IActionResult Get([FromRoute] Guid id)
    {
        var expense = _book.Find(CurrentUserId, id);
        return expense == null ? ItemNotFound() : Ok(expense);
    }

    // ...
    [HttpGet("/api/expense-totals")]
    public async Task<ExpenseTotals> Totals(CancellationToken cancellationToken)
    // ...
}
```

What the generator writes for those two:

```rust
// Pattern
/// `GET /api/Expenses/{id}` (needs sign-in).
pub async fn get(id: &str) -> ApiResult<Expense> {
    client::send_json(Method::GET, &format!("/api/Expenses/{}", encode(id)), None, Auth::Session).await
}

/// `GET /api/expense-totals` (needs sign-in).
pub async fn totals() -> ApiResult<ExpenseTotals> {
    client::send_json(Method::GET, "/api/expense-totals", None, Auth::Session).await
}
```

**Watch for.** The `[controller]` token keeps the class name's casing, so the
generated address is `/api/Expenses`. ASP.NET Core matches routes without
regard to case, so it works, but logs, a proxy's rules and the browser's
address bar show the capital; spell the route out (`[Route("api/expenses")]`)
when that matters. Keep a route that stands alone below `/api`, where the
platform's API answers (the unknown-API answer, the problem bodies for what
the server refuses) apply. The stand-alone route does not also answer below
the controller's prefix: `/api/expenses/api/expense-totals` is a 404.

**See also.** "Write a controller that BackendMapper can read" in
BLUEPRINTS-BackendContractAndClient.md (routes spelled out, as every sample
does).

## Changing data

### Create, replace and delete with 201, 200 and 204 answers

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs` and `ProjectsController.cs`; `CodeBrix.WebPlatform.PlayTest/samples/ControlGallery` (AuthController.SignOutUser, a 204)

**When you want this.** The usual CRUD set on one resource.

**The shape.** POST declares `201` with the created model, PUT `200` with the
replaced one (route value then body), DELETE `204` with no body. The generated
create and update return `ApiResult<T>`; delete returns `ApiResult<()>`
through `send_empty`.

**Code.**

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
    /// <summary>Records an entry.</summary>
    /// <param name="request">The entry's values; <c>isBillable</c> defaults to the project's setting.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>201 with the entry; 400 (including an archived project).</returns>
    [HttpPost]
    [ProducesResponseType(typeof(TimeEntry), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] TimeEntryRequest request, CancellationToken cancellationToken)
            // ...
            return Created($"/api/time-entries/{entry.Id}", entry);
    // ...
    /// <summary>Replaces an entry's values.</summary>
    /// <param name="id">The entry id.</param>
    /// <param name="request">The new values; <c>isBillable</c> is kept when absent.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the entry; 400; 404.</returns>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(TimeEntry), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] TimeEntryRequest request, CancellationToken cancellationToken)
    // ...
    /// <summary>Deletes an entry.</summary>
    /// <param name="id">The entry id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 404.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!await _entries.DeleteAsync(CurrentUserId, id, cancellationToken))
        {
            return ItemNotFound();
        }

        await _changes.NotifyAsync(CurrentUserId, ChangedEntity.TimeEntry, ChangeKind.Deleted, id);
        return NoContent();
    }
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/api.rs
    /// `POST /api/time-entries` (needs sign-in).
    pub async fn create(request: &TimeEntryRequest) -> ApiResult<TimeEntry> {
        client::send_json(Method::POST, "/api/time-entries", Some(client::body(request)?), Auth::Session).await
    }

    /// `PUT /api/time-entries/{id}` (needs sign-in).
    pub async fn update(id: &str, request: &TimeEntryRequest) -> ApiResult<TimeEntry> {
        client::send_json(Method::PUT, &format!("/api/time-entries/{}", encode(id)), Some(client::body(request)?), Auth::Session).await
    }

    /// `DELETE /api/time-entries/{id}` (needs sign-in).
    pub async fn delete(id: &str) -> ApiResult<()> {
        client::send_empty(Method::DELETE, &format!("/api/time-entries/{}", encode(id)), None, Auth::Session).await
    }
```

The page calls `api::time_entries::delete(&entry.id)` and treats an entry
that is already gone as deleted (see "Treat a not-found answer to a delete as
already deleted" in BLUEPRINTS-BackendContractAndClient.md).

**Watch for.**
- `Created(...)` and `Ok(...)` both decode the same way in the frontend; the
  status is the backend's own record of what happened.
- The request model marks its nullable value types `[WireRequired]` so the
  frontend always sends them while the backend still answers a missing one
  with its own message.

**See also.** "Write create, update and delete actions with their standard
answers" in BLUEPRINTS-BackendContractAndClient.md (the 400, 404 and 409
answers of the same set); "Declare a request field the frontend always sends
but the backend still validates" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md.

### Create an item with the generic ProducesResponseType and an Async action name

**When you want this.** Your controllers follow the .NET habit of `...Async`
action names and the generic attribute form, and you want the generated client
to stay idiomatic Rust.

**The shape.** `[ProducesResponseType<Expense>(StatusCodes.Status201Created)]`
declares the success answer as the `typeof` form does. An action named
`CreateAsync` gets the function `create` (the suffix is dropped). Error answers
may be declared too; their body type must be `ApiProblem` or absent, and they
change nothing in the generated code (every error is an `ApiError`).

**Code.**

```csharp
// Pattern
[HttpPost]
[ProducesResponseType<Expense>(StatusCodes.Status201Created)]
[ProducesResponseType(typeof(ApiProblem), StatusCodes.Status400BadRequest)]
public async Task<IActionResult> CreateAsync([FromBody] ExpenseRequest request, CancellationToken cancellationToken)
{
    var errors = new ValidationErrors();
    if (request.ProjectId == null)
    {
        errors.Add("projectId", "Choose a project.");
    }
    else if (await _projects.GetAsync(CurrentUserId, request.ProjectId.Value, cancellationToken) == null)
    {
        errors.Add("projectId", "Choose one of your projects.");
    }

    CheckCategory(errors, request.Category);
    CheckDescription(errors, request.Description);
    CheckAmount(errors, request.Amount);
    if (request.Details is { ValueKind: not JsonValueKind.Object and not JsonValueKind.Null })
    {
        errors.Add("details", "The details must be a JSON object.");
    }

    if (errors.HasErrors)
    {
        return Invalid(errors);
    }

    var expense = new Expense
    {
        // ...
    };
    _book.Add(expense);
    return Created($"/api/expenses/{expense.Id}", expense);
}
```

What the generator writes:

```rust
// Pattern
/// `POST /api/Expenses` (needs sign-in).
pub async fn create(request: &ExpenseRequest) -> ApiResult<Expense> {
    client::send_json(Method::POST, "/api/Expenses", Some(client::body(request)?), Auth::Session).await
}
```

**Watch for.** ASP.NET Core MVC drops the `Async` suffix from action names
too (its SuppressAsyncSuffixInActionNames option, on by default), so
`CreatedAtAction(nameof(CreateAsync), ..)` does not find the action; the
recipe answers `Created(location, body)` instead. `[WireRequired]` on the
nullable `ProjectId` makes the frontend always send it (`project_id: String`)
while the backend still answers a null one with its own message.

**See also.** "Create, replace and delete with 201, 200 and 204 answers" (the
`typeof` form the samples use); "Pass free-form JSON through with
JsonElement" in BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md (the
`details` check).

### Keep a value unchanged when a PUT leaves it out

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ProjectsController.cs` (`Update`)

**When you want this.** One request type serves both create and update, and
some of its values (archived, billable) are optional on update: absent means
"leave it as it is", not "reset it".

**The shape.** The request property is a nullable value type. The update
action reads the existing record first and passes
`request?.IsArchived ?? existing.IsArchived` into the shared reading method.
Where the fallback depends on another change, the action works it out in one
expression.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(Client), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] ClientRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var existing = await _clients.GetAsync(userId, id, cancellationToken);
        if (existing == null)
        {
            return ItemNotFound();
        }

        var (input, errors) = Read(request, request?.IsArchived ?? existing.IsArchived);
        if (errors.HasErrors)
        {
            return Invalid(errors);
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
        var isBillable = request.IsBillable
                         ?? (project.Id == existing.ProjectId ? existing.IsBillable : project.IsBillable);
```

The request class documents the rule on the property:

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/ClientRequest.cs
/// <summary>PUT only: whether the client is archived; left unchanged when absent.</summary>
public bool? IsArchived { get; set; }
```

**Watch for.** A nullable value type is optional in the generated Rust model
(`Option<bool>`) unless `[WireRequired]` is placed directly on it; see
"Declare a request field the frontend always sends but the backend still
validates" in BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md.

**See also.** "Change only the fields the frontend sends with HttpPatch" (a
body that carries only what changes).

### Change only the fields the frontend sends with HttpPatch

**When you want this.** A small edit (rename an expense, correct its amount)
where sending the whole item back would race with other edits and repeat data
the page never touched.

**The shape.** `[HttpPatch("{id:guid}")]` with a body class marked
`[WireOptional]` on the class, so every member is optional; a nullable value
type is optional already. The action changes what is not null. The generated
function sends `Method::PATCH`, and the request marker with it: PATCH changes
state.

**Code.**

```csharp
// Pattern
/// <summary>The body of <c>PATCH /api/expenses/{id}</c>: only what is sent changes.</summary>
[WireOptional]
public sealed class ExpensePatch
{
    /// <summary>A new category, or null to keep it.</summary>
    public string Category { get; set; }

    /// <summary>A new description, or null to keep it.</summary>
    public string Description { get; set; }

    /// <summary>A new amount, or null to keep it.</summary>
    [WireType("Money", Import = "crate::money::Money")]
    public decimal? Amount { get; set; }
}
```

```csharp
// Pattern
[HttpPatch("{id:guid}")]
[ProducesResponseType(typeof(Expense), StatusCodes.Status200OK)]
public IActionResult Patch(Guid id, [FromBody] ExpensePatch patch)
{
    var expense = _book.Find(CurrentUserId, id);
    if (expense == null)
    {
        return ItemNotFound();
    }

    var errors = new ValidationErrors();
    if (patch.Category != null)
    {
        CheckCategory(errors, patch.Category);
    }

    if (patch.Description != null)
    {
        CheckDescription(errors, patch.Description);
    }

    if (patch.Amount != null)
    {
        CheckAmount(errors, patch.Amount.Value);
    }

    if (errors.HasErrors)
    {
        return Invalid(errors);
    }

    _book.Change(expense, e =>
    {
        e.Category = patch.Category?.Trim() ?? e.Category;
        e.Description = patch.Description?.Trim() ?? e.Description;
        e.Amount = patch.Amount ?? e.Amount;
    });
    return Ok(expense);
}
```

What the generator writes (models.rs, then api.rs):

```rust
// Pattern
pub struct ExpensePatch {
    #[serde(default)]
    pub category: Option<String>,
    #[serde(default)]
    pub description: Option<String>,
    #[serde(default)]
    pub amount: Option<Money>,
}

/// `PATCH /api/Expenses/{id}` (needs sign-in).
pub async fn patch(id: &str, patch: &ExpensePatch) -> ApiResult<Expense> {
    client::send_json(Method::PATCH, &format!("/api/Expenses/{}", encode(id)), Some(client::body(patch)?), Auth::Session).await
}
```

```rust
// Pattern
/// Changes only the description (`PATCH`): the fields left `None` are sent as null and kept.
pub async fn rename(id: &str, description: &str) -> Result<Expense, ApiError> {
    let patch = ExpensePatch { description: Some(description.to_string()), ..Default::default() };
    expenses::patch(id, &patch).await
}
```

**Watch for.** `None` goes on the wire as `null`, not as a missing property
(`{"category":null,"description":"...","amount":null}`), so "null means keep"
is the rule this body can express; it cannot say "clear this value". A
`[WireType]` on a nullable value type comes out wrapped: `Option<Money>`. A
PATCH without the request marker is answered 400 `missing_request_header`,
like any other state change.

**See also.** "Keep a value unchanged when a PUT leaves it out" (the same
"absent means keep" rule inside a whole-item PUT); "Keep one amount exact
with WireType and a money type of your own" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md.

## File answers

### Declare a CSV export as a [WireFile] action

**When you want this.** An action answers a file rather than JSON - here the
signed-in user's time entries as CSV - and you want the generated client to
offer it as a file, with no declared response type.

**The shape.** The action is a GET marked `[WireFile]`; it needs no
`[ProducesResponseType]` and reads no body. It validates its query values
like any action (a 400 is still the standard error body), sets
`Content-Disposition: attachment` with a file name and
`Cache-Control: no-store`, and returns the text with its content type. The
generator gives the frontend three functions with the action's arguments:
`export_url` (the address), `export_bytes` (the whole file) and
`export_stream` (the body in pieces).

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
    /// <summary>Every entry in a date range as a CSV download.</summary>
    /// <param name="from">The first work date, inclusive; the first of the current month when absent.</param>
    /// <param name="to">The last work date, inclusive; the end of the current month when absent.</param>
    /// <param name="clientId">Only this client's entries.</param>
    /// <param name="projectId">Only this project's entries.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 <c>text/csv</c> as an attachment, with <c>Cache-Control: no-store</c> (one user's records are never kept in
    /// a cache); 400 for invalid parameters.
    /// </returns>
    [HttpGet("export.csv")]
    [WireFile]
    public async Task<IActionResult> Export([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] Guid? clientId, [FromQuery] Guid? projectId, CancellationToken cancellationToken)
```

The whole export - the action's body, the generated `ExportQuery` struct, the
address the page builds and the button that renews the session before the
browser fetches the file - is in "Export the signed-in user's data as a CSV
download" in BLUEPRINTS-BackendGeneratedDocuments.md.

**Watch for.**
- With plain `[WireFile]` the answer may be any result (here `Content(...)`).
  Only `[WireFile(CanSeek = true)]`, for files read in parts, needs a file
  result whose content can be read from any position.
- No other action of the controller may be named `ExportUrl`, `ExportBytes`
  or `ExportStream`; the generated names are taken.
- `Cache-Control: no-store` is what AGENT-README.txt advises for a
  `[WireFile]` action that answers one user's private data: no cache on the
  way keeps a copy.

**See also.** "Export the signed-in user's data as a CSV download" in
BLUEPRINTS-BackendGeneratedDocuments.md; "Know what the generated client
offers for a file action"; "Build a download link for a file action from the
generated URL function" and "Generate a file on the backend as a declared
[WireFile] download" in BLUEPRINTS-BackendContractAndClient.md; "Write CSV
that a spreadsheet cannot run as a formula" in
BLUEPRINTS-BackendDataAndServices.md; AGENT-README.txt,
`[WireFile] / [WireFile(CanSeek = true)]`.

### Serve a small file whole from a [WireFile] action, from disk, with an entity tag

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/backend/AudioDemo.Api/Controllers/EffectsController.cs`; `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs` (`Export`)

**When you want this.** The frontend loads short binary files (here sound
effects) by name and hands the bytes to its own code. You want them served as
files with their own content type and a strong entity tag, not built into a
byte array per request, and a clear 404 for a wrong name.

**The shape.** A controller open to everyone, one GET action marked
`[WireFile]` with the file name as a route value. It looks the file up in an
injected library and answers `PhysicalFile(path, contentType, null, new
EntityTagHeaderValue(etag))`, or an `ApiProblemResult` with the standard
problem body whose message lists the names that do exist. The generated client
gets `effect_url`, `effect_bytes` and `effect_stream` for it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/Controllers/EffectsController.cs
/// <summary>
/// The short sounds (SoundAndPicture.Assets, Sounds/effects/: FLAC files), served unchanged from disk by file name
/// (api/effects/hit.flac). The frontend reads a whole file with the generated <c>effect_bytes</c> function and hands
/// the bytes to the audio engine, which decodes it once and plays it any number of times - also when the canvas
/// clock reaches a named point it was cued at.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/effects")]
public sealed class EffectsController : ControllerBase
{
    private readonly SoundLibrary library;

    /// <summary>Creates the controller.</summary>
    /// <param name="library">The sound files (one for the backend).</param>
    public EffectsController(SoundLibrary library)
    {
        this.library = library;
    }

    /// <summary>A short sound by its file name (such as "hit.flac").</summary>
    /// <param name="file">The file name.</param>
    /// <returns>The file from disk (audio/flac) with its entity tag, or 404 with the standard problem body.</returns>
    [HttpGet("{file}")]
    [WireFile]
    public IActionResult Effect(string file)
    {
        SoundFile sound = library.GetEffect(file);
        if (sound == null) return new ApiProblemResult(ApiProblems.NotFound("There is no sound named '" + file + "'. The sounds are: " + string.Join(", ", library.EffectNames) + "."));
        return PhysicalFile(sound.Path, sound.ContentType, null, new EntityTagHeaderValue(sound.ETag));
    }
}
```

**Watch for.**
- `[AllowAnonymous]` (or an authorization attribute) on every controller: the
  platform's rules ask every address to say who may call it.
- `<name>_bytes` asks with the fetch cache mode "no-cache", so with an entity
  tag an unchanged file costs the browser a 304 instead of a download.
- Serve sound as its own type (`audio/flac`, `audio/ogg`), not
  `application/octet-stream`.

**See also.** "Serve a long file in parts from a [WireFile(CanSeek = true)]
action"; AGENT-README.txt, [WireFile] / [WireFile(CanSeek = true)] and
BACKEND API REFERENCE: THE ERROR BODIES.

### Serve a long file in parts from a [WireFile(CanSeek = true)] action

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/backend/AudioDemo.Api/Controllers/TracksController.cs`

**When you want this.** The frontend reads a long file in parts or from an
offset - here a music track the audio engine streams and seeks in - and must
be able to tell when the file changed between two of its reads.

**The shape.** The same action shape as a whole file, marked
`[WireFile(CanSeek = true)]`. The platform's result filter turns on range
processing for the file result, so the action does nothing itself for
ranges: 206 with `Content-Range` for a range request, 416 with the standard
body for a range past the end, never compressed. The strong entity tag lets
the frontend tell a changed file. The generated client gets two more
functions: `track_range` and `track_stream_from`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/Controllers/TracksController.cs
/// <summary>
/// The tracks (SoundAndPicture.Assets, Sounds/tracks/: Ogg/Vorbis files), served from disk as audio/ogg with a strong
/// entity tag from a <c>[WireFile(CanSeek = true)]</c> action: the platform answers range requests for it, so the
/// frontend's audio engine streams the track, seeks in it and follows the timeline's seeks with ranged reads
/// (generated <c>track_range</c> and <c>track_stream_from</c>). The answer is a FILE result, never a byte array built
/// per request.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/tracks")]
public sealed class TracksController : ControllerBase
{
    private readonly SoundLibrary library;

    /// <summary>Creates the controller.</summary>
    /// <param name="library">The sound files (one for the backend).</param>
    public TracksController(SoundLibrary library)
    {
        this.library = library;
    }

    /// <summary>A track by its file name (such as "music.ogg"), readable in parts.</summary>
    /// <param name="file">The file name.</param>
    /// <returns>The file from disk (audio/ogg) with its entity tag (206 for a range request), or 404 with the standard problem body.</returns>
    [HttpGet("{file}")]
    [WireFile(CanSeek = true)]
    public IActionResult Track(string file)
    {
        SoundFile track = library.GetTrack(file);
        if (track == null) return new ApiProblemResult(ApiProblems.NotFound("There is no track named '" + file + "'. The tracks are: " + string.Join(", ", library.TrackNames) + "."));
        return PhysicalFile(track.Path, track.ContentType, null, new EntityTagHeaderValue(track.ETag));
    }
}
```

**Watch for.**
- The action must return a FILE result whose content can be read from any
  position: `PhysicalFile`, `File(bytes, ...)` or `File(stream, ...)` with a
  seekable stream. A result written to `Response.Body` gets no ranges.
- `PhysicalFile(path, type)` alone sends Last-Modified but NO entity tag;
  pass an `EntityTagHeaderValue` that changes with the file's content.
- The platform also offers FILE SOURCES (`[assembly: WireFileSource]`), a
  named set of files served without a controller of its own and answering
  ranges for every file; this sample uses actions instead.

**See also.** "Know what the generated client offers for a file action";
"Answer an audio stream's byte requests with the generated ranged functions"
in BLUEPRINTS-SoundAndPictureInStep.md; "Write a file source of the backend's
own and give its files a last-change time" in
BLUEPRINTS-FilesAndFileSources.md; AGENT-README.txt, FILES WHOSE PARTS MAY BE
REQUESTED ([WireFile(CanSeek = true)]) and FILE SOURCES.

### Know what the generated client offers for a file action

**Also seen in.** the `src/generated/api.rs` of every sample frontend whose backend has a `[WireFile]` action, such as `CodeBrix.WebPlatform/samples/WorkSite/frontend` (`export_url`, `export_bytes`, `export_stream`)

**When you want this.** You have declared file actions and want to know which
Rust functions the build wrote for them and what each one does.

**The shape.** BackendMapper writes one module per controller in
`src/generated/api.rs`. A `[WireFile]` action gets three functions: the
address (`_url`, for the browser to fetch or show), the whole file as bytes
(`_bytes`), and the body in pieces as it arrives (`_stream`). With
`CanSeek = true` it gets two more: one part (`_range`, returning a `FilePart`
with the bytes, where they start and the whole file's size) and the body
from a byte offset (`_stream_from`). Every function goes through the shared
client. This is generated code, shown so you know what to call.

**Code.**

```rust
// Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/generated/api.rs
/// `SoundAndPicture.Api.Controllers.TracksController`
pub mod tracks {
    use super::*;

    /// The address of `GET /api/tracks/{file}` (open to everyone), a file for the browser to fetch.
    pub fn track_url(file: &str) -> String {
        format!("/api/tracks/{}", encode(file))
    }

    /// `GET /api/tracks/{file}` (open to everyone), the file read as bytes.
    pub async fn track_bytes(file: &str) -> ApiResult<Vec<u8>> {
        client::send_bytes(Method::GET, &format!("/api/tracks/{}", encode(file)), None, Auth::Public).await
    }

    /// `GET /api/tracks/{file}` (open to everyone), the file's body in pieces as they arrive.
    pub async fn track_stream(file: &str) -> ApiResult<client::ByteStream> {
        client::send_stream(Method::GET, &format!("/api/tracks/{}", encode(file)), None, Auth::Public).await
    }

    /// `GET /api/tracks/{file}` (open to everyone), a part of the file, with where it sits and the size of the whole file.
    pub async fn track_range(file: &str, range: client::ByteRange) -> ApiResult<client::FilePart> {
        client::send_range(Method::GET, &format!("/api/tracks/{}", encode(file)), None, Auth::Public, range).await
    }

    /// `GET /api/tracks/{file}` (open to everyone), the file's body in pieces from a byte offset to its end.
    pub async fn track_stream_from(file: &str, offset: u64) -> ApiResult<client::ByteStream> {
        client::send_stream_from(Method::GET, &format!("/api/tracks/{}", encode(file)), None, Auth::Public, offset).await
    }
}
```

**Watch for.**
- With `CanSeek`, no other action of the controller may be named
  `<Name>Url`, `<Name>Bytes`, `<Name>Stream`, `<Name>Range` or
  `<Name>StreamFrom`; BackendMapper reports the clash.
- The generated file starts with `#![allow(dead_code, unused_imports)]`:
  unused functions are expected and are not warnings.

**See also.** "Build every download link from the generated _url functions"
in BLUEPRINTS-BackendContractAndClient.md; AGENT-README.txt, WHAT THE
GENERATED CODE LOOKS LIKE.
