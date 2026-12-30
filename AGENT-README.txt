================================================================================
AGENT-README: CodeBrix.WebPlatform
A Guide for AI Coding Agents — CONSUMING the
CodeBrix.WebPlatform.Core.ApacheLicenseForever,
CodeBrix.WebPlatform.Backend.ApacheLicenseForever,
CodeBrix.WebPlatform.BackendMapper.ApacheLicenseForever,
CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever and
CodeBrix.WebPlatform.FrontendBuilder.<Platform>.ApacheLicenseForever (the
five host-tools packages) NuGet packages
================================================================================


OVERVIEW
========

CodeBrix.WebPlatform is a platform for building web applications with

    * a .NET backend that serves REST controllers and SignalR hubs and renders
      no UI, and
    * one or more frontend applications written in Rust, compiled to
      WebAssembly, that talk to that backend (see SEVERAL FRONTEND
      APPLICATIONS).

No Node.js is used, relied on or talked to by anything in these packages, and
the platform assumes none is installed. The frontend is Rust; the only
JavaScript in a platform application is the glue the Rust toolchain generates
to connect WebAssembly to the browser.

This file documents every package of the platform. They target .NET 10
(net10.0).

    CodeBrix.WebPlatform.Core
        A plain .NET library with no web framework dependency. EVERY platform
        backend references it. It holds
          - the attributes a backend uses to declare its contract, and what
            it declares about itself (its request marker, the action that
            renews an expired session),
          - the standard error body (ApiProblem) and its codes,
          - the description of the frontend applications (their names and
            where each is served), which the frontend build and the backend
            share,
          - the registry of crate bundles: Rust crates that a NuGet package
            brings to the frontend (see CRATE BUNDLES),
          - the file sources: the interface of a named set of files that the
            backend serves to its frontend by file name, the one line that
            declares (and so registers) a source, and their registry (see
            FILE SOURCES),
          - the interface of the one class that lists the pages of the site
            for the sitemap and for prerendering, and the route tables the
            frontend build and the backend share (see ROBOTS.TXT AND THE
            SITEMAP, and PRERENDERED PAGES).

    CodeBrix.WebPlatform.Backend
        The ASP.NET Core plumbing every platform backend needs, in one
        services call and one pipeline call. It serves the frontend
        applications the frontend build wrote into the backend project's
        frontend-built/ folder (with the build's compressed copies, to a
        browser that accepts them) and the developer's own files in
        wwwroot/, sends a prerendered page for its address and a real 404 for
        an address that is no page's, answers
        what the platform's rules say about API errors, demands the
        backend's request marker, checks the Origin of hub requests and sends
        the security headers, and serves the file sources the backend
        declares (see FILE SOURCES). Every piece can be switched off. On
        request it
        also compresses the backend's own answers (off by default; see
        COMPRESSION). Referenced by
        the backend (it brings Core). It is the one package with ASP.NET Core
        code; Core still has none.

    CodeBrix.WebPlatform.BackendMapper
        A BUILD-TIME library. It reads the compiled backend (its metadata
        only; the backend is never run), finds every REST controller and
        SignalR hub, and writes the typed Rust client code the frontend calls
        them with. It REFUSES a backend whose contract is not fully declared,
        and lists every gap at once. It is referenced by the program that
        builds the application, never by the backend or the frontend, and it
        is not part of the built application.

    CodeBrix.WebPlatform.FrontendBuilder
        A BUILD-TIME library: the one a build PROGRAM calls to build the
        frontend applications. It checks the machine and says what is
        missing; it MATERIALIZES every frontend application (builds and maps
        the backend with BackendMapper, writes the generated client code, the
        shared Rust crate every platform frontend compiles in, the platform's
        Rust crates and those of the registered crate bundles, the cargo
        configuration and, when it is missing, the Tailwind stylesheet, so
        that plain cargo works offline); and it BUILDS the servable site of
        every application into the backend project's frontend-built/ folder,
        or SERVES one with hot reload, by running the Dioxus build tool (dx),
        with release builds shrunk by wasm-opt and given Brotli and gzip
        copies of the built files (see COMPRESSION) and, on request, the
        WebAssembly split
        into pieces that load when they are needed (see CODE SPLITTING), a
        robots.txt and a sitemap (see ROBOTS.TXT AND THE SITEMAP), and each
        public page's text in the HTML the server sends (see PRERENDERED
        PAGES). It carries the shared Rust crate (the one set-up call, the REST client,
        the SignalR client, the browser helpers and the other code every
        frontend needs) inside its assembly, and the
        platform's crates - every crate a platform frontend may use without
        adding its own, as crates.io published them but for a few that the
        platform changes and marks (web-sys, with its additive declarations
        released, among them; see THE PLATFORM'S CRATES) - as one
        archive beside it, with their third-party notices. Only a release
        build with a sitemap or prerendered pages runs code of the backend: a
        small program that comes with the package asks it, in a process of its
        own, which pages the site has, and while pages are prerendered the
        built backend runs for their data. Like BackendMapper it is
        referenced by the build program only and is not part of the built
        application.

    CodeBrix.WebPlatform.FrontendBuilder.<Platform> (five packages)
        BUILD-TIME host tools: the prebuilt dx and wasm-bindgen programs for
        ONE build machine (Linux x64 or ARM64, Windows x64, macOS on Apple
        Silicon or Intel), with their licence and notices files. The build
        program references the one for the machine it is built on; nothing
        is compiled or installed for them (no C compiler is needed).

The idea: nobody writes or maintains a contract document, and nobody writes
the frontend's API client by hand. The backend's controllers and hubs ARE the
contract; the frontend's client code is generated from them on every build.
The split: HOW to talk to a backend is the platform's (the shared crate); the
DESCRIPTION of a particular backend is generated on every build (BackendMapper);
only WHAT THE APPLICATION DOES with the answers is the application's code. The
platform supplies no interface components (forms, dialogs, toasts, icons) and
no session handling: those are the application's. The backend's PLUMBING -
serving the frontend applications, the standard error answers, the
cross-site checks, the security headers - is the platform's too (the Backend
package); the backend's controllers, hubs, sign-in and data are its own.


INSTALLATION
============

    dotnet add package CodeBrix.WebPlatform.Backend.ApacheLicenseForever
        (brings CodeBrix.WebPlatform.Core.ApacheLicenseForever)
    dotnet add package CodeBrix.WebPlatform.Core.ApacheLicenseForever
        (for a project of contract classes beside the backend)
    dotnet add package CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever
        (brings CodeBrix.WebPlatform.BackendMapper.ApacheLicenseForever)

IMPORTANT: the package ids carry the ".ApacheLicenseForever" suffix. There are
no packages named plain CodeBrix.WebPlatform.Core,
CodeBrix.WebPlatform.Backend, CodeBrix.WebPlatform.BackendMapper or
CodeBrix.WebPlatform.FrontendBuilder. The assembly names and root namespaces
are CodeBrix.WebPlatform.Core, CodeBrix.WebPlatform.Backend,
CodeBrix.WebPlatform.BackendMapper and CodeBrix.WebPlatform.FrontendBuilder.

Which project references what:

    the backend (the ASP.NET Core project)               Backend (it brings
                                                         Core)
    every other project that holds contract classes      Core
      or hub client interfaces
    the program that builds the frontend                 FrontendBuilder (it
                                                         brings BackendMapper
                                                         and Core), and the
                                                         host-tools package
                                                         for the machine
    the frontend applications (Rust)                     none; they get Rust
                                                         source and the
                                                         platform's crates,
                                                         below

A backend may leave the Backend package out and write that plumbing itself
(see THE PLATFORM RULES); it then references Core alone.

NuGet dependencies:
    Core            none. It uses only the .NET base class library.
    Backend         CodeBrix.WebPlatform.Core.ApacheLicenseForever and
                    CodeBrix.TomlParse.BsdLicenseForever (it reads the
                    frontend manifest), and the ASP.NET Core shared
                    framework (a framework reference, as in every backend).
    BackendMapper   CodeBrix.WebPlatform.Core.ApacheLicenseForever,
                    CodeBrix.Templating.BsdLicenseForever (the template
                    engine the Rust code is written with) and
                    System.Reflection.MetadataLoadContext.
    FrontendBuilder CodeBrix.WebPlatform.Core.ApacheLicenseForever,
                    CodeBrix.WebPlatform.BackendMapper.ApacheLicenseForever,
                    CodeBrix.WebPlatform.WasmShrink.ApacheLicenseForever (the
                    wasm-opt program, copied beside the build program),
                    CodeBrix.LibGit2.MitLicenseForever (the libgit2 library dx
                    needs to start; see DX NEEDS libgit2) and
                    CodeBrix.RustTools.MitLicenseForever (Rust toolchain
                    detection, Cargo.toml reading).

THE HOST-TOOLS PACKAGE. The dx, wasm-bindgen and Tailwind programs a build
runs are NOT in FrontendBuilder: they are native programs, one package per
build platform. The build program references the one for the machine it is
built on:

    Linux x64             CodeBrix.WebPlatform.FrontendBuilder.LinuxX64
    Linux ARM64           CodeBrix.WebPlatform.FrontendBuilder.LinuxArm64
    Windows x64           CodeBrix.WebPlatform.FrontendBuilder.WindowsX64
    macOS, Apple Silicon  CodeBrix.WebPlatform.FrontendBuilder.MacOSArm64
    macOS, Intel          CodeBrix.WebPlatform.FrontendBuilder.MacOSX64
                          (each id ends in .ApacheLicenseForever)

Each copies its programs beside the build program, as
frontend-tools/<rid>/dx[.exe] and frontend-tools/<rid>/wasm-bindgen[.exe]
(rid = linux-x64, linux-arm64, win-x64, osx-arm64, osx-x64). Each depends on
CodeBrix.WebPlatform.Styling.Tailwind4.<Platform>.MitLicenseForever (same
platform names), which copies the standalone Tailwind program beside them as
tailwind/<rid>/tailwindcss[.exe] - so Tailwind is never installed (see
FRONTENDBUILDER API REFERENCE: THE PACKAGED TAILWIND). Those five are
the ONLY machines a platform application can be built on. A build program
without the package can name its own dx and wasm-bindgen in the options
instead (see FRONTENDBUILDER API REFERENCE: HOST TOOLS).

WHICH ONE TO ADD. The package of the machine that BUILDS and runs the build
program - not of the server the site is deployed to. A build program that is
built on more than one kind of machine names all five, each for its own
platform, so that it restores everywhere:

    <ItemGroup Condition="$([MSBuild]::IsOSPlatform('Linux')) And
        '$([System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture)' == 'X64'">
      <PackageReference Include="CodeBrix.WebPlatform.FrontendBuilder.LinuxX64.ApacheLicenseForever" Version="..." />
    </ItemGroup>
    (and the same with 'Linux' / 'Arm64' -> LinuxArm64, 'Windows' / 'X64' ->
    WindowsX64, 'OSX' / 'Arm64' -> MacOSArm64, 'OSX' / 'X64' -> MacOSX64)

Use the same version for FrontendBuilder and the host-tools package (they
are published together), and the same release for the backend's Backend and
Core (the backend reads the manifest the frontend build writes, and the
generated code is written against Core's attributes). CheckPrerequisitesAsync
says which package the programs came from, or which one to add.

THE PLATFORM'S CRATES come with FrontendBuilder itself: the package copies
them beside the build program as frontend-crates/platform-crates.zip (one
archive) with frontend-crates/THIRD-PARTY-NOTICES-PlatformCrates.txt.
MaterializeAsync writes them into the frontend (see THE PLATFORM'S CRATES).
The package copies one more folder beside the build program:
frontend-page-list/, a program the library starts by itself. Keep both folders
when you copy the build program somewhere else.

Requirements for BackendMapper at build time: the .NET runtime it runs on must
have the ASP.NET Core shared framework installed beside it (it is, wherever the
backend itself can run or be built), so that the backend's references can be
resolved. Nothing native, no OS restrictions.

What a developer installs to BUILD a platform application (FrontendBuilder
checks all of it and says what is missing; it installs nothing):
    - the .NET SDK (the libraries target net10.0);
    - Rust (rustup), FrontendRequirements.MinimumRustVersion or later, with
      the WebAssembly target: `rustup target add wasm32-unknown-unknown`.
      Nothing in the platform compiles C code, and the platform's crates
      need no network access; Rust itself needs the system linker it asks
      for when it is installed (build scripts and macros are linked for the
      build machine): build-essential on Linux, the Xcode Command Line Tools
      on macOS, the Visual Studio Build Tools' "Desktop development with
      C++" on Windows.
Everything else arrives with the packages - the standalone Tailwind program
too: the host-tools package of the build machine depends on the
CodeBrix.WebPlatform.Styling.Tailwind4.<Platform>.MitLicenseForever package,
which puts it beside the build program (see HOST TOOLS). Tailwind is NOT
installed, and one installed on the machine is never used; nothing here uses
Node.js.

License: Apache-2.0 (every package). XML documentation ships with each. The
third-party code the packages carry keeps its own licence; see NOTICES FOR A
BUILT SITE and the THIRD-PARTY-NOTICES.txt in each package.


KEY NAMESPACES / USINGS
=======================

    using CodeBrix.WebPlatform.Core.Mapping;
        // WireRequiredAttribute, WireOptionalAttribute, WireTypeAttribute,
        // WireFileAttribute, WireIgnoreAttribute, WireHubAttribute,
        // WireRequestMarkerAttribute, WireSessionRefreshAttribute,
        // WireFileSourceAttribute, FileSourceAccess

    using CodeBrix.WebPlatform.Core.Problems;
        // ApiProblem, ApiProblemCodes

    using CodeBrix.WebPlatform.Core.Applications;
        // FrontendApplication, FrontendApplicationSet, FrontendManifest,
        // BuiltFrontend, FrontendAddressMatch

    using CodeBrix.WebPlatform.Core.Pages;
        // ISitePages, SitePage, SitePageAddress

    using CodeBrix.WebPlatform.Core.PreRendering;
        // PreRenderedPages, PreRenderingStart

    using CodeBrix.WebPlatform.Core.Routes;
        // FrontendRouteTable, FrontendRoute, FrontendRouteMatch,
        // FrontendRouteArea, FrontendRouteSegment, FrontendRouteSegmentKind,
        // FrontendRouteDeclaration, FrontendRouteMarking, FrontendRobotsRule

    using CodeBrix.WebPlatform.Core.Crates;
        // CrateBundle, CrateBundles

    using CodeBrix.WebPlatform.Core.FileSources;
        // IFileSource, FileSourceFile, FileSourceRegistry,
        // RegisteredFileSource

    using CodeBrix.WebPlatform.Backend;
        // AddPlatformBackend, UsePlatformBackend (extension methods),
        // PlatformBackendOptions, PlatformBackendPaths, ResponseCompression,
        // FrontendFilePrecedence, PlatformBackendStart

    using CodeBrix.WebPlatform.Backend.Problems;
        // ApiProblems, ApiProblemWriter, ApiProblemResult,
        // InvalidModelStateResponse

    using CodeBrix.WebPlatform.Backend.Applications;
        // FrontendManifestReader, FrontendManifestException

    using CodeBrix.WebPlatform.BackendMapper;
        // BackendMapper, BackendMapOptions, BackendMapException,
        // MappingProblem

    using CodeBrix.WebPlatform.BackendMapper.Model;
        // BackendMap, RestController, RestEndpoint, EndpointParameter,
        // ParameterSource, RouteSegment, HubMap, HubMethod, HubMethodKind,
        // HubMessage, HubArgument, WireType, WireTypeKind, WireStruct,
        // WireField, WireEnum, WireEnumMember, FileSourceMap

    using CodeBrix.WebPlatform.BackendMapper.TypeMapping;
        // RustTypeMap, RustType

    using CodeBrix.WebPlatform.BackendMapper.Rust;
        // RustClientGenerator, RustClientOptions, RustTemplates,
        // GeneratedFile

    using CodeBrix.WebPlatform.FrontendBuilder;
        // PlatformFrontend, PlatformFrontendOptions, FrontendConfiguration,
        // FrontendRequirements, MaterializeResult, FrontendBuildResult,
        // FrontendBuildException, FrontendCompression,
        // FrontendCompressionResult, CompressedFile, FrontendSiteFiles,
        // FrontendSitemapFile, FrontendPreRenderingResult,
        // FrontendSkippedPage, FrontendSkipReason

    using CodeBrix.WebPlatform.FrontendBuilder.Applications;
        // FrontendApplicationOptions, FrontendManifestWriter

    using CodeBrix.WebPlatform.FrontendBuilder.Stylesheet;
        // StylesheetOutcome

    using CodeBrix.WebPlatform.FrontendBuilder.Prerequisites;
        // PrerequisiteReport, PrerequisiteItem, PrerequisiteKind,
        // PrerequisiteStatus, WasmOptSource

    using CodeBrix.WebPlatform.FrontendBuilder.Tools;
        // HostTools, HostToolsSource

    using CodeBrix.WebPlatform.FrontendBuilder.Crates;
        // PlatformCrates, CrateMode, CrateBundleOutcome

    using CodeBrix.WebPlatform.FrontendBuilder.SharedCrate;
        // SharedRustCrate, SharedRustFile

THE ENUM ResponseCompression (CodeBrix.WebPlatform.Backend) is named like
ASP.NET Core's namespace Microsoft.AspNetCore.ResponseCompression; a `using`
of that namespace does not clash with it (a using brings in types, not the
namespace's name), so `ResponseCompression.FileAnswers` works as written.

NAME CLASH TO KNOW ABOUT: the static class BackendMapper has the same name as
its namespace. Inside a file that has `using CodeBrix.WebPlatform.BackendMapper;`
write `BackendMapper.Map(...)` as usual; from a namespace that itself contains
the word, qualify it: `CodeBrix.WebPlatform.BackendMapper.BackendMapper.Map`.


THE PLATFORM RULES
==================

BackendMapper reads metadata. Whatever a backend configures at run time (in
Program.cs) is invisible to it. So a platform backend follows these rules; the
mapper enforces the ones it can see and the generated client code assumes the
rest.

  JSON
    * camelCase property names on the wire, always (the ASP.NET Core and
      SignalR defaults). Do not change the serializer's naming policy.
    * An enum is written as its number unless the enum TYPE carries
      [JsonConverter(typeof(JsonStringEnumConverter))], in which case it is
      written as the member's name. Do not register an enum converter globally.
    * [JsonPropertyName] and [JsonIgnore] on a property are honoured.

  ROUTING
    * Attribute routing only: [Route] on the controller, [HttpGet] / [HttpPost]
      / [HttpPut] / [HttpDelete] / [HttpPatch] on each action. Conventional
      routes cannot be seen.
    * Every controller has [ApiController].
    * One HTTP method attribute and one route per action.

  WHO MAY CALL
    * Every action is covered by [Authorize] or [AllowAnonymous], on the
      action or on its controller. Every hub class carries one of them. Every
      [assembly: WireFileSource] line states it (FileSourceAccess.Authorize
      or FileSourceAccess.AllowAnonymous; see FILE SOURCES). A global
      authorization filter or fallback policy cannot be seen and does not
      count.

  ANSWERS
    * Every action declares its success answer (see DECLARING A REST ACTION).
    * Every error answer is an ApiProblem written as application/problem+json,
      including the ones ASP.NET Core produces by itself (a malformed body, an
      unknown /api route). The one exception: a 401 that means "not signed in"
      or "the session has ended" has an EMPTY body.
    * A request that changes state (anything but GET/HEAD) is refused unless
      it carries the X-Requested-With header with the application's value.
      The backend DECLARES that value once, [assembly: WireRequestMarker],
      and the check (the Backend package's, or the backend's own) reads it
      back from there (see below); the generated client code sends it.

  SIGN-IN
    * A backend with any action or hub that needs sign-in declares its
      request marker ([assembly: WireRequestMarker]) and marks the one action
      that renews an expired session ([WireSessionRefresh]): a POST anyone may
      call ([AllowAnonymous]) that takes nothing and answers 401 (empty body)
      when the session cannot be renewed. A backend where nothing needs
      sign-in needs neither for BackendMapper. (The Backend package's
      X-Requested-With check is on by default and needs a marker even then:
      declare one anyway, or switch the check off - see BACKEND API
      REFERENCE: THE OPTIONS.)

  HUBS
    * Every hub derives from Hub<TClient> with an interface that names each
      message it sends, and carries [WireHub("/path")].

The ANSWERS come from ASP.NET Core code, and the Backend package has all of
it: a backend that makes its two calls (builder.Services.AddPlatformBackend
and app.UsePlatformBackend, see BACKEND API REFERENCE) gets the problem
bodies for what the framework answers by itself, the model-binding answer,
the unknown-API answer, the X-Requested-With check, the hub Origin check, the
security headers and the serving of the frontend applications. A backend may
still write any of it itself (switch that piece off in the options) or leave
the package out altogether. Core itself has no web framework dependency.


SEVERAL FRONTEND APPLICATIONS
=============================

A platform application has ONE backend and ONE OR MORE frontend
applications. Each frontend application is a separate Dioxus application:
its own Rust crate, in its own folder, with its own Cargo.toml, Cargo.lock,
Dioxus.toml and pages. They all share the backend, the generated client code
(it is written into every one of them), the platform's crates and the crate
bundles, and the one build program and build. A developer who wants
different backends makes separate platform applications.

THE DEFAULT APPLICATION. The application that is given NO name is the
default application. Its internal name is "app" (FrontendApplication
.DefaultName) and it is served at the site root - https://host/ - which is
what a platform application with one frontend application normally has. At
most one application has no name, and no application can be NAMED "app".

A NAMED APPLICATION is served below its name: "sales" at https://host/sales
and every address below it. That goes for the only application too, if the
developer names it. Inside an application its routes are written from its
own root (#[route("/")] is https://host/sales/ for "sales"); the build gives
dx the name as the base path, so the router and the assets follow it.

THE NAME RULES. A name is lowercase letters (a-z), digits and hyphens; it
starts with a letter, does not end with a hyphen, and has at most 40
characters (FrontendApplication.MaximumNameLength). "api" and "assets" are
the platform's. Capitals are REFUSED, not lowered: the name is the address
and the folder, exactly. FrontendApplication.DescribeNameProblem(name) says
what is wrong with a name, or null.

WHEN EVERY APPLICATION HAS A NAME, nothing of the platform's is at the site
root: "/" answers the developer's own wwwroot/index.html if there is one,
and 404 otherwise. Any address outside every application is 404 too (there
is no site-wide fallback).

EVERYTHING IS SHARED. Moving between applications is a FULL PAGE LOAD (each
is its own WebAssembly): link to another application with a plain anchor,
a { href: "/admin", "Admin" }, not with the router's Link. The API (/api) is
the same for all of them, and so is the session cookie: the cookie a sign-in
in one application sets is sent by the others too (what each application
shows about the session is its own code).

How the build program lists the applications: FRONTENDBUILDER API
REFERENCE (PlatformFrontendOptions.Applications). How the backend serves
them: BACKEND: HOW THE FRONTEND APPLICATIONS ARE SERVED.


CORE API REFERENCE: THE CONTRACT ATTRIBUTES
===========================================

All in CodeBrix.WebPlatform.Core.Mapping. They are read by BackendMapper and
have no effect at run time (except WireHubAttribute.GetPath and
WireRequestMarkerAttribute.GetValue, which the backend calls itself).

[WireRequired] / [WireOptional]
-------------------------------
Targets: class, struct, interface, method, property, parameter, return value.

A .NET reference type (string, a class, a collection) says nothing about
whether it can be null, but the Rust code must hold either `T` or `Option<T>`.
So EVERY reference-type property, parameter and return value of the contract
needs one of the two. The NEAREST declaration wins:

    1. on the property / parameter / return value itself, otherwise
    2. on the method, otherwise
    3. on the declaring class or interface.

The practical way: put [WireRequired] on each contract class and each hub
client interface, and [WireOptional] on the few members that may be null.

    [WireRequired]
    public sealed class Client
    {
        public Guid Id { get; set; }             // value type: always present
        public string Name { get; set; }         // required (from the class)
        [WireOptional]
        public string Notes { get; set; }        // Option<String> in Rust
        public decimal? HourlyRate { get; set; } // nullable value: optional
    }

Value types need neither attribute: `int` is always present, `int?` is
optional. ONE SPECIAL CASE: [WireRequired] placed DIRECTLY on a nullable
value-type property or parameter declares that the frontend always sends the
value even though the backend accepts null (typically so that it can answer a
missing value with its own validation message):

    [WireRequired]
    public Guid? ProjectId { get; set; }         // Rust: project_id: String

A declaration on the method or class does not have that effect.

What does NOT need a marker: the items of a list and the values of a
dictionary (always present), a request body parameter, a route parameter, the
success answer of a REST action.

Return value of a hub method: `[return: WireOptional]`, or the method/class
default.

[WireType("RustType")]
----------------------
Targets: property, parameter, return value. Overrides the Rust type for ONE
value.

    [WireType("Money", Import = "crate::money::Money",
              With = "crate::money::as_text")]
    public decimal Amount { get; set; }

    RustType   the type as written in the generated code
    Import     the path the generated code imports it from (optional)
    With       the module that reads/writes it as JSON, serde's `with`
               (optional)

For an application-wide change use RustTypeMap instead (below).

[WireFile] / [WireFile(CanSeek = true)]
---------------------------------------
Target: method (a REST action). The action's answer is a file, not JSON. The
action must answer GET, reads no body and needs no declared response type.
The generated code gets THREE functions for it, with the same arguments (and
two more with CanSeek, below):
  <name>_url(..) -> String
      BUILDS THE ADDRESS; the frontend hands it to the browser to download or
      show (browser::navigate).
  <name>_bytes(..).await -> ApiResult<Vec<u8>>
      FETCHES THE FILE for the frontend's own code (model data, glyph data,
      any binary blob), through the shared REST client like every other
      generated call: the session refresh and retry for an action that needs
      sign-in, and an error answer (the standard JSON problem body) as an
      ApiError. The whole answer is read into memory before it is returned.
      THE BROWSER'S CACHE: <name>_bytes asks with the fetch cache mode
      "no-cache" - the browser may keep the answer and asks the server every
      time whether it changed (If-None-Match with the stored ETag), so an
      unchanged file costs a 304 instead of a download. The backend's own
      answer decides: what its Cache-Control allows is kept, an answer with
      Cache-Control: no-store never is. An action that answers private data
      (one user's file) should answer Cache-Control: no-store. Every other
      generated call is sent "no-store" and never stored.
  <name>_stream(..).await -> ApiResult<ByteStream>
      FETCHES THE FILE AS IT ARRIVES: the same request as <name>_bytes
      (client::send_stream), but the body is handed over in pieces as they
      come in, so a long file (a music track) can be used before it has all
      downloaded and is never held in memory whole. The status, the session
      refresh and an error answer are settled before the stream is returned.
CanSeek = true says that PARTS of the file may be requested. The backend
library then answers range requests for the file the action returns (see
FILES WHOSE PARTS MAY BE REQUESTED below), and the generated code gets two
more functions:
  <name>_range(.., range: ByteRange).await -> ApiResult<FilePart>
      READS ONE PART of the file (client::send_range): ByteRange::Span
      { start, length }, ByteRange::From { start } (to the end) or
      ByteRange::Last { length } (the last bytes of the file). The FilePart
      holds the bytes, where they start in the file and the size of the WHOLE
      file.
  <name>_stream_from(.., offset: u64).await -> ApiResult<ByteStream>
      FETCHES THE FILE FROM A BYTE OFFSET to its end, as it arrives
      (client::send_stream_from).
  The extra argument comes last; when a route or query value of the action
  already has the name range or offset, it is range_2 / offset_2. The client
  types (ByteRange, ByteStream, FilePart) are in
  codebrix_webplatform::api::client, whose documentation of them says what
  they promise (the cache, the error when a server answers the whole file
  instead of the part). The generated code names them through that module
  (client::ByteStream, client::ByteRange, client::FilePart) and does not
  import them, so a contract type of the backend's with one of those names
  (a class FilePart) keeps its own meaning in the generated code.
All these names are taken, so no other action of the same controller may be
named <Name>Url, <Name>Bytes or <Name>Stream, nor, with CanSeek, <Name>Range
or <Name>StreamFrom; BackendMapper reports such a clash as a problem.
WHEN UPGRADING from a platform without the file functions: every [WireFile]
action <Name> now also takes <Name>Stream (and, with CanSeek, <Name>Range and
<Name>StreamFrom). A controller that already has an action of such a name
beside the [WireFile] one gets that mapping problem: rename one of the two.
With the backend's CompressResponses = FileAnswers, the answers of [WireFile]
actions - and nothing else - are compressed as they are sent (see
COMPRESSION, and THE RISK there); a CanSeek action's answers never are.

    // in MeshesController ([Route("api/meshes")], [Authorize])
    [HttpGet("{id:guid}/data.bin")]
    [WireFile]
    public async Task<IActionResult> Data(Guid id, CancellationToken token)
    {
        byte[] data = await _store.ReadAsync(id, token);
        return data == null
            ? new ApiProblemResult(ApiProblems.NotFound())
            : File(data, "application/octet-stream");
    }

    // frontend (Rust): read it ...
    use crate::generated::api::meshes;
    let data: Vec<u8> = meshes::data_bytes(&id).await.map_err(|e| e.message())?;
    // ... or let the browser download it
    codebrix_webplatform::browser::navigate(&meshes::data_url(&id));

    // A file whose parts may be requested (in TracksController,
    // [Route("api/tracks")], [Authorize]):
    [HttpGet("{id:guid}/audio.ogg")]
    [WireFile(CanSeek = true)]
    public IActionResult Audio(Guid id)
    {
        StoredTrack track = _store.Find(id);
        // Ranges: nothing to do. The ETag (Microsoft.Net.Http.Headers) lets
        // the frontend tell a file that changed between two of its parts.
        return track == null
            ? new ApiProblemResult(ApiProblems.NotFound())
            : PhysicalFile(track.Path, "audio/ogg", null,
                  new EntityTagHeaderValue($"\"{track.Version}\""));
    }

    // frontend (Rust):
    use crate::generated::api::tracks;
    use codebrix_webplatform::api::client::ByteRange;
    let end = tracks::audio_range(&id, ByteRange::Last { length: 65536 })
        .await?;
    // end.total_size: the size of the whole file
    let mut stream = tracks::audio_stream_from(&id, 1_000_000).await?;
    while let Some(piece) = stream.next().await { let bytes = piece?; /* .. */ }

[WireIgnore]
------------
Targets: class, method, property. Leaves a controller, hub, action, hub method
or property out of the generated code entirely. Use it for what the frontend
never calls: a health probe, a catch-all "no such route" controller of the
backend's own (the Backend package answers unknown /api addresses without
one).

[WireHub("/path")]
------------------
Target: class (a hub). Declares the path the hub is served at. The frontend
connects to it, and the backend maps the hub at the SAME path by reading it
back, so the two cannot drift apart:

    public static string WireHubAttribute.GetPath(Type hubType)
        // throws ArgumentNullException (null), InvalidOperationException
        // (no attribute, or a path that does not start with '/')

    app.MapHub<ClockHub>(WireHubAttribute.GetPath(typeof(ClockHub)));

[assembly: WireRequestMarker("value")]
--------------------------------------
Target: the backend ASSEMBLY (the one BackendMapper reads), once. Declares the
value the backend demands in X-Requested-With on every request that changes
state. The generated client code sends it (REST calls and the SignalR
negotiate request), and the check reads it back, so the two cannot drift
apart. The Backend package's check reads it by itself (from the backend's
assembly); a backend that writes its own check calls GetValue:

    [assembly: WireRequestMarker("MyApp")]    // e.g. in WireDeclarations.cs

    public const string WireRequestMarkerAttribute.HeaderName;
        // "X-Requested-With"
    public static string WireRequestMarkerAttribute.GetValue(Assembly assembly)
        // throws ArgumentNullException (null), InvalidOperationException
        // (no attribute, or a value that is not valid)
    public static bool WireRequestMarkerAttribute.IsValidValue(string value)
        // visible ASCII, single spaces inside, at most 100 characters

    // in a check of the backend's own (not needed with the Backend package):
    static readonly string Marker =
        WireRequestMarkerAttribute.GetValue(typeof(Program).Assembly);

Required when anything of the backend needs sign-in; BackendMapper reports
its absence (or a value that is not valid) as a problem.

[WireSessionRefresh]
--------------------
Target: method (a REST action), exactly one in the backend. Marks the action
that renews an expired session. It must answer POST, be [AllowAnonymous],
take nothing (no route values, query values or body), and answer 401 with an
empty body when the session cannot be renewed; BackendMapper reports each of
those it can see, and more than one marked action. Its success answer (a body
or none) is handed to the application (see THE ONE SET-UP CALL). Required
when anything of the backend needs sign-in.

    [HttpPost("refresh")]
    [AllowAnonymous]
    [WireSessionRefresh]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(CancellationToken token)


CORE API REFERENCE: THE STANDARD ERROR BODY
===========================================

CodeBrix.WebPlatform.Core.Problems

    public sealed class ApiProblem
    {
        public const string ContentType = "application/problem+json";
        public string Title  { get; set; }   // a sentence fit to show the user
        public int    Status { get; set; }   // the HTTP status code
        public string Code   { get; set; }   // stable, machine-readable
        public IDictionary<string, string[]> Errors { get; set; }
            // messages per camelCase field name; left out of the JSON when null
    }

    public static class ApiProblemCodes
    {
        ValidationFailed     = "validation_failed"        // 400
        MissingRequestHeader = "missing_request_header"   // 400
        InvalidCredentials   = "invalid_credentials"      // 401, with a body
        Forbidden            = "forbidden"                // 403: the caller is
                                                          // known but may not
                                                          // do this
        ForbiddenOrigin      = "forbidden_origin"         // 403: a hub request
                                                          // not from a page of
                                                          // this site
        NotFound             = "not_found"                // 404
        Conflict             = "conflict"                 // 409
        RateLimited          = "rate_limited"             // 429
        Offline              = "offline"                  // 503: the backend
                                                          // is offline (for
                                                          // maintenance) while
                                                          // its offline file is
                                                          // in place (see THE
                                                          // OFFLINE FILE)
        ServerError          = "server_error"             // any 5xx that
                                                          // carries no code of
                                                          // its own
    }

An application adds codes of its own beside these. Serialize ApiProblem with
JsonSerializerOptions.Web (camelCase):

    {"title":"One or more fields are invalid.","status":400,
     "code":"validation_failed","errors":{"email":["Enter a valid email."]}}

The frontend's shared error type (ApiError, below) reads exactly this shape.
The Backend package builds the standard ones (ApiProblems, see BACKEND API
REFERENCE: THE ERROR BODIES).


CORE API REFERENCE: FRONTEND APPLICATIONS
=========================================

CodeBrix.WebPlatform.Core.Applications. The names and places of the frontend
applications (see SEVERAL FRONTEND APPLICATIONS), shared by the frontend
build and the backend. A build program normally names its applications with
FrontendApplicationOptions (FrontendBuilder) and a backend normally reads
them from the manifest (Backend); these types are what both pass around.

    public sealed class FrontendApplication : IEquatable<FrontendApplication>
    {
        public const string DefaultName = "app";       // the one with no name
        public const int MaximumNameLength = 40;
        public static FrontendApplication Default { get; }   // at the site root
        public static FrontendApplication Named(string name);
            // ArgumentException when the name breaks a rule (the message
            // says which)
        public static FrontendApplication FromName(string name);
            // null or empty: Default; otherwise Named(name)
        public static string DescribeNameProblem(string name);
            // what is wrong with a name, as a sentence; null when it is fine
        public string Name { get; }        // DefaultName for the default one
        public bool IsDefault { get; }
        public string BasePath { get; }    // first address segment: "" for
                                           // the default one, else the name
        public string Folder { get; }      // its folder below frontend-built/:
                                           // "" (that folder), else the name
        public override string ToString(); // "sales", "app (site root)"
    }

    public sealed class FrontendApplicationSet
        : IReadOnlyList<FrontendApplication>
    {
        public FrontendApplicationSet(
            IEnumerable<FrontendApplication> applications);
            // ArgumentNullException; ArgumentException: none, a name twice,
            // more than one default application
        public FrontendApplicationSet(
            IEnumerable<FrontendApplication> applications,
            IReadOnlyDictionary<string, FrontendRouteTable> routeTables);
            // with route tables by application name (see ROUTE TABLES AND
            // PRERENDERED PAGES); an application without one is not in it
        public static FrontendApplicationSet FromNames(
            IEnumerable<string> names);
            // null or empty entry = the default application
        public static FrontendApplicationSet SingleDefault { get; }
            // one application, the default one
        public FrontendApplication Default { get; }   // null when every
                                                      // application has a name
        public IReadOnlyList<FrontendApplication> Named { get; }
        public FrontendApplication Find(string name); // null/"" = the default
                                                      // one; null when absent
        public FrontendApplication this[int index] { get; }
        public int Count { get; }
        public FrontendRouteTable GetRouteTable(
            FrontendApplication application);     // null when none is recorded
        public FrontendAddressMatch Match(string address);
            // the application an address of the site belongs to and the route
            // it leads to there; null when it is no application's (below
            // /api or /assets, for one)
    }

    public sealed class FrontendAddressMatch
    {
        public FrontendApplication Application { get; }
        public string AddressInApplication { get; }   // without its name
        public FrontendRouteTable RouteTable { get; } // null when not recorded
        public FrontendRouteMatch Route { get; }      // null: no route takes it
                                                      // (or no route table)
    }

    public static class BuiltFrontend
    {
        public const string FolderName = "frontend-built";
            // the folder, in the backend project's folder (the backend's
            // content root), that the frontend build writes the built
            // applications into and the backend serves them from. The name
            // is fixed (no option); the folder is build output (see GIT:
            // WHAT IS BUILD OUTPUT, and THE BUILT FRONTEND FOLDER AND
            // wwwroot/).
    }

    public static class FrontendManifest
        // the names of the file the frontend build writes at the top of
        // frontend-built/ for the backend: FileName =
        // "codebrix-frontends.toml", and the names used inside it. What it
        // is for: BACKEND: HOW THE FRONTEND
        // APPLICATIONS ARE SERVED. Its layout is the platform's business:
        // never write or edit the file yourself.


CORE API REFERENCE: THE SITE'S PAGES
====================================

CodeBrix.WebPlatform.Core.Pages. How a backend says which pages its site has,
for the sitemap and for prerendering (see ROBOTS.TXT AND THE SITEMAP, THE PAGE
CLASS, for how the build uses it).

    public interface ISitePages              // implemented by ONE small class
    {                                        // of the backend: the page class
        IEnumerable<SitePage> ListPages();   // may use yield return; empty for
                                             // none, never null
    }

    public sealed record SitePage(string Address,
        DateTimeOffset? LastChanged = null);
        // Address: from the site's root ("/articles/7"; "/sales/orders/7" in
        // the application "sales"), without "https://..."; percent-encoded or
        // not. LastChanged: when the page's CONTENT changed, or null; never
        // the time of the build

    public static class SitePageAddress      // the one written form of a page's
    {                                        // address
        public static string Normalize(string address, out string problem);
            // the address without query, hash and a slash at the end, and
            // percent-encoded; or null, and why it can be no page's (a clause
            // without a full stop). What the build judges an address with:
            // use it to test a page class
        public static string OfRoute(FrontendRoute route, out string problem);
            // the address of a route without a dynamic segment
    }


CORE API REFERENCE: ROUTE TABLES AND PRERENDERED PAGES
======================================================

What the frontend build and the backend share about the pages of the frontend
applications. An application needs none of it to use the features; a test or a
tool may.

CodeBrix.WebPlatform.Core.PreRendering:

    public static class PreRenderedPages     // the documents in frontend-built/
    {
        public const string FolderName;      // "_codebrix-prerendered", in
                                             // each application's folder
        public const string ListFileName;    // "pages.txt", in that folder:
                                             // the addresses of the prerendered
                                             // pages, one a line
        public const string FileExtension;   // ".html"
        public static IReadOnlyList<string> ReadList(
            string builtFrontendDirectory, FrontendApplication application);
            // that list: addresses from the site's root, percent-encoded;
            // empty when the application has no prerendered pages.
            // builtFrontendDirectory is frontend-built/ itself
        public static string GetListFile(FrontendApplication application);
        public static string GetFolder(FrontendApplication application);
        public static string GetFile(FrontendApplication application,
            string address);
            // paths relative to frontend-built/. GetFile: the document of a
            // page, address relative to the application; null when a page at
            // that address can have none
        public static string DescribeAddressProblem(string address);
            // why it can have none, as a sentence, or null
        public static bool IsInFolder(string relativePath);
        public static bool Remove(string builtFrontendDirectory,
            FrontendApplication application);
    }

    public static class PreRenderingStart    // what the build says to the
    {                                        // backend it starts; a backend's
        public const string AddressVariable; // own code asks
        public const string ReadyPath;       // PlatformBackendStart instead
    }

CodeBrix.WebPlatform.Core.Routes: the ROUTE TABLE of an application, its routes
in the order in which its router tries them, with the markings of the Sitemap
derive worked out. A release build reads it from the compiled frontend and
records it in the manifest; FrontendManifestReader hands it over in the set of
applications.

    public sealed class FrontendRouteTable
    {
        public FrontendRouteTable(IEnumerable<FrontendRouteDeclaration> routes,
            IEnumerable<string> signedInAreas = null,
            IEnumerable<string> preRenderOffAreas = null);
            // ArgumentException with every line of DescribeProblems
        public static IReadOnlyList<string> DescribeProblems(...);   // same
        public IReadOnlyList<FrontendRoute> Routes { get; }     // redirects too
        public IReadOnlyList<FrontendRouteArea> SignedInAreas { get; }
        public IReadOnlyList<FrontendRouteArea> PreRenderOffAreas { get; }
        public FrontendRouteMatch Match(string address);
            // the route an address leads to, relative to the application, as a
            // browser sends it; null when none takes it. Letter for letter; it
            // does not know which texts a dynamic segment accepts
    }
    public sealed class FrontendRoute        // Text, Name, Segments, IsDynamic,
                                             // IsCatchAll, TakesEveryAddress
                                             // (/:..rest), IsRedirect,
                                             // IsInSignedInArea, IsListed,
                                             // IsPreRendered, Robots
                                             // (FrontendRobotsRule),
                                             // Declaration
    public sealed class FrontendRouteMatch   // Route, IsInSignedInArea,
                                             // IsListed, IsPreRendered: of this
                                             // ONE address
    public sealed class FrontendRouteDeclaration   // Text, Name, Marking
                                             // (FrontendRouteMarking: None,
                                             // Include, LeaveOut, Disallow),
                                             // PreRenderOff, IsRedirect
    public sealed class FrontendRouteArea    // Text, Segments
    public sealed class FrontendRouteSegment // Kind (FrontendRouteSegmentKind:
                                             // Fixed, Dynamic, CatchAll), Text


CORE API REFERENCE: CRATE BUNDLES
=================================

CodeBrix.WebPlatform.Core.Crates. How a NuGet package brings Rust crates of
its own to a platform frontend (see CRATE BUNDLES for the whole mechanism).

    public sealed class CrateBundle
    {
        public CrateBundle(string name, string packageName,
            string packageVersion, Func<Stream> openArchive);
            // name: short, unique among the bundles of one build;
            // packageName / packageVersion: named in error messages;
            // openArchive: opens the zip of crates, called each time the
            // build needs it (the caller disposes the stream).
            // ArgumentException (a blank text), ArgumentNullException
        public string Name { get; }
        public string PackageName { get; }
        public string PackageVersion { get; }
        public string Origin { get; }      // "<package> <version>"
        public Stream OpenArchive();       // InvalidOperationException when
                                           // the function gave no stream
    }

    public static class CrateBundles
    {
        public static void Register(CrateBundle bundle);
            // the same bundle again (same name, package and version) does
            // nothing; the same NAME from another package or another version
            // of it throws InvalidOperationException
        public static IReadOnlyList<CrateBundle> Registered { get; }
            // a copy, in registration order
    }


CORE API REFERENCE: FILE SOURCES
================================

CodeBrix.WebPlatform.Core.FileSources (the interface, a file, the registry)
and CodeBrix.WebPlatform.Core.Mapping (the declaration). What a file source is,
how it is declared, served and fetched: FILE SOURCES.

    public interface IFileSource
    {
        IReadOnlyList<FileSourceFile> ListFiles();
            // every file, in the order the source wants them listed; each
            // name once
        FileSourceFile FindFile(string name);
            // the file of exactly that name (ordinal), or null. It has a
            // DEFAULT body that looks through ListFiles(); a source with many
            // files gives a quicker one
        ValueTask<Stream> OpenReadAsync(string name,
            CancellationToken cancellationToken);
            // a READABLE, SEEKABLE stream at its start, of exactly the file's
            // Length; null when there is no such file. The caller disposes it
    }

    public sealed class FileSourceFile
    {
        public const int MaximumNameLength = 1024;
        public FileSourceFile(string name, string contentType, long length,
            string etag, DateTimeOffset? lastModified = null);
            // ArgumentException: a name DescribeNameProblem refuses, a
            // content type that is not type/subtype on one line, an etag that
            // is not a strong tag of visible ASCII (1 to 256 characters,
            // quoted or not; W/"..." is refused);
            // ArgumentOutOfRangeException: a negative length
        public string Name { get; }          // "cards/ace-of-spades.svg"
        public string ContentType { get; }   // "image/svg+xml" (trimmed)
        public long Length { get; }
        public string ETag { get; }          // with its double quotes: "v1"
                                             // is held as "\"v1\""
        public DateTimeOffset? LastModified { get; }
        public static string DescribeNameProblem(string name);
            // null when the name is fine: "/"-separated segments, none of
            // them empty, "." or ".." or ending with ":"; no drive at the
            // start ("C:..."); no backslash, no control character; at most
            // MaximumNameLength characters. Any other character (spaces,
            // Unicode) may be used. Names are compared exactly (A.png and
            // a.png are two files)
        public static string ETagFromContent(ReadOnlySpan<byte> content);
            // a strong tag made from the bytes (the first 128 bits of their
            // SHA-256, in hexadecimal, quoted): the same bytes, the same tag
    }

    public sealed class RegisteredFileSource
    {
        public RegisteredFileSource(string name, IFileSource source,
            FileSourceAccess access, string policy = null);
            // ArgumentException (a name that breaks a rule, an access that is
            // not a FileSourceAccess value, a policy that is blank or given
            // without Authorize), ArgumentNullException (source)
        public string Name { get; }
        public IFileSource Source { get; }
        public FileSourceAccess Access { get; }
        public string Policy { get; }              // null: the default policy
        public bool RequiresSignIn { get; }        // Access is Authorize
        public string Path { get; }                // "/api/file-sources/<name>"
    }

    public sealed class FileSourceRegistry
    {
        public FileSourceRegistry(IEnumerable<RegisteredFileSource> sources);
            // ArgumentNullException; ArgumentException: a null entry, two
            // sources of one name
        public static FileSourceRegistry Empty { get; }
        public static FileSourceRegistry FromAssembly(Assembly backendAssembly);
            // reads the assembly's [assembly: WireFileSource] lines and MAKES
            // ONE INSTANCE of each type named on them. ArgumentNullException;
            // InvalidOperationException listing EVERY problem at once, each
            // with what to do: a line that names no type, or a type that is
            // not a class, is abstract or generic, does not implement
            // IFileSource or has no public constructor without parameters; a
            // constructor that throws (the first such exception is the
            // InnerException); a name that breaks a rule or is used twice; an
            // access that is not a FileSourceAccess value; a Policy without
            // Authorize (or blank)
        public IReadOnlyList<RegisteredFileSource> Sources { get; }
                                                   // ordered by name
        public RegisteredFileSource Find(string name);
                                                   // exact; null when none
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class WireFileSourceAttribute : Attribute  // ...Core.Mapping
    {
        public const string PathPrefix = "/api/file-sources";
        public const int MaximumNameLength = 40;
        public WireFileSourceAttribute(Type sourceType, FileSourceAccess access);
        public Type SourceType { get; }
        public FileSourceAccess Access { get; }
        public string Name { get; set; }     // null: made from the type's name
        public string Policy { get; set; }   // with Authorize only; null: the
                                             // application's default policy
        public string GetName();             // Name, or DefaultName(type name)
        public static string DefaultName(string typeName);
        public static string DescribeNameProblem(string name);  // null: fine
        public static string DescribeTypeProblem(Type sourceType);
            // null when the platform can make and use the type; it reads only
            // the type's metadata, so BackendMapper and the backend apply the
            // same rules
    }

    public enum FileSourceAccess   // ...Core.Mapping
    {
        AllowAnonymous = 1,        // anyone, like [AllowAnonymous]
        Authorize = 2,             // a signed-in user, like [Authorize]
    }


DECLARING A REST ACTION
=======================

What the mapper needs from each action, and what it does with it.

  HTTP method and route
      [HttpGet("{id:guid}")] on the action, joined to the controller's
      [Route("api/clients")]. `[controller]` and `[action]` tokens are
      replaced. An action template that starts with "/" or "~/" stands alone.
      Route constraints (":guid") are dropped from the generated path.
      NOT SUPPORTED: catch-all parameters ({*rest}), optional route parameters
      ({id?}), default values ({page=1}), more than one method or route on an
      action, [HttpHead]/[HttpOptions].

  Parameters, by where they travel
      route   a parameter whose name matches a route token, or [FromRoute]
      body    [FromBody], or a class-type parameter without an attribute; at
              most one
      query   [FromQuery], or a single-value parameter without an attribute
      skipped CancellationToken, [FromServices], [FromKeyedServices]
      NOT SUPPORTED: [FromHeader], [FromForm], ref/out parameters, a
      collection in the query string.

      A query parameter is OPTIONAL when it is a nullable value type, has a
      default value, or is a reference type marked [WireOptional]. A class
      read with [FromQuery] is spread into one query value per settable
      single-value property.

      AN EMPTY TEXT VALUE ARRIVES AS A MISSING ONE. ASP.NET Core binds a
      query value that is empty or blank (`name=`) exactly as a missing
      value: null for a string (MVC's ConvertEmptyStringToNull), and the
      generated client sends neither. So an action whose [WireRequired]
      string query value may legitimately be empty must treat null as
      empty. (With nullable reference annotations on in the backend, a
      non-nullable string query parameter answers 400 for both, so such a
      parameter cannot be empty at all: declare it optional.)

  Who may call
      [Authorize] or [AllowAnonymous] on the action or the controller.
      [AllowAnonymous] anywhere wins. Needs-sign-in endpoints get the session
      refresh-and-retry treatment in the frontend (see THE SHARED RUST CRATE).

  The success answer - one of
      [ProducesResponseType(typeof(T), StatusCodes.Status200OK)]
      [ProducesResponseType<T>(StatusCodes.Status201Created)]
      [ProducesResponseType(StatusCodes.Status204NoContent)]   // no body
      a return type of ActionResult<T>, T, Task<T> or ValueTask<T>
      (an action that returns IActionResult / Task<IActionResult> tells the
      mapper nothing by itself and needs the attribute).
      An action has ONE success shape: two different success bodies, or one
      success with a body and another without, is a problem.

  Error answers
      Need no declaration: they are ApiProblem by platform rule. If you do
      declare one ([ProducesResponseType(typeof(ApiProblem), 400)],
      [ProducesResponseType(401)]) the body type must be ApiProblem or absent.

Example:

    [ApiController]
    [Authorize]
    [Route("api/clients")]
    public sealed class ClientsController : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<Client>), StatusCodes.Status200OK)]
        public async Task<IActionResult> List([FromQuery] bool? includeArchived,
            CancellationToken cancellationToken) { ... }

        [HttpPut("{id:guid}")]
        [ProducesResponseType(typeof(Client), StatusCodes.Status200OK)]
        public async Task<IActionResult> Update(Guid id,
            [FromBody] ClientRequest request, CancellationToken cancellationToken) { ... }

        [HttpDelete("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Delete(Guid id,
            CancellationToken cancellationToken) { ... }
    }

Only the controllers in the backend assembly itself are mapped. Contract
classes may live in any assembly the backend references, and so may the file
source types its [assembly: WireFileSource] lines name (FILE SOURCES).


DECLARING A HUB
===============

    [WireRequired]
    public interface IClockClient            // what the hub SENDS
    {
        Task Tick(ClockTick tick);
    }

    [WireHub("/api/hubs/clock")]
    [AllowAnonymous]                         // or [Authorize]
    [WireRequired]
    public sealed class ClockHub : Hub<IClockClient>
    {
        public ClockTick Now() => ...;                       // answers once
        public Task<Estimate> Estimate(decimal hours, decimal rate) => ...;
        public IAsyncEnumerable<Progress> Generate(DateOnly from, DateOnly to,
            CancellationToken cancellationToken) => ...;     // a stream
    }

  * The hub derives from Hub<TClient>; TClient is an interface. Each of its
    methods is one message; it returns Task. A message that expects an answer
    from the frontend (Task<T>) is not supported.
  * Every public method declared on the hub class is callable by the frontend,
    except overrides (OnConnectedAsync, ...) and [WireIgnore] methods. A
    method that returns IAsyncEnumerable<T> or ChannelReader<T> is a stream.
    A CancellationToken parameter is skipped. A stream FROM the frontend TO
    the hub is not supported. SignalR does not allow overloads.
  * Method and message names are sent as they are spelled in .NET ("Tick",
    "JoinAsync").
  * [Authorize] / [AllowAnonymous] on the hub CLASS only; on a hub method
    they are a problem.
  * A hub with nothing to send still needs a (possibly empty) client
    interface.

IMPORTANT for a hub that needs sign-in: a browser sends a cookie only to the
paths the cookie is scoped to. If the session cookie is scoped to /api, serve
the hubs under /api too (for example /api/hubs/clock). And because a browser
does not apply the same-origin policy to WebSockets, the backend checks the
Origin header of every hub request (public hubs too): the Backend package does
that for every address below /api/hubs (PlatformBackendPaths.Hubs), so map
the hubs there. Pages of another origin of the developer's own (the dx dev
server) are allowed by listing it in AdditionalHubOrigins (see BACKEND API
REFERENCE: THE OPTIONS).


BACKEND API REFERENCE: THE TWO CALLS
====================================

CodeBrix.WebPlatform.Backend. One services call and one pipeline call give a
backend everything THE PLATFORM RULES ask of its answers, and serve its
frontend applications:

    var builder = WebApplication.CreateBuilder(args);
    builder.Services.AddControllers();
    builder.Services.AddSignalR();
    builder.Services.AddAuthentication(...);      // the application's own
    builder.Services.AddAuthorization();
    builder.Services.AddPlatformBackend(options =>
    {
        options.ContentSecurityPolicy =
            "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; "
            + "style-src 'self'; img-src 'self' data:; connect-src 'self'; "
            + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    });
    var app = builder.Build();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();             // BEFORE: whatever must see every answer
    }

    app.UsePlatformBackend();      // the platform's part of the pipeline
    app.UseRouting();              // AFTER, in this order: the application's
    app.UseRateLimiter();          //   own routing, rate limiter,
    app.UseAuthentication();       //   authentication, authorization,
    app.UseAuthorization();        //   controllers and hubs
    app.MapControllers();
    app.MapHub<ClockHub>(WireHubAttribute.GetPath(typeof(ClockHub)));
    await app.RunAsync();

THE ORDER IN THE PIPELINE. UseHsts (and anything else that must be on every
answer, the platform's own refusals and static files included) goes BEFORE
UsePlatformBackend. Everything else of the application goes AFTER it,
starting with its own app.UseRouting(). Call UseRouting yourself: without it
WebApplication puts routing at the very start of the pipeline, and then a
controller wins over a served file at the same address. HSTS, rate
limiting, authentication, authorization, CORS, the controllers and the hubs'
mapping stay the application's.

A BACKEND NAMED X.WebApplication. When the backend's root namespace ends in
".WebApplication" (MyApp.WebApplication), the plain name WebApplication in
its own files means that NAMESPACE, not ASP.NET Core's type, and
`WebApplication.CreateBuilder(args)` does not compile. Spell the type out
there: Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(args) (and
the same wherever the type is named).

    public static IServiceCollection AddPlatformBackend(
        this IServiceCollection services,
        Action<PlatformBackendOptions> configure = null);
        // registers the options and MVC's settings (the model-binding answer;
        // no MVC problem details for bodiless 4xx answers; the result filter
        // that answers ranges for [WireFile(CanSeek = true)] actions, see
        // FILES WHOSE PARTS MAY BE REQUESTED). The order of this
        // call and AddControllers() does not matter. May be called more than
        // once; the settings add up. ArgumentNullException (services).

    public static WebApplication UsePlatformBackend(this WebApplication app);
        // adds the platform's part of the pipeline and serves the frontend
        // applications the manifest in frontend-built/ (in the content root)
        // names - read ONCE, here - the developer's own files in wwwroot/,
        // and the file sources the backend declares (FILE SOURCES)
    public static WebApplication UsePlatformBackend(this WebApplication app,
        FrontendApplicationSet applications);
        // the same, but serves the applications given instead of reading the
        // manifest (tests, or a developer who prefers to say it in code);
        // each is served from its folder in frontend-built/

    public const string PlatformBackendApplicationExtensions.LogCategory;
        // "CodeBrix.WebPlatform.Backend": the start-up log lines
    public static class PlatformBackendPaths
    {
        public const string Api  = "/api";        // every API address
        public const string Hubs = "/api/hubs";   // every hub's address
        public const string FileSources = "/api/file-sources";
                                                   // every file source's
                                                   // address (FILE SOURCES)
        public const string OfflineFileName = "app-offline.html";
            // in wwwroot/: the backend is offline while it is there (see
            // THE OFFLINE FILE)
    }

    public static class PlatformBackendStart
    {
        public static bool IsForPreRendering { get; }
            // true when the frontend build started this backend for the data
            // of the pages it prerenders, and stops it afterwards. Leave out
            // of such a start what the pages do not need: migrations,
            // workers, calls to other services, rate limits. The built
            // frontend and the offline file are not looked at in it (see
            // PRERENDERED PAGES, WHAT THE BACKEND NEEDS).
    }

UsePlatformBackend adds, in this order and each only when its option is on:
the compression of the backend's answers (CompressResponses; off by
default), first, so that it covers the platform's own error bodies too; the
security headers; the standard body for a request the server refuses while
it is read (always; see THE ERROR BODIES); the standard body for bodiless
4xx answers below /api; the offline check (always there, whatever the options say; see THE OFFLINE
FILE); the X-Requested-With check; the hub Origin check; the served files of
frontend-built/ and wwwroot/ (the manifest, the .gitignore and the .br / .gz
copies never by name; a file's copy in its place when ServePrecompressedFiles
is on); then it maps the frontend
applications' fallbacks (which serve an index.html's copy the same way), the
endpoints of the file sources it serves (FILE SOURCES) and the unknown-API
answer. The fallbacks and the unknown-API answer are endpoints of the lowest
priority, so a controller or a hub always wins over them.

It THROWS at start-up (the message says what to do):
    InvalidOperationException   from AddPlatformBackend: the environment
                                variable CODEBRIX_WEBPLATFORM_PRERENDERING is
                                set and is no http address of this machine
                                alone (remove it for an ordinary start)
    InvalidOperationException   AddPlatformBackend was not called; the
                                X-Requested-With check is on and no marker is
                                declared (or the assembly cannot be told or
                                loaded); RequestMarker is not a valid marker;
                                ContentSecurityPolicy is not one line; a set
                                of applications was given while
                                ServeFrontendApplications is off;
                                CompressResponses is not a ResponseCompression
                                value; FilePrecedence is not a
                                FrontendFilePrecedence value; a Cache-Control
                                value is not one line; an entry of
                                StaticFileContentTypes or CompressedFileTypes
                                cannot be read; an AdditionalHubOrigins entry
                                is not an origin (only while RequireHubOrigin
                                is on); an [assembly: WireFileSource] line
                                cannot be used (every problem listed; see
                                FILE SOURCES); an ExcludedFileSources entry
                                names no declared source
    FrontendManifestException   frontend-built/ holds a manifest that cannot
                                be used
    ArgumentNullException       app (or applications) is null


BACKEND API REFERENCE: THE OPTIONS
==================================

    public sealed class PlatformBackendOptions   // every switch: true, except
    {                                            // CompressResponses (None)
        bool ServeFrontendApplications;     // the files of frontend-built/
                                            // and wwwroot/ and the
                                            // applications' fallbacks
        bool TreatCatchAllRouteAsNotFound;  // for an application whose route
                                            // table the build recorded: 404,
                                            // with its index.html, for an
                                            // address only its top-level
                                            // catch-all route takes. Off: 200,
                                            // for a catch-all that is a page
                                            // of its own (see PRERENDERED
                                            // PAGES, THE 404)
        FrontendFilePrecedence FilePrecedence;
                                            // DEFAULT BuiltFrontendWins; or
                                            // WebRootWins: which file an
                                            // address in both folders serves
                                            // (see THE BUILT FRONTEND FOLDER
                                            // AND wwwroot/)
        bool ServePrecompressedFiles;       // a built file's .br / .gz copy
                                            // (written by the frontend build)
                                            // to a browser that accepts it;
                                            // only frontend-built/ has copies
                                            // (a .br in wwwroot/ is an
                                            // ordinary file); see COMPRESSION
        string HashedFileCacheControl;      // DEFAULT "public, max-age=
                                            // 31536000, immutable": a built
                                            // file whose name carries dx's
                                            // content hash
        string UnhashedFileCacheControl;    // DEFAULT "no-cache": every other
                                            // file (each index.html and
                                            // fallback, every wwwroot/ file).
                                            // For both: null or blank sends
                                            // no header; one line
        IDictionary<string, string> StaticFileContentTypes { get; }
                                            // extension -> content type of a
                                            // served file; an extension not
                                            // in it answers 404
        ISet<string> CompressedFileTypes { get; }
                                            // the content types a [WireFile]
                                            // answer is compressed for; see
                                            // COMPRESSION
        ResponseCompression CompressResponses;
                                            // DEFAULT None. FileAnswers: the
                                            // answers of [WireFile] actions,
                                            // nothing else; FileAnswersAndJson:
                                            // JSON answers too; read
                                            // COMPRESSION (the risk) first
        bool ServeFileSources;              // the file sources the backend
                                            // declares, each below
                                            // /api/file-sources/<name> (see
                                            // FILE SOURCES)
        ISet<string> ExcludedFileSources { get; }
                                            // empty by default; names of
                                            // declared sources NOT served
        bool AnswerUnknownApiRoutes;        // 404 not_found, standard body,
                                            // for every /api address nothing
                                            // else answers, every HTTP method
        bool AddProblemBodiesToStatusCodes; // the standard body for every 4xx
                                            // below /api the framework wrote
                                            // without one (401 stays EMPTY;
                                            // 5xx and answers outside /api are
                                            // left alone)
        bool AnswerModelBindingFailures;    // MVC's invalid-model-state answer:
                                            // 400 validation_failed, one
                                            // message per camelCase field
        bool RequireRequestMarker;          // X-Requested-With on every POST,
                                            // PUT, PATCH and DELETE below /api,
                                            // exactly once and equal to the
                                            // marker; else 400
                                            // missing_request_header
        bool RequireHubOrigin;              // Origin must be this site's
                                            // scheme and host, or one of
                                            // AdditionalHubOrigins, on every
                                            // request below /api/hubs; else
                                            // 403 forbidden_origin
        IList<string> AdditionalHubOrigins { get; }
                                            // empty by default; origins other
                                            // than the site's own whose pages
                                            // may use the hubs while
                                            // RequireHubOrigin is on (see
                                            // below)
        bool SendSecurityHeaders;           // on every answer:
                                            // X-Content-Type-Options: nosniff,
                                            // X-Frame-Options: DENY,
                                            // Referrer-Policy: no-referrer, and
                                            // the policy below
        string ContentSecurityPolicy;       // sent exactly as given, on one
                                            // line. NO platform default: null
                                            // or blank = the header is not sent
        string RequestMarker;               // normally null (see below)
        Assembly BackendAssembly;           // normally null (see below)

        const string DefaultHashedFileCacheControl;
        const string DefaultUnhashedFileCacheControl;
    }

    public enum FrontendFilePrecedence { BuiltFrontendWins, WebRootWins }

THE REQUEST MARKER the check demands is, in this order: RequestMarker; the
[assembly: WireRequestMarker] of BackendAssembly; the one of the
application's own assembly (the host's application name - the backend's
assembly in a normal run and under WebApplicationFactory<Program>). Declare
it once on the backend, [assembly: WireRequestMarker("MyApp")]: the
generated frontend code sends that value. A backend where nothing needs
sign-in still declares one, or sets RequireRequestMarker = false.

THE CONTENT-SECURITY-POLICY a platform site needs is the one in the example
above: 'wasm-unsafe-eval' is what lets the browser compile WebAssembly, and
nothing else of a platform frontend needs more. It is the same with code
splitting (the pieces are WebAssembly from the same site). The platform sends
the policy you give, and none when you give none.

ADDITIONAL HUB ORIGINS. A page served from another origin of the developer's
own - the dx dev server under ServeAsync, http://localhost:8080 - is allowed
to use the hubs by listing that origin, normally only in Development (see
STEP 3, THE DEV SERVER AND THE BACKEND):

    if (builder.Environment.IsDevelopment())
    {
        options.AdditionalHubOrigins.Add("http://localhost:8080");
    }

Each entry is an http or https origin: scheme, host and, when it is not the
default, the port; a trailing slash is allowed. Matching is exact on scheme,
host and port, without regard to case (HTTP://LocalHost:80 is
http://localhost); no wildcards. An entry with a path, a query, a fragment, a
wildcard, user info or no scheme makes UsePlatformBackend throw. The list is
ignored (and not checked) while RequireHubOrigin is off; every other origin
still gets 403 forbidden_origin. Do NOT switch RequireHubOrigin off instead:
the check is what stops another site's page from using the hubs with the
user's cookies.

A setting that comes from the application's own configuration goes in with
the options pattern, after AddPlatformBackend:

    builder.Services.AddOptions<PlatformBackendOptions>()
        .Configure<MySettings>((options, settings) =>
            options.ContentSecurityPolicy = settings.ContentSecurityPolicy);


BACKEND: HOW THE FRONTEND APPLICATIONS ARE SERVED
=================================================

TWO FOLDERS. The backend serves the built frontend from frontend-built/ in
its content root (the backend project's folder; see THE BUILT FRONTEND
FOLDER AND wwwroot/) and the developer's own files from wwwroot/, which
holds nothing of the build's and need not exist. Below, "a file" is a file
of either folder; at an address both folders have, FilePrecedence decides.

THE MANIFEST. When the frontend build fills frontend-built/ it writes,
beside the applications, a small file named codebrix-frontends.toml
(FrontendManifest.FileName): it tells the backend which frontend
applications were built and where they are, and the routes of an application
for which RobotsTxt, Sitemap or PreRender is on. The backend reads it ONCE, in
UsePlatformBackend, from frontend-built/, and serves what it names; the
backend's code names no application anywhere. The file is BUILD OUTPUT: it
is rewritten on every build, never edited, never committed, and never
served. Restart the backend after building the frontend.

NO MANIFEST (no frontend built yet, or an empty frontend-built/): the API
works as usual; the files are still served and "/" answers an index.html
at the top of wwwroot/ (or of frontend-built/) if there is one; nothing else
falls back. A start-up log line (LogCategory) says what is served ("No
frontend manifest was found in frontend-built/ ...", or "Serving the
frontend applications ... from frontend-built/."); a warning names an
application whose index.html is missing (its addresses then answer 404).

For GET and HEAD the backend serves:

    the files of frontend-built/   as files, with the content type of
      and wwwroot/                   StaticFileContentTypes (.wasm as
                                   application/wasm) and the Cache-Control
                                   of THE BUILT FRONTEND FOLDER AND wwwroot/
    the default application        "/" and every address that is not a file,
                                   not below a named application and not
                                   below /api -> frontend-built/index.html
    a named application X          /X, /X/ and every address below it that
                                   is not a file ->
                                   frontend-built/X/index.html
    no default application         "/" -> an index.html the developer put at
                                   the top of wwwroot/, else 404; any
                                   address outside every application -> 404
    below /api                     NEVER an index.html: an address nothing
                                   answers is 404 not_found with the standard
                                   body, for every method
    the manifest, the built        never, under any spelling (404)
      folder's .gitignore, the
      offline file
    a .br / .gz copy by its name   never (404, as for an unknown file): a
      (x.wasm.br beside x.wasm)      copy is served only in its file's place
                                   (see COMPRESSION). A .br / .gz file with
                                   no file of the shorter name beside it,
                                   and every .br / .gz file in wwwroot/, is
                                   an ordinary file.
    a prerendered page's           the page's own document in place of the
      address                        application's index.html, with the same
                                   headers; the document has no address of
                                   its own (its name answers 404)
    an address that is no page     index.html as above, with the status 404:
      of an application whose        no route takes it, or only the top-level
      route table is recorded        catch-all route (/:..segments) does
                                   (TreatCatchAllRouteAsNotFound off: that
                                   one is 200). Without a recorded route
                                   table every address answers 200.
    a file-like address that       404. An address whose last segment has a
      does not exist                 dot is a file (/assets/x.js), as in
                                   ASP.NET Core's MapFallbackToFile.
    POST/PUT/DELETE to a frontend  405 with an empty body (a fallback answers
      address                        GET and HEAD only)

The fallbacks allow anonymous access, so a fallback authorization policy of
the application never locks a frontend out.

    public static class FrontendManifestReader   // ...Backend.Applications
    {
        public static FrontendApplicationSet Read(
            string builtFrontendDirectory);
            // null when there is no manifest (or no such folder)
        public static FrontendApplicationSet Parse(string text,
            string sourceName = "codebrix-frontends.toml");
        public static string GetPath(string builtFrontendDirectory);
    }
    public sealed class FrontendManifestException : Exception
    {
        public string FilePath { get; }
        public string Problem { get; }     // what is wrong, alone
    }
    public static class FrontendManifestWriter
        // CodeBrix.WebPlatform.FrontendBuilder.Applications
    {
        public static string Create(FrontendApplicationSet applications);
            // the file's text (UTF-8, line feeds)
        public static string Write(string builtFrontendDirectory,
            FrontendApplicationSet applications);
            // replaces the file (creating the folder); returns its path
        public static string GetPath(string builtFrontendDirectory);
    }

The reader is strict: anything the frontend build of the same release would
not have written is refused with a FrontendManifestException whose message
names the file and says to build the frontend again. The application does
not normally call the reader or the writer: UsePlatformBackend reads the
file and the frontend build writes it (the writer is for a test or a tool
that fills a built frontend folder of its own).


THE BUILT FRONTEND FOLDER AND wwwroot/
======================================

A platform backend serves files from TWO folders of its content root (the
backend project's folder under `dotnet run`):

    frontend-built/   THE BUILD'S. The fixed name is BuiltFrontend.FolderName
                      (no option). BuildAsync fills it (see STEP 3) with the
                      built applications, their .br / .gz copies, the
                      manifest and the folder's own .gitignore, and, when
                      they are switched on, robots.txt and the sitemap files
                      at its top and the prerendered pages in each
                      application's folder; a full build leaves nothing else
                      in it. Build
                      output: never edited, never committed (see GIT: WHAT IS
                      BUILD OUTPUT).
    wwwroot/          THE DEVELOPER'S. ASP.NET Core's web root, holding only
                      the developer's own files (a page of the developer's
                      own at "/" when every application has a name, the
                      offline file and what it uses). The build never writes
                      into it, and it need not exist (no .gitkeep is
                      needed): one created after start-up (or deleted and
                      created again) is served as soon as it exists, without
                      a restart; while it is missing its addresses answer
                      404.

PRECEDENCE (FilePrecedence). When an address names a file in both folders:

    FrontendFilePrecedence.BuiltFrontendWins   (the default) the built
        frontend's file is served and the wwwroot/ file is hidden: a stray
        index.html left in wwwroot/ cannot silently hide an application.
    FrontendFilePrecedence.WebRootWins   the wwwroot/ file is served and the
        built frontend's file is hidden, its compressed copies included: the
        developer's own file overrides the generated one at the same
        address, the root application's index.html (and so its fallback)
        included.

In both modes the backend logs ONE warning at start-up naming the clashing
addresses (the first 20, then "and N more"), worded for the side that won:
"N address(es) name a file in both frontend-built/ and wwwroot/; the built
frontend's file is served and the wwwroot/ file is hidden (FilePrecedence is
BuiltFrontendWins): ...", or the same with wwwroot/ first for WebRootWins.
The warning names only what existed at start-up: a clashing file added to
wwwroot/ later is still governed by FilePrecedence, but no warning names it.

CACHE-CONTROL of the served files:

    HashedFileCacheControl     default "public, max-age=31536000, immutable"
                               (PlatformBackendOptions.DefaultHashed...): a
                               built file whose name carries dx's content
                               hash, <stem>-dxh<8 to 16 lowercase hex
                               digits> then the extension
                               (app_bg-dxh4e7e6d433fe816da.wasm), which never
                               changes under its name
    UnhashedFileCacheControl   default "no-cache" (...DefaultUnhashed...):
                               every other file - each application's
                               index.html, by its address or through its
                               fallback, and EVERY wwwroot/ file whatever its
                               name (the browser may keep it but asks each
                               time whether it changed)

Null or blank sends no header; a value must be one line (start-up throws
otherwise). A compressed copy and its 304 carry its file's value. The FILE
NAME decides: wasm-bindgen's snippets (assets/snippets/<crate>-<hash>/...)
carry their hash in the folder's name, not the file's, so they get the
unhashed value and are revalidated on each page load.

CONTENT TYPES (StaticFileContentTypes). The extension -> content type table
of the served files, pre-filled with ASP.NET Core's table and the
platform's corrections and additions: .wasm application/wasm, .ttf font/ttf,
.otf font/otf, .hdr image/vnd.radiance, .glb model/gltf-binary, .gltf
model/gltf+json, .wgsl text/wgsl, .ogg audio/ogg (ASP.NET Core's table
says video/ogg), .flac audio/flac (.bin is application/octet-stream, .oga
audio/ogg, .mp3 audio/mpeg and .wav audio/wav in ASP.NET Core's table). A
file whose extension is NOT in the table is not
served (404) - .toml, for example, has no type in it. A text/ type without
a charset is served with "; charset=utf-8" added. Change it in the options
call (it is read once, by UsePlatformBackend):

    options.StaticFileContentTypes[".toml"] = "application/toml";

PUBLISHING. The Backend package carries a buildTransitive targets file that
copies frontend-built/ (without its .gitignore, in the same layout) into the
backend's BUILD output and its PUBLISH output, and keeps the folder's files
out of the SDK's default items (so the Web SDK's own globs never take them
twice). The backend's .csproj needs nothing for it. Build the frontend
BEFORE building or publishing the backend: what is copied is what the
folder holds then (every file that differs from the copy already there,
older or newer). The backend looks in frontend-built/ of its CONTENT ROOT,
which is:

    dotnet run (an IDE)      the project folder: frontend-built/ itself
    from the build output    the current folder: run it with
                             bin/<Configuration>/<tfm>/ as the current folder
    from a publish folder    the current folder: run it with the publish
                             folder as the current folder (or pass
                             --contentRoot <folder>)

Each project that references the backend (its tests) gets the copy in its build
output too. With thousands of prerendered pages that is a lot of disk; a backend
that is run by `dotnet run` or from a publish folder only can leave the build
output without it. In the backend's .csproj (publishing is not changed by it):

    <Target Name="KeepBuiltFrontendOutOfBuildOutput"
            BeforeTargets="AssignTargetPaths">
      <ItemGroup>
        <None Condition="$([System.String]::Copy('%(None.Link)').StartsWith('frontend-built/'))"
              CopyToOutputDirectory="Never" />
      </ItemGroup>
    </Target>

(`dotnet publish/App.dll` started from another folder has that other folder
as its content root and serves no frontend: ASP.NET Core's usual rule, the
same as for wwwroot/.) A file removed from frontend-built/ also leaves the
build output on the next build, but `dotnet publish` does not remove stale
files from an existing publish folder: publish into an empty one.

A TEST HOST (WebApplicationFactory<Program>) that serves a fake built
frontend needs a content root of its own, holding its frontend-built/:
builder.UseContentRoot(<temp folder>) in ConfigureWebHost (copy the
application's appsettings.json there too: settings are read from the
content root). UseWebRoot does not place a built frontend.


THE OFFLINE FILE
================

While a file named app-offline.html (PlatformBackendPaths.OfflineFileName,
a fixed name) is at the top of wwwroot/, the backend is OFFLINE - the
convention IIS has with app_offline.htm. The backend looks for the file as
requests arrive, so there is no restart to go offline or to come back: put
the page there to take the site down for maintenance, delete it to bring
the site back. While offline:

  - every request below /api, hubs included, is answered 503 with the
    standard error body: code "offline" (ApiProblemCodes.Offline), title
    "The site is offline for now. Try again later." (ApiProblems.OfflineTitle;
    ApiProblems.Offline() builds the body), and Cache-Control: no-store. It
    comes before the X-Requested-With and hub Origin checks, so every API
    request gets the same answer;
  - the developer's OTHER files in wwwroot/ are served as usual, so the
    offline page may use its own stylesheet or images from there;
  - every other request - each frontend application's pages, "/", the
    fallbacks, the built frontend's files, the backend's own addresses
    outside /api, and app-offline.html's own address - is answered 503 with
    the file's content, as text/html; charset=utf-8, Cache-Control:
    no-store (a HEAD gets the headers alone).

app-offline.html is never served as an ordinary file at its own address.
The built frontend is never touched. It works whatever the options say
(ServeFrontendApplications off included), and also when wwwroot/ was
created after start-up: an offline page dropped into a new wwwroot/
together with its stylesheet or images is served as the 503, with those
files served 200. Starting while the file is there logs a warning.

IN THE FRONTEND. A REST call made while offline fails with
ApiError::Problem { status: 503, code: "offline", .. }; err.is_offline() is
true for exactly that (a 503 without the code - from a proxy - is not
offline), and err.message() is the title above. A session refresh answered
this way FAILS, it is not refused: the user stays signed in (see SESSION
REFRESH OUTCOMES). A hub keeps retrying with its usual backoff, its calls
failing with NotConnected { cause: Some("negotiate answered 503") } (or,
when its session refresh was answered 503, "the server answered 503
(offline): ..."), and connects again once the file is gone.


FONTS
=====

An application's own typeface is a font file the site serves to the
stylesheet's @font-face rule. Under the platform's Content-Security-Policy
nothing is added for it: with no font-src, default-src 'self' allows a font
from the site itself (a policy that does set font-src must include 'self').
A font from another site is not allowed.

WHICH FONT IS YOUR APPLICATION'S CHOICE. An application may supply and use
fonts of its own; this is intended and supported. The CodeBrix.WebPlatform
packages ship no font, and the CodeBrix.WebPlatform libraries use and name
only fonts that ship in a CodeBrix.* NuGet package. The examples below use
Roboto, the font of the CodeBrix.Platform.Fonts.Roboto package, which the
WorkSite sample sets its text in; any font whose licence lets you ship it
works the same way.

THE FIXED-NAME ASSETS FOLDER (the usual route; the WorkSite sample does
this). The font lives in a folder of the frontend's assets, with its
licence file beside it:

    frontend/assets/fonts/Roboto.ttf
    frontend/assets/fonts/OFL.txt          the font's licence

The frontend declares the FOLDER as an asset, which dx copies into the site
under its own name and never renames (a folder asset, and the names in it,
get no dx hash). Nothing in the Rust code reads it, so `#[used]` keeps it in
the build:

    #[used]
    static FONTS: Asset = asset!("/assets/fonts", AssetOptions::folder());

(An asset!() of the .ttf itself would get dx's -dxh<hex> name, which a
stylesheet cannot know. A single file can keep its name with
AssetOptions::builder().with_hash_suffix(false).) The root application's
font is then at /assets/fonts/Roboto.ttf, a named application's at
/<name>/assets/fonts/.... The rule goes in the frontend's tailwind.css
(Tailwind keeps it, and the address, as written):

    @font-face {
      font-family: "Roboto";
      src: url("/assets/fonts/Roboto.ttf") format("truetype");
      font-weight: 100 900;            /* a variable font: every weight */
      font-style: normal;
      font-display: swap;
    }

    @theme {
      --font-sans: "Roboto", sans-serif;   /* every font-sans text */
    }

Write the url ABSOLUTE (with the application's name for a named
application, /sales/assets/fonts/...): the generated stylesheet is served
from another folder under a hashed name, so a relative url would not reach
the fonts folder.

WHAT THE FONT IS SERVED WITH (Backend defaults): Content-Type font/ttf
(font/otf for .otf; StaticFileContentTypes); the build's .br / .gz copies
(.ttf and .otf are in DefaultCompressibleExtensions), served to a browser
that accepts them, with Vary: Accept-Encoding; and Cache-Control: no-cache
(UnhashedFileCacheControl: the name carries no dx hash), so the browser
keeps the font and revalidates it on each page load (a 304 while it is
unchanged). The licence file beside it is served the same way (text/plain;
charset=utf-8). .woff and .woff2 files are compressed already: they get no
copies.

THE BACKEND FILE ACTION (the alternative). A [WireFile] action that answers
the font's bytes with File(bytes, "font/ttf"), and an @font-face url naming
its address (/api/fonts/roboto.ttf). The action's own answer decides its
Cache-Control. With CompressResponses = FileAnswers the answer is
compressed as it is sent: TTF and OTF types (font/ttf, font/otf and their
older names) are in CompressedFileTypes; WOFF and WOFF2 are not.

THE LICENCE TRAVELS WITH THE FONT: keep the font's licence file beside the
font file wherever it goes (in the assets folder it is copied and served
with it), and record the font in the application's own notices.


COMPRESSION: THE BUILT FILES AND THE BACKEND'S ANSWERS
======================================================

THE RULE. The built frontend files are the same for every visitor and hold
no secrets, so the platform compresses them - ONCE, when the frontend is
built - and the backend serves the compressed copies: ON by default.
Anything the backend GENERATES may hold a user's data, so compressing it as
it is sent is the developer's decision: OFF by default (read THE RISK
below before switching it on).

THE THREE OPTIONS

    options.CompressOutput = FrontendCompression.BrotliAndGzip;
        // the build program's PlatformFrontendOptions (default null:
        // BrotliAndGzip for a Release build, None for a Debug build)
    options.ServePrecompressedFiles = true;
        // AddPlatformBackend's PlatformBackendOptions (the default)
    options.CompressResponses = ResponseCompression.FileAnswers;
        // AddPlatformBackend's PlatformBackendOptions (default None)

    public enum FrontendCompression     // CodeBrix.WebPlatform.FrontendBuilder
    { None, Brotli, Gzip, BrotliAndGzip }
    public FrontendCompression? CompressOutput { get; set; }
        // null (the default): BrotliAndGzip for Release, None for Debug;
        // set: that value for both. Not a member: refused before anything
        // starts.
    public ISet<string> CompressibleExtensions { get; }
        // which files get copies; pre-filled with
        // PlatformFrontendOptions.DefaultCompressibleExtensions
    public enum ResponseCompression     // CodeBrix.WebPlatform.Backend
    { None, FileAnswers, FileAnswersAndJson }

WHAT THE BUILD DOES TO frontend-built/ (CompressOutput)
  - BuildAsync with a backend project folder, after it has filled
    frontend-built/, writes beside every file of the built applications
    (dx's files, in each application's folder there) whose extension is in
    CompressibleExtensions - by default the code, text, shader, model and
    TrueType/OpenType font formats (.wasm .js .css .html .json .svg .wgsl
    .gltf .glb .bin .hdr .ttf .otf and the like; the full list is
    DefaultCompressibleExtensions) - a <name>.br copy (Brotli at its
    strongest: quality 11, window 24) and/or a <name>.gz copy (gzip at its
    smallest size), each ONLY when it is smaller than the file. Formats that
    are compressed already - PNG, JPEG, GIF, WebP, AVIF, ICO, WOFF, WOFF2,
    audio, video, archives - are not in the defaults and gain nothing. Add
    or remove entries in the build program:
        options.CompressibleExtensions.Add(".dat");
    Each entry is one extension with its dot (".glb"); "glb", "", ".tar.gz",
    a path, ".br" and ".gz" are refused by BuildAsync before anything
    starts. The folder's .gitignore is never compressed.
  - The copies are deterministic: the same file gives the same bytes, on
    every machine.
  - Copies never outlive their files: the build replaces the applications'
    folders on every build, and in each folder that holds an application's
    files a .br / .gz whose file no longer exists is removed. A .br / .gz
    that dx itself wrote beside a file (Dioxus.toml's pre_compress) is
    replaced by the platform's copy, or removed when the option does not ask
    for that copy; None leaves dx's output exactly as dx wrote it.
  - THE DEVELOPER'S OWN FILES ARE NEVER GIVEN COPIES: they are in wwwroot/,
    which the build never touches, and a .br / .gz file there is an
    ordinary file (it is never served in another file's place). A file the
    build program writes into frontend-built/ AFTER BuildAsync gets its
    copies only through WriteBuiltFile (see STEP 3), and is removed by the
    next full build or root-application build: write it again after every
    build.
  - NOTHING for ServeAsync (dx serve answers the browser itself), and
    nothing without a backend project folder.
  - THE TIME. Brotli at its strongest takes seconds on a large .wasm (the
    files are compressed in parallel); result.Compression.Elapsed says how
    long it took, and the build writes one line per application to Output
    ("Compressed N files of <application> in frontend-built (...)"). That is
    why a Debug build is not compressed unless CompressOutput is set.
  - The copies are BUILD OUTPUT, like everything else the build writes into
    frontend-built/: never edited, never committed. The manifest
    (codebrix-frontends.toml) does not change: the backend finds the copies
    on disk.

    public sealed class FrontendCompressionResult   // result.Compression
    {
        FrontendCompression Compression;         // what was asked for
        IReadOnlyList<CompressedFile> Files;     // every compressible file
                                                 // of the application, by
                                                 // path; empty with None
        int BrotliFileCount; int GzipFileCount;  // copies written
        long OriginalBytes;                      // the files themselves
        long BrotliBytes;                        // what a browser taking
                                                 // Brotli downloads for them
        long GzipBytes;                          // ... taking gzip, not Brotli
        int RemovedCopyCount;                    // .br / .gz files removed
        TimeSpan Elapsed;                        // time spent compressing
    }
    public sealed class CompressedFile
    {
        string Path;                             // in the application's
                                                 // folder, "/" separated
        long OriginalBytes;
        long? BrotliBytes; long? GzipBytes;      // null: no such copy
        string ToString();                       // "wasm/x.wasm 1000 bytes,
                                                 //  br 300, gz 400"
    }

HOW THE BACKEND SERVES THE COPIES (ServePrecompressedFiles, default true)
  - A GET or HEAD of a built file that has a copy - and an application's
    index.html reached through its fallback (/sales/orders) - is answered
    with the copy when the request's Accept-Encoding prefers it: the .br
    copy, else the .gz copy, with Content-Encoding, the FILE's own
    Content-Type, the copy's Content-Length, and the copy's own
    Last-Modified and ETag (If-None-Match / If-Modified-Since answer 304,
    If-Match / If-Unmodified-Since 412), and the file's Cache-Control.
  - Accept-Encoding is read with its q-values: the heaviest coding the
    request accepts wins, Brotli before gzip at equal weight; "identity"
    (the file itself) wins only when it is listed (or "*" is) with a
    greater weight; "*" counts for a coding that is not listed; q=0 refuses
    a coding; x-gzip is gzip. A request without Accept-Encoding, or one
    that accepts neither coding, gets the file itself.
  - A request with a Range header gets the file itself, with ranges, as
    before: ranges are not offered on a copy.
  - Every answer for a file that has a copy carries Vary: Accept-Encoding,
    so a cache keeps the two apart.
  - A copy is never served under its own name: /x.wasm.br answers what any
    unknown file answers (404), whatever ServePrecompressedFiles says. A
    .br / .gz file with no file of the shorter name beside it is an
    ordinary file, and so is every .br / .gz file in wwwroot/ (only
    frontend-built/ has copies). A copy is used only while its file is the
    one served at the address (FilePrecedence).
  - Off: every file is served as it is (the copies stay hidden). With no
    copies in frontend-built/ the option changes nothing.
  - THE FRONTEND NEEDS NOTHING. The browser decompresses: the frontend's
    fetches - the generated REST client, <name>_bytes (send_bytes), the
    hubs' negotiate call - go through the browser's fetch (reqwest in the
    browser IS fetch) and receive the original bytes.

COMPRESSING THE BACKEND'S ANSWERS (CompressResponses, default None)
  - FileAnswers compresses the answers of [WireFile] actions, and nothing else.
    The matched endpoint decides, per request (the action's [WireFile] is in
    its metadata), not the address and not the Content-Type. An action
    WITHOUT [WireFile] is never compressed under FileAnswers, whatever it
    answers: text it writes itself (text/plain, text/html, text/csv), a
    File(...) or PhysicalFile(...) result, JSON. To have a download
    compressed, mark its action [WireFile] (which also gives the frontend
    its <name>_url, <name>_bytes and <name>_stream functions), or let a
    proxy compress it.
    Inside a [WireFile] answer, a type in CompressedFileTypes is
    compressed, and so are JSON and the action's error answers (its problem
    bodies); every other type is not. The set's defaults:
    application/octet-stream, text/* (never text/event-stream), XML and
    every +xml type (SVG too), JavaScript, application/wasm, YAML, TOML,
    TrueType and OpenType fonts (font/ttf, font/otf and their older names),
    image/vnd.radiance (.hdr) and model/gltf-binary (.glb). WOFF and WOFF2,
    images, archives, audio and video are compressed already and are not in
    it. An entry is a type (application/wasm), a type's every subtype
    (text/*) or every type with a suffix (*/*+xml); any casing:
        options.CompressedFileTypes.Add("application/x-my-mesh");
    Whatever the set holds, JSON follows CompressResponses alone and
    text/event-stream is never compressed.
  - FileAnswersAndJson: the [WireFile] answers as above, and the JSON
    answers of EVERY action too - application/json, text/json, NDJSON and
    every +json type, application/problem+json (the platform's error bodies,
    those of the X-Requested-With and hub Origin checks included). Other
    answers of actions without [WireFile] are still not compressed.
  - NEVER compressed this way: a type not in CompressedFileTypes (by
    default images, archives, PDF, WOFF and WOFF2 fonts, audio, video), not
    even in a [WireFile] answer; every answer of a [WireFile(CanSeek = true)]
    action, whatever its type and whether or not it is a part (a part must
    be the file's own bytes); the served files (compressed when the
    frontend is built, served as they are); every address below /api/hubs
    and every hub endpoint (negotiate, long polling, WebSockets);
    a file source's range, HEAD and error answers (its whole-file answers
    and list follow the rules above; FILE SOURCES);
    text/event-stream; an answer that already has a Content-Encoding or a
    Content-Range (a range answer).
  - Brotli when the request prefers it, otherwise gzip (the same reading of
    Accept-Encoding as above), at the FASTEST setting; over HTTPS as well;
    with Vary: Accept-Encoding and without Content-Length (the body is sent
    in chunks). A flush passes through, so an answer that flushes as it
    goes still reaches the client as it is written. There is no option for
    the encoder or the level.
  - It is ASP.NET Core's response-compression middleware (from the shared
    framework), set up by UsePlatformBackend with these rules, first in the
    platform's part of the pipeline. Do NOT add AddResponseCompression /
    UseResponseCompression of your own as well.

THE RISK (read this before you switch CompressResponses on)
  Compressing, over HTTPS, an answer that holds a SECRET together with TEXT
  AN ATTACKER CONTROLS can leak the secret. An attacker who can make the
  victim's browser send requests (a page of his that the victim opens) and
  can see the sizes of the encrypted answers (on the same network) changes
  the text he controls - a search term, a name he typed into the
  application - and watches the answer shrink when his guess matches part
  of the secret, one character after another. That is the BREACH class of
  attack. It is why CompressResponses is OFF by default, and why JSON -
  where a user's data, tokens and echoed input usually sit side by side -
  is a separate, explicit choice. Switch it on only for answers that hold
  no secret, or no text anyone else can put into them (a public download;
  an export made only of the signed-in user's own data). Never let an
  answer that carries a token, a CSRF value or one user's data be
  compressed together with text from the request or from another user.
  The built frontend files carry no such risk: they are the same for
  everyone and are compressed once, at build time.

BEHIND A PROXY THAT COMPRESSES
  A site behind a reverse proxy or a CDN that compresses (nginx's gzip or
  brotli modules, a CDN's compression) turns the platform's compression off
  with the three options:
      options.CompressOutput = FrontendCompression.None;     // build program
      options.ServePrecompressedFiles = false;               // backend
      options.CompressResponses = ResponseCompression.None;  // backend
  (A proxy that passes Content-Encoding through unchanged can keep the
  copies instead.) The proxy's own compression of the backend's answers
  carries THE RISK above just the same.

WHAT YOU CANNOT DO
  - fetch a copy by its name (x.wasm.br is 404);
  - have ServeAsync (dx serve) compress anything;
  - have the build compress your own files in wwwroot/;
  - choose the encoder or the level of the answers compressed as they are
    sent.


FILES WHOSE PARTS MAY BE REQUESTED ([WireFile(CanSeek = true)])
===============================================================

THE RULE. An action marked [WireFile(CanSeek = true)] answers HTTP range
requests for the file result it returns, without doing anything itself:
AddPlatformBackend adds an MVC result filter that sets the result's
EnableRangeProcessing. An action with [WireFile] alone (or without it)
behaves exactly as before: a Range header is ignored and the whole file is
answered with 200. Use CanSeek for a file the frontend reads in parts or
from an offset - a long sound track it seeks in, a large data file it reads
piece by piece.

THE ACTION MUST RETURN A FILE RESULT WHOSE CONTENT CAN BE READ FROM ANY
POSITION: File(bytes, type), PhysicalFile(path, type), or File(stream, type)
with a SEEKABLE stream (a FileStream, a MemoryStream). A result that is not a
FileResult (bytes written to Response.Body, an IResult) gets no ranges. For a
long file, return the file on disk (PhysicalFile) or a FileStream, not a byte
array built per request.

WHAT IS ANSWERED (ASP.NET Core's own range handling, proved by Backend.Tests):
  - every answer carries Accept-Ranges: bytes; a request without Range gets
    200 with the whole file (its Content-Length is the file's size).
  - Range: bytes=0-99 (from the start), bytes=4000-4999 (the middle),
    bytes=9000- (to the end), bytes=-500 (the last 500 bytes) and a range
    that runs past the end (cut at the end): 206 Partial Content with those
    bytes and Content-Range: bytes <first>-<last>/<size of the whole file>.
  - a range that starts at or past the end: 416 with Content-Range:
    bytes */<size of the whole file> and, below /api, the standard problem
    body (validation_failed, "The requested range is not in the file.").
  - If-Range with the file's ETag: the part while the ETag matches, the
    whole file (200) when it does not - so a file that changed between two
    requests is never mixed. This needs an ETag (or Last-Modified) on the
    result: File(bytes, type, lastModified, new EntityTagHeaderValue("\"v1\""));
    PhysicalFile gives Last-Modified from the file by itself. Without either,
    If-Range always gets the whole file. (That is for other clients: the
    platform's own client - the generated <name>_range and
    <name>_stream_from - sends no If-Range. It hands the frontend each
    part's ETag instead; see THE FILE CHANGING BETWEEN REQUESTS in
    FRONTENDBUILDER API REFERENCE: THE SHARED RUST CRATE.)
  - GIVE THE RESULT AN ETAG when the file can change while a frontend reads
    it in parts: the frontend can tell a changed file only by the ETag.
    PhysicalFile(path, type) sends Last-Modified but NO ETag; use
    PhysicalFile(path, type, lastModified, new EntityTagHeaderValue(..))
    with a tag that changes with the file's content (a version number, a
    hash stored beside it).
  - NEVER COMPRESSED: no answer of a CanSeek action is compressed as it is
    sent, whatever CompressResponses and CompressedFileTypes say, whole file
    or part (a part must be the file's own bytes, at the offsets the
    frontend asked for).
  - Serve sound as its own type (audio/ogg, audio/flac, audio/mpeg,
    audio/wav), not application/octet-stream.


FILE SOURCES
============

A FILE SOURCE is a named set of files - an add-in's artwork, a game's sounds,
a folder of the developer's own data - that the backend serves to its
frontend WITHOUT A CONTROLLER OF ITS OWN, and that the generated frontend code
fetches BY FILE NAME. A source is any class that implements Core's
IFileSource (CORE API REFERENCE: FILE SOURCES). The platform knows that
interface only and nothing about any particular source, so the class may come
from an add-in package, from someone else's package or from the backend
itself.

DECLARING ONE (the backend developer). ONE line on the backend assembly, and
that line is the registration too. It says who may call the source, as THE
PLATFORM RULES demand of every address:

    // WireDeclarations.cs of the backend (no namespace):
    [assembly: WireFileSource(typeof(CardArtFileSource), FileSourceAccess.AllowAnonymous)]
    [assembly: WireFileSource(typeof(ReportFiles), FileSourceAccess.Authorize,
        Name = "reports", Policy = "staff")]

  - THE TYPE MAY LIVE IN ANY ASSEMBLY THE BACKEND REFERENCES (an add-in's
    package): the line is on the backend assembly, the type is elsewhere.
    BackendMapper reads that assembly's metadata from beside the backend
    assembly, where the build puts every assembly the backend references (or
    from BackendMapOptions.ReferencePaths); the backend makes the type at
    start-up.
  - WHO MAY CALL: FileSourceAccess.AllowAnonymous - anyone;
    FileSourceAccess.Authorize - a signed-in user (the application's default
    authorization policy), or one that satisfies the Policy named on the line.
    A source that needs sign-in counts for THE PLATFORM RULES, SIGN-IN: the
    backend then declares its request marker and its [WireSessionRefresh]
    action, and the generated functions renew an expired session. Its
    addresses are checked by the application's own app.UseAuthentication()
    and app.UseAuthorization() (after UsePlatformBackend, as for every
    action); without them ASP.NET Core refuses such a request with an error.
  - THE NAME: Name, or the type's name made into one
    (WireFileSourceAttribute.DefaultName: a trailing "FileSource", otherwise
    "Source", is dropped, the words are joined with hyphens, all in lowercase
    - CardArtFileSource is card-art, SVGIconsSource is svg-icons). The rules
    (DescribeNameProblem): lowercase letters a-z, digits and hyphens, a letter
    first, no hyphen last, at most 40 characters, unique in the backend; self,
    super, crate, client, serde, std, core, alloc and codebrix-webplatform are
    reserved (the generated Rust module could not have that name). The name is
    the source's address and, in snake case, its generated module.
  - The same type may be declared more than once under different names (open
    to everyone under one name, for staff under another): each line makes an
    instance of its own. Two lines that are exactly alike are ONE line to the
    C# compiler.

WHAT THE TYPE MUST OFFER (the add-in author, or the developer writing a
source of the backend's own):
  - A CLASS - not abstract, not generic - that implements IFileSource and has
    a PUBLIC CONSTRUCTOR WITHOUT PARAMETERS. The backend makes ONE instance at
    start-up and uses it for every request, from several requests at once:
    every member must be safe to call from several threads. A source that
    needs a setting (a folder) takes it in a class of its own whose
    constructor without parameters passes it on:
        public sealed class MyArt : FolderArt { public MyArt() : base("art") { } }
  - THE CONTRACT. Each file's name, content type, Length and ETag are known
    BEFORE it is opened (FileSourceFile checks them when it is made). The files
    are fixed while the backend runs, or change a whole file at a time, with a
    new ETag. OpenReadAsync gives a READABLE, SEEKABLE stream of exactly
    Length bytes, at its start - a MemoryStream over the bytes, a FileStream
    and an embedded resource's stream all are - because every file of every
    source answers range requests from it (a part of a long music track, a
    large file read piece by piece). A stream that cannot seek, or that has
    another length, is a defect of the source: the request is answered 500
    server_error and an error is logged naming the source and the file. A
    stream that is not at its start is put there.
  - A STRONG ETag per file that changes whenever its content does (a version
    number, or FileSourceFile.ETagFromContent(bytes)): it is what lets a
    browser keep the file, and the frontend tell a file that changed between
    two of its parts.
  - The package that carries the type references Core ONLY (no ASP.NET Core;
    with an exact version pin on Core, as a package that brings a crate bundle
    has) and offers nothing else for this: the backend developer writes the
    one line.

    public sealed class CardArtFileSource : IFileSource
    {
        private readonly Dictionary<string, (FileSourceFile File, byte[] Bytes)> _files = new();

        public CardArtFileSource()
        {
            // read the embedded resources once; for each file:
            //     _files[name] = (new FileSourceFile(name, "image/svg+xml", bytes.Length,
            //         FileSourceFile.ETagFromContent(bytes)), bytes);
        }

        public IReadOnlyList<FileSourceFile> ListFiles()
            => _files.Values.Select(f => f.File).ToList();

        public FileSourceFile FindFile(string name)
            => name != null && _files.TryGetValue(name, out var f) ? f.File : null;

        public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken)
            => new(name != null && _files.TryGetValue(name, out var f)
                ? new MemoryStream(f.Bytes, writable: false) : null);
    }

WHAT THE BACKEND SERVES (the Backend package): ON BY DEFAULT ONCE A SOURCE IS
DECLARED; a backend that declares none is not changed at all. The lines are
read at start-up (UsePlatformBackend) from the same assembly as the request
marker - PlatformBackendOptions.BackendAssembly, otherwise the application's
own - every source is made once, and each one that is served answers GET and
HEAD:

    /api/file-sources/<name>              its list of files, as JSON:
                                          [{"name": "...", "contentType":
                                          "...", "length": 123, "etag":
                                          "\"...\"", "lastModified": "..."}]
                                          (lastModified left out when the
                                          source does not know it)
    /api/file-sources/<name>/<file name>  the file, with its content type,
                                          ETag, Last-Modified (when known),
                                          Content-Length and Accept-Ranges

  - In the address each "/"-separated segment of the file's name is
    URL-encoded on its own (the generated code does that):
    /api/file-sources/card-art/cards/ace%20of%20spades.svg.
  - CONDITIONAL REQUESTS: If-None-Match with the file's ETag, and
    If-Modified-Since, answer 304; an If-Match or If-Unmodified-Since that
    fails answers 412; If-Range with the ETag gives the part asked for, with
    another tag the whole file.
  - RANGES, for every file, as a [WireFile(CanSeek = true)] action answers
    them (FILES WHOSE PARTS MAY BE REQUESTED): 206 with Content-Range; a range
    at or past the end 416 with Content-Range bytes */<size> and the standard
    body (validation_failed).
  - Cache-Control: no-cache (the browser keeps the file and asks each time
    whether it changed, so an unchanged file costs a 304), and private,
    no-cache for a source that needs sign-in. It is not an option: serve the
    files your own way for anything else (below).
  - COMPRESSION, with the backend's CompressResponses = FileAnswers or
    FileAnswersAndJson (off by default; COMPRESSION): a WHOLE-FILE answer -
    a GET without a Range header - of a type that CompressedFileTypes takes
    (or JSON: by default SVG, text, XML, JSON, application/octet-stream,
    TTF / OTF fonts ...) is compressed as it is sent when the browser
    accepts Brotli or gzip, and the list too. Such an answer carries a WEAK
    ETag (W/"<the file's tag>": a different representation of the file),
    no Accept-Ranges, and Vary: Accept-Encoding; If-None-Match with it (or
    with the strong tag) still answers 304, and an If-Range with it never
    matches, so a later part request gets the whole file rather than a part
    of other bytes. NEVER compressed: a range request (206 / 416, the file's
    own bytes, with its strong ETag), a HEAD request (its headers describe
    the file as it is), types compressed already (Ogg, PNG, JPEG, WOFF2 ...),
    and every error answer. The generated functions need nothing for this:
    the browser decodes a compressed answer before bytes / stream see it,
    and range / stream_from count the file's own bytes.
  - THE ERRORS, each with the standard body: a file the source does not have,
    or a file name that is not valid, 404 not_found, "There is no such file."
    (ApiProblems.NoSuchFileTitle); a source that is not declared or not
    served, and any method but GET and HEAD, what an unknown API address
    answers (404 not_found, "There is no such API route."); not signed in 401
    with an EMPTY body; a user the policy refuses 403 forbidden; a source that
    throws while it lists or opens, or whose stream breaks the contract, 500
    server_error ("The file could not be read. Try again later."), logged as
    an error. While the offline file is there (THE OFFLINE FILE) every source
    answers 503 offline, like the rest of the API.
  - ONE start-up log line (LogCategory) names what is served: "Serving the
    file sources card-art (open to everyone), reports (policy staff) below
    /api/file-sources."; another names the sources declared but not served.
  - The sources' addresses are endpoints of their own: no controller of the
    backend may use an address below /api/file-sources while sources are
    declared (BackendMapper reports such an action).

SWITCHING IT OFF, AND SERVING THE FILES YOUR OWN WAY:

    builder.Services.AddPlatformBackend(options =>
    {
        options.ServeFileSources = false;              // no source is served
        options.ExcludedFileSources.Add("card-art");   // or: that one is not
    });

  The sources are still made, and offered as a service (registered by
  AddPlatformBackend), so the backend's own code can serve them as it likes:

    var art = app.Services.GetRequiredService<FileSourceRegistry>()  // or inject it
        .Find("card-art").Source;
    await using var stream = await art.OpenReadAsync(name, token);

  The generated client still asks /api/file-sources/<name>/...: a backend that
  serves a source its own way AT THOSE ADDRESSES (mapped after
  UsePlatformBackend, with the same authorization) keeps the generated
  functions working. To serve the files somewhere else altogether, leave the
  line out and use the type directly in a [WireFile] action of your own (the
  frontend then calls that action's generated functions). An
  ExcludedFileSources entry that names no declared source (it is the exact
  lowercase name) makes UsePlatformBackend throw.

THE GENERATED CLIENT. BackendMapper writes src/generated/file_sources.rs
(declared in mod.rs as file_sources; only when the backend declares a source):
one module per source, named after it in snake case (card-art is card_art; a
Rust keyword is written raw, type is r#type), with the functions of a
[WireFile(CanSeek = true)] action, each taking the FILE'S NAME in the source:

    use crate::generated::file_sources::{card_art, FileSourceEntry};
    use codebrix_webplatform::api::client::{ByteRange, ByteStream, FilePart};

    card_art::NAME                              // "card-art"
    card_art::PATH                              // "/api/file-sources/card-art"
    card_art::url(name: &str) -> String         // the address, for an image's
                                                // src or browser::navigate
    card_art::list().await -> ApiResult<Vec<FileSourceEntry>>
    card_art::bytes(name: &str).await -> ApiResult<Vec<u8>>
    card_art::stream(name: &str).await -> ApiResult<ByteStream>
    card_art::range(name: &str, range: ByteRange).await -> ApiResult<FilePart>
    card_art::stream_from(name: &str, offset: u64).await -> ApiResult<ByteStream>

    pub struct FileSourceEntry {   // in file_sources (Clone, Debug, Default,
        pub name: String,          //   PartialEq, Serialize, Deserialize)
        pub content_type: String,
        pub length: u64,
        pub etag: String,          // with its double quotes
        pub last_modified: Option<String>,   // an ISO 8601 instant
    }

    let svg = card_art::bytes("cards/ace-of-spades.svg").await?;
    let mut music = sounds::stream_from("music/title.ogg", 65_536).await?;
    while let Some(piece) = music.next().await { let bytes = piece?; /* .. */ }

  They go through the shared client like the [WireFile] functions (THE SHARED
  RUST CRATE): bytes and stream with the fetch cache mode "no-cache", range
  and stream_from as ranged requests (FILES IN PIECES AND IN PARTS), the
  session refresh and retry for a source that needs sign-in, and an error
  answer as an ApiError (err.is_not_found() for a file the source does not
  have). The generated code writes the client's types through its `client`
  module and does not import the models, so a contract type named
  FileSourceEntry, FilePart or ByteStream keeps its own meaning.


BACKEND API REFERENCE: THE ERROR BODIES
=======================================

CodeBrix.WebPlatform.Backend.Problems. The standard ApiProblem bodies, for
the backend's own answers too:

    ApiProblems.Validation(errors) / Validation(field, message)
                                                  400 validation_failed
    ApiProblems.MissingRequestHeader()            400 missing_request_header
    ApiProblems.Forbidden(title = "You are not allowed to do that.")
                                                  403 forbidden
    ApiProblems.ForbiddenOrigin()                 403 forbidden_origin
    ApiProblems.NotFound(title = null)            404 not_found
                                                  (DefaultNotFoundTitle when
                                                  no title is given)
    ApiProblems.Conflict(title, field, message) / Conflict(title, errors = null)
                                                  409 conflict
    ApiProblems.RateLimited()                     429 rate_limited
    ApiProblems.ForStatus(status)
        // the body the platform gives a bodiless 4xx: 404 and 405 not_found
        // ("There is no such API route.", with the real status), 403
        // forbidden, 409 conflict, 429 rate_limited, 413 ("The request is
        // too large."), 415, 416 ("The requested range is not in the
        // file.") and every other validation_failed
    const string ValidationTitle, NoSuchApiRouteTitle, DefaultNotFoundTitle,
        NoSuchFileTitle,  // "There is no such file.": a file source's 404
        RequestTooLargeTitle  // "The request is too large."

A REQUEST THE SERVER REFUSES WHILE IT IS READ - a body over Kestrel's
request-size limit (413; KestrelServerOptions.Limits.MaxRequestBodySize, or
[RequestSizeLimit] on an action), a body that arrives too slowly (408), a
malformed one (400) - is raised by the server as a BadHttpRequestException
from the read. Below /api, UsePlatformBackend answers it with
ApiProblems.ForStatus of its status (413 validation_failed, "The request is
too large."), with the security headers, and notes it at debug level only
(it is the client's fault, not an unhandled error); always on. Outside /api,
and once an answer has started, the server answers as it does by itself.

    return new ApiProblemResult(problem);             // from a controller
                                                      // action: status =
                                                      // problem.Status
    await ApiProblemWriter.WriteAsync(httpContext, problem);
        // from middleware or an endpoint delegate; InvalidOperationException
        // when the answer has already started
    InvalidModelStateResponse.Create(actionContext)   // what AddPlatformBackend
        // installs in MVC; BodyField "body" names the request body as a whole

An application's own codes (invalid_credentials and the like) are a new
ApiProblem { Title, Status, Code } of its own, returned the same ways. A rate
limiter's rejection is written with ApiProblemWriter and RateLimited():

    options.OnRejected = (context, token) => new ValueTask(
        ApiProblemWriter.WriteAsync(context.HttpContext,
            ApiProblems.RateLimited()));


BACKENDMAPPER API REFERENCE: MAPPING
====================================

    public static class BackendMapper
    {
        public static BackendMap Map(BackendMapOptions options);
    }

    public sealed class BackendMapOptions
    {
        public string AssemblyPath { get; set; }
            // the compiled backend, e.g. bin/Release/net10.0/MyApp.Api.dll
        public IList<string> ReferencePaths { get; }
            // extra folders/files to resolve references from; normally empty
        public RustTypeMap Types { get; set; }   // defaults; see TYPE MAPPING
    }

How references are resolved, in this order: the folder of the backend
assembly; ReferencePaths; the ASP.NET Core and .NET runtime folders of the
runtime the mapper is running on. BUILD THE BACKEND FIRST and point
AssemblyPath at the build (or publish) output, where its other projects and
packages sit beside it.

Map throws:
    ArgumentNullException   options is null
    BackendMapException     always this for anything else

    public sealed class BackendMapException : Exception
    {
        public IReadOnlyList<MappingProblem> Problems { get; }
    }
    public sealed class MappingProblem
    {
        public string Location { get; }   // "ClientsController.Update",
                                          // "TimeEntry.Description",
                                          // "ClockHub.Tick(tick)"
        public string Message  { get; }   // what is missing and what to do
        public override string ToString();   // "Location: Message"
    }

Two kinds of failure:
  * The backend's contract is incomplete or uses something unsupported.
    Problems lists EVERY problem found in the whole backend, in one throw, so
    they can all be fixed in one pass. Message is the count plus one line per
    problem.
  * The assembly (or one it refers to) cannot be read. Problems is empty and
    Message says what could not be read.

The result:

    BackendMap
        string AssemblyName
        IReadOnlyList<RestController> Controllers   // ordered by name
        IReadOnlyList<HubMap>         Hubs          // ordered by name
        IReadOnlyList<WireStruct>     Structs       // contract classes
        IReadOnlyList<WireEnum>       Enums
        IReadOnlyList<FileSourceMap>  FileSources   // ordered by name; the
                                                    // [assembly: WireFileSource]
                                                    // lines
        bool RequiresSignIn   // any endpoint, hub or file source needs sign-in

    RestController   Name (without "Controller"), ClrName, Endpoints
    RestEndpoint     ActionName, HttpMethod ("GET"...), RouteTemplate
                     ("/api/clients/{id}"), Route (RouteSegment: Text,
                     IsParameter), Parameters (route values in path order,
                     then the body, then the query values), RequiresSignIn,
                     IsFile, SuccessStatus, Response (WireType; null when the
                     success answer has no body)
    EndpointParameter  Name, WireName (route token / query key; null for the
                     body), Source (ParameterSource.Route|Query|Body), Type
    HubMap           Name ("ClockHub"), ClrName, Path, RequiresSignIn,
                     ClientInterfaceClrName, Methods, Messages
    HubMethod        Name, Kind (HubMethodKind.Invoke|Stream), Arguments,
                     Result (the answer, or each streamed item; null for none)
    HubMessage       Name, Arguments
    HubArgument      Name, Type
    WireType         Kind (WireTypeKind.Scalar|List|Map|Struct|Enum), ClrName,
                     IsOptional, Rust (for a Scalar), Element (item of a List,
                     value of a Map), Struct, Enum
    WireStruct       Name (the generated name), ClrName, Fields
    WireField        ClrName, JsonName, Type
    WireEnum         Name, ClrName, AsText, Members (Name, Value)
    FileSourceMap    Name ("card-art"), ClrName (the source type's full name),
                     AssemblyName (the type's assembly: the backend's own or
                     one it references), Path ("/api/file-sources/card-art"),
                     RequiresSignIn, Policy

A closed generic contract class gets a combined name: Page<Widget> becomes
PageOfWidget. Two different .NET types that would get the same generated name
are a problem.


BACKENDMAPPER API REFERENCE: TYPE MAPPING
=========================================

    public sealed class RustTypeMap
    {
        public RustTypeMap();                         // the defaults
        public RustTypeMap Map(string clrTypeName, RustType rustType);
        public RustTypeMap Map<T>(RustType rustType);
        public bool TryGet(string clrTypeName, out RustType rustType);
        public IReadOnlyCollection<string> ClrTypeNames { get; }
        public const string SharedDateImport = "codebrix_webplatform::dates::Date";
    }

    public sealed class RustType
    {
        public RustType(string name);
        public string Name   { get; }        // "f64", "String", "Date"
        public string Import { get; init; }  // use path, or null
        public string With   { get; init; }  // serde `with` module, or null
        public bool   IsCopy { get; init; }  // taken by value in functions
    }

THE DEFAULTS

    .NET                                  Rust
    string, Guid, DateTime,               String
      DateTimeOffset, TimeOnly, TimeSpan,
      Uri, char, byte[]
    bool                                  bool
    byte/sbyte/short/ushort/int/uint/     u8/i8/i16/u16/i32/u32/i64/u64
      long/ulong
    float, double                         f32, f64
    decimal                               f64   (SEE THE CAVEAT BELOW)
    DateOnly                              Date  (the shared crate's type)
    System.Text.Json.JsonElement          serde_json::Value
    T? (nullable value type)              Option<T>
    T[], List<T>, IEnumerable<T>,         Vec<T>
      IReadOnlyList<T>, HashSet<T>, ...
    Dictionary<string, T> and its         BTreeMap<String, T>
      interfaces
    an application class or struct        a generated struct
    an application enum                   a generated enum

Anything else (object, a type from System.* or Microsoft.* that is not in the
table, an interface or abstract class as a contract type, a dictionary with
non-string keys, a class that contains itself directly) is a PROBLEM, with the
place it was found. Fix it by mapping the type or by changing the contract.

THE decimal CAVEAT: a .NET decimal is written to JSON as a number, and f64
reads it without anything extra, but f64 is not exact. For money that must
stay exact, map decimal to a type of your own, either for the whole
application:

    var options = new BackendMapOptions { AssemblyPath = path };
    options.Types.Map<decimal>(new RustType("Money")
    {
        Import = "crate::money::Money",
    });

or for one value with [WireType] (above). The override type must implement
serde's Serialize and Deserialize (or name a With module), Clone, Debug and
PartialEq, and ToString if it is used in a route or query string.


BACKENDMAPPER API REFERENCE: WRITING THE RUST CODE
==================================================

    public static class RustClientGenerator
    {
        public const string GeneratedMarker =
            "// @generated by CodeBrix.WebPlatform.BackendMapper";
        public const string IgnoreFileName = ".gitignore";
        public const string IgnoreFileText;   // the folder's .gitignore
        public static IReadOnlyList<GeneratedFile> Generate(
            BackendMap map, RustClientOptions options = null);
        public static IReadOnlyList<string> WriteTo(
            string directory, IEnumerable<GeneratedFile> files);
    }

    public sealed class GeneratedFile { string RelativePath; string Content; }

    public sealed class RustClientOptions
    {
        public string SharedCratePath { get; set; }      // "codebrix_webplatform"
        public string SignalRModulePath { get; set; }    // see below
        public int MaxSeparateQueryArguments { get; set; }   // 2
        public RustTemplates Templates { get; set; }
    }

Generate returns, ordered by path:

    mod.rs      declares the others; carries #![allow(dead_code,
                unused_imports)] because an application rarely calls every
                endpoint
    models.rs   one struct per contract class, one enum per enum
    api.rs      one module per controller, one function per endpoint
                (left out when the backend has no endpoints)
    hubs.rs     one descriptor and one type per hub (left out when there are
                no hubs)
    file_sources.rs
                one module per file source the backend declares (left out
                when it declares none; see FILE SOURCES)

Every file starts with GeneratedMarker and ends with one newline; line endings
are \n.

WriteTo(directory, files) makes a folder hold exactly those files:
  * a file that already has the right content is NOT touched (so cargo does
    not rebuild for nothing);
  * a stale file that carries the generated marker is deleted;
  * a file WITHOUT the marker makes it throw InvalidOperationException and
    write nothing, so hand-written code is never destroyed. Give the generated
    code a folder of its own (for example the frontend's src/generated);
  * the folder's own .gitignore (RustClientGenerator.IgnoreFileName, text
    IgnoreFileText: a header saying what wrote it, then `*`) is written
    whenever it is missing or differs, and is never refused or deleted.
  Returns the relative paths written or deleted (empty when up to date; the
  .gitignore is never listed).

The generated code is BUILD OUTPUT: never edit it and do not commit it. Its
folder ignores itself (the .gitignore above), so no ignore rule of the
application's is needed - also for a program that calls WriteTo without
FrontendBuilder (see GIT: WHAT IS BUILD OUTPUT).

WHAT THE GENERATED CODE LOOKS LIKE

    // models.rs
    #[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Client {
        pub id: String,
        pub name: String,
        #[serde(default)]
        pub notes: Option<String>,
        pub total_hours: f64,
    }

    // api.rs
    pub mod clients {
        /// `GET /api/clients` (needs sign-in).
        pub async fn list(include_archived: Option<bool>) -> ApiResult<Vec<Client>>
        /// `PUT /api/clients/{id}` (needs sign-in).
        pub async fn update(id: &str, request: &ClientRequest) -> ApiResult<Client>
        /// `DELETE /api/clients/{id}` (needs sign-in).
        pub async fn delete(id: &str) -> ApiResult<()>
        /// The address of `GET /api/clients/{id}/logo.png` (needs sign-in), ...
        pub fn logo_url(id: &str) -> String                      // [WireFile]
        /// `GET /api/clients/{id}/logo.png` (needs sign-in), the file read as bytes.
        pub async fn logo_bytes(id: &str) -> ApiResult<Vec<u8>>  // [WireFile]
        /// `GET /api/clients/{id}/logo.png` (needs sign-in), the file's ...
        pub async fn logo_stream(id: &str) -> ApiResult<client::ByteStream> // same
    }

Naming and shape rules of the generated code:
  * module   = the controller's name without "Controller", in snake_case
  * function = the action's name in snake_case, without an "Async" suffix; a
               [WireFile] action gets three: "_url" appended (returns String,
               the address), "_bytes" appended (an async fn returning
               ApiResult<Vec<u8>>, the file's bytes) and "_stream" appended
               (an async fn returning ApiResult<client::ByteStream>, the
               body in pieces); with CanSeek also "_range" (one part, an
               extra last argument `range: client::ByteRange`,
               ApiResult<client::FilePart>) and "_stream_from" (an extra
               last argument `offset: u64`, ApiResult<client::ByteStream>).
               The client's types are always written through the `client`
               module the file imports; api.rs imports from it only
               `client::{self, Auth, Method}`
  * arguments: route values in path order, then the body (`&T`), then the
               query values. String-like values are taken as `&str`, numbers,
               flags, dates and enums by value, everything else by reference.
  * an endpoint with MORE query values than MaxSeparateQueryArguments takes
    them as one generated struct named <Action>Query in the controller's
    module, with a Default: `time_entries::list(&time_entries::ListQuery {
    page: Some(2), ..Default::default() })`
  * struct fields are snake_case; a Rust keyword becomes a raw identifier
    (`r#type`); `Default` is derived when every field has a natural default
  * a generated enum has `ALL`, `as_str()`, `value()`, `from_value()` and
    Display (the member's name), and is Copy with the first member as Default

    // hubs.rs
    pub static CLOCK_HUB: HubDescriptor = HubDescriptor {
        name: "ClockHub", path: "/api/hubs/clock", requires_sign_in: false };

    impl ClockHub {
        pub fn connect() -> Self            // a share of the hub's connection
        pub fn use_hub() -> Self            // the same, as a Dioxus hook
        pub fn connection(&self) -> &HubConnection
        pub fn state(&self) -> ConnectionState
        pub fn use_state(&self) -> ReadSignal<ConnectionState>
        // one per hub method:
        pub async fn now(&self) -> Result<ClockTick, HubError>
        pub fn generate(&self, from: Date, to: Date) -> HubStream<Progress>
        // two per message the hub sends:
        pub fn on_tick(&self, handler: impl Fn(ClockTick) + 'static) -> Subscription
        pub fn use_tick() -> ReadSignal<Option<ClockTick>>   // latest value
    }

  * a message with one argument delivers that argument; with several, a
    generated struct <Hub><Message>Args; with none, `()`.
  * WHEN to connect, WHICH handlers to register and WHAT the pages do with the
    data is the application's own code.

    // mod.rs - declares the other files, and what the BACKEND DECLARES about
    // itself, with the one set-up call made from it
    pub const REQUEST_MARKER: &str = "MyApp";   // [assembly: WireRequestMarker]
    pub const SESSION_REFRESH_PATH: &str = "/api/auth/refresh";
                                                // the [WireSessionRefresh] action
    pub fn configure_platform(
        on_session_refreshed: impl Fn(UserResponse) + 'static, // refresh answer
        on_session_ended: impl Fn() + 'static)
        // calls codebrix_webplatform::configure(PlatformConfig { .. }) with the
        // two values above and the two hooks (see THE ONE SET-UP CALL)

  * REQUEST_MARKER is written only when the backend declares one;
    SESSION_REFRESH_PATH and the two hook parameters only when it has a
    [WireSessionRefresh] action. A refresh action whose success answer has no
    body gives `on_session_refreshed: impl Fn() + 'static`. A backend where
    nothing needs sign-in gets `pub fn configure_platform()` (no hooks). So
    when the backend gains or loses sign-in, the compiler points at the one
    call that must change.

THE SIGNALR CLIENT THE HUB CODE CALLS is the shared crate's
`codebrix_webplatform::signalr` (see THE SHARED RUST CRATE), the default of
RustClientOptions.SignalRModulePath. Leave the option alone. hubs.rs imports
from that path the names `arg`, `to_arg`, `ConnectionState`, `HubConnection`,
`HubDescriptor`, `HubError`, `HubStream`, `Subscription`, and the functions
`connect`, `use_hub`, `use_connection_state` and `use_hub_message`; only an
application with a SignalR client of its own offering exactly those would
point the option elsewhere.

CHANGING WHAT IS WRITTEN: TEMPLATES

    public sealed class RustTemplates
    {
        public string Module { get; set; }   // mod.rs
        public string Models { get; set; }   // models.rs
        public string Api    { get; set; }   // api.rs
        public string Hubs   { get; set; }   // hubs.rs
        public string FileSources { get; set; }   // file_sources.rs
        public static string BuiltIn(string name);
            // "mod", "models", "api", "hubs", "file_sources"
    }

Each property starts as the built-in template. The language is the one of
CodeBrix.Templating (`{{ value }}`, `{{ for x in list }} ... {{ end }}`,
`{{~ ~}}` to trim a statement's own line). Start a changed template from
RustTemplates.BuiltIn(name). `import` is a keyword of the template language;
do not use it as a variable name.

What a template sees (every Rust name, type and expression is already worked
out; names are snake_case):

    marker, assembly_name, shared_crate, signalr_module, has_api, has_hubs,
    has_file_sources
    has_request_marker, request_marker (text inside a Rust string literal),
    has_session_refresh, session_refresh_path, session_refresh_action,
    session_refresh_answer (Rust type, "" for none), setup_parameters,
    session_refreshed_hook, setup_uses_models, setup_imports[]
    model_imports, api_imports, hub_imports      lists of `use` paths
    structs[]      name, clr_name, derives, fields[] (name, type,
                   attributes[])
    enums[]        name, clr_name, as_text, count, members[] (name, wire_name,
                   value, is_first), distinct_members[]
    controllers[]  name, clr_name, module,
                   query_structs[] (name, doc, fields[] (name, type)),
                   functions[] (name, doc, parameters, is_file, has_response,
                   return_type, method, auth, query_statement, path, body,
                   and for a file endpoint bytes_name, bytes_doc,
                   bytes_return_type, bytes_path - the function that reads
                   the file's bytes - and stream_name, stream_doc - the one
                   that reads it in pieces; for one that can seek also
                   can_seek, range_name, range_doc, range_parameters,
                   range_argument, stream_from_name, stream_from_doc,
                   stream_from_parameters, stream_from_argument; empty
                   (false) otherwise)
    hubs[]         name, clr_name, descriptor, path, requires_sign_in,
                   sign_in_doc,
                   methods[] (name, wire_name, is_stream, parameters,
                   arguments, result_type),
                   messages[] (name, wire_name, decoder, payload_type, decode,
                   has_args_struct, args_fields[] (name, type))
    file_sources[] wire_name, module, clr_name, path, auth, sign_in_doc

A template with a syntax error, or one that fails while applied (an unknown
variable is an error), makes Generate throw BackendMapException naming the
template.


FRONTENDBUILDER API REFERENCE: BUILDING A FRONTEND
==================================================

The build program describes the application's frontend once and calls three
steps. Everything is in CodeBrix.WebPlatform.FrontendBuilder.

ONE frontend application: set FrontendDirectory (and, to serve it below a
name, ApplicationName). SEVERAL: leave both unset and add one
FrontendApplicationOptions per application to Applications, first one first;
everything else in the options is shared by all of them.

    public sealed class PlatformFrontendOptions
    {
        public string FrontendDirectory { get; set; }     // the one
            // application's frontend crate folder (Cargo.toml, Dioxus.toml);
            // REQUIRED unless Applications has entries
        public string ApplicationName { get; set; }       // the one
            // application's name; null or empty (the default): no name, served
            // at the site root. See SEVERAL FRONTEND APPLICATIONS.
        public IList<FrontendApplicationOptions> Applications { get; }
            // several applications; empty by default. When it has entries,
            // FrontendDirectory and ApplicationName must be unset.
        public bool? WasmSplit { get; set; }              // bundle splitting
            // (see CODE SPLITTING); null or false: off. With Applications it
            // is the first application's setting when that one sets none.
        public int? SharedChunkThreshold { get; set; }    // bytes; null:
            // DefaultSharedChunkThreshold (const). Shared code from which a
            // group gets a chunk of its own; see CODE SPLITTING, THE SHARED
            // CHUNKS. At least 1.
        public int? SharedChunkLimit { get; set; }        // null:
            // DefaultSharedChunkLimit (const); the most shared chunks, the
            // common one included; 1: one chunk for all shared code
        public bool? RobotsTxt { get; set; }              // the four of
        public bool? Sitemap { get; set; }                // ROBOTS.TXT AND THE
        public string BaseUrl { get; set; }               // SITEMAP and
        public bool? PreRender { get; set; }              // PRERENDERED PAGES:
            // null or false: off; release builds only
        public TimeSpan SitePagesTimeLimit { get; set; }  // for the backend's
            // page class; default DefaultSitePagesTimeLimit (static)
        public int? PreRenderPagesAtOnce { get; set; }    // null: the machine's
            // processors, at most MostPreRenderPagesAtOnce (const)
        public TimeSpan PreRenderPageTimeLimit { get; set; }   // default
            // DefaultPreRenderPageTimeLimit (static)
        public TimeSpan BackendStartTimeLimit { get; set; }    // default
            // DefaultBackendStartTimeLimit (static); for a backend started for
            // the pages' data
        public IDictionary<string, string> BackendEnvironmentVariables { get; }
            // empty; for a backend a release build runs code of
        public string BackendProjectPath { get; set; }    // the backend's
            // .csproj; built in Release by MaterializeAsync, and again by a
            // release build with a sitemap or prerendered pages
        public string BackendAssemblyPath { get; set; }   // the assembly to
            // read; default: what the Release build of the project produces.
            // Set only this (no project) to read an assembly already built.
        public RustTypeMap Types { get; set; }            // see TYPE MAPPING
        public RustClientOptions ClientOptions { get; set; }
        public CrateMode CrateMode { get; set; }          // where crates come
            // from; default PlatformCratesOnly (offline) - see THE
            // PLATFORM'S CRATES
        public string DxPath { get; set; }                // see HOST TOOLS
        public string WasmBindgenPath { get; set; }
        public bool GenerateMissingStylesheet { get; set; }  // default true:
            // MaterializeAsync writes a missing Tailwind stylesheet (STEP 2)
        public bool? Shrink { get; set; }                 // see SHRINKING
        public bool KeepFunctionNames { get; set; }       // default false;
            // true: a PROFILING build whose WebAssembly keeps its function
            // names - see THE SIZE REPORT AND FUNCTION NAMES
        public FrontendCompression? CompressOutput { get; set; }
            // default null: BrotliAndGzip for a Release build, None for a
            // Debug build; set: that value for both. .br and .gz copies
            // beside the built files in frontend-built/ (BuildAsync only);
            // see COMPRESSION
        public ISet<string> CompressibleExtensions { get; }
            // the extensions that get copies; pre-filled with
            // DefaultCompressibleExtensions (static); see COMPRESSION
        public IList<string> ServeFeatures { get; }       // cargo features
            // for ServeAsync, e.g. the one that enables dioxus/devtools
        public TextWriter Output { get; set; }            // progress lines;
            // null = none
        // THE FIXED LAYOUT: full paths, none of them can be changed. The
        // paths below are the ONE application's (FrontendDirectory); null
        // when only Applications is used - except VendorDirectory
        public string GeneratedClientDirectory { get; }
            // <frontend>/src/generated
        public string SharedCrateDirectory { get; }
            // <frontend>/platform/codebrix-webplatform
        public string CargoConfigurationFile { get; }
            // <frontend>/.cargo/config.toml
        public string DxHomeDirectory { get; }
            // <frontend>/target/dx-home: dx's DX_HOME (each application has
            // its own)
        public string TailwindInputFile { get; }
            // <frontend>/tailwind.css (the developer's own file)
        public string TailwindOutputFile { get; }
            // <frontend>/assets/generated/tailwind.css (build output; the
            // frontend names it asset!("/assets/generated/tailwind.css"))
        public string VendorDirectory { get; }
            // <frontend>/platform/vendor, where the crates are written - of
            // the FIRST application in Applications when that list is used
            // (all applications share the one folder)
    }

    public sealed class FrontendApplicationOptions   // ...Applications
    {
        public string Name { get; set; }                  // null or empty: the
            // default application (at the site root); at most one
        public string FrontendDirectory { get; set; }     // REQUIRED: its own
            // crate folder; no two applications share one
        public bool? WasmSplit { get; set; }              // null: the first
            // application's setting; the first's null: the options' WasmSplit,
            // else off
        public int? SharedChunkThreshold { get; set; }    // null: the
        public int? SharedChunkLimit { get; set; }        // options' value,
            // else the default (see CODE SPLITTING, THE SHARED CHUNKS)
        public bool? Sitemap { get; set; }                // null: the
        public bool? PreRender { get; set; }              // options' value,
            // else off
        public IList<string> ServeFeatures { get; }       // empty: the
            // options' ServeFeatures
    }

    var options = new PlatformFrontendOptions
    {
        BackendProjectPath = "backend/MyApp.Api/MyApp.Api.csproj",
    };
    options.Applications.Add(new FrontendApplicationOptions
        { FrontendDirectory = "frontends/home" });                 // site root
    options.Applications.Add(new FrontendApplicationOptions
        { Name = "sales", FrontendDirectory = "frontends/sales",
          WasmSplit = true });                                     // /sales
    options.Applications.Add(new FrontendApplicationOptions
        { Name = "admin", FrontendDirectory = "frontends/admin",
          WasmSplit = false });                                    // /admin

    public sealed class PlatformFrontend
    {
        public PlatformFrontend(PlatformFrontendOptions options);
            // ArgumentNullException; ArgumentException (the message says
            // which): no frontend folder named; FrontendDirectory or
            // ApplicationName set together with Applications; a name that
            // breaks a rule or is used twice; more than one application
            // without a name; two applications with the same folder
        public PlatformFrontendOptions Options { get; }
        public FrontendApplicationSet Applications { get; }   // in the order
                                                              // of the options
        public string FrontendDirectory { get; }  // the FIRST application's,
        public string DxHomeDirectory { get; }    //   full paths
        public string GetFrontendDirectory(string applicationName);
            // null or empty: the one without a name; FrontendBuildException
            // when there is no application of that name

        public Task<PrerequisiteReport> CheckPrerequisitesAsync(
            CancellationToken cancellationToken = default);
        public Task<MaterializeResult> MaterializeAsync(
            CancellationToken cancellationToken = default);
        public Task<FrontendBuildResult> BuildAsync(
            FrontendConfiguration configuration = FrontendConfiguration.Release,
            string backendProjectDirectory = null,
            CancellationToken cancellationToken = default);
        public Task<FrontendBuildResult> BuildAsync(string applicationName,
            FrontendConfiguration configuration = FrontendConfiguration.Release,
            string backendProjectDirectory = null,
            CancellationToken cancellationToken = default);
            // ONE application (see STEP 3)
        public Task<int> ServeAsync(
            CancellationToken cancellationToken = default);
        public Task<int> ServeAsync(string applicationName,
            CancellationToken cancellationToken = default);

        public HostTools FindHostTools();
        public string GetOutputDirectory(FrontendConfiguration configuration);
            // the first application's:
            // <frontend>/target/dx/<package name>/<release|debug>/web/public
        public string GetOutputDirectory(string applicationName,
            FrontendConfiguration configuration);
        public static IReadOnlyList<string> GetDxBuildArguments(
            FrontendConfiguration configuration);
            // Release: build --platform web --release --debug-symbols false
            // Debug:   build --platform web
        public static IReadOnlyList<string> GetDxBuildArguments(
            FrontendConfiguration configuration, string applicationName,
            bool wasmSplit);
            // the same, then --base-path <name> for a named application
            // (null, "" or "app": none), then --wasm-split when splitting;
            // ArgumentException for a name that breaks a rule
        public static IReadOnlyList<string> GetDxBuildArguments(
            FrontendConfiguration configuration, string applicationName,
            bool wasmSplit, bool keepFunctionNames);
            // the same; keepFunctionNames: a release build passes
            // --debug-symbols true instead of false, and every build ends
            // with --keep-names
        public static IReadOnlyList<string> GetDxBuildArguments(
            FrontendConfiguration configuration, string applicationName,
            bool wasmSplit, bool keepFunctionNames, bool preRender);
            // the same; preRender: a release build ends with
            // --features codebrix-webplatform/prerender
    }

    public enum FrontendConfiguration { Release, Debug }

    public static class FrontendRequirements
    {
        public const string MinimumRustVersion;     // the oldest Rust accepted
        public const string WebAssemblyTarget;      // "wasm32-unknown-unknown"
        public static string ParseTailwindVersion(string helpOutput);
    }

Every failure of a step is a FrontendBuildException whose Message says what
failed and what to do (with the end of a program's output where that helps).
A contract problem in the backend keeps BackendMapper's BackendMapException
(with every problem) as the InnerException.

STEP 1 - CheckPrerequisitesAsync
    Probes the machine and NEVER throws for something missing (BuildAsync and
    ServeAsync run it too, and DO refuse - see STEP 3). The report has
    one PrerequisiteItem per PrerequisiteKind, in this order:
        Rust       rustc at MinimumRustVersion or later with the WebAssembly
                   target (detected with CodeBrix.RustTools; a missing piece
                   comes with the commands that install it). No C compiler.
        Tailwind   the packaged program (PackagedTailwind, see HOST TOOLS) is
                   beside the build program and reports its version for
                   `--help`; Missing names the package to add. A Tailwind on
                   PATH is never looked at.
        WasmOpt    where wasm-opt comes from (WasmOptSource): Package (the
                   CodeBrix.WebPlatform.WasmShrink package - normal), Installed
                   (the package has no binary for this machine yet; one on
                   PATH is used - a Note), Missing.
        HostTools  dx and wasm-bindgen (see HOST TOOLS), or which package to
                   add.
        Libgit2    the libgit2 library dx needs to start (see DX NEEDS
                   libgit2): it is prepared and dx is started once with it
                   (`dx --version`, reported as DxVersion). Missing when the
                   package's file is not beside the build program, when dx and
                   the library disagree on the library version (both are
                   named), or when dx does not start with it; a Note when dx
                   was not found.

    public sealed class PrerequisiteReport
    {
        IReadOnlyList<PrerequisiteItem> Items;   bool IsReady (nothing Missing);
        IReadOnlyList<string> Problems (messages of the Missing items);
        string RustVersion, TailwindVersion (null when not found);
        PackagedTailwind Tailwind (null when not found or not started);
        WasmOptSource WasmOpt; HostTools HostTools (null when not found);
        string DxVersion;   // dx --version, started with libgit2; null when
                            // dx was not found or did not start
        PrerequisiteItem this[PrerequisiteKind kind];
    }
    public sealed class PrerequisiteItem
    {
        PrerequisiteKind Kind; PrerequisiteStatus Status (Ok, Note, Missing);
        string Message;   // fit to show; for Missing it says how to fix it
        string ToString();   // "MISSING  The packaged Tailwind program ..."
    }

STEP 2 - MaterializeAsync
    Writes everything the frontend applications need and do not write
    themselves. ONCE for the whole platform application:
      1. builds BackendProjectPath with `dotnet build -c Release` (when set);
      2. maps the backend assembly with BackendMapper (Types);
      3. checks the registered crate bundles against the platform's crates
         (see CRATE BUNDLES) and writes the platform's crates and the
         bundles' into VendorDirectory, ONE folder that every application
         uses - in BOTH crate modes - unpacked only when an archive changed
         (a stamp file in the folder records the platform's archive and every
         bundle it holds). A crate whose content changed under the same
         version is compiled again on the next build (cargo would keep the
         old one; MaterializeResult.RecompiledCrates names it).
         CrateMode.ApplicationAddsCrates: then puts the crates each frontend
         adds from crates.io into the same folder, or refuses a conflict (see
         THE PLATFORM'S CRATES);
    and FOR EACH frontend application, in its own folder:
      4. writes the generated client code into <frontend>/src/generated
         (RustClientGenerator.WriteTo, with ClientOptions) - the same code
         for every application;
      5. writes the shared Rust crate into
         <frontend>/platform/codebrix-webplatform (SharedRustCrate.ExtractTo);
      6. writes the cargo configuration, <frontend>/.cargo/config.toml, for
         the crate mode (pointing at the one vendor folder);
      7. THE FRONTEND'S Cargo.lock (see THE FRONTEND'S Cargo.lock below):
         when the frontend has NO Cargo.lock yet, writes the platform's as its
         starting point (the platform's versions), with the platform's MARKER
         LINE as its third line. Commit the file. In
         CrateMode.PlatformCratesOnly it then compares the lock file with the
         vendor folder: an entry that names a version of a crate the folder
         holds ONLY in other versions (a platform crate or a bundle's crate
         that moved with a package upgrade) is STALE. WITH the marker line,
         exactly those entries are brought in step by running
         `cargo update --offline -p <crate> ...` in the frontend folder (every
         other entry stays as it is; the result's LockFileRepairs says what
         changed). WITHOUT it, the file is never touched: the result's
         LockFileWarning (also written to Output) names the stale entries and
         the exact command to run. A lock file with nothing stale is never
         touched, marker or not;
      8. THE TAILWIND STYLESHEET: when the frontend uses Tailwind (its input
         stylesheet, <frontend>/tailwind.css, exists) and the generated one
         (<frontend>/assets/generated/tailwind.css, the file the
         application's asset!("/assets/generated/tailwind.css") names and dx
         normally writes during a build) is MISSING, it starts the packaged
         Tailwind program once, by its full path - `tailwindcss -i <input> -o
         <output>` in the frontend folder. An existing stylesheet is never
         touched (dx rewrites it on every build). When the packaged
         program is not beside the build program, or fails, Materialize
         does NOT fail - the result says so (Stylesheet, StylesheetMessage),
         and the message is also written to Output. Switch the step off with
         GenerateMissingStylesheet = false.
      9. THE IGNORE FILES: a .gitignore in every folder the library owns
         (see GIT: WHAT IS BUILD OUTPUT), written again whenever it is
         missing or differs - on every run, whether anything else changed
         or not. Writing one does not count as a change (WasUpToDate stays
         true; it is listed in no result).
    THE LAYOUT IS FIXED: src/generated, platform/codebrix-webplatform,
    platform/vendor (one, in the first application's frontend),
    .cargo/config.toml, target/ (dx's data in target/dx-home), tailwind.css
    and assets/generated/tailwind.css in each frontend folder, and
    frontend-built/ in the backend project's folder. None of them is an
    option. A Dioxus.toml (or dioxus.toml) that sets tailwind_input or
    tailwind_output to anything else makes MaterializeAsync fail FIRST
    (nothing is written), and BuildAsync / ServeAsync fail before dx starts:
    remove the setting (do not set either at all).
    Only changed files are rewritten, so cargo does not rebuild for nothing.
    AFTERWARDS PLAIN `cargo check`, `cargo test` AND `cargo build` WORK in
    every frontend folder - offline, in the default crate mode - and so does an
    editor's Rust support, on a fresh clone too: clone, Materialize, cargo
    check. (Unless the result reports StylesheetMissing: then they fail on
    the asset!() until a build has run.)

    public sealed class MaterializeResult    // the FIRST application's
    {
        string ApplicationName;                  // "app" for the default one
        IReadOnlyList<MaterializeResult> Applications;
                                                 // one per application, in
                                                 // order; the first is this
                                                 // object
        BackendMap Map;                          // what the mapper read
        IReadOnlyList<string> GeneratedFiles;    // written or removed
        IReadOnlyList<string> SharedCrateFiles;  // written or removed
        bool VendorChanged;                      // crates written / removed
        bool CargoConfigurationWritten;
        bool LockFileWritten;                    // a starting Cargo.lock
        bool LockFileMarked;                     // Cargo.lock carries the
                                                 // marker line
        IReadOnlyList<LockFileRepair> LockFileRepairs;
                                                 // entries brought in step
                                                 // (marked file only)
        IReadOnlyList<string> StaleLockFileEntries;
                                                 // "name version" of an
                                                 // UNMARKED file, not changed
        string LockFileUpdateCommand;            // the command for those, run
                                                 // in the frontend folder;
                                                 // null when nothing is stale
        string LockFileWarning;                  // a message fit to show with
                                                 // that command; empty if none
        StylesheetOutcome Stylesheet;            // see below
        string StylesheetMessage;                // a sentence fit to show
        bool StylesheetMissing;                  // missing and not generated
        bool WasUpToDate;                        // nothing written for this
                                                 // application (a lock-file
                                                 // repair counts as written)
        bool AllWereUpToDate;                    // nothing written for any
        IReadOnlyList<CrateBundleOutcome> CrateBundles;
                                                 // per registered bundle, in
                                                 // registration order (the
                                                 // same for every application)
        IReadOnlyList<string> AddedCrates;       // "name version" this
                                                 // application's frontend adds
                                                 // from crates.io
                                                 // (ApplicationAddsCrates);
                                                 // empty otherwise
        IReadOnlyList<string> RecompiledCrates;  // vendored crates whose
                                                 // content changed under the
                                                 // same version; compiled
                                                 // again on the next build
    }

    public sealed class CrateBundleOutcome   // ...FrontendBuilder.Crates
    {
        string Name;                             // the bundle's
        string Origin;                           // "<package> <version>"
        IReadOnlyList<string> AddedCrates;       // "name version", only it
        IReadOnlyList<string> SharedCrates;      // "name version", already
                                                 // there, identical (one
                                                 // copy is kept)
    }

    public sealed class LockFileRepair       // ...FrontendBuilder.Crates
    {
        string Crate;                            // the crate's name
        string OldVersion;                       // the version that was locked
        string NewVersion;                       // the version locked now; null
                                                 // when cargo dropped the crate
        string ToString();                       // "name old -> new"
    }

    public enum StylesheetOutcome   // CodeBrix.WebPlatform.FrontendBuilder.Stylesheet
    {
        Generated,                   // it was missing; Tailwind wrote it
        AlreadyPresent,              // left alone
        NotApplicable,               // no input stylesheet: no Tailwind here
        SwitchedOff,                 // GenerateMissingStylesheet = false
        SkippedTailwindNotAvailable, // missing: no packaged Tailwind beside the program
        SkippedTailwindFailed,       // missing: Tailwind ran and failed
    }

    Fails when: a frontend folder has no Cargo.toml; its Dioxus.toml moves
    the Tailwind stylesheets (see above); neither backend option is set;
    the project does not exist or does not build; the contract is not fully
    declared (every problem listed); src/generated holds a file without
    the generated marker; the shared crate's folder holds something else; the
    vendor folder holds files this library did not write (no stamp); a
    frontend's .cargo/config.toml was not written by this library; the
    platform's crates are not beside the build program (the package was not
    restored, or the program was copied without its frontend-crates folder);
    a crate bundle cannot be read or breaks the strict rule (see CRATE
    BUNDLES; nothing is written then); in CrateMode.ApplicationAddsCrates, a
    frontend's crates conflict with the provided ones (the message explains
    each conflict), cannot be resolved, cannot reach crates.io, or include a
    git dependency; bringing a MARKED Cargo.lock in step
    fails (cargo is missing, or the frontend's Cargo.toml asks for a version
    the vendor folder does not hold) - the file is then left exactly as it
    was, and the message says what to do. A stale UNMARKED lock file is NOT
    a failure of MaterializeAsync: the command it names needs the vendor
    folder and the cargo configuration MaterializeAsync has just written.

STEP 3 - BuildAsync / ServeAsync
    BuildAsync builds EVERY application, one after the other, by running dx
    in its frontend folder, each from a clean target/dx folder:
        dx <GetDxBuildArguments(configuration, name, wasmSplit)>
    (--base-path <name> for a named application, --wasm-split for one built
    with splitting, --features codebrix-webplatform/prerender for one whose
    pages a release build prerenders) with this environment:
        PATH     the packaged Tailwind's folder FIRST (tailwind/<rid>/ beside
                 the build program; dx runs the tailwindcss it finds on
                 PATH, so a Tailwind installed on the machine is never the
                 one it runs), then the packaged wasm-opt's folder (when the
                 WasmShrink package has one for this machine), then
                 wasm-bindgen's folder, then the existing PATH;
        DX_HOME  the application's own <frontend>/target/dx-home
                 (DxHomeDirectory): a folder the build owns, because dx looks in
                 its own data folder BEFORE PATH, and a wasm-opt some other dx
                 once downloaded there would be used instead;
        the loader's search variable - LD_LIBRARY_PATH (Linux),
                 DYLD_LIBRARY_PATH (macOS), PATH (Windows) - with
                 Libgit2Directory FIRST (see DX NEEDS libgit2);
        DX_SKIP_WASM_OPT  "1" for an unsplit Release build with Shrink =
                 false, "0" otherwise (so a value in your own environment
                 never decides it).
    Only dx's process gets these; the build program's own environment is not
    changed. ServeAsync starts dx with the same environment.
    It fails when dx fails or leaves no index.html.
    BEFORE dx is started, BuildAsync (every application) and ServeAsync (the
    one it serves) - in CrateMode.ApplicationAddsCrates after bringing the
    crates each frontend adds in step again (a crate added to a Cargo.toml
    since the last materialize is fetched then; a conflict is refused as in
    MaterializeAsync) - check, in both crate modes, that no
    frontend's Cargo.lock is stale (see STEP 2, item 7): a stale one is a
    FrontendBuildException with the stale entries and the exact
    `cargo update --offline -p ...` command, and dx is not started - so the
    developer reads that message instead of cargo's "failed to select a
    version" from inside dx's output.
    THEN BOTH RUN STEP 1 THEMSELVES and refuse, before anything is started,
    when something they need is MISSING: Rust (too old, or without the
    WebAssembly target), the packaged Tailwind (not beside the build program,
    or does not start), dx and wasm-bindgen, the libgit2 library, and -
    for BuildAsync, only when the build will shrink - wasm-opt. The
    FrontendBuildException's message starts "The build cannot start: ..."
    (or "dx serve cannot start: ...") and lists each missing item with the
    check's own advice. So a build program without the packaged Tailwind gets
    that sentence, not
    dx's "Failed to hash asset .../assets/generated/tailwind.css" - and never
    a build
    that quietly keeps an old generated stylesheet. Calling
    CheckPrerequisitesAsync first yourself is still useful to fail before
    slower work (MaterializeAsync builds the backend), as WorkSite's build
    program does.

    A RELEASE BUILD WITH RobotsTxt, Sitemap OR PreRender ON does more, in this
    order: it checks those settings; builds the backend and asks its page class
    for the pages of the site (Sitemap, PreRender); runs dx; compiles each
    prerendered frontend for this machine, starts the backend and draws the
    pages (PreRender); and only then touches the built frontend folder.
    Whatever stops such a build stops it before that. See ROBOTS.TXT AND THE
    SITEMAP and PRERENDERED PAGES.

    THE BUILT FRONTEND FOLDER. backendProjectDirectory is the BACKEND
    PROJECT'S FOLDER (its content root, where its .csproj is), which must
    exist; the library appends frontend-built (BuiltFrontend.FolderName,
    fixed) itself and creates that folder. Once EVERY application has been
    built, BuildAsync fills it:
      - the default (root) application's site goes into frontend-built/
        itself, a named application's into frontend-built/<name>/, and the
        manifest codebrix-frontends.toml beside them (for the backend; see
        BACKEND: HOW THE FRONTEND APPLICATIONS ARE SERVED), with the
        folder's own .gitignore;
      - the folder belongs to the build entirely: afterwards it holds
        EXACTLY what the build wrote - everything else in it (an old
        application's folder, a stray file) is removed, except its
        .gitignore. wwwroot/ is never touched by the build;
      - a default application's site with an entry named like another
        application (a folder "sales" beside an application "sales") is
        refused with a FrontendBuildException, before the folder is
        touched;
      - then the prerendered pages (in _codebrix-prerendered/ of their
        application's folder), robots.txt and the sitemap files, for the
        settings that are on; a built site with an entry of the first name, or
        a file of the others' names, is refused before the folder is touched;
      - then, beside each compressible file of the built applications, the
        compressed copies CompressOutput asks for (<name>.br and <name>.gz
        for a Release build by default, none for a Debug build; see
        COMPRESSION).
    Without a backendProjectDirectory (null) each site stays where dx left
    it (GetOutputDirectory), no manifest is written and nothing is
    compressed. A blank string, or a folder that does not exist, is refused
    before anything starts.

    BUILDING ONE APPLICATION. BuildAsync(applicationName, configuration,
    backendProjectDirectory) builds only that application (null, "" or
    "app": the root application; an unknown name is a FrontendBuildException
    listing the applications), with the same checks, and replaces only its
    part of frontend-built/: a named application's sub-folder; for the root
    application, the top-level entries that are not a registered named
    application's folder, the manifest or the .gitignore. The other
    applications' output stays as it is - or missing, which is not an error
    at build time (the backend reports what it finds). The manifest is
    written for ALL registered applications, robots.txt and the sitemap for the
    whole site, of the applications' files only this one's are
    compressed, and result.Applications holds only this result. A build
    program can offer it as an argument:
        var built = name == null
            ? await frontend.BuildAsync(FrontendConfiguration.Release, backend)
            : await frontend.BuildAsync(name, FrontendConfiguration.Release,
                backend);

    THE MESSAGES call the application without a name "the root application"
    ("Building the root application for development ...", "Compressed 12
    files of the root application in frontend-built ..."), and a named one
    "the frontend application 'sales'"; a single application is "the
    frontend". Its name in the manifest and in FrontendApplication.DefaultName
    stays "app".

    public sealed class FrontendBuildResult   // the FIRST application's
    {
        string ApplicationName;                  // "app" for the default one
        IReadOnlyList<FrontendBuildResult> Applications;
                                                 // one per application, in
                                                 // order; the first is this
                                                 // object
        FrontendConfiguration Configuration; string OutputDirectory;
        bool Shrunk; WasmOptSource WasmOpt; HostTools Tools;
        bool WasmSplit;                          // built with splitting
        int SharedChunks;                        // the shared chunks dx made
                                                 // (split builds; else 0)
        string BuiltFrontendDirectory;           // <backend>/frontend-built;
                                                 // null without a backend
                                                 // project folder
        string BuiltApplicationDirectory;        // that folder itself, or
                                                 // frontend-built/<name>
        int BuiltFileCount;                      // files copied for it
                                                 // (dx's files; the .br /
                                                 // .gz copies, the manifest
                                                 // and .gitignore not
                                                 // counted)
        string ManifestFile;                     // the manifest written;
                                                 // null without a backend
                                                 // project folder
        FrontendCompressionResult Compression;   // the copies written for
                                                 // it (see COMPRESSION);
                                                 // null without a backend
                                                 // project folder
        FrontendSiteFiles SiteFiles;             // robots.txt and the sitemap
                                                 // (see ROBOTS.TXT AND THE
                                                 // SITEMAP); the same object
                                                 // for every application;
                                                 // null without a backend
                                                 // project folder
        FrontendPreRenderingResult PreRendering; // its prerendered pages and
                                                 // the skipped ones (see
                                                 // PRERENDERED PAGES); null
                                                 // when none were asked for
        IReadOnlyList<string> CompilerWarnings;  // the Rust compiler's
                                                 // warnings, each whole,
                                                 // without colour codes;
                                                 // empty when none. After
                                                 // dx's, those only the build
                                                 // for this machine gave
                                                 // (prerendered pages)
        FrontendSizeReport Sizes;                // its WebAssembly files'
                                                 // sizes (see THE SIZE
                                                 // REPORT AND FUNCTION NAMES)
    }

    THE COMPILER'S WARNINGS. A build that succeeds shows none of dx's own
    output, so BuildAsync reads the Rust compiler's warnings out of it and
    writes them to Output ("The Rust compiler gave 1 warning(s) for the root
    application:" and each warning as rustc prints it), and hands them over in
    CompilerWarnings. A build that fails shows the end of dx's output, as
    before.

    THE SIZE REPORT AND FUNCTION NAMES. After every build, BuildAsync reads
    the WebAssembly files of each application's site (in .NET; no program is
    run) and writes one line per file to Output - the main file, and for a
    build with splitting every shared chunk and every piece - with its size,
    the sizes of its .br / .gz copies where they were written, and its code
    and data; result.Sizes holds the same:

        public sealed class FrontendSizeReport   // ...FrontendBuilder.Sizes
        {
            IReadOnlyList<WasmFileSize> Files;   // main, shared chunks, pieces,
                                                 // other .wasm files
            long Bytes; long BrotliBytes;        // all files (a file without
                                                 // a .br copy counts itself)
            bool HasFunctionNames;
        }
        public sealed class WasmFileSize
        {
            string Path;                         // in the site: assets/...
            WasmFileKind Kind;                   // Main, Piece, SharedChunk,
                                                 // Other
            long Bytes; long? BrotliBytes, GzipBytes;
            long CodeBytes, DataBytes; int FunctionCount;
            bool HasFunctionNames;
            IReadOnlyList<WasmCrateSize> Crates; // largest first; empty
                                                 // without names
        }
        public sealed class WasmCrateSize { string Crate; long CodeBytes;
                                            int FunctionCount; }

    A shipped file carries no function names, so the code is broken down BY
    CRATE only in a build with KeepFunctionNames = true (Output then adds a
    "code by crate:" line under each file). A function counts for the crate
    that DEFINES it: generic code for the crate it is written in, whatever it
    was instantiated for (core::ptr::drop_glue<MyType> is core's). Functions
    named without a Rust name are WasmCrateSize.OtherNames, functions without
    a name WasmCrateSize.NoName. Such a build is for PROFILING and for this
    report (a browser's CPU profile then shows the Rust functions instead of
    wasm-function[N]); never ship it. dx is started with --keep-names and, for
    a release build, --debug-symbols true, so wasm-opt keeps the names. In
    an application built WITHOUT splitting it keeps the debug information the
    compiled standard library carries as well, which makes the main file much
    larger and leaves wasm-opt less free to optimise; to keep the names
    without it, the frontend's Cargo.toml can set `strip = "debuginfo"` in
    [profile.release] (dx then removes the debug information before wasm-opt
    runs, and the names stay). A split build's files carry the names only.

    ServeAsync(applicationName) runs `dx serve --platform web [--base-path
    <name>] [--features <features>]` in that application's folder, with the
    same environment, its own ServeFeatures (or the options'), passes dx's
    output to Options.Output, and returns dx's exit code when it ends (cancel
    the token to stop it). Which application:
      - a name: that application; an unknown name is a FrontendBuildException
        listing the names;
      - no name (null, "", or ServeAsync without the argument): the
        application without a name; if there is none and there is exactly one
        application, that one; otherwise a FrontendBuildException listing the
        names.
    ServeAsync does NOT split the bundle, whatever WasmSplit says: hot reload
    serves one WebAssembly file, and its split points are ordinary code that
    is already loaded (see CODE SPLITTING). Nor does it compress anything (dx
    serve answers the browser itself; CompressOutput is for BuildAsync). Use
    BuildAsync to see the split pieces.

    THE DEV SERVER AND THE BACKEND. The frontend's API calls need a running
    backend. dx serve passes /api to it with a [[web.proxy]] table in the
    frontend's Dioxus.toml (the backend's real address and port):

        # Dioxus.toml of the frontend: dx serve passes /api to the backend.
        [[web.proxy]]
        backend = "http://localhost:5210/api"

    The PATH of the backend address is the prefix that is passed on (it must
    not be empty): /api, /api/ and every address below it go to that host and
    port with their full path and query (/api/sales/summary ->
    http://localhost:5210/api/sales/summary); a trailing slash makes no
    difference. One table per prefix ([[web.proxy]] may repeat). dx sets Host
    to the backend's and adds x-proxied-by-dioxus: true; the other headers
    (the X-Requested-With marker included) pass through, and WebSockets are
    proxied too. The proxy is at the site root, so it works for an
    application served below a name (/sales/... pages calling /api/...).
    REST calls work through it as they are. THE HUBS answer 403
    forbidden_origin through it: the browser's Origin is the dev server's
    (http://localhost:8080) while the request reaches the backend. List the
    dev server's origin in the backend, normally only in Development, and
    leave RequireHubOrigin on (see BACKEND API REFERENCE: THE OPTIONS):

        builder.Services.AddPlatformBackend(options =>
        {
            if (builder.Environment.IsDevelopment())
            {
                options.AdditionalHubOrigins.Add("http://localhost:8080");
            }
        });

    Use the port dx serves on.

    A FILE OF THE BUILD PROGRAM'S OWN (a generated notices file, for
    example) goes into frontend-built/ with WriteBuiltFile, which gives it
    the compressed copies a build would:

        public FrontendCompressionResult WriteBuiltFile(
            string backendProjectDirectory, string relativePath,
            byte[] content,
            FrontendConfiguration configuration = FrontendConfiguration.Release,
            CancellationToken cancellationToken = default);
        public FrontendCompressionResult WriteBuiltFile(
            string backendProjectDirectory, string relativePath, string text,
            FrontendConfiguration configuration = FrontendConfiguration.Release,
            CancellationToken cancellationToken = default);
            // the text as UTF-8 without a byte order mark, as given

      - backendProjectDirectory: the folder BuildAsync got; it must exist
        (frontend-built/ and its .gitignore are created when missing).
        relativePath: relative to frontend-built/, "/" or "\" separated
        ("THIRD-PARTY-NOTICES.txt", "legal/NOTICES.txt"); the file's address
        is that path (/THIRD-PARTY-NOTICES.txt).
      - The copies are a build's for that extension: CompressOutput, or for
        configuration's default (Release: Brotli and gzip; Debug: none),
        and CompressibleExtensions, each only when smaller; copies of an
        earlier version that are not written again are removed. Pass the
        build's configuration. The result's Files holds the file when it was
        compressed (empty otherwise); RemovedCopyCount counts the removed
        copies.
      - REFUSED (FrontendBuildException, nothing written): a blank or
        missing backend project folder; a blank or rooted path, or one with
        a "." or ".." segment; the manifest's name at the top; any
        .gitignore; a .br / .gz name; a path inside (or naming) a
        registered named application's folder; one with the folder name of the
        prerendered pages in it; an existing folder; a file
        the root application's built site holds; for a release build,
        robots.txt while RobotsTxt is on and any sitemap*.xml while Sitemap
        is, which the build writes itself; a CompressOutput or
        CompressibleExtensions a build would refuse.
      - ITS LIFETIME: such a file does NOT survive a build that replaces its
        place. A full BuildAsync and a build of the root application remove
        it (and its copies) like anything else the build did not write; a
        named application's build leaves it alone. Write it after EVERY
        build.

    Call MaterializeAsync before BuildAsync or ServeAsync; neither does it by
    itself (a build program may run checks of its own in between).

THE PLATFORM'S CRATES
    The platform's crates are every crate a platform frontend may use without
    adding crates of its own: the shared crate's dependencies (dioxus,
    reqwest, serde, serde_json, web-sys, js-sys, wasm-bindgen,
    wasm-bindgen-futures, futures-core and what they need) with the Dioxus
    features the platform offers (minimal, web, router, document, mounted,
    asset, wasm-split, and devtools for hot reload), an XML reader,
    roxmltree, a DEFLATE / zlib / gzip reader and writer, flate2 (both
    below), and Dioxus's HTML renderer, dioxus-ssr, at the platform's
    versions, as crates.io published them - except the crates the platform
    changes: web-sys, with its additive declarations released, and
    dioxus-core, with a defect of suspense mended (both below), and
    any crate PlatformCrates.ReadNotices() says is MODIFIED (each changed
    file begins with a notice of the change). An
    application chooses, with PlatformFrontendOptions.CrateMode, where its
    frontend's crates come from:

    CrateMode.PlatformCratesOnly (THE DEFAULT)
        The crates - the platform's and those of the registered crate
        bundles (see CRATE BUNDLES) - are written into the frontend
        (platform/vendor; with several applications, the first one's, shared
        by all) and the cargo configuration replaces crates.io with that
        folder and switches cargo to offline mode:

            [source.crates-io]
            replace-with = "codebrix-webplatform-crates"
            [source.codebrix-webplatform-crates]
            directory = "platform/vendor"
            [net]
            offline = true

        (directory is the path from that frontend to the vendor folder.)
        In both modes the file ends with a patch table that gives the shared
        crate's package names to the frontend's own copies (see SHARING
        RUST CODE BETWEEN FRONTENDS):

            [patch.crates-io]
            codebrix-webplatform = { path = "platform/codebrix-webplatform" }
            codebrix-webplatform-types = { path = "platform/codebrix-webplatform/types" }
            codebrix-webplatform-macros = { path = "platform/codebrix-webplatform/macros" }
        Nothing is downloaded, ever. A crate (or a version) that is not among
        the platform's or a registered bundle's is an error ("no matching
        package"); that is the moment to switch mode.

    CrateMode.ApplicationAddsCrates
        For an application that adds crates of its own from crates.io - it
        MAY add any crate. The platform's crates AND the registered crate
        bundles' crates are still written into the vendor folder and used
        exactly as in the default mode; the crates the frontend adds sit
        BESIDE them. MaterializeAsync works out what each frontend adds
        (cargo resolves the frontend against crates.io with every provided
        crate fixed at the version provided), fetches exactly those crates
        into the same vendor folder and writes the default mode's cargo
        configuration: cargo then builds from that one folder, OFFLINE, and
        can never take a provided crate from anywhere else. The result's
        AddedCrates lists them. Nothing is fetched when the folder already
        serves the frontend. The crates behind the frontend's own cargo
        FEATURES count too (every feature is switched on while the crates
        are worked out, as cargo's lock file and cargo vendor do), so
        `cargo build --features x` finds them as well.
        SIDE BY SIDE. An added crate that depends on a provided crate at a
        version the provided one satisfies (a requirement such as serde =
        "1") uses the provided copy; several bundles mix with added crates
        the same way. No warning, no extra step.
        A CONFLICT IS REFUSED. When the frontend's own Cargo.toml, or one of
        its crates, or a crate further down, asks for a version of a provided
        crate that the provided version does not satisfy - an exact
        requirement on an older release (serde_json = "=x.y.z"), or a crate
        that needs an older major release of a crate the platform provides
        (syn) - cargo would take that
        crate from crates.io in place of the provided one, or as a second
        copy. MaterializeAsync (and BuildAsync / ServeAsync) refuse that
        with a FrontendBuildException that names, for each conflict, the
        crate the frontend names, the crates in between, the crate in
        conflict, the version asked for, the version provided and by whom,
        and what to do; nothing is fetched and the Cargo.lock is left as it
        was:
            - <crate> <version>, which the frontend names in its Cargo.toml,
              asks for syn <requirement>, but the platform provides syn
              <version>; cargo would fetch syn <version> from crates.io as a
              second copy.
        What to do: ask for a version the provided one satisfies ("1" rather
        than "=x.y.z"); use a release of the crate that accepts the
        provided version (often a newer one), or another crate; or use
        releases of the platform and of the packages that bring crate
        bundles that carry the version needed.
        ONLY WHAT A FRONTEND BUILD COMPILES CAN CONFLICT. cargo resolves (and
        vendors) the crates of EVERY platform, but a frontend build compiles
        its crates for the browser (wasm32-unknown-unknown) and, on the
        machine that builds, the build scripts and proc macros with what
        they need. A second version of a provided crate that only other
        platforms reach - windows-sys 0.60 under an added crate's
        [target.'cfg(windows)'.dependencies], say - is no conflict: it is
        put into the vendor folder (the offline build needs it to resolve),
        a line on Output says so, and it is never compiled into the
        frontend. One a build script or a proc macro needs on the build
        machine is a conflict. So the answer can DIFFER BY BUILD MACHINE: a
        crate whose proc macro needs a second windows-sys only on Windows is
        refused when the build program runs on Windows and accepted on Linux
        or macOS; it is worked out again on every machine that builds. A
        condition the platform cannot judge (a --cfg name of the build's
        own) counts as one that holds. Should a later change make such a
        copy reachable, the next materialize, build or serve refuses it and
        takes it out of the vendor folder.
        GIT AND OTHER REGISTRIES ARE REFUSED (a change from the earlier form
        of this mode, in which cargo fetched every crate itself): a
        dependency on a git repository, or on a registry other than
        crates.io (registry = "...", registry-index = "..."), in the
        frontend's Cargo.toml, a path crate's, or a [patch] table, is refused
        with a FrontendBuildException that names it, before anything is
        fetched - every build runs offline from the one vendor folder, which
        holds crates.io's crates only. What to do: use a release on
        crates.io, or copy the crate's source into a path crate of the
        application's own (its dependencies then come from crates.io as the
        frontend's do).
        AFTER CHANGING THE FRONTEND'S CRATES (a crate added to, or removed
        from, its Cargo.toml):
          * THE BUILD PROGRAM NEEDS NO EXTRA STEP. MaterializeAsync,
            BuildAsync and ServeAsync work the added crates out again by
            themselves before dx starts.
          * WHILE ServeAsync RUNS, the platform watches the frontend's
            Cargo.toml: a moment after it is saved with new content, the
            crates are worked out again and fetched into the vendor folder
            (a line on Output says so; a conflict is explained there and dx
            serve goes on). dx itself does not rebuild because Cargo.toml
            changed: its next rebuild - when a source file is saved, as when
            the new crate's first use is written - builds with the crate. No
            restart is needed. (A save of a .rs file that races the fetch
            gets cargo's "no matching package" once; the next save builds.)
          * PLAIN cargo AND EDITOR TOOLING (cargo check / test / run in the
            frontend folder, rust-analyzer) build OFFLINE from the vendor
            folder, so until the build program has run once (materialize,
            build or serve) a crate added since then is reported as "no
            matching package named ..." - in an editor, as an error on the
            frontend's Cargo.toml. That is the one moment this mode shows
            anything: run the build program (or keep a serve running), and
            the error goes. Nothing else needs doing.
        This mode needs crates.io when something new is to be fetched, and
        cargo and rustc. The crates are worked out in a TEMPORARY COPY of the
        frontend's manifests and Cargo.lock: the frontend's own Cargo.lock
        and .cargo/config.toml are never written meanwhile (a dx serve
        running at the same time is not disturbed, and a build program
        stopped half-way leaves both as they were). While the crates are
        worked out, a cargo configuration of the developer's in a folder
        above the frontend is not read (only while working them out; builds
        read it as usual).
        The crates an application adds are its own to record in its notices
        and to judge for their licences.

    Either way the frontend keeps a SMALL Cargo.toml of its own: the shared
    crate as a path dependency, dioxus with the features it uses, the
    platform crates its own code names directly, and - in the second mode -
    any crate of its own. Its Cargo.lock is its own (commit it; see THE
    FRONTEND'S Cargo.lock for what the build may change in it). Everything
    MaterializeAsync writes - platform/codebrix-webplatform/,
    platform/vendor/, src/generated/, .cargo/ - is build output: never edit
    it; each of those folders ignores itself in git (see GIT: WHAT IS BUILD
    OUTPUT). A cargo setting of the
    application's own belongs in a .cargo/config.toml in a folder ABOVE the
    frontend (cargo reads both).

    public static class PlatformCrates      // ...FrontendBuilder.Crates
    {
        public static IReadOnlyList<string> ReleasedWebSysFeatures { get; }
            // the web-sys cargo features whose files carry released
            // declarations (below), sorted
        public static string ReleasedWebSysFeaturesText { get; }
            // the same list as its file: "#" comment lines, one name a line
        public const string FolderName = "frontend-crates";
        public const string ArchiveFileName = "platform-crates.zip";
        public const string NoticesFileName =
            "THIRD-PARTY-NOTICES-PlatformCrates.txt";
        public const string StampFileName = ".codebrix-platform-crates";
        // each takes (string applicationBaseDirectory = null): the build
        // program's folder; null = AppContext.BaseDirectory of the program
        public static string GetDirectory(...);    // <it>/frontend-crates
        public static string GetArchivePath(...);  // .../platform-crates.zip
        public static string GetNoticesPath(...);  // .../THIRD-PARTY-NOTICES-..
        public static string ReadNotices(...);     // the text; throws
            // FrontendBuildException when the file is missing
        public static string LockFileText { get; } // the platform's Cargo.lock
    }
    // and, in the same class:
        public const string LockFileMarker;       // the marker line (below)
        public const string LockFileMarkerPrefix; // how it is recognised
    public enum CrateMode { PlatformCratesOnly, ApplicationAddsCrates }

WEB-SYS: THE RELEASED DECLARATIONS
    crates.io's web-sys hides many declarations behind one global build
    switch, --cfg=web_sys_unstable_apis (gamepad rumble, the screen wake
    lock, WebGPU, WebCodecs, WebUSB, Web Serial, WebHID, Bluetooth, the async
    clipboard, view transitions, the file system access and more). The
    switch is all or nothing, and it also REPLACES some stable declarations
    with other forms. The platform's web-sys RELEASES every such declaration
    that only adds to the crate: it is there WITHOUT the switch, behind its
    cargo feature like any other web-sys declaration. The few that would
    replace a stable form stay hidden, so MouseEvent's client_x / screen_x /
    offset_x / page_x (i32), Element's and HtmlElement's scroll_top /
    scroll_left, Performance's mark and measure (and their unstable
    overloads), Geolocation's get_current_position / watch_position and the
    2D canvases' get_image_data / put_image_data keep their stable forms.
      * USE ONE by naming its cargo feature in the crate's Cargo.toml, as for
        any web-sys feature:
            web-sys = { version = "...", features = ["Gamepad",
                "GamepadHapticActuator", "GamepadEffectParameters",
                "GamepadHapticEffectType"] }
            let _ = pad.vibration_actuator()
                .play_effect_with_params(GamepadHapticEffectType::DualRumble, &params);
      * NEVER SET --cfg=web_sys_unstable_apis (RUSTFLAGS, a cargo
        configuration): it is not needed for the released declarations and
        it would switch the stable forms above to their replacements.
      * Do not declare bindings of your own for something web-sys has; and a
        released declaration is still one that upstream may change when the
        platform takes a later web-sys.
      * Which features carry released declarations:
        PlatformCrates.ReleasedWebSysFeatures (the documentation's "This API
        is unstable" notes are upstream's, and stay).
      * This is the platform's copy: in CrateMode.ApplicationAddsCrates it is
        the one used as well (a crate asking for another web-sys conflicts).
      * THE CHANGE NOTICES: every binding file of web-sys that the platform
        changed begins with a notice of the change (plain `//` comments:
        modified from the crates.io release, what was changed, by which
        project, where it is recorded), as the Apache License 2.0 - the
        licence used for web-sys - asks of modified files; the licence text
        stays inside the crate. A package that carries the platform's web-sys
        carries it byte for byte, notices included; never strip them.

DIOXUS-CORE: WHAT IS BEHIND A SUSPENSE FALLBACK
    The platform's dioxus-core writes nothing to the page for what is behind a
    SuspenseBoundary's fallback, and never gives two nodes of a page the same
    ElementId. In crates.io's release both can happen when a boundary that was
    shown goes behind its fallback again, for example when the backend's answers
    come before a lazily loaded piece; the application can then stop with
    "node.setAttribute is not a function". Nothing is to be done for it.
      * ONE DIFFERENCE TO KNOW, with one boundary inside another (Dioxus itself
        puts one around every application): the effects (use_effect) of a
        component that is created, or comes out of its own suspense, while an
        OUTER boundary shows its fallback run when the outer boundary shows the
        component, not while it is hidden.

AN XML READER: roxmltree
    Every frontend may use roxmltree, a crate that READS XML into a read-only
    tree (elements, attributes, text, namespaces, positions); it does not
    write XML. Name it in the frontend's Cargo.toml at the platform's version
    (roxmltree = "..."); it needs nothing beyond the platform's crates.

DEFLATE, ZLIB AND GZIP: flate2
    Every frontend may use flate2, a crate that COMPRESSES AND DECOMPRESSES
    DEFLATE data in its three framings - raw DEFLATE, zlib and gzip - through
    readers and writers (flate2::read::GzDecoder, flate2::read::ZlibDecoder,
    flate2::write::GzEncoder and the like): for example compressed layer data
    in a map file, a .gz file fetched from the backend, or data compressed
    before an upload. It is the PURE-RUST form (flate2's default backend,
    miniz_oxide), with no C library, and it compiles for the browser. Name it
    in the frontend's Cargo.toml at the platform's version (flate2 = "...")
    with its default features; the C-library backends (the zlib, zlib-ng and
    cloudflare_zlib features) and the zlib-rs backend are not carried. A
    package that needs DEFLATE (the WebGpu package's PNG decoder, for one)
    uses this same copy. The browser already decodes a whole answer that the
    backend compressed for transport (see COMPRESSION); flate2 is for data
    that is compressed in itself.

THE FRONTEND'S Cargo.lock
    The frontend's Cargo.lock is the application's file and is committed.
    WHAT THE BUILD DOES TO IT, and nothing else:
      * NO FILE: MaterializeAsync writes the platform's lock file as the
        starting point, with this MARKER LINE as its THIRD line, directly
        after cargo's own two header comment lines:

            # CodeBrix.WebPlatform keeps this file in step with the platform's crates. Remove this line to manage the file yourself.

        (PlatformCrates.LockFileMarker; recognised by its start,
        PlatformCrates.LockFileMarkerPrefix, so a later version may reword
        the rest.)
      * MARKER PRESENT, CrateMode.PlatformCratesOnly: when the lock file names
        a version of a crate that the vendor folder (the platform's crates
        and the registered bundles') holds ONLY in other versions - after a
        package upgrade moved that crate - MaterializeAsync runs
        `cargo update --offline -p <crate> ...` for EXACTLY those crates in
        the frontend folder, after the vendor folder and the cargo
        configuration are written. Every other entry stays as it is: crates
        that did not move, crates the vendor folder does not carry at all,
        and a version the folder holds beside another. The marker line
        stays. MaterializeResult.LockFileRepairs says what changed (crate,
        old version, new version); commit the changed file. When the update
        fails, the file is left exactly as it was and MaterializeAsync throws
        a FrontendBuildException that says what to do.
      * MARKER ABSENT: the file is the developer's. The build NEVER changes
        it. When it is stale, MaterializeAsync reports it (LockFileWarning,
        StaleLockFileEntries, LockFileUpdateCommand, and a WARNING line on
        Output) with the exact command, and BuildAsync / ServeAsync refuse to
        start dx with the same message. Run the command in that frontend
        folder, then commit the file.
      * CrateMode.ApplicationAddsCrates: the same as above, once the crates
        the frontend adds are in the vendor folder (both modes build offline
        from it); working out the added crates never writes the file (it is
        done in a temporary copy). The first offline build after a crate was
        added completes the file, as cargo does.
      * A lock file whose versions all exist is never touched, marker or not.
    WHAT THE DEVELOPER CANNOT DO: move the marker line. cargo keeps a comment
    on the third line, on an ordinary build and when it rewrites the file,
    but it DELETES one at the end of the file, and a comment above its own
    header makes it write the header again. Leave the line where it is.
    REMOVING the line is how the developer takes the file over; putting it
    back as the third line hands it to the platform again.

NOTICES FOR A BUILT SITE
    The WebAssembly file of a platform application contains third-party code:
    the platform's crates it compiles in, and the shared crate's SignalR
    client (derived from the MIT-licensed signalr-client crate). The notices
    for all of it are generated with the package and handed to the build
    program:

        string platformNotices = PlatformCrates.ReadNotices();

    Serve them with the site - typically as THIRD-PARTY-NOTICES.txt beside
    the built site, after the application's own notices (crates it adds,
    its stylesheet tool, anything else it ships). The generated file is
    BUILD OUTPUT: write it into frontend-built/ with WriteBuiltFile (see
    STEP 3, A FILE OF THE BUILD PROGRAM'S OWN), which gives it its .br / .gz
    copies, AFTER EVERY BUILD (a full build and a build of the root
    application remove it), with the build's configuration - never into
    wwwroot/, which holds the developer's own files:

        frontend.WriteBuiltFile("backend/MyApp.Api", "THIRD-PARTY-NOTICES.txt",
            File.ReadAllText("THIRD-PARTY-NOTICES.txt") + "\n\n\n"
                + PlatformCrates.ReadNotices(),
            FrontendConfiguration.Release);

    The Backend package serves it like the built site's files, at
    /THIRD-PARTY-NOTICES.txt. One file serves every
    frontend application of the site. PlatformCrates.ReadNotices covers the
    platform's crates only: it does not cover the crates a registered crate
    bundle adds (serve their notices too, from the package that brings
    them), and crates an application adds of its own are the application's
    to record.
    The dx and wasm-bindgen programs are build tools and are not part of the
    site; their licence and notices files travel beside them in the build
    program's frontend-tools folder.

SHRINKING
    Shrink = null (default)  a Release build is shrunk, a Debug build is not.
    Shrink = true            a Debug build is shrunk too (each .wasm file of
                             the output, after dx; debug file names are not
                             content-hashed, so this is safe).
    Shrink = false           a Release build is NOT shrunk either: dx is told
                             to skip wasm-opt (the environment variable
                             DX_SKIP_WASM_OPT, which the platform's dx reads),
                             prints "Skipping wasm-opt at the caller's
                             request", and no wasm-opt is needed. A Debug
                             build is not shrunk anyway.
    FrontendBuildResult.Shrunk tells what happened: true for Release (unset or
    true) and for Debug with true; false for Debug (unset or false) and for
    Release with false - unless dx did not confirm the skip (a dx without the
    platform's patch ignores the variable and shrinks), then true. When nothing
    was shrunk the "wasm-opt failed" check does not apply, and WasmOpt is
    Missing.
    A release build is shrunk BY dx, because dx names the files after their
    content AFTER shrinking; shrinking later would leave names that do not
    match. dx keeps going when wasm-opt fails (it logs "wasm-opt failed" and
    keeps the unshrunk file); BuildAsync reads dx's output and FAILS the build
    in that case. How hard wasm-opt works is dx's setting: [web.wasm_opt] in
    the frontend's Dioxus.toml (level "z", the smallest file, when unset).
    AN APPLICATION BUILT WITH SPLITTING (WasmSplit, see CODE SPLITTING) is
    ALWAYS shrunk, by dx, the main file and every piece, in a Debug build
    too: Shrink is ignored for it, a wasm-opt must be available, and Shrunk
    is true. Each application of a build is decided on its own.

HOST TOOLS
    FindHostTools (and BuildAsync, ServeAsync, CheckPrerequisitesAsync) look
    for dx and wasm-bindgen in this order:
      1. <build program folder>/frontend-tools/<rid>/ - put there by the
         host-tools package (see INSTALLATION). Used whenever that folder
         exists; both files must be in it.
      2. DxPath and WasmBindgenPath from the options (both, or neither) - for
         a build program that provides its own builds of the two programs.
      3. Otherwise FrontendBuildException naming the package to add for this
         machine, or saying that the machine is not one of the five build
         platforms.
    On Linux and macOS a found program is given the execute permission if it
    lacks it (a NuGet package does not carry that permission).
    The host-tools packages ship dx (the Dioxus CLI, with patches of the
    platform's: it never downloads anything, sends no telemetry, can skip
    wasm-opt on request, and every dx command is there, `dx new`, `dx init`
    and `dx components` included) and wasm-bindgen, each matching the
    platform's crates.

THE PACKAGED TAILWIND
    Each host-tools package depends on the Styling package of its platform,
    CodeBrix.WebPlatform.Styling.Tailwind4.<Platform>.MitLicenseForever,
    which carries Tailwind Labs' standalone program unchanged (with its
    licence, its third-party notices and version.txt) and copies it into the
    build program's output as tailwind/<rid>/tailwindcss[.exe]. (That package
    depends on CodeBrix.WebPlatform.Styling.Tailwind4.Sources, the source of
    the program, which travels with it.) The library uses ONLY that program:
      - the prerequisite check finds it there and starts it with `--help`;
      - MaterializeAsync runs it by its full path for a missing stylesheet;
      - dx is started with its folder FIRST on PATH (dx runs the tailwindcss
        it finds on PATH).
    There is no options path and no fallback to a Tailwind installed on the
    machine; without the folder, the check, BuildAsync and ServeAsync name
    the package to add. A build program that names its own dx and
    wasm-bindgen (DxPath, WasmBindgenPath) and references no host-tools
    package references the Styling package of the machine itself. On Linux
    and macOS the program is given the execute permission if it lacks it.

    public sealed class PackagedTailwind   // CodeBrix.WebPlatform.FrontendBuilder.Tools
    {
        public const string FolderName = "tailwind";
        public const string ProgramName = "tailwindcss";   // .exe on Windows
        public static string GetPackageId(string runtimeIdentifier);
            // for "linux-x64":
            // "CodeBrix.WebPlatform.Styling.Tailwind4.LinuxX64.MitLicenseForever";
            // null for a machine the platform does not build on
        public string Path, Directory, RuntimeIdentifier;
    }

DX NEEDS libgit2
    dx links the libgit2 library as a SHARED library (it compiles none of
    libgit2's code in) and the operating system's loader resolves it when dx
    STARTS: without it dx does not run at all, for any command. The library
    comes from the CodeBrix.LibGit2.MitLicenseForever package, which
    FrontendBuilder depends on; its native file lands beside the build program
    (runtimes/<rid>/native/, or the program's own folder for a build for one
    runtime). Before every start of dx - BuildAsync, ServeAsync and the
    prerequisite check - the library:
      1. reads from dx the exact name it was linked against, for example
         libgit2-<commit>.so.<abi> (Linux), @rpath/libgit2-<commit>.<abi>.dylib
         (macOS) or git2-<commit>.dll (Windows);
      2. finds the package's file, named after the libgit2 commit the package
         reports for itself, and checks that it IS that library (it reads the
         library's own name); a disagreement fails with both names;
      3. copies it, under the name the loader looks for, into
         Libgit2Directory (DxHomeDirectory/libgit2), again only when the
         package's file changed;
      4. puts that folder first on the loader's search variable of dx's
         process: LD_LIBRARY_PATH (Linux), DYLD_LIBRARY_PATH (macOS - verified
         on a Mac 2026-11-22), PATH (Windows - verified on Windows 2026-11-22).
    public string Libgit2Directory { get; }   // DxHomeDirectory/libgit2

    STARTING dx YOURSELF (outside the library) needs the same: on Linux a
    folder holding the package's libgit2-<commit>.so under the name dx asks
    for (libgit2-<commit>.so.<abi>; `readelf -d dx` lists it) on
    LD_LIBRARY_PATH; on macOS the package's libgit2-<commit>.dylib under its
    install name's last part (libgit2-<commit>.<abi>.dylib) on
    DYLD_LIBRARY_PATH, set for dx itself (macOS drops DYLD_* variables when it
    starts a protected program such as /bin/sh or /usr/bin/env); on Windows
    git2-<commit>.dll beside dx.exe or in a folder on PATH. After one build,
    Libgit2Directory is such a folder. Without it dx prints a loader error -
    on Linux "error while loading shared libraries: libgit2-...: cannot open
    shared object file" - and exits.

    public sealed class HostTools
    {
        public const string FolderName = "frontend-tools";
        public const string DxName = "dx", WasmBindgenName = "wasm-bindgen";
        public static IReadOnlyList<string> SupportedRuntimeIdentifiers;
        public static string CurrentRuntimeIdentifier;   // e.g. "linux-x64"
        public static string GetPackageId(string runtimeIdentifier);
            // for "linux-x64":
            // "CodeBrix.WebPlatform.FrontendBuilder.LinuxX64.ApacheLicenseForever";
            // null for a machine the platform does not build on
        public string DxPath, WasmBindgenPath, WasmBindgenDirectory;
        public HostToolsSource Source;                   // Package | Options
        public string RuntimeIdentifier;
    }


GIT: WHAT IS BUILD OUTPUT
=========================

THE FOLDERS THE BUILD WRITES are build output - never edited, never
committed:

    <frontend>/src/generated/          the generated client code
                                       (RustClientGenerator.WriteTo)
    <frontend>/platform/codebrix-webplatform/
                                       the shared Rust crate
                                       (SharedRustCrate.ExtractTo)
    <first frontend>/platform/vendor/  the platform's and the bundles' crates
    <frontend>/.cargo/                 the cargo configuration
    <frontend>/target/                 cargo's and dx's output (dx's data in
                                       target/dx-home)
    <frontend>/assets/generated/       the generated Tailwind stylesheet (a
                                       frontend that uses Tailwind)
    <backend project>/frontend-built/  the built site (BuildAsync)

EVERY ONE OF THEM IGNORES ITSELF. The library writes a .gitignore into each
of those folders - a header comment saying what wrote it and that the
folder is build output, then the line `*` (which ignores the .gitignore
too) - whenever it is missing or differs: MaterializeAsync on every run,
whether anything else changed or not; BuildAsync and ServeAsync again for
target/, assets/generated/ and (BuildAsync) frontend-built/. `cargo clean`
deletes target/ with its .gitignore; the next materialize, build or serve
writes it again. So an application needs NO ignore rules for any of them,
in any .gitignore of its own. (Tailwind honours the same files, so it never
reads class names from the build's output either.)

THE LIBRARY NEVER WRITES INTO A FOLDER THE DEVELOPER OWNS: not the frontend
folder itself, not src/, assets/ or platform/, not wwwroot/, not a path
crate beside the frontend - no .gitignore, nothing else. It does not check
what git ignores either.

WHAT THE APPLICATION COMMITS, per frontend: Cargo.toml, Cargo.lock (see THE
FRONTEND'S Cargo.lock), its own src/ (everything but src/generated/),
tailwind.css, Dioxus.toml and its own assets (everything in assets/ but
assets/generated/). And the backend project with its wwwroot/ files, the
build program, the contract projects, any path crate the frontends share.

OUTPUT ALREADY COMMITTED. A repository that committed one of those folders
before it ignored itself keeps tracking what is committed. Untrack it once
and commit the change; the folder's own .gitignore keeps it out afterwards:

    git rm -r --cached frontend/target backend/MyApp.Api/frontend-built

(`--cached` removes the files from git only; the folder stays on disk.)


CODE SPLITTING
==============

Bundle splitting (lazy loading) cuts an application's WebAssembly into a
main file and PIECES that the browser downloads when they are first needed,
so a visitor does not download the code of pages they never open. It is
dx's `--wasm-split`, which dx itself calls EXPERIMENTAL. It is decided per
frontend application.

SWITCHING IT ON takes both of these:

    # 1. the frontend's Cargo.toml: the wasm-split feature of dioxus (it is
    #    among the features the platform's crates offer)
    dioxus = { version = "...", default-features = false,
               features = ["minimal", "web", "router", "wasm-split", ...] }

    // 2. the build program: WasmSplit for that application
    options.Applications.Add(new FrontendApplicationOptions
        { Name = "sales", FrontendDirectory = "frontends/sales",
          WasmSplit = true });
    // (one application: options.WasmSplit = true)

WHAT IS SPLIT. With the feature on, EVERY route of the application's
Routable enum becomes a piece of its own, loaded when the route is first
shown: dx writes one module_<n>_route<Name>...wasm per route, the main
file, and the SHARED CHUNK files, chunk_<n>_split...wasm. A second visit to
a page downloads nothing. CODE AND DATA THAT SEVERAL PIECES USE (and the
main file does not hold) GO ONCE INTO A SHARED CHUNK, which the browser
fetches once per page load, before the first piece that needs it (with
nothing shared there is one empty chunk, which is never requested). A first
page therefore requests the main file, the chunks its piece uses and its
own piece; a page opened later requests its own piece and only the chunks
not fetched yet. The lower-level forms, in dioxus::wasm_split, split off
code by hand:

    #[wasm_split::wasm_split(forecast)]       // an ASYNC function whose code
    async fn run_forecast(runs: u32) -> Forecast { ... }   // is the piece
                                              // "forecast", downloaded on the
                                              // first call
    static PANEL: wasm_split::LazyLoader<Order, Element> =
        wasm_split::lazy_loader!(extern "details"
            fn panel(order: Order) -> Element);
                                              // PANEL.load().await downloads
                                              // the piece "details";
                                              // PANEL.call(order) then runs it
    #[component(lazy)]                        // a component whose body is a
    fn Insights(..) -> Element { ... }        // piece of its own (every lazy
                                              // component's piece is named
                                              // "lazy"); it suspends until
                                              // the piece has arrived

THE FILE NAMES. A piece's file is named after its piece: module_<n>_forecast
and module_<n>_details for the two above; a route's after the route,
module_<n>_route<Name><hash>; a lazy component's after its component,
module_<n>_lazy_LazyInsights for Insights (every lazy component's piece is
"lazy", so its name is always followed by the component's); and when other
pieces share one name, the function's name follows it too. dx then adds its
content hash (-dxh<hash>) to every name.

THE SHARED CHUNKS. The shared code is grouped by the exact set of pieces
that use it. A group of at least SharedChunkThreshold bytes becomes a chunk
of its own, which only those pieces fetch; a smaller group goes into the
chunk of a larger group that all of its pieces use too (so nobody fetches a
chunk for it that they did not fetch anyway), or else into the common chunk,
chunk_0_split...wasm, which every piece that uses any of it fetches. There are at most
SharedChunkLimit chunks; beyond that the largest groups keep their own and
the others are grouped as the smaller ones are. Both are options of
PlatformFrontendOptions and of each FrontendApplicationOptions (the
application's value, else the options', else the default):

    options.Applications.Add(new FrontendApplicationOptions
        { Name = "sales", FrontendDirectory = "frontends/sales",
          WasmSplit = true,
          SharedChunkThreshold = 32 * 1024,   // bytes; default
                                              // DefaultSharedChunkThreshold
          SharedChunkLimit = 8 });            // default
                                              // DefaultSharedChunkLimit

  * The threshold counts code and data BEFORE optimisation; the shipped file
    is about that size and its Brotli copy roughly a third of it.
  * SharedChunkLimit = 1 gives ONE chunk with all the shared code: every
    first page then also downloads what any two pieces share.
  * A lower threshold gives first pages less to download and makes more,
    smaller files: each extra chunk is one more request and costs a little
    compression (a page that needs several chunks can download slightly
    more than with one).
  * Large code that only SOME pages need - a crate bundle's engine, for
    example - stays out of the other pages' downloads when its group is
    above the threshold. Keeping it behind ONE lazily loaded piece of its
    own (one #[wasm_split] function or one lazy_loader!) that those pages
    call still helps: code reached through a single piece is not shared,
    so it stays in that piece and nobody else downloads it.
  * A split build fails when the dx program does not report its shared
    chunks: the FrontendBuilder package and the host-tools package of the
    machine ship together, at the same version.

  * #[wasm_split] takes async functions only, and drops the function's `pub`
    in the WebAssembly build: keep it private and call it from a public
    function beside it.
  * lazy_loader! takes a function of EXACTLY ONE argument (LazyLoader<Args,
    Ret>: one Args): pass several values as a tuple or a struct, and none as
    `()`. A function of no argument, or of two or more, does not compile.
  * lazy_loader! expands to code that names `wasm_split` by that path: a
    module without `use dioxus::prelude::*;` needs `use dioxus::wasm_split;`,
    or it fails with "cannot find module or crate `wasm_split`".
  * A lazy loader inside a lazily loaded piece works: dx cuts it into a piece
    of its own, downloaded when the outer piece first calls it.
  * In a build without splitting (ServeAsync, or WasmSplit off, Debug or
    Release) all of this is ordinary code that is already loaded: dx writes
    a stand-in loader (__wasm_split.js) that reports every split point as
    loaded and calls the main module's own copy of each piece, so the same
    frontend works split and unsplit. A split Debug build works too.

THE LOADING STATE. A route's piece (or a lazy component) SUSPENDS while it
downloads. Put a SuspenseBoundary around the Router, or around the Outlet
inside the layout, so that the layout stays on screen and a fallback shows:

    SuspenseBoundary {
        fallback: |_| rsx! { PageLoading {} },
        Outlet::<Route> {}
    }

A PIECE THAT DOES NOT DOWNLOAD (the connection fails, or the file is not
on the server) is not loaded for the rest of that page load: the browser's
console shows "Failed to load wasm-split module", and whatever waits for
the piece waits for good. A route or a lazy component stays on its
SuspenseBoundary fallback; a LazyLoader's load() and a #[wasm_split]
function's call do not complete (load() does not answer false). No error
reaches the application's code, the pages already loaded keep working, and
the piece is tried again only when the page is loaded again.

LOADING A PIECE AHEAD OF TIME. A LazyLoader's download (with the shared
chunks it needs) starts when its load() is first AWAITED, not when load()
is called; every later load() waits for that same download, or answers at
once when it is done, and call() before the piece has arrived answers
Err(FailedToLoad). So a page that expects to need a piece soon can start it
early, for example spawn(async { PANEL.load().await; }) when it opens, and
the later load() is ready at once. Routes, lazy components and
#[wasm_split] functions have no loader to call: their piece downloads when
it is first shown or first called.

A WARNING PER ROUTE. With the feature on, the router macro generates a
function and a loader per route named after the route in camel case
(route<Name><hash>), which the compiler reports as non_snake_case, once per
route. The names are the macro's; an allow on the enum does not reach them.
Keep the Routable enum in a module of its own and allow the lint there:

    // routes.rs - the Routable enum and nothing else
    #![allow(non_snake_case)]

SHRINKING. A split build ALWAYS runs wasm-opt: dx shrinks the main file and
every piece, for a Debug build too; Shrink is ignored for it and
FrontendBuildResult.Shrunk is true (see SHRINKING). dx switches on link-time
optimisation and debug information for the compile by itself; the shipped
files carry no debug or name sections (names only with KeepFunctionNames, see
THE SIZE REPORT AND FUNCTION NAMES).

WHAT ELSE CHANGES. dx writes one extra generated JavaScript file for a split
build, the loader of the pieces, beside the main script (toolchain glue,
like the rest of the generated JavaScript). The pieces are fetched from
/<base path>/assets/..., so splitting works for a named application as well
as for the one at the site root. The Content-Security-Policy a platform site
needs is unchanged: the pieces are WebAssembly from the same site, compiled
under the 'wasm-unsafe-eval' the site needs anyway. ServeAsync never splits
(see STEP 3).

FILE NAMES AND THE BROWSER'S CACHE. In a Release build every .wasm, .js and
.css file of the output carries a hash of its content in its name
(name-dxh<hash>.ext), the pieces and the loader included. An UNCHANGED
application built again IN THE SAME FOLDER gets the same file names and the
same bytes, split or not, so a returning visitor's browser keeps using what
it has. What a CHANGE renames depends on the change:
  * a change that keeps the length of the source file (a word swapped for
    one of the same length) renames that page's piece and the files that
    name it - the loader, the main script - and index.html gets new bytes;
    the main .wasm and every other piece keep their names;
  * a change that makes a source file longer or shorter can rename every
    piece and the main .wasm: the wasm-split macro of the platform's Dioxus
    names each split point from its position in the compiled source, and
    the main file's data moves. Expect the whole split application to be
    downloaded again after such a change. The stylesheet (unless the change
    adds or removes a class), the images and the generated snippets keep
    their names.
NOT the same: a build of the same source in ANOTHER folder. The compiled
code carries the absolute paths of the frontend's folder and its crates
(dx's asset references are named from them), so the main file, the pieces
and everything that names them get other bytes and other names. Build a
site that is deployed from one place in one fixed folder.
THE STYLESHEET'S NAME stays the same between builds because Tailwind skips
the build's own files: it looks for class names in every file of the
frontend folder that a .gitignore does not exclude, and target/ (like every
folder the build writes) carries its own .gitignore (see GIT: WHAT IS BUILD
OUTPUT). No ignore rule of the application's is needed.


ROBOTS.TXT AND THE SITEMAP
==========================

A release build can write the two files search engines read: robots.txt, and a
sitemap with every public page. Both are off by default and made at build time;
the backend serves them like any built file, with nothing to write in it.

THE FOUR SETTINGS (PreRender is the setting of PRERENDERED PAGES, below)

    setting     PlatformFrontend-  FrontendApplica-  property of the BUILD
                Options            tionOptions       PROGRAM's project file
    RobotsTxt   bool?              -                 WebPlatformRobotsTxt
    Sitemap     bool?              bool?             WebPlatformSitemap
    BaseUrl     string             -                 WebPlatformBaseUrl
    PreRender   bool?              bool?             WebPlatformPreRender

    options.RobotsTxt = true;
    options.Sitemap = true;
    options.BaseUrl = "https://www.example.com/";

  - RELEASE BUILDS ONLY (FrontendConfiguration.Release). A debug build writes
    none of it and removes what an earlier release build wrote; ServeAsync
    does neither.
  - WHICH VALUE COUNTS. An application's own value, else the whole build's,
    else off (WasmSplit differs: there an application takes the FIRST one's).
  - THE PROJECT FILE is for a build with ONE application. A value set in the C#
    options wins, and the build says so when the two differ. With several
    applications the properties are ignored, with a warning for each. They
    take true or false in any letter case, and work on the command line too
    (dotnet run -p:WebPlatformSitemap=true). They are read from the program
    that is running (its entry assembly).
  - BaseUrl IS THE SITE'S ADDRESS ALONE: http or https, a host, an optional
    port, with or without one slash at the end. A path, a query, a fragment, a
    user name or a password is refused. Required when the sitemap is on for
    any application; robots.txt and PreRender do not need it. A value that is
    given is always checked.
  - A release build lists every wrong setting at once and stops before dx is
    started. A debug build goes on and says "Warning: a release build would
    stop here: ...".

THE DERIVE AND THE MARKINGS. An application takes part by deriving the shared
crate's Sitemap beside Routable on the route enum its Router is given. RobotsTxt
needs it in EVERY application of the build, Sitemap and PreRender in those they
are on for.

    use codebrix_webplatform::Sitemap;
    use dioxus::prelude::*;

    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
    #[sitemap(signed_in("/desk"))]              // areas: on the enum, repeatable
    #[pre_render(off("/lab"))]
    #[rustfmt::skip]
    enum Route {
        #[route("/")]                 Home {},
        #[route("/articles/:slug")]   Article { slug: String },
        #[route("/search?:q")]        #[sitemap(disallow)]   Search { q: String },
        #[route("/sign-in?:next")]    #[sitemap(leave_out)]  #[pre_render(off)]
                                      SignIn { next: String },
        #[route("/desk")]             Desk {},
        #[route("/desk/help")]        #[sitemap(include)]    Help {},
        #[route("/lab")]              Lab {},
        #[route("/map-room")]         #[pre_render(off)]     MapRoom {},
        #[route("/:..segments")]      NotFound { segments: Vec<String> },
    }

    marking                      sitemap     robots.txt           prerendered
    none, outside every
      signed-in area             listed      nothing              yes
    on the enum:
    sitemap(signed_in("/desk"))  not listed  the area disallowed  never
    pre_render(off("/lab"))      unchanged   unchanged            no
    on a route:
    sitemap(include), in a
      signed-in area             listed      the page allowed     never
    sitemap(leave_out)           not listed  nothing              yes, outside a
                                                                  signed-in area
    sitemap(disallow)            not listed  the page disallowed  never
    pre_render(off)              unchanged   unchanged            no

  - An area is an address and everything below it, segment by segment (/desk
    holds /desk/x, not /desktop). It may have dynamic segments
    (/teams/:team/plans), and no query, hash or catch-all. "/" is the whole
    application. Addresses are written as the enum writes its routes, without
    the name the application is served below.
  - A route has one sitemap word. Two routes with the same addresses need the
    same markings.
  - Redirects and catch-all routes are never listed and never prerendered, and
    need no marking.
  - A CHILD ROUTER's enum (#[child(..)]) derives Sitemap too and marks its own
    routes; the variant that holds it takes no marking (an area on the parent
    covers it).
  - The derive needs dioxus's router feature and `use dioxus::prelude::*;` in
    the enum's module, as Routable does, and no line in Cargo.toml. BuildAsync
    leaves nothing of it in the files that ship.
  - A mistake is a compiler error, or stops the build when only the whole table
    shows it ("The route table of ... cannot be used: ..."); both name the route
    and say what to write.

THE PAGE CLASS. The build knows the page of a route without a dynamic segment.
The pages of /articles/:slug only the backend knows: ONE class that implements
ISitePages (CORE API REFERENCE: THE SITE'S PAGES), in the backend or in a
library it uses, registered nowhere.

    public sealed class SitePages : ISitePages
    {
        public IEnumerable<SitePage> ListPages()
            => Articles.All.Select(a => new SitePage(
                "/articles/" + Uri.EscapeDataString(a.Slug), a.LastChanged));
    }

  - WHEN. A release build with Sitemap or PreRender on for any application asks
    it once, before dx is started. RobotsTxt alone does not.
  - THE BACKEND IS NOT STARTED: the class needs a public constructor without
    parameters and opens its data itself. There is no dependency injection, no
    configuration and no request. It runs in a process of its own; the current
    directory is the backend project's folder (BackendProjectPath), and
    BackendEnvironmentVariables are set. Its console output is in the build's.
  - WHICH BACKEND. BackendProjectPath is built first, every time. An assembly
    named alone (BackendAssemblyPath) is taken as it is, with its
    .runtimeconfig.json and its other files beside it, and the build says when
    it was built.
  - Encode a percent sign, a slash, a question mark or a hash that is part of a
    NAME (Uri.EscapeDataString). A query, a hash and a slash at the end are
    dropped.
  - Return everything: addresses of routes that are marked out are dropped and
    counted. To keep one page out, do not return it. Returning a fixed route's
    address gives that page its date.
  - A NAME WITH A DOT in the last segment gives no page: the backend answers such
    an address as a file's (404), encoded or not. The router's links hide it, for
    they ask nobody. Use the item's id, a slug without dots, or a fixed segment
    behind the name (/articles/:slug/read), here and in the links.
  - Of two addresses that open the same page return one, the one the site's links
    use. The other opens too, without a prerendered document.
  - Several classes are all asked. Abstract and generic ones are passed over;
    `internal` is fine.
  - It has SitePagesTimeLimit (five minutes; Timeout.InfiniteTimeSpan for
    none).
  - Pages created after the build are known to the next one.

WHAT IS WRITTEN, at the top of frontend-built/, with the compressed copies of
the build's own settings:

    robots.txt                    when RobotsTxt is on
    sitemap.xml                   when Sitemap is on for an application that has
                                  a page to list; always an index
    sitemap-<application>.xml     one application's pages; the root
                                  application's is sitemap-app.xml. Further
                                  parts, -2, -3 ..., when a file reaches the
                                  protocol's limit (50,000 addresses or
                                  52,428,800 bytes)

A date (lastmod) is written only when the page class gives one. A build of one
application writes the files of the whole site again, with the other
applications' routes as their last release build recorded them.

THE LINES OF ROBOTS.TXT. Everything is allowed that no line disallows. "$" ends
an address, "?" begins a query, "*" is any text; the longest line that fits
counts.

    disallow on /search        Disallow: /search$  /search?  /search/$
                               /search/?   (not /search-tips)
    signed_in("/desk")         Disallow: /desk$  /desk?  /desk/
    include on /desk/help      Allow: the same four forms as disallow
    disallow on /drafts/:id    Disallow: /drafts/*  and Allow lines for the
                               public pages that would take (/drafts/new)
    signed_in("/")             the start page, and one area for each first
                               segment; never "Disallow: /"

  - NEVER disallowed: /api, an application's assets/, or one application by
    another one's routes. A crawler that draws a page needs them.
  - The last line names the sitemap when there is one.
  - robots.txt asks; it protects nothing. A signed-in page's data needs
    [Authorize], and the file shows everyone the addresses you marked.

WHAT THE BUILD SAYS. "Dropped" addresses are of routes you marked out. "Left
out" is worth a look:

    "... addresses the backend returned are left out. Correct them in ListPages"
        each reason with examples: no "/" at the start, an empty, "." or ".."
        segment, a dot in the last segment (the backend answers such an address
        as a file's: 404), no route's, a redirect's, below /api or /assets, the
        same page twice
    "no page is known of this route with a dynamic segment"
        let ListPages return its pages, or mark the route sitemap(leave_out)
        (and pre_render(off) with prerendering on)
    "... pages of routes without a dynamic segment are left out"
        a visitor who opens the address does not get the page: give the route
        another address
    "No route table is recorded for ..."
        build every application once in Release (BuildAsync without a name)
    "robots.txt has no line for ..."
        a signed-in area that starts with a dynamic segment (/:tenant) gets
        none: a line for it would take the files that public pages load
    "robots.txt keeps crawlers from ... files"
        files of wwwroot/ or of a public folder lie below a marked address
    "... marked #[sitemap(disallow)], which without robots.txt only leaves ..."
        disallow without RobotsTxt does what leave_out does

WHAT STOPS THE BUILD, always before frontend-built/ is touched:

    a wrong setting; BaseUrl missing with the sitemap on
    "The routes of ... are not known to the build, and ... needs them"
        the route enum lacks the derive
    "The site's pages could not be listed ...", "Listing the site's pages took
    longer than ..."
        the page class has no public constructor without parameters, throws,
        returns null or does not end; or the backend is no program that can be
        started
    "... is marked #[sitemap(disallow)], but its address starts with a dynamic
    segment"
        give it a fixed first segment, or use leave_out
    "The site of the root application has a file 'robots.txt' of its own"
        (or a sitemap*.xml): remove it from the frontend's public folder, or
        switch the setting off
    an address of 2,048 characters or more; more than 50,000 sitemap files

A ROBOTS.TXT OF YOUR OWN. Leave RobotsTxt off and put the file into wwwroot/
(or the root application's public folder). With the setting on the built file
is served and the one in wwwroot/ is hidden, as for every built file (THE BUILT
FRONTEND FOLDER AND wwwroot/, PRECEDENCE).

    public sealed class FrontendSiteFiles    // FrontendBuildResult.SiteFiles
    {
        string RobotsTxtFile;                    // full path, or null
        IReadOnlyList<string> RobotsTxtRules;    // the Allow / Disallow lines
        string SitemapFile;                      // sitemap.xml, or null
        IReadOnlyList<FrontendSitemapFile> Sitemaps;   // the files it names:
                                                 // ApplicationName, Path,
                                                 // AddressCount (null for one
                                                 // left as an earlier build
                                                 // wrote it)
        IReadOnlyList<string> RemovedFiles;      // of an earlier build
        FrontendCompressionResult Compression;
    }


PRERENDERED PAGES
=================

With PreRender on, a release build draws each public page of an application
once, on the build machine, and writes it as an HTML document with the page's
text in it. The backend sends that document for the page's address, to every
visitor and every crawler alike. In the browser the application is then
ATTACHED to the page: it draws the same page in its own memory and binds itself
to the elements that are on screen. Nothing is drawn twice and no code runs on
the server for it.

    options.PreRender = true;       // or FrontendApplicationOptions.PreRender,
                                    // or WebPlatformPreRender (see THE FOUR
                                    // SETTINGS)

THE RULE: THE PAGE THE APPLICATION DRAWS BEFORE IT IS ATTACHED MUST BE THE PAGE
THE BUILD MACHINE DREW. What only the visitor's browser can answer stays open
until then.

WHICH PAGES: the public ones of the route enum, and for a route with a dynamic
segment those of the page class (ROBOTS.TXT AND THE SITEMAP). Never one in a
signed-in area, one marked disallow or pre_render(off), a redirect or a
catch-all. A page marked leave_out is; mark one with a password field
pre_render(off) too, or it is skipped (password_field, below).

WHAT THE BUILD DOES. dx gets --features codebrix-webplatform/prerender for such
an application. Then cargo compiles the frontend a second time, for the build
machine (nothing to install; no browser is needed). The build starts the built
backend, draws every page in a process of its own, several at once, and stops
the backend. The documents go into frontend-built/ with their compressed
copies. A build without a backend project folder prerenders nothing and says
so.

WHAT THE APPLICATION NEEDS
  - the Sitemap derive; `codebrix-webplatform = { path = "platform/codebrix-webplatform" }`
    in [dependencies]; `main` ending in codebrix_webplatform::launch(App) (THE
    START); the generated configure_platform called with use_hook in the root
    component; an EMPTY <div id="main"></div> when it has an index.html of its
    own.
  - code that compiles for the build machine: ALL of the application's, that of
    pages marked pre_render(off) too, or none of its pages can be prerendered.
    Modules and crates of its own that exist for WebAssembly only go behind
    #[cfg(target_arch = "wasm32")], with a stand-in that draws the same elements
    a visitor sees at first. Code that only calls web-sys compiles; it must not
    RUN before the attach (it panics there).
  - nothing of the kind for the family's add-ins: WebGpu, Audio, GameEngine and
    Plotter compile for the build machine. Name the audio engine, the game's
    canvas and host and the plot's canvas as on any page, with no cfg and no
    stand-in. Until the attach a canvas draws its waiting state (A WEBGPU AREA,
    below) and the audio engine reports what it reports in a browser before the
    visitor's first action. The AGENT-READMEs of Audio, GameEngine and Plotter
    have the details under PRERENDERED PAGES.
  - no `style` attribute on a prerendered page: the Content-Security-Policy
    refuses one in HTML that arrives. Use classes (or SVG attributes).
  - browser::set_document_classes for the classes of <html> and <body>, and
    browser::set_title for the title. Dioxus's document::Meta, Link and
    Stylesheet are written into the page.
  - on its not-found component
    document::Meta { name: "robots", content: "noindex" }: a page that has it is
    not prerendered. The build notices a "nothing here" page by itself only
    when a request of it is answered 404.

BEFORE THE ATTACH (codebrix_webplatform::browser; the same on the build machine
and in the browser)
    attached().await          goes on once the application is attached; at once
                              on any other page; never on the build machine
    attaching()               not yet attached, for code that cannot wait; a
                              component that asked it while it was drawn is
                              drawn again afterwards
    sleep_ms, has_webgpu_adapter            wait
    today_if_known, local_hour_if_known     None; asked again afterwards
    origin, local_time        an empty text; asked again afterwards
    today, local_hour         cannot say "not known": a page that asks one
                              while it is drawn is not prerendered
    set_title, set_document_classes         kept until then
  "Asked again" holds for a component, a memo, an effect or a resource. A value
  that was only kept (use_hook, a spawned task) is not asked again.
    requests                  A public GET (HEAD) is sent: on the build machine
                              to the backend. In the browser the PAGE answers a
                              public GET read as JSON that it was drawn from,
                              without a request, until the attach. A request
                              that needs sign-in or changes state, a session
                              refresh and a hub connection wait. Files
                              (_bytes, _stream, _range) are asked of the
                              backend, and the attach waits for them.
  A public endpoint that tells who is signed in looks like content: await
  attached() before you ask it. Effects and spawned tasks run on the build
  machine too; a timer or a loop begins with attached().await.
  THE ORDER in which answers arrive is another one in the browser than on the
  build machine. An id or a number given in the order of drawing (a counter for
  the ids of SVG patterns) differs when parts of the page wait for answers of
  their own: make it from the content.
  A KEPT SETTING (local storage): start the signal with the default, and set it in
  a task after attached().await.
  WHAT THE TEXT DOES NOT NEED - a lazily loaded piece of code, a font, a sound, a
  large table a tool works with - is asked for after attached().await: the attach
  waits for everything that is under way, and an answer that came before it is in
  the document.
  A WEBGPU AREA: the `pending` element of the WebGpu add-in's WebGpuBoundary is
  what stands there before the attach. The boundary asks the browser about
  WebGPU only after it, by itself: the application is attached to the page as it
  arrived, and the canvas appears afterwards (the CodeBrix.WebPlatform.WebGpu
  AGENT-README, WHILE THE BROWSER HAS NOT ANSWERED, has the element and a
  standard text). GameCanvas of the GameEngine add-in and PlotCanvas of the
  Plotter add-in have the boundary inside and take the same `pending`: words a
  search engine reads in that place, in an element whose classes hold the
  canvas's space. Without it the place is empty until the canvas comes:

    PlotCanvas {
        model, fonts, class: "h-96 w-full",
        pending: rsx! {
            div { class: "h-96 w-full",
                p { "Temperature over the last hour: between 18 and 21 degrees." }
                WebGpuPending {}
            }
        },
    }

WHAT THE BACKEND NEEDS
  - Everything it needs to answer the public pages (a database, another
    service) must be running and reachable from the build machine.
  - It is started from its built files, in the project's folder, with the
    environment of the build program: in ASP.NET Core's Production environment
    unless that says otherwise, so without development settings and user
    secrets. What it needs besides:
        options.BackendEnvironmentVariables["ASPNETCORE_ENVIRONMENT"] = "Development";
        options.BackendEnvironmentVariables["ConnectionStrings__Main"] = "...";
    Look at what the Production settings name: it may be the real database.
  - Its Program.cs leaves out what the pages do not need - migrations, workers,
    calls to other services, rate limits (all requests come from 127.0.0.1):
        if (!PlatformBackendStart.IsForPreRendering) { ... }
  - AddPlatformBackend must be called. Nothing needs to be done about the
    address, UseHttpsRedirection, AllowedHosts, the offline file or an old
    frontend-built/.
  - An answer must not hold an address made from the request's host: while pages
    are drawn that is the build machine's own (127.0.0.1).
  - A 404 means that there is no such PAGE. An endpoint for a part of a page that
    may have nothing (no drawing, no related articles) answers 200, with an empty
    list or a [WireOptional] member that is absent; a 404 keeps the whole page
    out, also when the component copes with it.
  - A page can ask for /api and the files of wwwroot/ while it is drawn, not for
    a file of its own built site.
  - To try such a start by hand: set CODEBRIX_WEBPLATFORM_PRERENDERING to
    http://127.0.0.1:5001 and run the backend. It ends when its standard input
    ends.

THE OPTIONS (PlatformFrontendOptions)
    PreRenderPagesAtOnce          null: the machine's processors, at most
                                  MostPreRenderPagesAtOnce. At least 1
    PreRenderPageTimeLimit        30 seconds for one page, its requests
                                  included; whole seconds, 1 second to 1 hour.
                                  A page that keeps drawing without waiting for
                                  an answer is given up after a third of it
    BackendStartTimeLimit         1 minute; Timeout.InfiniteTimeSpan for none
    BackendEnvironmentVariables   empty; for the backend and the page class;
                                  never written to Output

A PAGE THAT CANNOT BE PRERENDERED IS SKIPPED, not an error: it is served as it
would be without prerendering, the sitemap is not changed by it, and the build
succeeds. The build groups such pages by their first reason and gives a few of
each kind in full. The codes:

    not_found         a request of the page was answered 404: do not return the
                      address in ListPages, or correct the request; a part
                      for which there is nothing is answered 200
    request_failed    another public request failed (401, a server error, no
                      answer, an answer that cannot be read). A question about
                      the signed-in visitor waits for attached()
    answers_differ    one address was asked twice and answered differently
    error             a component returned an error, also a caught one
    panic             the application panicked: most often a call to the browser
    never_at_rest     it was not finished in time; the text names the awaited
                      request, or says that something draws without an end
    inline_style      a style attribute
    password_field    an input whose type is password: mark the route
                      pre_render(off), or draw the field after attached()
    unknown_answer    today() or local_hour() was asked: use the _if_known form
    moved             the application went to another address: list that one
    noindex           the page asks not to be listed
    not_set_up        configure_platform was not called on the first draw
    html              a browser would make another page of the HTML: a <div> in
                      a <p>, an <a> in an <a>, text directly in a <table>,
                      changing text in a <textarea> (use its value)
    ended             the program that draws the page broke off or was stopped:
                      look for a component that draws itself without an end
    answers_not_proved, incomplete   not expected: leave the page out and report
                      it

"NOT ONE page could be prerendered, each for the same reason (request_failed)"
means that the backend runs and cannot answer.

WHAT STOPS THE BUILD, always before frontend-built/ is touched:

    "... does not name the platform's shared crate in [dependencies]"
    "... compiles for the browser, but not for this machine"    (the compiler's
                      errors follow; pre_render(off) on the page does not
                      help, because it leaves out the page and not its code)
    "... its program does not start through the platform"       (write
                      codebrix_webplatform::launch(App);)
    "The backend '...' ... ended before it answered", "... did not answer
      within ..."     (its last lines follow)
    "The backend ended (or: stopped answering) while the pages of ... were being
      prerendered"
    "The pages of ... cannot be prerendered, not one of them: ..."   (for
                      example because index.html has no empty root element)
    and what stops a build with a sitemap: a missing derive, the page class

    public sealed class FrontendPreRenderingResult   // ...PreRendering, one
    {                                                // for each application;
                                                     // null when it is not
                                                     // prerendered
        IReadOnlyList<string> Pages;             // addresses, from the root
        IReadOnlyList<FrontendSkippedPage> SkippedPages;
        string ListFile;                         // full path; null when no page
                                                 // was prerendered
        long DocumentBytes;                      // all documents, uncompressed
        FrontendCompressionResult Compression;
        TimeSpan Elapsed;                        // drawing alone
    }
    public sealed class FrontendSkippedPage      // ToString(): "/x (not_found)"
    { string Address; IReadOnlyList<FrontendSkipReason> Reasons; }
    public sealed record FrontendSkipReason(string Code, string Text);

    // a build that accepts no skipped page
    if (built.PreRendering?.SkippedPages.Count > 0) { return 1; }

IN THE BROWSER
  - The page can be read at once. Until the attach, a moment after the
    application has been loaded, buttons do nothing and links are ordinary
    links.
  - A FORM SENT BEFORE THE ATTACH is sent by the browser itself, as an HTML form
    without an address is: the page is loaded again, with the contents of the
    fields that have a `name` in its query. A page with a password field is
    therefore not prerendered (password_field): mark its route pre_render(off).
    For any other form whose fields should not reach the address, give its page
    pre_render(off), or its fields no `name`.
  - A picture that loaded or failed before the attach tells its onload or
    onerror handler again; a handler may hear twice.
  - THE FIELDS OF A FORM show their contents from the start. At the attach a
    field whose content the application holds (value, checked, selected) gets
    that content, and what a visitor typed or chose there before is replaced. A
    field with only an initial_value (initial_checked, initial_selected) keeps
    it. Either way the application has not heard of it: nothing that was done
    before the attach is played back.
  - The attach does not scroll the window: it stays where the visitor is, also
    at a part of the page the address names (/prices#may).
  - WHEN THE RULE IS BROKEN the application draws its page AFRESH IN PLACE, at
    once and without a reload. The visitor sees a page that works; the console
    has one warning:
        The page was drawn afresh in place, not attached to as it arrived: ...
    with the reason: another number of nodes, or another element, attribute or
    text (the rule; also an id numbered in the order in which answers arrive);
    elements or comments missing (a proxy that shortens HTML, an add-on of the
    browser); kept drawing. PROXIES THAT STRIP HTML COMMENTS do this to every
    page: switch that off.
  - A page opened with a query for which it draws something else is drawn afresh
    too.
  - AN APPLICATION THAT STILL WAITS AFTER 30 SECONDS, for an answer or for a
    piece of its code, and cannot finish its page without it, is not attached
    yet and draws nothing. The page stays as it arrived, readable, its links
    ordinary links; the console has one warning:
        The application is not attached to this page yet: ...
    The attach goes on when the answer or the piece is there. When it never
    comes (a piece that cannot be downloaded), buttons do nothing until the
    visitor opens the next page.
  - The error "The application could not be attached to this page, and has been
    stopped" means that nothing on it works: mark it pre_render(off).

HOW IT IS SERVED. The documents are in _codebrix-prerendered/ in each
application's folder of frontend-built/, under names no person can read; ask
for the page's own address to see one (curl). The address alone decides,
without its query; nothing of the visitor does. A page whose address holds an
encoded slash is not prerendered.

THE 404. Once a release build with RobotsTxt, Sitemap or PreRender on has
recorded an application's route table, an address that is no page's is answered
404, with the application's index.html, so that it shows its own not-found
page. An address only the top-level catch-all route (/:..segments) takes counts
as no page's; an application whose catch-all is a real page (a wiki) sets
PlatformBackendOptions.TreatCatchAllRouteAsNotFound = false, one value for the
whole site. A route that matches and has no content is answered 200.

THE WEIGHT. A document holds the page's text once: the answers it was drawn
from are in it as a block of data that points at that text. In it twice are
very short strings, text shown in another form, the content of a textarea, and
text put in through dangerous_inner_html; what the page does not show of an
answer is in it too, so an endpoint that returns only what the page needs makes
a lighter page. A drawing compiled into the application is in the document and
in the WebAssembly. A prerendered application's WebAssembly is somewhat larger;
one that is not prerendered pays nothing (a test that holds the main file to a
budget needs a new one, once). There is no limit: pre_render(off) is for a page
that is not worth it.

VERY MANY PAGES need nothing else than few. They cost time in a release build
(drawing and compressing), and disk in frontend-built/ and each copy of it. For
daily work give the build program a switch of your own (PreRender =
!args.Contains("--no-prerender")): such a build draws nothing and removes the
documents of an earlier one, so publish after a build without the switch. Keep
the documents out of the build output (THE BUILT FRONTEND FOLDER AND wwwroot/,
PUBLISHING), and let the test below open some of the many pages.

TESTING. A page drawn afresh in place looks right and passes ordinary tests. The
CodeBrix.WebPlatform.PlayTest package's PrerenderCheck opens every prerendered
page in a browser and fails when one was not attached to. The list it needs is
written by the build, one address a line, only pages that were really
prerendered:

    frontend-built/_codebrix-prerendered/pages.txt            root application
    frontend-built/<name>/_codebrix-prerendered/pages.txt     a named one

    await PrerenderCheck.ExpectAttachedAsync(application,
        PreRenderedPages.ReadList("backend/MyApp.Api/frontend-built",
            FrontendApplication.Default));

There is no file when no page was prerendered, and it is never served.


CRATE BUNDLES
=============

A crate bundle is a set of Rust crates that a NuGet package brings to a
platform frontend, beside the platform's own crates - for example a package
whose frontend half is Rust. The frontend build writes the bundles' crates
into the one vendor folder, so a frontend that uses them still builds
offline in the default crate mode.

USING A PACKAGE THAT BRINGS A BUNDLE (the application developer):

  1. Reference the package from the BUILD PROGRAM (and wherever else its
     documentation says).
  2. Make the package's ONE registration call in the build program, BEFORE
     MaterializeAsync. Nothing registers itself: a package that is only
     referenced adds no crate. The call hands a CrateBundle to
     CrateBundles.Register; registering the same bundle twice is harmless.
  3. Name the crate(s) you use in the frontend's own Cargo.toml, as with any
     platform crate.
  4. Materialize. MaterializeResult.CrateBundles says, per bundle, which
     crates it added (AddedCrates) and which the platform or an earlier
     bundle already had (SharedCrates).

THE STRICT RULE. A crate is identified by its name and version. The same
name and version must have the same content wherever it comes from (compared
through the crate's .cargo-checksum.json); ONE copy of it is written however
many bundles carry it. And a bundle must not bring a version of a crate that
the platform or ANOTHER bundle carries in a different version. (The
platform's own set holds some crates in two versions, and one bundle may
bring two versions of a crate nobody else has: neither is a violation.) On a
violation NOTHING is written, and one FrontendBuildException lists every
such crate with the versions and the packages, and says to use versions of
those packages built against the same platform version, or to leave one of
them out.

THE VENDOR FOLDER'S STAMP covers the platform's archive and every bundle, so
adding, removing or updating a bundle rewrites the folder, and an unchanged
set costs nothing.

UPDATING A PACKAGE THAT BRINGS A BUNDLE can move one of its crates to a new
version. The frontend's Cargo.lock still names the old one, which is no
longer in the vendor folder. With the marker line in the lock file,
MaterializeAsync brings exactly that entry in step; without it, it names the
`cargo update --offline -p <crate>` command to run (see THE FRONTEND'S
Cargo.lock).

IN CrateMode.ApplicationAddsCrates the bundles' crates are unpacked and used
exactly as in the default mode, beside the crates the application adds from
crates.io; a crate the application adds that asks for another version of a
bundle's crate is refused as a conflict, naming the bundle (see THE
PLATFORM'S CRATES).

WRITING A PACKAGE THAT BRINGS A BUNDLE (the package author):

  * The package depends on Core ONLY - never on FrontendBuilder - with an
    EXACT version pin on Core, because its crates are chosen against one
    platform release:
        <PackageReference Include="CodeBrix.WebPlatform.Core.ApacheLicenseForever"
                          Version="[x.y.z.w]" />
  * It carries ONE zip archive of crates in the form `cargo vendor` writes:
    one folder per crate at the top of the archive, each with its Cargo.toml
    and .cargo-checksum.json, and nothing else at the top. Name the folders
    name-version (what `cargo vendor --versioned-dirs` writes), as the
    platform's own are, so that no folder name can meet another crate's. A
    crate the platform carries is carried as the PLATFORM'S copy, byte for
    byte (the platform's web-sys, and any other crate its notices call
    MODIFIED, differs from crates.io's - THE PLATFORM'S CRATES - so a copy of
    crates.io's crate of the same version breaks the strict rule);
    the others as crates.io published them.
  * Its crates use a released web-sys declaration by naming the web-sys
    feature, never with a switch or bindings of their own. A maintainer tool
    that references FrontendBuilder can list which of its crates' features
    carry released declarations: PlatformCrates.ReleasedWebSysFeatures.
  * It offers ONE public call that registers the bundle:

        public static class GraphicsCrates
        {
            public static void Register() =>
                CrateBundles.Register(new CrateBundle(
                    "graphics",                      // unique in a build
                    "MyCompany.Graphics",            // the package id
                    "x.y.z",                         // the package version
                    () => File.OpenRead(Path.Combine(
                        AppContext.BaseDirectory,
                        "graphics-crates.zip"))));   // opened when needed
        }

    and the archive reaches the build program's output folder the way the
    package arranges it (for example a buildTransitive targets file that
    copies it beside the program).
  * Registering ANOTHER bundle under a name that is already registered by
    another package, or another version of the same package, throws
    InvalidOperationException.
  * The package's own notices for its crates are its business: the
    platform's notices (PlatformCrates.ReadNotices) do not cover them.


SHARING RUST CODE BETWEEN FRONTENDS
===================================

Several frontend applications that share code of their own (a palette,
components, page parts) keep it in a LOCAL PATH CRATE of the application's
own beside them, which each frontend names in its Cargo.toml:

    frontends/
        shared/      Cargo.toml, src/      the application's own crate
        home/        Cargo.toml:  shared = { path = "../shared" }
        sales/       Cargo.toml:  shared = { path = "../shared" }

  - It works in the default crate mode (CrateMode.PlatformCratesOnly)
    PROVIDED ITS OWN DEPENDENCIES ARE ALL IN THE VENDORED SET - the
    platform's crates and those of the registered crate bundles: the
    frontends materialize, their Cargo.lock files take the path crate in
    with no stale entries, the lock-file check before dx passes, and they
    build offline. Name its dependencies as the frontends do (dioxus with
    the features it uses, at the platform's versions). A dependency the
    vendor folder does not hold is cargo's "no matching package": that is
    the moment for CrateMode.ApplicationAddsCrates.
  - The frontend's own .cargo/config.toml (written by MaterializeAsync)
    governs the path crate's dependencies too when cargo runs in the
    frontend folder, as dx and the build do.
  - THE PLATFORM'S SHARED CRATE: the path crate names it BY NAME, with any
    version, never by path (each frontend has its own copy):

        # shared/Cargo.toml
        [dependencies]
        codebrix-webplatform = "*"

    The cargo configuration MaterializeAsync writes into each frontend
    patches that name to the frontend's own platform/codebrix-webplatform
    (offline, in either crate mode), so the build holds ONE such crate and its
    types (dates::Date, ApiError, the hub types) are the same in the path
    crate and in the frontend. The same goes for codebrix-webplatform-types
    (see THE SHARED RUST CRATE). cargo run in the path crate's own folder has
    no such configuration; check it through a frontend.
  - It is the developer's folder: the library writes nothing into it (no
    .gitignore, no .cargo). Commit it.
  - TAILWIND does not see class names in it, because it is outside the
    frontend folder. Each frontend that uses it adds an @source line to its
    tailwind.css, the path relative to tailwind.css:

        @import "tailwindcss";
        @source "../shared/src";

  - With CODE SPLITTING, code of the path crate that several pieces use goes
    once into a shared chunk, like any other shared code (see CODE
    SPLITTING, THE SHARED CHUNKS).


FRONTENDBUILDER API REFERENCE: THE SHARED RUST CRATE
====================================================

Every platform frontend compiles in one small crate of shared code,
`codebrix-webplatform` (in Rust source: `codebrix_webplatform`). Its source
travels INSIDE the FrontendBuilder assembly; MaterializeAsync writes it out
(or call SharedRustCrate.ExtractTo yourself).

    public static class SharedRustCrate     // ...FrontendBuilder.SharedCrate
    {
        public const string CrateName = "codebrix-webplatform";
        public const string RustName  = "codebrix_webplatform";
        public const string TypesCrateName = "codebrix-webplatform-types";
        public const string TypesRustName  = "codebrix_webplatform_types";
        public const string TypesFolderName = "types";   // inside the crate's folder
        public const string MacrosCrateName = "codebrix-webplatform-macros";
        public const string MacrosRustName  = "codebrix_webplatform_macros";
        public const string MacrosFolderName = "macros"; // inside the crate's folder
        public static IReadOnlyList<SharedRustFile> Files { get; }
        public static IReadOnlyList<string> ExtractTo(string directory);
    }
    public sealed class SharedRustFile { string RelativePath; byte[] Content; }

ExtractTo(directory) makes a folder hold exactly the crate: unchanged files
are left untouched, changed and missing files are written, stray files are
deleted (cargo's own `target` folder and Cargo.lock are kept). It returns the
relative paths it wrote or deleted. It throws InvalidOperationException, and
writes nothing, when the folder is not empty and is not a copy of this crate:
give the crate a folder of its own. ArgumentException for a blank folder name.

The frontend names that folder as a path dependency:

    # frontend/Cargo.toml
    [dependencies]
    codebrix-webplatform = { path = "platform/codebrix-webplatform" }

The extracted crate is BUILD OUTPUT, like the generated code: never edit it in
an application and do not commit it; its folder carries its own .gitignore,
which ExtractTo writes and never deletes (see GIT: WHAT IS BUILD OUTPUT). It
always matches
the FrontendBuilder package in use (and so the BackendMapper the generated code
was written with).

The crate depends on dioxus, reqwest, serde, serde_json, web-sys, js-sys,
wasm-bindgen, wasm-bindgen-futures and futures-core, and on its own
browser-free part, codebrix-webplatform-types (SharedRustCrate.TypesCrateName),
a crate in the folder types/ inside its own that depends on serde only and
holds the calendar date, the shared timeline and the wait for the attach of a
prerendered page; codebrix_webplatform::dates, codebrix_webplatform::timeline
and codebrix_webplatform::attach ARE that crate's modules (re-exported), so
a frontend never names it. The derive macro codebrix_webplatform::Sitemap (see
ROBOTS.TXT AND THE SITEMAP) comes from a third crate,
codebrix-webplatform-macros (SharedRustCrate.MacrosCrateName), in the folder
macros/ inside its own, because Rust allows macros of that kind in no other
kind of crate; a frontend never names that one either. (reqwest has its `json`
and `stream` features on.) The versions it names are
the platform's: the application's frontend uses the same ones (one Cargo.lock
resolves both). It switches on the web-sys features its own code needs; the
frontend names only the ones ITS code uses.

THE START

    fn main() {
        codebrix_webplatform::launch(App);
    }

    pub fn launch(app: fn() -> Element)

In a browser launch is dioxus::launch and nothing else. An application whose
pages are prerendered must start with it: it is compiled a second time, for the
machine that builds the site, and there the same line draws a page and writes
it. What main does before that line runs there too, so it must not need a
browser (the browser helpers do not; keep anything else to the browser with
#[cfg(target_arch = "wasm32")]). It takes the root component alone: contexts
given to Dioxus's LaunchBuilder move into that component. An application that
is not prerendered may start either way.

THE ONE SET-UP CALL

The frontend sets the platform's clients up ONCE, on its first render, before
any request, with ONE call - the one generated from its backend:

    #[component]
    fn App() -> Element {
        use_hook(|| generated::configure_platform(session::update_user, session::session_ended));
        ...
    }

The generated configure_platform fills in what the BACKEND declares - its
request marker ([assembly: WireRequestMarker]) and the path of its
[WireSessionRefresh] action - and hands over what the APPLICATION does when a
session is renewed (on_session_refreshed, given the refresh action's decoded
answer) or ends (on_session_ended). It calls the crate's own set-up call:

    codebrix_webplatform::configure(config: PlatformConfig)
    pub struct PlatformConfig {          // codebrix_webplatform (Default)
        pub request_marker: Option<String>,        // X-Requested-With value
        pub session_refresh_path: Option<String>,  // None: no sign-in
        pub on_session_refreshed: Option<Rc<dyn Fn(&str)>>,  // the answer's body
        pub on_session_ended: Option<Rc<dyn Fn()>>,
    }
    pub fn setup::json_hook<T: DeserializeOwned>(hook: impl Fn(T) + 'static)
        -> Rc<dyn Fn(&str)>   // decodes the answer as T; anything else is ignored

which sets up BOTH clients from that one value:
  - the REST client sends the marker on every state-changing request, renews
    an expired session at the refresh path and calls the two hooks;
  - the SignalR client renews an expired session for a hub that needs sign-in
    through the SAME shared refresh (REST calls and hubs never refresh at the
    same time), and sends the marker with every negotiate request (negotiate
    is a POST, and the hubs live under /api, see DECLARING A HUB).
Both hooks run inside the application's Dioxus runtime, so they may write
global signals. Calling it from the first render (a use_hook in the root
component) lets the crate learn that runtime at once. Calling it again
replaces everything set before. Session HANDLING - what is stored, what is
shown when a session ends - is the application's own code; the platform only
calls the hooks. The lower-level `api::client::configure` and
`signalr::configure` / `signalr::set_negotiate_headers` still exist for an
application with needs of its own; a platform application does not call
them.

WHAT THE CRATE PROVIDES (Rust)

  codebrix_webplatform::{configure, PlatformConfig}, codebrix_webplatform::setup
      The one set-up call (above).

  codebrix_webplatform::api::client
      The one HTTP client. Every generated REST function goes through it.
        - same-origin absolute URLs, so the browser sends the HttpOnly session
          cookies itself;
        - the X-Requested-With header on every request that changes state;
        - on 401 from an endpoint that needs sign-in: ONE refresh call, shared
          by every request waiting on it, and ONE retry (see SESSION REFRESH
          OUTCOMES below): when the server REFUSES the refresh, or the retry
          is 401 again, the application is told the session ended and the
          request fails with Unauthorized; when the refresh FAILS (no
          answer, a 5xx, 408 or 429) the session is left alone and the
          request fails with the refresh's own error;
        - a success answer read as JSON (send_json), as nothing
          (send_empty) or as the bytes it is (send_bytes, which the
          generated <name>_bytes functions of [WireFile] actions call);
        - a file read in pieces as they arrive (send_stream, a ByteStream;
          the generated <name>_stream), one part of a file (send_range, a
          FilePart; <name>_range) and a file read in pieces from a byte
          offset on (send_stream_from; <name>_stream_from) - the last two
          are HTTP range requests, which an action marked
          [WireFile(CanSeek = true)] answers (see FILES IN PIECES AND IN
          PARTS below);
        - the browser's HTTP cache: send_bytes and send_stream with GET or
          HEAD use the fetch cache mode "no-cache" (the browser may keep the
          answer and revalidates it with the server every time, so the
          backend's Cache-Control and ETag decide whether it is downloaded
          again); everything else - send_json, send_empty, the session
          refresh, send_bytes / send_stream with any other method, and EVERY
          ranged request (send_range, send_stream_from) - is "no-store";
        - any non-success answer becomes an ApiError, whichever function
          sent it (an error answer is always the standard JSON problem body);
          for a stream that is settled BEFORE the stream is returned, so an
          Ok(ByteStream) only ever carries a success's body. A 401 that
          leads to a refresh (or ends the session) is read to its end first,
          by every function alike: a failure while it arrives is that
          request's Network error, and nothing else happens;
        - it keeps note of the requests that change state while they are in
          flight (any of them may set or clear the session cookies: sign-in,
          sign-out, a refresh); the SignalR client waits for them before it
          negotiates (see THE SESSION COOKIES under the SignalR client);
        - on a prerendered page, until the application is attached to it: a
          public GET read as JSON (or as nothing) that the page was drawn
          from is answered by the page itself, without a request; a request
          that needs sign-in or changes state waits for the attach; any
          other is sent as always (see PRERENDERED PAGES, BEFORE THE ATTACH).

      What it is told comes from the one set-up call; it lands here as:
      pub struct ClientConfig {             // Default: everything None
          pub requested_with: Option<String>,   // the header value; None: none sent
          pub refresh_path: Option<String>,     // None: a 401 means "ended"
          pub on_refreshed: Option<Rc<dyn Fn(&str)>>,   // body of the refresh answer
          pub on_session_ended: Option<Rc<dyn Fn()>>,
      }
      pub const REQUEST_MARKER_HEADER: &str = "X-Requested-With";
      pub fn configure(config: ClientConfig);   // the REST client alone
      pub async fn refresh_session() -> RefreshOutcome;
          // shared with the SignalR client; single-flight (every caller
          // waiting on one refresh gets the same outcome); Refused at once
          // without a path
      pub enum RefreshOutcome {             // also api::RefreshOutcome
          Refreshed,          // 2xx: on_refreshed was handed the answer
          Refused,            // a 4xx other than 408 and 429, or no refresh
                              // path: the session is gone
          Failed(ApiError),   // not settled: the session is left alone
      }
      pub enum Auth { Session, Public }
      pub use reqwest::Method;
      pub async fn send_json<T>(method, path, body, auth) -> Result<T, ApiError>
      pub async fn send_empty(method, path, body, auth) -> Result<(), ApiError>
      pub async fn send_bytes(method, path, body, auth) -> Result<Vec<u8>, ApiError>
      pub async fn send_stream(method, path, body, auth) -> Result<ByteStream, ApiError>
      pub async fn send_range(method, path, body, auth, range: ByteRange)
          -> Result<FilePart, ApiError>
      pub async fn send_stream_from(method, path, body, auth, offset: u64)
          -> Result<ByteStream, ApiError>
      pub fn body<B: Serialize>(value: &B) -> Result<String, ApiError>

      FILES IN PIECES AND IN PARTS. ByteRange, FilePart and ByteStream are
      in api::client and also in api (codebrix_webplatform::api::ByteRange).
          pub enum ByteRange {            // Copy, Eq, Hash
              From { start: u64 },                 // start to the end
              Span { start: u64, length: u64 },    // length bytes from start
              Last { length: u64 },                // the last length bytes
          }
          pub struct FilePart {           // Clone, Debug, Default, Eq
              pub bytes: Vec<u8>,
              pub start: u64,            // where bytes[0] sits in the file
              pub total_size: u64,       // the WHOLE file's size
              pub etag: Option<String>,  // the answer's ETag, verbatim
          }
          ByteStream (not Send; Debug; also a futures_core::Stream):
              async next() -> Option<Result<Vec<u8>, ApiError>>
                                         // a piece as soon as it arrives
                                         // (never empty); None at the end;
                                         // an error ends it (then None)
              start() -> u64             // offset of its first byte in the
                                         // file: 0, or the ranged answer's
              total_size() -> Option<u64>  // the whole file's size: from
                                         // Content-Range (ranged), from
                                         // Content-Length (send_stream,
                                         // None when the answer is
                                         // compressed)
              etag() -> Option<&str>     // known before the first piece
              ByteStream::from_pieces(pieces, start, total_size)
                  .with_etag(etag)       // a stream of pieces at hand: for
                                         // tests, and for code that has them
      Dropping a ByteStream before its end stops the download. A ByteStream
      that is KEPT BUT NOT READ keeps its download, and a connection, open:
      over HTTP/1.1 (a development backend on plain http) the browser opens
      only a few connections per origin (six), and every other request to the
      backend, JSON calls included, waits behind such streams. Drop a stream
      you stop reading for a while (a paused player that read ahead) and ask
      again later with send_stream_from from where you stopped.
      send_stream answered with 206 Partial Content (a part, although none
      was asked for) fails with Decode. What a ranged request (send_range,
      send_stream_from) fails with:
        - the server answered a success that is not 206 Partial Content - as
          a rule 200 with the WHOLE file, because the server or the action
          does not answer range requests (mark it [WireFile(CanSeek =
          true)]): ApiError::Problem with code "range_not_supported" and the
          answer's own status (200); test with is_range_not_supported(). The
          whole file is NOT downloaded;
        - a range that begins at or beyond the end of the file: the server's
          416 answer, an ordinary ApiError::Problem (is_range_not_satisfiable();
          the platform's backend gives it the code "validation_failed") -
          except a range that starts at the beginning of an EMPTY file (the
          416 says bytes */0): From { start: 0 }, Span { start: 0, .. } and
          any Last give a FilePart of no bytes (start and total_size 0), and
          send_stream_from(.., 0) a stream of no pieces with total_size
          Some(0);
        - ByteRange::Span { length: 0 } or Last { length: 0 }: NotSent, and
          nothing is sent;
        - a 206 without a readable Content-Range, or (send_range) without the
          total size or with a body of another length than it names: Decode;
        - a 206 for other bytes than were asked for - starting elsewhere,
          running past a Span, a Last that does not end at the end of the
          file - Decode; and for send_stream_from a part that does not run to
          the end of the file when its size is known (a server that caps the
          size of a part): Decode, so a stream never ends early as if the
          file ended there.
      A part may be SHORTER than a Span or From asked for (the file ends
      first, or the server sends less): start + bytes.len() is where it ends.
      THE FILE CHANGING BETWEEN REQUESTS. Each part carries the ETag of the
      file it came from (FilePart::etag, ByteStream::etag(), known before a
      byte is read). Code that puts a file together from several requests
      (a seek in a long track) compares each part's ETag with the first
      one's and starts again when they differ; a strong ETag (one that does
      not start with W/) that is the same means the same file. No If-Range
      header is sent: a server that answers a changed file with 200 would
      fail with "range_not_supported" anyway. A backend that sends no ETag
      gives no way to tell (etag is None).

      SESSION REFRESH OUTCOMES. A refresh is REFUSED only when the server
      looked at the session and said no: a 4xx answer other than 408 and 429
      (or there is no refresh path). Then the session ends:
      on_session_ended is called and the request fails with Unauthorized
      (as it does when the request is 401 again after a renewed session).
      refresh_session() called directly and refused only returns Refused:
      on_session_ended is NOT called (only a request whose refresh is
      refused calls it), so code of your own that refreshes ends the
      session itself. A refresh FAILS - Failed(error) - when it did not
      settle the session:
      no answer (error = Network { cause }), a request that could not be
      sent (NotSent { cause }), or an answer that only says "not now": a
      5xx (503 with code "offline" while the site is offline), 408, 429, or
      a 1xx / 3xx (error = Problem { .. }, built from the answer). Then the
      session is LEFT ALONE, on_session_ended is NOT called, and the request
      fails with that same error - the user can simply try again. A hub
      treats a failed refresh as a failed connection attempt (see the
      SignalR client's SET-UP).

  codebrix_webplatform::api::{ApiError, ApiResult}
      pub enum ApiError {
          Problem { status: u16, title: String, code: String,
                    errors: BTreeMap<String, Vec<String>> },   // an ApiProblem
          Unauthorized,   // 401 with an empty body: the session is gone
          Network { cause: String },  // sent, no (complete) answer: server
                                      // unreachable, connection failed,
                                      // fetch refused, body unreadable
          NotSent { cause: String },  // could not be built, nothing sent
                                      // (an address that is not a URL):
                                      // a defect of the page or its set-up
          Decode,         // an answer that could not be read
      }
      message() -> String        a sentence fit to show, always
      status() -> Option<u16>    code() -> &str    is_not_found() -> bool
      is_offline() -> bool       code() == "offline": the site is offline
                                 for maintenance (THE OFFLINE FILE); a 503
                                 without that code is not
      cause() -> Option<&str>    the transport's text, for Network /
                                 NotSent (reqwest's error and its sources,
                                 ": "-joined); for the developer's log,
                                 NOT fit to show; None otherwise
      field(name) -> Option<String>     the first message for a field
      form_message(known_fields) -> String   the title plus messages for
                                             fields the form does not show
      is_range_not_supported() -> bool   a ranged request answered with the
                                 whole file (code "range_not_supported",
                                 status() the answer's 2xx; FILES IN PIECES
                                 AND IN PARTS)
      is_range_not_satisfiable() -> bool   status() == Some(416): a range that
                                 begins at or beyond the end of the file
                                 (whatever the body's code)
      pub type ApiResult<T> = Result<T, ApiError>;
      code() is "network" for Network and "not_sent" for NotSent; their
      message() is "Could not reach the server. ..." and "This page could
      not send its request to the server. Reload the page and try again.".
      Match them with `{ .. }`: ApiError::Network { .. }. {:?} shows the
      cause.

  codebrix_webplatform::dates::Date
      A calendar date without time or zone; the default Rust type of a .NET
      DateOnly, in the browser-free types crate. JSON is the text yyyy-MM-dd.
      Copy, Ord, Default (1970-01-01),
      Display. new, parse, parse_timestamp, to_iso, add_days, add_months,
      start_of_week (Monday), start_of_month, end_of_month, start_of_year,
      weekday_short, format_medium ("Nov 17, 2026"), format_day_month,
      format_with_weekday; free functions format_range, month_name,
      month_short, days_in_month, is_leap_year.
      CONTRACT TYPES WITHOUT THE BROWSER: the generated models.rs needs only
      serde and this date (`use codebrix_webplatform::dates::Date;`). A native
      program or test that compiles it names the types crate under the shared
      crate's name, and nothing browser-bound is built:
          codebrix-webplatform = { package = "codebrix-webplatform-types",
              path = "../frontend/platform/codebrix-webplatform/types" }

  codebrix_webplatform::timeline
      The ONE timeline pictures and sound share, and the registry through
      which a package that owns a clock or plays sound (an audio library) and
      a package that draws (a graphics library) find each other without
      naming each other. Joining them is the application's choice; with
      nothing registered the lookups are None and nothing in the platform
      changes. Plain Rust in the browser-free types crate
      (codebrix_webplatform_types::timeline is the same module and the same
      registry). Single-threaded: Rc providers, one registry per thread.
          pub enum TimelineState { NotStarted, Running, Stopped }  // Default
                                         // NotStarted
          pub trait ClockProvider {      // seconds; continuous - it jumps
                                         // only by seek
              fn now(&self) -> f64;      // the time AS HEARD (output delay
                                         // taken off)
              fn time_at_frame(&self, timestamp_ms: f64) -> f64;
                                         // for a requestAnimationFrame
                                         // timestamp (performance.now() ms)
              fn state(&self) -> TimelineState;
              fn rate(&self) -> f64;     // 1 = real time
              fn pause(&self);  fn resume(&self);
              fn seek(&self, seconds: f64);  fn set_rate(&self, rate: f64);
              fn seek_count(&self) -> u64 { 0 }   // see THE MOVES below
          }
          pub struct SoundId(pub u64);   // Copy, Eq, Hash
          pub struct AnalysisRequest {   // Default
              pub source: Option<String>,   // a sound or group; None: all
              pub waveform_samples: usize,  pub spectrum_bands: usize,
          }
          pub struct AudioAnalysis {     // Default
              pub time: f64,
              pub waveform: Vec<f32>,    // -1..1, mono mix
              pub spectrum: Vec<f32>,    // 0..1 per band, low to high
              pub loudness: f32,         // 0..1
              pub beat: bool,            // a beat at (or within a frame of)
                                         // time
              pub beat_strength: f32,    // 0..1
          }
          pub trait AudioProvider {
              fn play(&self, name: &str, at: f64) -> Option<SoundId>;
                                         // the sound the APPLICATION named
                                         // so; a past time = now; None: no
                                         // such name
              fn stop(&self, sound: SoundId, at: f64);
              fn analysis(&self, at: f64, request: &AnalysisRequest)
                  -> Option<AudioAnalysis>;   // `at` may lie slightly ahead
          }
          register_clock_provider(Rc<dyn ClockProvider>)  // replaces any
          unregister_clock_provider()
          clock_provider() -> Option<Rc<dyn ClockProvider>>
          register_audio_provider(Rc<dyn AudioProvider>)  // replaces any
          unregister_audio_provider()
          audio_provider() -> Option<Rc<dyn AudioProvider>>
      THE REGISTRY never holds its borrow while a provider's code runs: a
      lookup hands out a clone of the Rc, and a provider that is replaced or
      unregistered is dropped after the registry is released. A provider's
      methods and its Drop may therefore register, unregister and look up
      (during a thread's own end the lookups are None). A provider is called
      in the middle of its caller's work (a canvas clock reads the timeline
      while it steps a frame): it does what it is asked and returns, and
      does not call back into that caller.
      THE MOVES (seek_count). How many times the timeline has been MOVED since
      the provider was created: by a seek (whoever called it), or by any
      other discontinuity that is not time going by (a loop back to a start).
      Every move counts, however small, and so does a seek to (about) the
      time it already had whenever the provider carried it out as a move (a
      sound provider: whenever it dropped or restarted sound playing or
      asked for ahead); only a seek the provider ignored completely may
      leave it unchanged. Pause, resume and set_rate are not moves. The count
      never goes down and already includes a move by the time it returns
      (before now() / time_at_frame() first give a time after a move of the
      provider's own). A provider that reports moves returns at least 1 from
      its creation, so 0 always means "not reported". A follower that sees
      the count change between two frames knows the timeline jumped,
      however small the jump, and treats it as a seek (sounds it asked for
      ahead are no longer valid); it compares only for a change. The
      default, 0 forever: the provider does not report moves, and followers
      judge by the size of the timeline's change between frames.
      THE MEANING. While Running the timeline advances at rate x real time;
      before audio has started (NotStarted) a provider advances it on browser
      frame time, and when audio starts the audio clock takes over from the
      same value, with no jump. Stopped means paused or interrupted. Sound
      plays at the rate (its pitch follows). A canvas clock that FOLLOWS the
      timeline advances by its change between frames and still applies its
      own pause and speed; the one clock the application makes the
      CONTROLLER forwards its pause, resume, seek and speed to the provider.
      New capabilities arrive as trait methods with default bodies, so a
      provider keeps compiling; build the two structs with
      `..Default::default()` so a later field does not break the code.

  codebrix_webplatform::query::{encode, QueryString, decode, parse, value}
      Percent-encoding and `?a=1&b=2` building that skips empty values; and
      reading: decode (%XX and +), parse("?view=north&stats") -> [("view",
      "north"), ("stats", "")], value(query, name) -> Option<String>
      (Some("") for a name without a value).

  codebrix_webplatform::browser
      What every platform page needs from the browser, through web-sys /
      js-sys (no JavaScript):
      pub fn set_title(title: &str)      // document.title, only when it changes
      pub fn set_document_classes(html: &str, body: &str)
                                         // the class attributes of <html> and
                                         // <body>, in place of what they have
      pub fn origin() -> String          // window.location.origin
      pub fn today() -> Date             // the local calendar date
      pub fn today_if_known() -> Option<Date>
      pub fn local_hour() -> u32         // the local hour, 0-23
      pub fn local_hour_if_known() -> Option<u32>
      pub fn local_time(instant: &str) -> String
                                         // "14:05" for an ISO-8601 instant in
                                         // the local zone; "" when not one
      pub fn navigate(path: &str)        // what to hand a [WireFile] address to
      pub async fn sleep_ms(ms: i32)
      pub async fn has_webgpu_adapter() -> bool
                                         // navigator.gpu exists AND
                                         // requestAdapter() gives an adapter
                                         // (a browser can have the first and
                                         // not the second); through js-sys,
                                         // so no WebGPU bindings are pulled in
      pub fn capture_opened_query()      // keep location.search; FIRST in main
      pub fn opened_query() -> String    // "?view=north&stats", or ""
      pub fn opened_query_value(name: &str) -> Option<String>
      pub async fn attached()            // once the application is live on a
                                         // page that arrived already drawn;
                                         // at once on any other page
      pub fn attaching() -> bool         // not yet; for code that cannot wait
      ON A PRERENDERED PAGE, until the application is attached to it, what only
      a browser can answer stays open: sleep_ms and has_webgpu_adapter wait;
      origin and local_time are empty and the _if_known functions None, and a
      component that asked one of them while it was drawn is drawn again with
      the answer; title and classes are set at that moment. today and
      local_hour cannot say "not known": use the _if_known forms on such a
      page. CODE OF YOUR OWN THAT ASKS THE BROWSER (the window's size, a media
      query, storage) awaits attached() first, or asks attaching() and draws
      its "not known" state. The whole rule is in PRERENDERED PAGES. On every
      other page all of this is as if it were not there.
      Outside a browser (a native test) no helper fails: what it would ask is
      not known (today() is then 1 January 1970, local_hour() 0).
      THE QUERY THE PAGE WAS OPENED WITH: when the router starts, it replaces
      the browser's address with the route's own form whenever the two
      differ, so a route that declares no query LOSES the query string the
      page was opened with (/?view=north becomes /). Read such a query with
      the helpers above, and capture it before the router starts:
          fn main() {
              codebrix_webplatform::browser::capture_opened_query();
              codebrix_webplatform::launch(App);
          }
      THE PAGE TITLE: set it with browser::set_title (for example from a small
      PageTitle component each page renders), NOT with Dioxus's
      document::Title. That component sets the title by running script text,
      which the Content-Security-Policy a platform site is served with forbids:
      the browser refuses it and logs a violation, and the title never changes.

  codebrix_webplatform::signalr
      The SignalR client: the JSON hub protocol over WebSockets, through the
      web-sys bindings (no JavaScript). The generated hub types (hubs.rs) call
      it; use it directly for anything they do not offer.

      CONNECTING. There is ONE connection per hub path, shared by everyone who
      holds a share of it. `XHub::use_hub()` in a component (released when it
      unmounts) or `XHub::connect()` elsewhere takes a share. The first share
      opens the connection: it negotiates at the page's own origin plus the
      hub's path (so the browser sends the session cookie), opens the socket,
      pings when it has sent nothing for 15 s, counts the connection as lost
      when the server has been silent for 30 s, and reconnects with backoff
      (at once, then 2 s, 10 s, 30 s, then every 30 s; at once when the tab
      becomes visible again or the network comes back). The connection closes
      about 2 s after the last share is dropped.

      THE SESSION COOKIES. ASP.NET Core binds a hub's connection token to the
      user who negotiated it and refuses (403) the socket when the browser
      opens it as another user, or as nobody. The cookies change when a
      request that changes state is answered - sign-in, sign-out, a refresh -
      so an attempt to connect never negotiates while such a request (sent
      through api::client) is in flight: it waits for it (up to 10 s), and
      when one is sent or answered while it negotiates, it throws the token
      away and negotiates again (up to 3 times) instead of opening a socket
      the server would refuse. Public hubs too: their requests carry the
      cookies like any other. A request made some other way than through
      api::client is not seen.

      SET-UP: the one set-up call (THE ONE SET-UP CALL) does it. When
        negotiate for a hub that needs sign-in answers 401, the session is
        renewed ONCE through api::client::refresh_session, the same shared
        refresh the REST client uses. Refreshed: negotiate again. Refused
        (or no refresh path): the connection is Disconnected and its calls
        fail with Unauthorized. Failed (no answer, a 5xx, 408, 429): a
        failed attempt like any transport failure - the connection stays
        Connecting / Reconnecting and retries with the usual backoff, and
        its calls fail with NotConnected { cause: Some(..) } or NotSent
        carrying the refresh's cause ("the server answered 503 (offline):
        <title>"); never Unauthorized. Every negotiate request carries the
        backend's request marker. (Underneath:
        signalr::configure(SignalRConfig::using_rest_refresh()) and
        signalr::set_negotiate_headers; an application with a refresh of its
        own may call those after the set-up call; its hook resolves to a
        RefreshOutcome (RefreshFuture = Pin<Box<dyn Future<Output =
        RefreshOutcome>>>):
        `SignalRConfig { refresh: Some(Rc::new(|| Box::pin(async {
        RefreshOutcome::Refreshed }) as RefreshFuture)) }`.)

      SIGNING IN AND OUT. Tell the client when it happens:
          signalr::session_ended();     // signed out: every hub that needs
                                        // sign-in closes and stays closed;
                                        // its calls fail with Unauthorized
          signalr::session_started();   // signed in: those connections that
                                        // still have shares reconnect
      Calling session_ended() as soon as the user asks to sign out, before
      the sign-out request is answered, is fine: a hub that connects
      meanwhile (a public one on the page shown next) waits for that request
      (THE SESSION COOKIES).

      THE DIOXUS RUNTIME IS TAKEN CARE OF. Messages, state changes and
      reconnects are handled, and sessions refreshed, on the client's own
      tasks, which Dioxus does not poll. The client captures the application's
      Dioxus runtime when a handler is registered (and at the set-up call and
      connect) and runs every handler, and the refresh, inside it, at the
      root scope. So a handler may read and write any signal, global signals
      included, with no wrapper of your own. Register handlers while
      rendering (in a hook) or from a Dioxus task. A task spawned inside a
      handler belongs to the root scope, not to the component that registered
      the handler. Outside any Dioxus runtime (a native unit test) handlers
      simply run.

      WHAT THE GENERATED HUB TYPE OFFERS (per hub; see WHAT THE GENERATED
      CODE LOOKS LIKE): connect() / use_hub(); connection(); state() /
      use_state() (a ReadSignal that re-renders); one `async fn` per hub
      method -> Result<T, HubError>; a HubStream<T> per streaming method;
      per message the hub sends, on_<message>(handler) -> Subscription and
      use_<message>() -> ReadSignal<Option<T>>, the latest message (it starts
      with the last one the shared connection has seen).

          #[component]
          fn Clock() -> Element {
              let tick = ClockHub::use_tick();          // latest Tick
              let hub = ClockHub::use_hub();
              let state = hub.use_state();
              let count = use_signal(|| 0);
              use_subscription(|| hub.on_tick(move |_| {
                  let mut count = count;              // a signal is Copy
                  count += 1;
              }));
              rsx! { "{state:?} {count} {tick:?}" }
          }

      HOOKS (all register once, on the first render)
          use_hub(&HUB) -> HubConnection
          use_connection_state(&connection) -> ReadSignal<ConnectionState>
          use_hub_message(&HUB, "Method", decode) -> ReadSignal<Option<T>>
          use_hub_handler(&HUB, "Method", handler)
          use_subscription(|| subscription(s))   keeps one Subscription, an
                                                 array or a tuple of them
                                                 while the component is
                                                 mounted

      pub fn connect(hub: &'static HubDescriptor) -> HubConnection
      HubConnection (Clone; every clone is a share of the connection)
          hub(), state()
          async invoke::<T>(method, args) -> Result<T, HubError>  (T = () for
              nothing; waits while the connection is being made)
          send(method, args) -> Result<(), HubError>   (no answer; fails at
              once unless Connected)
          stream::<T>(method, args) -> HubStream<T>
          on(method, |args: &[Value]| ..), on_state_changed(|state| ..),
          on_reconnected(|| ..) -> Subscription
          last_message(method) -> Option<Vec<Value>>
        Arguments are built with to_arg(&value) and read with
        arg::<T>(args, index). Method names match without regard to case.
      Subscription: dropping it unregisters the handler; forget() keeps it
        for the life of the connection.
      HubStream<T>: `stream.next().await` gives Some(Ok(item)) per item, a
        failure once as Some(Err(error)), then None. It is also a
        futures_core::Stream. Nothing is sent until it is first polled;
        dropping it before the end cancels the stream on the server. It is
        read by the task that awaits it (a Dioxus task in a component).
      ConnectionState: Disconnected, Connecting, Connected, Reconnecting.
      HubError: NotConnected { cause: Option<String> }, NotSent { cause:
        String }, Unauthorized, Network, Server(text), Decode, Cancelled,
        Closed. NotConnected: no live connection and none could be made;
        its cause is what went wrong in the LAST failed attempt (None when
        none has failed yet). NotSent: the last attempt could not even be
        made (its request could not be built, or the WebSocket could not be
        opened) - a defect of the page or its set-up. cause() -> Option<&str>
        gives either cause, for the developer, never part of message().
        Match them with `{ .. }`: HubError::NotConnected { .. }. A hub whose
        negotiate answers 503 reports NotConnected { cause: Some("negotiate
        answered 503") }. message() (and Display) is a sentence fit to show;
        for Server it is the server's text, and for a HubException thrown by
        the hub, the exception's own message.
      HubDescriptor { name, path, requires_sign_in }: one static per hub,
        written by the generator (CLOCK_HUB and so on).

      TESTING WITH THE FAKE HUB. `codebrix_webplatform::signalr::testing`
      exists in native builds only (plain `cargo test`; not in a wasm32
      build). A FakeHub stands in for the server; the client logic under test
      is the same code that runs in the browser, with a virtual clock that
      moves only when the test moves it.

          use codebrix_webplatform::signalr::testing::{advance, block_on,
              settle, FakeHub};
          use serde_json::json;

          #[test]
          fn ticks_reach_the_handler() {
              let fake = FakeHub::install(&CLOCK_HUB);  // BEFORE connecting
              fake.on_invoke("Now", |_| Ok(json!({"city": "Paris"})));
              let hub = ClockHub::connect();
              let now = block_on(hub.now());            // runs the client
              let seen = Rc::new(Cell::new(0));
              let sink = seen.clone();
              let _subscription = hub.on_tick(move |_| sink.set(sink.get() + 1));
              settle();
              fake.push("Tick", vec![json!({"city": "Paris"})]);
              assert_eq!(seen.get(), 1);
          }

        Free functions: settle() runs the client until nothing more happens;
        advance(ms) moves the clock (backoff, keep-alive, the 2 s linger);
        block_on(future) runs an invoke or a stream's next() to the end and
        panics if that needs the clock to move.
        FakeHub: install(&HUB) (dropping it uninstalls it and closes the
        connection); push(method, args); on_invoke(method, answer) (Ok(value)
        or Err(server text)); never_answer(method); on_stream(method, items),
        on_stream_open, on_stream_error(method, items, error); and to look
        at: sent(), cancelled_streams(), pings_received(), negotiations(),
        last_negotiate_url(), sockets_opened(), open_sockets(),
        last_socket_url(), refused_sockets(); and to misbehave:
        drop_connection(), refuse_connections(bool),
        require_sign_in_failure(bool) (401 until a refresh has renewed the
        session: a refresh hook that resolved to RefreshOutcome::Refreshed),
        silence(bool) (stop answering pings), on_negotiate(hook) (runs as
        each negotiate request arrives). Like the server, the fake refuses a
        socket opened after the session cookies changed since its token was
        negotiated (it counts the cookies as changed whenever a state-changing
        request through api::client finishes); refused_sockets() counts them.
        Everything is per thread. Keep the decisions in plain functions that
        take what a handler receives, and test those.


COMPLETE EXAMPLES
=================

1. A contract class, a controller and a hub (backend)
-----------------------------------------------------

    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using CodeBrix.WebPlatform.Core.Mapping;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.SignalR;

    [WireRequired]
    public sealed class Note
    {
        public Guid Id { get; set; }
        public string Title { get; set; }
        [WireOptional]
        public string Body { get; set; }
        public DateOnly Day { get; set; }
    }

    [WireRequired]
    public sealed class NoteRequest
    {
        public string Title { get; set; }
        [WireOptional]
        public string Body { get; set; }
    }

    [ApiController]
    [Authorize]
    [Route("api/notes")]
    public sealed class NotesController : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<Note>), StatusCodes.Status200OK)]
        public Task<IActionResult> List([FromQuery] DateOnly? day,
            CancellationToken cancellationToken) => throw new NotImplementedException();

        [HttpPost]
        [ProducesResponseType(typeof(Note), StatusCodes.Status201Created)]
        public Task<IActionResult> Create([FromBody] NoteRequest request,
            CancellationToken cancellationToken) => throw new NotImplementedException();

        [HttpGet("export.csv")]
        [WireFile]
        public IActionResult Export() => throw new NotImplementedException();
    }

    [WireRequired]
    public interface INotesClient
    {
        Task Added(Note note);
    }

    [WireHub("/api/hubs/notes")]
    [Authorize]
    public sealed class NotesHub : Hub<INotesClient>
    {
    }

    [ApiController]
    [Route("api/auth")]
    public sealed class AuthController : ControllerBase
    {
        [HttpPost("refresh")]
        [AllowAnonymous]
        [WireSessionRefresh]       // renews an expired session; 401 when it cannot
        [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
        public Task<IActionResult> Refresh(CancellationToken cancellationToken)
            => throw new NotImplementedException();
    }

    // WireDeclarations.cs (no namespace):
    //     [assembly: WireRequestMarker("MyApp")]

2. The backend's Program.cs (the two Backend calls)
---------------------------------------------------

    using CodeBrix.WebPlatform.Backend;
    using CodeBrix.WebPlatform.Core.Mapping;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;

    public partial class Program
    {
        public const string ContentSecurityPolicy =
            "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; "
            + "style-src 'self'; img-src 'self' data:; connect-src 'self'; "
            + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddControllers();
            builder.Services.AddSignalR();
            // the application's own sign-in:
            //     builder.Services.AddAuthentication(...); AddAuthorization();
            builder.Services.AddPlatformBackend(options =>
                options.ContentSecurityPolicy = ContentSecurityPolicy);
            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseHsts();
            }

            // serves the frontend applications the build wrote into
            // frontend-built/ (read from its manifest) and the files of
            // wwwroot/, the error bodies, the X-Requested-With and Origin
            // checks, the security headers
            app.UsePlatformBackend();

            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            app.MapHub<NotesHub>(WireHubAttribute.GetPath(typeof(NotesHub)));
            app.Run();
        }
    }

The backend's project is a Microsoft.NET.Sdk.Web project that references the
Backend package; nothing in it names a frontend application. Its project
folder is the folder the build program builds into (frontend-built/ in it);
its wwwroot/ holds only the developer's own files.

3. The build program (builds the frontend)
------------------------------------------

    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using CodeBrix.WebPlatform.FrontendBuilder;
    using CodeBrix.WebPlatform.FrontendBuilder.Crates;

    public static class Program
    {
        public static async Task<int> Main()
        {
            var frontend = new PlatformFrontend(new PlatformFrontendOptions
            {
                FrontendDirectory = "frontend",
                BackendProjectPath = "backend/MyApp.Api/MyApp.Api.csproj",
                ServeFeatures = { "devtools" },
                Output = Console.Out,
            });
            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                stop.Cancel();
            };

            var report = await frontend.CheckPrerequisitesAsync(stop.Token);
            foreach (var item in report.Items)
            {
                Console.WriteLine("  " + item);       // OK / NOTE / MISSING
            }

            if (!report.IsReady)
            {
                return 1;
            }

            try
            {
                // backend -> src/generated; shared crate and the platform's
                // crates -> platform/; .cargo/config.toml (offline)
                await frontend.MaterializeAsync(stop.Token);
                // the site, shrunk, copied into the backend project's
                // frontend-built/ folder
                var built = await frontend.BuildAsync(
                    FrontendConfiguration.Release,
                    "backend/MyApp.Api",
                    stop.Token);
                // the notices the site serves: the application's, then the
                // platform's - build output, after every build
                frontend.WriteBuiltFile("backend/MyApp.Api",
                    "THIRD-PARTY-NOTICES.txt",
                    File.ReadAllText("THIRD-PARTY-NOTICES.txt") + "\n\n\n"
                        + PlatformCrates.ReadNotices(),
                    FrontendConfiguration.Release, stop.Token);
                Console.WriteLine($"Built {built.BuiltFileCount} files.");
                // for development instead:
                //     return await frontend.ServeAsync(stop.Token);
                return 0;
            }
            catch (FrontendBuildException e)
            {
                Console.Error.WriteLine(e.Message);   // what failed, what to do
                return 1;
            }
        }
    }

The same steps by hand, with the lower-level APIs (no dx involved):

    using CodeBrix.WebPlatform.BackendMapper;
    using CodeBrix.WebPlatform.BackendMapper.Rust;
    using CodeBrix.WebPlatform.FrontendBuilder.SharedCrate;

    var map = BackendMapper.Map(new BackendMapOptions
    {
        AssemblyPath = "backend/MyApp.Api/bin/Release/net10.0/MyApp.Api.dll",
    });                         // throws BackendMapException: all problems
    RustClientGenerator.WriteTo("frontend/src/generated",
        RustClientGenerator.Generate(map));
    SharedRustCrate.ExtractTo("frontend/platform/codebrix-webplatform");
    // the platform's crates and the cargo configuration are MaterializeAsync's

4. A build program with three frontend applications and splitting
-----------------------------------------------------------------

    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using CodeBrix.WebPlatform.FrontendBuilder;
    using CodeBrix.WebPlatform.FrontendBuilder.Applications;
    using CodeBrix.WebPlatform.FrontendBuilder.Crates;

    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            var options = new PlatformFrontendOptions
            {
                BackendProjectPath = "backend/MyApp.Api/MyApp.Api.csproj",
                ServeFeatures = { "devtools" },
                Output = Console.Out,
            };
            // no name: served at the site root
            options.Applications.Add(new FrontendApplicationOptions
                { FrontendDirectory = "frontends/home" });
            // served below /sales, split into pieces (its Cargo.toml turns
            // on dioxus's wasm-split feature)
            options.Applications.Add(new FrontendApplicationOptions
                { Name = "sales", FrontendDirectory = "frontends/sales",
                  WasmSplit = true });
            // served below /admin, one WebAssembly file
            options.Applications.Add(new FrontendApplicationOptions
                { Name = "admin", FrontendDirectory = "frontends/admin" });
            var frontend = new PlatformFrontend(options);
            using var stop = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                stop.Cancel();
            };

            try
            {
                // a package that brings crates registers them here, BEFORE
                // materializing:  MyCompany.Graphics.GraphicsCrates.Register();
                await frontend.MaterializeAsync(stop.Token);   // all three
                if (args.Length > 0 && args[0] == "serve")
                {
                    // one application with hot reload: "sales", "admin", or
                    // none for the one at the site root
                    return await frontend.ServeAsync(
                        args.Length > 1 ? args[1] : null, stop.Token);
                }

                var backend = "backend/MyApp.Api";   // the project's folder
                // "build sales": that application alone; otherwise all three
                var built = args.Length > 1 && args[0] == "build"
                    ? await frontend.BuildAsync(args[1],
                        FrontendConfiguration.Release, backend, stop.Token)
                    : await frontend.BuildAsync(
                        FrontendConfiguration.Release, backend, stop.Token);
                frontend.WriteBuiltFile(backend, "THIRD-PARTY-NOTICES.txt",
                    File.ReadAllText("THIRD-PARTY-NOTICES.txt") + "\n\n\n"
                        + PlatformCrates.ReadNotices(),
                    FrontendConfiguration.Release, stop.Token);
                foreach (var application in built.Applications)
                {
                    Console.WriteLine($"{application.ApplicationName}: "
                        + $"{application.BuiltFileCount} files in "
                        + application.BuiltApplicationDirectory
                        + (application.WasmSplit ? " (split)" : ""));
                }

                return 0;
            }
            catch (FrontendBuildException e)
            {
                Console.Error.WriteLine(e.Message);
                return 1;
            }
        }
    }

backend/MyApp.Api/frontend-built/ then holds home's site at its top, sales/
and admin/ beside it, and codebrix-frontends.toml; the backend of example 2
serves all three with no change.

5. Using the generated code (frontend, Rust)
--------------------------------------------

    // main.rs
    mod generated;

    use crate::generated::models::UserResponse;

    fn main() {
        codebrix_webplatform::launch(App);
    }

    #[component]
    fn App() -> Element {
        // the one set-up call, generated from the backend: marker and refresh
        // path are the backend's; what happens next is the application's
        use_hook(|| generated::configure_platform(
            |user: UserResponse| { /* store the renewed user */ },
            || { /* the session is gone: show the sign-in page */ }));
        rsx! { /* the router */ }
    }

    // a page sets its title through the browser binding (CSP-safe)
    codebrix_webplatform::browser::set_title("Notes \u{00b7} MyApp");

    // a page
    use crate::generated::api::notes;
    use crate::generated::models::NoteRequest;

    async fn add(title: &str) -> Result<(), String> {
        let request = NoteRequest { title: title.to_string(), body: None };
        notes::create(&request).await.map_err(|e| e.message())?;
        let all = notes::list(None).await.map_err(|e| e.message())?;
        let _ = all.len();
        Ok(())
    }

    fn download() {
        codebrix_webplatform::browser::navigate(&notes::export_url());
    }

    // the same [WireFile] action, read by the page's own code
    async fn export_size() -> Result<usize, String> {
        let bytes: Vec<u8> = notes::export_bytes().await.map_err(|e| e.message())?;
        Ok(bytes.len())
    }

    // the hub: a component that lists notes as other tabs add them
    use codebrix_webplatform::signalr::use_subscription;
    use crate::generated::hubs::NotesHub;

    #[component]
    fn NotesFeed() -> Element {
        let hub = NotesHub::use_hub();               // connects while mounted
        let titles = use_signal(Vec::<String>::new);
        // runs inside the Dioxus runtime: writing the signal is fine
        use_subscription(|| hub.on_added(move |note| {
            let mut titles = titles;
            titles.write().push(note.title);
        }));
        let latest = NotesHub::use_added();         // or just the latest one
        rsx! { for title in titles() { p { "{title}" } } "{latest:?}" }
    }


MINIMUM VIABLE PROJECT TEMPLATE
===============================

A contract library that the backend references:

    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
      </PropertyGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.WebPlatform.Core.ApacheLicenseForever" Version="*" />
      </ItemGroup>
    </Project>

The build program (shown for a Linux x64 machine; reference the host-tools
package of the machine it is built on - see INSTALLATION):

    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <RollForward>Major</RollForward>
      </PropertyGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.WebPlatform.FrontendBuilder.ApacheLicenseForever" Version="*" />
        <PackageReference Include="CodeBrix.WebPlatform.FrontendBuilder.LinuxX64.ApacheLicenseForever" Version="*" />
      </ItemGroup>
    </Project>

(Replace `*` with the current package version; the backend's Backend and Core
and the build program's FrontendBuilder come from the same release.)
RollForward lets
the build program run on a newer .NET than it was built for. Program.cs is
example 3 above (or 4, for several frontend applications).

The backend (Program.cs is example 2 above):

    <Project Sdk="Microsoft.NET.Sdk.Web">
      <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
      </PropertyGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.WebPlatform.Backend.ApacheLicenseForever" Version="*" />
      </ItemGroup>
    </Project>

The frontend crate keeps a small Cargo.toml of its own:

    [dependencies]
    codebrix-webplatform = { path = "platform/codebrix-webplatform" }
    dioxus = { version = "...", default-features = false,
               features = ["web", ...] }   # + "wasm-split" for CODE SPLITTING
    # ... a registered crate bundle's crates it uses, and, with
    # CrateMode.ApplicationAddsCrates, any crate of its own

    [features]
    devtools = ["dioxus/devtools"]      # for ServeAsync's hot reload

and its own Cargo.lock (committed). With several frontend applications each
folder is such a crate (frontends/home, frontends/sales, ...). What is
materialized and built - frontend/src/generated/,
frontend/platform/codebrix-webplatform/, frontend/platform/vendor/,
frontend/.cargo/, frontend/target/, frontend/assets/generated/ and the
backend's frontend-built/ - ignores itself in git: the application writes NO
ignore rules for them (see GIT: WHAT IS BUILD OUTPUT).

A global.json OF ITS OWN. The application's repository needs a global.json
at its root that pins the .NET SDK the projects are built with (a net10.0
SDK; the newest SDK on the machine is used otherwise). An application started
from a copy of one of this repository's samples has none: the samples build
with the global.json at this repository's root, which is not copied with
them. Copy it (or write one) beside the copied application:

    {
      "sdk": { "version": "<an installed .NET 10 SDK>",
               "rollForward": "latestFeature" }
    }

("rollForward": "latestFeature" accepts later .NET 10 SDKs too).


PERFORMANCE TIPS
================

  * Map once per build. Mapping reads metadata only and takes well under a
    second for a typical backend.
  * Always write through PlatformFrontend.MaterializeAsync (or
    RustClientGenerator.WriteTo and SharedRustCrate.ExtractTo), never by
    deleting and rewriting the folders: unchanged files are left untouched,
    which is what keeps cargo from recompiling the frontend when the
    backend's contract has not changed.
  * Materialize before starting a hot-reload session (ServeAsync), not during
    it.
  * The stylesheet step runs Tailwind only when the generated stylesheet is
    missing, so it costs nothing on every later Materialize.
  * Several frontend applications share one backend build and map, and ONE
    vendor folder; only the generated code, the shared crate and the cargo
    configuration are written per application.
  * Split the application whose pages are many or heavy (CODE SPLITTING):
    the first page then downloads the main file, the shared chunks its piece
    uses and its own piece only (see CODE SPLITTING, THE SHARED CHUNKS).
  * BuildAsync starts from a clean target/dx folder on purpose; cargo's own
    compiled crates in target/ are kept, so a second build is quick.
  * Leave CompressOutput unset and ServePrecompressedFiles on (the
    defaults): the Brotli copy of a platform application's .wasm is a
    fraction of its size (see COMPRESSION), compressed once at build time
    and served without any work per request. A Debug build is not
    compressed by default, which keeps a local build quick.
  * While working on one frontend application, build only that one
    (BuildAsync(name, ...)), in Debug, unsplit.
  * Prerendering costs a second compile of the frontend, which is quick when
    nothing changed, and a moment for each page. Lower PreRenderPagesAtOnce only
    when the backend or its database cannot follow.


COMMON PITFALLS TO AVOID
========================

  * "the reference type String is neither [WireRequired] nor [WireOptional]"
    Put [WireRequired] on the contract class (or the hub / client interface)
    and [WireOptional] on the members that may be null.

  * "the success answer is not declared"
    The action returns IActionResult. Add [ProducesResponseType(typeof(T),
    StatusCodes.Status200OK)], or [ProducesResponseType(StatusCodes
    .Status204NoContent)] when there is no body, or return ActionResult<T>.

  * "neither the action nor its controller says who may call it"
    Add [Authorize] or [AllowAnonymous]. A fallback policy in Program.cs does
    not count: the mapper cannot see it.

  * "a [WireFile] action must answer GET, because the browser fetches it by
    address." / "a [WireFile] action cannot read a body."
    An action that answers with a file is a GET with its inputs in the route
    or the query string. To send a body and get a file back, make two
    actions: one that takes the body and answers with an identifier, and a
    [WireFile] GET that answers with the file for that identifier.

  * "the generated function '..._url' (or '..._bytes', '..._stream',
    '..._range', '..._stream_from') would have the same name as one
    generated for another action of this controller"
    A [WireFile] action named X takes the names x_url, x_bytes and x_stream
    as well (and with CanSeek x_range and x_stream_from), so the same
    controller cannot also have an action named XUrl, XBytes or XStream (or
    XRange, XStreamFrom). Rename one of the two actions.

  * Expecting <name>_bytes to stream. It reads the whole answer into memory
    before it returns; for a very large file use <name>_stream (the body in
    pieces), or hand <name>_url to the browser.

  * Expecting <name>_range on a [WireFile] action without CanSeek. Only
    [WireFile(CanSeek = true)] gets <name>_range and <name>_stream_from, and
    only such an action's file answers ranges (an action without it ignores
    Range and answers the whole file). Its action must return a FileResult
    over bytes, a file on disk or a seekable stream; see FILES WHOSE PARTS
    MAY BE REQUESTED.

  * Leaving private data cacheable. The browser may store a <name>_bytes
    answer (it revalidates it every time, but keeps the copy). A [WireFile]
    action that answers one user's data should answer
    Cache-Control: no-store (Response.Headers.CacheControl = "no-store");
    a public, unchanging file is best answered with an ETag, so a returning
    visitor gets a 304.

  * A catch-all controller ("api/{**path}") or a health probe that answers
    with something other than ApiProblem: mark the controller [WireIgnore].
    (With the Backend package no catch-all controller is needed: unknown /api
    addresses are answered for you.)

  * A required string arrives as null and the frontend reports "The server
    sent an answer this page could not read" (ApiError::Decode).
    [WireRequired] is a promise the backend must keep. Either never send null
    or declare the member [WireOptional].

  * Changing the JSON naming policy, or registering JsonStringEnumConverter
    globally. The mapper cannot see either; the generated code would silently
    disagree with the backend. Put the converter attribute on the enum type.

  * Pointing AssemblyPath at an assembly without its dependencies beside it
    (an obj/ folder, a lone copied dll). Use the build or publish output.

  * Editing a generated file or the extracted crate. Both are rewritten on the
    next build. Change the backend, the type map or a template instead.

  * Putting hand-written Rust in the generated folder. WriteTo refuses the
    whole folder as soon as it finds a file without the generated marker.

  * A hub that needs sign-in served outside the session cookie's path: the
    browser never sends the cookie, and every connection is refused with 401.

  * Wrapping hub handlers in a Dioxus runtime guard of your own. The SignalR
    client already runs every handler, and the session refresh, inside the
    application's runtime; a second wrapper is harmless but pointless.

  * Capturing a hub type or a HubConnection inside one of its own handlers.
    The handler then holds a share of the connection, which never closes.
    Capture a std::rc::Weak instead.

  * Connecting before FakeHub::install in a test. The connection is then made
    to the "offline" stand-in; install the fake first (installing closes and
    forgets an existing connection to that hub).

  * Forgetting signalr::session_ended() / session_started() when the user
    signs out and in: hubs that need sign-in keep trying with a session that
    is gone.

  * Referencing BackendMapper from the backend. It is a build-time library;
    only the build program references it.

  * Expecting decimal to be exact in the frontend. The default is f64; see THE
    decimal CAVEAT.

  * "dx and wasm-bindgen were not found. Add the
    CodeBrix.WebPlatform.FrontendBuilder.<Platform>.ApacheLicenseForever
    package ..." The build program has no host-tools package for the machine
    it was built on. Add the one the message names, and rebuild the build
    program (the package copies the programs beside it).

  * "dx does not start without libgit2 ..." / "dx and the libgit2 library
    disagree on the library version ...". The build program has no copy of
    the CodeBrix.LibGit2 package's native file beside it (restore and build
    it again; do not copy the program without its runtimes/ folder), or its
    FrontendBuilder and host-tools packages are of different releases. Use
    the same version for both.

  * Starting dx by hand and getting "error while loading shared libraries:
    libgit2-...". dx needs libgit2 on its loader path; see DX NEEDS libgit2,
    STARTING dx YOURSELF.

  * Installing Tailwind - the npm package or the standalone program. The
    platform brings the standalone program in the host-tools package's
    Styling dependency and never uses one installed on the machine; nothing
    here uses Node.js.

  * Running cargo or an editor on a fresh clone before MaterializeAsync has
    run once: the frontend does not compile until src/generated,
    platform/codebrix-webplatform, platform/vendor and .cargo/config.toml
    exist (and the Tailwind stylesheet the asset!() names, which Materialize
    also writes, with the packaged Tailwind).

  * "Asset at /assets/generated/tailwind.css doesn't exist" from cargo after
    MaterializeAsync: the result's StylesheetMessage says why it was not
    generated (the packaged Tailwind is not beside the build program, or it
    failed). Reference the machine's host-tools package (it brings the
    Styling package), build the build program, and materialize again.

  * Setting the page title with Dioxus's document::Title: under the
    platform's Content-Security-Policy the browser refuses the script it runs
    and the title never changes. Use codebrix_webplatform::browser::set_title.

  * Typing the request marker or the refresh path into the frontend (or a
    second copy into the backend). Declare them in the backend
    ([assembly: WireRequestMarker], [WireSessionRefresh]); the generated
    configure_platform carries them, and the Backend package's check reads
    the marker back (a check of your own calls
    WireRequestMarkerAttribute.GetValue).

  * "actions or hubs of the backend need sign-in, but no action is marked
    [WireSessionRefresh]" / "... does not declare the value it demands in
    X-Requested-With": a backend with sign-in declares both (see THE
    PLATFORM RULES, SIGN-IN).

  * Calling api::client::configure, signalr::configure and
    signalr::set_negotiate_headers by hand. The generated configure_platform
    makes the one set-up call that does all three from what the backend
    declares.

  * "no matching package named `x` found" (location searched: the directory
    source codebrix-webplatform-crates), or cargo refusing to go online: the
    frontend uses a crate that is not among the platform's while the build
    program uses CrateMode.PlatformCratesOnly. Set CrateMode =
    CrateMode.ApplicationAddsCrates and materialize again. In
    CrateMode.ApplicationAddsCrates it means the crate was added to the
    Cargo.toml after the build program last ran (plain cargo, rust-analyzer):
    run it again - materialize, build or serve; a running serve fetches it by
    itself when Cargo.toml is saved, and its next rebuild uses it.

  * "The frontend '...' asks, through its own crates, for versions of crates
    that the platform or a registered crate bundle provides in other
    versions ...": a conflict in CrateMode.ApplicationAddsCrates. Each line
    names the crate the frontend names, the crates in between, the crate in
    conflict and both versions. Ask for a version the provided one satisfies,
    take a release of the named crate that accepts it, or use releases of the
    platform and its packages that carry the version needed. A provided crate
    is never replaced or duplicated from crates.io. Only a second version a
    frontend build compiles conflicts (for the browser, or a build script's
    or proc macro's on the build machine); one only other platforms need is
    vendored and accepted, so the answer can differ between a Windows and a
    Linux build machine.

  * "The frontend '...' names crates that come from neither crates.io nor a
    path crate of its own": a git dependency or a dependency on another
    registry, in CrateMode.ApplicationAddsCrates. Use a release on
    crates.io, or copy the crate's source into a path crate of the
    application's own.

  * Setting --cfg=web_sys_unstable_apis (in RUSTFLAGS or a cargo
    configuration) to reach a newer browser interface. The platform's web-sys
    already has every declaration that only adds (see THE PLATFORM'S CRATES,
    WEB-SYS: THE RELEASED DECLARATIONS): switch on its cargo feature instead.
    The switch would replace stable forms the platform and its packages rely
    on (MouseEvent's coordinates become f64, for one).

  * Declaring wasm-bindgen bindings of your own for an interface web-sys
    has. Name the web-sys feature; PlatformCrates.ReleasedWebSysFeatures
    lists the features with released declarations.

  * Keeping settings of your own in the frontend's .cargo/config.toml.
    MaterializeAsync owns that file and refuses one it did not write; put
    them in a .cargo/config.toml in a folder above the frontend.

  * Committing frontend/platform/codebrix-webplatform/,
    frontend/platform/vendor/ or frontend/.cargo/. They are build output
    (platform/vendor alone is the size of the platform's crates); they are
    rewritten from the package on every materialize, and each ignores
    itself. Already committed: see GIT: WHAT IS BUILD OUTPUT.

  * Setting tailwind_input or tailwind_output in Dioxus.toml. The platform's
    Tailwind paths are fixed (tailwind.css and assets/generated/tailwind.css
    in the frontend folder): MaterializeAsync, BuildAsync and ServeAsync
    refuse the setting ("... so that setting cannot be used: remove it from
    the file"). Remove it.

  * Naming the generated stylesheet asset!("/assets/tailwind.css"). It is
    asset!("/assets/generated/tailwind.css").

  * Passing wwwroot (or frontend-built) to BuildAsync. Its folder argument
    is the BACKEND PROJECT'S folder ("backend/MyApp.Api"); the library
    appends frontend-built itself.

  * Leaving an old built site, or a stray index.html, in wwwroot/. With the
    default FilePrecedence the built frontend's file still wins, and the
    start-up warning names every clashing address: delete the wwwroot/ copies.

  * Hubs answering 403 forbidden_origin under ServeAsync with a
    [[web.proxy]]: add the dx dev server's origin to AdditionalHubOrigins
    in Development (STEP 3, THE DEV SERVER AND THE BACKEND); never switch
    RequireHubOrigin off for it.

  * Matching ApiError::Network or HubError::NotConnected without `{ .. }`:
    both carry a cause (ApiError::Network { .. }).


  * Pointing FrontendDirectory at a folder that also holds other projects'
    output in src/generated or platform/codebrix-webplatform: both folders
    belong to the build; MaterializeAsync refuses to write over files it did
    not write.

  * The pipeline in the wrong order: UseRouting, MapControllers or the
    authentication BEFORE UsePlatformBackend, or no UseRouting of your own at
    all. Without your own app.UseRouting() after UsePlatformBackend, routing
    runs first and a controller wins over a served file at the same
    address. The order: Build; UseHsts (and whatever must see every answer);
    UsePlatformBackend; UseRouting; rate limiter; authentication;
    authorization; controllers and hubs.

  * "... declares none. Add [assembly: WireRequestMarker(...)]" at start-up:
    the Backend package's X-Requested-With check is on and the backend
    declares no marker. Declare one (even when nothing needs sign-in), set
    BackendAssembly when it is declared on another assembly, or set
    RequireRequestMarker = false.

  * Expecting the platform to send a Content-Security-Policy. It sends the
    one you give (ContentSecurityPolicy) and none by default.

  * A hub mapped outside /api/hubs: the Backend package does not check its
    Origin, and a session cookie scoped to /api never reaches it.

  * A HEAD request to a GET-only API action answers 404: MVC's [HttpGet]
    does not answer HEAD, and the unknown-API answer takes it.

  * Expecting a new frontend build to be served by a running backend. The
    backend reads the manifest once, at start-up: restart it.

  * Editing, committing or deleting codebrix-frontends.toml. It is build
    output: an edited one is refused at start-up (FrontendManifestException),
    and without it the backend serves no frontend application. Build the
    frontend again.

  * Naming an application "app", "api" or "assets", or with capitals
    ("Sales"). "app" is the name of the application that has no name; "api"
    and "assets" are the platform's; capitals are refused, not lowered. Give
    the site-root application no name at all.

  * A default application whose built site has a top-level folder or file
    named like another application (a "sales" folder at the top of the
    site-root application's output while there is an application "sales"):
    BuildAsync refuses it. Rename one of them.

  * Linking to another frontend application with the router's Link. The
    router's navigation is for the application's own routes; moving to
    another application is a full page load: use a plain anchor,
    a { href: "/sales" }.

  * Expecting ServeAsync to split the bundle: it never does. Build with
    BuildAsync to see the pieces.

  * Setting WasmSplit = true and forgetting the wasm-split feature of dioxus
    in the frontend's Cargo.toml (or the other way round): splitting needs
    both, and with nothing marked for splitting the build is one file.

  * One non_snake_case warning per route after switching splitting on: the
    router macro's generated names. Allow the lint in the module that holds
    the Routable enum (CODE SPLITTING).

  * No SuspenseBoundary around the Router (or the layout's Outlet) of a
    split application: a page whose piece is downloading has no loading
    state to show.

  * Referencing a package that brings a crate bundle and not calling its
    registration in the build program before MaterializeAsync: nothing
    registers itself, and cargo reports "no matching package".

  * "WARNING: The Cargo.lock of the frontend '...' names versions of crates
    that the platform's crates and the registered crate bundles no longer
    hold: some-crate x.y.z (the vendor folder holds x.y.w). The offline
    build fails until the file is brought in step. The file has no
    CodeBrix.WebPlatform marker line, so it is the application's own and
    was not changed. Run this command in that folder and commit the changed
    file:
        cargo update --offline -p some-crate"
    A package upgrade moved a crate, and the lock file is the developer's
    (the marker line was removed, or the file was never written by the
    platform). Run exactly that command in that frontend folder (it needs
    the folders MaterializeAsync wrote, so materialize first), or put the
    marker line back as the file's third line and materialize again.
    BuildAsync and ServeAsync refuse to start dx with the same message.
    (cargo's own words for the same thing are "failed to select a version
    for the requirement ... (locked to ...)" and "perhaps a crate was
    updated and forgotten to be re-vendored?".)

  * Moving the marker line of Cargo.lock, or putting other comments above
    cargo's header. cargo deletes a comment at the end of the file and
    rewrites its header above one placed first; only the third line is
    kept. Remove the line to manage the file yourself; never move it.

  * Expecting `dx serve` (ServeAsync) to serve compressed files. It never
    does: only BuildAsync into a backend project folder writes the .br / .gz
    copies (by default for a Release build only), and
    only the platform backend serves them. Look at sizes and
    Content-Encoding on a build served by the backend.

  * Committing frontend-built/ or its .br / .gz files. They are build
    output, like the rest of what the build writes there, and the folder
    ignores itself (see GIT: WHAT IS BUILD OUTPUT).

  * Editing a file in frontend-built/ by hand after a build. Its .br / .gz
    copies still hold the old content, and they are what browsers get.
    Change the frontend and build again (or put your own file in wwwroot/
    and set FilePrecedence = WebRootWins).

  * Linking to x.wasm.br, or expecting it to download. A copy is never
    served under its own name (404); ask for x.wasm and the backend picks
    the copy.

  * "My file download is not compressed" with CompressResponses =
    FileAnswers. FileAnswers compresses the answers of [WireFile] actions,
    and nothing else: an action without the attribute that answers with
    File(...), PhysicalFile(...) or text it writes itself is sent as it is.
    Mark the action [WireFile] (it must answer GET and read no body; the
    frontend gets its <name>_url, <name>_bytes and <name>_stream functions
    with it), or let a proxy compress the download. Read THE RISK first
    either way. (A type that is not in CompressedFileTypes - PNG, ZIP, PDF,
    WOFF2 ... - is never compressed, marked or not, and neither is any
    answer of a [WireFile(CanSeek = true)] action.)

  * Expecting CompressResponses = FileAnswers to compress JSON. It does not,
    on purpose (THE RISK in COMPRESSION), except in a [WireFile] answer;
    FileAnswersAndJson compresses every action's JSON answers. Do not
    add app.UseResponseCompression() of your own on top: it compresses by
    its own rules, without the platform's exclusions (the hubs, the served
    files).

  * "The registered crate bundles cannot be combined with the platform's
    crates ...": two packages (or a package and the platform) bring
    different versions of one crate, or different content for one version.
    Use releases of those packages built against the same platform release,
    or leave one out.

  * "The file sources the backend X declares ([assembly: WireFileSource])
    cannot be used: ..." at start-up, or the same problems from BackendMapper:
    the type named on a line is not a class that implements IFileSource with
    a public constructor without parameters, its constructor throws, or the
    name (given, or made from the type's name) breaks a rule or is used twice.
    Each line of the message says what to do; give the source a Name of its
    own when the one made from the type's name does not fit (FILE SOURCES).

  * "[assembly: WireFileSource]: the type named on the line cannot be read"
    from BackendMapper: the assembly of the source type is not beside the
    backend assembly. Point AssemblyPath at the backend's build output (where
    every assembly it references sits), or name the assembly in
    BackendMapOptions.ReferencePaths.

  * A file source answering 500 server_error with an error in the log that
    says the stream "breaks the IFileSource contract": OpenReadAsync must give
    a readable, SEEKABLE stream of exactly the listed Length (a MemoryStream
    over the bytes, a FileStream). Fix the source, not the backend.

  * Expecting a file source's file to be found by another spelling of its
    name. Names are compared exactly (A.png is not a.png), and the address
    carries each segment URL-encoded: use the generated url(name) / bytes(name)
    rather than building the address by hand.

  * A controller action routed below /api/file-sources while the backend
    declares file sources: BackendMapper reports it. Those addresses are the
    platform's; give the action another route.

  * Switching ServeFileSources off and expecting the generated file-source
    functions to keep working: they call /api/file-sources/<name>/..., which
    then answers 404 unless the backend serves those addresses itself (FILE
    SOURCES, SWITCHING IT OFF).

  * Writing two exactly alike [assembly: WireFileSource] lines: the C#
    compiler keeps one. Two sources from one type need two names.

  * "The routes of ... are not known to the build, and RobotsTxt needs them":
    the route enum of that application lacks `Sitemap` beside `Routable`.
    RobotsTxt needs it in every application of the build.

  * Setting WebPlatformSitemap (or one of its three companions) in the backend's
    project file, or in a build with several applications. They belong into the
    BUILD PROGRAM's project file and are for one application; otherwise use the
    C# options.

  * A BaseUrl with a path ("https://www.example.com/portal/"). It is the address
    of the site alone.

  * Looking for robots.txt, the sitemap or prerendered pages after a debug
    build or under ServeAsync. Release builds only.

  * Dependency injection, IConfiguration or a running backend in the class that
    implements ISitePages. The backend is not started for it: a public
    constructor without parameters, and the class opens its data itself.

  * Returning "https://www.example.com/articles/7" from ListPages: an address
    starts at the site's root ("/articles/7"). Or one with a dot in its last
    segment ("/articles/version-1.2"): the backend answers that as a file's. A
    link inside the application opens such a page all the same, so the 404 shows
    only when the page is reloaded or its address is opened: use an id or a slug
    without dots in the route, also in a site without a sitemap.

  * dioxus::launch(App) in an application with PreRender on: end main with
    codebrix_webplatform::launch(App).

  * Asking the browser while a page is drawn (web_sys::window(), the clock, a
    stored preference) on a prerendered page: await browser::attached() first,
    or use the _if_known helpers. The build then says `panic` or
    `unknown_answer`, or the browser "The page was drawn afresh in place ...".

  * Marking a page pre_render(off) because it does not compile for the build
    machine ("... compiles for the browser, but not for this machine"). The
    marking leaves out the page, not its code: put a module or crate of your own
    that exists for WebAssembly only behind #[cfg(target_arch = "wasm32")], with
    a stand-in.

  * Writing a #[cfg(target_arch = "wasm32")] guard and a stand-in around the
    audio engine, a game's canvas or a plot's canvas of the family's add-ins.
    They compile for the build machine and draw their waiting state there: use
    them directly, and give a canvas its `pending` element.

  * use_signal(read_from_local_storage) on a prerendered page: visitors who have
    changed the setting get the page drawn afresh. Start with the default and set
    the signal after attached().await.

  * Ids from a counter ("pattern-3") in parts of a prerendered page that wait for
    answers of their own: the browser numbers them in another order, and the page
    is drawn afresh. Make the id from the content.

  * An endpoint for a part of a prerendered page that answers 404 when there is
    nothing to show: the page is skipped (not_found). "There is none" is a 200.

  * use_hook(browser::today_if_known) on a prerendered page. A kept value is not
    asked again after the attach: ask in the component's body.

  * Asking "who is signed in" through a public endpoint while the page is drawn:
    the build machine's "nobody" becomes everybody's answer. Await
    browser::attached() first.

  * A style attribute on a prerendered page. The page is skipped
    (inline_style); use a class.

  * "NOT ONE page could be prerendered ... (request_failed)": the backend the
    build starts runs in the Production environment, without development settings
    and user secrets. Pass what it needs in BackendEnvironmentVariables, and
    leave rate limits out of such a start (PlatformBackendStart
    .IsForPreRendering).

  * Expecting 200 for an unknown address, or for every address of a wiki, after
    a release build with RobotsTxt, Sitemap or PreRender on: it is a real 404,
    with the application in the body. A catch-all route that is a real page needs
    TreatCatchAllRouteAsNotFound = false.

  * Publishing after a build without PreRender (a switch for daily work):
    frontend-built/ holds what the last build left, and that build removed the
    documents.

  * Relying on robots.txt to protect a page. It asks crawlers; [Authorize]
    protects.

WHAT THIS PACKAGE DOES NOT DO
=============================

  * It does not run, host or configure the backend. The Backend package
    (the only one with ASP.NET Core code) adds the platform's plumbing to the
    backend's pipeline; HSTS, rate limiting, authentication, authorization,
    CORS, the controllers and the hub mapping are the application's.
  * The Backend package does not build the frontend, and serves only the
    frontend applications the manifest names (or the set given to
    UsePlatformBackend), from frontend-built/, and the files of wwwroot/.
  * A platform application has ONE backend: frontend applications that need
    different backends are separate platform applications.
  * Core and BackendMapper do not build the frontend; FrontendBuilder does,
    by running dx. None of them installs anything: Rust and its WebAssembly
    target are the developer's to install (Tailwind comes in a package), and
    CheckPrerequisitesAsync says what is missing.
  * FrontendBuilder does not deploy: no containers, no database, no hosting.
    Publishing the backend is the application's own step; the Backend
    package carries frontend-built/ into the publish output by itself (see
    THE BUILT FRONTEND FOLDER AND wwwroot/, PUBLISHING).
  * FrontendBuilder does not include dx, wasm-bindgen or Tailwind; they come
    from the host-tools package for the build machine (Tailwind through its
    Styling package).
  * It does not check the licences of the crates an application adds
    (CrateMode.ApplicationAddsCrates), or of the crates a registered crate
    bundle brings, or record them in notices: an application's own code and
    crates are the application's, and a bundle's are its package's.
  * Its SignalR client speaks the JSON hub protocol over WebSockets only: no
    long polling, server-sent events or MessagePack, and it returns no result
    when the server invokes the client and waits for one.
  * It does not map minimal-API endpoints (app.MapGet), Razor Pages, MVC
    views, gRPC or anything but attribute-routed controllers and typed hubs.
  * It does not read run-time configuration: conventional routes, global
    filters, serializer options and policies are invisible to it.
  * It does not draw pages on the server while the site runs, and does not tell
    crawlers from visitors: a prerendered page is made by the build and is the
    same for everyone. Pages created later wait for the next release build.
  * It does not generate code in any language but Rust.
  * It does not use, need or talk to Node.js.


WORKING EXAMPLES ON GITHUB
==========================

Core
    attributes          https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/Mapping
    ApiProblem          https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/Problems
    frontend applications, their names
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/Applications
    crate bundles       https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/Crates
    file sources (the file, the declaration, the registry)
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/FileSources
    the page class's addresses, route tables, prerendered pages
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/Pages
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/Routes
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Core.Tests/PreRendering
    an add-in's file source (its type in an assembly of its own, Core only)
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Tests.FileSourceAddIn

Backend
    a backend that makes the two calls (controllers, a hub, sign-in)
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Backend.Tests.SampleBackend
    serving the frontend applications
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Backend.Tests/Serving
    the checks, headers, error bodies and the pipeline order
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Backend.Tests/Plumbing
    the manifest        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Backend.Tests/Applications
    serving the file sources (the lines, ranges, who may call, switched off)
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/tests/CodeBrix.WebPlatform.Backend.Tests/Serving/FileSourcesTests.cs
    ApiProblems         https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.Backend.Tests/Problems

BackendMapper
    a well-formed backend to read (contract classes, controllers, hubs)
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.BackendMapper.Tests.SampleBackend
    a backend with every kind of problem
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.BackendMapper.Tests.BrokenBackend
    mapping, problems   https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/tests/CodeBrix.WebPlatform.BackendMapper.Tests/BackendMapperTests.cs
    type mapping        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.BackendMapper.Tests/TypeMapping
    generated Rust, templates, WriteTo
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/tests/CodeBrix.WebPlatform.BackendMapper.Tests/Rust/RustClientGeneratorTests.cs

FrontendBuilder
    check, materialize, build, serve, the dx environment
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/PlatformFrontendTests.cs
    several frontend applications, splitting, ServeAsync(name)
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/PlatformFrontendApplicationsTests.cs
    the application options, the built frontend folder, the manifest
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/Applications
    crate bundles and the strict rule
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/Crates/CrateBundleMergeTests.cs
    finding dx and wasm-bindgen
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/Tools
    SharedRustCrate     https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/SharedCrate
    the platform's crates, the crate modes, the cargo configuration
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/Crates

    robots.txt and the sitemap
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests/SiteFiles
    a small whole site with prerendered pages: its backend (a page class, a
    quiet start) and its frontend
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/tests/CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite

The shared Rust crate
    the Sitemap derive on real route enums
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/src/CodeBrix.WebPlatform.FrontendBuilder/Rust/codebrix-webplatform/src/sitemap/tests.rs
    the SignalR client against the fake hub
                        https://github.com/ellisnet/CodeBrix.WebPlatform/blob/main/src/CodeBrix.WebPlatform.FrontendBuilder/Rust/codebrix-webplatform/src/signalr/tests.rs

A whole application built this way (backend, hubs, build program, frontend):
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/samples/WorkSite

One backend with three frontend applications (one at the site root, two
named; one of them split into pieces):
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/samples/ApplicationSplitter

Pictures (the CodeBrix.WebPlatform.WebGpu packages) and sound (the
CodeBrix.WebPlatform.Audio package) on one shared timeline (the `timeline`
module), with a self-test of how they meet:
                        https://github.com/ellisnet/CodeBrix.WebPlatform/tree/main/samples/SoundAndPicture


QUICK REFERENCE CARD
====================

  BACKEND (references Backend, which brings Core)
    builder.Services.AddPlatformBackend(o => o.ContentSecurityPolicy = "...");
    app.UseHsts();                    // (outside Development) BEFORE
    app.UsePlatformBackend();         // serves the applications in
                                      // frontend-built/ (its manifest) and
                                      // wwwroot/, error bodies, checks,
                                      // security headers, the offline file
    app.UseRouting(); ...auth...; app.MapControllers(); app.MapHub<..>(..);
    return new ApiProblemResult(ApiProblems.NotFound());   // in an action
    await ApiProblemWriter.WriteAsync(context, problem);   // in middleware
    PlatformBackendOptions: every piece on by default; switch one off
    o.ServePrecompressedFiles (true)  a built file's .br / .gz copy to a
                                      browser that accepts it
    o.CompressResponses = ResponseCompression.FileAnswers   // default None;
                                      // [WireFile] answers only; read
                                      // COMPRESSION (THE RISK) first
    o.FilePrecedence                  BuiltFrontendWins (default) |
                                      WebRootWins, for an address in both
                                      folders
    o.HashedFileCacheControl / o.UnhashedFileCacheControl
                                      "public, max-age=31536000, immutable"
                                      (dx-hashed names) / "no-cache"
    o.StaticFileContentTypes[".toml"] = "application/toml";   // else 404
    o.TreatCatchAllRouteAsNotFound    true: 404 where only /:..segments fits
    if (!PlatformBackendStart.IsForPreRendering) { ... }   // migrations,
                                      // workers, rate limits: not while the
                                      // build prerenders pages
    public sealed class SitePages : ISitePages   // the pages of dynamic routes,
    { public IEnumerable<SitePage> ListPages() => ...; }   // for the sitemap
                                      // and for prerendering
    o.CompressedFileTypes             [WireFile] types compressed
    o.AdditionalHubOrigins.Add("http://localhost:8080");  // dx serve, in
                                      // Development only
    wwwroot/app-offline.html          offline while it is there: 503 (API:
                                      code "offline"), no restart
    [WireRequired] / [WireOptional]   on contract classes, client interfaces,
                                      members; nearest wins
    [WireRequired] on a `T?` member   the frontend always sends it
    [WireType("T", Import=, With=)]   one value's Rust type
    [WireFile]                        GET action that answers with a file:
                                      <name>_url (address) + <name>_bytes
                                      (the bytes, Vec<u8>) + <name>_stream
                                      (the body in pieces, ByteStream)
    [WireFile(CanSeek = true)]        ... and its parts may be requested:
                                      ranges answered (never compressed),
                                      + <name>_range(.., ByteRange) ->
                                      FilePart + <name>_stream_from(.., u64)
    [WireIgnore]                      leave out of the generated code
    [assembly: WireFileSource(typeof(MyArt), FileSourceAccess.AllowAnonymous)]
                                      a file source (a type in any assembly
                                      the backend references): served below
                                      /api/file-sources/<name> (list, files,
                                      ETags, ranges; with CompressResponses
                                      on, whole files of compressible types
                                      and the list are compressed as
                                      [WireFile] answers are, ranges never);
                                      Name = "..", Policy = ".." on the line
    o.ServeFileSources = false / o.ExcludedFileSources.Add("my-art")
                                      not served; FileSourceRegistry service
    [WireHub("/api/hubs/x")]          a hub's path; map it with
                                      WireHubAttribute.GetPath(typeof(XHub))
    ApiProblem / ApiProblemCodes      every error body; 401 "not signed in"
                                      is empty
    each action: [HttpX] + route, [Authorize]|[AllowAnonymous],
                 [ProducesResponseType(typeof(T), 200)] | (204) | ActionResult<T>
    each hub:    Hub<TClient>, [WireHub], [Authorize]|[AllowAnonymous]
    [assembly: WireRequestMarker("MyApp")]  the X-Requested-With value
                  (the Backend package's check reads it; needed with the
                  check on, sign-in or not)
    with sign-in: ONE [WireSessionRefresh] action: POST, [AllowAnonymous],
                  takes nothing
    hubs below /api/hubs (Origin-checked; the /api session cookie reaches
                  them)

  BUILD PROGRAM (references FrontendBuilder + the machine's host-tools package)
    var frontend = new PlatformFrontend(new PlatformFrontendOptions {
        FrontendDirectory = "frontend", BackendProjectPath = "backend/X.csproj" });
    (await frontend.CheckPrerequisitesAsync()).IsReady / .Items / .Problems
    await frontend.MaterializeAsync();   // src/generated, platform/ (crate +
                                         // crates), .cargo/config.toml, and a
                                         // missing Tailwind stylesheet
                                         // (assets/generated/tailwind.css)
    result.Stylesheet / .StylesheetMessage   // Generated, AlreadyPresent, ...
    options.GenerateMissingStylesheet = false;
    options.CrateMode = CrateMode.ApplicationAddsCrates;   // own crates from
                                         // crates.io BESIDE the platform's and
                                         // the bundles'; a conflict is refused
                                         // with an explanation
    await frontend.BuildAsync(FrontendConfiguration.Release,
        "backend/MyApp.Api");            // every application, into the
                                         // project's frontend-built/, + the
                                         // manifest
    await frontend.BuildAsync("sales", FrontendConfiguration.Release,
        "backend/MyApp.Api");            // that application alone
    build output ignores itself in git: no ignore rules (GIT)
    await frontend.ServeAsync();         // dx serve, hot reload (never split)
    several applications: options.Applications.Add(new
        FrontendApplicationOptions { Name = "sales", FrontendDirectory =
        "frontends/sales", WasmSplit = true });   // no Name: the site root
    names: a-z 0-9 -, letter first, no "app"/"api"/"assets", <= 40
    await frontend.ServeAsync("sales");  // one application by name
    options.RobotsTxt = true; options.Sitemap = true;      // release builds;
    options.BaseUrl = "https://www.example.com/";          // the site alone
    options.PreRender = true;            // or per application (Sitemap too)
    result.SiteFiles / .PreRendering.SkippedPages
    frontend-built/[<name>/]_codebrix-prerendered/pages.txt   the prerendered
                                         // pages: PreRenderedPages.ReadList
    splitting: dioxus feature "wasm-split" + WasmSplit = true;
               SuspenseBoundary around the Router; always wasm-opt
    crate bundles: the package's Register call BEFORE MaterializeAsync;
               result.CrateBundles; strict rule: one version per crate
    PlatformCrates.ReadNotices()          // serve after the app's notices,
    frontend.WriteBuiltFile(backend, "THIRD-PARTY-NOTICES.txt", text,
        configuration);                   // into frontend-built/, with copies;
                                          // again after every build
    catch (FrontendBuildException e)  ->  e.Message says what to do
    options.Types.Map<decimal>(new RustType("Money") { Import = "..." });
    options.ClientOptions = new RustClientOptions { MaxSeparateQueryArguments = 3 };
    Shrink: null = Release shrunk, Debug not; true = Debug too; false =
            Release not shrunk (dx skips wasm-opt)
    CompressOutput: null (default) = .br + .gz beside the built files in
            frontend-built/ for Release, none for Debug (BuildAsync only);
            set = that value for both; CompressibleExtensions = which files;
            result.Compression says what was written and how long it took
    dx needs libgit2 to start: the library supplies it (Libgit2Directory)
    lower level: BackendMapper.Map, RustClientGenerator.Generate/WriteTo,
                 SharedRustCrate.ExtractTo

  FRONTEND (Rust)
    Cargo.toml: codebrix-webplatform = { path = "platform/codebrix-webplatform" }
    Cargo.lock: the application's own; commit it. The marker line (3rd
                line) lets MaterializeAsync keep moved crates in step; no
                marker: never touched, the stale entries are reported with
                the `cargo update --offline -p ...` command
    after MaterializeAsync: cargo check / test / build, offline by default
    fn main() { codebrix_webplatform::launch(App); }
                                    // dioxus::launch in the browser; an
                                    // application that is prerendered needs it
    #[derive(Clone, Debug, PartialEq, Routable, Sitemap)]     // route enum
    #[sitemap(signed_in("/app"))]  #[pre_render(off("/lab"))]     on the enum
    #[sitemap(include | leave_out | disallow)]  #[pre_render(off)]   on a route
    mod generated;
    use_hook(|| generated::configure_platform(on_refreshed, on_ended));
                                    // the ONE set-up call, first render
                                    // (codebrix_webplatform::configure inside)
    browser::set_title(..)          // never document::Title (CSP)
    browser::set_document_classes(html, body)
    browser::local_hour() / local_time(instant) / today() / navigate(path)
    on a page that may be prerendered: today_if_known(), local_hour_if_known(),
        and attached().await (or attaching()) before asking the browser yourself
    signalr::session_ended() / session_started()   on sign-out / sign-in
    generated::api::<controller>::<action>(..).await -> ApiResult<T>
    generated::api::<controller>::<file>_bytes(..).await -> ApiResult<Vec<u8>>
                                    // a [WireFile] action; <file>_url(..) is
                                    // its address, <file>_stream(..) its body
                                    // in pieces; with CanSeek <file>_range(..,
                                    // range) and <file>_stream_from(.., offset)
    generated::hubs::<Hub>::use_hub() / connect() / on_<message>() /
        use_<message>() / <method>(..).await / <stream>(..).next().await
    generated::file_sources::<source>::bytes(name) / stream(name) /
        range(name, range) / stream_from(name, offset) / url(name) / list()
                                    // a declared file source, by file name
    signalr::use_subscription(|| hub.on_x(..))   handlers may write signals
    tests: signalr::testing::{FakeHub, settle, advance, block_on}
    ApiError::message() and HubError::message() are always fit to show;
    cause() is for the developer's log; err.is_offline() during maintenance
    api::client::refresh_session() -> RefreshOutcome (Refreshed | Refused |
        Failed(err)): only Refused ends the session
    a ranged request answered with the whole file: err.is_range_not_supported()
    a range past the end of the file (416): err.is_range_not_satisfiable()
    web-sys: released declarations (rumble, wake lock, ...) by their cargo
             feature, never --cfg=web_sys_unstable_apis
    roxmltree: XML reading (no writing), in the platform's crates
    flate2: DEFLATE / zlib / gzip, both ways, pure Rust, in the platform's crates
    timeline::{clock_provider, audio_provider}() -> Option<Rc<dyn ..>>
                                    // the shared timeline; None unless an
                                    // audio package registered itself

================================================================================
END OF AGENT-README
================================================================================
