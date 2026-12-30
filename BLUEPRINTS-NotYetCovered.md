# CodeBrix.WebPlatform Blueprints: Not yet covered by a sample

This file lists the topics that the applications of this repository -
WorkSite, ApplicationSplitter and SoundAndPicture - do not demonstrate yet,
so a reader looking for one of them knows the gap is known rather than
hidden in another file. It holds no recipes. Where an AGENT-README documents
a topic, the item names its section; where a `// Pattern` recipe in these
blueprints already shows the technique, the item is left out or points to
that file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Related blueprints

- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - what an application is made of, the place to start
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program options the samples do set
- [BLUEPRINTS-RobotsAndSitemap.md](BLUEPRINTS-RobotsAndSitemap.md) - `robots.txt` and the sitemap, as patterns
- [BLUEPRINTS-PrerenderedPages.md](BLUEPRINTS-PrerenderedPages.md) - prerendered pages, as patterns
- [BLUEPRINTS-FilesAndFileSources.md](BLUEPRINTS-FilesAndFileSources.md) - the files and file sources the samples do serve
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the sign-in, session and header rules the samples do show
- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - the database access the samples do show
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - the packaged Tailwind as the samples use it
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - shrinking, measuring and caching as the samples do it
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - the local container deployment the WorkSite sample does show

---

## Not yet covered by a sample

**The backend and its contract**

- A page of the developer's own, or a file that replaces a built one, served
  from `wwwroot/`, and which folder wins when an address is in both
  (`FilePrecedence`: `FrontendFilePrecedence.BuiltFrontendWins` or
  `WebRootWins`), including a page of your own at "/" when every application
  has a name (the AGENT-README section THE BUILT FRONTEND FOLDER AND wwwroot/
  documents it).
- A file type the backend does not know yet, added to
  `StaticFileContentTypes` (the AGENT-README section THE BUILT FRONTEND FOLDER
  AND wwwroot/ documents it).
- One of the platform's standard answers switched off so the application can
  give its own: `AnswerUnknownApiRoutes`, `AddProblemBodiesToStatusCodes`,
  `AnswerModelBindingFailures`, `SendSecurityHeaders` (the AGENT-README
  section BACKEND API REFERENCE: THE OPTIONS documents it).
- The request marker taken from somewhere other than the backend's own
  assembly, with `PlatformBackendOptions.RequestMarker` or `BackendAssembly`
  (the AGENT-README section BACKEND API REFERENCE: THE OPTIONS documents it).
- The applications handed to the backend in code
  (`UsePlatformBackend(app, FrontendApplicationSet)`) instead of read from the
  manifest, and a backend that serves the API only
  (`ServeFrontendApplications = false`) (the AGENT-README section BACKEND API
  REFERENCE: THE TWO CALLS documents it).
- A limit on the size of a request body (`MaxRequestBodySize`,
  `[RequestSizeLimit]`), answered below /api with 413 and the standard error
  body (the AGENT-README section BACKEND API REFERENCE: THE ERROR BODIES
  documents it).
- Changing what the generator writes with `RustTemplates`, starting from
  `RustTemplates.BuiltIn(name)` and passed in through
  `RustClientOptions.Templates` (the AGENT-README section BACKENDMAPPER API
  REFERENCE: WRITING THE RUST CODE documents it, under CHANGING WHAT IS
  WRITTEN: TEMPLATES).
- Generating the client and writing out the shared crate by hand, without
  `MaterializeAsync`: `BackendMapper.Map`, `RustClientGenerator.Generate` and
  `WriteTo`, `SharedRustCrate.ExtractTo`, and `BackendMapOptions.ReferencePaths`
  for a backend whose referenced assemblies are not beside it (the
  AGENT-README sections BACKENDMAPPER API REFERENCE: MAPPING and
  FRONTENDBUILDER API REFERENCE: THE SHARED RUST CRATE document it).
- Work the backend does in the background beyond timers held in memory: a
  queue, or a job that runs on a schedule.
- Logging configuration beyond start-up messages, such as request logging.

**Live updates, files and generated documents**

- A session refresh of the application's own for the SignalR client
  (`signalr::configure(SignalRConfig { refresh: .. })`,
  `signalr::set_negotiate_headers`) (the AGENT-README section FRONTENDBUILDER
  API REFERENCE: THE SHARED RUST CRATE documents it, under the SignalR
  client's set-up).
- A file source shipped in an add-in package that references the Core
  library only, served by the backend through one
  `[assembly: WireFileSource(typeof(...))]` line; and one file source type
  declared twice under two names with different access (the AGENT-README
  section FILE SOURCES documents it).
- A page that fetches a file source's files through the generated functions:
  `list()` with `FileSourceEntry`, `url(name)` for an image's address, `bytes`,
  and `stream_from` for a long file (the AGENT-README section FILE SOURCES
  documents it, under THE GENERATED CLIENT).
- Telling the two failures of a ranged request apart in the page:
  `is_range_not_supported()` and `is_range_not_satisfiable()` (the
  AGENT-README section FRONTENDBUILDER API REFERENCE: THE SHARED RUST CRATE
  documents it, under FILES IN PIECES AND IN PARTS).
- The application's typeface served from a `[WireFile]` action rather than
  from the fixed-name assets folder (the AGENT-README section FONTS documents
  it).
- Taking the site down for maintenance with the offline file
  (`app-offline.html` in `wwwroot/`, with its own stylesheet and images beside
  it) and bringing it back by deleting the file, with no restart (the
  AGENT-README section THE OFFLINE FILE documents it). The page's side - a
  call that answers "offline" - is in BLUEPRINTS-SecurityAndAuth.md.
- A generated PDF shown in the browser tab (an inline answer rather than a
  download), and what the site's security headers mean for the browser's PDF
  viewer.
- Password-protected zip archives; charts, tables and conditional formatting
  in a workbook; pictures in a PDF.

**The frontend**

- A newer browser interface whose web-sys declarations the platform has
  released (gamepad rumble, wake lock, the asynchronous clipboard and others),
  switched on by naming its web-sys cargo feature
  (`PlatformCrates.ReleasedWebSysFeatures` lists them) (the AGENT-README
  section THE PLATFORM'S CRATES documents it, under WEB-SYS: THE RELEASED
  DECLARATIONS).
- Reading XML in the frontend with the platform's `roxmltree` crate, and
  compressing or decompressing DEFLATE, zlib and gzip data with its `flate2`
  crate (the AGENT-README section THE PLATFORM'S CRATES documents them).
- Structured data and link previews for search engines and social sites
  (JSON-LD, Open Graph elements), and one page in several languages with links
  between them; head elements themselves are in BLUEPRINTS-PrerenderedPages.md.
- Pages created between two builds of the site, brought into the sitemap or
  prerendered without a new release build.
- Preferences remembered in the browser's storage between visits (a list's
  grouping, a page size), and state several applications of one site share
  that way.
- Optimistic updates: changing the page before the server has answered, and
  putting it back when the server refuses.
- Text, dates and money formatted for a culture other than English.
- Keeping keyboard focus inside an open dialog (a focus trap).

**Styling**

- A light/dark switch the visitor chooses, or a theme that follows the
  system's colour scheme.
- Running the packaged Tailwind program from a build program of your own
  (`TailwindTool.GetExecutablePath()`, `GetToolDirectory()`, its `-i`, `-o`,
  `--minify` and `--watch` arguments, the `TailwindTool.Sha256` check), and
  listing its source archives (`TailwindSources.All`) (the
  CodeBrix.WebPlatform.Styling AGENT-README sections CORE API REFERENCE and
  COMPLETE EXAMPLES document it).
- Referencing the Styling package of the build machine directly, for a build
  program that brings its own dx and wasm-bindgen and no host-tools package
  (the CodeBrix.WebPlatform.Styling AGENT-README section INSTALLATION
  documents it).
- `GenerateMissingStylesheet = false`, so the materialize step does not write
  a missing stylesheet, and the result's `StylesheetOutcome` and
  `StylesheetMessage` (the AGENT-README section FRONTENDBUILDER API REFERENCE:
  BUILDING A FRONTEND documents it, under STEP 2).

**Data and security**

- A backend behind a reverse proxy that rewrites the client's address:
  forwarded headers, and rate limits partitioned by the visitor's real
  address rather than the proxy's.
- Optimistic concurrency: a row version compared on update, answered with a
  conflict when it no longer matches.
- PostgreSQL column types beyond the basics - json and jsonb, arrays,
  PostgreSQL enums, composite and range types - and a list of values passed
  as one array parameter (`= ANY(@ids)`) (the CodeBrix.PostgresClient
  AGENT-README section TYPE MAPPING documents it).
- Transactions beyond the default: other isolation levels, savepoints, and a
  retry when the server reports a serialization failure or a deadlock (the
  CodeBrix.PostgresClient AGENT-README section TRANSACTIONS documents it).
- Several result sets from one command, and large results read row by row
  with a reader.
- Bulk loading with binary COPY or a batch of statements.
- LISTEN and NOTIFY (the CodeBrix.PostgresClient AGENT-README section
  NOTIFICATIONS documents it), several database hosts in one connection
  string (its section MULTI-HOST), and an encrypted connection to the database
  (its section CONNECTION STRINGS).
- Redis beyond a cache and publish/subscribe: distributed locks, streams with
  consumer groups as a work queue, and server-side scripts (the CodeBrix.Redis
  AGENT-README sections DISTRIBUTED LOCKS and SCRIPTING document them).

**Testing**

- Browser tests of an application's pages: the CodeBrix.WebPlatform.PlayTest
  repository's blueprints cover them.
- Unit tests of the frontend's components themselves, beyond the pure
  functions and hub handling they use.
- A page's behaviour when the hub misbehaves, tested with the fake hub's
  `require_sign_in_failure`, `refuse_connections`, `silence`, `never_answer`
  and `refused_sockets()`, with time moved by `advance` (the AGENT-README
  section FRONTENDBUILDER API REFERENCE: THE SHARED RUST CRATE documents it,
  under TESTING WITH THE FAKE HUB).
- Code that reads files in pieces, fed in a test with
  `ByteStream::from_pieces(...)` (the AGENT-README section FRONTENDBUILDER API
  REFERENCE: THE SHARED RUST CRATE documents it, under FILES IN PIECES AND IN
  PARTS).
- A test of a file upload.
- SilverAssertions' assertions on an HTTP response
  (`response.Should().HaveStatusCode(...)`), assertion scopes, and
  object-graph equivalence against a C# object (the SilverAssertions
  AGENT-README documents them).
- xUnit v3's skipped and explicit tests, traits, test output and collection
  fixtures.

**Building, splitting, shrinking and deploying**

- `Shrink = true` to shrink a Debug build, `Shrink = false` to leave a Release
  build unshrunk, and wasm-opt's level chosen with `[web.wasm_opt]` in the
  frontend's Dioxus.toml (the AGENT-README section SHRINKING documents it).
- Shrinking a WebAssembly file outside dx with `WasmShrinkTool.ShrinkAsync`
  and `WasmShrinkOptions` (`Level`, `KeepDebugInfo`, `AdditionalArguments`),
  with `IsAvailable` checked first; `RunAsync` for arguments of your own,
  `PrependToPath` to hand wasm-opt to another tool, and
  `GetToolDirectory(runtimeIdentifier)` to copy it into a build container (the
  CodeBrix.WebPlatform.WasmShrink AGENT-README sections CORE API REFERENCE and
  COMPLETE EXAMPLES document it).
- The built files' compressed copies chosen with `CompressOutput`
  (`FrontendCompression`) and `CompressibleExtensions`, and what was written
  read from `result.Compression` (the AGENT-README section COMPRESSION: THE
  BUILT FILES AND THE BACKEND'S ANSWERS documents it).
- The platform's compression switched off behind a reverse proxy or a CDN that
  compresses (`CompressOutput = FrontendCompression.None`,
  `ServePrecompressedFiles = false`, `CompressResponses =
  ResponseCompression.None`) (the AGENT-README section COMPRESSION: THE BUILT
  FILES AND THE BACKEND'S ANSWERS documents it, under BEHIND A PROXY THAT
  COMPRESSES).
- A NuGet package of your own that brings a crate bundle: Core only, one zip
  of crates and one registration call that hands a `CrateBundle` to
  `CrateBundles.Register` (the AGENT-README section CRATE BUNDLES documents
  it, under WRITING A PACKAGE THAT BRINGS A BUNDLE).
- dx and wasm-bindgen builds of your own through `DxPath` and
  `WasmBindgenPath`, and dx started by hand with the libgit2 library on its
  loader path (`Libgit2Directory`) (the AGENT-README sections HOST TOOLS and
  DX NEEDS libgit2 document it).
- Build output a repository committed before it ignored itself, taken out of
  git's index (the AGENT-README section GIT: WHAT IS BUILD OUTPUT documents
  it).
- A production deployment beyond a local Compose pair: a real certificate, a
  reverse proxy in front, an image registry, secrets from a secret store, a
  health check on the web container itself, and an image built from source in
  a multi-stage Dockerfile.
- Backing up and restoring the database volume, and moving to another
  PostgreSQL major version.
- A backend that waits and tries again at start-up while the database is not
  reachable yet, rather than relying on Compose's start order.

**Sound and pictures**

- A sound file served without ranges and streamed from its start
  (`StreamFile::StartToEnd`), an offset between sound and picture the visitor
  sets (`set_application_offset`), and stopping sounds cued at a clock's
  points (the CodeBrix.WebPlatform.Audio AGENT-README section THE FRONTEND
  SIDE documents them).
