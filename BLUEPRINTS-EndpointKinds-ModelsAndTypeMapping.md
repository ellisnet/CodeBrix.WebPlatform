# CodeBrix.WebPlatform Blueprints: Kinds of endpoint - models and type mapping

These recipes cover the classes that cross the wire between the backend and
the frontends, and how each .NET type arrives in Rust. They start with the
contract classes themselves: `[WireRequired]` on every class so a reference
type is never left undeclared, a nullable value type the frontend must
always send while the backend still checks it, a separate wire class so
server-only fields stay on the server, and per-property renames and
exclusions. Then the shapes beyond a plain class: one generic page model for
every paged list, a dictionary of models keyed by data, and free-form JSON
passed through untouched.

The rest is about types. Enums travel as their number or, when the enum type
says so, as their name, and the generated Rust enum carries helpers a page can
filter with. A calendar day becomes the shared crate's `Date` and an instant
becomes ISO-8601 text the browser shows in its own time zone. `decimal`
becomes `f64` by default; one money value can be made exact with `[WireType]`
and a Rust type of the application's own, or every `decimal` at once through
the build program's type map, the one place the mapping for the whole
application is decided.

Reach for this file when you write or change a contract class, when a value
arrives in Rust as a type you did not expect, or when amounts must add up to
the cent. Blocks introduced by `// Pattern` show a technique no application in
this repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Declare the contract classes and enums the frontends read](#declare-the-contract-classes-and-enums-the-frontends-read)
- [Mark every contract class [WireRequired] and let value types speak for themselves](#mark-every-contract-class-wirerequired-and-let-value-types-speak-for-themselves)
- [Declare a request field the frontend always sends but the backend still validates](#declare-a-request-field-the-frontend-always-sends-but-the-backend-still-validates)
- [Copy a server-only model into its wire class](#copy-a-server-only-model-into-its-wire-class)
- [Rename a property on the wire and keep one off it](#rename-a-property-on-the-wire-and-keep-one-off-it)
- [Page any list with one generic page model](#page-any-list-with-one-generic-page-model)
- [Answer a dictionary of models](#answer-a-dictionary-of-models)
- [Pass free-form JSON through with JsonElement](#pass-free-form-json-through-with-jsonelement)
- [Send an enum as its number or as its name](#send-an-enum-as-its-number-or-as-its-name)
- [Filter a list with the generated enum helpers](#filter-a-list-with-the-generated-enum-helpers)
- [Send calendar dates and instants](#send-calendar-dates-and-instants)
- [Show the backend's dates and instants in the browser's terms](#show-the-backends-dates-and-instants-in-the-browsers-terms)
- [Change the .NET-to-Rust type mapping for the whole application in one place](#change-the-net-to-rust-type-mapping-for-the-whole-application-in-one-place)
- [Keep one amount exact with WireType and a money type of your own](#keep-one-amount-exact-with-wiretype-and-a-money-type-of-your-own)
- [Map every decimal of the application with RustTypeMap](#map-every-decimal-of-the-application-with-rusttypemap)

## Related blueprints

- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - the actions that take and answer these models
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - declaring controllers, calling the client, errors and validation
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the data libraries behind the wire classes
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program that holds the type map and writes the generated code
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - hub methods, which take and answer the same models
- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - hub messages and streams, which use the same models and mapping
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Contract classes

### Declare the contract classes and enums the frontends read

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts` (request classes the API validates)

**When you want this.** The backend's REST answers and hub messages should
arrive in the frontends as typed Rust models with non-optional fields, and
enums as Rust enums with helpers.

**The shape.** A plain class with `[WireRequired]` and get/set properties per
field; enums as ordinary C# enums with XML doc comments. The generator writes
`#[serde(rename_all = "camelCase")]` structs with snake_case fields; a
`DateOnly` becomes the platform's `dates::Date`; a `DateTimeOffset` becomes a
`String` (an ISO-8601 instant). Each enum gets `ALL`, `as_str()`, `value()`,
`from_value()` and `Display`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Contracts/Order.cs
/// <summary>One made-up order.</summary>
[WireRequired]
public sealed class Order
{
    /// <summary>The order number.</summary>
    public int Number { get; set; }

    /// <summary>Who ordered.</summary>
    public string Customer { get; set; }

    /// <summary>The order's value, in whole currency units.</summary>
    public int Total { get; set; }

    /// <summary>Where the order is on its way.</summary>
    public OrderStatus Status { get; set; }

    /// <summary>The day the order was placed.</summary>
    public DateOnly PlacedOn { get; set; }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Contracts/OrderStatus.cs
namespace ApplicationSplitter.Api.Contracts;

/// <summary>Where an order is on its way.</summary>
public enum OrderStatus
{
    /// <summary>Placed, not yet paid.</summary>
    Pending,

    /// <summary>Paid, waiting to be shipped.</summary>
    Paid,

    /// <summary>On its way to the customer.</summary>
    Shipped,

    /// <summary>Called off.</summary>
    Cancelled,
}
```

The generated `Order` (with `placed_on: Date`) and `AuditEntry` (with its
`DateTimeOffset` as `at: String`) are shown in "Send calendar dates and
instants".

**Watch for.**
- Nullable reference types are off in the project: never `?` on a string
  property.
- One type per file, in a `Contracts` folder.

**See also.** "Mark every contract class [WireRequired] and let value types
speak for themselves"; "Send an enum as its number or as its name";
AGENT-README.txt, CORE API REFERENCE: THE CONTRACT ATTRIBUTES and
BACKENDMAPPER API REFERENCE: TYPE MAPPING.

### Mark every contract class [WireRequired] and let value types speak for themselves

**Also seen in.** every class in `CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models`

**When you want this.** Writing the classes the frontend receives. A .NET
reference type says nothing about null, but the generated Rust must hold
either `T` or `Option<T>`; the mapper refuses a contract that leaves a
reference-type member undeclared.

**The shape.** `[WireRequired]` on the class covers every reference-type
member (each `string` becomes a Rust `String`, each list a `Vec`). Value
types need nothing: `decimal` is always present, `decimal?` becomes an
`Option`. Strings that may be "nothing" are sent as `""` and initialised to
`string.Empty`, so the promise holds. A class with no reference-type members
needs no attribute at all.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/Project.cs
/// <summary>A piece of work for a client, with computed totals.</summary>
[WireRequired]
public sealed class Project
{
    /// <summary>The project's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The client the project belongs to.</summary>
    public Guid ClientId { get; set; }

    /// <summary>The client's name.</summary>
    public string ClientName { get; set; } = string.Empty;

    /// <summary>The project's name, unique per client ignoring case.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>A description, or "".</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>The hourly rate in US dollars, or null for no rate.</summary>
    public decimal? HourlyRate { get; set; }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/DailyHours.cs
/// <summary>The hours of one day.</summary>
public sealed class DailyHours
{
    /// <summary>The day.</summary>
    public DateOnly Date { get; set; }

    /// <summary>All hours that day.</summary>
    public decimal Hours { get; set; }

    /// <summary>Billable hours that day.</summary>
    public decimal BillableHours { get; set; }
}
```

Collections default to an empty list, so a page of results is never null:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/TimeEntryPage.cs
/// <summary>One page of time entries, with totals over the whole filtered set.</summary>
[WireRequired]
public sealed class TimeEntryPage
{
    /// <summary>The entries on this page, newest work date first.</summary>
    public IReadOnlyList<TimeEntry> Items { get; set; } = [];
```

**Watch for.**
- `[WireRequired]` is a promise the backend must keep. A required string that
  arrives as null makes the frontend report that the server sent an answer
  the page could not read (AGENT-README, COMMON PITFALLS). Either never send
  null, as WorkSite does with `""`, or mark the member `[WireOptional]`.
- `DateOnly` maps to the shared crate's `Date` type by default (see "Change
  the .NET-to-Rust type mapping for the whole application in one place").
- Property names go over the wire in camelCase, always; do not change the
  serializer's naming policy.

**See also.** "Declare the contract classes and enums the frontends read";
"Rename a property on the wire and keep one off it"; AGENT-README.txt,
[WireRequired] / [WireOptional] and THE PLATFORM RULES (JSON).

### Declare a request field the frontend always sends but the backend still validates

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/ProjectRequest.cs`

**When you want this.** A request body whose value-type fields are required
in the form, but where a missing value should get the backend's own
validation message instead of a model-binding error. And a PUT body where an
absent field means "leave it as it is".

**The shape.** The property is a nullable value type, so the backend accepts
null and can answer it with its own message. `[WireRequired]` placed
DIRECTLY on such a property tells the generator that the frontend always
sends it, so the Rust field is not an `Option`. A nullable value type
WITHOUT the attribute stays optional in Rust - used here for PUT-only
fields.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/TimeEntryRequest.cs
/// <summary>The body of <c>POST /api/time-entries</c> and <c>PUT /api/time-entries/{id}</c>.</summary>
[WireRequired]
public sealed class TimeEntryRequest
{
    /// <summary>The project the hours were worked on.</summary>
    [WireRequired]
    public Guid? ProjectId { get; set; }

    /// <summary>The day the work was done, at most one day in the future.</summary>
    [WireRequired]
    public DateOnly? WorkDate { get; set; }

    /// <summary>The hours worked: more than 0, at most 24, two decimals at most.</summary>
    [WireRequired]
    public decimal? Hours { get; set; }

    /// <summary>What was done, at most 500 characters; may be empty.</summary>
    public string Description { get; set; }

    /// <summary>Whether the hours are billable; when absent, the project's default on POST and unchanged on PUT.</summary>
    [WireRequired]
    public bool? IsBillable { get; set; }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/ClientRequest.cs
    /// <summary>PUT only: whether the client is archived; left unchanged when absent.</summary>
    public bool? IsArchived { get; set; }
```

**Watch for.**
- The special meaning applies only when `[WireRequired]` is on the property
  (or parameter) itself; on the class it does not have that effect
  (AGENT-README, [WireRequired] / [WireOptional]).
- The `string` members of a request are covered by the class attribute; the
  doc comments say which may be empty.
- The request classes describe the rules in their doc comments (lengths,
  ranges); the checks themselves are in the API project.

**See also.** "Check an always-sent request value on the backend with your
own message" in BLUEPRINTS-BackendContractAndClient.md (the checks); "Keep a
value unchanged when a PUT leaves it out" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the PUT-only field).

### Copy a server-only model into its wire class

**When you want this.** The data library's `User` holds the password hash and
other server-only fields; the API must answer with only the public ones.

**The shape.** The wire class (`UserResponse`) lives in WorkSite.Core with
`[WireRequired]`; a static mapper in the API project copies the public fields.
Every action that answers a user calls the one mapper.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/UserResponses.cs
/// <summary>Builds the user body the API answers with.</summary>
public static class UserResponses
{
    /// <summary>Copies the public fields of a user.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The response body.</returns>
    public static UserResponse From(User user) => new()
    {
        Id = user.Id,
        Username = user.Username,
        Email = user.Email,
        FirstName = user.FirstName,
        LastName = user.LastName,
        CreatedAt = user.CreatedAt,
    };
}
```

**Watch for.** Anything that crosses the wire is in WorkSite.Core; the server-
only model stays in the data library. A controller that returned the data
library's `User` directly would put the password hash on the wire.

### Rename a property on the wire and keep one off it

**When you want this.** A JSON name that must differ from the C# name (a short
name an outside system already uses), and a property the backend needs that
must never be sent (the owner's id).

**The shape.** `[JsonPropertyName]` and `[JsonIgnore]` are honoured by the
serializer and by the mapper alike (THE PLATFORM RULES, JSON): the generated
field keeps its snake_case Rust name with a serde `rename`, and the ignored
property is not generated at all.

**Code.**

```csharp
// Pattern
/// <summary>The supplier's receipt number, when there is one. Sent as <c>receiptNo</c>.</summary>
[JsonPropertyName("receiptNo")]
[WireOptional]
public string ReceiptNumber { get; set; }

// ...

/// <summary>The user it belongs to. Never sent.</summary>
[JsonIgnore]
public Guid OwnerId { get; set; }
```

What the generator writes:

```rust
// Pattern
    #[serde(rename = "receiptNo")]
    #[serde(default)]
    pub receipt_number: Option<String>,
```

**Watch for.** Do not change the serializer's naming policy instead; renames
are per property. `[JsonIgnore]` keeps the value off every answer, so a value
the frontend should send but never receive needs a request class of its own.

**See also.** "Copy a server-only model into its wire class" (keeping
server-only values off the wire with a separate class instead).

## Collections, generic and free-form models

### Page any list with one generic page model

**When you want this.** Several lists are paged the same way (expenses,
invoices, audit lines). One generic contract class saves a page class per item
type.

**The shape.** `Page<T>` lives in the contract library with `[WireRequired]`.
A closed form used by an action (`Page<Expense>`) becomes a generated struct of
its own, named `PageOfExpense` (BACKENDMAPPER API REFERENCE: MAPPING). The open
generic is never generated.

**Code.**

```csharp
// Pattern
/// <summary>
/// One page of any list, with the size of the whole list. A closed form of it (<c>Page&lt;Expense&gt;</c>)
/// is generated as a struct of its own (<c>PageOfExpense</c>).
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
[WireRequired]
public sealed class Page<T>
{
    /// <summary>The items on this page.</summary>
    public IReadOnlyList<T> Items { get; set; } = [];

    /// <summary>The 1-based page number.</summary>
    public int Number { get; set; }

    /// <summary>The most items a page holds.</summary>
    public int Size { get; set; }

    /// <summary>How many items the whole list holds.</summary>
    public int TotalCount { get; set; }
}
```

What the generator writes for `Page<Expense>` in `src/generated/models.rs`:

```rust
// Pattern
pub struct PageOfExpense {
    pub items: Vec<Expense>,
    pub number: i32,
    pub size: i32,
    pub total_count: i32,
}
```

```rust
// Pattern
/// How many pages the list has (at least 1).
pub fn page_count(page: &PageOfExpense) -> i32 {
    if page.size <= 0 { 1 } else { ((page.total_count + page.size - 1) / page.size).max(1) }
}
```

**Watch for.** Two different .NET types that would get the same generated name
are a mapping problem. The generated struct has no `Default` here, because
`Expense` holds a type without one (see "Keep one amount exact with WireType
and a money type of your own"); a page of a type that derives `Default` gets
one.

**See also.** "Read a filter class from the query string" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the action that answers
`Page<Expense>`); "Mark every contract class [WireRequired] and let value
types speak for themselves" (WorkSite's `TimeEntryPage`, a page class for one
item type).

### Answer a dictionary of models

**Also seen in.** `CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/backend/ControlGallery.Api/Contracts/FormContracts.cs` (a dictionary of strings)

**When you want this.** Totals per key (per category, per client) where the
keys are data, not fields.

**The shape.** `Dictionary<string, CategoryTotal>` becomes
`BTreeMap<String, CategoryTotal>`; the values need no `[WireRequired]` (they
are always present).

**Code.**

```csharp
// Pattern
/// <summary>The signed-in user's expenses added up, per category.</summary>
[WireRequired]
public sealed class ExpenseTotals
{
    /// <summary>Every category that has an expense, by name.</summary>
    public Dictionary<string, CategoryTotal> ByCategory { get; set; } = new();

    /// <summary>Every amount added up.</summary>
    [WireType("Money", Import = "crate::money::Money")]
    public decimal Total { get; set; }
}
```

What the generator writes:

```rust
// Pattern
pub struct ExpenseTotals {
    pub by_category: BTreeMap<String, CategoryTotal>,
    pub total: Money,
}
```

**Watch for.** Only string keys are supported; the map's order is the key
order, not the backend's insertion order.

**See also.** "Declare the success answer with a Task or ValueTask return
type" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the action that
builds `ExpenseTotals`).

### Pass free-form JSON through with JsonElement

**When you want this.** A part of an item whose shape the backend does not own
(details a user's bookkeeping attaches: a cost code, a count), stored and
returned as it came.

**The shape.** `System.Text.Json.JsonElement` maps to `serde_json::Value`;
`JsonElement?` to `Option<serde_json::Value>`. The backend checks only what it
must (an object), clones the element it keeps, and always answers a defined
value (a default `JsonElement` cannot be written).

**Code.**

```csharp
// Pattern
/// <summary>Free-form details the user's own bookkeeping adds (a JSON object, passed through as it is).</summary>
public JsonElement Details { get; set; }
```

```csharp
// Pattern
    if (request.Details is { ValueKind: not JsonValueKind.Object and not JsonValueKind.Null })
    {
        errors.Add("details", "The details must be a JSON object.");
    }
    // ...
        Details = request.Details is { ValueKind: JsonValueKind.Object } details
            ? details.Clone()
            : JsonDocument.Parse("{}").RootElement.Clone(),
```

```rust
// Pattern
/// The body of `POST /api/expenses` for a receipt the user typed in. The details are free-form
/// JSON the backend keeps as they are.
pub fn new_expense(project_id: &str, spent_on: Date, category: &str, description: &str, amount: Money,
    receipt_number: Option<&str>, cost_code: Option<&str>) -> ExpenseRequest {
    ExpenseRequest {
        project_id: project_id.to_string(),
        spent_on,
        category: category.to_string(),
        description: description.to_string(),
        amount,
        receipt_number: receipt_number.map(str::to_string),
        details: cost_code.map(|code| json!({ "costCode": code })),
    }
}

/// The cost code a user's bookkeeping put in an expense's details, if any.
pub fn cost_code(expense: &Expense) -> Option<&str> {
    expense.details.get("costCode").and_then(|value| value.as_str())
}
```

**Watch for.** Nothing checks the inside of the value on either side; keep it
to data the application only carries. The element must be `Clone()`d to
outlive the request body it was read from. The frontend's Cargo.toml must name
`serde_json` (every platform frontend does).

**See also.** "Create an item with the generic ProducesResponseType and an
Async action name" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the
whole create action around the check).

## Enums

### Send an enum as its number or as its name

**Also seen in.** `CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Contracts` (`AuditSeverity`, `OrderStatus`, `CustomerTier`, sent as numbers)

**When you want this.** A model carries a fixed set of values and the page
switches on them.

**The shape.** By platform rule an enum travels as its number, unless the
enum TYPE carries `[JsonConverter(typeof(JsonStringEnumConverter))]`; then it
travels as the member's name. The generator sees which and writes a Rust enum
either way, with `ALL`, `as_str()`, `value()`, `from_value()` and `Display`.
For a number enum it writes its own `Serialize`/`Deserialize` that read and
write the number; for a text enum serde's derive uses the names.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/ChangeKind.cs
/// <summary>What happened to the thing a data-changed notice is about.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ChangeKind
{
    /// <summary>It was created.</summary>
    Created,

    /// <summary>It was changed.</summary>
    Updated,

    /// <summary>It was deleted.</summary>
    Deleted,
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Hubs/NotificationKind.cs
/// <summary>How a notification is shown. Sent as its number.</summary>
public enum NotificationKind
{
    /// <summary>For information.</summary>
    Info = 0,

    /// <summary>Good news.</summary>
    Success = 1,

    /// <summary>Something to look at.</summary>
    Warning = 2,
}
```

Generated: the text enum derives serde; the number enum gets its own impls:

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/models.rs
/// `WorkSite.Core.Hubs.ChangeKind`
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash, Serialize, Deserialize)]
pub enum ChangeKind {
    #[default]
    Created,
    Updated,
    Deleted,
}
// ...
/// `WorkSite.Core.Hubs.NotificationKind`
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub enum NotificationKind {
    #[default]
    Info,
    Success,
    Warning,
}
// ...
impl Serialize for NotificationKind {
    fn serialize<S: serde::Serializer>(&self, serializer: S) -> Result<S::Ok, S::Error> {
        serializer.serialize_i64(self.value())
    }
}

impl<'de> Deserialize<'de> for NotificationKind {
    fn deserialize<D: serde::Deserializer<'de>>(deserializer: D) -> Result<NotificationKind, D::Error> {
        let value = i64::deserialize(deserializer)?;
        NotificationKind::from_value(value)
            .ok_or_else(|| serde::de::Error::custom(format!("{value} is not a NotificationKind")))
    }
}
```

A page compares members, counts them and shows their names:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/audit.rs
fn severity_tone(severity: AuditSeverity) -> Tone {
    match severity {
        AuditSeverity::Info => Tone::Grey,
        AuditSeverity::Warning => Tone::Amber,
        AuditSeverity::Critical => Tone::Red,
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/audit.rs
            match &*entries.read() {
                Some(Ok(list)) => {
                    let count = |s: AuditSeverity| list.iter().filter(|e| e.severity == s).count();
                    let wanted = severity();
                    let shown: Vec<_> = list.iter().filter(|e| wanted.is_empty() || e.severity.as_str() == wanted).cloned().collect();
```

**Watch for.**
- Never register `JsonStringEnumConverter` globally in Program.cs: the mapper
  cannot see it and the generated code would read numbers the backend no
  longer sends (AGENT-README, COMMON PITFALLS). Put the attribute on the enum
  type.
- Give a number-sent enum explicit values, as `NotificationKind` does, so
  reordering members never changes the wire.
- A report's grouping goes back to the frontend as a lower-case string
  (`ReportSummary.GroupBy`), built in the repository with
  `query.GroupBy.ToString().ToLowerInvariant()`: a third option when the
  wire wants a plain string.

**See also.** "Filter a list with the generated enum helpers"; "Accept an
enum as optional text in the query string" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md; AGENT-README.txt, THE
PLATFORM RULES (JSON).

### Filter a list with the generated enum helpers

**Also seen in.** `CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/customers.rs` (tier tabs)

**When you want this.** A page offers "All" plus one filter per value of an
enum the backend declares, with counts, or a select listing those values.

**The shape.** The generated enum carries `ALL` (every value in declaration
order), `Display` / `as_str()` (the value's name) and comparison. Filters hold
an `Option<Enum>` (None = all) and are built from `std::iter::once(None)`
chained with `ALL`; a select's value is the `as_str()` text, compared back with
`e.severity.as_str() == wanted`. The pressed filter carries `aria-pressed`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs
                    let count_of = |s: Option<OrderStatus>| list.iter().filter(|o| s.is_none_or(|s| o.status == s)).count();
                    let filters: Vec<(Option<OrderStatus>, String, usize)> = std::iter::once(None)
                        .chain(OrderStatus::ALL.iter().copied().map(Some))
                        .map(|s| (s, s.map(|s| s.to_string()).unwrap_or_else(|| "All".to_string()), count_of(s)))
                        .collect();
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs
                            div { class: "flex flex-wrap gap-2", role: "group", "aria-label": "Filter by status",
                                for (value, label, count) in filters {
                                    button {
                                        key: "{label}",
                                        r#type: "button",
                                        class: if status() == value { FILTER_ON } else { FILTER },
                                        "aria-pressed": if status() == value { "true" } else { "false" },
                                        onclick: move |_| status.set(value),
                                        "{label}"
                                        span { class: if status() == value { "rounded-full bg-white/20 px-1.5 text-xs tabular-nums" } else { "rounded-full bg-gray-100 px-1.5 text-xs text-gray-700 tabular-nums" },
                                            "{count}"
                                        }
                                    }
                                }
                            }
```

The select form, with the empty value for "All":

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/audit.rs
                                    select { id: "severity", class: "{SELECT} w-40", value: "{severity}", onchange: move |e| severity.set(e.value()),
                                        option { value: "", "All" }
                                        for s in AuditSeverity::ALL {
                                            option { key: "{s}", value: "{s}", "{s}" }
                                        }
                                    }
```

**See also.** "Send an enum as its number or as its name" (what the
generator writes for an enum).

## Dates and instants

### Send calendar dates and instants

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Models/TimeEntry.cs` (`DateOnly WorkDate`, `DateTime CreatedAt`)

**When you want this.** A model has a day (an order date) and a moment (when
something happened).

**The shape.** `DateOnly` maps to the shared crate's `Date` (JSON
`yyyy-MM-dd`), with calendar helpers. `DateTime` and `DateTimeOffset` map to
`String` (ISO 8601); the page formats an instant in the browser's zone with
`browser::local_time`, which gives "14:05".

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Contracts/AuditEntry.cs
/// <summary>One made-up line of the admin application's audit log.</summary>
[WireRequired]
public sealed class AuditEntry
{
    /// <summary>The entry's number.</summary>
    public int Id { get; set; }

    /// <summary>When it happened.</summary>
    public DateTimeOffset At { get; set; }

    /// <summary>Who did it: a person's name, or "System".</summary>
    public string Actor { get; set; }

    /// <summary>What was done, such as "Changed the session timeout".</summary>
    public string Action { get; set; }

    /// <summary>What it was done to, such as an account's e-mail address.</summary>
    public string Target { get; set; }

    /// <summary>How much attention the entry deserves.</summary>
    public AuditSeverity Severity { get; set; }
}
```

Generated:

```rust
// Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/generated/models.rs
/// `ApplicationSplitter.Api.Contracts.AuditEntry`
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AuditEntry {
    pub id: i32,
    pub at: String,
    pub actor: String,
    pub action: String,
    pub target: String,
    pub severity: AuditSeverity,
}
// ...
/// `ApplicationSplitter.Api.Contracts.Order`
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Order {
    pub number: i32,
    pub customer: String,
    pub total: i32,
    pub status: OrderStatus,
    pub placed_on: Date,
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/audit.rs
                                        for e in shown.iter() {
                                            tr { key: "{e.id}", class: "hover:bg-white/[0.03]",
                                                td { class: "{TD} font-mono text-xs text-zinc-400", "{browser::local_time(&e.at)}" }
                                                td { class: "{TD} font-medium text-zinc-100", "{e.actor}" }
                                                td { class: TD, "{e.action}" }
                                                td { class: "{TD} text-zinc-400", "{e.target}" }
                                                td { class: TD, Badge { label: e.severity.to_string(), tone: severity_tone(e.severity) } }
```

**Watch for.**
- `decimal` maps to `f64`, which is not exact; WorkSite's hours and rates are
  `f64` in Rust. For money that must stay exact, map `decimal` to a type of
  your own (see "Keep one amount exact with WireType and a money type of your
  own" and "Map every decimal of the application with RustTypeMap").
- `TimeSpan`, `TimeOnly`, `Uri` and `char` also map to `String`; no sample
  uses them in a contract.

**See also.** "Show the backend's dates and instants in the browser's terms";
"Take the browser's local date as an optional query value" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md.

### Show the backend's dates and instants in the browser's terms

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/project_feed.rs` (`browser::local_time`)

**When you want this.** The backend sends calendar days (`DateOnly`) and
moments (`DateTimeOffset`); the page should show a day in a readable form, a
moment in the visitor's own time zone, and use today's date for defaults.

**The shape.** A `DateOnly` arrives as the platform's `dates::Date`, which has
`format_medium()`, `add_days()`, `to_iso()`, `year` and `month`. A
`DateTimeOffset` arrives as an ISO-8601 string: `browser::local_time(&s)` gives
"14:05" in the local zone. `browser::today()` is the local calendar date and
`dates::month_name` names a month.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/audit.rs
                                                td { class: "{TD} font-mono text-xs text-zinc-400", "{browser::local_time(&e.at)}" }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/overview.rs
    let today = browser::today();
    let description = format!("How {} {} is going so far.", month_name(today.month), today.year);
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/new_quote.rs
    let mut valid_until = use_signal(|| browser::today().add_days(30).to_iso());
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs
            td { class: TD, "{order.placed_on.format_medium()}" }
```

**Watch for.**
- `to_iso()` is the form an `input { r#type: "date" }` takes as its value.
- The imports are `codebrix_webplatform::browser` and
  `codebrix_webplatform::dates::month_name`.

**See also.** "Send calendar dates and instants" (the mapping);
AGENT-README.txt, the `codebrix_webplatform::browser` and `dates` entries.

## Numbers and the type map

### Change the .NET-to-Rust type mapping for the whole application in one place

**When you want this.** A .NET type crossing the wire should arrive in Rust
as a type of your own (a money type for `decimal`, say) rather than the
platform's default. The mapping is applied when the client code is generated,
so it belongs to the build program, not to the frontend.

**The shape.** `CreateTypeMap` returns a `RustTypeMap`; the default
constructor gives the platform's defaults (`DateOnly` becomes the shared
crate's `Date`, for example). Adding `Map<T>(new RustType(...))` calls there
changes every generated model, function and hub message at once. The same
method feeds the options and the test that maps the real backend, so both see
the same mapping.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/WorkSiteFrontend.cs
    /// <summary>
    /// The .NET-to-Rust type mapping WorkSite generates its client code with. It is the
    /// platform's default mapping; this is the place to change it for the whole application, for
    /// example <c>types.Map&lt;decimal&gt;(new RustType("Money") { Import = "crate::money::Money" })</c>.
    /// </summary>
    /// <returns>The mapping.</returns>
    public static RustTypeMap CreateTypeMap() => new RustTypeMap();
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
    [Fact]
    public void CreateTypeMap_is_the_platforms_default_mapping()
    {
        //Act
        var found = WorkSiteFrontend.CreateTypeMap().TryGet("System.DateOnly", out var date);

        //Assert
        found.Should().BeTrue();
        date.Name.Should().Be("Date");
    }
```

**Watch for.** After changing the mapping, run `generate` and fix what the
Rust compiler reports in the pages: that is how a contract change reaches the
frontend (MAINTAINER-README, THE CONTRACT).

**See also.** "Map every decimal of the application with RustTypeMap" (the
change this comment names, made); "Keep one amount exact with WireType and a
money type of your own" (one value instead of every one); AGENT-README.txt,
BACKENDMAPPER API REFERENCE: TYPE MAPPING (`RustType` has `Name`, `Import`,
`With` for a serde module, and `IsCopy`).

### Keep one amount exact with WireType and a money type of your own

**When you want this.** Amounts the frontend adds up or compares (expense
totals, invoice lines). `decimal` becomes `f64` by default, where 0.1 + 0.2 is
not 0.3.

**The shape.** `[WireType("Money", Import = "crate::money::Money")]` on each
money property overrides the Rust type for that value only. The frontend
provides `crate::money::Money` with serde's `Serialize` and `Deserialize`,
`Clone`, `Debug` and `PartialEq` (THE decimal CAVEAT). The wire format does not
change: the backend still writes a JSON number.

**Code.**

```csharp
// Pattern
/// <summary>The amount, exact to the cent. The frontend holds it in its own exact type.</summary>
[WireType("Money", Import = "crate::money::Money")]
public decimal Amount { get; set; }
```

```rust
// Pattern
/// An amount of money, in cents.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub struct Money {
    cents: i64,
}

impl Serialize for Money {
    fn serialize<S: Serializer>(&self, serializer: S) -> Result<S::Ok, S::Error> {
        // The shortest number that reads back as the same f64: 12.34 for 1234 cents.
        serializer.serialize_f64(self.cents as f64 / 100.0)
    }
}

impl<'de> Deserialize<'de> for Money {
    fn deserialize<D: Deserializer<'de>>(deserializer: D) -> Result<Money, D::Error> {
        let value = f64::deserialize(deserializer)?;
        if !value.is_finite() || value.abs() > 9.0e13 {
            return Err(serde::de::Error::custom("an amount of money out of range"));
        }
        Ok(Money { cents: (value * 100.0).round() as i64 })
    }
}
```

What the generator writes in models.rs: the import once, and the type on each
marked value:

```rust
// Pattern
use crate::money::Money;
// ...
pub struct CategoryTotal {
    pub count: i32,
    pub amount: Money,
}
```

```rust
// Pattern
#[test]
fn amounts_to_the_cent_read_and_write_exactly() {
    let money: Money = serde_json::from_str("12.34").unwrap();
    assert_eq!(money.cents(), 1234);
    assert_eq!(serde_json::to_string(&money).unwrap(), "12.34");
    let tenth: Money = serde_json::from_str("0.1").unwrap();
    let fifth: Money = serde_json::from_str("0.2").unwrap();
    assert_eq!(tenth + fifth, Money::from_cents(30));
    assert_eq!(serde_json::to_string(&(tenth + fifth)).unwrap(), "0.3");
}
```

**Watch for.** The JSON number is read through `f64` and rounded to cents:
exact for every amount to the cent, which is why the backend refuses a third
decimal (`decimal.Round(amount, 2) != amount`). A struct that holds a type
without `Default` gets no `Default` derive (`Expense`, `ExpenseRequest`,
`ExpenseTotals` here), so those are built field by field, not with
`..Default::default()`. A type used in a route or query value also needs
`ToString`.

**See also.** "Map every decimal of the application with RustTypeMap" (every
`decimal` at once); "Send calendar dates and instants" (the default mapping
of `decimal` to `f64`).

### Map every decimal of the application with RustTypeMap

**When you want this.** Every `decimal` in the contract is money (rates,
amounts, totals) and you want them all exact, without marking each property.

**The shape.** The build program's type map is the one place. WorkSite's
build program already returns it from one method, `CreateTypeMap`, whose
comment names this very change (see "Change the .NET-to-Rust type mapping
for the whole application in one place"). Adding
`types.Map<decimal>(new RustType("Money") { Import = "crate::money::Money" })`
there turns every `decimal` of the contract into the frontend's own `Money`.

**Code.** The change, as a build-program test makes it and reads back what the
generator writes:

```csharp
// Pattern
[Fact]
public void RustTypeMap_maps_every_decimal_of_the_application_to_one_type()
{
    //Arrange
    var types = WorkSiteFrontend.CreateTypeMap();
    types.Map<decimal>(new RustType("Money") { Import = "crate::money::Money" });

    //Act
    var models = Generated(MapBackend(types), "models.rs");

    //Assert
    models.Should().Contain("use crate::money::Money;")
        .And.Contain("pub struct TimeEntry {")
        .And.Contain("    pub hours: Money,")
        .And.Contain("    pub hourly_rate: Option<Money>,");
    models.Should().NotContain(": f64,");
}
```

**Watch for.** It is all or nothing: hours (`decimal` too) become `Money` as
well, and every frontend line that does `f64` arithmetic on them stops
compiling. When only some decimals are money, keep the default map and mark
the money values with `[WireType]` instead (see "Keep one amount exact with
WireType and a money type of your own"). Nullable decimals become
`Option<Money>`. `RustType.With` names a serde `with` module when the type
cannot implement `Serialize` / `Deserialize` itself; `IsCopy` makes generated
functions take it by value.
