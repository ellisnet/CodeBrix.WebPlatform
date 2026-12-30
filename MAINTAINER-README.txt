================================================================================
MAINTAINER-README: CodeBrix.WebPlatform
Notes for people and agents MAINTAINING this repository - not for package
consumers
================================================================================

If you are CONSUMING the NuGet packages, stop reading and open AGENT-README.txt
instead. Everything below is about the repository itself: how it is laid out,
how it builds, how it is tested, how it is packaged, how the third-party code
it carries is kept and checked, and the conventions the source follows.

Each sample application has a maintainer file of its own:
samples/WorkSite/MAINTAINER-README.txt,
samples/ApplicationSplitter/MAINTAINER-README.txt and
samples/SoundAndPicture/MAINTAINER-README.txt. Read the sample's when you are
changing it.

SETTING UP A MACHINE to build, test or package this repository - Linux,
macOS or Windows: BUILD MACHINES (just before BUILDING) says what to install,
which versions, how, and how to check. Building the platform's own programs
dx and wasm-bindgen on a machine: THE HOST-TOOLS PROGRAMS, which names the
README for each operating system.


PURPOSE AND SCOPE
=================
This repository produces nine NuGet packages:

    PackageId:  CodeBrix.WebPlatform.Core.ApacheLicenseForever
    Project:    src/CodeBrix.WebPlatform.Core/CodeBrix.WebPlatform.Core.csproj

    PackageId:  CodeBrix.WebPlatform.Backend.ApacheLicenseForever
    Project:    src/CodeBrix.WebPlatform.Backend/
                CodeBrix.WebPlatform.Backend.csproj

    PackageId:  CodeBrix.WebPlatform.BackendMapper.ApacheLicenseForever
    Project:    src/CodeBrix.WebPlatform.BackendMapper/
                CodeBrix.WebPlatform.BackendMapper.csproj

    PackageId:  CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever
    Project:    src/CodeBrix.WebPlatform.FrontendBuilder/
                CodeBrix.WebPlatform.FrontendBuilder.csproj

    PackageId:  CodeBrix.WebPlatform.FrontendBuilder.<Platform>
                .ApacheLicenseForever, Platform = LinuxX64, LinuxArm64,
                WindowsX64, MacOSArm64, MacOSX64 (the host-tools packages)
    Project:    src/CodeBrix.WebPlatform.FrontendBuilder.<Platform>/
                CodeBrix.WebPlatform.FrontendBuilder.<Platform>.csproj

    Assembly names and root namespaces are the package ids without the
    .ApacheLicenseForever suffix.
    License:    Apache-2.0 (all of them). Every package this repository
                produces carries the .ApacheLicenseForever suffix.
    Consumer documentation: AGENT-README.txt (repo root), ONE file shared by
                all the packages and packed into each.

and one UNPUBLISHED maintainer tool, libs/CodeBrix.WebPlatform.LibraryChecker
(the licence and vendoring gate, re-vendoring and the Node-free proof build;
see THE MAINTAINER TOOL). It is no part of any package. One more program is
no package of its own but travels INSIDE one: src/CodeBrix.WebPlatform.PageList,
which the FrontendBuilder package carries and FrontendBuilder starts (see THE
PAGES OF THE SITE: THE MECHANISM).

CodeBrix.WebPlatform is a platform for web applications with a .NET backend
(REST controllers and SignalR hubs) and a Rust frontend compiled to
WebAssembly: ONE backend and one or more frontend applications (the one
without a name at the site root, named ones below their names). The project
is chiefly about how the FRONTEND gets built; how an application's backend
works inside is the application's business, beyond what BackendMapper reads
from it and the plumbing the Backend package gives it.

  Core            what every platform backend references: the contract
                  attributes, the backend's declarations about itself (its
                  request marker, its session-refresh action), the
                  standard error body, the description of the frontend
                  applications (FrontendApplication, FrontendApplicationSet,
                  the manifest's names) and the crate-bundle registry
                  (CrateBundle, CrateBundles), and the file sources: the
                  framework-free interface of a named set of files the
                  backend serves (IFileSource, FileSourceFile), the
                  assembly-level line that declares one
                  ([assembly: WireFileSource]) and their registry
                  (FileSourceRegistry), and the interface of the one class
                  with which a backend says which pages its site has
                  (ISitePages). No dependencies.
  Backend         run time, in the backend: the ASP.NET Core plumbing in one
                  services call and one pipeline call (serving the frontend
                  applications from the manifest the build writes, the
                  problem bodies, the unknown-API answer, the request-marker
                  and hub-origin checks, the security headers, the declared
                  file sources, prerendered pages and the 404 of an address
                  that is no page's), and a quiet start for a build that
                  prerenders pages. The only
                  package with ASP.NET Core code.
  BackendMapper   build-time only: reads a compiled backend's metadata and
                  writes the frontend's Rust client code through
                  CodeBrix.Templating templates.
  FrontendBuilder build-time only: the library a build PROGRAM calls. It
                  checks the machine's prerequisites, materializes the
                  frontend applications (builds and maps the backend, writes
                  the generated code, the shared Rust crate it carries
                  embedded, the platform's crates it carries as one archive
                  together with the registered crate bundles', the cargo
                  configuration and, when it is missing, the Tailwind
                  stylesheet by running the packaged Tailwind once), and
                  builds every application (or one) into the backend
                  project's frontend-built/ folder (with the manifest, and
                  on request bundle splitting, robots.txt, a sitemap and
                  prerendered pages) or serves one with dx. It
                  hands the build program the notices for what the platform
                  compiles into a site.
  <Platform>      build-time only: the prebuilt dx and wasm-bindgen programs
  (host tools)    for one build machine, copied beside the build program as
                  frontend-tools/<rid>/. FrontendBuilder's HostTools class
                  owns that contract.

The WorkSite sample is where functionality is proved first; it then moves out
of the sample into a library (see RULES WHEN CODE MOVES OUT OF THE SAMPLE).
The sample holds only what is its own.


THE RULES OF THE LIBRARIES
==========================
These hold for everything under src/ and libs/ and for what we ship. (The
WorkSite sample has rules of its own; the two sets coexist.)

  - NO NODE.JS. Nothing these libraries ship uses, relies on or talks to
    Node.js, npm or any JavaScript tooling, at build time or at run time. The
    platform assumes Node.js is not installed. A consumer who decides they
    need it is not stopped, and nothing here may depend on that choice.
  - ALMOST NO JAVASCRIPT. Be extremely careful about any JavaScript in a
    platform application. The shared Rust crate and the generated client code
    reach the browser only through the web-sys / js-sys bindings: no .js
    files, no `eval`, no inline scripts, no wasm-bindgen snippets. (The block
    of answers in a prerendered page is a <script type="application/json">
    element: data, which no browser runs.)
  - CORE IS A PLAIN .NET 10 LIBRARY with no ASP.NET Core dependence and no
    NuGet dependencies. It is deployed inside every backend, so it stays
    small. ASP.NET Core plumbing does not go into Core: it goes into the
    Backend package, which references Core and the ASP.NET Core shared
    framework. A package that brings a crate bundle (made in another
    repository) depends on Core only, pinned to one exact Core version.
  - THE BACKEND PACKAGE knows nothing about any one application either: what
    differs is an option (PlatformBackendOptions), and which frontend
    applications exist is read from the manifest the frontend build writes;
    the backend's code names none.
  - BACKENDMAPPER NEVER SHIPS with an application and never runs the backend.
    It reads metadata only (System.Reflection.MetadataLoadContext).
  - THE BUILD NEVER LOADS THE BACKEND INTO ITS OWN PROCESS. A build runs a
    backend's page class (ISitePages) in the page-list program: a process of
    its own, on the backend's runtime and with the backend's assemblies. That
    program has NO reference to any library, ours included: what it brought
    would take the place of the backend's version. And a release build that
    prerenders pages starts the backend itself, as the program it is, for as
    long as the pages are drawn. It never outlives the build, and no other
    machine can reach it.
  - FRONTENDBUILDER NEVER SHIPS with an application either, and knows
    nothing about any one application: no application's names, paths or
    constants. What differs between applications is an option. It installs
    nothing; a missing prerequisite is reported with what to do.
  - AN APPLICATION MAY ADD ANY CRATE OF ITS OWN. The platform's crates are the
    default and work offline; an application that adds crates
    (CrateMode.ApplicationAddsCrates) gets them from crates.io BESIDE the
    platform's crates and the registered bundles' crates, which it still
    uses, and is stopped only by a real conflict with one of those (the
    repository owner's ruling: no conflict means no obstacle, no warning and
    no extra step; a conflict is refused with an explanation). See THE CRATES
    A FRONTEND ADDS: THE MECHANISM.
  - NO CONTAINERS AND NO DATABASE IN THE PACKAGES. Deploying to containers
    and PostgreSQL are the WorkSite sample's own business; no package here
    depends on CodeBrix.Docker, CodeBrix.RustTools.Docker or anything
    PostgreSQL. (The maintainer tool uses a container for the proof build;
    it is not a package.)
  - THE LICENCE SCOPE (the repository owner's ruling): the gate checks ONLY
    what is in this repository outside samples/ - the platform's crates the
    FrontendBuilder package ships, the tool sources and their crates, the
    patches, the notices and the no-Node rule. An application's own code
    and crates, the sample's included, are the application's business.
  - NO NEW NUGET PACKAGE, crate or assembly without the repository owner's
    approval by name. Backend's approved dependencies are Core and
    CodeBrix.TomlParse (with the ASP.NET Core shared framework);
    BackendMapper's are CodeBrix.Templating and
    System.Reflection.MetadataLoadContext;
    FrontendBuilder's are Core, BackendMapper, CodeBrix.WebPlatform.WasmShrink,
    CodeBrix.LibGit2 (the libgit2 library dx needs) and CodeBrix.RustTools;
    the host-tools packages have none; the maintainer tool adds
    CodeBrix.RustTools.Docker.
  - NO SHELL SCRIPTS outside tools/dx-native-tools (whose native builds are
    scripts, like every CodeBrix native-tools folder). Build steps are .NET
    programs.
  - STABLE RELEASES ONLY of anything this project chooses.
  - The repository owner commits and publishes. Tools and agents never run
    git commit, push, add or reset.


REPOSITORY LAYOUT
=================
    src/CodeBrix.WebPlatform.Core/           packable
      Mapping/                               the Wire* attributes (the
                                             contract, and WireRequestMarker /
                                             WireSessionRefresh /
                                             WireFileSource with
                                             FileSourceAccess)
      Problems/                              ApiProblem, ApiProblemCodes
      Applications/                          FrontendApplication,
                                             FrontendApplicationSet,
                                             FrontendAddressMatch,
                                             FrontendManifest (the names
                                             only), BuiltFrontend (the
                                             frontend-built folder's name)
      Crates/                                CrateBundle, CrateBundles
      Routes/                                FrontendRouteTable (a frontend
                                             application's routes with their
                                             markings worked out, and THE ONE
                                             implementation of which route an
                                             address leads to), FrontendRoute
                                             and what they are made of
      PreRendering/                          PreRenderedPages (THE ONE
                                             implementation of where a
                                             prerendered page's document is
                                             in frontend-built/, and of the
                                             list of them), PreRenderingStart
                                             (what the build and a backend it
                                             starts say to each other)
      Pages/                                 ISitePages and SitePage (a
                                             backend's class that lists the
                                             site's pages), SitePageAddress
                                             (THE ONE way a page's address is
                                             written)
      FileSources/                           IFileSource, FileSourceFile,
                                             RegisteredFileSource,
                                             FileSourceRegistry (FromAssembly
                                             reads the lines and makes the
                                             sources)

    src/CodeBrix.WebPlatform.Backend/        packable
      (root)                                 AddPlatformBackend,
                                             UsePlatformBackend,
                                             PlatformBackendOptions,
                                             PlatformBackendPaths,
                                             PlatformBackendStart,
                                             FrontendFilePrecedence
      Applications/                          FrontendManifestReader (strict;
                                             TOML through CodeBrix.TomlParse),
                                             FrontendManifestException
      Problems/                              ApiProblems, ApiProblemWriter,
                                             ApiProblemResult,
                                             InvalidModelStateResponse
      Internal/                              the middleware, the status-code
                                             handler, the fallbacks and the
                                             unknown-API answer
                                             (FrontendServing), the
                                             built-site file provider that
                                             hides the manifest, its
                                             .gitignore, the prerendered
                                             pages and the compressed
                                             copies
                                             (ManifestHidingFileProvider),
                                             what a route table says of an
                                             address (ApplicationPages), a
                                             provider without unreadable
                                             files (ReadableFileProvider),
                                             the provider that combines it
                                             with wwwroot/ by precedence
                                             (FrontendFileProvider), a
                                             wwwroot/ created after start-up
                                             (LateWebRootFileProvider), the
                                             offline file (OfflineMiddleware),
                                             a start for prerendering
                                             (PreRenderingRun),
                                             a request the server refuses
                                             while it is read, answered
                                             with the standard body
                                             (BadRequestMiddleware),
                                             the content-type table
                                             (ContentTypeTable), dx's hashed
                                             names (HashedFileNames), the
                                             marker resolver, the
                                             precompressed-file answer, the
                                             Accept-Encoding reading
                                             (ContentCodings), the rules
                                             of the response compression
                                             (MediaTypePatterns) and the MVC
                                             result filter that answers
                                             ranges for CanSeek files
                                             (SeekableFileResultFilter); the
                                             file sources' endpoints
                                             (FileSourceServing,
                                             FileSourceEndpoint), their
                                             compression rule
                                             (FileSourceCompression) and the
                                             registry service's factory
                                             (FileSourceRegistryFactory)
      buildTransitive/                       the targets file that carries
                                             frontend-built/ into a backend's
                                             build and publish output

    src/CodeBrix.WebPlatform.BackendMapper/  packable
      (root)                                 BackendMapper, BackendMapOptions,
                                             BackendMapException,
                                             MappingProblem
      Model/                                 the findings: BackendMap and what
                                             it holds (public, read-only)
      TypeMapping/                           RustTypeMap, RustType
      Reading/                               internal: opening the assembly,
                                             reading attributes as data, the
                                             type / controller / hub readers,
                                             the file-source lines
                                             (FileSourceReader), route
                                             templates, naming rules
      Rust/                                  RustClientGenerator, options,
                                             RustTemplates, GeneratedFile
      Rust/View/                             internal: the view the templates
                                             see, and ViewBuilder which works
                                             out every Rust name and type
      Rust/Templates/*.sbn                   the five built-in templates,
                                             embedded

    src/CodeBrix.WebPlatform.FrontendBuilder/  packable
      (root)                                 PlatformFrontend (check,
                                             materialize, build, serve),
                                             PlatformFrontendOptions,
                                             FrontendConfiguration,
                                             FrontendRequirements, the two
                                             results, FrontendBuildException
      Prerequisites/                         the report and its items;
                                             internal PrerequisiteRules
      Tools/                                 HostTools, HostToolsSource,
                                             PackagedTailwind; internal
                                             HostToolsLocator
      SharedCrate/                           SharedRustCrate, SharedRustFile
      Stylesheet/                            StylesheetOutcome; internal
                                             StylesheetRules (Materialize's
                                             Tailwind-stylesheet step) and
                                             DioxusTailwindSettings (refuses
                                             a Dioxus.toml that moves the
                                             stylesheets)
      Applications/                          FrontendApplicationOptions,
                                             FrontendManifestWriter;
                                             internal ApplicationPlan (each
                                             application's paths and
                                             settings) and
                                             BuiltFrontendWriter (fills
                                             frontend-built/)
      Crates/                                PlatformCrates, CrateMode,
                                             CrateBundleOutcome,
                                             LockFileRepair; internal
                                             CargoConfiguration,
                                             CrateBundleMerge (the strict
                                             rule, the merged vendor folder),
                                             LockFileRules /
                                             LockFileOutcome (the lock-file
                                             marker and stale entries),
                                             AddedCrates / AddedCratesOutcome
                                             (the crates a frontend adds in
                                             CrateMode.ApplicationAddsCrates),
                                             ResolutionCopy (the temporary
                                             copy they are worked out in),
                                             CrateConflicts / SecondCopy,
                                             CrateReach and
                                             CargoTargetPlatform (which
                                             second copies a build compiles)
                                             and CargoRequirement (a conflict
                                             explained) and CompiledCrates
                                             (a crate whose content changed
                                             under the same version compiled
                                             again)
      Routes/                                internal: the route table of a
                                             compiled frontend, read from
                                             cargo's output and taken out of
                                             the files that ship
                                             (CompiledRouteTable,
                                             SiteMapSection,
                                             WasmCustomSections), and those an
                                             earlier build recorded in the
                                             manifest (RecordedRouteTables);
                                             see THE ROUTE TABLE: THE
                                             MECHANISM
      Settings/                              internal: RobotsTxt, Sitemap,
                                             BaseUrl and PreRender worked out
                                             in one place from the options
                                             and the build program's project
                                             file (SiteSettings,
                                             ProjectFileSettings), the rule
                                             for the address (SiteAddress),
                                             and what a build may act on,
                                             nothing in Debug (SiteFeatures:
                                             every build step asks this)
      Pages/                                 internal: the list of the site's
                                             pages that the sitemap and
                                             prerendering are made from
                                             (SitePageList, FrontendPage,
                                             SitePageListBuilder with the
                                             report), and asking the backend
                                             for them (BackendPages,
                                             PageListProgram, PageListAnswer);
                                             see THE PAGES OF THE SITE: THE
                                             MECHANISM
      SiteFiles/                             internal: robots.txt and the
                                             sitemap in frontend-built/
                                             (SiteFilesStep, the build step;
                                             RobotsRules, SitemapWriter,
                                             SiteFileNames); see ROBOTS.TXT
                                             AND THE SITEMAP: THE MECHANISM.
                                             What a build program is told of
                                             them (FrontendSiteFiles,
                                             FrontendSitemapFile) is at the
                                             top
      PreRendering/                          internal: prerendering
                                             (PreRenderStep, the build step;
                                             NativeFrontend, the frontend
                                             compiled for this machine;
                                             PreRenderBackend, the backend
                                             started for the pages' data;
                                             PageRenderer, one page;
                                             PreRenderReport); see THE
                                             PRERENDERED PAGES: THE
                                             MECHANISM. What a build program
                                             is told (FrontendPreRenderingResult,
                                             FrontendSkippedPage,
                                             FrontendSkipReason) is at the top
      Sizes/                                 FrontendSizeReport, WasmFileSize,
                                             WasmFileKind, WasmCrateSize;
                                             internal WasmModuleReader (the
                                             sections, bodies and names of a
                                             .wasm file), RustSymbolNames (the
                                             crate of a v0 or legacy mangled
                                             name) and SizeReportBuilder
      Internal/                              process runner, output tail,
                                             execute permission, ShrinkPlan,
                                             DxCompilerWarnings (rustc's
                                             warnings in dx's output),
                                             OutputCompressor (the .br / .gz
                                             copies in frontend-built/),
                                             BuildOutputFolder (the
                                             self-ignoring folders'
                                             .gitignore), RealPath (symbolic
                                             links resolved), WorkFolders
                                             (temporary folders, and those a
                                             stopped run left)
      buildTransitive/                       copies frontend-crates/ and
                                             frontend-page-list/ into a
                                             consuming build's output, and
                                             compiles the project-file
                                             settings into it
      Rust/codebrix-webplatform/             the shared Rust crate's source
        Cargo.toml, src/                       embedded in the assembly
        types/                                 its browser-free types crate
                                               (codebrix-webplatform-types:
                                               the calendar date, the shared
                                               timeline - the clock and sound
                                               provider traits and their
                                               registry - and the wait for
                                               the attach of a prerendered
                                               page; serde only), embedded
                                               with it
        macros/                                its derive macros
                                               (codebrix-webplatform-macros:
                                               the Sitemap derive), a crate
                                               of its own because Rust allows
                                               them in no other kind,
                                               embedded with it
        Cargo.lock, .cargo/, target/           NOT embedded: for `cargo test`
                                               in this repository only
      Rust/platform-crates/                  the platform's CRATE SET: a
                                             manifest naming every crate a
                                             frontend may use offline, and its
                                             Cargo.lock (also embedded, as the
                                             starting lock file). Never built.
      Rust/vendor/                           THE PLATFORM'S CRATES, written by
                                             `cargo vendor` from the crate set;
                                             never edited by hand (the
                                             maintainer tool makes the patched
                                             ones; see PATCHES). Packed
                                             as one archive (see BUILDING)
      Rust/vendoring/<library>/              UPGRADE-README.txt for the crates
                                             chosen by name
      Rust/vendoring/<crate>/                for a crate that carries, or is
                                             set up for, hand-written patches
                                             (dioxus-core, dioxus-web,
                                             wasm-splitter), also
                                             its pristine crates.io archive and
                                             .sha256, the numbered patches,
                                             PATCH-NOTES.txt and, when the
                                             archive has no licence text,
                                             LICENSE-APACHE (see PLATFORM
                                             CRATES PATCHED BY HAND)
      Rust/vendoring/PATCHED-CRATES.txt      GENERATED: the names of the
                                             platform's modified crates
                                             (embedded in the assembly:
                                             PlatformCrates.PatchedCrateNames)
      Rust/vendoring/web-sys/                also web-sys's pristine crates.io
                                             archive and its .sha256,
                                             PATCH-NOTES.txt, and the two
                                             GENERATED records:
                                             RELEASE-RECORD.txt (every line of
                                             the switch, removed or kept with
                                             the reason; repository-only) and
                                             RELEASED-FEATURES.txt (embedded in
                                             the assembly:
                                             PlatformCrates.ReleasedWebSysFeatures)
      Rust/notices/                          notices-header-PlatformCrates.txt
                                             (hand-written) and
                                             THIRD-PARTY-NOTICES-PlatformCrates
                                             .txt (GENERATED; packed)

    src/CodeBrix.WebPlatform.PageList/       NOT packable: the page-list
                                             program, which travels inside the
                                             FrontendBuilder package. Finds and
                                             runs a backend's page classes
                                             (BackendAssembly,
                                             SitePagesClasses, PageLister) and
                                             writes their pages into a file
                                             (PageListWriter; PageListFormat
                                             is compiled into FrontendBuilder
                                             too)

    src/CodeBrix.WebPlatform.FrontendBuilder.<Platform>/  packable (x5)
      HostTools.cs                           names the programs and folder
      buildTransitive/                       copies frontend-tools/<rid>/ into
                                             a consuming build's output

    libs/CodeBrix.WebPlatform.LibraryChecker/  NOT packable: the maintainer
                                             tool (see THE MAINTAINER TOOL)
      Checks/, Patching/                     the gate
      PatchedCrates/                         the crates patched by hand: their
                                             record folders, making a crate
                                             from archive and patches, the
                                             change notice, the generated list
      WebSys/                                the web-sys release rule: the
                                             reader of web-sys's generated
                                             source, the js-sys method table,
                                             the rule and the patch
      Maintenance/                           revendor, revendor-tools,
                                             patch-web-sys, patch-crates, proof

    tests/CodeBrix.WebPlatform.Core.Tests/
    tests/CodeBrix.WebPlatform.Backend.Tests/
    tests/CodeBrix.WebPlatform.BackendMapper.Tests/
    tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/
    tests/CodeBrix.WebPlatform.FrontendBuilder.HostTools.Tests/
    tests/CodeBrix.WebPlatform.LibraryChecker.Tests/
    tests/CodeBrix.WebPlatform.PageList.Tests/
    tests/CodeBrix.WebPlatform.BackendMapper.Tests.SampleBackend/
    tests/CodeBrix.WebPlatform.BackendMapper.Tests.BrokenBackend/
                                             two backends the mapper tests
                                             read (FrontendBuilder.Tests
                                             materializes from SampleBackend
                                             too, and asks it, which has no
                                             page class, for its pages); see
                                             EXTRAS-README.txt
    tests/CodeBrix.WebPlatform.PageList.Tests.SampleBackend/
    tests/CodeBrix.WebPlatform.PageList.Tests.SampleData/
                                             a backend PROGRAM with a page
                                             class, and its data library with
                                             another: what FrontendBuilder's
                                             tests start the page-list program
                                             against
    tests/CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite/
                                             a small whole site to prerender: a
                                             backend that FrontendBuilder's
                                             tests really start, and its
                                             frontend's source (frontend/)
    tests/CodeBrix.WebPlatform.Backend.Tests.SampleBackend/
                                             the backend the Backend tests
                                             start in a test server
    tests/CodeBrix.WebPlatform.Tests.FileSourceAddIn/
                                             a stand-in ADD-IN: a class
                                             library on Core only whose file
                                             source both sample backends
                                             declare (the type lives in an
                                             assembly of its own)

    tools/dx-native-tools/                   builds dx and wasm-bindgen for the
                                             host-tools packages (start at its
                                             README.txt)
      sources/                               THE TOOL SOURCES: dioxus-cli/
                                             (patched), codebrix-libgit2-sys/
                                             (OURS: the declarations-only
                                             stand-in for libgit2-sys; no C
                                             code), wasm-bindgen-cli/, vendor/
                                             (every crate the two are built
                                             from) and .cargo/ (points cargo at
                                             vendor/). Read-only to every build
      vendoring/<tool>/                      per tool: the pristine crates.io
                                             archive, its checksum, the
                                             numbered patches, PATCH-NOTES.txt,
                                             UPGRADE-README.txt
      notices/                               the tools' notices: hand-written
                                             headers and GENERATED files
      licences/, linux/, windows/, macos/    licence file, scripts, pins
      output/                                build results (git-ignored)
    tools/licensing/
      license-allowlist.json                 the approved licences, by tier.
                                             ONLY THE REPOSITORY OWNER edits it

    native_libraries/<rid>/                  the committed dx and wasm-bindgen
                                             programs, their licence and
                                             notices files and provenance
                                             records (packed by the host-tools
                                             packages, provenance excepted)

    samples/WorkSite/                        the sample application; its own
                                             solution, maintainer file and
                                             notices. See EXTRAS-README.txt.
    samples/ApplicationSplitter/             the sample of several frontend
                                             applications and code splitting;
                                             its own solution and maintainer
                                             file (no notices file: nothing
                                             third-party of its own)
    samples/SoundAndPicture/                 the sample of the graphics and
                                             sound packages of the family on
                                             one shared timeline, with its
                                             self-test; its own solution and
                                             maintainer file (no notices file:
                                             nothing third-party of its own)

    CodeBrix.WebPlatform.slnx                the solution: the packable
                                             projects, the page-list program,
                                             the maintainer tool,
                                             and in its Tests folder the test
                                             projects and the fixture
                                             backends; its Solution Items
                                             folder carries .gitignore,
                                             AGENT-README.txt,
                                             EXTRAS-README.txt, global.json,
                                             icon-codebrix-128.png, LICENSE,
                                             MAINTAINER-README.txt,
                                             README-INDEX.txt, README.md and
                                             THIRD-PARTY-NOTICES.txt. The
                                             samples are NOT in it and must
                                             stay out.

    global.json                              selects the
                                             Microsoft.Testing.Platform test
                                             runner, and pins the .NET 10 SDK
                                             (this repository builds nothing
                                             for Android)
    .gitattributes, .gitignore               see GIT AND THE VENDORED FOLDERS

    AGENTS.md, CLAUDE.md, .clinerules, .cursorrules, .windsurfrules,
    .cursor/rules/agent-readme.mdc, .github/copilot-instructions.md,
    .junie/guidelines.md                     the AI-assistant pointer files,
                                             byte-for-byte the family's
                                             canonical copies. Never edit.


BUILD MACHINES
==============
The platform supports the five build platforms the standalone Tailwind
program is released for, and no others: linux-x64, linux-arm64, osx-x64
(Intel), osx-arm64 (Apple Silicon) and win-x64 (Windows x64 ONLY: Tailwind
has no Windows ARM64 program). Every one of them must be able to build and
test this repository, and the host-tools programs for each are built ON that
platform (THE HOST-TOOLS PROGRAMS). No Node.js, npm or other JavaScript
runtime is installed anywhere, ever.

THE VERSIONS. The code is the authority; the numbers are today's.
    .NET SDK   10.0.404 or a later 10.0 SDK (global.json pins 10.0.404 with
               rollForward latestFeature). The libraries target net10.0.
    Rust       1.100.0 OR NEWER, through rustup, as the DEFAULT toolchain,
               with the target wasm32-unknown-unknown
               (FrontendRequirements.MinimumRustVersion). Every build machine
               has the same Rust as the main development machine, or newer.
    Tailwind   NOT INSTALLED. The standalone program comes from the
               CodeBrix.WebPlatform.Styling.Tailwind4.<Platform>.MitLicenseForever
               package (built from the CodeBrix.WebPlatform.Styling
               repository), which each host-tools package depends on; it
               lands beside the build program as tailwind/<rid>/ (see
               TAILWIND). A Tailwind installed on the machine is never used.
    git        to clone, and for the host-tools gate's `dx new` check.
    The system LINKER Rust needs on the machine (rustc links build scripts
    and procedural macros for the build machine itself, even when the
    application is WebAssembly): build-essential on Linux, the Xcode Command
    Line Tools on macOS, the Visual Studio Build Tools' "Desktop development
    with C++" workload on Windows. Nothing in the platform compiles C code.
THE HOST-TOOLS BUILD ALSO NEEDS EXACTLY THE PINNED RUST (RUST_TOOLCHAIN in
tools/dx-native-tools/linux/pins.env, today 1.100.0), installed BESIDE the
default toolchain - `rustup toolchain install 1.100.0 ...` adds it without
changing the default; the build scripts use `cargo +1.100.0` and refuse to
start without it. All five platforms' dx and wasm-bindgen come from that one
compiler. Raising the pin is a change of pins.env (and of the Linux
Containerfile, which names it too) and a rebuild of ALL FIVE platforms -
never of one alone. (The pin and MinimumRustVersion are separate numbers that
happen to be equal today: the minimum is what an APPLICATION build needs.)

LINUX (Debian-based; x64 or arm64)
    .NET      Microsoft's packages (https://learn.microsoft.com/dotnet/core/
              install/linux-debian), or, without sudo, Microsoft's
              dotnet-install.sh into ~/.dotnet:
                  curl -sSLO https://dot.net/v1/dotnet-install.sh
                  bash dotnet-install.sh --version 10.0.404 --install-dir ~/.dotnet
              with DOTNET_ROOT=~/.dotnet and ~/.dotnet on PATH (~/.bashrc).
    linker    sudo apt install build-essential git
    Rust      curl --proto '=https' --tlsv1.2 -sSf https://sh.rustup.rs | sh
              rustup default stable          (1.100.0 or newer)
              rustup target add wasm32-unknown-unknown
    Host tools: tools/dx-native-tools/linux/README.txt (a container engine,
              qemu for the arm64 gate; both Linux platforms are built on an
              x86_64 machine).

MACOS (an Apple Silicon Mac builds BOTH osx-arm64 and osx-x64)
    linker    xcode-select --install          (also git, clang, the SDK)
              softwareupdate --install-rosetta --agree-to-license
                                              (to RUN the osx-x64 programs)
    .NET      the Arm64 SDK installer from https://dotnet.microsoft.com/
              download/dotnet/10.0 (10.0.404 or later). To run the osx-x64
              HostTools tests on Apple Silicon, ALSO the x64 SDK installer: it
              installs to /usr/local/share/dotnet/x64 and runs under Rosetta
              (/usr/local/share/dotnet/x64/dotnet test ...).
    Rust      curl --proto '=https' --tlsv1.2 -sSf https://sh.rustup.rs | sh
              rustup default stable          (1.100.0 or newer)
              rustup target add wasm32-unknown-unknown
              and, for the host-tools build, the pinned Rust beside it:
              rustup toolchain install 1.100.0 --profile minimal \
                  --target aarch64-apple-darwin --target x86_64-apple-darwin
    Host tools: tools/dx-native-tools/macos/README.txt (build.sh, both
              slices).

WINDOWS (x64 only)
    linker    winget install Microsoft.VisualStudio.2022.BuildTools
              then, in the Visual Studio Installer, the workload "Desktop
              development with C++" (MSVC's linker; dumpbin for the gate).
    git       winget install Git.Git
    .NET      winget install Microsoft.DotNet.SDK.10   (10.0.404 or later)
    Rust      winget install Rustlang.Rustup
              rustup default stable          (1.100.0 or newer; the host is
                                              x86_64-pc-windows-msvc)
              rustup target add wasm32-unknown-unknown
              and, for the host-tools build, the pinned Rust beside it:
              rustup toolchain install 1.100.0 --profile minimal --target x86_64-pc-windows-msvc
    Host tools: tools/dx-native-tools/windows/README.txt (build.dx.ps1).

CHECKING A MACHINE, on every platform:
    dotnet --version                    10.0.404 or later 10.0
    rustc --version                     1.100.0 or newer (the default)
    rustup target list --installed      lists wasm32-unknown-unknown
    rustup toolchain list               lists 1.100.0-<host> (host tools only)
Then the platform's own check, from samples/WorkSite (after a restore):
    dotnet run --project build/WorkSite.BuildFrontend -- check
It reports Rust, Tailwind (the packaged one, with the package it comes
from), wasm-opt, the host tools and libgit2, each Ok or MISSING with how to
fix it. On a platform whose dx and wasm-bindgen have not
been built and adopted yet, HostTools is MISSING - expected until THE
HOST-TOOLS PROGRAMS are done there.


BUILDING
========
From the repository root:

    dotnet restore CodeBrix.WebPlatform.slnx
    dotnet build   CodeBrix.WebPlatform.slnx

Target framework: net10.0 only. 0 warnings and 0 errors in Debug and Release.
GenerateDocumentationFile is ON in every library, so every public member
carries an XML doc comment; fix CS1591 by writing the comment, never with
<NoWarn>.

THE EMBEDDED RUST CRATE. The FrontendBuilder project embeds every file under
Rust/codebrix-webplatform except target/, Cargo.lock and .cargo/ (and
the same two of types/ and macros/), as resources
named "CodeBrix.WebPlatform.FrontendBuilder.Rust/<path inside the crate>".
Building FrontendBuilder does NOT compile the Rust; it only packs the source.
A new file in the crate is picked up by the glob. SharedRustCrateTests checks
that the manifest and the expected modules are present and that cargo's output
is not. Rust/platform-crates/Cargo.lock is embedded too, as
"CodeBrix.WebPlatform.FrontendBuilder.PlatformCrates/Cargo.lock".

THE CRATES ARCHIVE. Rust/vendor is NOT embedded and NOT packed as loose files.
The target _CreatePlatformCratesArchive (in the project file) zips it with
MSBuild's ZipDirectory task into obj/frontend-crates/platform-crates.zip (the
project's intermediate folder; under the artifacts path when a build passes
--artifacts-path) - incrementally: only when a file of Rust/vendor or the
crate set's Cargo.lock is newer than the archive (Debug and Release share
it). The archive and
Rust/notices/THIRD-PARTY-NOTICES-PlatformCrates.txt are None items that are
packed under tools/frontend-crates/ and copied to the output folder as
frontend-crates/ (so a project reference - the tests, the maintainer tool -
gets them as well); in a consuming project, the package's buildTransitive
targets file does that copy, with CopyToOutputDirectory IfDifferent - not
PreserveNewest, which would keep the newer archive of a later package when a
program moves to an OLDER version (back from an unpublished build), so that
the program would name one version and carry another. IfDifferent compares
size and time and the copy keeps the file's time, so a build with nothing
changed copies nothing. The same targets file compiles the project-file
settings (WebPlatformRobotsTxt, WebPlatformSitemap, WebPlatformBaseUrl,
WebPlatformPreRender) into the build program as assembly metadata, where
ProjectFileSettings reads them from the entry assembly; the property names are
a contract between the two, and Packaging/ProjectFileSettingsTests.cs compiles
and runs a small build program to prove it. PlatformCrates looks for
<application base folder>/frontend-crates/platform-crates.zip: that folder
name is a contract. Rust/vendor is in DefaultItemExcludes, so its files are
never project items.

THE PAGE-LIST PROGRAM travels the same two ways, as one file: packed under
tools/frontend-page-list/, copied beside the build program as
frontend-page-list/CodeBrix.WebPlatform.PageList.dll (that name is a contract
with Pages/PageListProgram.cs). FrontendBuilder's project builds the
program's project (a project reference that is no reference of the assembly
and no dependency of the package) and _StagePageListProgram copies the file
into obj/frontend-page-list/<configuration>/, where the None item takes it.
The program's own .runtimeconfig.json and .deps.json are not needed: it runs
with the backend's.

`dotnet pack` DOES NOT BUILD these projects (GeneratePackageOnBuild): it packs
what the last build of that configuration left. Build first, or take the
package the build itself makes.

THE HOST-TOOLS PACKAGES pack native_libraries/<rid>/ (the *.provenance.txt
files excepted) under tools/frontend-tools/<rid>/ and copy it to
frontend-tools/<rid>/ the same two ways (the buildTransitive targets with
IfDifferent, for the same reason). A platform whose programs have not been
built yet packs its small assembly only. The Backend package's
buildTransitive targets copy frontend-built/ into the build and publish
output with IfDifferent too: a file the frontend build replaced with an older
one is still copied.

The Backend project references Core, the ASP.NET Core shared framework
(a FrameworkReference) and CodeBrix.TomlParse (from nuget.org), which reads
the frontend manifest.

FrontendBuilder references CodeBrix.WebPlatform.WasmShrink, CodeBrix.LibGit2
and CodeBrix.RustTools, all from nuget.org. WasmShrink's buildTransitive
targets copy wasm-opt into the output folder of every project that references
FrontendBuilder, the test project included; NuGet puts CodeBrix.LibGit2's
native library there too (runtimes/<rid>/native/, or the program's own folder
for a build for one runtime).

LIBGIT2 AND dx. dx links libgit2 as a shared library and does not start
without it (tools/dx-native-tools/README.txt, "dx NEEDS libgit2 TO START").
The library is NEVER in native_libraries/ or in a host-tools package: it comes
only from the CodeBrix.LibGit2 package. Before every start of dx
(BuildAsync, ServeAsync, CheckPrerequisitesAsync) the library reads from dx
the name it was linked against, checks the package's file is that library,
copies it under that name into <DX_HOME>/libgit2 (Tools/Libgit2Supply.cs,
Tools/Libgit2Naming.cs) and puts that folder first on dx's LD_LIBRARY_PATH /
DYLD_LIBRARY_PATH / PATH. The maintainer tool's proof build makes the same
preparation for its container (it may see the library's internals).

System.Reflection.MetadataLoadContext is referenced at a version from the
.NET 11 package line while the library targets net10.0; that package supports
net10.0. Do not retarget the libraries to follow it.


TESTING
=======
    dotnet test --solution CodeBrix.WebPlatform.slnx

THE TEST RUNNER IS Microsoft.Testing.Platform, selected by global.json at the
repo root. Do not delete the "test" section: without it `dotnet test` falls
back to the VSTest bridge, which xUnit v3 no longer supports on this SDK. The
output ends in a "Test run summary:" block. If `dotnet test --solution` ever
reports zero tests, run a test assembly directly and read its counts:

    dotnet tests/CodeBrix.WebPlatform.Core.Tests/bin/Debug/net10.0/CodeBrix.WebPlatform.Core.Tests.dll

The test projects are xUnit v3 with SilverAssertions. No coverage collector is
referenced. No network, database or container is needed. A few FrontendBuilder
tests run programs of the machine (`dotnet msbuild` and `dotnet build` of a
small program without package references, and the prerequisite
probes: rustc, wasm-opt); they assert what is true on any machine. The
FrontendBuilder tests reference the Styling package of the machine they are
BUILT on (NETCoreSdkRuntimeIdentifier), so its packaged Tailwind is in their
output folder: one test runs it to write a missing stylesheet (and checks it
reports the version its package's version.txt names); the others build in a
folder with no tailwind/<rid>/ and check what happens without it. The
HostTools tests check that all five platforms' tailwind/<rid>/ folders come
with the five host-tools projects.
Some tests START THE ADOPTED dx (native_libraries/<rid>/, or the host-tools
package's copy in HostTools.Tests) through the library, with the
CodeBrix.LibGit2 package's libgit2 - `dx --version`, dx without the library
(it must not start) and `dx new` from a local template made with the
CodeBrix.LibGit2 API, with no git program on PATH; they are skipped on a
machine with no adopted programs. The lock-file tests that need cargo
(Crates/LockFileCargoTests.cs, see THE FRONTEND'S LOCK FILE) run the
installed cargo offline on tiny made-up crates, and are skipped, with the
reason, on a machine without cargo; so are Crates/PathCrateTests.cs (a
frontend with a local path crate beside it materializes, passes the
lock-file checks and builds offline), Crates/SharedCratePatchTests.cs (a path
crate that names the shared crate by version gets the frontend's own copy
through the cargo configuration's patch table, and a frontend without one
locks as before), Crates/ApplicationAddsCratesTests.cs (offline, with tiny
made-up crates: a frontend whose crates are all provided fetches nothing
and builds offline in CrateMode.ApplicationAddsCrates; a provided crate
whose content changed under the same version is compiled again, in both
modes) and the test that the packaged Tailwind
skips a folder that carries its own .gitignore. ONE OPT-IN CLASS builds a
frontend with dx: PlatformFrontendDxBuildTests.cs materializes and
Debug-builds a small Dioxus frontend (once as it is, with a compiler warning
the result must report, and once more with KeepFunctionNames, whose size
report must name the crates) with the ADOPTED dx
(native_libraries/<rid>/), the real platform crates and the packaged
Tailwind into a backend project folder (its target/.gitignore removed and a
class name put into target/ first: the stylesheet must not see it, because
BuildAsync writes that file again BEFORE dx runs Tailwind); and a small
frontend WITH bundle
splitting (three lazy_loader! pieces and two lazy components that share
code in two sets) three times - with SharedChunkThreshold = 1 twice (it
must make several shared chunks, report them, give the same files byte for
byte, and name the piece files after their pieces) and with
SharedChunkLimit = 1 (exactly one chunk); and a small frontend whose route
enum derives Sitemap with every kind of marking, a redirect, a catch-all and
a child router from a path crate, in RELEASE, once as it is and once as one of
two applications with bundle splitting, and in Debug: the route table read
from cargo's output, what the manifest records, no table in any shipped
.wasm file, the list of the site's pages with those the page-list sample
backend returns, and robots.txt and the sitemap, which the debug build
removes again; and a frontend whose route enum lacks the derive while RobotsTxt
is on, which must stop the build; and the sample site
(FrontendBuilder.Tests.SampleSite), in Release with prerendering, twice, and
then in Debug: its backend really started for the pages and gone afterwards,
the documents, the list and the report, no second compile, the documents served
by the same backend in an ordinary start, and their removal. It runs only with
CODEBRIX_WEBPLATFORM_DX_BUILD_TESTS=1 (otherwise its tests are skipped with
the reason):

    CODEBRIX_WEBPLATFORM_DX_BUILD_TESTS=1 dotnet tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/bin/Debug/net10.0/CodeBrix.WebPlatform.FrontendBuilder.Tests.dll -class CodeBrix.WebPlatform.FrontendBuilder.Tests.PlatformFrontendDxBuildTests

A SECOND OPT-IN CLASS needs the NETWORK (crates.io) and cargo:
Crates/ApplicationAddsCratesNetworkTests.cs proves the side-by-side rule of
CrateMode.ApplicationAddsCrates with the REAL platform crates and real
crates.io crates (see THE CRATES A FRONTEND ADDS: THE MECHANISM): a harmless
added crate with dependencies of its own, an added crate that depends on a
platform crate compatibly, the same with two registered bundles, a crate
added as during a serve (the frontend's cargo configuration and lock file
never written), a direct conflict and an indirect one, a crate and a
conflict behind the frontend's own features, a frontend reached through a
symbolic link, a second copy only Windows needs (vendored, never compiled
for the browser) and a build dependency's conflict. It runs only with
CODEBRIX_WEBPLATFORM_NETWORK_TESTS=1 (otherwise skipped with the reason):

    CODEBRIX_WEBPLATFORM_NETWORK_TESTS=1 dotnet tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/bin/Debug/net10.0/CodeBrix.WebPlatform.FrontendBuilder.Tests.dll -class CodeBrix.WebPlatform.FrontendBuilder.Tests.Crates.ApplicationAddsCratesNetworkTests

crates.io moves: a new release of one of its crates can change what is
fetched (the assertions name only what each case is about). Run it after a
change to the crate handling and after a new Rust release.

CODEBRIX_WEBPLATFORM_DX_BUILD_TESTS_DX_FOLDER=<folder> runs them with the dx
and wasm-bindgen in that folder instead of the adopted ones (a dx just
built, before it is adopted). Its test that dx writes the stylesheet into
assets/generated/ needs a dx with dioxus-cli patch 0008; its split tests a
dx with dioxus-cli patches 0011 to 0013 and splitter patch 0007 - with an
older dx they fail and say so. The
LibraryChecker tests run the whole gate
against this repository and so need cargo (offline); they do not start the
proof build. The HostTools tests check, for the machine they run on, that the
programs are in the output, report the expected versions and carry the
generated notices.

HOW THE MAPPER IS TESTED. BackendMapper.Tests has project references to two
small backends (class libraries with a FrameworkReference to
Microsoft.AspNetCore.App) so that they are built with it and copied beside the
test assembly, where Helpers/Backends.cs finds them. SampleBackend is mapped
once (default options) and shared by the tests; BrokenBackend must produce the
expected problems, all in one exception. When the mapper learns a new feature,
add a use of it to SampleBackend; when it learns a new refusal, add a case to
BrokenBackend. (BrokenBackend must LACK a [WireSessionRefresh] action, so
its wrong refresh actions are in RefreshMistakesController, which is marked
[WireIgnore] and read on its own by a ControllerReader test.) The mapper runs
against the ASP.NET Core runtime installed beside the .NET runtime the tests
run on.

The generated Rust is checked as text in RustClientGeneratorTests. That it
COMPILES is proved by the samples, whose frontends are built from it: once
a change to the templates or to ViewBuilder is published, build WorkSite on
the published packages (THE SAMPLES' PACKAGES; see the WorkSite maintainer
file). The SoundAndPicture sample calls <name>_bytes, <name>_range and
<name>_stream_from (its backend has a CanSeek action) and compiles every file
function of its two [WireFile] actions; the whole mechanism, <name>_stream
answered for itself and the edge cases among it, is also compiled and run by
hand (FILES WHOSE PARTS MAY BE REQUESTED: THE MECHANISM, PROVED BY HAND).

HOW THE BACKEND LIBRARY IS TESTED. Backend.Tests starts real ASP.NET Core
hosts in a test server (Microsoft.AspNetCore.TestHost) over
Backend.Tests.SampleBackend, a class library with controllers (some with
routes outside /api, to prove that a controller wins over a fallback), a
hub, a stand-in sign-in scheme and the backend's own pipeline lines after
UsePlatformBackend. Helpers/TempWebRoot.cs stands in for a built frontend:
it writes the fake built frontend into <content root>/frontend-built
(WriteBuilt) and the developer's files into wwwroot (WriteOwn). Serving/
covers both folders and their precedence with the start-up warnings
(BuiltFrontendAndWebRootTests.cs), a wwwroot/ created after start-up
(LateWebRootTests.cs; Internal/LateWebRootFileProvider, tested in
Internal/LateWebRootFileProviderTests.cs, stands in for ASP.NET Core's
null web-root provider until the folder exists), Cache-Control and the
content types
(CacheControlAndContentTypeTests.cs) and the offline file (OfflineTests.cs);
Serving/PreRenderedPagesTests.cs and Serving/NotFoundStatusTests.cs the
prerendered pages and the 404 of applications with route tables
(Helpers/SampleRoutes.cs), and PageAddressesOnKestrelTests.cs percent-encoded
addresses on a real Kestrel; Internal/HashedFileNamesTests.cs dx's hashed names;
Internal/HubOriginMiddlewareTests.cs and Plumbing/AdditionalHubOriginsTests.cs
the hub Origin check with its extra origins; Plumbing/QueryBindingTests.cs
how ASP.NET Core binds an empty query value (as null);
Plumbing/SeekableFileTests.cs the range answers of CanSeek files;
Plumbing/RequestTooLargeTests.cs, on a REAL Kestrel (the in-memory test
server does not enforce the request-size limit), the 413 body of a request
over the limit;
PlatformBackendOptionsTests.cs the option defaults; and
Packaging/BuildTransitiveTargetsTests.cs checks the targets file against
BuiltFrontend.FolderName. THE PUBLISH TARGETS are proved by hand when they
change: pack the Backend (and Core), consume it from a local feed in a
scratch Web SDK backend with a hand-made frontend-built/ (a .gitignore, an
index.html with its .br / .gz, hashed assets, a named application, the
manifest), `dotnet publish`, and check that the publish folder and
bin/<cfg>/<tfm>/ hold frontend-built/ with the same tree minus its
.gitignore, and that the published backend serves it. The manifest tests
include a ROUND TRIP with
FrontendBuilder's own writer: the test project compiles
src/CodeBrix.WebPlatform.FrontendBuilder/Applications/FrontendManifestWriter.cs
as a LINKED SOURCE FILE (not a project reference to FrontendBuilder), so the
reader is tested against the real writer, byte for byte, without the test
project referencing a build-time library. Keep FrontendManifestWriter.cs free
of anything but Core and the base class library, or the link breaks.

HOW SEVERAL FRONTEND APPLICATIONS AND THE CRATE BUNDLES ARE TESTED.
FrontendBuilder.Tests covers the application plans, the built-frontend
writer (Applications/BuiltFrontendWriterTests.cs: full and one-application
builds) and the manifest writer (Applications/), the Dioxus.toml check
(Stylesheet/DioxusTailwindSettingsTests.cs), materializing several
applications and ServeAsync's choice of application
(PlatformFrontendApplicationsTests.cs),
and the strict rule of the crate bundles over the platform's archive
(Crates/CrateBundleMergeTests.cs, with small bundles made by the tests).
Core.Tests covers the name rules, the application set and the bundle
registry. That a split build really works in a browser is checked with the
ApplicationSplitter sample (its maintainer file says how).

THE FRONTEND'S LOCK FILE AND ITS MARKER
(PlatformFrontend.MaterializeAsync with Crates/LockFileRules.cs; consumer view
in AGENT-README.txt, THE FRONTEND'S Cargo.lock)

  - The starting Cargo.lock is the embedded platform lock file with
    PlatformCrates.LockFileMarker inserted as the THIRD line, directly after
    cargo's two header comment lines. A lock file is "marked" when one of its
    leading comment lines starts with PlatformCrates.LockFileMarkerPrefix
    (keep that prefix stable; the rest of the sentence may be reworded).
  - In CrateMode.PlatformCratesOnly, after the vendor folder and every
    frontend's cargo configuration are written, MaterializeAsync reads the
    lock file's crates.io entries (CodeBrix.RustTools' lock-file parser) and
    the vendor folder's crates (each folder's Cargo.toml), and calls an
    entry STALE when the folder holds that crate only in other versions. A
    crate the folder does not carry, and a locked version the folder holds
    beside another, are not stale. A starting lock file written in the same
    run is not compared: it is the platform's own, and the strict rule keeps
    bundles from bringing other versions of the platform's crates.
  - MARKED: the repair is `cargo update --offline -p <name> ...` (name@version
    where the lock names several versions of the crate, which cargo would
    otherwise refuse as ambiguous) in the frontend folder. cargo, not our
    code, rewrites the file: a text edit would have to reproduce cargo's
    resolution (a moved crate can bring new dependencies, and checksums come
    from the vendored crates), and `cargo update -p` unlocks exactly the named
    crates and keeps every other entry. Afterwards the file is read again: no
    entry may still be stale and the marker must be there (should a cargo
    ever drop it, it is put back on the third line). On any failure the
    original bytes are written back and a FrontendBuildException says what
    to do.
  - UNMARKED: the file is never written. The result carries the stale entries,
    the exact command and a warning (also on Output). It is deliberately not
    an exception in MaterializeAsync, because the command needs the vendor
    folder and the cargo configuration MaterializeAsync writes; BuildAsync
    and ServeAsync check again before dx starts and throw with the same
    message, so the developer reads ours and not cargo's from inside dx's
    output.
  - CrateMode.ApplicationAddsCrates: the same, after the crates the frontend
    adds are in the vendor folder (both modes build offline from it).

THE CARGO-BEHAVIOUR CAVEAT. That cargo keeps a comment on the third line is
OBSERVED behaviour (its lock-file writer carries the original file's leading
comment lines over, after its own two header lines), not a documented
promise: a comment at the end of the file is deleted, and one above the
header makes cargo write the header again. The guard is
tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/Crates/LockFileCargoTests.cs,
which on the installed cargo proves that the marker survives an ordinary
offline build, a build in which cargo rewrites the lock file and a
`cargo update -p`; that the embedded lock file with the marker is accepted
by `cargo metadata --offline --locked` unchanged (against Rust/vendor); and
that MaterializeAsync repairs exactly the moved entry of a marked lock file
(which then resolves with --locked, the marker still on the third line)
and leaves an unmarked one byte-identical with the command in the result.
After a new Rust release, run those tests; if one fails, cargo changed and
the placement must be looked at again before anything ships.

THE CRATES A FRONTEND ADDS: THE MECHANISM
(CrateMode.ApplicationAddsCrates; Crates/AddedCrates.cs, ResolutionCopy.cs,
CrateConflicts.cs, CrateReach.cs, CargoTargetPlatform.cs, CargoRequirement.cs;
consumer view in AGENT-README.txt, THE PLATFORM'S CRATES)

  THE RULING (2026-11-28): the platform's crates and every registered
  bundle's crates sit side by side with the crates a developer adds from
  crates.io. No conflict: no obstacle, no warning, no extra step - also when
  an added crate depends on a provided crate at a version the provided one
  satisfies (it then uses the provided copy), and with several bundles. A
  developer's crate whose requirement, or whose dependency's requirement,
  conflicts with a provided crate is BLOCKED, named, with the crate in
  between, the crate in conflict, the version wanted, the version provided
  and what to do. cargo must never quietly fetch a second copy of a provided
  crate.
  WHY NOT A PATCH TABLE FOR THE BUILD: giving cargo the provided crates by
  path ([patch.crates-io], as for the shared crate) works for RESOLVING but
  not for building - cargo treats a path crate as the developer's own: the
  vendored crates' lints are not capped (hundreds of warnings, and serde_core
  fails with a lint it denies), and every provided crate a frontend does not
  use is a "patch was not used" warning. Tried and measured 2026-11-28.
  WHAT IS DONE INSTEAD (MaterializeAsync, and BuildAsync / ServeAsync before
  dx): the vendor folder is written as in the default mode (the platform's
  and the bundles' crates; the strict rule applies) and the cargo
  configuration is the default mode's too (the vendor folder replaces
  crates.io, offline). Then, per frontend:
    0. A TEMPORARY COPY (Crates/ResolutionCopy.cs), in a fresh folder under
       the system's temporary folder: every Cargo.toml cargo reads for the
       frontend - its own, its workspace's root and members (cargo metadata
       --no-deps says which), the path crates they name by a RELATIVE path
       (followed to the end), the materialized shared crate - copied BYTE
       FOR BYTE to the same places relative to each other (so every relative
       path means what it means at home; no manifest is rewritten), empty
       stand-ins for the files cargo infers targets from (src/lib.rs,
       src/main.rs, src/bin/, build.rs; resolving never reads them), and the
       workspace's Cargo.lock beside its manifest. Folders are followed by
       their REAL path (Internal/RealPath.cs), as cargo reports them. A path
       crate named by a full path is not copied (cargo reads it where it
       is). Every cargo run of steps 1-4 starts in that folder, with its own
       .cargo/config.toml and --manifest-path pointing at the copy (cargo
       reads configuration from its working folder and those above it,
       never from the manifest's folder; checked on cargo 1.100.0). So the
       frontend's Cargo.lock and .cargo/config.toml are NEVER WRITTEN while
       the crates are worked out: a dx build running meanwhile (the serve's
       watcher, below) is not disturbed, and a run stopped half-way leaves
       both as they were (the copy is a work folder: the next run removes a
       left-behind one, Internal/WorkFolders.cs). The cost: a configuration
       of the developer's ABOVE the frontend is not read while resolving. A
       git or other-registry dependency in any of the manifests (git =,
       registry =, registry-index =, also in [patch] / [replace]) is refused
       here, before cargo is asked anything (see GIT AND OTHER REGISTRIES).
    1. cargo metadata --offline --all-features in the copy, configured as
       the build is (vendor folder and shared crate by full path). When it
       resolves, the frontend needs nothing new and nothing is fetched (the
       normal case after the first time, and every build of an unchanged
       frontend); the crates it uses are read from the lock file that run
       wrote, by NAME AND VERSION (never by path: a frontend reached through
       a symbolic link once lost its added crates on every second run that
       way), and its second copies are judged as in step 3.
    2. Otherwise the copy's configuration becomes crates.io as usual with
       every provided crate (and the shared crate) given to cargo BY FULL
       PATH in a [patch.crates-io] table ("name@version" keys with package =
       ..., so that two versions of a crate can be given). A stale provided
       entry in the lock file is unlocked first (cargo update -p, online).
       cargo metadata --all-features (online) resolves with the provided
       versions fixed and writes the copy's lock file.
    3. EVERY FEATURE: --all-features on every cargo metadata run, because
       cargo's lock file and cargo vendor cover the crates behind a
       frontend's features (and a default build's resolution includes them
       too) while cargo metadata without it leaves optional dependencies out
       - the checked set must be the set vendored. THE SET is read from the
       copy's LOCK FILE; a crates.io (or other) package there under a
       PROVIDED NAME in a version no provider provides is a SECOND COPY
       (CrateConflicts.Find). Each is judged by CrateReach: walked from the
       frontend's package, a normal or dev dependency applies when its
       platform condition holds for the platform its dependent is compiled
       for and is compiled there (on the build machine when it is a proc
       macro); a build dependency applies when its condition holds for the
       BUILD MACHINE (cargo's rule) and is compiled there; the frontend's
       package is compiled for wasm32-unknown-unknown. The conditions are
       judged by CargoTargetPlatform from `rustc --print cfg` for the two
       platforms (asked once per process); a name rustc neither prints nor
       owns (dx passes --cfg getrandom_backend="wasm_js" to its builds, for
       one), a target_feature value not printed, or a condition that cannot
       be read is UNKNOWN and counts as holding. A second copy the walk
       reaches is a CONFLICT (explained by CrateConflicts.Explain over the
       edges walked: the crates that depend on it whose requirement no
       provided version satisfies, the shortest chain from the frontend to
       each, who provides it); any conflict: FrontendBuildException, nothing
       fetched, and an added folder of that crate (vendored earlier while
       only other platforms reached it) is taken out of the vendor folder
       and the record, so that no build uses it meanwhile. A second copy the
       walk does not reach is vendored (the offline build needs it to
       resolve), said once on Output, and never compiled. Without rustc's
       answer every package counts (the strict reading). A git or
       other-registry source in the lock file is refused as in step 0.
    4. Otherwise cargo vendor --versioned-dirs --no-delete (online, the same
       configuration) writes the lock file's non-path packages - exactly
       the crates the frontend adds - into a staging folder beside the
       vendor folder (.codebrix-added-<process id>-<guid>; a left-behind
       one is removed by the next run); the staged crates must be exactly
       the lock file's set (else nothing is added); they are moved into the
       vendor folder and listed in its record file .codebrix-added-crates
       (frontend relative to the folder, then crate folder; the entries of
       frontends not resolved this time are kept; folders no frontend needs
       any more are removed). A rewrite of the folder for a new archive or
       bundle set drops them with the record; the next materialize fetches
       them again.
    5. The temporary copy is removed. Then the lock-file rules apply to the
       frontend's own Cargo.lock as in the default mode.
  THE DECISION ON OTHER PLATFORMS (coordinator's, 2026-11-28, for the owner
  to overrule): ruling 21 blocks only a REAL conflict, so a second copy that
  only platforms a frontend is never built for reach is accepted. The lock
  file covers every platform, so it must still be vendored. The answer
  depends on the BUILD MACHINE (a proc macro's cfg(windows) dependency is
  compiled on Windows only), so it is worked out again on every machine and
  every run (step 1 judges the second copies too). What is NOT guarded:
  plain cargo between two runs of the build program - after an edit that
  makes such a copy reachable for the browser, plain cargo can compile it
  from the vendor folder until the build program next runs (and refuses);
  in the default mode it would say "no matching package" instead. A host
  `cargo test` of the frontend (compiled for the build machine) may compile
  such a copy too; the browser build never does.
  GIT AND OTHER REGISTRIES: the earlier form of this mode let cargo fetch
  every crate itself, so git dependencies worked there. They are refused now
  (coordinator's decision, for the owner to overrule): the build is offline
  from one directory source that replaces crates.io only. Supporting a git
  dependency would be possible in this design - cargo vendor vendors git
  packages too, and the build's configuration would need one
  [source."git+..."] replace-with entry per repository (cargo vendor prints
  them) beside crates.io's, with the same conflict rule - but it is not
  built.
  WHILE dx serve RUNS (Crates/AddedCratesWatcher.cs): ServeAsync watches the
  frontend's Cargo.toml with a FileSystemWatcher; when the file has been
  quiet for PlatformFrontend.AddedCratesWatchDelay and its SHA-256 differs
  from the content last worked out, steps 0-5 run again for that frontend
  (RefreshAddedCratesWhileServingAsync; one at a time), and the outcome or a
  conflict's explanation is written to Output - nothing stops the serve.
  dx does not rebuild on a Cargo.toml change (its watcher rebuilds for a
  source file, or a file in a build's dep-info), so the crate is used from
  dx's next rebuild; ProcessRunner writes every line under one lock so the
  watcher's lines and dx's output do not interleave.
  WHAT THE APPLICATION'S Cargo.lock RECORDS: every crate, provided or added,
  with source registry+crates.io and its crates.io checksum (cargo vendor
  keeps it; the provided crates carry theirs), as in the default mode. The
  first offline build after an added crate completes the lock file (the
  working out never writes it).
  WHAT IS NOT DONE: the licences of added crates are not checked (the
  application's business, as before). A crate added to a Cargo.toml after a
  materialize is "no matching package" for PLAIN cargo and editor tooling
  (rust-analyzer) until the next materialize, build or serve - the one
  visible cost of building offline from one folder, which is what keeps
  cargo from ever fetching a second copy of a provided crate (BuildAsync and
  ServeAsync do steps 0-5 themselves, and a running serve does them on each
  save of Cargo.toml).
  A VENDOR FOLDER WRITTEN AFRESH (none before: a frontend of the earlier
  CrateMode.ApplicationAddsCrates, which compiled crates.io's web-sys, or one
  whose platform/vendor was deleted) has no earlier checksums to compare, so
  the platform's modified crates (PlatformCrates.PatchedCrateNames: web-sys
  and every crate with a patch of ours; the list is embedded from the
  generated Rust/vendoring/PATCHED-CRATES.txt)
  are forgotten in target/ then as well (CompiledCrates).
  THE TESTS: Crates/ApplicationAddsCratesTests.cs (offline, tiny crates;
  the patched web-sys compiled again after a fresh vendor folder; a
  frontend reached through a symbolic link keeps its added crates; the
  lock file and configuration never written while working out; git and
  other-registry dependencies refused; left-behind staging folders
  removed), Crates/AddedCratesWatcherTests.cs (the serve's watcher),
  Crates/CrateConflictsTests.cs (made-up resolutions: the explanations,
  and which second copies the browser build or the build machine reaches),
  CargoTargetPlatformTests.cs (the conditions), CargoRequirementTests.cs,
  and the opt-in network class (TESTING: a crate behind a feature of the
  frontend, a conflict behind one, a symbolic link, a second windows-sys
  only Windows needs, a build dependency's conflict, a crate added as
  during a serve with no write to the frontend's cargo configuration or
  lock file).

THE SHARED CRATE'S RUST TESTS

    cd src/CodeBrix.WebPlatform.FrontendBuilder/Rust/codebrix-webplatform
    cargo test --offline
    cargo test --offline -p codebrix-webplatform-types
    cargo test --offline -p codebrix-webplatform-macros
    cargo check --offline --target wasm32-unknown-unknown
    cargo check --offline --target wasm32-unknown-unknown --features prerender

(The types crate in types/ and the macro crate in macros/ are path
dependencies, not workspace members, so a plain `cargo test` does not run
their tests; they have no dev-dependencies, which `-p` needs, so the date's
JSON test and the tests of the Sitemap derive on real route enums live in the
shared crate, whose own dev-dependency on the router never reaches a frontend.)

The native `cargo test` runs the SignalR client against its fake hub (the
same connection logic as in the browser, with a virtual clock) and creates
Dioxus VirtualDoms to prove that handlers and the session refresh run inside
the application's runtime. The REST client's file functions (send_stream,
send_range, send_stream_from) are tested through a stand-in server inside
api/client.rs (test builds only: send_once takes the next queued answer, a
status, headers and a body in pieces, and records the request's Range header
and cache mode), so everything after the transport - the refresh-and-retry
rule, errors settled before a stream, the 206 / Content-Range rules and the
pieces - runs as in the browser. What a prerendered page needs
(src/prerender) is tested without its cargo feature too, because outside a
browser the module is always compiled: src/prerender/tests.rs begins and ends
an attach by hand, draws pages and writes them as HTML (the dev-dependency on
dioxus-ssr), and calls a lazily loaded piece as it is called outside a
browser, which fences wasm-splitter's patch 0001; the check with the feature
on is the only build here of src/prerender/start.rs, page_text.rs and
pictures.rs. THE RENDERER (src/prerender/renderer) is tested as the frontend
build runs it: renderer/tests.rs starts the test program again for each page,
with an order in its arguments, and has a small HTTP backend answer it; every
reason for which a page is not published is provoked there once
(renderer/tests/application.rs is the application). The types
crate's tests cover the timeline's registry and the wait for the attach
(`-p codebrix-webplatform-types`). The wasm32 check is
the only build of the browser transport (signalr/web.rs, and reqwest's fetch
body stream behind ByteStream) here; the SignalR side is exercised for real
by the WorkSite sample in a browser, the file functions by the by-hand
browser check in FILES WHOSE PARTS MAY BE REQUESTED: THE MECHANISM.

These need Rust with the wasm32-unknown-unknown target. The crate's
dependencies come from the platform's crates: the .cargo folder beside the
crate points cargo at ../vendor, so nothing is downloaded. The crate may
depend only on the platform's crates: the check `LibraryChecker vendor`
fails when its own Cargo.lock names anything else.


SEARCH ENGINES AND PRERENDERED PAGES: FROM END TO END
====================================================
(consumer view: AGENT-README.txt, ROBOTS.TXT AND THE SITEMAP and PRERENDERED
PAGES)

Three features of a release build - a generated robots.txt, generated sitemap
files, prerendered pages - share their settings, the route table and the list
of pages. This section is the order in which a build runs through them and what
holds them together; the sections after it are the parts.

  WORDS. A PRERENDERED page is one the build has drawn. Its DOCUMENT is the
  HTML file. The application is ATTACHED to it in the browser; when the page
  does not suit it, it draws its page AFRESH IN PLACE. The ROUTE TABLE is one
  application's routes with their markings. The PAGE CLASS is the backend's
  ISitePages class, and THE PAGES OF THE SITE the list made from both. Messages,
  comments and documents use these words and no others.

  THE ORDER OF A RELEASE BUILD (PlatformFrontend.BuildAsync)
   1. THE SETTINGS are resolved when PlatformFrontend is created
      (Settings/SiteSettings) and checked before anything starts
      (CheckSiteSettings).
   2. THE PAGE CLASS is asked: the backend is built and the page-list program
      started (AskForSitePagesAsync, Pages/).
   3. dx builds each application; a prerendered one gets the shared crate's
      cargo feature `prerender`.
   4. THE ROUTE TABLE is read from cargo's output and taken out of the files
      that ship (Routes/).
   5. THE PAGES OF THE SITE are worked out (Pages/SitePageListBuilder).
   6. ROBOTS.TXT AND THE SITEMAP are prepared (SiteFilesStep.Prepare).
   7. THE PAGES ARE DRAWN (PreRenderStep.PrepareAsync): the second compile, the
      backend started and stopped, one process for each page.
      -- everything that can stop a build has happened; from here on it writes
   8. frontend-built/ is filled (BuiltFrontendWriter, with the route tables in
      the manifest), the applications' files are compressed, and the documents,
      then robots.txt and the sitemap are written.
  At run time THE BACKEND reads the route tables from the manifest and sends the
  documents and the 404 (THE BACKEND'S PART), and in the browser THE
  APPLICATION IS ATTACHED (THE ATTACH).

  THE SETTINGS (Settings/). SiteSettings is the one place that works RobotsTxt,
  Sitemap, BaseUrl and PreRender out of the C# options and the build program's
  project file; it never throws, but keeps the problems (a release build stops
  on them, all at once) and the notes (values that differ or are ignored, said
  once for each PlatformFrontend). SiteAddress is BaseUrl's rule; a value with
  an "@" is never repeated in a message. ProjectFileSettings reads the four
  properties from the entry assembly, where the package's targets file has put
  them as assembly metadata. A BUILD STEP ASKS PlatformFrontend.SiteFeaturesFor
  AND NOTHING ELSE: SiteFeatures knows the configuration, and everything is off
  in a debug build. With every feature off a build passes dx the same arguments,
  writes the same files and says the same as if the features did not exist; keep
  it so.

  THE FORMATS THAT ARE CONTRACTS. Each has one writer and one reader, which can
  come from different releases (an old copy beside a build program, a frontend
  that was not materialized again, a browser with a cached application). Raise
  the number with every change; none is ever read "as far as it goes".

    format                      written by                 read by; its number
    the route-table section     macros/src/table.rs        Routes/SiteMapSection.cs
                                                           (FORMAT, Format)
    the page class's answer     PageListWriter             Pages/PageListAnswer.cs
                                                           (PageListFormat)
    the block of answers in a   prerender/renderer/        prerender/block.rs, in
      document                    block_writer.rs            the browser and in the
                                                           proof (FORMAT)
    a page's report             prerender/renderer/        PreRendering/
                                  report.rs                  PageOutcome.cs
    the route tables in the     FrontendManifestWriter     FrontendManifestReader
      manifest                                               (additional keys of
                                                           the manifest's format)
  Contracts without a number: the names in Core's PreRenderedPages (the folder,
  the documents' names, pages.txt, which PlayTest's readers and developers'
  tests open) and PreRenderingStart; the renderer's arguments and exit codes
  (the module comment of prerender/renderer/mod.rs); the comment SiteFileNames
  .Mark, by which a build knows its own site files.

  WHAT IS REPEATED IN ANOTHER REPOSITORY and must not be changed alone; no build
  notices a difference:
    - CodeBrix.WebPlatform.PlayTest, Prerendering/AttachSignals.cs: the
      attribute `data-attach` on the root element, there until the application
      is bound (no other element of a page may carry it); and the beginnings of
      THREE CONSOLE TEXTS, whose rest PlayTest shows as the reason:
        - the WARNING "The page was drawn afresh in place, not attached to as it
          arrived:", written before the attribute goes;
        - the WARNING "The application is not attached to this page yet:",
          written once when an application still waits at the limit (THE ATTACH,
          THE LIMITS). It is no end: the attribute stays, and the attach may
          still come. A page that waits longer than PlayTest does is reported as
          not attached in time, with this text's reason;
        - the ERROR "The application could not be attached to this page", after
          which the attribute stays for good.
      The texts are in dioxus-web's patches (src/attach/start.rs). PlayTest's
      limit for one page (PrerenderCheckOptions.DefaultTimeout) is longer than
      the attach's own limits (src/attach/settle.rs), so that the application has
      said its reason before PlayTest gives a page up: raising those means
      raising that one.
    - every crate of the platform's family that names codebrix-webplatform-types
      names it at an EXACT version. When types/ gains or changes something
      public its version rises, and each of those crates needs the new pin (see
      CODING CONVENTIONS).
    - the add-in packages that carry a patched platform crate carry THIS copy,
      byte for byte (PLATFORM CRATES PATCHED BY HAND, ADD-INS).

  WHAT IS TESTED WHERE. Each part's tests are named in its section; none of the
  ordinary ones needs a browser, a network or dx. The opt-in dx build class
  (TESTING) runs the whole order on real frontends, with the sample site for the
  prerendered pages. BY HAND, because nothing here can see it: a release build
  of a site opened in a browser, the console read, on every kind of page the
  change touches - or the same by PlayTest's PrerenderCheck on the list the
  build writes. Do that after every change to src/prerender, to the patches of
  dioxus-web or wasm-splitter, and after every Dioxus upgrade.


THE ROUTE TABLE: THE MECHANISM
==============================
(consumer view: AGENT-README.txt, ROBOTS.TXT AND THE SITEMAP, THE DERIVE AND THE
MARKINGS)

What the frontend build and the backend know about a frontend application's
routes, for the settings that need it: RobotsTxt, Sitemap and PreRender. A
route enum takes part by deriving codebrix_webplatform::Sitemap beside
Routable; its markings are the #[sitemap(..)] and #[pre_render(..)]
attributes. With those settings off no build records a table.

  THE DERIVE (Rust/codebrix-webplatform/macros). It reads the enum the way
    dioxus-router-macro does (route_enum.rs: nests, redirects, child routers;
    segments.rs), checks the markings (markings.rs; every message names the
    route and what to write), and writes the table (table.rs, which holds THE
    FORMAT): the router's own Routable::SITE_MAP, flattened by const
    functions, and beside it every endpoint with its own marking, IN THE ORDER
    IN WHICH THE ROUTER TRIES THEM. matching_order.rs works that order out by
    building the router's parse tree again, so that "the first route of the
    table that takes the address" is the page the router shows. Redirects are
    in the table although the router's site map leaves them out: their
    addresses are answered.
  A CHILD ROUTER's enum derives Sitemap too (the trait's on_unimplemented
    message says so when it does not); the parent's table holds the child's
    whole table where the child stands.
  THE SECTION. Every enum's table is a static in the custom section
    codebrix_site_map, on wasm32 only. It must NOT be #[used]: the compiler
    then writes the bytes into the program's data as well, and those ship.
    A split bundle loses the section in dx; any other keeps it, so BuildAsync
    takes it out of every .wasm of dx's output, in every configuration and
    whatever the features (CompiledRouteTable.RemoveFromSite).
  THE READER (Routes/SiteMapSection.cs) reads it from cargo's own output,
    target/wasm32-unknown-unknown/wasm-release/<package>.wasm (the profile is
    dx's; GetPath). It joins the child routers' routes to their addresses,
    refuses another format, compares the endpoints with the router's own
    site map, and reports every mistake in the markings at once.
  WHICH MISTAKE IS REPORTED WHERE. The compiler reports what the enum alone
    shows: a malformed or unknown marking, one in the wrong place,
    contradicting ones, an area no route is in. The build reports what only
    the whole table shows: an include outside every signed-in area (a child
    router's area may be its parent's), an area below a child router's address
    that none of its routes is in, two routes with the same addresses and
    different markings, two enums that do not belong together.
  THE MODEL (Core, Routes/). FrontendRouteTable resolves the markings (listed
    or not, the robots.txt rule, prerendered or not) and matches addresses; the
    build and the backend both use it and nothing else does either.
    FrontendApplicationSet carries the tables by application and finds the
    application of an address of the site (Match).
  WHEN. PlatformFrontend.NeedsRouteTable is the one place that decides whether
    a build reads and records an application's table: Release only, and only
    when a setting that needs it is on for the application - Sitemap or
    PreRender - or RobotsTxt, which needs every application's (the site has
    one robots.txt). RouteTableFeatures holds that answer
    (SiteFeatures.NeedingRouteTable); tests may set another. A frontend that
    then holds no table lacks the derive, and the build stops
    (RequireRouteTable).
  THE MANIFEST holds the table as it was declared ([[application.route]] and
    two lists of areas, FrontendManifest has the names); without tables the
    file is the same as if there were none. A build of one application keeps
    the others' tables (KeepRecordedRouteTables, RecordedRouteTables). The
    backend reads them (FrontendManifestReader, strict); what it does with them
    is in THE BACKEND'S PART: PRERENDERED PAGES AND THE 404.

THE TESTS. macros/src/tests.rs (every marking, every mistake with its
message); src/sitemap/tests.rs in the shared crate (real route enums: the
table against the router's own site map, and for many addresses the table's
first match against the router's answer; and the bytes of one table, the same
text as in SiteMapSectionTests.cs, so that writer and reader cannot part
unnoticed); Core.Tests/Routes; FrontendBuilder.Tests/Routes and
PlatformFrontendRouteTableTests.cs; the manifest reader's, writer's and
round-trip tests; and the opt-in dx build class (TESTING).

A NEW FORMAT: raise FORMAT in table.rs and Format in SiteMapSection.cs
together, and renew the two texts of bytes.


THE PAGES OF THE SITE: THE MECHANISM
====================================
(consumer view: AGENT-README.txt, ROBOTS.TXT AND THE SITEMAP, THE PAGE CLASS)

The one list the sitemap and prerendering are made from
(PlatformFrontend.SitePages, a SitePageList). The pages of routes without a
dynamic segment come from the route tables; those of the others from ONE class
of the backend that implements Core's ISitePages.

  WHEN. In a release build with Sitemap or PreRender on for any application
    (SiteFeatures), once a build, also when it builds only another
    application, because the sitemap is the whole site's.
  WHICH BACKEND. The build never uses a backend that is older than its source
    without a word: one named by BackendProjectPath is built first, every time
    (an incremental build), also when MaterializeAsync has just done it; one
    named by its assembly alone is taken as it is, and the build says when it
    was built. This happens BEFORE dx, so that a class that fails does not
    cost the minutes of a dx build; the matching comes after dx, when the
    route tables are there.
  THE PROGRAM is started as
        dotnet exec --runtimeconfig <backend>.runtimeconfig.json
            --depsfile <backend>.deps.json CodeBrix.WebPlatform.PageList.dll
            <backend>.dll <answer file>
    BOTH files are the backend's. With its --depsfile the .NET host takes the
    assemblies from the backend's folder and settles their versions exactly as
    for the running backend. That is not a detail: a backend whose packages
    bring a newer version of an assembly that .NET has itself
    (System.Text.Json of the next .NET, for one) cannot be loaded without it,
    and an AssemblyLoadContext of our own gives two copies of such an
    assembly's types. It also makes a self-contained backend work, on the
    runtime in its own folder. Everything is loaded into the default load
    context; AppContext.BaseDirectory and Assembly.GetEntryAssembly() are set
    to the backend's (BackendAssembly).
  THE CLASSES. Every class of the backend, and of the assemblies it uses that
    are not a part of .NET, that implements the interface: public or not, not
    abstract, without type parameters. Several are all asked, the backend's
    own first. A missing constructor, an exception or null is a
    PageListException, whose message is the build's; only the developer's own
    part of a stack trace is shown.
  THE ANSWER is a binary file (PageListFormat) in a temporary folder, not the
    console, which belongs to the backend's code, and not a command line. A
    last record says that it is complete: a class that ends the process, or a
    host that cannot start, is noticed. The file is read page by page, twice:
    through (PageListAnswer.Open), and for the matching.
  MATCHING (SitePageListBuilder). Every address is first written the one way
    (Core's SitePageAddress), then matched by Core
    (FrontendApplicationSet.Match); what the match says about listing and
    prerendering is taken as it is. NOTHING HERE STOPS A BUILD: addresses that
    are no page's are counted by reason, with a few examples of each
    (AddressExamples), so a report is as short for fifty thousand addresses as
    for five. An address of a route without a dynamic segment only gives that
    page its date.
  WHAT THE LATER STEPS READ: SitePages.PagesToList(plan) and
    SitePages.PagesToPreRender(plan), and Knows(plan), which is false for an
    application whose route table is not known to a build of another one.

THE TESTS. PageList.Tests (finding and running classes, in the test process);
Core.Tests/Pages; in FrontendBuilder.Tests Pages/BackendPagesTests.cs (the real
program against two built sample backends: every way in which a class can go
wrong, what it writes to the console, dates, the time limit),
Pages/SitePageListBuilderTests.cs (matching and every line of the report,
without a process), PlatformFrontendSitePagesTests.cs (which backend is asked,
and that it is built first), and the opt-in dx build class. The other runtimes
- a self-contained backend, one for a newer .NET, one with a newer version of
an assembly .NET has - are proved by hand when the start changes: they need
packages this repository does not use.

A CHANGE TO PageListFormat: raise its Version. The builder and the program
always travel together, but a build program's output folder can hold an old
copy.


ROBOTS.TXT AND THE SITEMAP: THE MECHANISM
=========================================
(consumer view: AGENT-README.txt, ROBOTS.TXT AND THE SITEMAP)

The files of the whole site at the top of frontend-built/: robots.txt
(PlatformFrontendOptions.RobotsTxt), sitemap.xml and the files it names
(Sitemap). The backend serves them like any built file and knows nothing of
them; that a file of the same name in wwwroot/ loses against them is said by
its ordinary start-up warning.

  THE STEP (SiteFiles/SiteFilesStep) runs in EVERY build. Prepare comes before
    BuiltFrontendWriter touches the folder: it works everything out and stops
    the build for every reason there is, so that a site is never left half
    changed. Write comes after the applications are in their places and
    compressed: it writes, removes and compresses. In a debug build every
    feature is off (SiteFeatures.None), so the same code writes nothing and
    removes what a release build left.
  A BUILD OF ONE APPLICATION rewrites the files from every application's
    route table (the manifest's for the others) and from the pages of the
    whole site. Only an application whose routes are NOT known then keeps its
    sitemap files as they are, and the index names them again; a build of the
    root application, which clears the folder's top, is told to leave them
    (KeptFiles).
  WHOSE A FILE IS. By its name AND by the comment SiteFileNames.Mark in its
    first lines; only such files are ever removed. The name alone would not
    do: with a feature off, a robots.txt there may be the root application's
    own (dx copies its public folder) or one WriteBuiltFile wrote, and a build
    of another application cannot see which. With the feature on, any other
    robots.txt or sitemap*.xml stops the build. Do not change the text of the
    mark: files of an earlier version would then be taken for foreign ones.
  THE NAMES. sitemap-<application>.xml, further parts -2, -3; the root
    application's are "app", which is no other application's name. "sales"
    never uses a number that makes the name of a registered application
    ("sales-2"): it takes the next one.
  THE SITEMAP (SitemapWriter). Two passes over the pages: Split measures and
    finds the parts, Write writes page by page. No file is held in memory
    while it is written; OutputCompressor then reads each file whole, as it
    does every file. The limits are SitemapLimits.Protocol; tests pass
    smaller ones. No time of the build is written anywhere.
  THE LINES OF ROBOTS.TXT (RobotsRules; its comment says what each kind of
    line takes). A crawler that draws a page obeys robots.txt for every file
    the page loads, so NO line may take /api, an application's assets/ or
    another application. Hence every line begins with a fixed first segment of
    the application's own routes: signed_in("/") becomes one area for each
    first segment, never "Disallow: /"; an area that begins with a dynamic
    segment gets no line (a note says so); a disallow route that begins with
    one is refused. Dynamic segments further on are the hard part, because *
    also takes slashes and nothing at all. The lines are therefore corrected
    with EXAMPLES: addresses of every route, asked of the route table, until
    the lines say the same; a Disallow that still takes a public page's example
    is dropped with a note. Do not replace that by rules for single cases:
    routes overlap in more ways than one thinks of, and the test with made-up
    route enums finds them.
  THE ORDER of the lines is the order in which they count (the longest first,
    Allow before Disallow), so a crawler that takes the first line that fits
    decides as one that follows RFC 9309.

THE TESTS. FrontendBuilder.Tests/SiteFiles: RobotsRulesTests.cs asks what the
lines DO, with a reader of its own (Helpers/RobotsReader.cs, RFC 9309 and the
first-line reading), also for many made-up route enums against the route
table's own answers; SitemapWriterTests.cs (the protocol's real limits, one
below, at and one above); SiteFilesStepTests.cs (every kind of build after
every other one, clashes, removal, what is said); and the opt-in dx build
class.


THE PRERENDERED PAGES: THE MECHANISM
====================================
(consumer view: AGENT-README.txt, PRERENDERED PAGES; how the browser takes a
page over: THE ATTACH: THE MECHANISM)

A release build with PreRender on for an application draws each of its public
pages on the build machine and writes it as a document the backend sends for the
page's address. How a page is drawn and what may be published is the shared
crate's (Rust/codebrix-webplatform/src/prerender/renderer; its module comment is
the contract); where a document goes is Core's PreRenderedPages; which pages, the
list of THE PAGES OF THE SITE. PreRendering/PreRenderStep joins them.

  EVERYTHING THAT CAN STOP A BUILD COMES BEFORE frontend-built/ IS TOUCHED.
    PrepareAsync draws all pages, from the index.html in dx's output (the same
    file), into a folder of its own below the frontend's target/
    (prerendered-pages-<process id>-<guid>, removed at the end). Write, after
    BuiltFrontendWriter, only moves the documents into their places, writes the
    list, and compresses with OutputCompressor (removeStaleCopies off: its list
    is not all of the application's files).
  THE BROWSER'S BUILD gets --features codebrix-webplatform/prerender. Only a
    prerendered application gets it, and only in a release build into a backend
    folder: every other build passes dx the same arguments as without the
    setting.
  THE SECOND COMPILE (NativeFrontend) comes after dx's build of every
    application, because dx's Tailwind writes the stylesheet that the assets'
    names are made from, and because dx leaves the Cargo.lock complete, so that
    --locked holds. It uses a cargo profile of its own, given with --config, in
    the frontend's own target/ folder (codebrix-prerender/): an unchanged
    frontend is not compiled again. DIOXUS_ASSET_ROOT is set when it is
    COMPILED, for an application below a name. cargo's messages are read as
    JSON; warnings that dx's build gave too are not said twice. dx writes the
    assets' addresses into a COPY of the program (`dx tools assets`): cargo must
    find its own as it left it.
  DOES IT START THROUGH THE PLATFORM? The program is run once without a page.
    The shared crate's launch answers with exit code 2 and what the program is;
    dioxus::launch, or a main that needs a browser, does anything else. That is
    how the build can say which line to write before any page is drawn.
  THE BACKEND (PreRenderBackend) is started once for all applications, as
    `dotnet exec <backend>.dll`, or by its own program when it brings its own
    .NET. It is the assembly that was just asked for the pages, in the same
    current directory (so the same content root), with the environment of the
    build program and PlatformFrontendOptions.BackendEnvironmentVariables. The
    variable CODEBRIX_WEBPLATFORM_PRERENDERING (Core's
    PreRenderingStart.AddressVariable) tells it what it is started for and
    carries its address: 127.0.0.1 and a port that was free a moment before.
    Another process can take the port in between, so another one is tried when
    the backend's output names .NET's AddressInUseException.
  THE BACKEND'S SIDE (Backend's Internal/PreRenderingRun, added by
    AddPlatformBackend when the variable is set). Just before the server starts it
    puts the build's address in the place of all others - UseUrls, Run(url),
    app.Urls, Kestrel's own end points and settings - so the build finds it and
    nobody else does. It answers PreRenderingStart.ReadyPath with its process id
    before anything of the backend sees the request: the build waits for that,
    and compares the id with the process it started. Every request counts as
    https, or UseHttpsRedirection would send the pages away. UsePlatformBackend
    does not look at frontend-built/ then: a manifest an older build left could
    keep the backend from starting, and so the build that replaces it from
    working; nothing a page is drawn from may come from an earlier build either.
    For the same reason a page cannot get a file of its own built site through
    the client while it is drawn. The offline file is not looked at: it is about
    visitors.
  IT NEVER OUTLIVES THE BUILD. Disposing PreRenderBackend, in every way the step
    can end, kills it with its child processes. When the build program itself is
    killed, nothing disposes anything; so the build holds the backend's standard
    input open, and PreRenderingRun ends the backend when it closes. That watch
    begins with AddPlatformBackend: a backend that hangs before that call and
    whose build is killed is the one case that stays.
  ONE PROCESS FOR EACH PAGE, PreRenderPagesAtOnce of them at the same time.
    The results keep the order of the list of pages.
  WHAT STOPS THE BUILD AND WHAT DOES NOT. A page that is `skipped` never does.
    Whatever is the same for every page does: the outcome `failed`, a frontend
    that does not compile or start, a backend that does not come up, ends, or no
    longer answers when requests have failed. A site without the pages the
    developer switched on looks right to a person, so such a build must not
    succeed. A program that ends without a report has shown before that it
    starts, so that costs its page only (code `ended`: a component that draws
    itself without an end uses up the stack). When every page is skipped for one
    common reason the build succeeds and says what that most likely means.
  REMOVAL. A full build empties frontend-built/, and a build of one application
    its place, documents and all. Write then removes the documents of every
    OTHER application that is not prerendered in this kind of build: those whose
    setting went off, and all of them in a debug build.

THE TESTS. FrontendBuilder.Tests/PreRendering: PreRenderStepTests.cs (the order,
the stops, the pages at once, the report, removal; cargo, dx, the program and
the backend are stand-ins, PreRenderTools), PreRenderBackendTests.cs (the sample
site's backend, really started: ready, ends, hangs, cancelled, another address in
its code), CargoMessagesTests.cs, PageOutcomeTests.cs;
PlatformFrontendPreRenderTests.cs (what is refused before dx);
Backend.Tests/PlatformBackendStartTests.cs; and the opt-in dx build class. That a
backend ends when its build program is killed is tried by hand: kill the build
while the sample backend hangs (SAMPLE_SITE=hangs in
BackendEnvironmentVariables), and look for its process ten seconds later.


THE BACKEND'S PART: PRERENDERED PAGES AND THE 404
=================================================
(consumer view: AGENT-README.txt, BACKEND: HOW THE FRONTEND APPLICATIONS ARE
SERVED, and PRERENDERED PAGES, THE 404)

  ONLY WITH A ROUTE TABLE. FrontendServing.ServePages takes the place of an
    application's fallback when the manifest has its table; without one the
    fallback is ServeIndex, index.html and 200 for every address.
  WHICH DOCUMENT. Internal/ApplicationPages decides from the address alone: the
    table says whether it is a page that may be prerendered, Core's
    PreRenderedPages.GetFile names the document, and THE FILE BEING THERE
    decides. Nothing of the documents is in the manifest, so a half-updated
    folder is harmless, and a document left over from a page that is now
    signed-in, switched off or gone is never sent.
  THE NAME of a document is a hash of the percent-decoded address, because an
    address cannot be a path: letter case, reserved names, long names, "?" and
    ":", a page whose address is another page's folder. The documents are in
    each application's own folder, so they are replaced with the index.html they
    were made from. Changing the name needs no format number: a backend that
    finds no document answers with index.html. A test holds two names.
  THE ADDRESS IS ENCODED AGAIN, segment by segment, before it is matched.
    Request.Path is decoded, but for an encoded slash and bytes that are no
    UTF-8; PathString.ToUriComponent would leave "%41" in it as it is, which
    would then be decoded twice. An address that cannot be told from another
    one has no document (PreRenderedPages.DescribeAddressProblem).
  THE SAME PIPELINE. Documents go through UseFiles like index.html (compressed
    copies, ETag, ranges, Cache-Control), with a provider made to show them
    (FrontendFileProvider.WithPreRenderedPages); the provider of ordinary
    requests hides the folder under every spelling. ReadableFileProvider makes a
    missing, empty or unreadable file "not found", so index.html follows.
  THE 404 is an address no route takes, or only a route with TakesEveryAddress
    while TreatCatchAllRouteAsNotFound is on. The status is set BEFORE the
    static files run, which leave a status that is not 200 alone, and the
    conditional and range headers are taken off the request first (RFC 9110,
    13.2.1): a browser that has the body cached would otherwise get an empty
    answer.
  WebRootWins with an index.html in wwwroot/ switches the documents of the root
    application off: the developer's page takes the place of the one they were
    made from.

THE TESTS. Backend.Tests/Serving/PreRenderedPagesTests.cs, NotFoundStatusTests.cs
and PageAddressesOnKestrelTests.cs (percent-encoded addresses on a real server);
Internal/ReadableFileProviderTests.cs; Core.Tests/PreRendering.


THE ATTACH: THE MECHANISM
=========================
(consumer view: AGENT-README.txt, PRERENDERED PAGES, BEFORE THE ATTACH and IN THE
BROWSER)

How the application takes a prerendered page over in the browser. Two pieces of
code do it, and a third is waited on:

  dioxus-web, patched    the cargo feature `attach` (src/attach/): runs the
                         application with every change to the page skipped until
                         it comes to rest, compares, binds its nodes to the
                         elements that are there - or draws the page afresh in
                         place. Vendored; Rust/vendoring/dioxus-web/
                         PATCH-NOTES.txt has each patch and why Dioxus's own
                         hydration does not fit.
  wasm-splitter, patched counts the pieces of the application that are being
                         loaded, and works outside a browser.
  the shared crate       src/prerender (its module comment has the overview):
                         what the two sides know of each other and of the
                         platform.

  THE INTERFACE between dioxus-web and the shared crate is one value,
    dioxus_web::attach::Hooks, set by prerender/start.rs during the first draw
    (the set-up call):
      waiting      whether a request or a piece of the application's code is
                   under way (requests_in_flight, wasm_splitter::loads_under_way)
      check_page   whether the page the application drew is the one the mark
                   was written for (page_code::check)
      done         the application is live: the page's answers are forgotten, the
                   types crate's attach::end() wakes whoever waits, title and
                   classes are set, whoever was told "not known" is asked again,
                   and after an attach (not after a page drawn afresh) pictures
                   that are complete are sent their event again, in a task of
                   its own
    dioxus-web treats the mark as an opaque text; the shared crate never touches
    a node.
  THE COURSE of an attach (src/attach/start.rs)
     1. SETTLE (settle.rs). The application is drawn, and goes on drawing, with
        every change to the page skipped, until it is at rest or a limit ends it
        (THE LIMITS, below).
     2. THE ACCOUNT OF THE NUMBERS (drawn.rs) is kept meanwhile. Each skipped
        change that creates, numbers, moves, replaces or removes a node is
        carried out on nodes without content, so that it is known which node
        each number was given to last (A NUMBER THAT TWO NODES HAVE, below).
     3. WALK (Places::of in bind.rs). The application's tree is gone through in
        the order in which the HTML numbers its nodes: the place, the number and
        the kind of each. When a part is not there at all, the application is
        stopped, with the error.
     4. CHECK (check.rs). `check_page` and the count of the marks in the page say
        whether it is the page the application has drawn.
     5. REDRAW (redraw.rs), only when it is not: the application's own page is
        put in its place, numbered in the same way, and the warning written.
     6. BIND (Places::bind). The same for both: the numbers are handed to the
        interpreter's `hydrate`, those that two nodes have are settled by the
        account, and the fields of forms are filled. The account is dropped.
     7. THE MARK is taken off the root element, and `done` is called.
     8. The contents and styles that are set again, and the mounted events, are
        carried out.
    Nothing is awaited between the walk and the last step, so nobody outside sees
    a page in between.
  THE WINDOW IS NOT SCROLLED while the application is being attached
    (src/history.rs). When it starts, the router puts an address with a hash or
    a query the route does not declare into the route's own form, and a change
    of the address scrolls to the top; but the visitor is reading already.
  THE MARK, data-attach="<nodes>:<code>" on the root element (page_code.rs): how
    many nodes the application binds, and a code over everything that is in the
    page. Where a component or a list begins stays out of it, because the
    browser's application has a component around a lazily loaded piece that the
    build machine's has not.
  THREE THINGS NUMBER THE NODES OF A PAGE ALIKE, or nothing binds: dioxus-ssr,
    which writes the numbers into the HTML; dioxus-web's src/attach/bind.rs; and
    page_code.rs, which counts them. The shared crate's tests compare the first
    with the last; the second is proved by an attached page in a browser.
  A NUMBER THAT TWO NODES HAVE (dioxus-core's patches and dioxus-web's patch
    0010; their PATCH-NOTES.txt).
    THE DEFECT is upstream's, in dioxus-core, and is met by every application,
    prerendered or not, built with crates.io's release. When a
    SuspenseBoundary that has been shown goes behind its fallback again,
    dioxus-core gives the numbers of its nodes back and leaves them written where
    it keeps them; when something behind the fallback then changes, it gives them
    back a second time, though they may be somebody else's by now. So one number
    can go to two nodes that are both on the page. And for what is under a
    boundary INSIDE the one that is behind its fallback it goes on writing
    changes, for nodes that are not on the page.
    IN AN ORDINARY DRAW the interpreter's table keeps the node that got the
    number last, and a change meant for the other one reaches that node: an old
    text, or an exception that leaves the application dead in that tab. An order
    that leads there is the backend's answers before a lazily loaded piece, and
    a prerendered page always has it, for its answers are in it.
    THE CURE IS IN THE PLATFORM'S OWN dioxus-core (Rust/vendoring/dioxus-core),
    and is still to be reported upstream. It needs both halves, a patch each: a
    number that has been given back is forgotten where it was written, and
    nothing is written to the page for what is behind the fallback of any
    boundary, the next one or one further out. The first half alone makes it
    worse: the changes of the second kind then carry numbers of no node, and one
    of them is 0, the application's root element.
    THE NET UNDER THE ATTACH, dioxus-web's patch 0010, for a dioxus-core that
    has the defect. Bound in the order of the page, such a number would
    often go to the wrong one of the two, for example to the comment of an empty
    place, and the first attribute set on it would end the application. The
    account of the numbers says which node an ordinary draw would have left it
    with, and that one is bound. The numbers of nodes that are not on the page get
    an empty node each while something is suspended, because an ordinary draw's
    table has an entry there too. The attach ends with the same table as an
    ordinary draw: as good as one, and no better. With the patched dioxus-core it
    finds nothing to settle.
    THE TESTS, in the shared crate, let the parts of an application arrive in
    every combination of a few steps. page_ids_tests.rs is dioxus-core's: no two
    nodes have one number, and no change is aimed at the root element or at no
    node. It fails on crates.io's dioxus-core; when it passes on a new one
    without the patches, they can go, and 0010 with them.
    attach_numbers_tests.rs is 0010's.
  attached() IS IN THE TYPES CRATE (types/src/attach.rs), so that an add-in can
    wait without the browser-bound crate. begin() without end() is what makes it
    wait for ever on the build machine: the renderer never ends what it begins.
    There is no cfg for it; with one, an add-in's host tests would hang.
  THE LIMITS of coming to rest are constants of settle.rs, and the renderer has
    the same rule with the build's own limit (renderer/draw.rs): both stop at
    the same page. An application that KEEPS DRAWING is given up at its limit,
    and the check decides. One that is STILL WAITING at the limit, for an answer
    or for a piece of its code, is not: it is attached if its page is already
    the one that arrived; otherwise nothing is attached and NOTHING IS DRAWN
    AFRESH. Its own page is unfinished, and would take away the one the visitor
    is reading, on a slow connection only to bring it back a little later. The
    console has one warning, the page stays as it arrived with its ordinary
    links, and the application goes on coming to rest until what it waits for is
    there. The price: with a piece that is lost for good, buttons do nothing
    until the visitor opens the next page. A lost piece cannot be told from a
    slow one, because the splitter's JavaScript does not report it.
  THE FIELDS OF FORMS: renderer/form_fields.rs AND fill_fields IN bind.rs ARE A
    PAIR; change one with the other. Dioxus writes a field's content under names
    no browser knows (`value` on a select or textarea, initial_value,
    initial_checked, initial_selected). The renderer writes HTML's words beside
    them, so a field shows its content before the application is there;
    fill_fields writes the same at the binding, which a page drawn afresh needs.
    So both end as the same page. What the application HOLDS of a field (a
    value, checked or selected that can change) is set once more at the binding:
    what a visitor did before the attach is not played back to the application,
    and without this the field would show one content while the application goes
    on with another. A field with only an initial_value keeps what was typed.
  THE ANSWERS A PAGE CARRIES. What a page was drawn from is written into it as
    skeletons that point at the page's own text (block.rs has the format), so
    the text is delivered once. The writer sorts them by address, or two builds
    would differ. Before a document is written the renderer reads it back and
    proves that every answer returns byte for byte (renderer/proof.rs) with the
    browser's own reader; only how a text is FOUND differs (page_text.rs in the
    DOM, page_html.rs on the build machine), and that is the one thing the proof
    cannot see.

WHAT A DIOXUS UPGRADE HAS TO LOOK AT, besides replaying the patches
(Rust/vendoring/dioxus-core, dioxus-web and wasm-splitter; PLATFORM CRATES
PATCHED BY HAND has the commands) and moving dioxus-ssr with the rest:
  - the exact versions of dioxus-web, wasm-splitter, dioxus-ssr, dioxus-history
    and dioxus-document in the shared crate's Cargo.toml;
  - how dioxus-ssr numbers nodes and writes its marks and escapes (page_code.rs,
    page_html.rs, page_text.rs, html.rs), and Dioxus's names for the content of
    a form's field (form_fields.rs, fill_fields);
  - whether dioxus-core without its patches still gives one number to two nodes
    (page_ids_tests.rs; A NUMBER THAT TWO NODES HAVE), and that the account of the numbers
    (dioxus-web's src/attach/drawn.rs) still does what the interpreter does;
  - ReactiveContext and Subscribers (gate.rs), the Document trait (document.rs),
    ErrorContext and the scope tree (renderer/checks.rs), the placeholder text of
    an asset without an address (renderer/mod.rs);
  - dioxus-router-macro's reading and ordering of routes (macros/;
    Rust/vendoring/dioxus/UPGRADE-README.txt), and how the router's history takes
    an application's name off an address (dioxus-web's history.rs), which the
    backend's 404 follows;
  - in dx: `dx tools assets`, the profile name in the path of cargo's output
    (CompiledRouteTable.GetPath), DIOXUS_ASSET_ROOT, and that a split bundle
    still loses the route table's section;
  - then the shared crate's tests, the opt-in dx build class, and pages in a
    browser.

THE TESTS. In the shared crate: src/prerender/tests.rs (both sides, an attach
played by hand), renderer/tests.rs (every reason a page is not published, with a
program for each page), renderer/form_fields.rs, attach_numbers_tests.rs (which
node keeps a number that two have: dioxus-web's src/attach/drawn.rs against a
model of the page, over many timings), page_ids_tests.rs (dioxus-core's patches,
in the same way), and the last sections of the tests in api/client.rs and
signalr/tests.rs (what waits, what the page answers).
start.rs, page_text.rs and pictures.rs compile for the browser only and are
proved there; so is the rest of dioxus-web's part, src/attach/ and the change in
src/history.rs. NO TEST OF THIS REPOSITORY RUNS THEM: after a change there, do
what WHAT IS TESTED WHERE says is done by hand, on pages with a form, with
pictures, opened at a part (#...), and with a piece of a split application held
back for longer than the limit.


COMPRESSION: THE MECHANISM
==========================
(consumer view: AGENT-README.txt, COMPRESSION)

THE COPIES AT BUILD TIME. PlatformFrontend.BuildAsync, after
Applications/BuiltFrontendWriter.Write (a full build) or WriteOne (one
application) has filled frontend-built/, calls
Internal/OutputCompressor.Compress once per application built with the
application's folder in frontend-built/ and the list of the files dx built
(enumerated from dx's output folder). The extension set is
PlatformFrontendOptions.CompressibleExtensions, checked first by
OutputCompressor.RequireExtensions (one extension with its dot; .br / .gz
refused), and the compression is the option's value, or BrotliAndGzip for
Release and None for Debug when it is unset. A .gitignore is never
compressed. For each file whose extension is in the set it compresses the
bytes in memory -
BrotliEncoder.TryCompress at quality 11, window 24; GZipStream at
CompressionLevel.SmallestSize with the header's OS byte set to 255 so that
the bytes do not depend on the machine - and writes <name>.br / <name>.gz
only when the copy is smaller; a copy that is not asked for or not smaller
is deleted (that is how dx's own pre_compress copies are replaced). The files
are done in parallel (Parallel.For); the result is sorted by path, so it does
not depend on the order. Afterwards, in every folder that holds a file of
the list, a .br / .gz that is not in the list and whose file is missing is
deleted (stale). A .br / .gz in the list with no file beside it is an
application's own file and is left alone. PlatformFrontend.WriteBuiltFile
compresses one additional file of the build program's the same way
(PlatformFrontendBuiltFileTests.cs), SiteFiles/SiteFilesStep robots.txt and the
sitemap, and PreRendering/PreRenderStep the documents of the prerendered pages;
none of them looks for stale copies, because their list is not all of the
folder's files. ServeAsync never calls it. Only
System.IO.Compression is used.

THE COPIES AT RUN TIME. Internal/ManifestHidingFileProvider is the
built-site provider (frontend-built/): it hides the manifest, the folder's
.gitignore, the prerendered pages (Core's PreRenderedPages.IsInFolder) and a
copy BY NAME (IsCopyAddress: the last segment, with the same Windows
spellings as for the manifest, ends in .br / .gz and the address without the
suffix is a file) and in directory listings; GetCopy reads a copy from the inner
provider. Internal/FrontendFileProvider combines it with wwwroot/ by
FilePrecedence; only the built side has copies. Internal/
PrecompressedFileMiddleware runs just before
UseStaticFiles, in the main pipeline and in each fallback branch
(FrontendServing.UseFiles), only when ServePrecompressedFiles is on. For a
GET / HEAD with no endpoint delegate, a known content type and a built
file that is the one served at the address (GetServedBuiltFile), it
appends Vary: Accept-Encoding when a copy exists, hands a Range request on
to the static files (the file itself), and otherwise asks
ContentCodings.Choose; when a coding wins it answers itself: 200 with
Content-Encoding, the file's content type, the file's Cache-Control
(FrontendServing.CacheControlFor), the copy's length, Last-Modified
(whole seconds) and ETag (the static files' formula on the copy's time and
length, so it differs from the file's), the conditional headers in RFC 9110's
order (Precondition: 412 / 304), HEAD without a body, the body by
SendFileAsync. The manifest stays unchanged; nothing is cached, so each such
request costs two file lookups more.

THE ANSWERS AS THEY ARE SENT. With CompressResponses not None,
UsePlatformBackend puts ASP.NET Core's ResponseCompressionMiddleware FIRST in
its part of the pipeline (so the status-code pages, the marker and Origin
refusals are inside it), constructed directly with
Internal/PlatformResponseCompressionProvider - not registered in the
services, so an application's own AddResponseCompression is untouched. The
provider chooses the coding with ContentCodings (the same reading as for the
copies; Brotli and gzip at CompressionLevel.Fastest) and refuses: an answer
marked as a served file (FrontendServing.FrontendFileItem, set by the
static files' OnPrepareResponse, by the precompressed answer and by the
offline page); anything
below /api/hubs or with HubMetadata; an answer IsCompressedAnswer does not
take for the mode. That decision reads the matched endpoint's metadata per
request: an answer of an action carrying Core's WireFileAttribute is taken
when its type matches CompressedFileTypes (Internal/MediaTypePatterns) or is
JSON (text/event-stream never), unless the attribute's CanSeek is true
(such an answer is never taken, whole file or part); the JSON answers of
any other action only with FileAnswersAndJson; nothing else. It then
defers to the framework's
ResponseCompressionProvider (EnableForHttps, MimeTypes "*/*") for the HTTPS
opt-out feature,
Content-Range and an existing Content-Encoding.

THE TESTS. FrontendBuilder.Tests/Internal/OutputCompressorTests.cs (made-up
sites: which files, the four values, smaller-only, determinism, stale and dx
copies, the numbers, the extension set) and PlatformFrontendCompressionTests.cs
(the Release / Debug default; BuildAsync refuses a bad value or extension;
ServeAsync does not read it). Backend.Tests:
Serving/PrecompressedFilesTests.cs and PrecompressedFilesSwitchedOffTests.cs
(negotiation, headers, 304 / 412, HEAD, Range, the fallback index, copies
not addressable), Plumbing/ResponseCompressionTests.cs (off by default, the
two modes, the exclusions, a hub connecting over a WebSocket),
Internal/ContentCodingsTests.cs, PlatformResponseCompressionProviderTests.cs
and the copy cases in ManifestHidingFileProviderTests.cs. The fixture
backend's FilesController holds the file answers, with and without
[WireFile], and with CanSeek. In a browser:
the ApplicationSplitter sample (its maintainer file).


FILES WHOSE PARTS MAY BE REQUESTED: THE MECHANISM
=================================================
(consumer view: AGENT-README.txt, FILES WHOSE PARTS MAY BE REQUESTED)

AddPlatformBackend adds Internal/SeekableFileResultFilter to MvcOptions.Filters
in a PostConfigure (once, like the rest of its registration, and whatever the
order of AddControllers). It is an IAsyncAlwaysRunResultFilter with Order
int.MaxValue, so it runs for every result, last, and sees the result that is
executed. When the result is a FileResult and the action's EndpointMetadata
carries a WireFileAttribute with CanSeek, it sets EnableRangeProcessing; the
range answers themselves (Accept-Ranges, 206, Content-Range, the last-N and
open-ended forms, If-Range against the result's EntityTag / LastModified)
are ASP.NET Core's own FileResultExecutorBase. One correction after the
result has executed: the framework refuses an unsatisfiable range with a
bodiless 416 that still carries the file's Content-Type (and a
Content-Length of 0), which UseStatusCodePages leaves alone; the filter
clears both while the answer has not started, so ApiStatusCodePages gives it
the standard body (ApiProblems.ForStatus(416)). The Content-Range
(bytes */<size>) stays. PlatformResponseCompressionProvider never compresses
an answer of a CanSeek action (see above). The mapper reads CanSeek as a
named argument (ControllerReader.ReadResponse) into RestEndpoint.CanSeek;
ViewBuilder fills FunctionView's Stream*, Range* and StreamFrom* fields, and
Templates/api.sbn writes <name>_stream for every file endpoint and
<name>_range / <name>_stream_from for a CanSeek one, calling
client::send_stream / send_range / send_stream_from. The client's types are
written THROUGH THE MODULE (client::ByteStream, client::ByteRange,
client::FilePart) and never imported by name: an explicit import would
shadow the glob import of the models (`use super::models::*`), so a contract
type of the same name would mean the client's type and the generated code
would not compile. api.rs imports `client::{self, Auth, Method}`, as it did
before the file functions existed. SampleBackend carries contract types
named FilePart, ByteRange and ByteStream, used in the same controller as a
CanSeek action, to keep it so (RustClientGeneratorTests checks the text, the
by-hand check below compiles it).

THE TESTS. Backend.Tests/Plumbing/SeekableFileTests.cs over the fixture's
FilesController (bytes with an ETag, a seekable stream, a file on disk, a
CanSeek action of a compressed type): every range form, the size of the
whole file, 416 with the problem body, a non-CanSeek action ignoring Range,
If-Range with an ETag and with Last-Modified, never compressed;
PlatformBackendServiceCollectionExtensionsTests.cs the filter's
registration; PlatformResponseCompressionProviderTests.cs the CanSeek
refusal. BackendMapper.Tests: the CanSeek actions of SampleBackend
(BackendMapperTests, RustClientGeneratorTests, which check the generated
text) and the reserved-name clashes of BrokenBackend. The generated Rust is
compiled only inside a materialized application, against the shared crate's
client functions.

PROVED BY HAND, when the template's file functions, ViewBuilder's file
fields or the client's file functions change (the SoundAndPicture sample
uses only the common cases), in
a scratch folder OUTSIDE the repository, made like the samples and built on
packages of ONE Release build consumed from a local folder feed:
  1. THE GENERATED CODE COMPILES. Materialize a frontend from the compiled
     BackendMapper.Tests.SampleBackend (BackendAssemblyPath; it has plain
     and CanSeek [WireFile] actions, one whose query value is named offset,
     so the extra argument becomes offset_2, and the contract types
     FilePart, ByteRange and ByteStream, named like the client's file types
     and used by actions of the same controller). Call file_parts and
     measure (the contract types) beside the file functions, so that both
     meanings of each name are compiled in one module. Its frontend crate
     names the shared crate, declares `mod generated;` and supplies the
     crate::money
     module the fixture's [WireType] names (Money and money::as_text, serde
     with). Call each file function once; then `cargo check --offline
     --target wasm32-unknown-unknown` and `cargo check --offline` (host):
     no error, no warning.
  2. THE FILE FUNCTIONS WORK IN A BROWSER. A backend with one plain
     [WireFile] action and one [WireFile(CanSeek = true)] action answering a
     few hundred KB of known bytes with an ETag (and one that sends them
     slowly from a seekable stream, so that the body arrives in several
     pieces), and a middleware that records each file request's Range,
     Cache-Control and Pragma headers for a JSON action; a Dioxus page
     (Rust only) that on load calls <name>_bytes, <name>_stream,
     <name>_range (From, Span, Last, a Span past the end, From the end:
     416, also told by is_range_not_satisfiable), <name>_stream_from,
     client::send_range / send_stream_from on the plain action
     (is_range_not_supported), a Span of no bytes (NotSent), an EMPTY
     CanSeek file (the backend answers 416 bytes */0: From 0, Last and
     _stream_from(0) give no bytes, a Span further on stays 416) and an
     action that always answers 401, called through client::send_bytes and
     send_stream as a route that needs sign-in (Unauthorized, and the next
     request is answered); checks every byte, start, total_size and etag,
     compares the recorded headers (Chrome writes Cache-Control: max-age=0
     for "no-cache" and Cache-Control: no-cache with Pragma: no-cache for
     "no-store"), and
     logs one PASS / FAIL line per check to the console and its summary
     into document.title. Run it in headless Chrome with a temporary
     profile and --remote-debugging-port, read the console lines from
     --enable-logging=stderr and the title from /json/list. (--dump-dom with
     --virtual-time-budget dumps the page before a slowly arriving body
     ends, and --timeout does not apply to --dump-dom.)


FILE SOURCES: THE MECHANISM
===========================
(consumer view: AGENT-README.txt, FILE SOURCES)

THE RULE OF THE ARRANGEMENT (the repository owner's): the core libraries
know the file-source INTERFACE only. Nothing in Core, the Backend package,
BackendMapper or the templates names an add-in or a particular source; a
source type comes from the backend's own code or from any assembly it
references, named on ONE line, [assembly: WireFileSource(typeof(T), access)],
which is also the registration.

  - CORE (no web dependency): IFileSource (ListFiles, FindFile with a default
    body, OpenReadAsync giving a readable, seekable stream of the listed
    length), FileSourceFile (checks name, content type, length and a strong
    ETag when made), WireFileSourceAttribute (on the assembly, AllowMultiple;
    the fixed PathPrefix /api/file-sources; the name rules, the name made from
    the type's name, the type rules over metadata), FileSourceAccess,
    RegisteredFileSource and FileSourceRegistry. FromAssembly reads the lines
    with ordinary reflection, checks each with the same Core rules the mapper
    uses, and makes one instance per line with Activator.CreateInstance; every
    problem is collected into ONE InvalidOperationException.
  - BACKEND: AddPlatformBackend registers FileSourceRegistry as a singleton
    whose factory (Internal/FileSourceRegistryFactory) reads the lines of
    PlatformBackendOptions.BackendAssembly, otherwise of the assembly the
    host's application name names - the request marker's assembly. An
    application name that cannot be loaded gives an EMPTY registry (no line
    can be on an assembly that is not there), so a backend without lines is
    exactly as before. UsePlatformBackend asks for the service before it
    touches the pipeline (a bad line fails the start-up), checks
    ExcludedFileSources, and maps, after the frontend fallbacks and before
    the unknown-API answer, two endpoints per served source with
    MapMethods(GET, HEAD) - <path> (the list) and <path>/{**path} (a file) -
    with AllowAnonymous or RequireAuthorization(policy), and
    Internal/FileSourceEndpoint as metadata. A file is answered with
    TypedResults.File(stream, type, lastModified, entityTag,
    enableRangeProcessing: true) - the framework's own preconditions and
    ranges - after the stream is checked (readable, seekable, the listed
    length; moved to its start); HEAD swaps the response body for Stream.Null
    while the result runs, so the headers are a GET's; an unsatisfiable range's
    Content-Type and Content-Length are cleared afterwards, as
    SeekableFileResultFilter does, so the status-code pages give it the
    standard body. COMPRESSION (asked for by the coordinator of the 2026-11-28
    work, for large SVG art): Internal/FileSourceCompression is the ONE rule
    both sides apply - a GET without a Range header, of a type
    PlatformResponseCompressionProvider.IsCompressedAnswer takes for a
    [WireFile] answer, from a client ContentCodings accepts. FileAsync, before
    the result runs, adds Vary: Accept-Encoding for a compressible type and,
    when the rule says the answer will be compressed, passes the file's tag
    as a WEAK EntityTagHeaderValue and enableRangeProcessing: false (no
    Accept-Ranges; the request has no Range anyway); the framework's
    preconditions then compare If-None-Match weakly (304 with the weak tag)
    and If-Range strongly (never matches the weak tag: the whole file).
    PlatformResponseCompressionProvider, for an endpoint carrying
    FileSourceEndpoint, compresses only a 200 the same rule takes (then the
    framework's own checks). HEAD is never compressed (its body is swapped
    for Stream.Null, outside the compression body). The list follows the rule
    as JSON.
  - BACKENDMAPPER: Reading/FileSourceReader reads the lines as attribute DATA
    from the MetadataLoadContext. The typeof argument resolves through the
    context's resolver, so the source type's assembly must be beside the
    backend (or in ReferencePaths); a type that cannot be resolved is a
    MappingProblem, not an exception. The Core rules are applied to the
    metadata-only type. Sources that need sign-in count for the sign-in
    rules (SignInSeen). When any source is declared, an endpoint routed below
    the prefix is a problem. BackendMap.FileSources holds FileSourceMap
    entries ordered by name.
  - THE GENERATOR: ViewBuilder.BuildFileSource (module name: the source name
    with '-' made '_', through WireNames.RustIdentifier - a keyword is raw),
    Templates/file_sources.sbn, written as file_sources.rs and declared in
    mod.sbn only when there are sources. It imports from the shared crate
    only client::{self, Auth, Method}, ApiResult and query::encode (the
    client's types through the module, as api.rs does), and never the models,
    so a contract type's name cannot collide with FileSourceEntry. The
    reserved source names (Core) are the module names that would clash with
    what the file imports or with Rust's own paths.

THE TESTS. Core.Tests/FileSources (FileSourceFile, the registry from the test
assembly's own lines and from declarations, every refusal) and
Mapping/WireFileSourceAttributeTests.cs (the made names, the name rules).
Backend.Tests/Serving/FileSourcesTests.cs over Backend.Tests.SampleBackend,
whose WireDeclarations.cs declares the stand-in add-in's source three times
(open; "members", signed in; "staff", a policy) and FaultyFileSource of its
own (every way to break the stream contract): the list, every file answer,
encoded names, ranges, 416, 304 / 412, If-Range, HEAD, 404s, 401 / 403,
500s with the log, the compression (whole files of compressible types with
a weak tag and Vary, an Ogg file and range, HEAD and error answers as they
are, 304 with the weak tag, If-Range never matching it; and
Internal/FileSourceCompressionTests.cs the rule), the log lines, the registry service,
ServeFileSources off, ExcludedFileSources, an unknown exclusion and a bad
line stopping the start-up (a bad line on an assembly made with
AssemblyBuilder in the test, so no fixture carries it), and a backend
without lines. BackendMapper.Tests: SampleBackend declares the add-in's
source and one of its own named "type" (a raw module); BrokenBackend
(BrokenFileSources.cs) every refused line and an action below the prefix;
a copy of SampleBackend without the add-in's assembly beside it (the type
cannot be read) and with it in ReferencePaths; RustClientGeneratorTests the
generated text.

PROVED BY HAND (2026-11-28, and again when file_sources.sbn, ViewBuilder's
file-source view or the shared client's file functions change): the code
generated from BackendMapper.Tests.SampleBackend, with a crate::money module,
compiled in a scratch crate OUTSIDE the repository that names a copy of the
shared crate by path and the platform's vendored crates (offline), calling
every file-source function once: `cargo check --offline --target
wasm32-unknown-unknown` with no error and no warning, and host `cargo test`
of the address encoding (each segment on its own) and of FileSourceEntry
reading the list JSON the backend writes. NOT proved by hand yet: the
generated functions against a running backend in a browser.


PACKAGING AND PUBLISHING
========================
GeneratePackageOnBuild is true in every library, so every build emits fresh
.nupkg files under src/<project>/bin/<Configuration>/.

Versioning is the CodeBrix date-stamped scheme, computed in each csproj from
System.DateTime.UtcNow as 1.<years-since-base>.<day-of-year>.<minute-of-day>.
It is monotonically increasing but is NOT SemVer. Two builds inside the same
UTC minute produce the SAME version - never publish two packages from one
minute. Do not replace the version block with a literal <Version>.

SHIP THE FAMILY TOGETHER. Backend and BackendMapper reference Core, and
FrontendBuilder references Core and BackendMapper, as projects; when packed,
those become package dependencies on the versions of the same build. Publish
ALL the packages from ONE build of the solution, so they match: the backend's
manifest reader (Backend) reads what the frontend build (FrontendBuilder)
writes, a frontend's shared crate and crates (from
FrontendBuilder) are the ones the generated code (from BackendMapper) was
written against, and the host-tools packages' dx and wasm-bindgen match the
platform's crates. Check that the .nupkg files carry the same version: a
build that crosses a UTC minute can give them different ones.

BEFORE PUBLISHING, ALL FIVE PLATFORMS' HOST TOOLS MUST BE IN. A host-tools
project whose native_libraries/<rid>/ folder is missing STILL PACKS - with its
small assembly only, silently - and such a package must never be published.
  1. native_libraries/ has all five folders - linux-x64, linux-arm64,
     osx-arm64, osx-x64, win-x64 - each with dx and wasm-bindgen (dx.exe and
     wasm-bindgen.exe for win-x64), the four LICENSE-*.txt and
     THIRD-PARTY-NOTICES-*.txt files, and the two *.provenance.txt records;
     tools/dx-native-tools/BUILD-PROVENANCE.txt lists none as PENDING.
  2. tests/CodeBrix.WebPlatform.FrontendBuilder.HostTools.Tests passed ON
     each platform (they test the platform they run on; elsewhere they are
     skipped).
  3. After the one Release build, every host-tools package holds its
     programs:
         unzip -l src/CodeBrix.WebPlatform.FrontendBuilder.<Platform>/bin/Release/*.nupkg | grep frontend-tools/
     must list dx[.exe] and wasm-bindgen[.exe] for LinuxX64, LinuxArm64,
     MacOSArm64, MacOSX64 and WindowsX64. A package that lists nothing
     there was packed without its programs: do not publish.

What ships inside each nupkg:
    the assembly and its XML documentation
    icon-codebrix-128.png    (PackageIcon)
    README.md                (PackageReadmeFile)
    AGENT-README.txt         (the consumer guide, shared, from the repo root)
    THIRD-PARTY-NOTICES.txt  (the ROOT file - see NOTICES)
  and:
    FrontendBuilder          the shared Rust crate's source, the
                             platform's Cargo.lock, the list of web-sys's
                             released features and the list of the modified
                             crates (in the ASSEMBLY);
                             tools/frontend-crates/platform-crates.zip and
                             THIRD-PARTY-NOTICES-PlatformCrates.txt;
                             tools/frontend-page-list/CodeBrix.WebPlatform
                             .PageList.dll;
                             buildTransitive/<id>.targets
    BackendMapper            the five templates (in the assembly)
    each host-tools package  tools/frontend-tools/<rid>/: dx, wasm-bindgen,
                             LICENSE-Dioxus.txt, LICENSE-WasmBindgen.txt,
                             THIRD-PARTY-NOTICES-Dioxus.txt,
                             THIRD-PARTY-NOTICES-WasmBindgen.txt;
                             buildTransitive/<id>.targets
MAINTAINER-README.txt, EXTRAS-README.txt, README-INDEX.txt, the tests, the
maintainer tool, the tool sources and the whole samples/ folder are repo-only
and are NOT packed.

PACKAGE SIZE. The crates archive is almost all of the FrontendBuilder package,
and a host-tools package is almost all its two programs. The repository
owner's limit is 100 MB per package: look at the sizes after every
re-vendoring and every adopted tool build, and raise it with him before a
package comes near it.

PackageLicenseExpression is Apache-2.0 and PackageRequireLicenseAcceptance is
true. The repository owner publishes.


THE MAINTAINER TOOL: LibraryChecker
===================================
    dotnet run --project libs/CodeBrix.WebPlatform.LibraryChecker
                                                   (every check)
    dotnet run --project libs/CodeBrix.WebPlatform.LibraryChecker -- <check>
    ... -- notices --write                         (regenerate the notices)
    ... -- revendor | revendor-tools               (re-vendor; network)
    ... -- patch-web-sys                           (web-sys by rule; offline)
    ... -- patch-crates                            (the crates patched by hand,
                                                   from archive and patches;
                                                   offline)
    ... -- proof                                   (Node-free proof; Docker)

It finds the repository root by walking up to the folder that holds
CodeBrix.WebPlatform.slnx and tools/licensing/license-allowlist.json (or take
--root). It checks ONLY what the repository holds outside samples/ (see THE
RULES OF THE LIBRARIES, THE LICENCE SCOPE). Run every check before a
commit that touches a vendored tree, a patch, the allowlist or a notices
header; its tests run every check too. The checks, by group:

  no-node    no package.json, node_modules, Node lock file or JavaScript /
             TypeScript source in the files the repository owns outside
             samples/ (the vendored trees, the tool sources, the committed
             programs, the feed and build output are not scanned)
  vendor     the platform's crates (Rust/vendor) hold exactly the crates the
             crate set's Cargo.lock names, every file as cargo wrote it; the
             shared crate's own Cargo.lock names only those crates, at those
             versions; the tools' vendor folder holds exactly what the two
             tools' Cargo.lock files name, untouched; git ignores no file of
             the vendored trees or the tool sources
  patches    each tool source is its crates.io archive plus the numbered
             patches recorded for it, byte for byte (one check per tool);
             and the platform's web-sys is what the release rule makes from
             its crates.io archive, reproduced offline, differs from the
             archive ONLY by removed #[cfg(web_sys_unstable_apis)] lines and
             its checksum file (checked independently of the rule), and its
             two generated records are current; each platform crate with an
             archive in Rust/vendoring is that archive plus its numbered
             patches, byte for byte, with the conditions for changing it met
             (one check per crate; PLATFORM CRATES PATCHED BY HAND); and the
             modified crates are listed, stated in the root notices, and the
             only ones with a change of ours
  licenses   the platform's crates compiled into a platform application (the
             wasm32 build of the crate set) against the strictest tier; all
             of the platform's crates against the vendored tier; each tool's
             vendored tree against the tooling tier and, for each of the five
             platforms, the crates compiled into the distributed program
             against the strictest tier plus the exceptions accepted by name;
             and every vendored crate of both folders audited
  notices    the four generated notices files are what the audits produce:
             THIRD-PARTY-NOTICES-PlatformCrates.txt (Rust/notices),
             THIRD-PARTY-NOTICES-Dioxus.txt, -WasmBindgen.txt and
             -ToolSources.txt (tools/dx-native-tools/notices)

LICENSE TIERS (tools/licensing/license-allowlist.json):
  everywhere          allowed anywhere, including what is compiled into an
                      application and into the distributed programs
  vendoredButNot...   allowed in a vendored crate that is NOT linked into an
                      application
  toolingOnly         allowed only in the tools' tree (not in what the
                      distributed programs link)
  compiledIntoTheDistributedTools
                      the exceptions accepted inside dx and wasm-bindgen: an
                      SPDX exception list, reviewed bundled files, and
                      licences accepted for NAMED crates only (MPL-2.0 for
                      thirteen crates of dx - smartstring, which came back
                      with dx's project templates, is the thirteenth -
                      CDLA-Permissive-2.0 for webpki-roots)
"Linked into" is decided by asking cargo which crates the build links
(`cargo metadata` for the target, without build scripts' and procedural
macros' dependencies), not by guessing. A crate that offers a choice
("A OR B") passes when one choice is allowed; the notices record which was
elected. "A AND B" needs every part allowed.

WHEN THE GATE REJECTS SOMETHING, do not work round it. The options, in order:
  1. switch off the feature that pulls the crate in, so it leaves Cargo.lock;
  2. replace the dependency with code of our own;
  3. patch a tool so that it no longer needs the crate (tools only; see
     PATCHES);
  4. ask the repository owner to approve the licence, or to accept one
     crate's bundled files with a recorded reason (a "bundled license
     override").
ONLY THE REPOSITORY OWNER edits license-allowlist.json.

The bundled-file scan recognises well-known licence texts in files named like
licence files. A text it does not recognise is recorded but not judged, and
source-file headers are not read. It is a net, not a legal review.


VENDORED SNAPSHOTS
==================
Rust/vendor (the platform's crates) and tools/dx-native-tools/sources/vendor
(the tools' crates) are point-in-time snapshots, exactly as crates.io
published them - except the platform's MODIFIED crates, which the maintainer
tool makes, change notices included: web-sys, patched BY RULE (THE PLATFORM
CRATE PATCHED BY RULE: web-sys), and each crate with numbered patch files in
Rust/vendoring/<crate>/ (PLATFORM CRATES PATCHED BY HAND).
They are never edited by hand:
  - `cargo vendor` records a checksum for every file, and cargo refuses to
    build from a crate whose files no longer match;
  - `LibraryChecker vendor` reports any modified, missing or added file.
Do not put notes or patches inside a vendored crate folder. `cargo vendor`
rewrites those folders, and the check would flag the extra file. What we know
about a library lives in Rust/vendoring/<library>/ (the platform's crates) or
tools/dx-native-tools/vendoring/<tool>/ (the tools) instead.

`cargo vendor` copies every crate a Cargo.lock names: crates for other
operating systems, build-time helpers and optional dependencies included. So
the folders hold far more than what is linked.

THE CRATE SET decides the platform's crates: Rust/platform-crates/Cargo.toml
names the shared crate (as a path dependency), every Dioxus feature an
application may use and the crates offered to every frontend by name
(Dioxus's HTML renderer, dioxus-ssr, which the set names by itself and not
through dioxus's `ssr` feature - Rust/vendoring/dioxus/UPGRADE-README.txt; an
XML reader, roxmltree, approved by the owner at its version 2026-11-28: it
reads XML, it does not write it; it needs only memchr, which the set
carries; and DEFLATE / zlib / gzip, flate2, approved by the owner at its
version 2026-11-28 so that every package that needs it uses one copy: the
pure-Rust backend only; with it the set also carries miniz_oxide 0.8.9, a
second version beside flate2's 0.9.1, because the WebGpu package's PNG
decoder needs that line and a package may carry only the platform's versions
of a crate the platform carries - it can go when that decoder moves on;
Rust/vendoring/flate2/UPGRADE-README.txt), and its Cargo.lock fixes the
versions. Adding a crate or
a feature to what applications get offline is a change there, followed by
`LibraryChecker revendor` - and it is a new crate set, so the owner approves it
first.


PATCHES
=======
A third-party source may be changed only as a last resort and only with the
repository owner's approval, given for each crate by name. Three kinds of
source are patched:
  - THE TOOLS' SOURCES (this section): the Dioxus CLI and the bundle splitter
    it uses (wasm-split-cli). Each has its archive, patches and
    PATCH-NOTES.txt in a folder of its own under
    tools/dx-native-tools/vendoring/.
  - THE PLATFORM'S web-sys, BY RULE, not by hand (THE PLATFORM CRATE PATCHED
    BY RULE: web-sys).
  - PLATFORM CRATES PATCHED BY HAND (the section of that name): the crates the
    owner approved are dioxus-core, dioxus-web and wasm-splitter.
Every other crate compiled into applications is as crates.io published it.

THE TOOLS' SOURCES:

  - The pristine source is the .crate archive in
    tools/dx-native-tools/vendoring/<tool>/, with its crates.io checksum in
    the .sha256 file beside it.
  - Each change is one numbered patch file in that folder, in unified diff
    format with paths that start a/ and b/.
  - A file that a text diff cannot carry (a binary) is removed with one
    extra line in a patch file, on its own outside any hunk:
        delete-file sha256:<the file's SHA-256> a/<path>
    The file must exist and have exactly that checksum, or the patch fails.
    This line is LibraryChecker's own form; the standard `patch` program
    ignores it, so remove such a file by hand when applying a patch file
    with that program.
  - PATCH-NOTES.txt in that folder says, for each patch: what it changes,
    why, what effect it has, and when it can be dropped.
  - The working copy, tools/dx-native-tools/sources/<tool>/, must equal
    archive + patches.
  - Every changed place in the source carries a comment starting
    "CodeBrix change:".

To make or change a patch: edit the working copy, then write the patch files
again from a pristine unpack of the archive (each patch is the difference
between two successive states, so that they apply in order), update
PATCH-NOTES.txt, run `LibraryChecker patches`, and rebuild the programs
(tools/dx-native-tools/README.txt).

THE PLATFORM CRATE PATCHED BY RULE: web-sys
(the owner's rulings of 2026-11-28; consumer view: AGENT-README.txt, THE
PLATFORM'S CRATES, WEB-SYS: THE RELEASED DECLARATIONS)
  WHAT: crates.io's web-sys hides many declarations behind
    `#[cfg(web_sys_unstable_apis)]`, one global build switch, all or nothing.
    The platform's copy RELEASES every such declaration that only ADDS to the
    crate; every one that REPLACES a stable form stays hidden for ever. The
    platform never sets the switch, and an application should not.
  HOW IT IS MADE: never by hand. `LibraryChecker patch-web-sys` (and
    `revendor`, after cargo vendor) unpacks the pristine archive kept in
    Rust/vendoring/web-sys, decides every `#[cfg(web_sys_unstable_apis)]` line
    with the release rule (libs/.../WebSys/WebSysReleaseRule.cs: it reads the
    generated source and PROVES each released declaration additive - no name
    of a stable declaration in the same module, type or trait impl, no
    replacing form (a cfg(not(web_sys_unstable_apis)) twin, or a declaration
    binding the same JavaScript member as one), no new method that would hide
    what a stable type reaches today through Deref (its stable ancestors,
    js-sys, JsValue) or a trait item every web-sys type has, no new type
    ambiguous with a prelude or js-sys name under `*` imports, no conversion
    trait between two existing types, nothing that uses a type that stays
    hidden; anything it cannot read stays hidden, and so does every `mod
    name;` and every `use` but a private one inside a module the same line
    releases), removes the released lines, puts THE CHANGE NOTICE (below) at
    the top of every file that lost one, and changes nothing else - every
    other file stays byte for byte as crates.io published it - and writes
    .cargo-checksum.json again (its "package" entry stays the crates.io
    checksum, which every Cargo.lock records, so no lock moves). The
    doc lines saying "This API is unstable ..." stay: they are upstream's
    words, and a released declaration is still one upstream may change in a
    later web-sys release.
  THE CHANGE NOTICE (Apache-2.0 section 4(b): modified files carry
    prominent notices stating that they were changed): WebSysPatch
    .ChangeNotice writes it, by rule, as the first lines of every modified
    file and of no other: plain `//` line comments framed by two `// ====`
    lines, saying that the file is modified from the crates.io release of
    web-sys <version> by the CodeBrix.WebPlatform project, what was changed
    (lines `#[cfg(web_sys_unstable_apis)]` removed from declarations that
    only add to the stable interface), that nothing else in the file was
    changed, and where every change is recorded (RELEASE-RECORD.txt, in this
    repository, by its path and the repository's address). No person's name,
    no date, no version of ours. Placed before everything - before the inner
    attributes (`#![allow(...)]`) every binding file opens with - because a
    comment is always valid there and changes nothing the compiler or
    rustdoc sees (never `///` or `//!`); after a byte order mark or a
    shebang line only, should a file have one. Its exact text is in
    RELEASE-RECORD.txt. Only Rust source is patched (the tool stops on a
    gate line in any other file).
  THE LICENCE ELECTED FOR web-sys IS Apache-2.0 (of its "MIT OR
    Apache-2.0"; the owner's ruling of 2026-11-28, and the gate's
    preference in tools/licensing). How each condition of its section 4 is
    met for the modified crate, wherever it is redistributed (this
    package's archive, the add-ins' archives, applications' vendor
    folders):
      4(a) a copy of the licence: LICENSE-APACHE (with LICENSE-MIT) stays
           inside the crate, unchanged, and the generated notices
           reproduce it; the gate requires the file in the crate;
      4(b) the change notice in every modified file (above), required
           there and refused elsewhere by the gate; the change is also
           stated in the notices header and the root THIRD-PARTY-NOTICES;
      4(c) every copyright, patent, trademark and attribution notice is
           kept: only exact gate lines are removed (the gate's line-by-line
           comparison);
      4(d) the crates.io release ships no NOTICE file; the gate fails on an
           archive that does, so that a later release's NOTICE text is
           carried (in the notices) before it is taken.
    PATCH-NOTES.txt, THE LICENCE, says the same for the record.
  THE RECORDS (generated, checked by `LibraryChecker patches`):
    RELEASE-RECORD.txt lists every line, released or kept with its reason;
    RELEASED-FEATURES.txt the cargo features whose files gained released
    declarations, embedded in the FrontendBuilder assembly and read with
    PlatformCrates.ReleasedWebSysFeatures, so that a package's own gate can
    report which of them its crates name. PATCH-NOTES.txt says why.
  THE GATE: the vendored web-sys is reproduced from the archive offline and
    compared byte for byte, and, independently of the rule, compared with the
    archive: only removed lines, each exactly `#[cfg(web_sys_unstable_apis)]`
    (file by file), plus the one change notice - REQUIRED at the top of
    every file that differs (which must be Rust source and must have lost at
    least one such line) and REFUSED in every file that does not - and
    nothing else; the number of files with the notice equals the number the
    rule modifies; LICENSE-APACHE is in the crate and the archive has no
    NOTICE file (WebSysPatchCheck.LicenceConditions); and in every file that has a
    `#[cfg(not(web_sys_unstable_apis))]` form, no such line removed from a
    TWIN of one - a declaration with the same Rust name, or binding the same
    JavaScript name (js_name, getter or setter name) in the same js_class;
    plain text, the attribute lines and the declaration's first line
    (WebSysPatch.ReplacingFormsKept). This second check does not use the
    rule, so a rule bug that released a replacing form fails the gate.
    Proved by hand when it was made (2026-11-28): the crate with EVERY
    web-sys feature checks and builds for wasm32-unknown-unknown without the
    switch (and checks on the host), with released declarations named from a
    crate of its own (and the same crate fails against the pristine archive);
    the platform's crate set, the shared crate and the WorkSite frontend
    check for wasm32; the WebGpu, Graphics, Animation and Audio crates (wgpu
    with them) check for wasm32 and the host against it. Proved again when
    the change notices were added: every feature checks and builds for
    wasm32 and checks on the host with 0 warnings, and web-sys's rustdoc
    output (every feature, wasm32) is the same as without the notices but
    for the source-view pages and the line numbers the "source" links point
    at.
  CARGO DOES NOT COMPILE A CHANGED VENDORED CRATE AGAIN BY ITSELF: a crate
    from a directory source is fingerprinted by name and version only, so a
    frontend's target/ would keep the pristine web-sys after an upgrade to a
    platform that patches it. MaterializeAsync therefore removes cargo's
    record of every crate whose .cargo-checksum.json changed under the same
    version when it rewrites the vendor folder (Crates/CompiledCrates.cs;
    both of cargo's target layouts; MaterializeResult.RecompiledCrates), and
    Crates/ApplicationAddsCratesTests.cs proves on the installed cargo that
    the new content is compiled.
  ADD-INS: a package that brings a crate bundle carries web-sys only as the
    platform's copy (its master); a copy of crates.io's web-sys 0.3.x of the
    same version breaks the strict rule (different content).
  MOVING TO ANOTHER web-sys: Rust/vendoring/web-sys/UPGRADE-README.txt - it
    is the repository owner's decision, never routine.

PLATFORM CRATES PATCHED BY HAND
(consumer view: AGENT-README.txt, THE PLATFORM'S CRATES)
  WHAT: a crate that is compiled into applications and that the platform needs
    changed. It has a folder of its own, Rust/vendoring/<crate>/, with
      <crate>-<version>.crate, .sha256   the pristine crates.io archive (cargo
                                         keeps the one it downloaded in its
                                         registry cache) and its crates.io
                                         checksum, the one Cargo.lock records
      NNNN-short-name.patch              the patches, numbered 0001, 0002, ...
      PATCH-NOTES.txt                    for each patch, under its full file
                                         name: what it changes, why, what
                                         effect it has, when it can be dropped
      UPGRADE-README.txt                 how the crate moves
      LICENSE-APACHE                     the licence text, when the archive
                                         has none
    WHICH CRATES these are is decided by the folders alone: every folder there
    with an archive or a patch file (web-sys excepted). No code names them. A
    folder with an archive and no patch is a crate SET UP for patches: it must
    equal its archive.
  THE RULES FOR A PATCH FILE:
    - Unified diff (`diff -ruN a b`) with paths that start a/ and b/, UTF-8,
      line feeds, against the state the patch before it left. It is applied
      strictly: every hunk at exactly its line, no offset, no fuzz.
    - EVERY CHANGED PLACE carries a comment that starts "CodeBrix change:", a
      `use` line or a line of Cargo.toml too. A place is a run of removed and
      added lines; runs with at most six unchanged lines between them are one
      place. The comment stands among the added lines or in the three
      unchanged lines before or after (so a later patch may change a place an
      earlier one marked). A new file carries it once.
    - Never written into a patch, because the tool adds them BY RULE when a
      crate has at least one patch: the change notice, the licence text, the
      checksum file (next).
    - .rs, .toml, .toml.orig and .md files can be changed or added: the kinds
      whose comment form CratePatch.ChangeNotice knows. A file can be removed
      (a binary with the delete-file line above); a licence or copyright file
      cannot, and neither can a line with a copyright or licence statement.
    - A cargo feature or dependency is added in Cargo.toml, the file cargo
      reads (and in Cargo.toml.orig, for the reader). A dependency must be one
      of the platform's crates.
  HOW A CRATE IS MADE: never by hand. `LibraryChecker patch-crates` (and
    `revendor`, after cargo vendor) unpacks the archive as cargo vendor writes
    it, applies the patches in order, puts THE CHANGE NOTICE at the top of
    every file that differs from the archive (and a form saying "added" at the
    top of a file the archive does not have), puts LICENSE-APACHE into the
    crate when its archive has no such text, and writes .cargo-checksum.json
    (its "package" entry stays the crates.io checksum, so no lock moves). Then
    it replaces the folder in Rust/vendor if that differs, writes
    PATCHED-CRATES.txt, removes cargo's record of a replaced crate from the
    repository's own target/ folders (the paragraph CARGO DOES NOT COMPILE A
    CHANGED VENDORED CRATE AGAIN BY ITSELF, above, holds here too), and lets
    cargo bring the crate set's and the shared crate's Cargo.lock in step,
    offline. It is offline throughout, and replaces nothing when any patch
    does not apply. (PatchedCrates/CratePatch.cs, Maintenance/
    VendorCommand.cs)
  THE RE-VENDORING gives cargo the crates with patches BY PATH, patched
    (--config patch.crates-io.<crate>.path=...): crates.io's index does not
    know a feature or a dependency that a patch adds, so a crate set or shared
    crate that names one would not resolve against it. cargo then writes the
    crate neither into Rust/vendor nor, as a crates.io crate, into the lock
    file; `revendor` puts both right afterwards, by making the crate and
    resolving once more, offline, from the finished folder.
  THE LICENCE ELECTED for a crate with patches is Apache-2.0, as for web-sys,
    and the conditions of its section 4 are met the same way: 4(a) the licence
    text inside the crate (no crate of the Dioxus project ships one, so the
    tool puts it in; it is the text as the Apache Software Foundation publishes
    it); 4(b) the change notice in every modified or added file, and the change
    stated in the generated notices (by the tool, from the patches) and in the
    root THIRD-PARTY-NOTICES.txt (by hand, one paragraph per crate); 4(c) no
    copyright or licence statement taken out; 4(d) no NOTICE file in the
    archive.
  THE GATE (`LibraryChecker patches`; Checks/CratePatchCheck.cs), per crate:
    the archive has its recorded checksum, and the crate set's Cargo.lock names
    that version and checksum; the crate made again from archive and patches
    equals Rust/vendor byte for byte, checksum file included; compared with the
    archive directly, every file that differs begins with the change notice and
    no other carries one; every changed place has its comment; every patch is
    named in PATCH-NOTES.txt and nothing else is; the licence conditions above.
    Over all crates: PATCHED-CRATES.txt is current; the root notices name
    exactly the modified crates (a paragraph that begins "  <crate>:
    MODIFIED."); and no other crate of Rust/vendor carries a change notice or a
    "CodeBrix change:" comment. The `vendor` check sees a patched crate as any
    other: its files match its checksum file.
  TO MAKE OR CHANGE A PATCH: work in a scratch folder outside the repository, on
    an unpacked archive with the patches before it applied; write the patch
    file(s) into Rust/vendoring/<crate>/; bring PATCH-NOTES.txt up to date; run
    `LibraryChecker patch-crates`; state the crate in the root
    THIRD-PARTY-NOTICES.txt when this is its first patch; run `LibraryChecker
    notices --write` and read the difference; run `LibraryChecker`, the shared
    crate's Rust tests and the solution's tests.
  TO SET UP ANOTHER CRATE (the owner approves it by name first): make its folder
    with the archive, the .sha256 file, the two text files and, when the
    archive has no licence text, LICENSE-APACHE. A crate that does not offer
    Apache-2.0 is refused by the gate.
  TO TAKE THE PATCHES OUT: delete the patch files and their entries, and run the
    same steps. Delete the crate's folder only after that: the gate reports a
    vendored crate with a change of ours and no records.
  UPGRADING: the archive and the patches move with the crate. dioxus-core,
    dioxus-web and wasm-splitter are crates of the Dioxus release, so EVERY
    DIOXUS UPGRADE REPLAYS THEIR PATCHES (their UPGRADE-README.txt) and then looks at what THE
    ATTACH: THE MECHANISM lists. `patch-crates` and
    `revendor` refuse a crate set that names another version than the archive.
  ADD-INS: a package that brings a crate bundle carries such a crate only as the
    platform's copy (its master), by content, like web-sys
    (Crates/PatchedCratesTests.cs proves it with the archive the package
    carries).
  THE TESTS: LibraryChecker.Tests, PatchedCrates/, Checks/CratePatchCheckTests
    .cs, Checks/NoticesCheckTests.cs and Maintenance/VendorCommandTests.cs, on
    a crate and patches made up there.


UPGRADING A VENDORED LIBRARY (generic procedure)
================================================
The libraries here move quickly. The procedure is the same every time; the
UPGRADE-README.txt of the library (Rust/vendoring/<library>/ or
tools/dx-native-tools/vendoring/<tool>/) adds what is particular to it,
including which other libraries have to move with it. Read it first.

 1. CHANGE THE PIN. For a platform crate: the version in the crate set's
    Cargo.toml (and in the shared crate's, when it names the crate). For a
    tool: the .crate archive and unpacked source (the tool's UPGRADE-README
    says how).
 2. RE-RESOLVE AND RE-VENDOR. `LibraryChecker revendor` (the platform's crates)
    or `LibraryChecker revendor-tools` (the tools). This is the only step that
    needs network access; it lets cargo re-resolve the lock file against
    crates.io and rewrites the vendor folder. Let cargo re-resolve the shared
    crate's own Cargo.lock too (`cargo update -p <crate> --offline` in its
    folder, now that the crates are vendored).
 3. RUN THE GATE. `LibraryChecker`. Every new or changed crate is judged.
    Anything rejected goes through "WHEN THE GATE REJECTS SOMETHING" above
    before the upgrade continues. Do not commit a vendor folder the gate
    rejects.
 4. RE-APPLY THE PATCHES (tools, and the platform crates patched by hand). Apply
    each numbered patch to the new source in order. One that no longer applies
    is re-made by hand against the new code, guided by its PATCH-NOTES.txt
    entry; first check whether upstream has made it unnecessary. For a platform
    crate this comes BEFORE step 2: its new archive and patches must be in
    Rust/vendoring/<crate>/ when `revendor` runs.
 5. REGENERATE THE NOTICES. `LibraryChecker notices --write`, and read the
    difference.
 6. BUILD AND TEST. The solution (the package re-packs the crates), the
    shared crate's Rust tests, the tools' native builds when a tool changed
    (tools/dx-native-tools), and `LibraryChecker proof`. Check the package
    sizes (PACKAGING AND PUBLISHING). Once the packages are published, the
    samples on them (THE SAMPLES' PACKAGES): WorkSite built, tested and
    looked at in a browser, and ApplicationSplitter built and looked at in a
    browser (its split application is the check of bundle splitting).
 7. UPDATE THE RECORDS. The library's UPGRADE-README.txt and PATCH-NOTES.txt
    must describe what is now true.

Keep a snapshot change separate from changes to our own code: a re-vendor
replaces hundreds of folders, and a commit that mixes the two cannot be
reviewed.


NOTICES
=======
THE ROOT THIRD-PARTY-NOTICES.txt is packed into every package, so it is short
and written by hand: what the LICENSE covers, the third-party code inside the
assemblies (the SignalR client's origin, with its licence text), and an entry
for each piece of third-party software a package CARRIES - the platform's
crates (FrontendBuilder) and dx and wasm-bindgen (host tools) - with the
accepted exceptions stated plainly and a pointer to the GENERATED notices that
travel with them. Never paste generated text into it. Its entry for the
platform's crates names each modified crate in a paragraph that begins
"  <crate>:  MODIFIED." (the gate asks for exactly those), and says that the
licence elected for it is Apache-2.0 and how each condition of that licence's
section 4 is met (PATCHES, above, has the detail).

THE GENERATED FILES (written by `LibraryChecker notices --write` from the
same licence audits the gate judges; each is a hand-written header plus the
generated part; edit only the header):
  Rust/notices/THIRD-PARTY-NOTICES-PlatformCrates.txt
      header notices-header-PlatformCrates.txt beside it, which carries the
      SignalR client's notice too, so the file is complete for a built site.
      Its line @HAND-PATCHED-CRATES@ is replaced by the statement on the
      crates patched by hand, generated from their patches.
      Packed into the FrontendBuilder package and handed to applications by
      PlatformCrates.ReadNotices.
  tools/dx-native-tools/notices/THIRD-PARTY-NOTICES-Dioxus.txt, -WasmBindgen
      .txt
      what is compiled into each distributed program on any of the five
      platforms. Copied beside the programs into every
      native_libraries/<rid>/ folder after regenerating (the HostTools tests
      check the copies), and so packed into the host-tools packages.
  tools/dx-native-tools/notices/THIRD-PARTY-NOTICES-ToolSources.txt
      every crate vendored for the tools. Repository-only.
After regenerating, read the difference; when the platform crates' file
changed, the next build re-packs it.

The root LICENSE covers the code written here. Everything third-party keeps
its own licence. Do not describe the repository as "Apache-2.0" without that
qualification anywhere.


GIT AND THE VENDORED FOLDERS
============================
Two things would silently break a clone, so the repository guards against
both:
  - LINE ENDINGS. .gitattributes keeps text files LF everywhere, and marks
    src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendor and
    tools/dx-native-tools/sources `-text` so git never touches a byte in them
    (some upstream files have Windows line endings, and their checksums - and
    the patch check - cover the exact bytes).
  - IGNORED FILES. The last lines of the root .gitignore un-ignore everything
    inside those two trees, because a general ignore rule (bin/, debug/,
    *.log, *.env ...) would otherwise hide a file a vendored crate needs, and
    tools/dx-native-tools/.gitignore starts with "!*" for the same reason
    (and ignores only output/ and a tool's target/ folder). `LibraryChecker
    vendor` asks git and fails if any such file is ignored. Check by hand
    with `git status --ignored --porcelain`: nothing inside the two trees may
    be listed. The upstream .gitignore inside the dioxus-cli source ignored
    its own Cargo.lock; a patch removes that line.

Never commit: any `target` folder, tools/dx-native-tools/output/, and what
the samples' builds write (see their maintainer files). Every folder the
platform's build writes into a sample (src/generated/, platform/vendor/,
platform/codebrix-webplatform/, .cargo/, target/, assets/generated/, the
backend's frontend-built/) carries its own .gitignore, written by the
library, exactly as in an application (AGENT-README.txt, GIT: WHAT IS BUILD
OUTPUT), so the root .gitignore needs no line for them. For the samples it
keeps only samples/WorkSite/artifacts/ (WorkSite's build program's own
output) and samples/WorkSite/.env (the containers' secrets).


THE HOST-TOOLS PROGRAMS
=======================
dx and wasm-bindgen are built from tools/dx-native-tools/sources by the
scripts in tools/dx-native-tools (Linux in a pinned container with the
network off; Windows and macOS scripts written for the owner's machines),
gated, and ADOPTED into native_libraries/<rid>/ with a provenance record.
Start at tools/dx-native-tools/README.txt; what was built, and the
reproducibility record, is in its BUILD-PROVENANCE.txt. The functional gate
builds the repository's MATERIALIZED WorkSite frontend: materialize it first
(the sample's `generate`) on FrontendBuilder packages of the current layout,
for the same reason as THE NODE-FREE PROOF below. The step-by-step
README for each operating system (what to install first is in BUILD MACHINES
above):
    linux-x64, linux-arm64   tools/dx-native-tools/linux/README.txt
                             (both built on one x86_64 Linux machine)
    osx-arm64, osx-x64       tools/dx-native-tools/macos/README.txt
                             (both built on one Apple Silicon Mac)
    win-x64                  tools/dx-native-tools/windows/README.txt
The built programs are COMMITTED into native_libraries/<rid>/ (ADOPTING A
BUILT BINARY in tools/dx-native-tools/README.txt), so the one Release build
that is published - on any machine - packs all five platforms. The Linux build is
reproducible: a rebuild gives byte-identical programs. The versions are
pinned in tools/dx-native-tools/linux/pins.env and named again in each
package's HostTools class (and checked by the HostTools tests).

dx's patches (tools/dx-native-tools/vendoring/dioxus-cli/PATCH-NOTES.txt;
patch 0007 swaps in the patched bundle splitter, whose own patches are in
tools/dx-native-tools/vendoring/wasm-split-cli):
  0001 image encoders without imagequant / mozjpeg
  0002 libgit2-sys -> the declarations-only stand-in (no libgit2 source;
       dx links the prebuilt libgit2 of the CodeBrix.LibGit2 package)
  0003 web builds without esbuild (and, for a build with bundle splitting,
       the generated loader shipped beside the glue file)
  0004 the regenerated Cargo.lock
  0005 no prebuilt OpenSSL archive
  0006 DX_SKIP_WASM_OPT: an unshrunk release build on request
  0008 Tailwind's default output in assets/generated/tailwind.css
  0009 the stand-in split loader (__wasm_split.js) of an unsplit build and of
       dx serve, so split points work as ordinary loaded code
  0010 the root application's addresses without "/./" (/assets/..., not
       /./assets/...)
  0011 DX_WASM_SPLIT_CHUNK_THRESHOLD / DX_WASM_SPLIT_CHUNK_LIMIT: several
       shared chunks on request (the library always sets both from
       SharedChunkThreshold / SharedChunkLimit), and one "Bundle splitting:"
       line, without which the library fails a split build
  0012 a split RELEASE build runs wasm-bindgen without --debug (a smaller
       glue file; the .wasm is the same)
  0013 a split module's file is named after its piece (module_<n>_details;
       a lazy component always module_<n>_lazy_Lazy<Component>; routes keep
       module_<n>_route<Name>...)
  0007 wasm-split-cli -> the patched copy in tools/dx-native-tools/sources/
       wasm-split-cli, whose patches are:
         0001 the edges recovered for wasm-bindgen's closure shims reach the
              call graph (the "!self.dead.contains(&id)" panic)
         0002 a call_indirect's type index is not read as a symbol
         0003 a split module's element and data segments are written in a
              fixed order (before, the order of a HashMap / HashSet, so the
              same source gave other split modules and other file names on
              every build)
         0004 the main module keeps its constants that the linker stored
              inside a split module's constant
         0005 a data symbol of size 0 that only split modules name no
              longer fails the build ("Failed to find data symbol" in a
              split Debug build)
         0006 code and data that several split modules use go into the
              shared chunk (chunk_0_split), once, instead of into each of
              them; the loader (__wasm_split.js) fetches the chunk once,
              before the first module that needs it. The first build with a
              dx that carries it gives every split application a new loader,
              a new main script (it names the loader's hash) and so a new
              index.html, once - even with nothing shared; an application
              whose pieces share code also gets new piece files and a
              filled chunk. Unsplit builds do not change.
         0007 on request (a threshold), shared code is grouped by the exact
              set of split modules that use it and a group above the
              threshold gets a chunk of its own, fetched only by those
              modules; a chunk calls another chunk's functions through the
              table; a module's chunks are listed in a fixed order. Without a
              threshold the output is byte for byte as before.
Which of these an ADOPTED dx carries is in BUILD-PROVENANCE.txt and
tools/dx-native-tools/README.txt.
Every dx command is there (`dx new`, `dx init`, `dx components` included).
BUILD PREREQUISITE on Linux: the OpenSSL DEVELOPMENT HEADERS (the derived
build image installs them; a bare Debian host needs `sudo apt install
libssl-dev`), because dx's project templates bring git2's `https` feature and
with it the openssl-sys crate, whose build script reads them. Nothing of
OpenSSL is linked into dx; the build gate proves it. libgit2's source never
enters this repository; `LibraryChecker vendor` checks that.


TAILWIND
========
The standalone Tailwind CSS program is NOT built, vendored or installed here.
Tailwind Labs' own release programs are packed, unchanged and sha256-checked,
by the CodeBrix.WebPlatform.Styling repository into six nuget.org packages:
    CodeBrix.WebPlatform.Styling.Tailwind4.<Platform>.MitLicenseForever
        (LinuxX64, LinuxArm64, MacOSX64, MacOSArm64, WindowsX64) - the
        program as tools/tailwind/<rid>/tailwindcss[.exe], with its licence,
        its third-party notices and version.txt; buildTransitive targets copy
        them into the consuming project's output as tailwind/<rid>/
    CodeBrix.WebPlatform.Styling.Tailwind4.Sources - the source of the
        program (the LGPL libraries in it require it to travel with it);
        every platform package depends on it at one exact version
Each host-tools project here references the Styling package of its platform
(src/CodeBrix.WebPlatform.FrontendBuilder.<Platform>/*.csproj), so a build
program that references its host-tools package gets the program beside it.
The library finds it as <build program folder>/tailwind/<rid>/tailwindcss[.exe]
(PackagedTailwind; the folder name is the contract), checks it with
`--help`, runs it by its full path for the missing-stylesheet step, and puts
its folder FIRST on the PATH dx runs with (dx, built with `no-downloads`,
runs the tailwindcss it finds on PATH). There is no fallback to a Tailwind
installed on the machine.
The notices of the program travel in its own package; they are not repeated
in this repository's notices.
TO TAKE A NEW TAILWIND RELEASE: publish new Styling packages (that
repository's MAINTAINER-README), then set their version in the five
host-tools projects, in the FrontendBuilder tests' project, and as
FUNCTIONAL_STYLING_PACKAGE_VERSION in tools/dx-native-tools/linux/pins.env
(the host-tools gate takes the program from the local NuGet cache); build,
run the tests and publish; then set the published version in the samples
(THE SAMPLES' PACKAGES). A new
Tailwind MAJOR version comes in new Tailwind<N> packages and is a larger
change: dx picks Tailwind's behaviour by the files it finds.


REPRODUCIBLE APPLICATION BUILDS
===============================
(consumer view: AGENT-README.txt, CODE SPLITTING, FILE NAMES AND THE
BROWSER'S CACHE)

THE PROMISE, AS FAR AS IT IS PROVED: the same source, built in the same
folder with the same tools, gives the same frontend-built/ - every file
name and every byte, the compressed copies and the manifest included -
split or not.
Release file names carry a hash of the content (dx's -dxh<hash>), so an
unchanged application keeps its names and a browser its cached copies.
Proved on 2026-11-19 with the ApplicationSplitter sample (three applications,
sales split) built from clean several times through its build program, and
with WorkSite's frontend (unsplit; the functional gate of the tool build
compares two builds byte for byte).

WHAT IT TOOK: the bundle splitter wrote each split module's element and data
segments in the order of a HashMap / HashSet, which differs in every
process, so every piece, the loader and the glue file were renamed on every
build. wasm-split-cli patch 0003 fixes the order (its PATCH-NOTES.txt). Only
split builds were affected.

WHAT IS NOT PROMISED, and why (all upstream behaviour in the platform's
vendored crates, which are never edited):
  - ANOTHER FOLDER gives other bytes. rustc writes the absolute paths of the
    vendored crates into the code (panic locations), and dx's asset!() macro
    (manganis) names each asset's link section from a hash of the asset's
    absolute path (the __ASSETS__<hash> exports). A --remap-path-prefix
    would cover the first, not the second: dx needs the absolute path to
    find the asset.
  - A CHANGE OF LENGTH in a source file renames most pieces: the wasm-split
    macro names each split point from a SHA-256 of its name and its span's
    position in the compiled source (wasm-split-macro, LoaderNames), and
    the main file's data moves. A change of the same length renames only
    that page's piece, the loader, the glue file (and index.html's bytes).
  - TAILWIND SCANS THE FRONTEND FOLDER for class names, skipping what
    .gitignore files exclude; target/ carries the .gitignore the library
    writes into it (every materialize, build and serve), so no rule of the
    application's is needed. A Tailwind run on a frontend whose target/ has
    lost that file (after `cargo clean`, before the next materialize) reads
    the build output and gives a stylesheet that depends on it (measured:
    38,257 against 36,089 bytes).

HOW TO CHECK after a tool change: build ApplicationSplitter twice from clean
(delete each frontend's target/ and the backend's frontend-built/) and
compare the frontend-built/ folders file by file (names and SHA-256). Its
maintainer file says how.


THE NODE-FREE PROOF
===================
    dotnet run --project libs/CodeBrix.WebPlatform.LibraryChecker -- proof
        [--frontend <materialized frontend folder>]

A maintainer test of the platform, not package functionality: it builds a
MATERIALIZED frontend - by default the WorkSite sample's, which uses every
part of the platform (materialize it with the sample's `generate` first, on
FrontendBuilder packages of the current layout: the sample's main.rs names
assets/generated/tailwind.css, which an older FrontendBuilder does not
write) -
in a throw-away container that has Rust but no Node.js, npm or other
JavaScript runtime (probed: the proof fails if one is found), with the
container's network switched off. It copies in the frontend with its crates,
the Linux Tailwind program of the Styling package and the Linux dx and
wasm-bindgen of the host-tools packages (the maintainer tool references the
LinuxX64 and LinuxArm64 package projects, which bring the Styling packages),
the WasmShrink package's Linux wasm-opt and the CodeBrix.LibGit2 package's
Linux libgit2 under the name dx asks for (on dx's LD_LIBRARY_PATH in the
container), and refuses an image that has a tailwindcss, wasm-opt, dx or
wasm-bindgen of its own. Nothing
is compiled but the frontend. It needs Docker (CodeBrix.RustTools.Docker).


RULES WHEN CODE MOVES OUT OF THE SAMPLE
=======================================
Functionality is built and proved in samples/WorkSite, then moved into a
library so that every application gets it. At that moment it stops being
governed by WorkSite's rules and is judged under the libraries' rules above:
each rule it carried either becomes a platform guarantee, becomes a consumer's
option, or stays behind in WorkSite.

  - Remove every reference to the application's own types (decouple through
    configuration and hooks first; this is a real change, not a file move).
  - Move its third-party notice out of samples/WorkSite/THIRD-PARTY-NOTICES.txt
    into the right place in the same step: the root THIRD-PARTY-NOTICES.txt
    for what is in an assembly or carried by a package (deliberately - it is
    packed into every nupkg), and the platform crates' notices header when
    it is compiled into applications.
  - Update AGENT-README.txt and the WorkSite maintainer file in the same
    step.

The SignalR client moved this way, and so did the vendored crates, the tool
sources, the licence gate, the tool build and the backend's plumbing (the
serving of the built frontend, the problem bodies, the X-Requested-With and
hub Origin checks and the security headers, now the Backend package): what
is general is the platform's, and the sample holds only what is its own.


THE SAMPLES' PACKAGES
=====================
The samples consume the packages of this repository as PUBLISHED packages,
from nuget.org only, like any other application. There is no local package
feed (no nuget.config, no folder of local .nupkg files): a sample never
builds against unpublished library code. The versions are set in:

    samples/WorkSite/backend/libs/WorkSite.Core/WorkSite.Core.csproj
                                                  Core
    samples/WorkSite/backend/WorkSite.Api/WorkSite.Api.csproj
                                                  Backend (it brings Core and
                                                  TomlParse)
    samples/WorkSite/build/WorkSite.BuildFrontend/
      WorkSite.BuildFrontend.csproj               one property,
                                                  WebPlatformPackageVersion,
                                                  for FrontendBuilder (it
                                                  brings Core, BackendMapper,
                                                  RustTools, WasmShrink and
                                                  LibGit2) and the host-tools
                                                  package of the machine
    samples/ApplicationSplitter/backend/ApplicationSplitter.Api/
      ApplicationSplitter.Api.csproj              WebPlatformPackageVersion
                                                  (Backend)
    samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/
      ApplicationSplitter.BuildFrontend.csproj    WebPlatformPackageVersion
                                                  (FrontendBuilder and the
                                                  host-tools package)
    samples/SoundAndPicture/backend/SoundAndPicture.Api/
      SoundAndPicture.Api.csproj                  WebPlatformPackageVersion
                                                  (Backend)
    samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/
      SoundAndPicture.BuildFrontend.csproj        WebPlatformPackageVersion
                                                  (FrontendBuilder and the
                                                  host-tools package); also
                                                  WebGpuPackageVersion and
                                                  AudioPackageVersion, the
                                                  family packages' own
                                                  versions, which must pin
                                                  this platform version

All of them name the ONE version the nine packages were published at
(SHIP THE FAMILY TOGETHER, under PACKAGING AND PUBLISHING).

AFTER CHANGING A LIBRARY OF THIS REPOSITORY, the samples see the change only
once it is published:
  1. Publish the nine packages from one Release build (PACKAGING AND
     PUBLISHING), and wait until nuget.org lists all nine (a large package
     can take a while to pass nuget.org's validation).
  2. Set that version in the platform-version properties of the project
     files above (SoundAndPicture also needs WebGpu and Audio packages that
     pin it).
  3. Build WorkSite.slnx, ApplicationSplitter.slnx and SoundAndPicture.slnx,
     and run WorkSite's and SoundAndPicture's tests.

CodeBrix.TomlParse: the Backend package needs a release in which reading
into the untyped model refuses a duplicate key by default (the manifest
reader relies on that). To take a newer version, set it in
src/CodeBrix.WebPlatform.Backend/CodeBrix.WebPlatform.Backend.csproj.

CodeBrix.WebPlatform.WasmShrink: to take a newer version, set it in
src/CodeBrix.WebPlatform.FrontendBuilder/
CodeBrix.WebPlatform.FrontendBuilder.csproj (the FrontendBuilder package
names the WasmShrink version it was built with; the samples get WasmShrink
through it).

CodeBrix.RustTools and CodeBrix.LibGit2: to take a newer version, set it in
the FrontendBuilder library's project file (RustTools also in the maintainer
tool's, with RustTools.Docker). A newer CodeBrix.LibGit2 must carry the
libgit2 release dx was linked against: the library refuses to start dx with a
library of another release, naming both.

Each of those is a library change: publish, then move the samples as above.


PROVENANCE AND VENDORED SOURCES
===============================
The assemblies contain one piece of third-party source: the shared Rust
crate's SignalR client (src/signalr) started from the source of the
signalr-client crate (MIT License) and was reworked; protocol.rs and
connection.rs carry a header naming the origin, and the root
THIRD-PARTY-NOTICES.txt carries the notice with the original licence text.
Keep both if those files change. The rest of the crate - the set-up call,
REST transport, error type, query-string, date (now in the types crate) and
browser code, the rest of the SignalR module - was written for the WorkSite sample in this repository
and moved here; the file functions of the REST client and the shared
timeline were written here.

The repository also CARRIES third-party code, all of it outside the
assemblies and recorded in generated notices (NOTICES above): the platform's
crates (src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendor, shipped in the
FrontendBuilder package as an archive), the tool sources and their crates
(tools/dx-native-tools/sources; dioxus-cli patched), and the programs built
from them (native_libraries/, shipped in the host-tools packages). The
samples carry none.


CODING CONVENTIONS
==================
.NET
  - Target net10.0. Nullable reference types are OFF: never '?' on a
    reference type, never the '!' operator. Value-type nullables are fine.
  - No <ImplicitUsings>, no global usings. Every file lists its own usings at
    the top, System.* first, then the rest alphabetically; no usings below
    the namespace line.
  - File-scoped namespaces. One type per file. Sources in sub-folders that
    match their namespaces.
  - XML doc comments on every public and protected member. Internal types
    carry a summary where it helps the next reader.
  - No fabricated file headers.
  - The maintainer tool (libs/) follows the same conventions; it is no
    package, so it may reference what the packages may not (the container
    library for the proof build).
  - Tests: files named <ClassUnderTest>Tests.cs; methods
    MemberName_snake_case_description or snake_case_description;
    multi-statement tests carry //Arrange //Act //Assert comments and
    single-statement tests are expression-bodied; assertions in the
    SilverAssertions fluent form. (The two fixture backends group their small
    types in a few files; they are test data.)

The mapper
  - Attributes are recognised BY FULL TYPE NAME and read as data
    (Reading/KnownNames.cs, Reading/Attributes.cs). A metadata-only context
    cannot instantiate an attribute, and some reflection calls are not
    supported there (MethodInfo.GetBaseDefinition, for one); read flags and
    names instead.
  - A reader never throws for something wrong in the backend: it records a
    MappingProblem with a location and carries on, so that every problem is
    reported at once. Only "the assembly cannot be read" throws directly.
  - A problem message says what is wrong AND what to do about it.
  - All Rust naming and typing decisions are made in C# (Rust/View/
    ViewBuilder.cs). The templates lay text out; keep logic out of them.
  - Anything the mapper cannot see (run-time configuration) is a platform
    rule in AGENT-README.txt, not a guess in the code. A FACT about the
    backend the frontend needs (a hub's path, the request marker, the
    session-refresh action) is DECLARED in the backend with a Core attribute
    the backend can also read back at run time, so that there is one source.
  - A rule that depends on sign-in (the marker and the refresh action are
    required only then) counts actions, hubs and file sources that need
    sign-in even when they were dropped for other problems
    (MapContext.SignInSeen), so that every problem is still reported in one
    pass.
  - A rule about a declaration that both the mapper (metadata only) and the
    backend (at run time) apply is written ONCE, in Core, over what a type's
    metadata says (WireFileSourceAttribute.DescribeTypeProblem,
    DescribeNameProblem, DefaultName), and both call it: the two can never
    disagree about what is a valid file source.

Rust (the shared crate)
  - No dependency on any application's types: what only the application
    knows comes in through the ONE set-up call (setup.rs:
    codebrix_webplatform::configure with a PlatformConfig), which the
    generated configure_platform (mod.sbn) makes with what the backend
    declares. A new setting goes into PlatformConfig and is passed on from
    there; the per-client configure functions stay as the layer underneath.
  - What every platform page needs from the browser and cannot get from
    Dioxus under the site's Content-Security-Policy (the page title) goes in
    browser.rs.
  - PRERENDERED PAGES: THE PAGE AN APPLICATION DRAWS BEFORE IT IS ATTACHED
    MUST BE THE PAGE THE BUILD MACHINE DREW. src/prerender holds the crate's
    part; its module comment says how it works. For every helper that asks the
    browser something, new ones too, decide which of these it is:
      * it can wait: prerender::wait_until_attached!() before it asks;
      * it cannot: `if prerender::not_known() { return <not known>; }`, which
        also has the component that asked drawn again after the attach. A
        helper whose type cannot say "not known" gets an `_if_known` form, and
        its plain form calls prerender::stand_ins::note, so that a page that
        asked it on the build machine is not published;
      * its answer is the same on both machines, or belongs to the address the
        page was opened with: nothing.
    THE RENDERER (src/prerender/renderer; its module comment is the contract
    with the frontend build: arguments, report, exit codes) draws one page a
    process. Whatever makes a page unfit to be published is a Reason: a word
    for counting, and a finished sentence that names the page and says what to
    do. The frontend build passes the word through; the consumer's list of them
    is in AGENT-README, PRERENDERED PAGES. A page with a password field is one
    (password_field): until the attach the browser sends a form itself, with the
    fields in the page's address. THE BLOCK OF ANSWERS (src/prerender/block.rs has the format and its
    number) is read by one piece of code, in the browser and in the
    renderer's proof; a change to the format raises the number, and a browser
    that finds another number asks the backend.
    Outside a browser no helper may panic (web_sys::window() and js_sys::Date
    do) or depend on the machine: ask browser.rs's window() and clock(),
    which are None there. The platform's own requests take page_origin(),
    never origin(). A request that needs sign-in or changes state waits for
    the attach (api/client.rs, is_the_visitors); every request is counted
    (prerender::InFlight) from when it is taken up to its answer.
  - THE CARGO FEATURE `prerender` MUST COST NOTHING WHEN IT IS OFF. In a
    browser build without it src/prerender/off.rs stands in for the module,
    with the same names, so the rest of the crate has no conditions of its
    own; a name added to one is added to the other. That is also why waiting,
    and what the REST client does for the page's answers, are macros: an
    `await` that is ready at once still costs a state, and a result that is
    looked at still costs a function. Proof
    after a change here: build a small frontend that uses the client, the hub
    and the browser helpers for wasm32, in release with fat LTO, against the
    crate before and after, and compare the .wasm code sections.
  - What the platform's family packages (an audio library, a graphics
    library) meet through goes in the TYPES crate (types/src/timeline.rs:
    traits, plain data and a thread-local registry; types/src/attach.rs: the
    wait for the attach of a prerendered page), re-exported by the
    shared crate, so such a package can depend on the types crate alone and
    one registry serves both paths. The registry never holds a borrow while
    a provider's code runs (a lookup clones the Rc; a replaced or removed
    provider is dropped after the borrow is released) and uses try_with, so
    a provider's methods and its Drop may use it, also while a thread ends;
    keep it so (the types crate's tests show each case). A new capability
    is a trait method WITH A DEFAULT BODY; changing a published trait
    otherwise breaks every provider. Family crates name the types crate by
    name at an EXACT version (resolved to the frontend's own copy by the
    [patch.crates-io] table of its cargo configuration), so raise
    types/Cargo.toml's version whenever its public API grows or changes;
    the two Cargo.lock files and the generated platform-crates notices
    follow it (`cargo metadata --offline` in both crate folders, then
    `LibraryChecker notices --write`).
  - THE FILE FUNCTIONS of the REST client settle an answer before its body
    is read (send_with_retry, then settle): a stream or a part is only ever
    handed over for a success, and the body of a success the client refuses
    (a 200 to a ranged request, a 206 for other bytes than were asked for, a
    206 to send_stream) is dropped unread, which stops the download. A 401
    that is acted on (refresh and retry, or the end of the session) is READ
    TO ITS END first, by every function, exactly as before the file
    functions existed: a failure while it arrives is the request's Network
    error, no refresh starts and no session ends, and the connection can be
    used again. Keep the existing functions' behaviour unchanged when this
    code moves.
  - Pure logic compiles and is tested on the host; browser facilities go
    through web-sys / js-sys only, in browser.rs and, for the SignalR client,
    signalr/web.rs and signalr/runtime.rs (wasm32 only; their native
    counterparts are the fake hub and the virtual clock).
  - APPLICATION CODE THE CRATE CALLS from its own tasks or from browser
    callbacks (hub handlers, the session refresh, the REST client's
    on_refreshed / on_session_ended) runs through app_runtime::AppRuntime:
    captured where the application's Dioxus runtime is current, entered
    again (at the root scope) when the code runs. An application never wraps
    anything itself. Anything new of that kind goes the same way, with a
    test that writes a global signal from outside the runtime.
  - A HUB TOKEN IS NEVER USED ACROSS A CHANGE OF SESSION COOKIES. ASP.NET
    Core's connection dispatcher binds the connection token to the user
    who negotiated it (by the `sub` claim) and answers the socket 403 when
    another user, or nobody, opens it. The REST client (api/client.rs) keeps
    note of the state-changing requests in flight - the only ones that set
    or clear the cookies - and the connection task (establish in
    signalr/connection.rs) negotiates only while none is, and negotiates
    again when one ran meanwhile. Any new code path that changes the
    cookies goes through send_once (or holds a StateChangeInFlight) so
    that the hubs see it. The fake hub refuses such a socket the same way,
    so a test shows a regression.
  - A `//!` module comment on every file. The two files derived from
    third-party code (signalr/protocol.rs and signalr/connection.rs) keep
    their origin header; see PROVENANCE.

Documentation
  - AGENT-README.txt is consumer-only and carries NO version numbers.
  - README.md follows the family template: no upstream references, no
    versions, sizes or dates that go stale, no history.
  - Describe policy, not counts that change ("every hub", not a number).


NOTES
=====
  - The samples consume the libraries as PUBLISHED NuGet packages, from
    nuget.org only. After changing a library, a sample does not see the
    change until the packages are published and the sample's versions are
    set (THE SAMPLES' PACKAGES).
  - The family's document collector reads README-INDEX.txt; keep every path
    it lists real.

================================================================================
END OF MAINTAINER-README
================================================================================
