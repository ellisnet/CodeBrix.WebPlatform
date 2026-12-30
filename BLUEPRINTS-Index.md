# CodeBrix.WebPlatform Blueprints

These blueprints are a set of how-tos for building web applications with
CodeBrix.WebPlatform. A CodeBrix.WebPlatform application is a C#/.NET
backend - an ordinary ASP.NET Core application that serves REST controllers
and SignalR hubs and renders no UI - one or more frontend applications written
in Rust and compiled to WebAssembly, with as little JavaScript as possible (the
only JavaScript in the page is the glue the Rust toolchain generates), and a
small .NET build program that ties them together. The framework is designed to
need no Node.js: nothing in it uses, installs or talks to Node.js.

The blueprints are drawn from the three sample applications in this
repository. WorkSite is a complete signed-in business application: a
PostgreSQL database, sign-in with sessions, lists, forms and a dashboard, live
updates over hubs, file downloads, a full test suite and a Docker deployment.
ApplicationSplitter cuts one site into three frontend applications behind one
backend, and splits one of them into pieces the browser downloads when they
are needed. SoundAndPicture uses the WebGpu graphics add-in and the Audio
add-in together: the two never name each other and meet only in the
platform's shared timeline, page by page, with a self-test that runs in the
page.
Each blueprint says when you want it, gives the code, and names the files it
came from, so you can open the real thing and read the rest of it. In a few
places where a sample of another CodeBrix.WebPlatform.* repository shows a
subject more fully, the block comes from that sample and names its
repository. The blueprints are grouped into files by topic, and this index is
where to start: pick the file that covers what you are building, or go to the
full recipe list below and jump straight to the one you need.

The blueprints are written in the shape the platform teaches. The backend's
controllers and hubs ARE the contract: their attributes declare everything,
and nobody writes a contract document or the frontend's API client by hand.
The backend references the Backend library, whose one services call and one
pipeline call bring the platform's plumbing - serving the built frontends,
the standard error body, the request marker and Origin checks, the security
headers, file sources and compression. The build program calls the
FrontendBuilder, which reads the compiled backend through BackendMapper,
writes the typed Rust client every frontend calls it with, materializes the
shared crate and the platform's crates so plain cargo works offline, and
builds, serves or measures each frontend; its host-tools package brings dx,
wasm-bindgen, the packaged Tailwind of the Styling add-in and wasm-opt of the
WasmShrink add-in, so nothing is installed by hand. A frontend is a Dioxus
application that makes one set-up call and then uses the generated client,
the generated hub client and the shared crate's browser helpers; the frontend
add-ins (WebGpu, Audio, GameEngine, Plotter) arrive as crate bundles the
build program registers.

A code block introduced by a `// From` comment (`# From` or `<!-- From -->`
in files with another comment form) is verbatim from the file it names. A
block introduced by `// Adapted from` was trimmed or recast - a version
elided, lines joined - and the file it names is the original; a block of code
the generator writes is shown that way only to show what the generator
produces. A block introduced by `// Pattern` shows a technique no application
in this repository demonstrates: it is illustrative, keeps the platform's
real types and calls, and names no source file. Packages are referred to by
library or add-in name rather than by package identifier or version. The
application's own project file is the source of truth for the exact package
it references.

The add-ins have blueprints of their own in their repositories
(CodeBrix.WebPlatform.WebGpu, CodeBrix.WebPlatform.Audio,
CodeBrix.WebPlatform.GameEngine, CodeBrix.WebPlatform.Plotter and
CodeBrix.WebPlatform.PlayTest); the Styling and WasmShrink add-ins have none,
and their recipes are here. Topics that no sample demonstrates yet are listed
in BLUEPRINTS-NotYetCovered.md.

## The blueprint files

**Start here**

- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - What an application is made of and how it starts: the backend's Program with the platform's services call and pipeline call in order, a frontend's small main.rs with the one set-up call, the root component that sets the platform up first, a panic reported on the console, and the start address kept before the router rewrites it.
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - How an application is laid out on disk and built: one solution for the backend, its libraries, the build program and the tests; the backend project file; the frontend's Cargo.toml, Dioxus.toml and index.html; build output that ignores itself in git; and the build program - its host-tools package, options, commands and exit codes, the machine check, the materialize step that makes cargo work offline, the add-ins' crate bundles, the development server - with every sample's build program compared side by side.

**The backend and its contract**

- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - The REST contract from both ends: controllers whose attributes declare everything the generator needs, the request marker declared once, a health probe kept out of the client, the generated Rust client gathered under one module and extended with traits, calling it from a page, the standard error body and validation, and offering downloads in the page.
- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - A catalogue of the kinds of REST action and what the generated client makes of each: the ways a success answer is declared, anonymous reads, optional and required query values, filter classes, enums and dates in the address, route values and templates, create, replace, patch and delete with their 201, 200 and 204 answers, and whole and partial file answers.
- [BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md) - The classes that cross the wire and how each .NET type arrives in Rust: required and optional members, wire classes that keep server-only fields on the server, renames and exclusions, a generic page model, dictionaries and free-form JSON, enums as names or numbers, dates and instants, decimals and the type map.

**Live updates and files**

- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - SignalR hubs from the declaration to the page: a hub with its path and typed client interface, the one registration extension and the mapping, the generated hub client, connecting from the signed-in frame, telling the client when the session starts and ends, the connection's state, a first value asked for at once, hub calls and their errors, and a fake hub for tests.
- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - What travels over a hub: messages pushed on a beat or from a background service to everyone, to one user's tabs, to one sign-in session or to groups; reloading exactly the lists a change touched; late messages that must not undo newer state; groups joined again after a reconnect; streams read item by item with a Cancel that stops the work; and change notices relayed between backend instances through Redis.
- [BLUEPRINTS-FilesAndFileSources.md](BLUEPRINTS-FilesAndFileSources.md) - The files an application is made of and the files its backend hands out: the stylesheet, icon and meta tags as dx assets, hashed images, fonts preloaded or served once for every application, an assets library with an index of files by name, content type and entity tag, a compact binary answer built from checked JSON, pictures rendered ahead of time for a browser without WebGPU, file sources of the backend's own with access rules, and compressing the JSON answers.
- [BLUEPRINTS-BackendGeneratedDocuments.md](BLUEPRINTS-BackendGeneratedDocuments.md) - Files the backend builds from one user's data and the page downloads: the document libraries and the application's own fonts in the backend project, a CSV export, zip archives in memory or streamed into the response, fixed-layout and flowing PDF reports with page footers and tables across pages, and Excel workbooks with typed cells, a frozen filtered head row, measured column widths and formulas.

**The frontend: structure, routing, state, components and styling**

- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - Which page shows and how the visitor moves: the route enum with one or two layouts, a typed catch-all route and the not-found pages, query strings carried into fields, the opened address kept before the router rewrites it, router links within an application and plain anchors between applications, and content-driven routes with next and previous pages.
- [BLUEPRINTS-RobotsAndSitemap.md](BLUEPRINTS-RobotsAndSitemap.md) - How a site tells search engines which pages it has: `robots.txt` and the sitemap switched on in the build program or its project file, the `Sitemap` derive and the markings on a route enum with exactly what the build writes for them, whole signed-in applications and child routers, the one backend class that lists the pages of dynamic routes, and the build's report, its limits and what stops it.
- [BLUEPRINTS-PrerenderedPages.md](BLUEPRINTS-PrerenderedPages.md) - Pages whose text is in the HTML the server sends, and to which the application is then attached: switching it on, starting a frontend that also runs on the build machine, leaving open what only the visitor's browser knows - the date, the window, WebGPU, who is signed in - classes in place of inline styles, a backend that starts quietly for the build, the report of skipped pages, what a visitor gets, a page drawn afresh in place, real 404 answers, and the browser test of every page.
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - Where a frontend keeps its state and how backend data reaches the page: the signed-in session and short notices in global signals, resources through the generated client with loading, failed, empty and full states, filters feeding a memo that builds the request, previous results kept on screen while new ones load, dates and ranges as pure tested functions, context shared by a layout, and state that lives across lazily loaded pieces and render loops.
- [BLUEPRINTS-ComponentsAndForms.md](BLUEPRINTS-ComponentsAndForms.md) - The pieces a page is built from: responsive signed-in, console and public frames with a skip link, cards, page headers, badges, inline SVG icons and a logo, loading, empty and error states, toasts in a live region, modals and confirmations, accessible form fields and controls, one form for new and edit, charts drawn in markup under a strict Content-Security-Policy, and loading overlays, carousels and scene windows for pages with pictures.
- [BLUEPRINTS-ListsFiltersAndDashboards.md](BLUEPRINTS-ListsFiltersAndDashboards.md) - Pages that show many items of one kind: a date-range filter with presets, choices that narrow with another filter, a pager over a paged backend list, stacked cards on a phone and a table on a wider screen, row actions with a busy marker, empty lists that point at what is missing, add, edit and delete dialogs driven by one enum, and a dashboard built from one summary request.
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - How a frontend is styled with the packaged Tailwind of the Styling add-in: writing tailwind.css, what the build does with it, the stylesheet under a Content-Security-Policy with no inline styles, class names written out in full so the scanner finds them, the application's own typeface, a fixed light or dark theme per application, wide tables on narrow screens, and a design system: one theme file shared by several frontends, tokens, motion, a palette mirrored in Rust and a specimen page.
- [BLUEPRINTS-BrowserInterop.md](BLUEPRINTS-BrowserInterop.md) - Reaching the browser directly from Rust through web-sys without any JavaScript of the application's own: what the shared crate's browser helpers already offer, the page language and body classes, a scroll lock, animation frames and timers, console lines and the title for a run with no screen, visibility and element positions, reduced motion, and full screen.

**Data and security**

- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - The .NET libraries behind the API: a wire library, a data library and the API project, one settings class per configuration section checked once at start-up with every problem listed, small services such as a local time with a fallback and CSV a spreadsheet cannot run as a formula, and content kept in JSON files embedded in a library and read strictly.
- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - A PostgreSQL database through the CodeBrix.PostgresClient library: one data source per application, repositories scoped to the signed-in user with composite keys that keep users' rows apart, reading, writing, values and dates, catching server errors by their SQLSTATE, and the schema - created, versioned with embedded scripts at start-up, seeded and reported by the health probe.
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - A Redis cache in front of the database through the CodeBrix.Redis library: optional settings, one connection multiplexer, a decorator on the repository's own interface, one hash per user so a user's cache is forgotten in one delete, JSON values with their expiry set in the same transaction, and invalidation when data changes.
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - Signing in, staying signed in and signing out, and the rules every answer follows: access and refresh tokens in HttpOnly cookies, sessions checked on every request, passwords checked without revealing usernames, refresh tokens hashed and rotated, the session-refresh action, sign-out in every tab, rate limits, every record scoped to its user, the request marker and the development server's hub origin, the Content-Security-Policy WebAssembly needs, private files kept out of caches, and the sign-in pages, safe return paths and sign-in across applications in the frontend.

**Testing**

- [BLUEPRINTS-Testing-ProjectsAndAssertions.md](BLUEPRINTS-Testing-ProjectsAndAssertions.md) - The ground every .NET test stands on: one test project per library and one for the API, xUnit v3 with SilverAssertions on Microsoft.Testing.Platform, the naming the samples follow, assertion and xUnit idioms, and a table of what each sample in the family tests.
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - Testing the backend through its real pipeline: a WebApplicationFactory with a fake built frontend or Kestrel on a free port, a client with its own cookie jar and the request marker, each kind of endpoint, the built frontend served, sign-in, cookies, security headers and rate limits, hubs, and a test clock in place of the system clock.
- [BLUEPRINTS-Testing-DatabaseContainers.md](BLUEPRINTS-Testing-DatabaseContainers.md) - Running tests against a real PostgreSQL server the test run starts and removes through the CodeBrix.Docker library: failing (never skipping) without Docker, the image pulled only when missing, a container with a free port and a health check, one database per test class, and the data layer tested against it.
- [BLUEPRINTS-Testing-MockingBasics.md](BLUEPRINTS-Testing-MockingBasics.md) - Unit tests with the CodeBrix.TestMocks library in a project that needs no Docker: what to mock, matching and capturing arguments, successive answers, failures on cue, verifying calls, strict mocks, call order, a mocked logger, `[AutoMockData]`, and effects that arrive on another thread.
- [BLUEPRINTS-Testing-ControllersHubsAndSeams.md](BLUEPRINTS-Testing-ControllersHubsAndSeams.md) - Unit tests of controllers, hubs and senders built with `new`: an interface on a concrete dependency, a stopped or stepped `TimeProvider`, a `Random` passed in, a signed-in user without a token, an action's branches and its error body, and hubs with a mocked caller context, typed clients and `IHubContext`.
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - Testing what the backend produces and what the application ships: zip archives, PDFs and workbooks read back, downloads that need sign-in and hold only the user's data, a Redis cache against a throw-away server, embedded content, the palette and theme tokens kept equal, fonts, scene budgets, and which pieces a page downloads.
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - Testing everything around the backend: the build program's test project mapping the real contract and checking options and a real materialize, rules guarded by reading files, native cargo tests of a frontend's pure code, backend asset libraries, and in-page self-tests switched on from the address.
- [BLUEPRINTS-Testing-FrontendNativeAndInPage.md](BLUEPRINTS-Testing-FrontendNativeAndInPage.md) - Testing a frontend's subtle Rust code natively and making its pictures repeatable: maths and geometry tests, drawing code that reaches the browser through one host module so a native crate compiles the same files, an address that opens a scene at a fixed moment, and a sweep of every version through the renderer.

**Building, splitting and deploying**

- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - Cutting one site into several frontend applications behind one backend: what it saves and costs, listing the applications once in the build program, a backend that serves them all from the build's manifest, base paths, building all or one, one generated client and one vendor folder for all, moving between applications, and code shared between them.
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - Cutting one frontend application into a main file and pieces downloaded when first needed: which applications to split and what must stay in the main file, the two switches, every route a piece, splitting by hand with a lazy loader, `#[wasm_split]` and lazy components, where shared code lands, heavy engines behind one loader, comparing with an unsplit build, and what each sample puts behind split points.
- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - What a split application shows while its pieces are on the way and how to shorten the wait: the layout kept on screen with a loading panel, a button whose first press downloads its piece, optional parts, loading stages reported to the page, a delayed loading overlay, what the page sees when a piece does not arrive, and pieces downloaded ahead of need.
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - What happens between the compiler and the browser and how to measure it: the release profile, wasm-opt through the WasmShrink add-in and when a build is shrunk, the order of the build's steps, the size report and a profiling build, a size table with compressed sizes, download budgets held in tests, cache headers that hashed names allow, stable names between builds, and the notices a built site serves.
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - Running an application in Docker as WorkSite does: one build-program command from a fresh clone to a site answering over HTTPS, the Docker check, the settings file with random secrets, the development certificate, the image built from the published backend, the Compose file with a private database and a backend that waits for it, a cache container, and probing, logs, upgrades and running without containers.

**Graphics, animation and sound**

- [BLUEPRINTS-GpuInContentPages.md](BLUEPRINTS-GpuInContentPages.md) - GPU pictures inside pages that are mostly text: pictures only where WebGPU works with a panel elsewhere, a canvas with its layer and the page's clock, small scenes through one SpriteBatch layer, input taken by the layer, lost devices noticed, a 3D centrepiece, and animated drawings and ornaments laid over still pictures.
- [BLUEPRINTS-SoundAndPictureInStep.md](BLUEPRINTS-SoundAndPictureInStep.md) - Pictures and sound kept in step through the platform's shared timeline: one audio engine registered as the timeline's clock, a canvas clock as its controller, a transport whose pause, seek and speed move both, the engine ticked from the frame loop, the audio-start button, music streamed in ranges and short sounds cued at named points, a visualizer and a moving sound source, and checks that it all holds.
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - The structure of a data-driven real-time 3D application on the WebGpu add-in: an engine module with a drawing core free of browser code, scenes the backend describes, a byte cache with a budget, loading stages, the scene's lifetime and the no-WebGPU path, the frame and its passes, clocks, cameras, lights, glows, particles, water, shadows and performance.
- [BLUEPRINTS-AnimationPlayersAndFilms.md](BLUEPRINTS-AnimationPlayersAndFilms.md) - Long animations drawn by the Animation crate: a film as a type that builds its sessions once, a folder of modules per film, shared timing and easing helpers, choreography, shots, seamless loops and several versions of one film, and the player - the GPU context and fonts kept for the page, pieces started side by side, stills without WebGPU, reduced motion, versions and wipes.

**Tools, and what is not covered**

- [BLUEPRINTS-DeveloperTools.md](BLUEPRINTS-DeveloperTools.md) - Developer tools beside an application: a tools folder outside the solution with deterministic generators, a console program that runs the backend's own code and writes its answers to files, and a native program that compiles the frontend's drawing modules and renders frames to files.
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - Lists the topics that no application in this repository demonstrates yet, so a reader looking for one of them knows the gap is known rather than hidden in another file.

## Every recipe

### AppStructureAndStartup

- [Start the backend with the two platform calls and no response compression](BLUEPRINTS-AppStructureAndStartup.md#start-the-backend-with-the-two-platform-calls-and-no-response-compression)
- [Write the backend's Program with the two platform calls in order](BLUEPRINTS-AppStructureAndStartup.md#write-the-backends-program-with-the-two-platform-calls-in-order)
- [Keep Program.cs to one services call, a settings check and one pipeline call](BLUEPRINTS-AppStructureAndStartup.md#keep-programcs-to-one-services-call-a-settings-check-and-one-pipeline-call)
- [Register the whole backend in one AddXxx extension](BLUEPRINTS-AppStructureAndStartup.md#register-the-whole-backend-in-one-addxxx-extension)
- [Build the pipeline around UsePlatformBackend](BLUEPRINTS-AppStructureAndStartup.md#build-the-pipeline-around-useplatformbackend)
- [Start each frontend from a small main.rs](BLUEPRINTS-AppStructureAndStartup.md#start-each-frontend-from-a-small-mainrs)
- [Start the frontend with one root component that sets the platform up first](BLUEPRINTS-AppStructureAndStartup.md#start-the-frontend-with-one-root-component-that-sets-the-platform-up-first)
- [Report a panic on the console and keep the start address before launching](BLUEPRINTS-AppStructureAndStartup.md#report-a-panic-on-the-console-and-keep-the-start-address-before-launching)
- [Decide at start-up, from the address, whether the page gets an audio engine](BLUEPRINTS-AppStructureAndStartup.md#decide-at-start-up-from-the-address-whether-the-page-gets-an-audio-engine)
- [Hold the router back behind a startup splash until the session is known](BLUEPRINTS-AppStructureAndStartup.md#hold-the-router-back-behind-a-startup-splash-until-the-session-is-known)

### ProjectLayoutAndBuild

- [Put the application's projects in one solution with Tests and Build folders](BLUEPRINTS-ProjectLayoutAndBuild.md#put-the-applications-projects-in-one-solution-with-tests-and-build-folders)
- [Lay out an application that uses graphics and sound together](BLUEPRINTS-ProjectLayoutAndBuild.md#lay-out-an-application-that-uses-graphics-and-sound-together)
- [Organise the frontend source into a few module folders by role](BLUEPRINTS-ProjectLayoutAndBuild.md#organise-the-frontend-source-into-a-few-module-folders-by-role)
- [Leave the build's own folders out of git without any ignore rules](BLUEPRINTS-ProjectLayoutAndBuild.md#leave-the-builds-own-folders-out-of-git-without-any-ignore-rules)
- [Set up the backend project file for a platform backend](BLUEPRINTS-ProjectLayoutAndBuild.md#set-up-the-backend-project-file-for-a-platform-backend)
- [Switch off static web assets in the backend project](BLUEPRINTS-ProjectLayoutAndBuild.md#switch-off-static-web-assets-in-the-backend-project)
- [Keep every package version of a family in one property per project file](BLUEPRINTS-ProjectLayoutAndBuild.md#keep-every-package-version-of-a-family-in-one-property-per-project-file)
- [Embed exactly the files a selection manifest names, from a folder outside the project](BLUEPRINTS-ProjectLayoutAndBuild.md#embed-exactly-the-files-a-selection-manifest-names-from-a-folder-outside-the-project)
- [Write the frontend's Cargo.toml](BLUEPRINTS-ProjectLayoutAndBuild.md#write-the-frontends-cargotoml)
- [Name the platform crate and the add-ins' crates in the frontend's Cargo.toml](BLUEPRINTS-ProjectLayoutAndBuild.md#name-the-platform-crate-and-the-add-ins-crates-in-the-frontends-cargotoml)
- [Compare the frontends' Cargo.toml features](BLUEPRINTS-ProjectLayoutAndBuild.md#compare-the-frontends-cargotoml-features)
- [Write the host page and keep its title in Dioxus.toml](BLUEPRINTS-ProjectLayoutAndBuild.md#write-the-host-page-and-keep-its-title-in-dioxustoml)
- [Set the page title in Dioxus.toml and the page's frame in index.html](BLUEPRINTS-ProjectLayoutAndBuild.md#set-the-page-title-in-dioxustoml-and-the-pages-frame-in-indexhtml)
- [Let the build write the cargo configuration that keeps the build offline](BLUEPRINTS-ProjectLayoutAndBuild.md#let-the-build-write-the-cargo-configuration-that-keeps-the-build-offline)
- [Let the platform keep each frontend's Cargo.lock in step](BLUEPRINTS-ProjectLayoutAndBuild.md#let-the-platform-keep-each-frontends-cargolock-in-step)
- [Give the application a build program that calls the FrontendBuilder](BLUEPRINTS-ProjectLayoutAndBuild.md#give-the-application-a-build-program-that-calls-the-frontendbuilder)
- [Reference the FrontendBuilder and the host-tools package for every build machine](BLUEPRINTS-ProjectLayoutAndBuild.md#reference-the-frontendbuilder-and-the-host-tools-package-for-every-build-machine)
- [Keep the application's FrontendBuilder settings in one class](BLUEPRINTS-ProjectLayoutAndBuild.md#keep-the-applications-frontendbuilder-settings-in-one-class)
- [Describe one frontend application served at the site root](BLUEPRINTS-ProjectLayoutAndBuild.md#describe-one-frontend-application-served-at-the-site-root)
- [Find the application folder from wherever the build program runs](BLUEPRINTS-ProjectLayoutAndBuild.md#find-the-application-folder-from-wherever-the-build-program-runs)
- [Derive every path the build program uses from the layout](BLUEPRINTS-ProjectLayoutAndBuild.md#derive-every-path-the-build-program-uses-from-the-layout)
- [Give the build program a command line with clear exit codes](BLUEPRINTS-ProjectLayoutAndBuild.md#give-the-build-program-a-command-line-with-clear-exit-codes)
- [Give the build program check, generate, build, run and serve commands](BLUEPRINTS-ProjectLayoutAndBuild.md#give-the-build-program-check-generate-build-run-and-serve-commands)
- [Run outside programs from the build program with one small runner](BLUEPRINTS-ProjectLayoutAndBuild.md#run-outside-programs-from-the-build-program-with-one-small-runner)
- [Check the machine before slow work, and add checks of your own](BLUEPRINTS-ProjectLayoutAndBuild.md#check-the-machine-before-slow-work-and-add-checks-of-your-own)
- [Materialize the frontend so plain cargo works, offline, on a fresh clone](BLUEPRINTS-ProjectLayoutAndBuild.md#materialize-the-frontend-so-plain-cargo-works-offline-on-a-fresh-clone)
- [Know what the build does once and what it does per application](BLUEPRINTS-ProjectLayoutAndBuild.md#know-what-the-build-does-once-and-what-it-does-per-application)
- [Register the crate bundles of two add-in families in one build program](BLUEPRINTS-ProjectLayoutAndBuild.md#register-the-crate-bundles-of-two-add-in-families-in-one-build-program)
- [Print what each crate bundle brought when you materialize](BLUEPRINTS-ProjectLayoutAndBuild.md#print-what-each-crate-bundle-brought-when-you-materialize)
- [Run the dev server with hot reload from the build program](BLUEPRINTS-ProjectLayoutAndBuild.md#run-the-dev-server-with-hot-reload-from-the-build-program)
- [Pass the hot-reload feature to serve](BLUEPRINTS-ProjectLayoutAndBuild.md#pass-the-hot-reload-feature-to-serve)
- [Serve one application of several with hot reload](BLUEPRINTS-ProjectLayoutAndBuild.md#serve-one-application-of-several-with-hot-reload)
- [Pass /api from the dx development server to the backend](BLUEPRINTS-ProjectLayoutAndBuild.md#pass-api-from-the-dx-development-server-to-the-backend)
- [Compare the samples' build programs](BLUEPRINTS-ProjectLayoutAndBuild.md#compare-the-samples-build-programs)
- [Compare how the samples' build programs declare their applications](BLUEPRINTS-ProjectLayoutAndBuild.md#compare-how-the-samples-build-programs-declare-their-applications)

### BackendContractAndClient

- [Write a controller that BackendMapper can read](BLUEPRINTS-BackendContractAndClient.md#write-a-controller-that-backendmapper-can-read)
- [Declare the request marker once, in WireDeclarations.cs](BLUEPRINTS-BackendContractAndClient.md#declare-the-request-marker-once-in-wiredeclarationscs)
- [Write create, update and delete actions with their standard answers](BLUEPRINTS-BackendContractAndClient.md#write-create-update-and-delete-actions-with-their-standard-answers)
- [Write an anonymous REST controller over in-memory data](BLUEPRINTS-BackendContractAndClient.md#write-an-anonymous-rest-controller-over-in-memory-data)
- [Leave a health probe out of the generated client with [WireIgnore]](BLUEPRINTS-BackendContractAndClient.md#leave-a-health-probe-out-of-the-generated-client-with-wireignore)
- [Keep one API for every application and say which application each part serves](BLUEPRINTS-BackendContractAndClient.md#keep-one-api-for-every-application-and-say-which-application-each-part-serves)
- [Check what the generator writes for the contract in the build program's tests](BLUEPRINTS-BackendContractAndClient.md#check-what-the-generator-writes-for-the-contract-in-the-build-programs-tests)
- [Gather the generated client under one api module](BLUEPRINTS-BackendContractAndClient.md#gather-the-generated-client-under-one-api-module)
- [Add the application's own helpers to generated contract types with traits](BLUEPRINTS-BackendContractAndClient.md#add-the-applications-own-helpers-to-generated-contract-types-with-traits)
- [Load a list from the generated client with a skeleton, an error panel and a retry](BLUEPRINTS-BackendContractAndClient.md#load-a-list-from-the-generated-client-with-a-skeleton-an-error-panel-and-a-retry)
- [Read public settings from the backend before the user signs in](BLUEPRINTS-BackendContractAndClient.md#read-public-settings-from-the-backend-before-the-user-signs-in)
- [Call a state-changing action and put the answer in its place in the list](BLUEPRINTS-BackendContractAndClient.md#call-a-state-changing-action-and-put-the-answer-in-its-place-in-the-list)
- [Renew the session before sending a long form](BLUEPRINTS-BackendContractAndClient.md#renew-the-session-before-sending-a-long-form)
- [Share problem results and the signed-in user's id in a base controller](BLUEPRINTS-BackendContractAndClient.md#share-problem-results-and-the-signed-in-users-id-in-a-base-controller)
- [Add an error code of the application's own](BLUEPRINTS-BackendContractAndClient.md#add-an-error-code-of-the-applications-own)
- [Answer 409 conflict when a unique value is taken, the race included](BLUEPRINTS-BackendContractAndClient.md#answer-409-conflict-when-a-unique-value-is-taken-the-race-included)
- [Check a unique value against everyone but the current user](BLUEPRINTS-BackendContractAndClient.md#check-a-unique-value-against-everyone-but-the-current-user)
- [Refuse a user with a policy, and refuse one item with ApiProblems.Forbidden](BLUEPRINTS-BackendContractAndClient.md#refuse-a-user-with-a-policy-and-refuse-one-item-with-apiproblemsforbidden)
- [Treat a not-found answer to a delete as already deleted](BLUEPRINTS-BackendContractAndClient.md#treat-a-not-found-answer-to-a-delete-as-already-deleted)
- [Keep the transport's cause for the developer when a call fails](BLUEPRINTS-BackendContractAndClient.md#keep-the-transports-cause-for-the-developer-when-a-call-fails)
- [Validate a request body field by field and answer 400 validation_failed](BLUEPRINTS-BackendContractAndClient.md#validate-a-request-body-field-by-field-and-answer-400-validation_failed)
- [Check an always-sent request value on the backend with your own message](BLUEPRINTS-BackendContractAndClient.md#check-an-always-sent-request-value-on-the-backend-with-your-own-message)
- [Refuse a reference to an archived parent but allow corrections](BLUEPRINTS-BackendContractAndClient.md#refuse-a-reference-to-an-archived-parent-but-allow-corrections)
- [Check a form post against the limits the content declares, and keep nothing](BLUEPRINTS-BackendContractAndClient.md#check-a-form-post-against-the-limits-the-content-declares-and-keep-nothing)
- [Mirror the contract's validation rules in pure functions](BLUEPRINTS-BackendContractAndClient.md#mirror-the-contracts-validation-rules-in-pure-functions)
- [Check a form locally, then show the server's errors field by field](BLUEPRINTS-BackendContractAndClient.md#check-a-form-locally-then-show-the-servers-errors-field-by-field)
- [Build a download link for a file action from the generated URL function](BLUEPRINTS-BackendContractAndClient.md#build-a-download-link-for-a-file-action-from-the-generated-url-function)
- [Download a file from the backend after making sure the session is fresh](BLUEPRINTS-BackendContractAndClient.md#download-a-file-from-the-backend-after-making-sure-the-session-is-fresh)
- [Generate a file on the backend as a declared [WireFile] download](BLUEPRINTS-BackendContractAndClient.md#generate-a-file-on-the-backend-as-a-declared-wirefile-download)
- [Put the generated documents in a controller of their own under the same route](BLUEPRINTS-BackendContractAndClient.md#put-the-generated-documents-in-a-controller-of-their-own-under-the-same-route)
- [Answer a bad request with the error body, never with a half-made file](BLUEPRINTS-BackendContractAndClient.md#answer-a-bad-request-with-the-error-body-never-with-a-half-made-file)
- [Build every download link from the generated _url functions](BLUEPRINTS-BackendContractAndClient.md#build-every-download-link-from-the-generated-_url-functions)
- [Offer each download as a button that refreshes the session first](BLUEPRINTS-BackendContractAndClient.md#offer-each-download-as-a-button-that-refreshes-the-session-first)

### EndpointKinds-RequestsAndAnswers

- [Declare the answer by the return type with ActionResult](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#declare-the-answer-by-the-return-type-with-actionresult)
- [Declare the success answer with a Task or ValueTask return type](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#declare-the-success-answer-with-a-task-or-valuetask-return-type)
- [Answer anonymous facts about the application, its version included](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#answer-anonymous-facts-about-the-application-its-version-included)
- [Serve the content through declared actions, with a slug as a query value](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#serve-the-content-through-declared-actions-with-a-slug-as-a-query-value)
- [Page a list with optional query values the generator gathers into a struct](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#page-a-list-with-optional-query-values-the-generator-gathers-into-a-struct)
- [Read a filter class from the query string](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#read-a-filter-class-from-the-query-string)
- [Pass query values one by one with MaxSeparateQueryArguments](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#pass-query-values-one-by-one-with-maxseparatequeryarguments)
- [Take the browser's local date as an optional query value](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#take-the-browsers-local-date-as-an-optional-query-value)
- [Accept an enum as optional text in the query string](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#accept-an-enum-as-optional-text-in-the-query-string)
- [Take a required text query value that may be empty](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#take-a-required-text-query-value-that-may-be-empty)
- [Default a missing date range and check its order in one helper](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#default-a-missing-date-range-and-check-its-order-in-one-helper)
- [Change state with a POST that takes only a route value](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#change-state-with-a-post-that-takes-only-a-route-value)
- [Name routes with the controller token and a route that stands alone](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#name-routes-with-the-controller-token-and-a-route-that-stands-alone)
- [Create, replace and delete with 201, 200 and 204 answers](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#create-replace-and-delete-with-201-200-and-204-answers)
- [Create an item with the generic ProducesResponseType and an Async action name](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#create-an-item-with-the-generic-producesresponsetype-and-an-async-action-name)
- [Keep a value unchanged when a PUT leaves it out](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#keep-a-value-unchanged-when-a-put-leaves-it-out)
- [Change only the fields the frontend sends with HttpPatch](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#change-only-the-fields-the-frontend-sends-with-httppatch)
- [Declare a CSV export as a [WireFile] action](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#declare-a-csv-export-as-a-wirefile-action)
- [Serve a small file whole from a [WireFile] action, from disk, with an entity tag](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#serve-a-small-file-whole-from-a-wirefile-action-from-disk-with-an-entity-tag)
- [Serve a long file in parts from a [WireFile(CanSeek = true)] action](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#serve-a-long-file-in-parts-from-a-wirefilecanseek--true-action)
- [Know what the generated client offers for a file action](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md#know-what-the-generated-client-offers-for-a-file-action)

### EndpointKinds-ModelsAndTypeMapping

- [Declare the contract classes and enums the frontends read](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#declare-the-contract-classes-and-enums-the-frontends-read)
- [Mark every contract class [WireRequired] and let value types speak for themselves](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#mark-every-contract-class-wirerequired-and-let-value-types-speak-for-themselves)
- [Declare a request field the frontend always sends but the backend still validates](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#declare-a-request-field-the-frontend-always-sends-but-the-backend-still-validates)
- [Copy a server-only model into its wire class](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#copy-a-server-only-model-into-its-wire-class)
- [Rename a property on the wire and keep one off it](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#rename-a-property-on-the-wire-and-keep-one-off-it)
- [Page any list with one generic page model](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#page-any-list-with-one-generic-page-model)
- [Answer a dictionary of models](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#answer-a-dictionary-of-models)
- [Pass free-form JSON through with JsonElement](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#pass-free-form-json-through-with-jsonelement)
- [Send an enum as its number or as its name](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#send-an-enum-as-its-number-or-as-its-name)
- [Filter a list with the generated enum helpers](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#filter-a-list-with-the-generated-enum-helpers)
- [Send calendar dates and instants](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#send-calendar-dates-and-instants)
- [Show the backend's dates and instants in the browser's terms](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#show-the-backends-dates-and-instants-in-the-browsers-terms)
- [Change the .NET-to-Rust type mapping for the whole application in one place](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#change-the-net-to-rust-type-mapping-for-the-whole-application-in-one-place)
- [Keep one amount exact with WireType and a money type of your own](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#keep-one-amount-exact-with-wiretype-and-a-money-type-of-your-own)
- [Map every decimal of the application with RustTypeMap](BLUEPRINTS-EndpointKinds-ModelsAndTypeMapping.md#map-every-decimal-of-the-application-with-rusttypemap)

### LiveUpdates-HubsAndClients

- [Declare a public hub that answers once and pushes a message](BLUEPRINTS-LiveUpdates-HubsAndClients.md#declare-a-public-hub-that-answers-once-and-pushes-a-message)
- [Declare a public hub that several frontend applications share](BLUEPRINTS-LiveUpdates-HubsAndClients.md#declare-a-public-hub-that-several-frontend-applications-share)
- [Declare each hub's client interface and messages in the wire library](BLUEPRINTS-LiveUpdates-HubsAndClients.md#declare-each-hubs-client-interface-and-messages-in-the-wire-library)
- [Register SignalR, the hubs' shared state and their background senders in one call](BLUEPRINTS-LiveUpdates-HubsAndClients.md#register-signalr-the-hubs-shared-state-and-their-background-senders-in-one-call)
- [Map every hub at the path its WireHub attribute declares](BLUEPRINTS-LiveUpdates-HubsAndClients.md#map-every-hub-at-the-path-its-wirehub-attribute-declares)
- [Inject TimeProvider into hubs and their senders](BLUEPRINTS-LiveUpdates-HubsAndClients.md#inject-timeprovider-into-hubs-and-their-senders)
- [Hold the signed-in application's hubs in its frame while someone is signed in](BLUEPRINTS-LiveUpdates-HubsAndClients.md#hold-the-signed-in-applications-hubs-in-its-frame-while-someone-is-signed-in)
- [Tell the SignalR client when the user signs in and out](BLUEPRINTS-LiveUpdates-HubsAndClients.md#tell-the-signalr-client-when-the-user-signs-in-and-out)
- [Show the live connection's state as a small indicator](BLUEPRINTS-LiveUpdates-HubsAndClients.md#show-the-live-connections-state-as-a-small-indicator)
- [Show a hub's latest message and connection state in a header](BLUEPRINTS-LiveUpdates-HubsAndClients.md#show-a-hubs-latest-message-and-connection-state-in-a-header)
- [Show the latest hub message and ask for a first value at once](BLUEPRINTS-LiveUpdates-HubsAndClients.md#show-the-latest-hub-message-and-ask-for-a-first-value-at-once)
- [Count hub messages on one page and call a hub method](BLUEPRINTS-LiveUpdates-HubsAndClients.md#count-hub-messages-on-one-page-and-call-a-hub-method)
- [Share one hub and its state with the pages inside a layout through context](BLUEPRINTS-LiveUpdates-HubsAndClients.md#share-one-hub-and-its-state-with-the-pages-inside-a-layout-through-context)
- [Answer a hub call with a result, or with an error fit to show](BLUEPRINTS-LiveUpdates-HubsAndClients.md#answer-a-hub-call-with-a-result-or-with-an-error-fit-to-show)
- [Call a hub method from a form and show the server's own sentence](BLUEPRINTS-LiveUpdates-HubsAndClients.md#call-a-hub-method-from-a-form-and-show-the-servers-own-sentence)
- [Drive a server-side action from hub calls with a busy flag and a toast](BLUEPRINTS-LiveUpdates-HubsAndClients.md#drive-a-server-side-action-from-hub-calls-with-a-busy-flag-and-a-toast)
- [Answer null from a hub method with return WireOptional](BLUEPRINTS-LiveUpdates-HubsAndClients.md#answer-null-from-a-hub-method-with-return-wireoptional)
- [Handle each HubError on its own](BLUEPRINTS-LiveUpdates-HubsAndClients.md#handle-each-huberror-on-its-own)
- [Use the hub connection underneath: send, on and last_message](BLUEPRINTS-LiveUpdates-HubsAndClients.md#use-the-hub-connection-underneath-send-on-and-last_message)
- [Test a page's use of a hub against the fake hub](BLUEPRINTS-LiveUpdates-HubsAndClients.md#test-a-pages-use-of-a-hub-against-the-fake-hub)

### LiveUpdates-MessagesGroupsAndStreams

- [Push to every connection on a fixed beat from a hosted service](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#push-to-every-connection-on-a-fixed-beat-from-a-hosted-service)
- [Push from a background service with a message factory the hub's own method shares](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#push-from-a-background-service-with-a-message-factory-the-hubs-own-method-shares)
- [Push at irregular intervals from shared state the hub can also read](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#push-at-irregular-intervals-from-shared-state-the-hub-can-also-read)
- [Broadcast to every signed-in connection from a sign-in hub](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#broadcast-to-every-signed-in-connection-from-a-sign-in-hub)
- [Turn every server notification into a toast](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#turn-every-server-notification-into-a-toast)
- [Send a hub message with several arguments, or with none](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#send-a-hub-message-with-several-arguments-or-with-none)
- [Address every connection of one user](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#address-every-connection-of-one-user)
- [Keep per-user state in a hub and tell every tab when it changes](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#keep-per-user-state-in-a-hub-and-tell-every-tab-when-it-changes)
- [Send each user their own tick](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#send-each-user-their-own-tick)
- [Ignore a late message that would undo a newer state](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#ignore-a-late-message-that-would-undo-a-newer-state)
- [Tell a user's other tabs that their data changed, from the REST controllers](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#tell-a-users-other-tabs-that-their-data-changed-from-the-rest-controllers)
- [Reload the data a page shows when it changed somewhere else](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#reload-the-data-a-page-shows-when-it-changed-somewhere-else)
- [Tell exactly the connections of one sign-in session that it ended](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#tell-exactly-the-connections-of-one-sign-in-session-that-it-ended)
- [Sign the page out at once when the session ends in another tab](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#sign-the-page-out-at-once-when-the-session-ends-in-another-tab)
- [Join and leave SignalR groups with an ownership check](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#join-and-leave-signalr-groups-with-an-ownership-check)
- [Send only to the groups that have listeners](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#send-only-to-the-groups-that-have-listeners)
- [Join and leave server groups as the list on screen changes](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#join-and-leave-server-groups-as-the-list-on-screen-changes)
- [Stream progress from a hub method and stop when the frontend drops it](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#stream-progress-from-a-hub-method-and-stop-when-the-frontend-drops-it)
- [Follow a server stream with a progress bar and cancel it by dropping the task](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#follow-a-server-stream-with-a-progress-bar-and-cancel-it-by-dropping-the-task)
- [Stream from a hub with a ChannelReader](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#stream-from-a-hub-with-a-channelreader)
- [Relay change notices between backend instances with Redis publish/subscribe](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md#relay-change-notices-between-backend-instances-with-redis-publishsubscribe)

### FilesAndFileSources

- [Put the stylesheet, the icon and the meta tags on the page from the root component](BLUEPRINTS-FilesAndFileSources.md#put-the-stylesheet-the-icon-and-the-meta-tags-on-the-page-from-the-root-component)
- [Show screenshots as hashed image assets that keep the layout still](BLUEPRINTS-FilesAndFileSources.md#show-screenshots-as-hashed-image-assets-that-keep-the-layout-still)
- [Preload the fonts every page sets text in](BLUEPRINTS-FilesAndFileSources.md#preload-the-fonts-every-page-sets-text-in)
- [Serve the fonts and the page icon once from the root application for all applications](BLUEPRINTS-FilesAndFileSources.md#serve-the-fonts-and-the-page-icon-once-from-the-root-application-for-all-applications)
- [Keep the files the backend serves in an assets library copied beside it](BLUEPRINTS-FilesAndFileSources.md#keep-the-files-the-backend-serves-in-an-assets-library-copied-beside-it)
- [Index the served files once, by lower-case file name, with a content type and a strong entity tag](BLUEPRINTS-FilesAndFileSources.md#index-the-served-files-once-by-lower-case-file-name-with-a-content-type-and-a-strong-entity-tag)
- [Record how every generated media file was made, beside the files](BLUEPRINTS-FilesAndFileSources.md#record-how-every-generated-media-file-was-made-beside-the-files)
- [Turn a checked JSON data file into a compact binary file served with an ETag](BLUEPRINTS-FilesAndFileSources.md#turn-a-checked-json-data-file-into-a-compact-binary-file-served-with-an-etag)
- [Serve pre-rendered stills to a browser without WebGPU](BLUEPRINTS-FilesAndFileSources.md#serve-pre-rendered-stills-to-a-browser-without-webgpu)
- [Write a file source of the backend's own and give its files a last-change time](BLUEPRINTS-FilesAndFileSources.md#write-a-file-source-of-the-backends-own-and-give-its-files-a-last-change-time)
- [Restrict a file source to signed-in users or to a policy](BLUEPRINTS-FilesAndFileSources.md#restrict-a-file-source-to-signed-in-users-or-to-a-policy)
- [Serve one declared source your own way through the registry](BLUEPRINTS-FilesAndFileSources.md#serve-one-declared-source-your-own-way-through-the-registry)
- [Switch the platform's serving of file sources off](BLUEPRINTS-FilesAndFileSources.md#switch-the-platforms-serving-of-file-sources-off)
- [Compress the JSON answers as well as the file answers](BLUEPRINTS-FilesAndFileSources.md#compress-the-json-answers-as-well-as-the-file-answers)

### BackendGeneratedDocuments

- [Add the document libraries and the application's own fonts to the backend project](BLUEPRINTS-BackendGeneratedDocuments.md#add-the-document-libraries-and-the-applications-own-fonts-to-the-backend-project)
- [Export the signed-in user's data as a CSV download](BLUEPRINTS-BackendGeneratedDocuments.md#export-the-signed-in-users-data-as-a-csv-download)
- [Build a zip archive in memory with the CodeBrix.Compression library](BLUEPRINTS-BackendGeneratedDocuments.md#build-a-zip-archive-in-memory-with-the-codebrixcompression-library)
- [Name zip entries as relative folder paths with UTF-8 names and a set time stamp](BLUEPRINTS-BackendGeneratedDocuments.md#name-zip-entries-as-relative-folder-paths-with-utf-8-names-and-a-set-time-stamp)
- [Stream a zip archive into the response as it is made](BLUEPRINTS-BackendGeneratedDocuments.md#stream-a-zip-archive-into-the-response-as-it-is-made)
- [Choose between the CodeBrix.PdfDocuments and CodeBrix.PdfDocCreate libraries](BLUEPRINTS-BackendGeneratedDocuments.md#choose-between-the-codebrixpdfdocuments-and-codebrixpdfdoccreate-libraries)
- [Give generated PDFs only the fonts the application embeds](BLUEPRINTS-BackendGeneratedDocuments.md#give-generated-pdfs-only-the-fonts-the-application-embeds)
- [Draw a ruled table PDF at exact coordinates with the CodeBrix.PdfDocuments library](BLUEPRINTS-BackendGeneratedDocuments.md#draw-a-ruled-table-pdf-at-exact-coordinates-with-the-codebrixpdfdocuments-library)
- [Add "Page n of m" footers once the page count is known](BLUEPRINTS-BackendGeneratedDocuments.md#add-page-n-of-m-footers-once-the-page-count-is-known)
- [Shorten text with an ellipsis to fit a fixed-width column](BLUEPRINTS-BackendGeneratedDocuments.md#shorten-text-with-an-ellipsis-to-fit-a-fixed-width-column)
- [Lay out a report with the CodeBrix.PdfDocCreate library: styles, page setup, header and footer](BLUEPRINTS-BackendGeneratedDocuments.md#lay-out-a-report-with-the-codebrixpdfdoccreate-library-styles-page-setup-header-and-footer)
- [Build tables that continue across pages with the CodeBrix.PdfDocCreate library](BLUEPRINTS-BackendGeneratedDocuments.md#build-tables-that-continue-across-pages-with-the-codebrixpdfdoccreate-library)
- [Build an Excel workbook with typed cells and number formats using the FreePPlus library](BLUEPRINTS-BackendGeneratedDocuments.md#build-an-excel-workbook-with-typed-cells-and-number-formats-using-the-freepplus-library)
- [Style a sheet's head row, freeze it and add filter buttons](BLUEPRINTS-BackendGeneratedDocuments.md#style-a-sheets-head-row-freeze-it-and-add-filter-buttons)
- [Set column widths, and auto-fit text columns measured with the embedded font](BLUEPRINTS-BackendGeneratedDocuments.md#set-column-widths-and-auto-fit-text-columns-measured-with-the-embedded-font)
- [Total a sheet with formulas Excel recalculates](BLUEPRINTS-BackendGeneratedDocuments.md#total-a-sheet-with-formulas-excel-recalculates)

### RoutingAndNavigation

- [Put every page inside one layout with a route enum](BLUEPRINTS-RoutingAndNavigation.md#put-every-page-inside-one-layout-with-a-route-enum)
- [Declare the routes with two layouts and a catch-all not-found page](BLUEPRINTS-RoutingAndNavigation.md#declare-the-routes-with-two-layouts-and-a-catch-all-not-found-page)
- [Catch every unknown address with a typed catch-all route](BLUEPRINTS-RoutingAndNavigation.md#catch-every-unknown-address-with-a-typed-catch-all-route)
- [Show a not-found page for an unknown address](BLUEPRINTS-RoutingAndNavigation.md#show-a-not-found-page-for-an-unknown-address)
- [Show the not-found page in place when the backend has no item for the route's id](BLUEPRINTS-RoutingAndNavigation.md#show-the-not-found-page-in-place-when-the-backend-has-no-item-for-the-routes-id)
- [Show the not-found page for unknown content as well as unknown addresses](BLUEPRINTS-RoutingAndNavigation.md#show-the-not-found-page-for-unknown-content-as-well-as-unknown-addresses)
- [Keep the address the page was opened at before the router rewrites it](BLUEPRINTS-RoutingAndNavigation.md#keep-the-address-the-page-was-opened-at-before-the-router-rewrites-it)
- [Carry a search in the address and follow it from the page](BLUEPRINTS-RoutingAndNavigation.md#carry-a-search-in-the-address-and-follow-it-from-the-page)
- [Mark the active tab whatever the route's query](BLUEPRINTS-RoutingAndNavigation.md#mark-the-active-tab-whatever-the-routes-query)
- [Link between frontend applications with a plain anchor](BLUEPRINTS-RoutingAndNavigation.md#link-between-frontend-applications-with-a-plain-anchor)
- [Link to a page with a full page load when it must start the application afresh](BLUEPRINTS-RoutingAndNavigation.md#link-to-a-page-with-a-full-page-load-when-it-must-start-the-application-afresh)
- [Link to content addresses through the router or as a full page load](BLUEPRINTS-RoutingAndNavigation.md#link-to-content-addresses-through-the-router-or-as-a-full-page-load)
- [Let a shared link know whether it goes through the router or loads another application](BLUEPRINTS-RoutingAndNavigation.md#let-a-shared-link-know-whether-it-goes-through-the-router-or-loads-another-application)
- [Mark the current page in a navigation shared by several applications](BLUEPRINTS-RoutingAndNavigation.md#mark-the-current-page-in-a-navigation-shared-by-several-applications)
- [Serve many scenes of one kind from one page component keyed by an id](BLUEPRINTS-RoutingAndNavigation.md#serve-many-scenes-of-one-kind-from-one-page-component-keyed-by-an-id)
- [Offer the next and previous pages of a list fetched from the backend](BLUEPRINTS-RoutingAndNavigation.md#offer-the-next-and-previous-pages-of-a-list-fetched-from-the-backend)
- [React once to each new page in the layout and stop the previous page's timers](BLUEPRINTS-RoutingAndNavigation.md#react-once-to-each-new-page-in-the-layout-and-stop-the-previous-pages-timers)

### RobotsAndSitemap

- [Turn on robots.txt and the sitemap for a release build](BLUEPRINTS-RobotsAndSitemap.md#turn-on-robotstxt-and-the-sitemap-for-a-release-build)
- [Set the settings in the build program's project file](BLUEPRINTS-RobotsAndSitemap.md#set-the-settings-in-the-build-programs-project-file)
- [Give several applications their own settings](BLUEPRINTS-RobotsAndSitemap.md#give-several-applications-their-own-settings)
- [Mark the routes and read what the build writes](BLUEPRINTS-RobotsAndSitemap.md#mark-the-routes-and-read-what-the-build-writes)
- [Choose between leaving a page out and disallowing it](BLUEPRINTS-RobotsAndSitemap.md#choose-between-leaving-a-page-out-and-disallowing-it)
- [Mark a whole application as signed-in](BLUEPRINTS-RobotsAndSitemap.md#mark-a-whole-application-as-signed-in)
- [Mark the routes of a child router](BLUEPRINTS-RobotsAndSitemap.md#mark-the-routes-of-a-child-router)
- [Keep the first segment of a disallowed route fixed](BLUEPRINTS-RobotsAndSitemap.md#keep-the-first-segment-of-a-disallowed-route-fixed)
- [List the pages of dynamic routes from one class in the backend](BLUEPRINTS-RobotsAndSitemap.md#list-the-pages-of-dynamic-routes-from-one-class-in-the-backend)
- [Read the page class's data without starting the backend](BLUEPRINTS-RobotsAndSitemap.md#read-the-page-classs-data-without-starting-the-backend)
- [Check the addresses of the page class in a test](BLUEPRINTS-RobotsAndSitemap.md#check-the-addresses-of-the-page-class-in-a-test)
- [Read what the build says about the pages](BLUEPRINTS-RobotsAndSitemap.md#read-what-the-build-says-about-the-pages)
- [Know what stops the build and what it leaves behind](BLUEPRINTS-RobotsAndSitemap.md#know-what-stops-the-build-and-what-it-leaves-behind)
- [Report the site files from the build program](BLUEPRINTS-RobotsAndSitemap.md#report-the-site-files-from-the-build-program)
- [Test the files on the running backend](BLUEPRINTS-RobotsAndSitemap.md#test-the-files-on-the-running-backend)

### PrerenderedPages

- [Prerender the public pages of an application](BLUEPRINTS-PrerenderedPages.md#prerender-the-public-pages-of-an-application)
- [Start the frontend so that the build machine can run it](BLUEPRINTS-PrerenderedPages.md#start-the-frontend-so-that-the-build-machine-can-run-it)
- [Leave one page or an area out of prerendering](BLUEPRINTS-PrerenderedPages.md#leave-one-page-or-an-area-out-of-prerendering)
- [Leave open what only the visitor's browser knows](BLUEPRINTS-PrerenderedPages.md#leave-open-what-only-the-visitors-browser-knows)
- [Ask the browser something of your own after the attach](BLUEPRINTS-PrerenderedPages.md#ask-the-browser-something-of-your-own-after-the-attach)
- [Read a visitor's kept setting after the attach](BLUEPRINTS-PrerenderedPages.md#read-a-visitors-kept-setting-after-the-attach)
- [Hold the place of what depends on the visitor's day](BLUEPRINTS-PrerenderedPages.md#hold-the-place-of-what-depends-on-the-visitors-day)
- [Make the ids of a drawing from its content](BLUEPRINTS-PrerenderedPages.md#make-the-ids-of-a-drawing-from-its-content)
- [Show who is signed in on a public page](BLUEPRINTS-PrerenderedPages.md#show-who-is-signed-in-on-a-public-page)
- [Load the page's text through the generated client](BLUEPRINTS-PrerenderedPages.md#load-the-pages-text-through-the-generated-client)
- [Set the title, the classes and the head elements](BLUEPRINTS-PrerenderedPages.md#set-the-title-the-classes-and-the-head-elements)
- [Keep browser-only code out of the build machine's program](BLUEPRINTS-PrerenderedPages.md#keep-browser-only-code-out-of-the-build-machines-program)
- [Give a WebGPU area its words and its space](BLUEPRINTS-PrerenderedPages.md#give-a-webgpu-area-its-words-and-its-space)
- [Replace inline styles with classes](BLUEPRINTS-PrerenderedPages.md#replace-inline-styles-with-classes)
- [Write HTML that a browser reads as you wrote it](BLUEPRINTS-PrerenderedPages.md#write-html-that-a-browser-reads-as-you-wrote-it)
- [Mark not-found pages with noindex](BLUEPRINTS-PrerenderedPages.md#mark-not-found-pages-with-noindex)
- [Start the backend quietly for the build](BLUEPRINTS-PrerenderedPages.md#start-the-backend-quietly-for-the-build)
- [Give the backend its settings while the site is built](BLUEPRINTS-PrerenderedPages.md#give-the-backend-its-settings-while-the-site-is-built)
- [Slow the drawing down for a backend that cannot follow](BLUEPRINTS-PrerenderedPages.md#slow-the-drawing-down-for-a-backend-that-cannot-follow)
- [Prerender a site with very many pages](BLUEPRINTS-PrerenderedPages.md#prerender-a-site-with-very-many-pages)
- [Read why a page was not prerendered](BLUEPRINTS-PrerenderedPages.md#read-why-a-page-was-not-prerendered)
- [Know what stops a build with prerendered pages](BLUEPRINTS-PrerenderedPages.md#know-what-stops-a-build-with-prerendered-pages)
- [Fail the build when a page is skipped](BLUEPRINTS-PrerenderedPages.md#fail-the-build-when-a-page-is-skipped)
- [Know what a visitor gets with a prerendered page](BLUEPRINTS-PrerenderedPages.md#know-what-a-visitor-gets-with-a-prerendered-page)
- [Find out why a page was drawn afresh in place](BLUEPRINTS-PrerenderedPages.md#find-out-why-a-page-was-drawn-afresh-in-place)
- [Answer unknown addresses with a real 404](BLUEPRINTS-PrerenderedPages.md#answer-unknown-addresses-with-a-real-404)
- [Keep a prerendered page light](BLUEPRINTS-PrerenderedPages.md#keep-a-prerendered-page-light)
- [Test that the application attaches to every prerendered page](BLUEPRINTS-PrerenderedPages.md#test-that-the-application-attaches-to-every-prerendered-page)
- [Look at one page as a crawler gets it](BLUEPRINTS-PrerenderedPages.md#look-at-one-page-as-a-crawler-gets-it)
- [Check the not-known state in a native test](BLUEPRINTS-PrerenderedPages.md#check-the-not-known-state-in-a-native-test)

### StateAndDataFlow

- [Keep who is signed in in one global signal and tell SignalR when it changes](BLUEPRINTS-StateAndDataFlow.md#keep-who-is-signed-in-in-one-global-signal-and-tell-signalr-when-it-changes)
- [Explain why a session ended with a notice](BLUEPRINTS-StateAndDataFlow.md#explain-why-a-session-ended-with-a-notice)
- [Update the profile and the session together](BLUEPRINTS-StateAndDataFlow.md#update-the-profile-and-the-session-together)
- [Show different calls to action to signed-in visitors on public pages](BLUEPRINTS-StateAndDataFlow.md#show-different-calls-to-action-to-signed-in-visitors-on-public-pages)
- [Keep short notices in a global list with a cap](BLUEPRINTS-StateAndDataFlow.md#keep-short-notices-in-a-global-list-with-a-cap)
- [Load a list with use_resource and render all four states](BLUEPRINTS-StateAndDataFlow.md#load-a-list-with-use_resource-and-render-all-four-states)
- [Build a list request from filter signals in a memo that can refuse](BLUEPRINTS-StateAndDataFlow.md#build-a-list-request-from-filter-signals-in-a-memo-that-can-refuse)
- [Go back to the first page whenever a filter changes](BLUEPRINTS-StateAndDataFlow.md#go-back-to-the-first-page-whenever-a-filter-changes)
- [Keep the old results on screen, dimmed, while new ones load](BLUEPRINTS-StateAndDataFlow.md#keep-the-old-results-on-screen-dimmed-while-new-ones-load)
- [Fetch the site's shared frame once in the layout and hand it to every page](BLUEPRINTS-StateAndDataFlow.md#fetch-the-sites-shared-frame-once-in-the-layout-and-hand-it-to-every-page)
- [Load a page's content by its slug and suspend until it arrives](BLUEPRINTS-StateAndDataFlow.md#load-a-pages-content-by-its-slug-and-suspend-until-it-arrives)
- [Read today's date once from the browser](BLUEPRINTS-StateAndDataFlow.md#read-todays-date-once-from-the-browser)
- [Describe date-range presets as an enum with keys, labels and ranges](BLUEPRINTS-StateAndDataFlow.md#describe-date-range-presets-as-an-enum-with-keys-labels-and-ranges)
- [Show the periods with no data as well as the ones the API returns](BLUEPRINTS-StateAndDataFlow.md#show-the-periods-with-no-data-as-well-as-the-ones-the-api-returns)
- [Keep a row of quantities in one signal and total them while rendering](BLUEPRINTS-StateAndDataFlow.md#keep-a-row-of-quantities-in-one-signal-and-total-them-while-rendering)
- [Share one state object through context and start its loops once](BLUEPRINTS-StateAndDataFlow.md#share-one-state-object-through-context-and-start-its-loops-once)
- [Redraw a component every frame from a frame-counter signal](BLUEPRINTS-StateAndDataFlow.md#redraw-a-component-every-frame-from-a-frame-counter-signal)
- [Share mutable data between a layer and its page](BLUEPRINTS-StateAndDataFlow.md#share-mutable-data-between-a-layer-and-its-page)
- [Let page elements ask for canvas effects through a page-wide registry](BLUEPRINTS-StateAndDataFlow.md#let-page-elements-ask-for-canvas-effects-through-a-page-wide-registry)
- [Report a lazily loaded player's real loading stages to the page through one signal](BLUEPRINTS-StateAndDataFlow.md#report-a-lazily-loaded-players-real-loading-stages-to-the-page-through-one-signal)
- [Share a page's state with its lazily loaded scene through a Copy struct of signals](BLUEPRINTS-StateAndDataFlow.md#share-a-pages-state-with-its-lazily-loaded-scene-through-a-copy-struct-of-signals)
- [Read the page's controls into a plain frame state, and send one-shot commands as counters](BLUEPRINTS-StateAndDataFlow.md#read-the-pages-controls-into-a-plain-frame-state-and-send-one-shot-commands-as-counters)

### ComponentsAndForms

- [Hold the signed-in pages in a responsive frame: sidebar, top bar and tab bar](BLUEPRINTS-ComponentsAndForms.md#hold-the-signed-in-pages-in-a-responsive-frame-sidebar-top-bar-and-tab-bar)
- [Lay out a console with a sidebar on large screens and tabs on small ones](BLUEPRINTS-ComponentsAndForms.md#lay-out-a-console-with-a-sidebar-on-large-screens-and-tabs-on-small-ones)
- [Frame the public pages with a navigation bar, a phone menu and a footer](BLUEPRINTS-ComponentsAndForms.md#frame-the-public-pages-with-a-navigation-bar-a-phone-menu-and-a-footer)
- [Add a skip link and a focusable main region to every layout](BLUEPRINTS-ComponentsAndForms.md#add-a-skip-link-and-a-focusable-main-region-to-every-layout)
- [Keep the page pieces and class strings in one ui module](BLUEPRINTS-ComponentsAndForms.md#keep-the-page-pieces-and-class-strings-in-one-ui-module)
- [Build a card with an optional heading row and an actions slot](BLUEPRINTS-ComponentsAndForms.md#build-a-card-with-an-optional-heading-row-and-an-actions-slot)
- [Put a page header, an error alert and badges in shared components](BLUEPRINTS-ComponentsAndForms.md#put-a-page-header-an-error-alert-and-badges-in-shared-components)
- [Map an enum to a coloured badge](BLUEPRINTS-ComponentsAndForms.md#map-an-enum-to-a-coloured-badge)
- [Pass a block of markup to a component as a prop](BLUEPRINTS-ComponentsAndForms.md#pass-a-block-of-markup-to-a-component-as-a-prop)
- [Drive a long content page from constant data with in-page anchors](BLUEPRINTS-ComponentsAndForms.md#drive-a-long-content-page-from-constant-data-with-in-page-anchors)
- [Draw a consistent icon set as inline SVG from an enum](BLUEPRINTS-ComponentsAndForms.md#draw-a-consistent-icon-set-as-inline-svg-from-an-enum)
- [Draw each icon as one SVG path looked up from its name](BLUEPRINTS-ComponentsAndForms.md#draw-each-icon-as-one-svg-path-looked-up-from-its-name)
- [Draw the logo as inline SVG coloured with Tailwind classes](BLUEPRINTS-ComponentsAndForms.md#draw-the-logo-as-inline-svg-coloured-with-tailwind-classes)
- [Show loading, empty and error states with small shared components](BLUEPRINTS-ComponentsAndForms.md#show-loading-empty-and-error-states-with-small-shared-components)
- [Show the notices in a live region that dismisses each one by itself](BLUEPRINTS-ComponentsAndForms.md#show-the-notices-in-a-live-region-that-dismisses-each-one-by-itself)
- [Announce a confirmation or an error with the right live role](BLUEPRINTS-ComponentsAndForms.md#announce-a-confirmation-or-an-error-with-the-right-live-role)
- [Write a modal that closes on Escape, the backdrop and its close button](BLUEPRINTS-ComponentsAndForms.md#write-a-modal-that-closes-on-escape-the-backdrop-and-its-close-button)
- [Ask before deleting, show the server's refusal and offer an alternative](BLUEPRINTS-ComponentsAndForms.md#ask-before-deleting-show-the-servers-refusal-and-offer-an-alternative)
- [Tie each form field to its label, hint and error for screen readers](BLUEPRINTS-ComponentsAndForms.md#tie-each-form-field-to-its-label-hint-and-error-for-screen-readers)
- [Check a form on submit and tie each message to its field](BLUEPRINTS-ComponentsAndForms.md#check-a-form-on-submit-and-tie-each-message-to-its-field)
- [Add a password field with a show and hide button](BLUEPRINTS-ComponentsAndForms.md#add-a-password-field-with-a-show-and-hide-button)
- [Help password managers on a change-password form](BLUEPRINTS-ComponentsAndForms.md#help-password-managers-on-a-change-password-form)
- [Offer a select field and a checkbox that write into signals](BLUEPRINTS-ComponentsAndForms.md#offer-a-select-field-and-a-checkbox-that-write-into-signals)
- [Group a select's options under headings with optgroup](BLUEPRINTS-ComponentsAndForms.md#group-a-selects-options-under-headings-with-optgroup)
- [Build a check box with a hint and a set of radio choices](BLUEPRINTS-ComponentsAndForms.md#build-a-check-box-with-a-hint-and-a-set-of-radio-choices)
- [Build a colour picker as a radio group of swatches](BLUEPRINTS-ComponentsAndForms.md#build-a-colour-picker-as-a-radio-group-of-swatches)
- [Offer a choice of grouping as a segmented radio group](BLUEPRINTS-ComponentsAndForms.md#offer-a-choice-of-grouping-as-a-segmented-radio-group)
- [Make an accessible on/off switch with a busy state](BLUEPRINTS-ComponentsAndForms.md#make-an-accessible-onoff-switch-with-a-busy-state)
- [Fill a form's signals from an optional existing item](BLUEPRINTS-ComponentsAndForms.md#fill-a-forms-signals-from-an-optional-existing-item)
- [Reuse one form inline and in a dialog](BLUEPRINTS-ComponentsAndForms.md#reuse-one-form-inline-and-in-a-dialog)
- [Keep an archived parent selectable only for the item that already uses it](BLUEPRINTS-ComponentsAndForms.md#keep-an-archived-parent-selectable-only-for-the-item-that-already-uses-it)
- [Frame the sign-in and register pages in one shared card](BLUEPRINTS-ComponentsAndForms.md#frame-the-sign-in-and-register-pages-in-one-shared-card)
- [Lay a settings page out as titled sections](BLUEPRINTS-ComponentsAndForms.md#lay-a-settings-page-out-as-titled-sections)
- [Draw a column chart in inline SVG without inline styles](BLUEPRINTS-ComponentsAndForms.md#draw-a-column-chart-in-inline-svg-without-inline-styles)
- [Draw charts with Tailwind classes instead of inline styles](BLUEPRINTS-ComponentsAndForms.md#draw-charts-with-tailwind-classes-instead-of-inline-styles)
- [Chart a report's periods including the empty ones, with the figures in a table too](BLUEPRINTS-ComponentsAndForms.md#chart-a-reports-periods-including-the-empty-ones-with-the-figures-in-a-table-too)
- [Summarise a report in tiles, a ranked bar list and a table with a total row](BLUEPRINTS-ComponentsAndForms.md#summarise-a-report-in-tiles-a-ranked-bar-list-and-a-table-with-a-total-row)
- [Keep display formatting in pure functions](BLUEPRINTS-ComponentsAndForms.md#keep-display-formatting-in-pure-functions)
- [Format and parse times as m:ss.mmm](BLUEPRINTS-ComponentsAndForms.md#format-and-parse-times-as-mssmmm)
- [Give a ticking value a spoken form for screen readers](BLUEPRINTS-ComponentsAndForms.md#give-a-ticking-value-a-spoken-form-for-screen-readers)
- [Leave motion out for visitors who ask for reduced motion](BLUEPRINTS-ComponentsAndForms.md#leave-motion-out-for-visitors-who-ask-for-reduced-motion)
- [Give shared components a tone instead of letting them guess the application](BLUEPRINTS-ComponentsAndForms.md#give-shared-components-a-tone-instead-of-letting-them-guess-the-application)
- [Build one navigation bar every application can use, with every word a prop](BLUEPRINTS-ComponentsAndForms.md#build-one-navigation-bar-every-application-can-use-with-every-word-a-prop)
- [Share one footer between applications, with words passed in or a default](BLUEPRINTS-ComponentsAndForms.md#share-one-footer-between-applications-with-words-passed-in-or-a-default)
- [Render backend content sections through one renderer that varies their layout](BLUEPRINTS-ComponentsAndForms.md#render-backend-content-sections-through-one-renderer-that-varies-their-layout)
- [Draw a loading mark that animates in CSS and stands still under reduced motion](BLUEPRINTS-ComponentsAndForms.md#draw-a-loading-mark-that-animates-in-css-and-stands-still-under-reduced-motion)
- [Cover a GPU canvas with a loading overlay that follows the real stages and fades into the first frame](BLUEPRINTS-ComponentsAndForms.md#cover-a-gpu-canvas-with-a-loading-overlay-that-follows-the-real-stages-and-fades-into-the-first-frame)
- [Show a carousel of still pictures where the browser has no WebGPU](BLUEPRINTS-ComponentsAndForms.md#show-a-carousel-of-still-pictures-where-the-browser-has-no-webgpu)
- [Lay out a player's controls in page markup around the canvas](BLUEPRINTS-ComponentsAndForms.md#lay-out-a-players-controls-in-page-markup-around-the-canvas)
- [Build one scene window with a control bar, keys and stable heights](BLUEPRINTS-ComponentsAndForms.md#build-one-scene-window-with-a-control-bar-keys-and-stable-heights)
- [Define a mark's geometry once and draw it as SVG at any size](BLUEPRINTS-ComponentsAndForms.md#define-a-marks-geometry-once-and-draw-it-as-svg-at-any-size)
- [Organise vector illustrations as code: a data model, primitives, scenes and a key registry](BLUEPRINTS-ComponentsAndForms.md#organise-vector-illustrations-as-code-a-data-model-primitives-scenes-and-a-key-registry)
- [Turn a drawing into inline SVG in one component, with gradient ids no two drawings share](BLUEPRINTS-ComponentsAndForms.md#turn-a-drawing-into-inline-svg-in-one-component-with-gradient-ids-no-two-drawings-share)

### ListsFiltersAndDashboards

- [Share a date-range filter with presets and a custom range](BLUEPRINTS-ListsFiltersAndDashboards.md#share-a-date-range-filter-with-presets-and-a-custom-range)
- [Narrow one filter's choices by another and clear it when the other changes](BLUEPRINTS-ListsFiltersAndDashboards.md#narrow-one-filters-choices-by-another-and-clear-it-when-the-other-changes)
- [Page through a long list with a shared pager](BLUEPRINTS-ListsFiltersAndDashboards.md#page-through-a-long-list-with-a-shared-pager)
- [Show stacked cards on phones and a table on wider screens](BLUEPRINTS-ListsFiltersAndDashboards.md#show-stacked-cards-on-phones-and-a-table-on-wider-screens)
- [Share one row-actions component between the card and table layouts](BLUEPRINTS-ListsFiltersAndDashboards.md#share-one-row-actions-component-between-the-card-and-table-layouts)
- [Act on one row of a list with a per-row busy marker](BLUEPRINTS-ListsFiltersAndDashboards.md#act-on-one-row-of-a-list-with-a-per-row-busy-marker)
- [Point an empty list at the missing prerequisite](BLUEPRINTS-ListsFiltersAndDashboards.md#point-an-empty-list-at-the-missing-prerequisite)
- [Drive add, edit and delete dialogs from one enum signal](BLUEPRINTS-ListsFiltersAndDashboards.md#drive-add-edit-and-delete-dialogs-from-one-enum-signal)
- [Offer "Archive instead" when the server refuses a delete](BLUEPRINTS-ListsFiltersAndDashboards.md#offer-archive-instead-when-the-server-refuses-a-delete)
- [Build a dashboard from one summary request and a quick-add form](BLUEPRINTS-ListsFiltersAndDashboards.md#build-a-dashboard-from-one-summary-request-and-a-quick-add-form)
- [Show a trend against the previous period without dividing by zero](BLUEPRINTS-ListsFiltersAndDashboards.md#show-a-trend-against-the-previous-period-without-dividing-by-zero)

### StylingAndTheming

- [Generate the stylesheet from the Rust files with the packaged Tailwind](BLUEPRINTS-StylingAndTheming.md#generate-the-stylesheet-from-the-rust-files-with-the-packaged-tailwind)
- [Get the packaged Tailwind into the build without installing anything](BLUEPRINTS-StylingAndTheming.md#get-the-packaged-tailwind-into-the-build-without-installing-anything)
- [Know what the build does with tailwind.css and where the stylesheet goes](BLUEPRINTS-StylingAndTheming.md#know-what-the-build-does-with-tailwindcss-and-where-the-stylesheet-goes)
- [Know how the stylesheet reaches the page under the security policy](BLUEPRINTS-StylingAndTheming.md#know-how-the-stylesheet-reaches-the-page-under-the-security-policy)
- [Make every class name visible to the scanner](BLUEPRINTS-StylingAndTheming.md#make-every-class-name-visible-to-the-scanner)
- [Keep the design's class lists as named constants written out in full](BLUEPRINTS-StylingAndTheming.md#keep-the-designs-class-lists-as-named-constants-written-out-in-full)
- [Map data values to Tailwind classes with exhaustive matches](BLUEPRINTS-StylingAndTheming.md#map-data-values-to-tailwind-classes-with-exhaustive-matches)
- [Serve the application's own typeface from a fixed-name asset folder](BLUEPRINTS-StylingAndTheming.md#serve-the-applications-own-typeface-from-a-fixed-name-asset-folder)
- [Give each application its own fixed theme, light or always dark](BLUEPRINTS-StylingAndTheming.md#give-each-application-its-own-fixed-theme-light-or-always-dark)
- [Keep wide tables inside their card on a narrow screen](BLUEPRINTS-StylingAndTheming.md#keep-wide-tables-inside-their-card-on-a-narrow-screen)
- [Import one theme file into every frontend's Tailwind input](BLUEPRINTS-StylingAndTheming.md#import-one-theme-file-into-every-frontends-tailwind-input)
- [Allow only the theme's colours and fonts](BLUEPRINTS-StylingAndTheming.md#allow-only-the-themes-colours-and-fonts)
- [Declare a fluid type scale as tokens and name the type styles with @utility](BLUEPRINTS-StylingAndTheming.md#declare-a-fluid-type-scale-as-tokens-and-name-the-type-styles-with-utility)
- [Keep motion in the theme: one easing, named animations, reduced motion respected](BLUEPRINTS-StylingAndTheming.md#keep-motion-in-the-theme-one-easing-named-animations-reduced-motion-respected)
- [Set page-wide defaults once in the theme's base layer](BLUEPRINTS-StylingAndTheming.md#set-page-wide-defaults-once-in-the-themes-base-layer)
- [Keep the palette in Rust beside the theme tokens, with linear values for GPU code](BLUEPRINTS-StylingAndTheming.md#keep-the-palette-in-rust-beside-the-theme-tokens-with-linear-values-for-gpu-code)
- [Show the design system on a specimen page](BLUEPRINTS-StylingAndTheming.md#show-the-design-system-on-a-specimen-page)
- [Run a design system from one theme, one component crate and one specimen page](BLUEPRINTS-StylingAndTheming.md#run-a-design-system-from-one-theme-one-component-crate-and-one-specimen-page)

### BrowserInterop

- [Put the page language and base classes on html and body from Rust](BLUEPRINTS-BrowserInterop.md#put-the-page-language-and-base-classes-on-html-and-body-from-rust)
- [Give every page its own title through one small component](BLUEPRINTS-BrowserInterop.md#give-every-page-its-own-title-through-one-small-component)
- [Lock the page behind a dialog from scrolling](BLUEPRINTS-BrowserInterop.md#lock-the-page-behind-a-dialog-from-scrolling)
- [Wait for the next animation frame or a timer from Rust, with no JavaScript](BLUEPRINTS-BrowserInterop.md#wait-for-the-next-animation-frame-or-a-timer-from-rust-with-no-javascript)
- [Write to the console and the title so a run without a screen can read it](BLUEPRINTS-BrowserInterop.md#write-to-the-console-and-the-title-so-a-run-without-a-screen-can-read-it)
- [Report the size of the WebAssembly memory](BLUEPRINTS-BrowserInterop.md#report-the-size-of-the-webassembly-memory)
- [Start work when an element comes well into view with onvisible and a sentinel](BLUEPRINTS-BrowserInterop.md#start-work-when-an-element-comes-well-into-view-with-onvisible-and-a-sentinel)
- [Read prefers-reduced-motion from CSS through a probe element](BLUEPRINTS-BrowserInterop.md#read-prefers-reduced-motion-from-css-through-a-probe-element)
- [Draw over page elements from a fixed full-window canvas by reading where they are each frame](BLUEPRINTS-BrowserInterop.md#draw-over-page-elements-from-a-fixed-full-window-canvas-by-reading-where-they-are-each-frame)
- [Show a WebGPU canvas full screen at the resolution it already draws at](BLUEPRINTS-BrowserInterop.md#show-a-webgpu-canvas-full-screen-at-the-resolution-it-already-draws-at)

### BackendDataAndServices

- [Split the backend into a wire library, a data library and the API](BLUEPRINTS-BackendDataAndServices.md#split-the-backend-into-a-wire-library-a-data-library-and-the-api)
- [Keep small shared domain rules in the wire library](BLUEPRINTS-BackendDataAndServices.md#keep-small-shared-domain-rules-in-the-wire-library)
- [Give each configuration section a small class with defaults and the variable name in its docs](BLUEPRINTS-BackendDataAndServices.md#give-each-configuration-section-a-small-class-with-defaults-and-the-variable-name-in-its-docs)
- [Read the settings after every configuration source is in](BLUEPRINTS-BackendDataAndServices.md#read-the-settings-after-every-configuration-source-is-in)
- [Fail start-up with one message that lists every configuration problem](BLUEPRINTS-BackendDataAndServices.md#fail-start-up-with-one-message-that-lists-every-configuration-problem)
- [Hand a start-up finding to the API through a singleton](BLUEPRINTS-BackendDataAndServices.md#hand-a-start-up-finding-to-the-api-through-a-singleton)
- [Work out a city's local time, with a fallback when the machine has no time-zone data](BLUEPRINTS-BackendDataAndServices.md#work-out-a-citys-local-time-with-a-fallback-when-the-machine-has-no-time-zone-data)
- [Write CSV that a spreadsheet cannot run as a formula](BLUEPRINTS-BackendDataAndServices.md#write-csv-that-a-spreadsheet-cannot-run-as-a-formula)
- [Keep every visitor-visible word in JSON files embedded in a content library](BLUEPRINTS-BackendDataAndServices.md#keep-every-visitor-visible-word-in-json-files-embedded-in-a-content-library)
- [Read the content files strictly and fail on the first bad one](BLUEPRINTS-BackendDataAndServices.md#read-the-content-files-strictly-and-fail-on-the-first-bad-one)

### PostgreSqlDataAccess

- [Build one data source for the application and log through it](BLUEPRINTS-PostgreSqlDataAccess.md#build-one-data-source-for-the-application-and-log-through-it)
- [Open a pooled connection per call and give it back promptly](BLUEPRINTS-PostgreSqlDataAccess.md#open-a-pooled-connection-per-call-and-give-it-back-promptly)
- [Change a connection string with PgSqlConnectionStringBuilder](BLUEPRINTS-PostgreSqlDataAccess.md#change-a-connection-string-with-pgsqlconnectionstringbuilder)
- [Write repositories over one data source, every query scoped to the user](BLUEPRINTS-PostgreSqlDataAccess.md#write-repositories-over-one-data-source-every-query-scoped-to-the-user)
- [Keep the owner filter in joins, subqueries and LEFT JOIN conditions](BLUEPRINTS-PostgreSqlDataAccess.md#keep-the-owner-filter-in-joins-subqueries-and-left-join-conditions)
- [Make the schema itself keep each user's rows apart](BLUEPRINTS-PostgreSqlDataAccess.md#make-the-schema-itself-keep-each-users-rows-apart)
- [Pass query values as named parameters from an anonymous object](BLUEPRINTS-PostgreSqlDataAccess.md#pass-query-values-as-named-parameters-from-an-anonymous-object)
- [Map rows to classes by column name](BLUEPRINTS-PostgreSqlDataAccess.md#map-rows-to-classes-by-column-name)
- [Read zero or one row, and choose between Single and First](BLUEPRINTS-PostgreSqlDataAccess.md#read-zero-or-one-row-and-choose-between-single-and-first)
- [Read one value with ExecuteScalarAsync](BLUEPRINTS-PostgreSqlDataAccess.md#read-one-value-with-executescalarasync)
- [Read an aggregate row without a class](BLUEPRINTS-PostgreSqlDataAccess.md#read-an-aggregate-row-without-a-class)
- [Build the parameters as a dictionary when the WHERE clause is built at run time](BLUEPRINTS-PostgreSqlDataAccess.md#build-the-parameters-as-a-dictionary-when-the-where-clause-is-built-at-run-time)
- [Query a filtered page and its totals with optional filters](BLUEPRINTS-PostgreSqlDataAccess.md#query-a-filtered-page-and-its-totals-with-optional-filters)
- [Compute dashboard figures in one statement with FILTER](BLUEPRINTS-PostgreSqlDataAccess.md#compute-dashboard-figures-in-one-statement-with-filter)
- [Insert a row and get the stored row back](BLUEPRINTS-PostgreSqlDataAccess.md#insert-a-row-and-get-the-stored-row-back)
- [Update a row and tell "updated" from "not found"](BLUEPRINTS-PostgreSqlDataAccess.md#update-a-row-and-tell-updated-from-not-found)
- [Make a check-and-change safe under concurrency in one statement](BLUEPRINTS-PostgreSqlDataAccess.md#make-a-check-and-change-safe-under-concurrency-in-one-statement)
- [Run several statements in one transaction](BLUEPRINTS-PostgreSqlDataAccess.md#run-several-statements-in-one-transaction)
- [Pass and read NULL deliberately](BLUEPRINTS-PostgreSqlDataAccess.md#pass-and-read-null-deliberately)
- [Store instants as UTC and days as dates](BLUEPRINTS-PostgreSqlDataAccess.md#store-instants-as-utc-and-days-as-dates)
- [Store binary values as bytea and look them up by value](BLUEPRINTS-PostgreSqlDataAccess.md#store-binary-values-as-bytea-and-look-them-up-by-value)
- [Make names unique and searchable ignoring case](BLUEPRINTS-PostgreSqlDataAccess.md#make-names-unique-and-searchable-ignoring-case)
- [Catch a server error by its SQLSTATE and constraint name](BLUEPRINTS-PostgreSqlDataAccess.md#catch-a-server-error-by-its-sqlstate-and-constraint-name)
- [Turn constraint violations into errors the API can answer with](BLUEPRINTS-PostgreSqlDataAccess.md#turn-constraint-violations-into-errors-the-api-can-answer-with)
- [Version the database schema with embedded SQL scripts applied at start-up](BLUEPRINTS-PostgreSqlDataAccess.md#version-the-database-schema-with-embedded-sql-scripts-applied-at-start-up)
- [Create the application database from the maintenance database](BLUEPRINTS-PostgreSqlDataAccess.md#create-the-application-database-from-the-maintenance-database)
- [Run a whole SQL script as one command with no time limit](BLUEPRINTS-PostgreSqlDataAccess.md#run-a-whole-sql-script-as-one-command-with-no-time-limit)
- [Let several instances start at once with PostgreSQL advisory locks](BLUEPRINTS-PostgreSqlDataAccess.md#let-several-instances-start-at-once-with-postgresql-advisory-locks)
- [Add the next schema script](BLUEPRINTS-PostgreSqlDataAccess.md#add-the-next-schema-script)
- [Migrate the database and seed demo data before serving requests](BLUEPRINTS-PostgreSqlDataAccess.md#migrate-the-database-and-seed-demo-data-before-serving-requests)
- [Seed deterministic demo data once](BLUEPRINTS-PostgreSqlDataAccess.md#seed-deterministic-demo-data-once)
- [Report the schema version from the health probe](BLUEPRINTS-PostgreSqlDataAccess.md#report-the-schema-version-from-the-health-probe)

### RedisCaching

- [Add the Redis connection string and the cache's settings to the backend's settings](BLUEPRINTS-RedisCaching.md#add-the-redis-connection-string-and-the-caches-settings-to-the-backends-settings)
- [Register one connection multiplexer for the whole backend](BLUEPRINTS-RedisCaching.md#register-one-connection-multiplexer-for-the-whole-backend)
- [Put a cache in front of a repository without the controller knowing](BLUEPRINTS-RedisCaching.md#put-a-cache-in-front-of-a-repository-without-the-controller-knowing)
- [Design cache keys per user: one hash per user, one field per query](BLUEPRINTS-RedisCaching.md#design-cache-keys-per-user-one-hash-per-user-one-field-per-query)
- [Store a cached value as JSON and set its expiry in the same transaction](BLUEPRINTS-RedisCaching.md#store-a-cached-value-as-json-and-set-its-expiry-in-the-same-transaction)
- [Clear a user's cached data at the one place every change already passes](BLUEPRINTS-RedisCaching.md#clear-a-users-cached-data-at-the-one-place-every-change-already-passes)
- [Keep the site working when Redis is not](BLUEPRINTS-RedisCaching.md#keep-the-site-working-when-redis-is-not)

### SecurityAndAuth

- [Keep the access and refresh tokens in HttpOnly cookies scoped to the API](BLUEPRINTS-SecurityAndAuth.md#keep-the-access-and-refresh-tokens-in-httponly-cookies-scoped-to-the-api)
- [Issue short-lived signed access tokens that name the user and the session](BLUEPRINTS-SecurityAndAuth.md#issue-short-lived-signed-access-tokens-that-name-the-user-and-the-session)
- [Configure JwtBearer to read the access token from a cookie](BLUEPRINTS-SecurityAndAuth.md#configure-jwtbearer-to-read-the-access-token-from-a-cookie)
- [Read the user and session ids from the principal](BLUEPRINTS-SecurityAndAuth.md#read-the-user-and-session-ids-from-the-principal)
- [Check a password without revealing which usernames exist](BLUEPRINTS-SecurityAndAuth.md#check-a-password-without-revealing-which-usernames-exist)
- [Start a session when the user registers or signs in](BLUEPRINTS-SecurityAndAuth.md#start-a-session-when-the-user-registers-or-signs-in)
- [Let the frontend ask who is signed in](BLUEPRINTS-SecurityAndAuth.md#let-the-frontend-ask-who-is-signed-in)
- [Mark the one action that renews an expired session](BLUEPRINTS-SecurityAndAuth.md#mark-the-one-action-that-renews-an-expired-session)
- [Store only a hash of the refresh token and rotate it on every refresh](BLUEPRINTS-SecurityAndAuth.md#store-only-a-hash-of-the-refresh-token-and-rotate-it-on-every-refresh)
- [Rotate the refresh token in one UPDATE and catch a reused token](BLUEPRINTS-SecurityAndAuth.md#rotate-the-refresh-token-in-one-update-and-catch-a-reused-token)
- [Sign out at once, in every tab of the session](BLUEPRINTS-SecurityAndAuth.md#sign-out-at-once-in-every-tab-of-the-session)
- [Change the password and end every other session](BLUEPRINTS-SecurityAndAuth.md#change-the-password-and-end-every-other-session)
- [Rate-limit sign-in, register and refresh with the standard 429 body](BLUEPRINTS-SecurityAndAuth.md#rate-limit-sign-in-register-and-refresh-with-the-standard-429-body)
- [Sign in and go on to where the user was heading](BLUEPRINTS-SecurityAndAuth.md#sign-in-and-go-on-to-where-the-user-was-heading)
- [Create an account and let the session effect take the user in](BLUEPRINTS-SecurityAndAuth.md#create-an-account-and-let-the-session-effect-take-the-user-in)
- [Send a signed-out visitor to sign-in and bring them back](BLUEPRINTS-SecurityAndAuth.md#send-a-signed-out-visitor-to-sign-in-and-bring-them-back)
- [Accept a return path only when it stays inside the application](BLUEPRINTS-SecurityAndAuth.md#accept-a-return-path-only-when-it-stays-inside-the-application)
- [Sign out at once and tell the server in a task that outlives the page](BLUEPRINTS-SecurityAndAuth.md#sign-out-at-once-and-tell-the-server-in-a-task-that-outlives-the-page)
- [Carry sign-in across applications with a cookie the API path receives](BLUEPRINTS-SecurityAndAuth.md#carry-sign-in-across-applications-with-a-cookie-the-api-path-receives)
- [Scope every read and write to the signed-in user](BLUEPRINTS-SecurityAndAuth.md#scope-every-read-and-write-to-the-signed-in-user)
- [Declare the request marker even when nothing needs sign-in](BLUEPRINTS-SecurityAndAuth.md#declare-the-request-marker-even-when-nothing-needs-sign-in)
- [Accept the dev server's origin for hubs in Development only](BLUEPRINTS-SecurityAndAuth.md#accept-the-dev-servers-origin-for-hubs-in-development-only)
- [Send a Content-Security-Policy that lets WebAssembly compile and nothing more](BLUEPRINTS-SecurityAndAuth.md#send-a-content-security-policy-that-lets-webassembly-compile-and-nothing-more)
- [Set the Content-Security-Policy from the application's own settings](BLUEPRINTS-SecurityAndAuth.md#set-the-content-security-policy-from-the-applications-own-settings)
- [Set the browser tab's title without document::Title](BLUEPRINTS-SecurityAndAuth.md#set-the-browser-tabs-title-without-documenttitle)
- [Keep one user's generated file out of every cache](BLUEPRINTS-SecurityAndAuth.md#keep-one-users-generated-file-out-of-every-cache)
- [Keep text that looks like a formula as text in a workbook](BLUEPRINTS-SecurityAndAuth.md#keep-text-that-looks-like-a-formula-as-text-in-a-workbook)

### Testing-ProjectsAndAssertions

- [Set up the backend's test projects](BLUEPRINTS-Testing-ProjectsAndAssertions.md#set-up-the-backends-test-projects)
- [Run the tests on Microsoft.Testing.Platform from the repository's global.json](BLUEPRINTS-Testing-ProjectsAndAssertions.md#run-the-tests-on-microsofttestingplatform-from-the-repositorys-globaljson)
- [Put the test projects in a Tests folder of the sample's solution](BLUEPRINTS-Testing-ProjectsAndAssertions.md#put-the-test-projects-in-a-tests-folder-of-the-samples-solution)
- [Name test files, classes and methods the way the samples do](BLUEPRINTS-Testing-ProjectsAndAssertions.md#name-test-files-classes-and-methods-the-way-the-samples-do)
- [Compare what each sample tests](BLUEPRINTS-Testing-ProjectsAndAssertions.md#compare-what-each-sample-tests)
- [Assert equality, identity and null with Be, BeSameAs and BeNull](BLUEPRINTS-Testing-ProjectsAndAssertions.md#assert-equality-identity-and-null-with-be-besameas-and-benull)
- [Assert collections: in order with Equal, as a set with BeEquivalentTo](BLUEPRINTS-Testing-ProjectsAndAssertions.md#assert-collections-in-order-with-equal-as-a-set-with-beequivalentto)
- [Assert strings: Contain, StartWith, EndWith, MatchRegex and HaveLength](BLUEPRINTS-Testing-ProjectsAndAssertions.md#assert-strings-contain-startwith-endwith-matchregex-and-havelength)
- [Assert that async code throws, and check its fields](BLUEPRINTS-Testing-ProjectsAndAssertions.md#assert-that-async-code-throws-and-check-its-fields)
- [Pin a JSON body's member names and values without deserializing it](BLUEPRINTS-Testing-ProjectsAndAssertions.md#pin-a-json-bodys-member-names-and-values-without-deserializing-it)
- [Write facts, and theories whose cases are inline data](BLUEPRINTS-Testing-ProjectsAndAssertions.md#write-facts-and-theories-whose-cases-are-inline-data)
- [Share one database or one host per test class with a class fixture](BLUEPRINTS-Testing-ProjectsAndAssertions.md#share-one-database-or-one-host-per-test-class-with-a-class-fixture)
- [Pass the test's cancellation token to every call that waits](BLUEPRINTS-Testing-ProjectsAndAssertions.md#pass-the-tests-cancellation-token-to-every-call-that-waits)
- [Fail, never skip, when a test's outside dependency is missing](BLUEPRINTS-Testing-ProjectsAndAssertions.md#fail-never-skip-when-a-tests-outside-dependency-is-missing)

### Testing-EndpointsSecurityAndHubs

- [Host the real backend in tests with its own content root and a fake built frontend](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#host-the-real-backend-in-tests-with-its-own-content-root-and-a-fake-built-frontend)
- [Choose between the in-memory test server and a real Kestrel port](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#choose-between-the-in-memory-test-server-and-a-real-kestrel-port)
- [Vary the backend's configuration per test class with small factory subclasses](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#vary-the-backends-configuration-per-test-class-with-small-factory-subclasses)
- [Talk to the API in tests the way the browser does](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#talk-to-the-api-in-tests-the-way-the-browser-does)
- [Create test data through the API with a small vocabulary of helpers](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#create-test-data-through-the-api-with-a-small-vocabulary-of-helpers)
- [Fix the server's date in tests with a clock the test host supplies](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#fix-the-servers-date-in-tests-with-a-clock-the-test-host-supplies)
- [Assert the platform's error body in one helper](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#assert-the-platforms-error-body-in-one-helper)
- [Test a create action: 201, Location, contract shape and normalised input](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-a-create-action-201-location-contract-shape-and-normalised-input)
- [Test validation: the field list of the standard error body](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-validation-the-field-list-of-the-standard-error-body)
- [Test a malformed or wrong-type request body](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-a-malformed-or-wrong-type-request-body)
- [Test not-found and conflict answers for every verb](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-not-found-and-conflict-answers-for-every-verb)
- [Test a list action's order, filters, paging and totals](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-a-list-actions-order-filters-paging-and-totals)
- [Test an action that depends on today's date by letting the caller pass the date](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-an-action-that-depends-on-todays-date-by-letting-the-caller-pass-the-date)
- [Test a CSV download: content type, file name and exact lines](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-a-csv-download-content-type-file-name-and-exact-lines)
- [Test how the backend serves the built frontend](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-how-the-backend-serves-the-built-frontend)
- [Test that the API works before the frontend is built](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-that-the-api-works-before-the-frontend-is-built)
- [Test that every protected route answers an empty 401 when signed out](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-that-every-protected-route-answers-an-empty-401-when-signed-out)
- [Test sign-in cookies: path, flags and lifetime](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-sign-in-cookies-path-flags-and-lifetime)
- [Test that a failed sign-in does not say which part was wrong](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-that-a-failed-sign-in-does-not-say-which-part-was-wrong)
- [Test session revocation and refresh-token rotation with several clients](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-session-revocation-and-refresh-token-rotation-with-several-clients)
- [Check that tokens and passwords never leave the server](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#check-that-tokens-and-passwords-never-leave-the-server)
- [Test the request marker: missing, wrong, and that a refused request changed nothing](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-the-request-marker-missing-wrong-and-that-a-refused-request-changed-nothing)
- [Test rate limits with a factory that lowers them](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-rate-limits-with-a-factory-that-lowers-them)
- [Test the security headers on every kind of response](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-the-security-headers-on-every-kind-of-response)
- [Test SignalR hubs over the test server's WebSocket without a client package](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-signalr-hubs-over-the-test-servers-websocket-without-a-client-package)
- [Test the hubs' Origin and sign-in rules](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-the-hubs-origin-and-sign-in-rules)
- [Test which hubs need a session at the negotiate request](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-which-hubs-need-a-session-at-the-negotiate-request)
- [Test a hub method's refusal as the sentence the user will see](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-a-hub-methods-refusal-as-the-sentence-the-user-will-see)
- [Test that a REST action is announced on a hub, and only to its owner](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-that-a-rest-action-is-announced-on-a-hub-and-only-to-its-owner)
- [Send from the server side in a test through the hub context, and resend until heard](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#send-from-the-server-side-in-a-test-through-the-hub-context-and-resend-until-heard)
- [Test a hub's bookkeeping classes without a connection](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#test-a-hubs-bookkeeping-classes-without-a-connection)
- [Hand time and randomness to the code under test](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#hand-time-and-randomness-to-the-code-under-test)
- [Build hub messages in public static methods tests can call](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md#build-hub-messages-in-public-static-methods-tests-can-call)

### Testing-DatabaseContainers

- [Find out whether Docker is there, and fail with a message that says what to do](BLUEPRINTS-Testing-DatabaseContainers.md#find-out-whether-docker-is-there-and-fail-with-a-message-that-says-what-to-do)
- [Pull the image only when it is missing](BLUEPRINTS-Testing-DatabaseContainers.md#pull-the-image-only-when-it-is-missing)
- [Create a throw-away PostgreSQL container with labels, a free port and a TCP health check](BLUEPRINTS-Testing-DatabaseContainers.md#create-a-throw-away-postgresql-container-with-labels-a-free-port-and-a-tcp-health-check)
- [Wait until the test server is healthy, then until it takes a connection](BLUEPRINTS-Testing-DatabaseContainers.md#wait-until-the-test-server-is-healthy-then-until-it-takes-a-connection)
- [Remove the test container when the run ends, and orphans from crashed runs](BLUEPRINTS-Testing-DatabaseContainers.md#remove-the-test-container-when-the-run-ends-and-orphans-from-crashed-runs)
- [Give each test class its own migrated database](BLUEPRINTS-Testing-DatabaseContainers.md#give-each-test-class-its-own-migrated-database)
- [Point each API test class at its own database and let start-up create it](BLUEPRINTS-Testing-DatabaseContainers.md#point-each-api-test-class-at-its-own-database-and-let-start-up-create-it)
- [Test that start-up refuses a missing connection string](BLUEPRINTS-Testing-DatabaseContainers.md#test-that-start-up-refuses-a-missing-connection-string)
- [Query the test database directly to check what the code did](BLUEPRINTS-Testing-DatabaseContainers.md#query-the-test-database-directly-to-check-what-the-code-did)
- [Assert what the database stored: empty text, NULLs and UTC times](BLUEPRINTS-Testing-DatabaseContainers.md#assert-what-the-database-stored-empty-text-nulls-and-utc-times)
- [Test a repository's refusals against the real database](BLUEPRINTS-Testing-DatabaseContainers.md#test-a-repositorys-refusals-against-the-real-database)
- [Test schema migrations against a throw-away database](BLUEPRINTS-Testing-DatabaseContainers.md#test-schema-migrations-against-a-throw-away-database)
- [Prove user isolation with a scenario test at both layers](BLUEPRINTS-Testing-DatabaseContainers.md#prove-user-isolation-with-a-scenario-test-at-both-layers)
- [Test deterministic demo data by seeding two databases](BLUEPRINTS-Testing-DatabaseContainers.md#test-deterministic-demo-data-by-seeding-two-databases)

### Testing-MockingBasics

- [Keep mocked unit tests in their own project beside the Docker-backed tests](BLUEPRINTS-Testing-MockingBasics.md#keep-mocked-unit-tests-in-their-own-project-beside-the-docker-backed-tests)
- [Decide what to mock and what to run for real](BLUEPRINTS-Testing-MockingBasics.md#decide-what-to-mock-and-what-to-run-for-real)
- [Write the assertions with SilverAssertions so a failure explains itself](BLUEPRINTS-Testing-MockingBasics.md#write-the-assertions-with-silverassertions-so-a-failure-explains-itself)
- [Match a call's arguments precisely](BLUEPRINTS-Testing-MockingBasics.md#match-a-calls-arguments-precisely)
- [Capture what a dependency was given](BLUEPRINTS-Testing-MockingBasics.md#capture-what-a-dependency-was-given)
- [Return different answers on successive calls](BLUEPRINTS-Testing-MockingBasics.md#return-different-answers-on-successive-calls)
- [Make a dependency fail and check what the code turns the failure into](BLUEPRINTS-Testing-MockingBasics.md#make-a-dependency-fail-and-check-what-the-code-turns-the-failure-into)
- [Mock a library's interface to produce a failure on cue](BLUEPRINTS-Testing-MockingBasics.md#mock-a-librarys-interface-to-produce-a-failure-on-cue)
- [Verify what was called, how often, and that nothing else was](BLUEPRINTS-Testing-MockingBasics.md#verify-what-was-called-how-often-and-that-nothing-else-was)
- [Choose a strict mock to prove a dependency is never asked](BLUEPRINTS-Testing-MockingBasics.md#choose-a-strict-mock-to-prove-a-dependency-is-never-asked)
- [Check that two side effects happen in the right order](BLUEPRINTS-Testing-MockingBasics.md#check-that-two-side-effects-happen-in-the-right-order)
- [Verify a log line through a mocked ILogger](BLUEPRINTS-Testing-MockingBasics.md#verify-a-log-line-through-a-mocked-ilogger)
- [Let AutoMockData build the class under test and its mocks](BLUEPRINTS-Testing-MockingBasics.md#let-automockdata-build-the-class-under-test-and-its-mocks)
- [Wait in a test for something that happens on another thread](BLUEPRINTS-Testing-MockingBasics.md#wait-in-a-test-for-something-that-happens-on-another-thread)

### Testing-ControllersHubsAndSeams

- [Put an interface on a concrete dependency only where a test needs a seam](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#put-an-interface-on-a-concrete-dependency-only-where-a-test-needs-a-seam)
- [Read the clock through TimeProvider and stop it in a test](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#read-the-clock-through-timeprovider-and-stop-it-in-a-test)
- [Step a mocked clock through a sequence of instants](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#step-a-mocked-clock-through-a-sequence-of-instants)
- [Make made-up values repeatable: pass the Random in, seed it or mock it](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#make-made-up-values-repeatable-pass-the-random-in-seed-it-or-mock-it)
- [Give a controller or hub a signed-in user without a token](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#give-a-controller-or-hub-a-signed-in-user-without-a-token)
- [Unit-test a controller action with mocked repositories](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#unit-test-a-controller-action-with-mocked-repositories)
- [Assert the standard error body from a controller unit test](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#assert-the-standard-error-body-from-a-controller-unit-test)
- [Unit-test a SignalR hub method with a mocked caller context and clients](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#unit-test-a-signalr-hub-method-with-a-mocked-caller-context-and-clients)
- [Assert that a hub method refuses with a message fit to show](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#assert-that-a-hub-method-refuses-with-a-message-fit-to-show)
- [Test a service that sends through IHubContext](BLUEPRINTS-Testing-ControllersHubsAndSeams.md#test-a-service-that-sends-through-ihubcontext)

### Testing-DocumentsCachesAndContent

- [Test a zip download end to end and a zip builder on its own](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-a-zip-download-end-to-end-and-a-zip-builder-on-its-own)
- [Test a generated PDF: page count, metadata, fonts and bookmarks](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-a-generated-pdf-page-count-metadata-fonts-and-bookmarks)
- [Test a workbook download by reading it back with FreePPlus](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-a-workbook-download-by-reading-it-back-with-freepplus)
- [Prove every generated download needs sign-in and holds only the user's own data](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#prove-every-generated-download-needs-sign-in-and-holds-only-the-users-own-data)
- [Start a throw-away Redis container for tests through CodeBrix.Docker](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#start-a-throw-away-redis-container-for-tests-through-codebrixdocker)
- [Test the cache against a real Redis server with a key prefix per test](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-the-cache-against-a-real-redis-server-with-a-key-prefix-per-test)
- [Test caching end to end through the real pipeline](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-caching-end-to-end-through-the-real-pipeline)
- [Test publish/subscribe delivery order on a real server](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-publishsubscribe-delivery-order-on-a-real-server)
- [Prove the embedded content is the source folder, and that a typo fails](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#prove-the-embedded-content-is-the-source-folder-and-that-a-typo-fails)
- [Check that every required text is present by walking the contract classes](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#check-that-every-required-text-is-present-by-walking-the-contract-classes)
- [Check the content's links and keys against the frontend's own Rust source](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#check-the-contents-links-and-keys-against-the-frontends-own-rust-source)
- [Apply wording rules to every content string and every string literal of the frontends](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#apply-wording-rules-to-every-content-string-and-every-string-literal-of-the-frontends)
- [Compute a stated fact from the data with one calculator a tool and a test share](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#compute-a-stated-fact-from-the-data-with-one-calculator-a-tool-and-a-test-share)
- [Test that the theme tokens and the Rust palette agree](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-that-the-theme-tokens-and-the-rust-palette-agree)
- [Test every scene of the catalogue against the model files it names](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-every-scene-of-the-catalogue-against-the-model-files-it-names)
- [Test that every scene has its stills and that each list and its folder agree](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-that-every-scene-has-its-stills-and-that-each-list-and-its-folder-agree)
- [Test the page fonts: every face the theme names exists and every folder carries its license](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#test-the-page-fonts-every-face-the-theme-names-exists-and-every-folder-carries-its-license)
- [Keep GPU packages out of the backend with a test](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#keep-gpu-packages-out-of-the-backend-with-a-test)
- [Keep each scene within size, instance and triangle budgets in a test](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#keep-each-scene-within-size-instance-and-triangle-budgets-in-a-test)
- [Guard the light page and the loader table with source tests](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#guard-the-light-page-and-the-loader-table-with-source-tests)
- [Check in a browser which pieces a page downloads, with and without WebGPU](BLUEPRINTS-Testing-DocumentsCachesAndContent.md#check-in-a-browser-which-pieces-a-page-downloads-with-and-without-webgpu)

### Testing-BuildProgramAndFrontend

- [Prove in a unit test that the real backend's contract is fully declared](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#prove-in-a-unit-test-that-the-real-backends-contract-is-fully-declared)
- [Guard that the frontend states no fact about the backend by hand](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#guard-that-the-frontend-states-no-fact-about-the-backend-by-hand)
- [Test the build program's options and the platform steps against a throw-away folder](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#test-the-build-programs-options-and-the-platform-steps-against-a-throw-away-folder)
- [Test the build program's tool runner and certificate step with throw-away files](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#test-the-build-programs-tool-runner-and-certificate-step-with-throw-away-files)
- [Test the build program's own helpers as ordinary pure code](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#test-the-build-programs-own-helpers-as-ordinary-pure-code)
- [Guard the application's own rules with ordinary tests](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#guard-the-applications-own-rules-with-ordinary-tests)
- [Run the frontend's own tests natively with cargo](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#run-the-frontends-own-tests-natively-with-cargo)
- [Test the generated contract's JSON shape natively](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#test-the-generated-contracts-json-shape-natively)
- [Keep the chart arithmetic in pure functions with native tests](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#keep-the-chart-arithmetic-in-pure-functions-with-native-tests)
- [Test hub handling natively with the fake hub](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#test-hub-handling-natively-with-the-fake-hub)
- [Test an assets library against the real files copied beside the tests](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#test-an-assets-library-against-the-real-files-copied-beside-the-tests)
- [Assert media properties from a file's header in a unit test](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#assert-media-properties-from-a-files-header-in-a-unit-test)
- [Run an in-page self-test from an address switch and report PASS and FAIL lines](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#run-an-in-page-self-test-from-an-address-switch-and-report-pass-and-fail-lines)
- [Wait for a condition frame by frame in a self-test](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#wait-for-a-condition-frame-by-frame-in-a-self-test)
- [Record every frame a canvas is handed with a probe layer](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#record-every-frame-a-canvas-is-handed-with-a-probe-layer)
- [Measure a clock's smoothness against the animation-frame timestamps](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#measure-a-clocks-smoothness-against-the-animation-frame-timestamps)
- [Wrap the registered sound provider to record what the clocks ask for](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#wrap-the-registered-sound-provider-to-record-what-the-clocks-ask-for)
- [Let a headless driver give the first click](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#let-a-headless-driver-give-the-first-click)
- [Add a canvas to a running clock and check that it draws](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#add-a-canvas-to-a-running-clock-and-check-that-it-draws)
- [Prove in the page that splitting left the main file's text formatting whole](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#prove-in-the-page-that-splitting-left-the-main-files-text-formatting-whole)
- [Give a browser check stable ids to read](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#give-a-browser-check-stable-ids-to-read)
- [Check a built and deployed site in a real browser before calling it done](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#check-a-built-and-deployed-site-in-a-real-browser-before-calling-it-done)
- [Check a several-application site in a browser](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#check-a-several-application-site-in-a-browser)
- [Verify the split in the browser's network log](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#verify-the-split-in-the-browsers-network-log)
- [Keep a checklist of what only eyes and ears can judge](BLUEPRINTS-Testing-BuildProgramAndFrontend.md#keep-a-checklist-of-what-only-eyes-and-ears-can-judge)

### Testing-FrontendNativeAndInPage

- [Test the engine's maths natively by keeping browser code out of it](BLUEPRINTS-Testing-FrontendNativeAndInPage.md#test-the-engines-maths-natively-by-keeping-browser-code-out-of-it)
- [Test shared geometry natively against a file another tool writes](BLUEPRINTS-Testing-FrontendNativeAndInPage.md#test-shared-geometry-natively-against-a-file-another-tool-writes)
- [Route a film's browser calls through one host module so it also compiles natively](BLUEPRINTS-Testing-FrontendNativeAndInPage.md#route-a-films-browser-calls-through-one-host-module-so-it-also-compiles-natively)
- [Open a scene at a fixed moment and camera from the address for repeatable pictures](BLUEPRINTS-Testing-FrontendNativeAndInPage.md#open-a-scene-at-a-fixed-moment-and-camera-from-the-address-for-repeatable-pictures)
- [Sweep every version and every wipe through the renderer and report the worst counters](BLUEPRINTS-Testing-FrontendNativeAndInPage.md#sweep-every-version-and-every-wipe-through-the-renderer-and-report-the-worst-counters)

### SplittingIntoSeveralApplications

- [Weigh what a split saves against what it costs](BLUEPRINTS-SplittingIntoSeveralApplications.md#weigh-what-a-split-saves-against-what-it-costs)
- [Keep each frontend application a crate of its own](BLUEPRINTS-SplittingIntoSeveralApplications.md#keep-each-frontend-application-a-crate-of-its-own)
- [Decide which heavy add-in crates each application compiles in](BLUEPRINTS-SplittingIntoSeveralApplications.md#decide-which-heavy-add-in-crates-each-application-compiles-in)
- [Name several frontend applications in one build program](BLUEPRINTS-SplittingIntoSeveralApplications.md#name-several-frontend-applications-in-one-build-program)
- [Serve every frontend application from a backend that names none of them](BLUEPRINTS-SplittingIntoSeveralApplications.md#serve-every-frontend-application-from-a-backend-that-names-none-of-them)
- [Let the build program give each application its base path](BLUEPRINTS-SplittingIntoSeveralApplications.md#let-the-build-program-give-each-application-its-base-path)
- [Link the favicon below the application's own address in index.html](BLUEPRINTS-SplittingIntoSeveralApplications.md#link-the-favicon-below-the-applications-own-address-in-indexhtml)
- [Build all frontend applications, or only one, from the same command](BLUEPRINTS-SplittingIntoSeveralApplications.md#build-all-frontend-applications-or-only-one-from-the-same-command)
- [Write the same generated client into every frontend application](BLUEPRINTS-SplittingIntoSeveralApplications.md#write-the-same-generated-client-into-every-frontend-application)
- [Share one vendor folder of crates between all frontend applications](BLUEPRINTS-SplittingIntoSeveralApplications.md#share-one-vendor-folder-of-crates-between-all-frontend-applications)
- [Give the root application a landing page that opens the others](BLUEPRINTS-SplittingIntoSeveralApplications.md#give-the-root-application-a-landing-page-that-opens-the-others)
- [Name the other applications' addresses once and route links by their prefix](BLUEPRINTS-SplittingIntoSeveralApplications.md#name-the-other-applications-addresses-once-and-route-links-by-their-prefix)
- [Serve one copy of the fonts for every application](BLUEPRINTS-SplittingIntoSeveralApplications.md#serve-one-copy-of-the-fonts-for-every-application)
- [Keep the code several frontends share in a local path crate](BLUEPRINTS-SplittingIntoSeveralApplications.md#keep-the-code-several-frontends-share-in-a-local-path-crate)
- [Keep the shared crate's dependencies to what every application already has](BLUEPRINTS-SplittingIntoSeveralApplications.md#keep-the-shared-crates-dependencies-to-what-every-application-already-has)
- [Hand the platform's timer into a shared component instead of naming the platform crate](BLUEPRINTS-SplittingIntoSeveralApplications.md#hand-the-platforms-timer-into-a-shared-component-instead-of-naming-the-platform-crate)
- [Frame every application's pages with the shared bar, loading mark and footer](BLUEPRINTS-SplittingIntoSeveralApplications.md#frame-every-applications-pages-with-the-shared-bar-loading-mark-and-footer)
- [Keep the engine packages out of the backend with a test](BLUEPRINTS-SplittingIntoSeveralApplications.md#keep-the-engine-packages-out-of-the-backend-with-a-test)

### CodeSplittingAndLazyLoading

- [Decide per application whether it is split, and say so in the build program](BLUEPRINTS-CodeSplittingAndLazyLoading.md#decide-per-application-whether-it-is-split-and-say-so-in-the-build-program)
- [Keep what every page needs in the main file](BLUEPRINTS-CodeSplittingAndLazyLoading.md#keep-what-every-page-needs-in-the-main-file)
- [Choose between a route per item and one route with a loader per item](BLUEPRINTS-CodeSplittingAndLazyLoading.md#choose-between-a-route-per-item-and-one-route-with-a-loader-per-item)
- [Compare what each sample puts behind split points](BLUEPRINTS-CodeSplittingAndLazyLoading.md#compare-what-each-sample-puts-behind-split-points)
- [Switch bundle splitting on for one frontend application](BLUEPRINTS-CodeSplittingAndLazyLoading.md#switch-bundle-splitting-on-for-one-frontend-application)
- [Leave the wasm-split feature off in an application that is not split](BLUEPRINTS-CodeSplittingAndLazyLoading.md#leave-the-wasm-split-feature-off-in-an-application-that-is-not-split)
- [Make every route a lazily loaded piece and keep the lint quiet](BLUEPRINTS-CodeSplittingAndLazyLoading.md#make-every-route-a-lazily-loaded-piece-and-keep-the-lint-quiet)
- [Give a rarely visited page a route of its own](BLUEPRINTS-CodeSplittingAndLazyLoading.md#give-a-rarely-visited-page-a-route-of-its-own)
- [Load a panel's code on demand with a LazyLoader](BLUEPRINTS-CodeSplittingAndLazyLoading.md#load-a-panels-code-on-demand-with-a-lazyloader)
- [Split a heavy calculation into its own piece with #[wasm_split]](BLUEPRINTS-CodeSplittingAndLazyLoading.md#split-a-heavy-calculation-into-its-own-piece-with-wasm_split)
- [Make a component a piece of its own with #[component(lazy)]](BLUEPRINTS-CodeSplittingAndLazyLoading.md#make-a-component-a-piece-of-its-own-with-componentlazy)
- [Group the hand-split code in a module that says how each part is split](BLUEPRINTS-CodeSplittingAndLazyLoading.md#group-the-hand-split-code-in-a-module-that-says-how-each-part-is-split)
- [Know where data that several pieces use ends up](BLUEPRINTS-CodeSplittingAndLazyLoading.md#know-where-data-that-several-pieces-use-ends-up)
- [Tune the shared chunks when a first visit downloads too much](BLUEPRINTS-CodeSplittingAndLazyLoading.md#tune-the-shared-chunks-when-a-first-visit-downloads-too-much)
- [Keep a large add-in's code out of the pages that do not use it](BLUEPRINTS-CodeSplittingAndLazyLoading.md#keep-a-large-add-ins-code-out-of-the-pages-that-do-not-use-it)
- [Put the whole GPU player behind one lazy loader](BLUEPRINTS-CodeSplittingAndLazyLoading.md#put-the-whole-gpu-player-behind-one-lazy-loader)
- [Give every item a lazily loaded piece of its own and fetch it beside the player](BLUEPRINTS-CodeSplittingAndLazyLoading.md#give-every-item-a-lazily-loaded-piece-of-its-own-and-fetch-it-beside-the-player)
- [Show the catalogue as still pictures so the first page downloads no GPU code](BLUEPRINTS-CodeSplittingAndLazyLoading.md#show-the-catalogue-as-still-pictures-so-the-first-page-downloads-no-gpu-code)
- [Keep every WebGPU crate in one lazily loaded piece](BLUEPRINTS-CodeSplittingAndLazyLoading.md#keep-every-webgpu-crate-in-one-lazily-loaded-piece)
- [Put every WebGPU crate behind one lazy piece that all scene pages share](BLUEPRINTS-CodeSplittingAndLazyLoading.md#put-every-webgpu-crate-behind-one-lazy-piece-that-all-scene-pages-share)
- [Put the section renderer every page uses behind one lazy loader the layout preloads](BLUEPRINTS-CodeSplittingAndLazyLoading.md#put-the-section-renderer-every-page-uses-behind-one-lazy-loader-the-layout-preloads)
- [Work on a split application unsplit, then build it split to see the pieces](BLUEPRINTS-CodeSplittingAndLazyLoading.md#work-on-a-split-application-unsplit-then-build-it-split-to-see-the-pieces)
- [Switch bundle splitting off from the build program's command line to compare sizes](BLUEPRINTS-CodeSplittingAndLazyLoading.md#switch-bundle-splitting-off-from-the-build-programs-command-line-to-compare-sizes)
- [Watch for what breaks when an application is split](BLUEPRINTS-CodeSplittingAndLazyLoading.md#watch-for-what-breaks-when-an-application-is-split)

### LazyLoadingStatesAndPreloading

- [Keep the layout on screen while a page's piece downloads](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#keep-the-layout-on-screen-while-a-pages-piece-downloads)
- [Show the first, slower call of a split function as it happens](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#show-the-first-slower-call-of-a-split-function-as-it-happens)
- [Render an optional lazily loaded part that never holds the page back](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#render-an-optional-lazily-loaded-part-that-never-holds-the-page-back)
- [Keep the first paint fast on a page that later mounts a GPU canvas](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#keep-the-first-paint-fast-on-a-page-that-later-mounts-a-gpu-canvas)
- [Show the loading overlay only after a short delay, and in full only once per visit](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#show-the-loading-overlay-only-after-a-short-delay-and-in-full-only-once-per-visit)
- [Know what the visitor sees when a piece cannot be downloaded](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#know-what-the-visitor-sees-when-a-piece-cannot-be-downloaded)
- [Hold the piece's place at its final size while it downloads](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#hold-the-pieces-place-at-its-final-size-while-it-downloads)
- [Ask whether the browser has WebGPU before downloading a GPU piece](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#ask-whether-the-browser-has-webgpu-before-downloading-a-gpu-piece)
- [Download the engine and the item's piece side by side](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#download-the-engine-and-the-items-piece-side-by-side)
- [Download a piece ahead of need: when the first page settles, on view, on hover](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#download-a-piece-ahead-of-need-when-the-first-page-settles-on-view-on-hover)
- [Keep the GPU context for the page's life so the next item asks for nothing](BLUEPRINTS-LazyLoadingStatesAndPreloading.md#keep-the-gpu-context-for-the-pages-life-so-the-next-item-asks-for-nothing)

### DeploymentAndSize

- [Size the release profile for a small WebAssembly file](BLUEPRINTS-DeploymentAndSize.md#size-the-release-profile-for-a-small-webassembly-file)
- [Get wasm-opt into the build without installing it](BLUEPRINTS-DeploymentAndSize.md#get-wasm-opt-into-the-build-without-installing-it)
- [Know when the build shrinks the WebAssembly and when it does not](BLUEPRINTS-DeploymentAndSize.md#know-when-the-build-shrinks-the-webassembly-and-when-it-does-not)
- [Follow the order the build uses: compile, shrink, name, compress](BLUEPRINTS-DeploymentAndSize.md#follow-the-order-the-build-uses-compile-shrink-name-compress)
- [Check that wasm-opt is available before a split build starts](BLUEPRINTS-DeploymentAndSize.md#check-that-wasm-opt-is-available-before-a-split-build-starts)
- [Order the build: materialize, split and shrink, compress, add your files, then measure](BLUEPRINTS-DeploymentAndSize.md#order-the-build-materialize-split-and-shrink-compress-add-your-files-then-measure)
- [Read the size report of a split build](BLUEPRINTS-DeploymentAndSize.md#read-the-size-report-of-a-split-build)
- [Report after a build which applications were split](BLUEPRINTS-DeploymentAndSize.md#report-after-a-build-which-applications-were-split)
- [Measure each application's size before and after a split](BLUEPRINTS-DeploymentAndSize.md#measure-each-applications-size-before-and-after-a-split)
- [Make a profiling build that names the crates in each piece](BLUEPRINTS-DeploymentAndSize.md#make-a-profiling-build-that-names-the-crates-in-each-piece)
- [Print a size table of every script, stylesheet and WebAssembly file after each build](BLUEPRINTS-DeploymentAndSize.md#print-a-size-table-of-every-script-stylesheet-and-webassembly-file-after-each-build)
- [Hold each application's downloads to budgets in a test](BLUEPRINTS-DeploymentAndSize.md#hold-each-applications-downloads-to-budgets-in-a-test)
- [Let the browser keep every piece and revalidate only index.html](BLUEPRINTS-DeploymentAndSize.md#let-the-browser-keep-every-piece-and-revalidate-only-indexhtml)
- [Keep a split application's file names stable between builds](BLUEPRINTS-DeploymentAndSize.md#keep-a-split-applications-file-names-stable-between-builds)
- [Write the application's own notices file by hand](BLUEPRINTS-DeploymentAndSize.md#write-the-applications-own-notices-file-by-hand)
- [Serve the third-party notices beside the built site](BLUEPRINTS-DeploymentAndSize.md#serve-the-third-party-notices-beside-the-built-site)
- [Serve the platform's notices beside the built sites](BLUEPRINTS-DeploymentAndSize.md#serve-the-platforms-notices-beside-the-built-sites)
- [Write one notices file for the platform's crates and every bundle's](BLUEPRINTS-DeploymentAndSize.md#write-one-notices-file-for-the-platforms-crates-and-every-bundles)
- [Link the site's third-party notices from the footer and the about page](BLUEPRINTS-DeploymentAndSize.md#link-the-sites-third-party-notices-from-the-footer-and-the-about-page)

### DockerDeployment

- [Deploy the application as two containers, end to end](BLUEPRINTS-DockerDeployment.md#deploy-the-application-as-two-containers-end-to-end)
- [Check for Docker and Compose before any container work](BLUEPRINTS-DockerDeployment.md#check-for-docker-and-compose-before-any-container-work)
- [Create the settings file with random secrets from a committed example](BLUEPRINTS-DockerDeployment.md#create-the-settings-file-with-random-secrets-from-a-committed-example)
- [Export the HTTPS development certificate for a container](BLUEPRINTS-DockerDeployment.md#export-the-https-development-certificate-for-a-container)
- [Package the published backend, with its built frontend, as a container image](BLUEPRINTS-DockerDeployment.md#package-the-published-backend-with-its-built-frontend-as-a-container-image)
- [Run the backend and its database with Docker Compose, secrets from the settings file](BLUEPRINTS-DockerDeployment.md#run-the-backend-and-its-database-with-docker-compose-secrets-from-the-settings-file)
- [Keep the database private, durable and health-checked in Compose](BLUEPRINTS-DockerDeployment.md#keep-the-database-private-durable-and-health-checked-in-compose)
- [Start the backend only after PostgreSQL is healthy, and keep both running](BLUEPRINTS-DockerDeployment.md#start-the-backend-only-after-postgresql-is-healthy-and-keep-both-running)
- [Configure the containerized backend through environment variables](BLUEPRINTS-DockerDeployment.md#configure-the-containerized-backend-through-environment-variables)
- [Serve HTTPS from the container with a mounted certificate](BLUEPRINTS-DockerDeployment.md#serve-https-from-the-container-with-a-mounted-certificate)
- [Run Redis beside the backend in Docker Compose](BLUEPRINTS-DockerDeployment.md#run-redis-beside-the-backend-in-docker-compose)
- [Wait for the deployed site with a probe that trusts exactly one certificate](BLUEPRINTS-DockerDeployment.md#wait-for-the-deployed-site-with-a-probe-that-trusts-exactly-one-certificate)
- [Read the web container's logs when something goes wrong](BLUEPRINTS-DockerDeployment.md#read-the-web-containers-logs-when-something-goes-wrong)
- [Upgrade a running deployment, schema included](BLUEPRINTS-DockerDeployment.md#upgrade-a-running-deployment-schema-included)
- [Run the backend and the database without the containers](BLUEPRINTS-DockerDeployment.md#run-the-backend-and-the-database-without-the-containers)

### GpuInContentPages

- [Show the pictures only where WebGPU works](BLUEPRINTS-GpuInContentPages.md#show-the-pictures-only-where-webgpu-works)
- [Put a WebGPU canvas on a page with its layer and clock](BLUEPRINTS-GpuInContentPages.md#put-a-webgpu-canvas-on-a-page-with-its-layer-and-clock)
- [Draw every picture as a scene through one SpriteBatch layer](BLUEPRINTS-GpuInContentPages.md#draw-every-picture-as-a-scene-through-one-spritebatch-layer)
- [Take keyboard and drag input in a canvas layer](BLUEPRINTS-GpuInContentPages.md#take-keyboard-and-drag-input-in-a-canvas-layer)
- [Notice a lost device and drawing errors in a layer](BLUEPRINTS-GpuInContentPages.md#notice-a-lost-device-and-drawing-errors-in-a-layer)
- [Show a 3D centrepiece only after the text is on screen and only while it is in view](BLUEPRINTS-GpuInContentPages.md#show-a-3d-centrepiece-only-after-the-text-is-on-screen-and-only-while-it-is-in-view)
- [Keep a canvas's GPU resources for the life of the page when the canvas comes and goes](BLUEPRINTS-GpuInContentPages.md#keep-a-canvass-gpu-resources-for-the-life-of-the-page-when-the-canvas-comes-and-goes)
- [Draw a small 3D model into a box of its own and lay it onto a page-wide canvas](BLUEPRINTS-GpuInContentPages.md#draw-a-small-3d-model-into-a-box-of-its-own-and-lay-it-onto-a-page-wide-canvas)
- [Share one geometry and timing module between a still SVG drawing and an animated GPU drawing](BLUEPRINTS-GpuInContentPages.md#share-one-geometry-and-timing-module-between-a-still-svg-drawing-and-an-animated-gpu-drawing)
- [Lay an animated GPU drawing over a still picture and hand back to the still one](BLUEPRINTS-GpuInContentPages.md#lay-an-animated-gpu-drawing-over-a-still-picture-and-hand-back-to-the-still-one)
- [Play short ornaments on one page-wide canvas that exists only while something plays](BLUEPRINTS-GpuInContentPages.md#play-short-ornaments-on-one-page-wide-canvas-that-exists-only-while-something-plays)

### SoundAndPictureInStep

- [Make one audio engine at start-up and make the page's canvas clock the timeline's controller](BLUEPRINTS-SoundAndPictureInStep.md#make-one-audio-engine-at-start-up-and-make-the-pages-canvas-clock-the-timelines-controller)
- [Drive the audio engine from the application's own frame loop and keep its events](BLUEPRINTS-SoundAndPictureInStep.md#drive-the-audio-engine-from-the-applications-own-frame-loop-and-keep-its-events)
- [Show that audio has not started and offer a button that starts it](BLUEPRINTS-SoundAndPictureInStep.md#show-that-audio-has-not-started-and-offer-a-button-that-starts-it)
- [Build a transport that moves picture and sound together](BLUEPRINTS-SoundAndPictureInStep.md#build-a-transport-that-moves-picture-and-sound-together)
- [Open a music track as a stream placed on the timeline](BLUEPRINTS-SoundAndPictureInStep.md#open-a-music-track-as-a-stream-placed-on-the-timeline)
- [Answer an audio stream's byte requests with the generated ranged functions](BLUEPRINTS-SoundAndPictureInStep.md#answer-an-audio-streams-byte-requests-with-the-generated-ranged-functions)
- [Load short sounds once and register them under the names the pages use](BLUEPRINTS-SoundAndPictureInStep.md#load-short-sounds-once-and-register-them-under-the-names-the-pages-use)
- [Cue a sound at every named point of a clock that follows the timeline](BLUEPRINTS-SoundAndPictureInStep.md#cue-a-sound-at-every-named-point-of-a-clock-that-follows-the-timeline)
- [Queue a sound of the application's own samples before any clock has run](BLUEPRINTS-SoundAndPictureInStep.md#queue-a-sound-of-the-applications-own-samples-before-any-clock-has-run)
- [Share one clock between two canvases and react to a point in the frame that crosses it](BLUEPRINTS-SoundAndPictureInStep.md#share-one-clock-between-two-canvases-and-react-to-a-point-in-the-frame-that-crosses-it)
- [Draw a visualizer from the sound's analysis on the canvas frame](BLUEPRINTS-SoundAndPictureInStep.md#draw-a-visualizer-from-the-sounds-analysis-on-the-canvas-frame)
- [Hand the scene's camera and a moving source to the audio engine every frame](BLUEPRINTS-SoundAndPictureInStep.md#hand-the-scenes-camera-and-a-moving-source-to-the-audio-engine-every-frame)
- [Run the same picture with no audio engine and check that nothing breaks](BLUEPRINTS-SoundAndPictureInStep.md#run-the-same-picture-with-no-audio-engine-and-check-that-nothing-breaks)
- [Read out the frame's timeline, the clock and the engine](BLUEPRINTS-SoundAndPictureInStep.md#read-out-the-frames-timeline-the-clock-and-the-engine)
- [Check what the shared timeline's registry holds](BLUEPRINTS-SoundAndPictureInStep.md#check-what-the-shared-timelines-registry-holds)

### Building3DApplications

- [Lay out a 3D frontend as an engine module with one job per file](BLUEPRINTS-Building3DApplications.md#lay-out-a-3d-frontend-as-an-engine-module-with-one-job-per-file)
- [Keep the frame's drawing free of browser code and wrap it in a thin canvas layer](BLUEPRINTS-Building3DApplications.md#keep-the-frames-drawing-free-of-browser-code-and-wrap-it-in-a-thin-canvas-layer)
- [Extend a scene layer by wrapping it in another canvas renderer](BLUEPRINTS-Building3DApplications.md#extend-a-scene-layer-by-wrapping-it-in-another-canvas-renderer)
- [Register every 3D scene in one catalogue built by recipes that refuse unknown models](BLUEPRINTS-Building3DApplications.md#register-every-3d-scene-in-one-catalogue-built-by-recipes-that-refuse-unknown-models)
- [Fetch every file a scene names through one address dispatcher and limit texture sizes per model](BLUEPRINTS-Building3DApplications.md#fetch-every-file-a-scene-names-through-one-address-dispatcher-and-limit-texture-sizes-per-model)
- [Keep fetched bytes for the page within a budget, never dropping the open scene's](BLUEPRINTS-Building3DApplications.md#keep-fetched-bytes-for-the-page-within-a-budget-never-dropping-the-open-scenes)
- [Report real loading stages to an overlay the page lays over the scene window](BLUEPRINTS-Building3DApplications.md#report-real-loading-stages-to-an-overlay-the-page-lays-over-the-scene-window)
- [Build placements, clips and hidden nodes from a scene description](BLUEPRINTS-Building3DApplications.md#build-placements-clips-and-hidden-nodes-from-a-scene-description)
- [Switch groups of placements on and off, with alternatives where exactly one shows](BLUEPRINTS-Building3DApplications.md#switch-groups-of-placements-on-and-off-with-alternatives-where-exactly-one-shows)
- [Let a scene's GPU objects and tasks end with its component while the bytes stay](BLUEPRINTS-Building3DApplications.md#let-a-scenes-gpu-objects-and-tasks-end-with-its-component-while-the-bytes-stay)
- [Show stills in the scene's place without WebGPU and lift the loading overlay](BLUEPRINTS-Building3DApplications.md#show-stills-in-the-scenes-place-without-webgpu-and-lift-the-loading-overlay)
- [Order a full frame: opaque, ground decals, sky, water, blended, effects, tone map](BLUEPRINTS-Building3DApplications.md#order-a-full-frame-opaque-ground-decals-sky-water-blended-effects-tone-map)
- [Pose only the shown animated instances, each on its own clock](BLUEPRINTS-Building3DApplications.md#pose-only-the-shown-animated-instances-each-on-its-own-clock)
- [Prepare every lighting mood once and switch between them in a frame](BLUEPRINTS-Building3DApplications.md#prepare-every-lighting-mood-once-and-switch-between-them-in-a-frame)
- [Light a baked interior with a flat hemisphere ambient and no key light](BLUEPRINTS-Building3DApplications.md#light-a-baked-interior-with-a-flat-hemisphere-ambient-and-no-key-light)
- [Run the ride's motion on its own clock while the world keeps real time](BLUEPRINTS-Building3DApplications.md#run-the-rides-motion-on-its-own-clock-while-the-world-keeps-real-time)
- [Move vehicles along sampled paths from a motion table](BLUEPRINTS-Building3DApplications.md#move-vehicles-along-sampled-paths-from-a-motion-table)
- [Ride along on a node an animation clip moves, and carry instances on it](BLUEPRINTS-Building3DApplications.md#ride-along-on-a-node-an-animation-clip-moves-and-carry-instances-on-it)
- [Give each scene its own orbit limits, pan box and auto-orbit from its description](BLUEPRINTS-Building3DApplications.md#give-each-scene-its-own-orbit-limits-pan-box-and-auto-orbit-from-its-description)
- [Keep a minimum horizontal field of view on tall phone canvases](BLUEPRINTS-Building3DApplications.md#keep-a-minimum-horizontal-field-of-view-on-tall-phone-canvases)
- [Glide the camera between an orbit and a ride-along view instead of cutting](BLUEPRINTS-Building3DApplications.md#glide-the-camera-between-an-orbit-and-a-ride-along-view-instead-of-cutting)
- [Ride a track with a camera that looks into the curves](BLUEPRINTS-Building3DApplications.md#ride-a-track-with-a-camera-that-looks-into-the-curves)
- [Let a rider look around with a drag, relative to the moving vehicle](BLUEPRINTS-Building3DApplications.md#let-a-rider-look-around-with-a-drag-relative-to-the-moving-vehicle)
- [Fly the camera to a chosen landmark through orbit poses, then open its page](BLUEPRINTS-Building3DApplications.md#fly-the-camera-to-a-chosen-landmark-through-orbit-poses-then-open-its-page)
- [Rebuild glows every frame from sources that follow, answer and fade](BLUEPRINTS-Building3DApplications.md#rebuild-glows-every-frame-from-sources-that-follow-answer-and-fade)
- [Pin a glow to a skinned figure's joint from a point given in its rest pose](BLUEPRINTS-Building3DApplications.md#pin-a-glow-to-a-skinned-figures-joint-from-a-point-given-in-its-rest-pose)
- [Brighten a model with a vehicle's light by easing its instances' emissive strength](BLUEPRINTS-Building3DApplications.md#brighten-a-model-with-a-vehicles-light-by-easing-its-instances-emissive-strength)
- [Stream sparks from moving nodes, one particle system per anchor](BLUEPRINTS-Building3DApplications.md#stream-sparks-from-moving-nodes-one-particle-system-per-anchor)
- [Burst spray when a vehicle passes a point of its path](BLUEPRINTS-Building3DApplications.md#burst-spray-when-a-vehicle-passes-a-point-of-its-path)
- [Replace a model's stand-in water with the water renderer's surface](BLUEPRINTS-Building3DApplications.md#replace-a-models-stand-in-water-with-the-water-renderers-surface)
- [Draw soft blob shadows with your own multiplied pass](BLUEPRINTS-Building3DApplications.md#draw-soft-blob-shadows-with-your-own-multiplied-pass)
- [Draw soft light shafts as camera-facing beams with additive blending](BLUEPRINTS-Building3DApplications.md#draw-soft-light-shafts-as-camera-facing-beams-with-additive-blending)
- [Keep per-frame work and page re-renders down in a large scene](BLUEPRINTS-Building3DApplications.md#keep-per-frame-work-and-page-re-renders-down-in-a-large-scene)
- [Time layers you do not own by bracketing them with two marker layers](BLUEPRINTS-Building3DApplications.md#time-layers-you-do-not-own-by-bracketing-them-with-two-marker-layers)

### AnimationPlayersAndFilms

- [Declare a long film as a type that builds its sessions once](BLUEPRINTS-AnimationPlayersAndFilms.md#declare-a-long-film-as-a-type-that-builds-its-sessions-once)
- [Lay out a long film as a folder of modules by concern](BLUEPRINTS-AnimationPlayersAndFilms.md#lay-out-a-long-film-as-a-folder-of-modules-by-concern)
- [Give every film one shared set of time, easing, colour and binding helpers](BLUEPRINTS-AnimationPlayersAndFilms.md#give-every-film-one-shared-set-of-time-easing-colour-and-binding-helpers)
- [Keep the GPU context and the fonts for the life of the page](BLUEPRINTS-AnimationPlayersAndFilms.md#keep-the-gpu-context-and-the-fonts-for-the-life-of-the-page)
- [Start the GPU request, the fonts and the item's piece side by side](BLUEPRINTS-AnimationPlayersAndFilms.md#start-the-gpu-request-the-fonts-and-the-items-piece-side-by-side)
- [Show still pictures in the player's frame where there is no WebGPU](BLUEPRINTS-AnimationPlayersAndFilms.md#show-still-pictures-in-the-players-frame-where-there-is-no-webgpu)
- [Start an animation player on its poster frame under reduced motion](BLUEPRINTS-AnimationPlayersAndFilms.md#start-an-animation-player-on-its-poster-frame-under-reduced-motion)
- [Switch versions with timed wipes and a walk-through on the canvas clock](BLUEPRINTS-AnimationPlayersAndFilms.md#switch-versions-with-timed-wipes-and-a-walk-through-on-the-canvas-clock)
- [Write a film's timing as a choreography module of pure functions of time](BLUEPRINTS-AnimationPlayersAndFilms.md#write-a-films-timing-as-a-choreography-module-of-pure-functions-of-time)
- [Move a character by the distance it travels, paced over a cue](BLUEPRINTS-AnimationPlayersAndFilms.md#move-a-character-by-the-distance-it-travels-paced-over-a-cue)
- [Cut a film into shots from one table, with dissolves and a camera move per shot](BLUEPRINTS-AnimationPlayersAndFilms.md#cut-a-film-into-shots-from-one-table-with-dissolves-and-a-camera-move-per-shot)
- [Fade to black and cut through black with one veil bound to the time](BLUEPRINTS-AnimationPlayersAndFilms.md#fade-to-black-and-cut-through-black-with-one-veil-bound-to-the-time)
- [Make a film loop without a seam, and prove it with native tests](BLUEPRINTS-AnimationPlayersAndFilms.md#make-a-film-loop-without-a-seam-and-prove-it-with-native-tests)
- [Build several versions of one film from one choreography](BLUEPRINTS-AnimationPlayersAndFilms.md#build-several-versions-of-one-film-from-one-choreography)
- [Separate what a character is from how each version draws it](BLUEPRINTS-AnimationPlayersAndFilms.md#separate-what-a-character-is-from-how-each-version-draws-it)
- [Carry every version of a supporting file inside the file itself](BLUEPRINTS-AnimationPlayersAndFilms.md#carry-every-version-of-a-supporting-file-inside-the-file-itself)
- [Build a film's shared geometry once and share it between its versions](BLUEPRINTS-AnimationPlayersAndFilms.md#build-a-films-shared-geometry-once-and-share-it-between-its-versions)
- [Batch a version's marks into a few elements with a painter](BLUEPRINTS-AnimationPlayersAndFilms.md#batch-a-versions-marks-into-a-few-elements-with-a-painter)
- [Burn a timeline strip, a playhead and a timecode into the film](BLUEPRINTS-AnimationPlayersAndFilms.md#burn-a-timeline-strip-a-playhead-and-a-timecode-into-the-film)
- [Take a film's words from its content and set them on the title card](BLUEPRINTS-AnimationPlayersAndFilms.md#take-a-films-words-from-its-content-and-set-them-on-the-title-card)
- [Fetch a film's own files from its builder and draw nothing until they arrive](BLUEPRINTS-AnimationPlayersAndFilms.md#fetch-a-films-own-files-from-its-builder-and-draw-nothing-until-they-arrive)
- [Keep a long film inside its frame budget](BLUEPRINTS-AnimationPlayersAndFilms.md#keep-a-long-film-inside-its-frame-budget)

### DeveloperTools

- [Keep the tools that make and check assets beside the application, deterministic and checkable](BLUEPRINTS-DeveloperTools.md#keep-the-tools-that-make-and-check-assets-beside-the-application-deterministic-and-checkable)
- [Write the backend's answers to files with the backend's own code for a native tool](BLUEPRINTS-DeveloperTools.md#write-the-backends-answers-to-files-with-the-backends-own-code-for-a-native-tool)
- [Compile a frontend's drawing modules natively with #[path] includes and stand-ins](BLUEPRINTS-DeveloperTools.md#compile-a-frontends-drawing-modules-natively-with-path-includes-and-stand-ins)
- [Render frames to PNG files natively with the crates the frontends draw with](BLUEPRINTS-DeveloperTools.md#render-frames-to-png-files-natively-with-the-crates-the-frontends-draw-with)
