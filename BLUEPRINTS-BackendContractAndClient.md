# CodeBrix.WebPlatform Blueprints: The backend contract and the generated client

These recipes cover the REST contract between an application's ASP.NET Core
backend and its Rust frontends, from both ends. On the backend: writing a
controller whose attributes say everything BackendMapper needs - method and
route, who may call it, what it answers on success - declaring the request
marker once for the whole backend, keeping a health probe out of the client,
and keeping one API for several frontend applications. Between the two: a
build-program test that pins what the generator writes. In the frontend:
gathering the generated functions and models under one `api` module, adding
the application's own helpers to generated types with traits, and calling the
client from a page - a list with a skeleton and a retry, an answer put back in
its place in a list, public settings read before sign-in, and a session
renewed before a long form is sent.

The middle of the file is about what happens when the backend says no. Every
error is the platform's standard problem body: a base controller that turns
`ApiProblems` into results, an error code of the application's own, 409
conflicts that survive a race with the database's unique index, 403 from a
policy and from one refused item, and on the frontend side a not-found delete
treated as done and the transport's own cause kept for the developer's log.
The validation recipes collect every message per field on the backend, check
an always-sent value with the backend's own wording, mirror the same rules in
pure Rust functions, and show the server's messages beside the right input.
The last section covers file downloads from the page's side: links built from
the generated `_url` functions, a session made fresh before the browser
follows one, generated documents in a controller of their own, and errors
answered before the first byte of a file.

Reach for this file when you add a controller or an action, when a call from
the frontend has to handle the backend's answers, or when a form needs
validation on both sides. For the catalogue of every kind of action,
parameter, answer and model the generator understands, go to the two
EndpointKinds files. Blocks introduced by `// Pattern` show a technique no
application in this repository demonstrates; they are illustrative and name no
source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Write a controller that BackendMapper can read](#write-a-controller-that-backendmapper-can-read)
- [Declare the request marker once, in WireDeclarations.cs](#declare-the-request-marker-once-in-wiredeclarationscs)
- [Write create, update and delete actions with their standard answers](#write-create-update-and-delete-actions-with-their-standard-answers)
- [Write an anonymous REST controller over in-memory data](#write-an-anonymous-rest-controller-over-in-memory-data)
- [Leave a health probe out of the generated client with [WireIgnore]](#leave-a-health-probe-out-of-the-generated-client-with-wireignore)
- [Keep one API for every application and say which application each part serves](#keep-one-api-for-every-application-and-say-which-application-each-part-serves)
- [Check what the generator writes for the contract in the build program's tests](#check-what-the-generator-writes-for-the-contract-in-the-build-programs-tests)
- [Gather the generated client under one api module](#gather-the-generated-client-under-one-api-module)
- [Add the application's own helpers to generated contract types with traits](#add-the-applications-own-helpers-to-generated-contract-types-with-traits)
- [Load a list from the generated client with a skeleton, an error panel and a retry](#load-a-list-from-the-generated-client-with-a-skeleton-an-error-panel-and-a-retry)
- [Read public settings from the backend before the user signs in](#read-public-settings-from-the-backend-before-the-user-signs-in)
- [Call a state-changing action and put the answer in its place in the list](#call-a-state-changing-action-and-put-the-answer-in-its-place-in-the-list)
- [Renew the session before sending a long form](#renew-the-session-before-sending-a-long-form)
- [Share problem results and the signed-in user's id in a base controller](#share-problem-results-and-the-signed-in-users-id-in-a-base-controller)
- [Add an error code of the application's own](#add-an-error-code-of-the-applications-own)
- [Answer 409 conflict when a unique value is taken, the race included](#answer-409-conflict-when-a-unique-value-is-taken-the-race-included)
- [Check a unique value against everyone but the current user](#check-a-unique-value-against-everyone-but-the-current-user)
- [Refuse a user with a policy, and refuse one item with ApiProblems.Forbidden](#refuse-a-user-with-a-policy-and-refuse-one-item-with-apiproblemsforbidden)
- [Treat a not-found answer to a delete as already deleted](#treat-a-not-found-answer-to-a-delete-as-already-deleted)
- [Keep the transport's cause for the developer when a call fails](#keep-the-transports-cause-for-the-developer-when-a-call-fails)
- [Validate a request body field by field and answer 400 validation_failed](#validate-a-request-body-field-by-field-and-answer-400-validation_failed)
- [Check an always-sent request value on the backend with your own message](#check-an-always-sent-request-value-on-the-backend-with-your-own-message)
- [Refuse a reference to an archived parent but allow corrections](#refuse-a-reference-to-an-archived-parent-but-allow-corrections)
- [Check a form post against the limits the content declares, and keep nothing](#check-a-form-post-against-the-limits-the-content-declares-and-keep-nothing)
- [Mirror the contract's validation rules in pure functions](#mirror-the-contracts-validation-rules-in-pure-functions)
- [Check a form locally, then show the server's errors field by field](#check-a-form-locally-then-show-the-servers-errors-field-by-field)
- [Build a download link for a file action from the generated URL function](#build-a-download-link-for-a-file-action-from-the-generated-url-function)
- [Download a file from the backend after making sure the session is fresh](#download-a-file-from-the-backend-after-making-sure-the-session-is-fresh)
- [Generate a file on the backend as a declared [WireFile] download](#generate-a-file-on-the-backend-as-a-declared-wirefile-download)
- [Put the generated documents in a controller of their own under the same route](#put-the-generated-documents-in-a-controller-of-their-own-under-the-same-route)
- [Answer a bad request with the error body, never with a half-made file](#answer-a-bad-request-with-the-error-body-never-with-a-half-made-file)
- [Build every download link from the generated _url functions](#build-every-download-link-from-the-generated-_url-functions)
- [Offer each download as a button that refreshes the session first](#offer-each-download-as-a-button-that-refreshes-the-session-first)

## Related blueprints

- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - every kind of action, query and route value, success answer and file answer, end to end
- [BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md) - the contract classes, enums, dates and numbers, and how each .NET type arrives in Rust
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - sessions, the request marker check and authorization behind the calls here
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - hubs and their generated client, the other way data reaches the frontend
- [BLUEPRINTS-FilesAndFileSources.md](BLUEPRINTS-FilesAndFileSources.md) - file sources served without a controller of their own
- [BLUEPRINTS-BackendGeneratedDocuments.md](BLUEPRINTS-BackendGeneratedDocuments.md) - the PDF, zip, Excel and CSV builders behind the download actions
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the signals and resources the calling recipes feed
- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - the form fields and alerts that show validation messages
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Declaring the contract on the backend

### Write a controller that BackendMapper can read

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ProjectsController.cs`,
`Controllers/TimeEntriesController.cs`, `Controllers/DashboardController.cs`

**When you want this.** Any REST endpoint the frontend calls. BackendMapper
writes the frontend's client from the compiled backend's metadata, so every
action must say, in attributes, its method and route, who may call it and what
it answers on success.

**The shape.** `[ApiController]`, `[Authorize]` (or `[AllowAnonymous]`) and
`[Route("api/...")]` on the controller; one HTTP method attribute with its
route template on each action; `[ProducesResponseType(typeof(T), status)]`
for the success answer of an action that returns `IActionResult`. Route values
travel as route parameters, `[FromQuery]` values as optional query values,
and a `CancellationToken` parameter is skipped by the mapper. Every error
answer is the standard problem body, so it needs no declaration.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs
/// <summary>The signed-in user's clients.</summary>
[ApiController]
[Authorize]
[Route("api/clients")]
public sealed class ClientsController : WorkSiteControllerBase
{
    private const string NameTaken = "You already have a client with that name.";
    private const string HasProjects = "This client still has projects. Archive it instead.";

    private readonly IClientRepository _clients;
    private readonly ChangeNotifier _changes;

    /// <summary>Creates the controller.</summary>
    /// <param name="clients">The client store.</param>
    /// <param name="changes">Tells the user's other tabs about a change.</param>
    public ClientsController(IClientRepository clients, ChangeNotifier changes)
    {
        _clients = clients;
        _changes = changes;
    }

    /// <summary>Lists the clients, ordered by name.</summary>
    /// <param name="includeArchived">Whether archived clients are included (default false).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the clients.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<Client>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool? includeArchived, CancellationToken cancellationToken)
        => Ok(await _clients.ListAsync(CurrentUserId, includeArchived ?? false, cancellationToken));

    /// <summary>Reads one client.</summary>
    /// <param name="id">The client id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the client; 404.</returns>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(Client), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var client = await _clients.GetAsync(CurrentUserId, id, cancellationToken);
        return client == null ? ItemNotFound() : Ok(client);
    }
```

The generator turns each action into one async function in a module named
after the controller (build output, shown to show the result):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/api.rs
/// `WorkSite.Api.Controllers.ClientsController`
pub mod clients {
    use super::*;

    /// `GET /api/clients` (needs sign-in).
    pub async fn list(include_archived: Option<bool>) -> ApiResult<Vec<Client>> {
        // ...
    }

    pub async fn get(id: &str) -> ApiResult<Client> { /* ... */ }
    pub async fn create(request: &ClientRequest) -> ApiResult<Client> { /* ... */ }
    pub async fn update(id: &str, request: &ClientRequest) -> ApiResult<Client> { /* ... */ }
    pub async fn delete(id: &str) -> ApiResult<()> { /* ... */ }
}
```

**Watch for.**
- The `:guid` route constraint is dropped from the generated path; the id
  travels as `&str`.
- A `bool?` query parameter is optional (`Option<bool>`) in the generated
  function, and the action supplies the default (`includeArchived ?? false`).
- An action that returns `Task<IActionResult>` says nothing about its answer
  by itself: without `[ProducesResponseType]` the mapper reports a problem and
  the build fails, listing every gap.
- One success shape per action: 201 with a `Client`, or 204 with no body,
  never both.

**See also.** "Write create, update and delete actions with their standard
answers"; "Declare the answer by the return type with ActionResult" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the catalogue of every kind
of action, parameter and answer); AGENT-README.txt, DECLARING A REST ACTION
and THE PLATFORM RULES.

### Declare the request marker once, in WireDeclarations.cs

**Also seen in.** the `WireDeclarations.cs` of every other sample backend, such as `CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/WireDeclarations.cs` and `CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/WireDeclarations.cs`, where nothing needs sign-in

**When you want this.** Every platform backend. Every request that changes
state must carry `X-Requested-With` with the application's value; the
generated frontend code sends it and the Backend library's check demands it.
Declaring it once means the two can never drift apart.

**The shape.** One assembly attribute in a file of its own in the backend
project. BackendMapper reads it into the generated code; `UsePlatformBackend`
reads it back from the backend's assembly for its check. Nobody types the
value anywhere else.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/WireDeclarations.cs
using CodeBrix.WebPlatform.Core.Mapping;

//What WorkSite's backend declares about itself for the generated frontend code. The value is the
//one the platform backend (UsePlatformBackend) demands in X-Requested-With (it reads it back from here).
[assembly: WireRequestMarker("WorkSite")]
```

What the generator writes from it into the frontend (build output, shown to
show the result):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/mod.rs
/// The value the backend demands in `X-Requested-With` on every request that changes state
/// (its `[assembly: WireRequestMarker]`).
pub const REQUEST_MARKER: &str = "WorkSite";
```

A backend where everything is open to everyone declares one all the same.
SoundAndPicture's generated set-up call then passes only the marker to the
shared crate, because there is no session to renew (generated code, shown for
understanding):

```rust
// Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/generated/mod.rs
/// The value the backend demands in `X-Requested-With` on every request that changes state
/// (its `[assembly: WireRequestMarker]`).
pub const REQUEST_MARKER: &str = "SoundAndPicture";

/// Sets up the platform's REST and SignalR clients for this backend, in one call. Nothing of the
/// backend needs sign-in, so there is no session to renew. Call it once, on the application's
/// first render (for example in `use_hook`), before any request.
pub fn configure_platform() {
    codebrix_webplatform::configure(PlatformConfig {
        request_marker: Some(REQUEST_MARKER.to_string()),
        ..PlatformConfig::default()
    });
}
```

**Watch for.**
- The marker is required when anything of the backend needs sign-in, and the
  Backend library's X-Requested-With check needs one even when nothing does
  (or switch the check off with `RequireRequestMarker = false`). Without a
  declared marker, and with `RequireRequestMarker` left on,
  `UsePlatformBackend` throws at start-up.
- A valid value is visible ASCII with single spaces, at most 100 characters
  (`WireRequestMarkerAttribute.IsValidValue`).
- The SignalR negotiate call is a POST under `/api`, so it needs the header
  too; the one set-up call in the frontend (`configure_platform`) makes the
  SignalR client send it.

**See also.** "Declare the request marker even when nothing needs sign-in"
in BLUEPRINTS-SecurityAndAuth.md; "Start the frontend with one root
component that sets the platform up first" in
BLUEPRINTS-AppStructureAndStartup.md; AGENT-README.txt,
`[assembly: WireRequestMarker("value")]` under CORE API REFERENCE: THE
CONTRACT ATTRIBUTES, and THE ONE SET-UP CALL.

### Write create, update and delete actions with their standard answers

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ProjectsController.cs`,
`Controllers/TimeEntriesController.cs`

**When you want this.** A resource the user can create, change and delete,
where the frontend needs to tell "invalid", "not found", "already exists" and
"cannot delete, still in use" apart.

**The shape.** POST validates, creates, and answers 201 with a location and the
new record; PUT reads the existing record (404 if missing), validates, updates
and answers 200 with the record; DELETE answers 204, 404, or 409 when the
data library reports the record is still in use. A duplicate the database
refuses becomes a 409 `conflict` naming the field. After each successful
change, a notice goes to the user's other tabs.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs
    /// <summary>Creates a client.</summary>
    /// <param name="request">The client's values.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>201 with the client; 400; 409 when the name is taken.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(Client), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] ClientRequest request, CancellationToken cancellationToken)
    {
        var (input, errors) = Read(request, isArchived: false);
        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        try
        {
            var client = await _clients.CreateAsync(CurrentUserId, input, cancellationToken);
            await _changes.NotifyAsync(CurrentUserId, ChangedEntity.Client, ChangeKind.Created, client.Id);
            return Created($"/api/clients/{client.Id}", client);
        }
        catch (DuplicateValueException)
        {
            return ProblemResult(ApiProblems.Conflict(NameTaken, "name", NameTaken));
        }
    }

    /// <summary>Replaces a client's values.</summary>
    /// <param name="id">The client id.</param>
    /// <param name="request">The new values; <c>isArchived</c> is kept when absent.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the client; 400; 404; 409 when the name is taken.</returns>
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

        try
        {
            var client = await _clients.UpdateAsync(userId, id, input, cancellationToken);
            if (client == null)
            {
                return ItemNotFound();
            }

            await _changes.NotifyAsync(userId, ChangedEntity.Client, ChangeKind.Updated, client.Id);
            return Ok(client);
        }
        catch (DuplicateValueException)
        {
            return ProblemResult(ApiProblems.Conflict(NameTaken, "name", NameTaken));
        }
    }

    /// <summary>Deletes a client that has no projects.</summary>
    /// <param name="id">The client id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 404; 409 when the client still has projects.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var outcome = await _clients.DeleteAsync(CurrentUserId, id, cancellationToken);
        if (outcome == DeleteOutcome.Deleted)
        {
            await _changes.NotifyAsync(CurrentUserId, ChangedEntity.Client, ChangeKind.Deleted, id);
        }

        return outcome switch
        {
            DeleteOutcome.Deleted => NoContent(),
            DeleteOutcome.InUse => ProblemResult(ApiProblems.Conflict(HasProjects, "projects", HasProjects)),
            _ => ItemNotFound(),
        };
    }
```

**Watch for.**
- `ApiProblems.Conflict(title, field, message)` puts the message under the
  field name, so the frontend form can show it beside the right input.
- The change notice is sent only after the database change succeeded (see
  "Tell a user's other tabs that their data changed, from the REST
  controllers" in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md).
- `Created(...)` takes the address of the new record; the generated client
  reads only the body.

**See also.** "Create, replace and delete with 201, 200 and 204 answers" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the generated functions of
the same set); "Answer 409 conflict when a unique value is taken, the race
included".

### Write an anonymous REST controller over in-memory data

**When you want this.** A small API with no sign-in and no database - a
prototype, a demonstration - whose reads return lists and whose one write
changes a shared in-memory list safely.

**The shape.** An `[ApiController]` with `[AllowAnonymous]` and a
`[Route("api/<area>")]`; actions return `ActionResult<T>` (lists as
`IReadOnlyList<T>`). The shared list is a static field guarded by a lock;
reads return copies so callers never hold the live objects; the write finds
the item, returns `NotFound()` when it is missing and the changed copy
otherwise. The generator turns `[HttpPost("users/{id:int}/toggle")]` into
`admin::toggle(id: i32)`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Controllers/AdminController.cs
/// <summary>Made-up user accounts for the admin application. They live in memory and start anew with the backend.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/admin")]
public sealed class AdminController : ControllerBase
{
    private static readonly object Gate = new object();
```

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

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Controllers/AdminController.cs
    private static TeamMember Copy(TeamMember member)
        => new TeamMember { Id = member.Id, Name = member.Name, Email = member.Email, Role = member.Role, Enabled = member.Enabled };
```

The generated `admin::users()` and `admin::toggle(id: i32)` are shown in
"Declare the answer by the return type with ActionResult" and "Change state
with a POST that takes only a route value" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md.

**Watch for.**
- The data starts anew with the backend; the sample has no database by design.
- Even with no sign-in, the POST is a state-changing request and must carry
  the request marker - the generated client sends it.

**See also.** "Call a state-changing action and put the answer in its place
in the list" (the page that calls both actions).

### Leave a health probe out of the generated client with [WireIgnore]

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/tests/WorkSite.Api.Tests/Endpoints/PublicEndpointsTests.cs`
(the tests that call it)

**When you want this.** An endpoint exists for load balancers, container
health checks or a build program that waits for the backend, and the
frontend never calls it, so it should not appear in the generated client, and
it does not need a declared answer type.

**The shape.** `[WireIgnore]` on the controller. The action answers 200 with
the schema version when the database answers, and 503 when it does not,
logging the failure; a cancelled request is not caught. WorkSite's build
program `run` waits on it before it prints the site's address; the sample's
compose file health-checks the database container itself, not this probe.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/HealthController.cs
/// <summary>
/// Health check: whether the database answers, and its schema version. The build program's <c>run</c> waits on it before
/// it prints the site's address.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/health")]
[WireIgnore]
public sealed class HealthController : WorkSiteControllerBase
{
    private readonly SchemaVersionReader _schemaVersion;
    private readonly ILogger<HealthController> _logger;

    /// <summary>Creates the controller.</summary>
    /// <param name="schemaVersion">Reads the schema version.</param>
    /// <param name="logger">Where database failures are logged.</param>
    public HealthController(SchemaVersionReader schemaVersion, ILogger<HealthController> logger)
    {
        _schemaVersion = schemaVersion;
        _logger = logger;
    }

    /// <summary>Reports whether the database answers, and its schema version.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 <c>{ status: "ok", databaseVersion }</c>; 503 when the database does not answer.</returns>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        try
        {
            var version = await _schemaVersion.GetCurrentVersionAsync(cancellationToken);
            return Ok(new HealthResponse { Status = "ok", DatabaseVersion = version });
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogError(e, "The health check could not reach the database.");
            return StatusCode(503, new HealthResponse { Status = "unavailable", DatabaseVersion = 0 });
        }
    }
```

**Watch for.** `[AllowAnonymous]` is still needed: the probe calls without a
session, and the mapper's rule that every action says who may call it is the
application's rule too.

### Keep one API for every application and say which application each part serves

**When you want this.** Several applications call one backend, and you want
the backend to stay one API - one contract, one generated client - while a
reader can still tell which application each controller is for.

**The shape.** The backend names no application (the build program is the
only place the names exist), but its controllers and their documentation can
follow the cut: `api/sales` for the sales application, `api/admin` for the
admin one. The generated client is written into every application;
each calls only what it needs, and an application that also needs another's
part simply calls it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Controllers/SalesController.cs
/// <summary>Made-up sales data for the sales application.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/sales")]
public sealed class SalesController : ControllerBase
```

GraphicsDemo groups the services it registers by the application they serve:

```csharp
// From CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/backend/GraphicsDemo.Api/Program.cs
        // The models (GraphicsDemo.Assets): one library for the backend, which serves the model
        // files unchanged (the browser's glTF loader reads them) and writes the blobs of the two
        // models built in code on first use; each is read or written once and kept.
        builder.Services.AddSingleton<ModelLibrary>();
        // The environment panoramas (Radiance .hdr files, served unchanged).
        builder.Services.AddSingleton<EnvironmentLibrary>();
        // The fonts of the "animation" application (TrueType files, served unchanged).
        builder.Services.AddSingleton<FontLibrary>();
        // The pictures of the "animation" application (decoded on the backend, served as pixels).
        builder.Services.AddSingleton<PictureLibrary>();
        // The caption files of the "animation" application (SRT text, served unchanged).
        builder.Services.AddSingleton<CaptionLibrary>();
        // The SVG documents of the "animation" application (SVG text, served unchanged).
        builder.Services.AddSingleton<SvgDocumentLibrary>();
        // The Lottie animations of the "animation" application (Lottie JSON, served unchanged).
        builder.Services.AddSingleton<LottieLibrary>();
```

The animation application calls the graphics part of the API for its one 3D
scene - the client is the same in both, so nothing extra is needed:

```rust
// Adapted from CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/frontends/animation/src/main.rs
    // The "live-pickup" scene's 3D source: model files the graphics crate's glTF loader reads, and
    // the ground's blob (...; each file once).
    demo::live_pickup::fetch_scene_models().await?;
```

**Watch for.**
- Do not try to give each application its own generated client: the build
  writes the same code into every one (the generated module allows the
  unused items).
- "A developer who wants different backends makes separate platform
  applications" (the AGENT-README): splitting the frontends never splits the
  backend.
- Keep route prefixes and the application names apart in your head: an
  application at `/sales` and an API at `/api/sales` are unrelated to the
  platform; the matching names are a convention of the sample.

**See also.** "Write the same generated client into every frontend
application" in BLUEPRINTS-SplittingIntoSeveralApplications.md;
AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS.

## Generating the client and checking what it writes

### Check what the generator writes for the contract in the build program's tests

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs` (maps the real backend and checks its controllers and hubs)

**When you want this.** Contract changes (a route token, a generic model, a
`[WireType]`, a new hub message shape) should be pinned by a fast test that
needs no frontend build: what the mapper reads and what the generator writes.

**The shape.** The build program's test project references the backend, so
the compiled backend assembly sits beside the tests. `BackendMapper.Map` reads
it with the build program's own type map, and `RustClientGenerator.Generate`
returns the files as text; the test asserts on the `BackendMap` model and on
the generated text.

**Code.**

```csharp
// Pattern
[Fact]
public void the_site_board_hub_maps_its_messages_its_optional_answer_and_its_channel_stream()
{
    //Act
    var hub = MapBackend().Hubs.Single(h => h.Name == "SiteBoardHub");
    var hubs = Generated(MapBackend(), "hubs.rs");

    //Assert
    hub.Messages.Single(m => m.Name == "CheckedIn").Arguments.Select(a => a.Name).Should().Equal("name", "headcount");
    hub.Messages.Single(m => m.Name == "BoardCleared").Arguments.Should().BeEmpty();
    hub.Methods.Single(m => m.Name == "Readings").Kind.Should().Be(HubMethodKind.Stream);
    hub.Methods.Single(m => m.Name == "LastArrival").Result.IsOptional.Should().BeTrue();
    hubs.Should().Contain("pub struct SiteBoardHubCheckedInArgs {\n    pub name: String,\n    pub headcount: i32,\n}")
        .And.Contain("pub fn on_board_cleared(&self, handler: impl Fn(()) + 'static) -> Subscription {")
        .And.Contain("pub async fn last_arrival(&self) -> Result<Option<CrewMember>, HubError> {")
        .And.Contain("pub fn readings(&self, count: i32) -> HubStream<BoardReading> {");
}
```

```csharp
// Pattern
[Fact]
public void the_controller_token_and_a_route_that_starts_with_a_slash_are_resolved()
{
    //Act
    var expenses = MapBackend().Controllers.Single(c => c.Name == "Expenses");

    //Assert
    expenses.Endpoints.Single(e => e.ActionName == "List").RouteTemplate.Should().Be("/api/Expenses");
    expenses.Endpoints.Single(e => e.ActionName == "Totals").RouteTemplate.Should().Be("/api/expense-totals");
    expenses.Endpoints.Single(e => e.ActionName == "Patch").HttpMethod.Should().Be("PATCH");
}
```

**Watch for.** Generated text is compared with `\n` line endings (the
generator writes `\n` on every platform). Tests that pin counts (controllers,
hubs, generated files) must change with the contract: adding a file source
adds `file_sources.rs` to the generated folder. The helpers `MapBackend` and
`Generated` are shown in "Pass query values one by one with
MaxSeparateQueryArguments" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md.

**See also.** "Prove in a unit test that the real backend's contract is fully
declared" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md; "Change the .NET-to-Rust type mapping
for the whole application in one place" in
BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md.

## Calling the generated client from a frontend

### Gather the generated client under one api module

**When you want this.** Pages should name `api::clients::list()` and
`api::models::Client` rather than reaching into `crate::generated`, and the
place for helpers on top of the contract should be obvious.

**The shape.** `api/mod.rs` re-exports the generated endpoint modules and the
models and the shared crate's `ApiError`; `api/ext.rs` adds the application's
own helpers. The generated functions return
`codebrix_webplatform::api::ApiResult<T>`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/mod.rs
//! The doorway to the backend's REST contract. The endpoint functions and the contract types are
//! generated from the backend (`crate::generated`); the transport and the error type come from
//! the platform's shared crate. This module only gathers them under one name, and `ext` adds the
//! few helpers this application wants on top.

pub mod ext;

pub use crate::generated::api::{auth, clients, dashboard, meta, projects, reports, time_entries};
pub use crate::generated::models;
// (`ApiResult<T>` is not re-exported: no hand-written code names it, and an unused re-export
// warns. The generated functions return it; reach it as `codebrix_webplatform::api::ApiResult`.)
pub use codebrix_webplatform::api::ApiError;
```

**Watch for.** An unused re-export warns; re-export only what hand-written code
names.

### Add the application's own helpers to generated contract types with traits

**When you want this.** The generated models are rewritten on every build, so
you cannot add methods to them in place, yet pages want a user's full name, a
page count, or a request body built from an existing item.

**The shape.** Small traits in `api/ext.rs`, implemented for the generated
types, imported where they are used (`use crate::api::ext::FullName;`). Struct
update syntax (`..self`) keeps the rest of a generated query.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
/// The most time entries one page of the time log asks for (the backend's limit).
pub const MAX_PAGE_SIZE: i32 = 100;

/// A user's name as one line.
pub trait FullName {
    /// "Ada Lovelace", or just the part that is there.
    fn full_name(&self) -> String;
}

impl FullName for UserResponse {
    fn full_name(&self) -> String {
        format!("{} {}", self.first_name, self.last_name).trim().to_string()
    }
}

/// How many pages a list of time entries has.
pub trait PageCount {
    /// At least 1, even for an empty list.
    fn page_count(&self) -> i32;
}

impl PageCount for TimeEntryPage {
    fn page_count(&self) -> i32 {
        if self.page_size <= 0 {
            1
        } else {
            ((self.total_count + self.page_size - 1) / self.page_size).max(1)
        }
    }
}

/// The body of a `PUT` that keeps everything about an item but its archived flag.
pub trait ArchiveToggle<T> {
    fn archive_toggle(item: &T, archived: bool) -> Self;
}

impl ArchiveToggle<Client> for ClientRequest {
    fn archive_toggle(client: &Client, archived: bool) -> ClientRequest {
        ClientRequest {
            name: client.name.clone(),
            contact_name: client.contact_name.clone(),
            contact_email: client.contact_email.clone(),
            notes: client.notes.clone(),
            color: client.color.clone(),
            is_archived: Some(archived),
        }
    }
}

impl ArchiveToggle<Project> for ProjectRequest {
    fn archive_toggle(project: &Project, archived: bool) -> ProjectRequest {
        ProjectRequest {
            client_id: project.client_id.clone(),
            name: project.name.clone(),
            description: project.description.clone(),
            hourly_rate: project.hourly_rate,
            is_billable: project.is_billable,
            is_archived: Some(archived),
        }
    }
}

/// Paging for the time log's query.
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

**Watch for.**
- `ArchiveToggle` lists every field of the request explicitly, so a new field
  in the contract is a compile error here rather than a silently dropped value.
- Keep these pure: they are tested natively (see "Test the generated contract's
  JSON shape natively" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

### Load a list from the generated client with a skeleton, an error panel and a retry

**Also seen in.** `CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/orders.rs`, `customers.rs`; `frontends/admin/src/pages/audit.rs`

**When you want this.** A page shows data from one GET: grey placeholders
while it loads, the platform's error message with a "Try again" button when
it fails, the data when it arrives.

**The shape.** `use_resource(|| async { sales::summary().await })` calls the
generated function; the page matches on `&*resource.read()`: `None` (loading),
`Some(Ok(..))`, `Some(Err(e))`. `e.message()` is the human-readable text of the
platform's `ApiError`; `resource.restart()` runs the call again.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/overview.rs
#[component]
pub fn Overview() -> Element {
    let mut summary = use_resource(|| async { sales::summary().await });
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/pages/overview.rs
            section { "aria-label": "This month",
                match &*summary.read() {
                    Some(Ok(s)) => rsx! {
                        div { class: "grid gap-4 sm:grid-cols-2 lg:grid-cols-4",
                            Stat { label: "Revenue this month", value: money(s.revenue_this_month as i64), value_id: "revenue", change: "+7.2% on last month", icon: IconName::TrendUp }
                            Stat { label: "Open orders", value: thousands(s.open_orders as i64), change: "5 more than last week", icon: IconName::Receipt }
                            Stat { label: "New customers", value: thousands(s.new_customers as i64), change: "+3 on last month", icon: IconName::Users }
                            Stat { label: "Quote conversion", value: format!("{}%", s.conversion_percent), change: "-2 points on last month", up: false, icon: IconName::Pie }
                        }
                    },
                    Some(Err(e)) => rsx! {
                        div { class: "rounded-2xl bg-white ring-1 ring-gray-200",
                            ErrorPanel { message: e.message(), onretry: move |_| summary.restart() }
                        }
                    },
                    None => rsx! {
                        div { class: "grid gap-4 sm:grid-cols-2 lg:grid-cols-4",
                            StatSkeleton {}
                            StatSkeleton {}
                            StatSkeleton {}
                            StatSkeleton {}
                        }
                    },
                }
            }
```

The error panel, with its retry as an `EventHandler<()>`:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/components/ui.rs
/// Shown when loading failed, with a button to try again.
#[component]
pub fn ErrorPanel(message: String, onretry: EventHandler<()>) -> Element {
    rsx! {
        div { id: "error", class: "flex flex-col items-center px-6 py-12 text-center", role: "alert",
            span { class: "flex size-11 items-center justify-center rounded-full bg-red-50 text-red-700",
                Icon { name: IconName::Alert, class: "size-6" }
            }
            h3 { class: "mt-4 text-base font-semibold text-gray-900", "This could not be loaded" }
            p { class: "mt-1 max-w-sm text-sm text-gray-600", "{message}" }
            button { r#type: "button", class: "{BTN_SECONDARY} mt-5", onclick: move |_| onretry.call(()), "Try again" }
        }
    }
}
```

**Watch for.**
- Two components of one page that call the same GET each make their own
  request (the overview's summary and its "Latest orders" card are separate
  resources); the sample does not cache.
- A "Refresh" button is the same `restart()` (`frontends/admin/src/pages/audit.rs`).

**See also.** "Call a state-changing action and put the answer in its place
in the list" (a list the page also changes); "Keep the transport's cause for
the developer when a call fails".

### Read public settings from the backend before the user signs in

**When you want this.** The backend decides something the public pages show
(here: whether a demo account exists and its username), and the page should
work without it if the call fails.

**The shape.** A `use_resource` calls the generated `api::meta::get()` and
keeps only the success (`.ok()`); the page shows the notice only when the
answer is there and enabled. A button fills the username field from it.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
    let meta = use_resource(|| async { api::meta::get().await.ok() });
    let demo_username = match &*meta.read() {
        Some(Some(meta)) if meta.demo_account.enabled && !meta.demo_account.username.is_empty() => {
            Some(meta.demo_account.username.clone())
        }
        _ => None,
    };
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
            if let Some(username) = demo_username {
                div { class: "mb-6 flex gap-3 rounded-lg bg-indigo-50 px-4 py-3 text-sm text-indigo-900 ring-1 ring-indigo-200 ring-inset",
                    Icon { name: IconName::Info, class: "mt-0.5 size-5 text-indigo-500" }
                    div { class: "min-w-0 flex-1",
                        p {
                            "This site has a demo account with sample data. Its username is "
                            code { class: "rounded bg-white px-1.5 py-0.5 font-mono text-xs font-semibold text-indigo-700 ring-1 ring-indigo-200", "{username}" }
                            "."
                        }
                        button {
                            r#type: "button",
                            class: "mt-1 inline-flex min-h-10 cursor-pointer items-center font-semibold text-indigo-700 underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-indigo-600",
                            onclick: move |_| identifier.set(username.clone()),
                            "Use the demo username"
                        }
                    }
                }
            }
```

**See also.** "Answer anonymous facts about the application, its version
included" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the backend
action this calls).

### Call a state-changing action and put the answer in its place in the list

**When you want this.** A row of a table has a switch that calls a POST; the
server answers with the changed item, and you want the row updated without
reloading the list, a busy state on that one switch, and a notice.

**The shape.** The list lives in a signal holding a small enum (Loading,
Ready, Failed). A `load` closure sets Loading and `spawn`s the GET; it runs once
through `use_hook(load)` and again from the error panel's retry. The toggle
closure `spawn`s the POST, marks the row busy, writes the answer over the
matching item through `accounts.write()`, and sets a notice (or the error's
message).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/users.rs
/// Where the list of accounts is.
#[derive(Clone, Debug, PartialEq)]
enum Accounts {
    Loading,
    Ready(Vec<TeamMember>),
    Failed(String),
}
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/users.rs
#[component]
pub fn Users() -> Element {
    let mut accounts = use_signal(|| Accounts::Loading);
    let mut busy = use_signal(|| None::<i32>);
    let mut notice = use_signal(|| None::<(String, bool)>);
    let mut inviting = use_signal(|| false);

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

Each row builds its switch inside a block, so the id and the label are
computed per row and the handler captures a copy of the id:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/pages/users.rs
                                                td { class: "px-4 py-2 sm:px-6",
                                                    {
                                                        let id = m.id;
                                                        let label = if m.enabled { format!("Disable {}", m.name) } else { format!("Enable {}", m.name) };
                                                        rsx! {
                                                            Switch {
                                                                id: "toggle-{id}",
                                                                on: m.enabled,
                                                                label,
                                                                busy: busy() == Some(id),
                                                                onclick: move |_| toggle(id),
                                                            }
                                                        }
                                                    }
                                                }
```

**Watch for.**
- The marker header is sent by the generated client; nothing in the page
  handles it.
- `use_resource` suits a list that is only read; a list the page also edits is
  kept in a signal of its own, as here.

**See also.** "Write an anonymous REST controller over in-memory data";
"Change state with a POST that takes only a route value" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md.

### Renew the session before sending a long form

**When you want this.** A form the user may take a long time over (a batch of
receipts). The generated call would refresh an expired session by itself and
retry, but asking first lets the page tell a signed-out user before the form is
sent.

**The shape.** `codebrix_webplatform::api::client::refresh_session()` is the
shared, single-flight refresh the REST and SignalR clients use; it answers a
`RefreshOutcome`: `Refreshed`, `Refused` (the session is gone; also at once when
the application has no refresh path) or `Failed(error)` (not settled: no
answer, a 5xx, 408, 429; the session is left alone).

**Code.**

```rust
// Pattern
use codebrix_webplatform::api::client::refresh_session;
use codebrix_webplatform::api::{ApiError, RefreshOutcome};

/// Makes sure the session is fresh before a long form is sent (the generated calls refresh by
/// themselves when an answer says the session expired; this asks first, so a long-typed form is
/// never the request that finds out). `Err` holds a sentence fit to show.
pub async fn ensure_session() -> Result<(), String> {
    match refresh_session().await {
        RefreshOutcome::Refreshed => Ok(()),
        RefreshOutcome::Refused => Err("Your session has ended. Sign in again, then send the form.".to_string()),
        RefreshOutcome::Failed(error) => Err(error.message()),
    }
}
```

**Watch for.** `refresh_session()` itself does not call the application's
`on_session_ended` hook; only a generated call whose own refresh is refused
does (it then fails with `Unauthorized`). So a page that asks first decides
what `Refused` means: here it asks the user to sign in again; it could also
call the same function it passes to `configure_platform`. Call it from inside
the running application (a Dioxus task): the refresh itself runs as a root
task. Without the one set-up call (in a native test, say) it answers
`Refused` at once.

**See also.** "Download a file from the backend after making sure the
session is fresh" (the same idea before a download, through a cheap call).

## The standard error body

### Share problem results and the signed-in user's id in a base controller

**When you want this.** Several controllers answer the same standard error
bodies and all need the signed-in user's id. A small abstract base keeps each
action to one line per answer.

**The shape.** An abstract `ControllerBase` subclass with a `CurrentUserId`
property (from the token's claims) and static helpers that wrap an
`ApiProblem` in an `ObjectResult` with its status and the
`application/problem+json` content type: the general one, 400 with collected
messages, 400 with one message, and 404.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/WorkSiteControllerBase.cs
/// <summary>Helpers shared by the WorkSite controllers.</summary>
public abstract class WorkSiteControllerBase : ControllerBase
{
    /// <summary>The signed-in user's id.</summary>
    protected Guid CurrentUserId => User.GetUserId();

    /// <summary>A contract error body with its status code.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The result.</returns>
    protected static ObjectResult ProblemResult(ApiProblem problem)
        => new(problem) { StatusCode = problem.Status, ContentTypes = { ApiProblem.ContentType } };

    /// <summary>400 <c>validation_failed</c> with the collected messages.</summary>
    /// <param name="errors">The messages.</param>
    /// <returns>The result.</returns>
    protected static ObjectResult Invalid(ValidationErrors errors)
        => ProblemResult(ApiProblems.Validation(errors.ToDictionary()));

    /// <summary>400 <c>validation_failed</c> with one message.</summary>
    /// <param name="field">The camelCase field name.</param>
    /// <param name="message">The message.</param>
    /// <returns>The result.</returns>
    protected static ObjectResult Invalid(string field, string message)
        => ProblemResult(ApiProblems.Validation(field, message));

    /// <summary>404 <c>not_found</c>.</summary>
    /// <returns>The result.</returns>
    protected static ObjectResult ItemNotFound() => ProblemResult(ApiProblems.NotFound());
}
```

**Watch for.**
- The problem bodies themselves come from the Backend library's
  `ApiProblems` (`Validation`, `NotFound`, `Conflict`, `RateLimited` and the
  rest); the base only turns them into results. The Backend library also has a
  ready result type, `new ApiProblemResult(problem)` (AGENT-README.txt,
  BACKEND API REFERENCE: THE ERROR BODIES).
- `CurrentUserId` throws when the request is not signed in; it is only used in
  `[Authorize]` controllers and actions.

### Add an error code of the application's own

**When you want this.** The standard codes do not say what happened (here: the
username or password is wrong), and the frontend wants a stable code and a
sentence to show.

**The shape.** A static factory returns a new `ApiProblem` with title, status
and code, and the action returns it through the base controller's
`ProblemResult`. The code can be one Core already names
(`ApiProblemCodes.InvalidCredentials`) or a string of the application's own.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/WorkSiteProblems.cs
/// <summary>
/// The error bodies that are WorkSite's own. The general ones (validation, not found, conflict,
/// rate limited, ...) are the platform backend's <c>ApiProblems</c>.
/// </summary>
public static class WorkSiteProblems
{
    /// <summary>401 <c>invalid_credentials</c>.</summary>
    /// <returns>The problem.</returns>
    public static ApiProblem InvalidCredentials() => new()
    {
        Title = "The username or password is incorrect.",
        Status = StatusCodes.Status401Unauthorized,
        Code = ApiProblemCodes.InvalidCredentials,
    };
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
        var user = await _credentials.CheckAsync(request.Identifier, request.Password, cancellationToken);
        if (user == null)
        {
            return ProblemResult(WorkSiteProblems.InvalidCredentials());
        }

        await _sessionService.StartAsync(Response, user.Id, cancellationToken);
        return Ok(UserResponses.From(user));
```

**Watch for.** A 401 that means "not signed in" or "the session has ended"
has an EMPTY body (the frontend reads it as `ApiError::Unauthorized`). The
wrong-password 401 has a body, so the frontend reads it as a problem with a
message to show.

### Answer 409 conflict when a unique value is taken, the race included

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ProjectsController.cs`, `Controllers/AuthController.cs`
(`UpdateProfile`)

**When you want this.** A username, email or name must be unique. You want a
friendly 409 naming the field in the common case, and the same answer when two
requests race past the check and the database's unique index refuses the
second.

**The shape.** Check first and collect every taken field; if any, answer 409.
Then create inside a `try`, and turn the data library's
`DuplicateValueException` (which names the field) into the same 409. With two
fields, the title says both.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
        var conflicts = new ValidationErrors();
        if (await _users.UsernameExistsAsync(username, cancellationToken: cancellationToken))
        {
            conflicts.Add("username", UsernameTaken);
        }

        if (await _users.EmailExistsAsync(email, cancellationToken: cancellationToken))
        {
            conflicts.Add("email", EmailTaken);
        }

        if (conflicts.HasErrors)
        {
            return RegistrationConflict(conflicts);
        }

        User user;
        try
        {
            user = await _users.CreateAsync(new NewUser
            {
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                Username = username,
                PasswordHash = _hasher.HashPassword(null, request.Password),
            }, cancellationToken);
        }
        catch (DuplicateValueException e)
        {
            conflicts.Add(e.Field, e.Field == "email" ? EmailTaken : UsernameTaken);
            return RegistrationConflict(conflicts);
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    private static ObjectResult RegistrationConflict(ValidationErrors conflicts)
    {
        var errors = conflicts.ToDictionary();
        var title = errors.Count > 1
            ? "That username and email address are already in use."
            : errors.ContainsKey("email") ? EmailTaken : UsernameTaken;
        return ProblemResult(ApiProblems.Conflict(title, errors));
    }
```

**Watch for.** `ApiProblems.Conflict(title, errors)` takes the whole
dictionary when more than one field conflicts; `Conflict(title, field,
message)` is the one-field form.

**See also.** "Check a unique value against everyone but the current user".

### Check a unique value against everyone but the current user

**When you want this.** A user edits their own profile; their unchanged email
must not count as "taken", while another user's must.

**The shape.** The repository's existence check takes the id to leave out. The
action answers 409 with the field when the value belongs to someone else, and
the same 409 when the database's unique index refuses the update.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    /// <summary>Changes the signed-in user's name and email address.</summary>
    /// <param name="request">The new values.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the user; 400; 409 when the email address is taken.</returns>
    [HttpPut("profile")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProfile([FromBody] ProfileRequest request, CancellationToken cancellationToken)
    {
        request ??= new ProfileRequest();
        var errors = new ValidationErrors();
        var firstName = InputRules.RequiredText(errors, "firstName", request.FirstName, "First name", MaxPersonNameLength);
        var lastName = InputRules.RequiredText(errors, "lastName", request.LastName, "Last name", MaxPersonNameLength);
        var email = InputRules.Email(errors, "email", request.Email, required: true);
        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        var userId = CurrentUserId;
        if (await _users.EmailExistsAsync(email, userId, cancellationToken))
        {
            return ProblemResult(ApiProblems.Conflict(EmailTaken, "email", EmailTaken));
        }

        User user;
        try
        {
            user = await _users.UpdateProfileAsync(userId, firstName, lastName, email, cancellationToken);
        }
        catch (DuplicateValueException)
        {
            return ProblemResult(ApiProblems.Conflict(EmailTaken, "email", EmailTaken));
        }

        return user == null ? Unauthorized() : Ok(UserResponses.From(user));
    }
```

**Watch for.** `user == null` after the update means the account was deleted
while signed in; the action answers an empty 401, like every "not signed in".

### Refuse a user with a policy, and refuse one item with ApiProblems.Forbidden

**When you want this.** Two kinds of "no": the user is known but not allowed
to call the action at all (staff-only approval), and the user may call it but
not on this item (an approved expense cannot be deleted).

**The shape.** `[Authorize(Policy = WorkSitePolicies.Staff)]` on the action:
ASP.NET Core answers 403 and the platform gives it the standard body
(`forbidden`). For the item, the action returns
`ApiProblems.Forbidden(title)` through the controller base's helper, a 403
`forbidden` with the action's own sentence. A visitor still gets the empty 401.

**Code.**

```csharp
// Pattern
/// <summary>The authorization policies beside the default one (any signed-in user).</summary>
public static class WorkSitePolicies
{
    /// <summary>Members of staff: a session whose token carries the staff role claim.</summary>
    public const string Staff = "staff";

    /// <summary>The claim that makes a member of staff.</summary>
    public const string RoleClaim = "worksite_role";

    /// <summary>Adds the policies.</summary>
    /// <param name="options">The authorization options.</param>
    public static void Configure(AuthorizationOptions options)
        => options.AddPolicy(Staff, policy => policy.RequireClaim(RoleClaim, "staff"));
}
```

```csharp
// Pattern
        services.AddAuthorization(WorkSitePolicies.Configure);
```

```csharp
// Pattern
[HttpPost("{id:guid}/approve")]
[Authorize(Policy = WorkSitePolicies.Staff)]
[ProducesResponseType(typeof(Expense), StatusCodes.Status200OK)]
public IActionResult Approve(Guid id)
// ...

[HttpDelete("{id:guid}")]
[ProducesResponseType(StatusCodes.Status204NoContent)]
public IActionResult Delete(Guid id)
{
    var expense = _book.Find(CurrentUserId, id);
    if (expense == null)
    {
        return ItemNotFound();
    }

    if (expense.IsApproved)
    {
        return ProblemResult(ApiProblems.Forbidden("An approved expense cannot be deleted."));
    }

    _book.Remove(expense);
    return NoContent();
}
```

`ProblemResult` is the sample's own controller-base helper:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/WorkSiteControllerBase.cs
    /// <summary>A contract error body with its status code.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The result.</returns>
    protected static ObjectResult ProblemResult(ApiProblem problem)
        => new(problem) { StatusCode = problem.Status, ContentTypes = { ApiProblem.ContentType } };
```

In the page, a `forbidden` answer's title is already the sentence to show:

```rust
// Pattern
        ApiError::Problem { code, .. } if code == "forbidden" => (error.message(), None),
```

**Watch for.** A policy on the action does not change the generated function
(it is still "needs sign-in"); the frontend learns of the refusal only from the
answer. `ApiProblems.Forbidden()` without a title says "You are not allowed to
do that.".

**See also.** "Keep the transport's cause for the developer when a call
fails" (the whole match the page line belongs to); BLUEPRINTS-SecurityAndAuth.md
(sessions and authorization).

### Treat a not-found answer to a delete as already deleted

**When you want this.** The item was deleted in another tab a moment ago; the
user's delete here should not end in an error.

**The shape.** Match `Err(err) if err.is_not_found()` before the general error
arm: close the dialog, say it had already been deleted, and reload.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/time.rs
    let mut confirm_delete = move |entry: TimeEntry| {
        deleting.set(true);
        delete_error.set(None);
        spawn(async move {
            let result = api::time_entries::delete(&entry.id).await;
            deleting.set(false);
            match result {
                Ok(()) => {
                    toast::success("Entry deleted.");
                    dialog.set(Dialog::None);
                    entries.restart();
                }
                Err(err) if err.is_not_found() => {
                    toast::info("That entry had already been deleted.");
                    dialog.set(Dialog::None);
                    entries.restart();
                }
                Err(err) => delete_error.set(Some(err.message())),
            }
        });
    };
```

**See also.** "Create, replace and delete with 201, 200 and 204 answers" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the delete action and its
generated function).

### Keep the transport's cause for the developer when a call fails

**When you want this.** A failed call should show the user a sentence, and
leave the developer the real reason (connection refused, a URL that could not
be built) for a log, without ever showing it.

**The shape.** `ApiError::Network { cause }` (sent, no complete answer) and
`ApiError::NotSent { cause }` (nothing sent: a defect of the page) carry the
transport's text; `cause()` returns it for those two and `None` for the rest.
`message()` is always fit to show; `is_offline()` tells the maintenance answer.

**Code.**

```rust
// Pattern
/// What a failed expense call tells the user, and what it leaves for the developer's log (the
/// transport's own text: never shown, never matched on).
pub fn describe_failure(error: &ApiError) -> (String, Option<String>) {
    match error {
        ApiError::Network { .. } | ApiError::NotSent { .. } => (error.message(), error.cause().map(str::to_string)),
        ApiError::Problem { code, .. } if code == "forbidden" => (error.message(), None),
        _ if error.is_offline() => ("WorkSite is down for maintenance. Your expense was not saved.".to_string(), None),
        _ => (error.message(), None),
    }
}
```

```rust
// Pattern
#[test]
fn failures_keep_the_cause_for_the_developer_only() {
    let (message, cause) = describe_failure(&ApiError::Network { cause: "connection refused".into() });
    assert!(message.starts_with("Could not reach the server."));
    assert_eq!(cause.as_deref(), Some("connection refused"));
    // ...
}
```

**Watch for.** Match the two with `{ .. }`: both carry a cause. The cause is
the transport's wording and changes between browsers; never decide anything
on its text.

## Validation

### Validate a request body field by field and answer 400 validation_failed

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs`, `Controllers/ProjectsController.cs`,
`Controllers/TimeEntriesController.cs`

**When you want this.** A form posts a body and the user should see every
problem at once, each under its own field, worded for the user, in the
standard body the frontend's `ApiError` reads.

**The shape.** A `ValidationErrors` collector keyed by camelCase field name
(the wire name). A static `InputRules` class holds one method per kind of
field; each method records a message when the value is wrong and returns the
cleaned value (trimmed, lower-cased), so the action builds its input from the
return values. If anything was recorded, the action answers
`ApiProblems.Validation(errors.ToDictionary())`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Validation/ValidationErrors.cs
/// <summary>Collects messages per camelCase field name for a 400 <c>validation_failed</c> answer.</summary>
public sealed class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    /// <summary>Whether any message has been added.</summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>Adds a message for a field.</summary>
    /// <param name="field">The camelCase field name.</param>
    /// <param name="message">A sentence for the user.</param>
    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            messages = [];
            _errors[field] = messages;
        }

        messages.Add(message);
    }

    /// <summary>Whether the field already has a message.</summary>
    /// <param name="field">The camelCase field name.</param>
    /// <returns>True when it has one.</returns>
    public bool Has(string field) => _errors.ContainsKey(field);

    /// <summary>The messages in the contract's shape.</summary>
    /// <returns>Messages per field.</returns>
    public IDictionary<string, string[]> ToDictionary()
        => _errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal);
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Validation/InputRules.cs
/// <summary>The contract's field rules. Each method records a message when the value is invalid.</summary>
public static partial class InputRules
{
    /// <summary>The longest email address accepted.</summary>
    public const int MaxEmailLength = 254;

    /// <summary>The longest time entry description accepted.</summary>
    public const int MaxEntryDescriptionLength = 500;

    /// <summary>The longest client or project name accepted.</summary>
    public const int MaxNameLength = 120;

    /// <summary>The longest client notes or project description accepted.</summary>
    public const int MaxNotesLength = 4000;

    /// <summary>The highest hourly rate accepted.</summary>
    public const decimal MaxHourlyRate = 10000m;

    /// <summary>A required single-line text value; returns it trimmed.</summary>
    /// <param name="errors">Where messages go.</param>
    /// <param name="field">The camelCase field name.</param>
    /// <param name="value">The value.</param>
    /// <param name="label">How the field is named in messages ("First name").</param>
    /// <param name="maxLength">The longest value accepted.</param>
    /// <returns>The trimmed value ("" when missing).</returns>
    public static string RequiredText(ValidationErrors errors, string field, string value, string label, int maxLength)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            errors.Add(field, $"{label} is required.");
        }
        else if (trimmed.Length > maxLength)
        {
            errors.Add(field, $"{label} must be at most {maxLength} characters.");
        }

        return trimmed;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Validation/InputRules.cs
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^[a-zA-Z0-9._-]{3,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex UsernamePattern();
}
```

A controller reads a whole body into its input type in one private method,
treating a missing body as an empty one:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ClientsController.cs
    private static (ClientInput Input, ValidationErrors Errors) Read(ClientRequest request, bool isArchived)
    {
        request ??= new ClientRequest();
        var errors = new ValidationErrors();
        var input = new ClientInput
        {
            Name = InputRules.RequiredText(errors, "name", request.Name, "Name", InputRules.MaxNameLength),
            ContactName = InputRules.OptionalText(errors, "contactName", request.ContactName, "Contact name",
                InputRules.MaxNameLength),
            ContactEmail = InputRules.Email(errors, "contactEmail", request.ContactEmail, required: false),
            Notes = InputRules.OptionalText(errors, "notes", request.Notes, "Notes", InputRules.MaxNotesLength),
            Color = InputRules.Color(errors, request.Color),
            IsArchived = isArchived,
        };
        return (input, errors);
    }
```

**Watch for.**
- The field names are the camelCase JSON names (`contactEmail`), the shape
  the platform's error body uses for `errors`.
- Passwords are never trimmed (`InputRules.NewPassword` checks the raw
  length).
- `request ??= new ClientRequest();` makes an empty or missing body produce
  "is required" messages rather than a null reference. A body that is not JSON
  at all is answered by the Backend library (400 `validation_failed`, the body
  named `body`) before the action runs.
- The patterns are `[GeneratedRegex]` methods on a `partial` class, compiled
  at build time.

**See also.** "Share problem results and the signed-in user's id in a base
controller"; "Check a form locally, then show the server's errors field by
field" (how the frontend shows these messages); AGENT-README.txt, CORE API
REFERENCE: THE STANDARD ERROR BODY.

### Check an always-sent request value on the backend with your own message

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/ProjectRequest.cs`

**When you want this.** A request value is required, but you want a missing
one to get your own validation message ("Choose a project.") rather than a
model-binding failure. So the .NET property must accept null while the
generated frontend type must not let the value be left out.

**The shape.** The property is a nullable value type with `[WireRequired]`
placed directly on it (a class-level `[WireRequired]` does not have this
effect). The Rust model gets a plain field; the action checks `HasValue` and
records its own message.

**Code.**

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.Core/Contracts/TimeEntryRequest.cs
[WireRequired]
public sealed class TimeEntryRequest
{
    /// <summary>The project the hours were worked on.</summary>
    [WireRequired]
    public Guid? ProjectId { get; set; }

    /// <summary>The day the work was done, at most one day in the future.</summary>
    [WireRequired]
    public DateOnly? WorkDate { get; set; }
    // ...
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
    private ValidationErrors Validate(TimeEntryRequest request, out string description)
    {
        var errors = new ValidationErrors();
        if (!request.ProjectId.HasValue)
        {
            errors.Add("projectId", "Choose a project.");
        }

        InputRules.WorkDate(errors, request.WorkDate, DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime));
        InputRules.Hours(errors, request.Hours);
        description = InputRules.OptionalText(errors, "description", request.Description, "Description",
            InputRules.MaxEntryDescriptionLength);
        return errors;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Validation/InputRules.cs
    /// <summary>Hours worked: more than 0, at most 24, at most two decimals.</summary>
    /// <param name="errors">Where messages go.</param>
    /// <param name="value">The value.</param>
    public static void Hours(ValidationErrors errors, decimal? value)
    {
        if (!value.HasValue)
        {
            errors.Add("hours", "Enter the hours worked.");
        }
        else if (value.Value <= 0 || value.Value > 24)
        {
            errors.Add("hours", "Hours must be more than 0 and at most 24.");
        }
        else if (decimal.Round(value.Value, 2) != value.Value)
        {
            errors.Add("hours", "Hours can have at most two decimals.");
        }
    }

    /// <summary>A work date: required, and not more than one day after <paramref name="today"/>.</summary>
    /// <param name="errors">Where messages go.</param>
    /// <param name="value">The value.</param>
    /// <param name="today">The server's UTC date.</param>
    public static void WorkDate(ValidationErrors errors, DateOnly? value, DateOnly today)
    {
        if (!value.HasValue)
        {
            errors.Add("workDate", "Enter the date the work was done.");
        }
        else if (value.Value > today.AddDays(1))
        {
            errors.Add("workDate", "The date can be at most one day in the future.");
        }
    }
```

**Watch for.** After the checks pass, the action reads `.Value` safely
(`request.WorkDate.Value`); the checks are what make that safe.

**See also.** "Declare a request field the frontend always sends but the
backend still validates" in BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md
(the whole request class); AGENT-README.txt, `[WireRequired] /
[WireOptional]` (THE ONE SPECIAL CASE).

### Refuse a reference to an archived parent but allow corrections

**When you want this.** New records must not be attached to an archived
parent, but records already on it must still be correctable.

**The shape.** On create, a parent that is archived (or whose own parent is)
gets a 400 under the reference field. On update, the same check runs only
when the reference changes.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
        var userId = CurrentUserId;
        request ??= new TimeEntryRequest();
        var errors = Validate(request, out var description);
        Project project = null;
        if (!errors.HasErrors)
        {
            project = await _projects.GetAsync(userId, request.ProjectId.Value, cancellationToken);
            if (project == null)
            {
                errors.Add("projectId", UnknownProject);
            }
            else if (await IsArchivedAsync(userId, project, cancellationToken))
            {
                errors.Add("projectId", ArchivedProject);
            }
        }

        if (errors.HasErrors)
        {
            return Invalid(errors);
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
        if (!errors.HasErrors)
        {
            project = await _projects.GetAsync(userId, request.ProjectId.Value, cancellationToken);
            if (project == null)
            {
                errors.Add("projectId", UnknownProject);
            }
            else if (project.Id != existing.ProjectId && await IsArchivedAsync(userId, project, cancellationToken))
            {
                //Entries already on an archived project may still be corrected; none may be moved onto one.
                errors.Add("projectId", ArchivedProject);
            }
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/TimeEntriesController.cs
    private async Task<bool> IsArchivedAsync(Guid userId, Project project, CancellationToken cancellationToken)
    {
        if (project.IsArchived)
        {
            return true;
        }

        var client = await _clients.GetAsync(userId, project.ClientId, cancellationToken);
        return client == null || client.IsArchived;
    }
```

### Check a form post against the limits the content declares, and keep nothing

**When you want this.** A contact form whose labels, length limits and
messages are content: the editor changes "at most 2,000 characters" and its
message in the content file, and the backend enforces the new limit with no
code change. The note is acknowledged and dropped - not stored, not forwarded,
not logged.

**The shape.** The form's fields (name, label, maximum length, the message when
empty and when too long) are part of the page's content. A static check reads
the posted note against them and returns a dictionary of field name to
messages. The controller answers the platform's validation problem when the
dictionary is not empty, otherwise the acknowledgement line from the same
content. It is a POST, so the request-marker check applies and the generated
client sends the marker.

**Code.**

```csharp
// Pattern
public static class NoteCheck
{
    /// <summary>The slug of the page that holds the form.</summary>
    public const string ContactSlug = "contact";

    /// <summary>The messages for the fields that are empty or too long; empty when the note is fine.</summary>
    public static IDictionary<string, string[]> Problems(ContentForm form, ContactNote note)
    {
        if (form == null) throw new ArgumentNullException(nameof(form));
        Dictionary<string, string[]> problems = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (FormField field in form.Fields)
        {
            string value = (ValueOf(note, field.Name) ?? "").Trim();
            if (value.Length == 0) problems[field.Name] = new[] { field.Missing };
            else if (value.Length > field.MaxLength) problems[field.Name] = new[] { field.TooLong };
        }

        return problems;
    }

    /// <summary>The value of one field of a note ("name", "email" or "message").</summary>
    public static string ValueOf(ContactNote note, string name)
    {
        if (note == null) return null;
        return name switch
        {
            "name" => note.Name,
            "email" => note.Email,
            "message" => note.Message,
            _ => throw new ArgumentException("The note has no field '" + name + "'.", nameof(name)),
        };
    }

    /// <summary>The fields a note has, in the order of the form (a test keeps the content's form equal to it).</summary>
    public static IReadOnlyList<string> FieldNames { get; } = new[] { "name", "email", "message" };
}
```

```csharp
// Pattern
[ApiController]
[AllowAnonymous]
[Route("api/contact")]
public sealed class ContactController : ControllerBase
{
    /// <summary>Receives a note and acknowledges it, or answers 400 validation_failed with a message per field.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ContactAcknowledgement), StatusCodes.Status200OK)]
    public IActionResult Send([FromBody] ContactNote note)
    {
        ContentForm form = ContentLibrary.Embedded.FindPage(NoteCheck.ContactSlug).Form;
        IDictionary<string, string[]> problems = NoteCheck.Problems(form, note);
        if (problems.Count > 0) return new ApiProblemResult(ApiProblems.Validation(problems));
        return Ok(new ContactAcknowledgement { Message = form.Acknowledgement });
    }
}
```

**Watch for.** The field names live in two places - the content's form and the
note class - so keep a test that the form's fields equal `NoteCheck.FieldNames`.
A null note counts as every field empty, so a body that does not bind still gets
one message per field.

**See also.** "Validate a request body field by field and answer 400
validation_failed" (rules kept in code rather than in content).

### Mirror the contract's validation rules in pure functions

**Also seen in.** every form of `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages`

**When you want this.** The backend validates every request; the frontend
should catch the same mistakes before sending, with friendly sentences, while
the server stays the authority.

**The shape.** `util/validate.rs` holds the contract's limits as constants and
one function per rule returning `Result<_, String>` with a sentence fit to
show. Parsers for typed input (hours as `1.5`, `1,25` or `1:30`; a rate with a
`$` or thousands separator) return the parsed value. Everything is tested
natively.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/validate.rs
//! Client-side checks that mirror the API contract's validation rules, so most mistakes are
//! caught before a request is sent. The server stays the authority. Pure logic.

use codebrix_webplatform::dates::Date;

use crate::util::format::round2;

pub const PASSWORD_MIN: usize = 6;
pub const PASSWORD_MAX: usize = 200;
pub const NAME_MAX: usize = 100;
pub const EMAIL_MAX: usize = 254;
pub const USERNAME_MIN: usize = 3;
pub const USERNAME_MAX: usize = 32;
pub const CLIENT_NAME_MAX: usize = 120;
pub const PROJECT_NAME_MAX: usize = 120;
/// A time entry's description.
pub const DESCRIPTION_MAX: usize = 500;
pub const CONTACT_NAME_MAX: usize = 120;
/// A client's notes and a project's description.
pub const LONG_TEXT_MAX: usize = 4000;
pub const RATE_MAX: f64 = 10_000.0;
pub const HOURS_MAX: f64 = 24.0;

fn length(value: &str) -> usize {
    value.chars().count()
}

/// A required text of 1..=`max` characters (after trimming).
pub fn required(value: &str, label: &str, max: usize) -> Result<(), String> {
    let value = value.trim();
    if value.is_empty() {
        Err(format!("Enter {label}."))
    } else if length(value) > max {
        Err(format!("Use at most {max} characters."))
    } else {
        Ok(())
    }
}

/// An optional text of at most `max` characters.
pub fn optional(value: &str, max: usize) -> Result<(), String> {
    if length(value.trim()) > max {
        Err(format!("Use at most {max} characters."))
    } else {
        Ok(())
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/validate.rs
/// Parses hours typed as a decimal with at most two decimals (`1.5`, `1,25`) or as hours and
/// minutes (`1:30`, rounded to two decimals), and checks `0 < hours <= 24`.
pub fn parse_hours(text: &str) -> Result<f64, String> {
    let text = text.trim();
    if text.is_empty() {
        return Err("Enter the hours worked.".to_string());
    }
    let invalid = || "Enter hours like 1.5 or 1:30.".to_string();
    let value = if let Some((h, m)) = text.split_once(':') {
        let h: u32 = if h.trim().is_empty() {
            0
        } else {
            h.trim().parse().map_err(|_| invalid())?
        };
        let m: u32 = m.trim().parse().map_err(|_| invalid())?;
        if m >= 60 {
            return Err("Minutes must be less than 60.".to_string());
        }
        f64::from(h) + f64::from(m) / 60.0
    } else {
        let normalised = text.replace(',', ".");
        if !normalised.chars().all(|c| c.is_ascii_digit() || c == '.') {
            return Err(invalid());
        }
        let decimals = normalised.split_once('.').map(|(_, d)| d.len()).unwrap_or(0);
        if decimals > 2 {
            return Err("Use at most two decimal places.".to_string());
        }
        normalised.parse::<f64>().map_err(|_| invalid())?
    };
    let value = round2(value);
    if value <= 0.0 || value > HOURS_MAX {
        return Err("Hours must be more than 0 and at most 24.".to_string());
    }
    Ok(value)
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/validate.rs
    #[test]
    fn hours_accept_decimals_and_clock_style() {
        assert_eq!(parse_hours("1.5"), Ok(1.5));
        assert_eq!(parse_hours("1,25"), Ok(1.25));
        assert_eq!(parse_hours("1:30"), Ok(1.5));
        assert_eq!(parse_hours(":45"), Ok(0.75));
        assert_eq!(parse_hours("0:20"), Ok(0.33));
        assert_eq!(parse_hours("24"), Ok(24.0));
        assert_eq!(parse_hours(".5"), Ok(0.5));
        assert_eq!(parse_hours("0.01"), Ok(0.01));
        assert_eq!(parse_hours("7.75"), Ok(7.75));
    }

    #[test]
    fn hours_reject_out_of_range_and_garbage() {
        for bad in ["", "0", "0.00", "0.001", "1.255", "24.01", "25", "-1", "abc", "1:60", "1:xx", "1e2", "0:00"] {
            assert!(parse_hours(bad).is_err(), "{bad}");
        }
    }
```

**Watch for.** Keep the constants in step with the backend's contract; the
server's `err.field(...)` is still shown when they drift.

**See also.** "Check a form locally, then show the server's errors field by
field"; "Validate a request body field by field and answer 400
validation_failed" (the rules the constants mirror, in `InputRules`).

### Check a form locally, then show the server's errors field by field

**Also seen in.** the other forms of `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages` (`app/projects.rs`, `app/entry_form.rs`, `app/account.rs`, `public/register.rs`, `public/sign_in.rs`)

**When you want this.** A form should catch most mistakes before a request is
sent, and still show whatever the server refuses (a duplicate name, a rule the
client did not know) next to the right field.

**The shape.** On submit, run the local checks from `util::validate` into an
array of `Option<String>`, one per field, and stop if any is set. Otherwise
`spawn` the create or update call. On an `ApiError`, fill the same array from
`err.field(name)` for each field the form shows (the contract's camelCase
names), and put `err.form_message(&FIELDS)` - the title plus messages for
fields the form does not show - in the alert above the form.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let checks = [
            validate::required(&name(), "a name", validate::CLIENT_NAME_MAX).err(),
            validate::optional(&contact_name(), validate::CONTACT_NAME_MAX).err(),
            validate::optional_email(&contact_email()).err(),
            validate::optional(&notes(), validate::LONG_TEXT_MAX).err(),
            None,
        ];
        let ok = checks.iter().all(Option::is_none);
        errors.set(checks);
        form_error.set(None);
        if !ok {
            return;
        }
        let body = ClientRequest {
            name: name().trim().to_string(),
            contact_name: contact_name().trim().to_string(),
            contact_email: contact_email().trim().to_string(),
            notes: notes().trim().to_string(),
            color: color(),
            is_archived: existing.as_ref().map(|c| c.is_archived),
        };
        let id = existing.as_ref().map(|c| c.id.clone());
        busy.set(true);
        spawn(async move {
            let result = match &id {
                Some(id) => api::clients::update(id, &body).await,
                None => api::clients::create(&body).await,
            };
            busy.set(false);
            match result {
                Ok(saved) => {
                    toast::success(if id.is_some() { format!("{} saved.", saved.name) } else { format!("{} added.", saved.name) });
                    onsaved.call(saved);
                }
                Err(err) => {
                    let mut next = [None, None, None, None, None];
                    for (slot, field) in next.iter_mut().zip(FIELDS) {
                        *slot = err.field(field);
                    }
                    errors.set(next);
                    form_error.set(Some(err.form_message(&FIELDS)));
                }
            }
        });
    };
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/clients.rs
    let err = errors();
    let is_new = client.is_none();
    rsx! {
        form { class: "space-y-5", novalidate: true, onsubmit: submit,
            if let Some(message) = form_error() {
                FormAlert { message }
            }
            TextField { id: "client-name", label: "Name", value: name, error: err[0].clone(), autocomplete: "organization", autofocus: true, required: true }
            div { class: "grid gap-5 sm:grid-cols-2",
                TextField { id: "client-contact", label: "Contact name", label_note: "(optional)", value: contact_name, error: err[1].clone(), autocomplete: "name" }
                TextField { id: "client-email", label: "Contact email", label_note: "(optional)", value: contact_email, input_type: "email", inputmode: "email", autocomplete: "email", error: err[2].clone() }
            }
            TextArea { id: "client-notes", label: "Notes", label_note: "(optional)", value: notes, error: err[3].clone(), placeholder: "Billing address, terms, anything useful." }
            ColorPicker { id: "client-color", label: "Colour", value: color }
            if let Some(message) = err[4].clone() {
                p { class: "text-sm text-red-600", "{message}" }
            }
            div { class: "flex flex-col-reverse gap-2 border-t border-slate-100 pt-5 sm:flex-row sm:justify-end",
                button { r#type: "button", class: BTN_SECONDARY, disabled: busy(), onclick: move |_| oncancel.call(()), "Cancel" }
                button { r#type: "submit", class: BTN_PRIMARY, disabled: busy(), "aria-busy": if busy() { "true" } else { "false" },
                    if busy() {
                        Spinner {}
                        "Saving\u{2026}"
                    } else if is_new {
                        "Add client"
                    } else {
                        "Save changes"
                    }
                }
            }
        }
    }
```

**Watch for.**
- `FIELDS` holds the names as the server's error body writes them
  (`contactEmail`), not the Rust field names.
- The last slot (colour) has no local check; it is filled only by the server.
- `novalidate: true` keeps the browser's own validation bubbles out of the way.

**See also.** "Mirror the contract's validation rules in pure functions";
"Validate a request body field by field and answer 400 validation_failed"
(the backend side); AGENT-README.txt "CORE API REFERENCE: THE STANDARD ERROR
BODY".

## File downloads in the page

### Build a download link for a file action from the generated URL function

**Also seen in.** the reports page (`CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs`)

**When you want this.** The backend has a file action (a CSV export) and the
browser should download it by following a plain link, sending the session
cookies with it.

**The shape.** The BackendMapper generates an `<action>_url(&query)` function
for a file action, which returns the same-origin address with the query
encoded. A filter type of the application's own builds both the JSON summary's
query and the export's address from one set of fields.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
/// The settings of the reports page: the summary's query and the CSV export's address.
#[derive(Clone, Debug, PartialEq)]
pub struct ReportFilter {
    pub from: Date,
    pub to: Date,
    pub group_by: GroupBy,
    pub client_id: Option<String>,
    pub project_id: Option<String>,
}

impl ReportFilter {
    /// The query of `GET /api/reports/summary`.
    pub fn summary_query(&self) -> SummaryQuery {
        SummaryQuery {
            from: Some(self.from),
            to: Some(self.to),
            group_by: Some(self.group_by.key().to_string()),
            client_id: self.client_id.clone(),
            project_id: self.project_id.clone(),
        }
    }

    /// The same-origin link the browser follows to download the CSV (cookies go with it).
    pub fn export_href(&self) -> String {
        reports::export_url(&ExportQuery {
            from: Some(self.from),
            to: Some(self.to),
            client_id: self.client_id.clone(),
            project_id: self.project_id.clone(),
        })
    }
}
```

The test pins the address it builds, percent-encoding included:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
    #[test]
    fn report_filter_builds_summary_and_export_links() {
        let filter = ReportFilter {
            from: Date::parse("2026-11-01").unwrap(),
            to: Date::parse("2026-11-30").unwrap(),
            group_by: GroupBy::Project,
            client_id: None,
            project_id: Some("p 1".into()),
        };
        let summary = filter.summary_query();
        assert_eq!(summary.from, Date::parse("2026-11-01"));
        assert_eq!(summary.group_by.as_deref(), Some("project"));
        assert_eq!(summary.client_id, None);
        assert_eq!(summary.project_id.as_deref(), Some("p 1"));
        assert_eq!(filter.export_href(), "/api/reports/export.csv?from=2026-11-01&to=2026-11-30&projectId=p%201");
    }
```

**See also.** "Download a file from the backend after making sure the session
is fresh" (the reports page's button); "Build every download link from the
generated _url functions" (several files from one filter); "Declare a CSV
export as a [WireFile] action" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md (the backend side); "Export
the signed-in user's data as a CSV download" in
BLUEPRINTS-BackendGeneratedDocuments.md (the whole export).

### Download a file from the backend after making sure the session is fresh

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs` (`ReportFilter::export_href`)

**When you want this.** The backend has a file action (a CSV export) that needs
sign-in. The browser should download it itself (a navigation, with the
session cookie), but a plain link cannot renew an expired session the way the
REST client does.

**The shape.** The button first calls a cheap authenticated endpoint
(`api::auth::me()`); the REST client renews the session on a 401 as usual. On
success the page hands the export's address to the shared crate's
`browser::navigate`, and the browser fetches the file. `ApiError::Unauthorized`
means the session has ended and the session hook has already acted, so nothing
more is shown; any other error becomes a toast. When the filter is invalid the
button is replaced by a disabled-looking `span` with `aria-disabled`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
    // While a new report loads, the old one stays in view, dimmed.
    let refreshing = *summary.state().read() == UseResourceState::Pending && summary.read().is_some();
    let fade = if refreshing { "opacity-60" } else { "opacity-100" };
    let current = filter();
    let range_error = current.clone().err();
    let export_href = current.as_ref().ok().map(|f| f.export_href());
    let range_text = current.as_ref().map(|f| format_range(f.from, f.to)).unwrap_or_default();
    let range = current.as_ref().ok().map(|f| (f.from, f.to));

    rsx! {
        PageTitle { title: "Reports" }
        div { class: "space-y-6",
            PageHeader { title: "Reports", description: "Totals for any period, grouped the way you need.",
                if let Some(href) = export_href {
                    button {
                        r#type: "button",
                        class: DOWNLOAD,
                        disabled: downloading(),
                        "aria-busy": if downloading() { "true" } else { "false" },
                        onclick: move |_| {
                            if downloading() {
                                return;
                            }
                            let href = href.clone();
                            downloading.set(true);
                            // A plain link cannot renew an expired session, so make sure the session is
                            // fresh first (the client refreshes on 401), then let the browser fetch the file.
                            spawn(async move {
                                let fresh = api::auth::me().await;
                                downloading.set(false);
                                match fresh {
                                    Ok(_) => browser::navigate(&href),
                                    Err(ApiError::Unauthorized) => {}
                                    Err(err) => toast::error(err.message()),
                                }
                            });
                        },
                        if downloading() {
                            Spinner {}
                        } else {
                            Icon { name: IconName::Download, class: "size-4" }
                        }
                        "Download CSV"
                    }
                } else {
                    span { class: DOWNLOAD_DISABLED, "aria-disabled": "true",
                        Icon { name: IconName::Download, class: "size-4" }
                        "Download CSV"
                    }
                }
            }
```

**Watch for.**
- `browser::navigate(path)` is the shared crate's helper for handing a
  `[WireFile]` address to the browser.
- Match `ApiError::Unauthorized` explicitly: the session-ended hook has
  already shown its notice and the frame is redirecting.

**See also.** "Offer each download as a button that refreshes the session
first" (the same behaviour as a component, one button per file); "Renew the
session before sending a long form".

### Generate a file on the backend as a declared [WireFile] download

**Also seen in.** the CSV export of `CodeBrix.WebPlatform/samples/WorkSite` (ReportsController.Export)

**When you want this.** The frontend needs a file the backend makes from the
signed-in user's data - an archive, a PDF, a workbook - and the browser should
save it. Declaring the action as a file gives the frontend generated functions
to build its address, read it as bytes or read it as a stream, with no
hand-written URL.

**The shape.** A controller action that answers GET, takes its inputs from the
query string, validates them into the standard error body, loads the rows,
hands them to a builder class that returns the file's bytes, and returns
`File(bytes, contentType, fileName)`. `[WireFile]` tells the mapper the answer
is a file, not JSON, so no `[ProducesResponseType]` is needed. WorkSite's CSV
export is the same shape, answering text (see "Declare a CSV export as a
[WireFile] action" in BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md). A generated document takes
the same steps; only the builder and the result change, as in this
WorkSite-flavoured example:

```csharp
// Pattern
/// <summary>The printable report: totals by client and every entry (CodeBrix.PdfDocCreate).</summary>
/// <param name="from">The first work date, inclusive; the first of the current month when absent.</param>
/// <param name="to">The last work date, inclusive; the end of the current month when absent.</param>
/// <param name="clientId">Only this client's entries.</param>
/// <param name="projectId">Only this project's entries.</param>
/// <param name="cancellationToken">Cancels the request.</param>
/// <returns>200 <c>application/pdf</c> as an attachment; 400 for invalid parameters.</returns>
[HttpGet("report.pdf")]
[WireFile]
public async Task<IActionResult> PrintableReport([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
    [FromQuery] Guid? clientId, [FromQuery] Guid? projectId, CancellationToken cancellationToken)
{
    var errors = new ValidationErrors();
    var (start, end) = Range(errors, from, to);
    if (errors.HasErrors)
    {
        return Invalid(errors);
    }

    var (summary, rows) = await LoadAsync(start, end, clientId, projectId, cancellationToken);
    var bytes = ReportPdf.Build(summary, rows, await OwnerAsync(cancellationToken));
    PrivateDownload.NoStore(Response);
    return File(bytes, ReportPdf.ContentType, ReportPdf.FileName(start, end));
}
```

The builders are plain static classes in a `Documents` folder of the API
project; each exposes its media type and the download's file name next to
the build method, so the action and the tests use the same constants:

```csharp
// Pattern
public const string ContentType = "application/pdf";

private const string TableText = "TableText";
private const string Figure = "Figure";

/// <summary>The download's file name.</summary>
/// <param name="from">The first date of the report.</param>
/// <param name="to">The last date of the report.</param>
/// <returns>The file name.</returns>
public static string FileName(DateOnly from, DateOnly to) => $"worksite-report-{from:yyyy-MM-dd}-to-{to:yyyy-MM-dd}.pdf";
```

**Watch for.**
- A `[WireFile]` action must answer GET and cannot read a body (AGENT-README,
  COMMON PITFALLS). Inputs that do not fit a query string need two actions: one
  that takes the body and answers an identifier, and the `[WireFile]` GET.
- The action name takes `<Name>Url`, `<Name>Bytes` and `<Name>Stream` in the
  same controller (the mapper reports a clash). The actions here are named for
  what the user gets (`PrintableReport`, `Workbook`), not after the builder
  classes.
- `File(bytes, type, name)` sends `Content-Disposition: attachment` with both
  `filename` and `filename*` (UTF-8); the CSV action writes the header by hand
  with `filename` only.

**See also.** "Keep one user's generated file out of every cache" in
BLUEPRINTS-SecurityAndAuth.md; BLUEPRINTS-BackendGeneratedDocuments.md (the
builders themselves: PDF, zip, Excel and CSV); AGENT-README.txt,
`[WireFile] / [WireFile(CanSeek = true)]`.

### Put the generated documents in a controller of their own under the same route

**When you want this.** The reports controller already answers the summary and
the CSV; adding five more file actions to it would mix two jobs. A second
controller on the same route prefix keeps the addresses together
(`/api/reports/...`) and gives the generated client a module of its own.

**The shape.** `ReportDocumentsController` carries `[Route("api/reports")]`,
`[ApiController]` and `[Authorize]` like the reports controller, and takes the
repositories it needs. The mapper names the generated module after the
controller (`report_documents`), so the frontend re-exports it beside
`reports`.

```csharp
// Pattern
/// <summary>
/// The signed-in user's report as generated files: a zip archive (built in memory, or written
/// into the response as it is made), a timesheet PDF, a printable report PDF and an Excel
/// workbook. Each is a GET the browser can fetch by address, answered as an attachment that is
/// never stored by a cache.
/// </summary>
[ApiController]
[Authorize]
[Route("api/reports")]
public sealed class ReportDocumentsController : WorkSiteControllerBase
{
    private readonly IReportRepository _reports;
    private readonly IUserRepository _users;

    /// <summary>Creates the controller.</summary>
    /// <param name="reports">Computes the reports.</param>
    /// <param name="users">Reads the signed-in user's name for the documents.</param>
    public ReportDocumentsController(IReportRepository reports, IUserRepository users)
    {
        _reports = reports;
        _users = users;
    }
```

The loading every document shares is one private method, so all files of a
range hold the same rows:

```csharp
// Pattern
private async Task<(ReportSummary Summary, IReadOnlyList<ExportRow> Rows)> LoadAsync(DateOnly start, DateOnly end,
    Guid? clientId, Guid? projectId, CancellationToken cancellationToken)
{
    var summary = await _reports.GetSummaryAsync(CurrentUserId, new ReportQuery
    {
        From = start,
        To = end,
        GroupBy = ReportGroupBy.Client,
        ClientId = clientId,
        ProjectId = projectId,
    }, cancellationToken);
    var rows = await _reports.GetExportRowsAsync(CurrentUserId, start, end, clientId, projectId, cancellationToken);
    return (summary, rows);
}
```

```rust
// Pattern
pub use crate::generated::api::{auth, clients, dashboard, meta, projects, report_documents, reports, time_entries};
```

**Watch for.**
- The build program's own test that lists the mapped controllers by name needs
  the new one (`"ReportDocuments"`).
- After changing the contract, run the build program's `generate` (or any
  build) so `src/generated/api.rs` gains the new module; the frontend does not
  compile against it before.

**See also.** "Gather the generated client under one api module" (the
re-export line this extends); "Check what the generator writes for the
contract in the build program's tests".

### Answer a bad request with the error body, never with a half-made file

**When you want this.** Every generated download that takes inputs. The
frontend's generated client turns every error answer into an `ApiError`,
reading the standard problem body; a browser following the address should get
a 400, not a file that will not open.

**The shape.** Validation runs first and returns `Invalid(errors)` (the
`validation_failed` problem body). Everything that can fail with an error
answer - validation, loading - happens before the first byte of the file, and
the file headers are set only on the success path. Every file action of the
reports calls the same range helper first (see "Default a missing date range
and check its order in one helper" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md), and one test case per file
proves that a reversed range gets the error body and no attachment:

```csharp
// Pattern
[Theory]
[InlineData("export.zip")]
[InlineData("export-streamed.zip")]
[InlineData("timesheet.pdf")]
[InlineData("report.pdf")]
[InlineData("export.xlsx")]
public async Task an_invalid_range_answers_the_contract_error_body_not_a_file(string file)
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await TestUsers.RegisterAsync(client);

    //Act
    var response = await client.GetAsync($"/api/reports/{file}?from=2026-11-30&to=2026-11-01");

    //Assert
    (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation_failed")).ErrorFields().Should().Equal("to");
    response.Content.Headers.ContentDisposition.Should().BeNull();
}
```

**Watch for.** A streamed file (see "Stream a zip archive into the response as
it is made" in BLUEPRINTS-BackendGeneratedDocuments.md) cannot turn into an error answer once its first byte is sent;
that is why its data is loaded before the headers are set.

### Build every download link from the generated _url functions

**When you want this.** A page offers several files of the same data. Each
`[WireFile]` action has its own generated query type and `<name>_url`
function; the page should not write any address by hand.

**The shape.** The page's filter type (from the sample's `api/ext.rs`) gains
one method that maps a small enum of the offered files to the generated
`_url` calls, with the same four query values for all; a native unit test pins
the addresses. What the generator writes for one of the actions (generated
build output, shown to show its shape):

```rust
// Pattern
/// The query-string values of [`workbook`].
#[derive(Clone, Debug, Default, PartialEq)]
pub struct WorkbookQuery {
    pub from: Option<Date>,
    pub to: Option<Date>,
    pub client_id: Option<String>,
    pub project_id: Option<String>,
}
// ...
/// The address of `GET /api/reports/export.xlsx` (needs sign-in), a file for the browser to fetch.
pub fn workbook_url(query: &WorkbookQuery) -> String {
    // ...
}
```

The application's side:

```rust
// Pattern
    /// The same-origin link of one generated report file. Each file is its own [WireFile]
    /// action with its own generated query type; the four values are the same for all of them.
    pub fn file_href(&self, file: ReportFile) -> String {
        let (from, to) = (Some(self.from), Some(self.to));
        let (client_id, project_id) = (self.client_id.clone(), self.project_id.clone());
        match file {
            ReportFile::Csv => self.export_href(),
            ReportFile::Zip => report_documents::export_zip_url(&ExportZipQuery { from, to, client_id, project_id }),
            ReportFile::StreamedZip => {
                report_documents::streamed_zip_url(&StreamedZipQuery { from, to, client_id, project_id })
            }
            ReportFile::Timesheet => {
                report_documents::timesheet_url(&TimesheetQuery { from, to, client_id, project_id })
            }
            ReportFile::Pdf => {
                report_documents::printable_report_url(&PrintableReportQuery { from, to, client_id, project_id })
            }
            ReportFile::Workbook => report_documents::workbook_url(&WorkbookQuery { from, to, client_id, project_id }),
        }
    }
}

/// The files the reports page offers for download.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ReportFile {
    Csv,
    Zip,
    StreamedZip,
    Timesheet,
    Pdf,
    Workbook,
}

impl ReportFile {
    /// The files in the order the page lists them (the streamed zip is the same file as `Zip`).
    pub const OFFERED: [ReportFile; 5] =
        [ReportFile::Csv, ReportFile::Workbook, ReportFile::Pdf, ReportFile::Timesheet, ReportFile::Zip];

    /// The button text.
    pub fn label(self) -> &'static str {
        match self {
            ReportFile::Csv => "CSV",
            ReportFile::Zip | ReportFile::StreamedZip => "Zip archive",
            ReportFile::Timesheet => "Timesheet PDF",
            ReportFile::Pdf => "Report PDF",
            ReportFile::Workbook => "Excel workbook",
        }
    }
}
```

```rust
// Pattern
fn report_filter_builds_every_file_link_with_the_same_query() {
    let filter = ReportFilter {
        from: Date::parse("2026-11-01").unwrap(),
        to: Date::parse("2026-11-30").unwrap(),
        group_by: GroupBy::Client,
        client_id: Some("c1".into()),
        project_id: None,
    };
    let query = "?from=2026-11-01&to=2026-11-30&clientId=c1";
    assert_eq!(filter.file_href(ReportFile::Csv), format!("/api/reports/export.csv{query}"));
    assert_eq!(filter.file_href(ReportFile::Zip), format!("/api/reports/export.zip{query}"));
    assert_eq!(filter.file_href(ReportFile::StreamedZip), format!("/api/reports/export-streamed.zip{query}"));
    assert_eq!(filter.file_href(ReportFile::Timesheet), format!("/api/reports/timesheet.pdf{query}"));
    assert_eq!(filter.file_href(ReportFile::Pdf), format!("/api/reports/report.pdf{query}"));
    assert_eq!(filter.file_href(ReportFile::Workbook), format!("/api/reports/export.xlsx{query}"));
}
```

**Watch for.** `<name>_bytes` and `<name>_stream` exist for the same actions;
use them when the page's own code needs the file (they go through the shared
client: session refresh, problem bodies as `ApiError`). For a file the user
saves, hand the address to the browser.

**See also.** "Build a download link for a file action from the generated URL
function" (the one link WorkSite's reports page builds, which `file_href`
reuses for the CSV); "Offer each download as a button that refreshes the
session first".

### Offer each download as a button that refreshes the session first

**Also seen in.** the CSV button of `CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs`

**When you want this.** Several downloads that need sign-in. A browser
following an address cannot renew an expired access cookie: the download
would fail with a 401. WorkSite's CSV button first makes one cheap signed-in
call (the shared client refreshes the session on a 401), then navigates (see
"Download a file from the backend after making sure the session is fresh").

**The shape.** The same behaviour as a component, so a row of buttons - one per
file - each has its own busy state. `browser::navigate` sends the browser to
the same-origin address; the answer is an attachment, so the page stays where
it is.

```rust
// Pattern
/// One download button. A plain link cannot renew an expired session, so the button makes sure
/// the session is fresh first (the client refreshes on 401), then lets the browser fetch the
/// file: the answer is an attachment, so the page stays where it is.
#[component]
fn DownloadButton(href: String, label: String) -> Element {
    let mut downloading = use_signal(|| false);
    rsx! {
        button {
            r#type: "button",
            class: DOWNLOAD,
            disabled: downloading(),
            "aria-busy": if downloading() { "true" } else { "false" },
            onclick: move |_| {
                if downloading() {
                    return;
                }
                let href = href.clone();
                downloading.set(true);
                spawn(async move {
                    let fresh = api::auth::me().await;
                    downloading.set(false);
                    match fresh {
                        Ok(_) => browser::navigate(&href),
                        Err(ApiError::Unauthorized) => {}
                        Err(err) => toast::error(err.message()),
                    }
                });
            },
            if downloading() {
                Spinner {}
            } else {
                Icon { name: IconName::Download, class: "size-4" }
            }
            "{label}"
        }
    }
}
```

```rust
// Pattern
    let file_hrefs: Option<Vec<(ReportFile, String)>> = current
        .as_ref()
        .ok()
        .map(|f| ReportFile::OFFERED.iter().map(|&file| (file, f.file_href(file))).collect());
    // ...
                div { class: "flex flex-wrap gap-2",
                    if let Some(files) = file_hrefs {
                        for (file, href) in files {
                            DownloadButton { key: "{file.label()}", href, label: file.label() }
                        }
                    } else {
                        // ... the same labels as disabled spans while the date range is invalid
                    }
                }
```

**Watch for.**
- `Err(ApiError::Unauthorized)` gets no toast: the shared client has already
  told the application the session ended (its session-ended hook runs).
- Navigating to an attachment does not unload the page; a file the server
  answers inline (shown in the tab) would replace the application.

**See also.** "Build every download link from the generated _url functions"
(where `file_hrefs` comes from).
