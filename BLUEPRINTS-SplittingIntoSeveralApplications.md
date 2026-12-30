# CodeBrix.WebPlatform Blueprints: Splitting into several applications

These recipes cover cutting one site into several frontend applications behind
one backend, so that each visitor downloads only the application they use.
They start with the decision - what a split into applications saves and what
it costs, how independent each application's crate should be, and which heavy
add-in crates each one compiles in - and then follow the ApplicationSplitter
sample through the doing: listing the applications once in the build program,
a backend that serves every one of them from the manifest the build writes
without naming any, the base path the build program hands each application,
the favicon address a named application writes by hand, building all of them
or only one, one generated client written into every application and one
vendor folder of crates they all build from.

The later recipes cover what lies between the applications: a landing page at
the root that opens the others, links that know whether an address belongs to
the current application's router or to another application, one copy of the
fonts every application points at, a local path crate for the code several
frontends share - with dependencies held to what every application already
has, a timer handed in instead of a platform crate named, and the same frame
around every application's pages - and a test that keeps the engine packages
out of the backend.

Reach for this file when one frontend has grown to serve visitors who want
different things, when you are adding a second or third application to a
backend, or when applications that already exist should share code without
sharing a download. Cutting ONE application into lazily loaded pieces is the
subject of BLUEPRINTS-CodeSplittingAndLazyLoading.md. Blocks introduced by
`// Pattern` show a technique no application in this repository demonstrates;
they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Weigh what a split saves against what it costs](#weigh-what-a-split-saves-against-what-it-costs)
- [Keep each frontend application a crate of its own](#keep-each-frontend-application-a-crate-of-its-own)
- [Decide which heavy add-in crates each application compiles in](#decide-which-heavy-add-in-crates-each-application-compiles-in)
- [Name several frontend applications in one build program](#name-several-frontend-applications-in-one-build-program)
- [Serve every frontend application from a backend that names none of them](#serve-every-frontend-application-from-a-backend-that-names-none-of-them)
- [Let the build program give each application its base path](#let-the-build-program-give-each-application-its-base-path)
- [Link the favicon below the application's own address in index.html](#link-the-favicon-below-the-applications-own-address-in-indexhtml)
- [Build all frontend applications, or only one, from the same command](#build-all-frontend-applications-or-only-one-from-the-same-command)
- [Write the same generated client into every frontend application](#write-the-same-generated-client-into-every-frontend-application)
- [Share one vendor folder of crates between all frontend applications](#share-one-vendor-folder-of-crates-between-all-frontend-applications)
- [Give the root application a landing page that opens the others](#give-the-root-application-a-landing-page-that-opens-the-others)
- [Name the other applications' addresses once and route links by their prefix](#name-the-other-applications-addresses-once-and-route-links-by-their-prefix)
- [Serve one copy of the fonts for every application](#serve-one-copy-of-the-fonts-for-every-application)
- [Keep the code several frontends share in a local path crate](#keep-the-code-several-frontends-share-in-a-local-path-crate)
- [Keep the shared crate's dependencies to what every application already has](#keep-the-shared-crates-dependencies-to-what-every-application-already-has)
- [Hand the platform's timer into a shared component instead of naming the platform crate](#hand-the-platforms-timer-into-a-shared-component-instead-of-naming-the-platform-crate)
- [Frame every application's pages with the shared bar, loading mark and footer](#frame-every-applications-pages-with-the-shared-bar-loading-mark-and-footer)
- [Keep the engine packages out of the backend with a test](#keep-the-engine-packages-out-of-the-backend-with-a-test)

## Related blueprints

- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - cutting one application into a main file and pieces downloaded on first use; the other tool for a smaller first download
- [BLUEPRINTS-LazyLoadingStatesAndPreloading.md](BLUEPRINTS-LazyLoadingStatesAndPreloading.md) - what a visitor sees while a piece downloads, and downloading pieces ahead of need
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program, the materialized crates and the folder layout these applications sit in
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - the size report, compression and download budgets that show what each application weighs
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - routes inside an application and plain anchors between applications
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - one theme file imported into every application's Tailwind input
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - multi-application topics no sample shows yet

---

## Deciding how to split the site

### Weigh what a split saves against what it costs

**When you want this.** Before cutting an application in two, you want to
know what the visitor gains and what you give up, and how it compares with
code splitting inside one application.

**The shape.** Two tools, decided separately per application: SEVERAL
APPLICATIONS (separate crates, separate WebAssembly, one backend) and CODE
SPLITTING (one application cut by dx into a main file and pieces downloaded
on first use). ApplicationSplitter uses both: three applications, and only
sales is split. The site states the trade on its own landing page.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/src/pages/home.rs
                    p { class: "mt-6 max-w-2xl text-lg text-pretty text-slate-700",
                        "This site is three separate Dioxus applications served by one .NET backend: this landing page at the root, a sales application at /sales and an admin console at /admin. The sales application is built with WebAssembly bundle splitting, so your browser downloads each of its pages only when you first open it."
                    }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/src/pages/home.rs
            p { class: "mt-3 max-w-2xl text-slate-700", "Each is its own codebase with its own look; moving between them is a full page load." }
```

**What a split into applications saves** (from the AGENT-README):
- Each application's WebAssembly holds only its own crate's code and the
  crates its Cargo.toml names; a visitor to one never downloads another's.
- Each application's stylesheet holds only the classes its own source uses:
  Tailwind looks for class names in the files of that frontend's folder.
- Each application is built, cached and replaced on its own: a build of one
  replaces only its part of `frontend-built/`, and its hashed files keep their
  names while it is unchanged (see "Let the browser keep every piece and
  revalidate only index.html" in BLUEPRINTS-DeploymentAndSize.md).
- No experimental tool is involved: dx itself calls `--wasm-split`
  experimental; separate applications are ordinary builds.

**What it costs:**
- Moving between applications is a FULL PAGE LOAD. Each application starts
  from nothing: its WebAssembly, its set-up call, its own requests. What one
  application held in memory is gone in the other. What they do share is the
  API (/api) and the session cookie: a sign-in in one application is sent by
  the others too (see "Carry sign-in across applications with a cookie the
  API path receives" in BLUEPRINTS-SecurityAndAuth.md).
- Code both applications use is compiled into BOTH (the platform's crate, the
  generated client, the shared crates, dioxus). In a split application such
  code goes once into a shared chunk instead.
- One more crate to keep: its own Cargo.toml, committed Cargo.lock,
  Dioxus.toml, index.html, tailwind.css and `src/`.
- Shared code of your own needs a local path crate (see "Keep the code
  several frontends share in a local path crate").

**Choosing.** Cut into applications where the visitors and the add-in
crates differ and a full page load between them is natural; use code
splitting inside an application whose pages are many or heavy but share one
shell and move with the router (the AGENT-README's PERFORMANCE TIPS advise
splitting the application whose pages are many or heavy). They combine: a
split application is one of several.

**Watch for.**
- Code splitting never happens under `serve` and always runs wasm-opt; a
  separate application has neither special case.
- Measure both before deciding: see "Measure each application's size before
  and after a split" in BLUEPRINTS-DeploymentAndSize.md.

**See also.** AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS (EVERYTHING IS
SHARED), CODE SPLITTING, PERFORMANCE TIPS; "Switch bundle splitting on for one
frontend application" in BLUEPRINTS-CodeSplittingAndLazyLoading.md.

### Keep each frontend application a crate of its own

**When you want this.** You are deciding how independent the applications of
one site should be. Here each application has its own look, its own icons and
its own components, and shares nothing but the backend, the generated client
and the platform's crates.

**The shape.** Each frontend folder is a separate Rust crate with its own
package name, Cargo.toml, committed Cargo.lock, Dioxus.toml and `src/`. The
crates name the same platform dependencies; the repetition between them (a
`PageTitle`, an `Icon`, a clock pill in each) is intended. Only the
application that is split switches the `wasm-split` feature of dioxus on.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/Cargo.toml
[dependencies]
# The platform's shared crate (the one set-up call, REST transport, SignalR client), written
# into `platform/` by the build program; the generated client code (src/generated) uses it.
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset"] }
serde = { version = "1", features = ["derive"] }
serde_json = "1"
web-sys = { version = "0.3", features = ["Document", "Element", "HtmlElement", "Location", "Window"] }
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/components/mod.rs
//! The admin application's own building blocks: icons, the dark look (buttons, fields, panels,
//! badges, a switch, loading and error states) and the server clock. Nothing here comes from
//! the platform; the other applications of the sample have their own.
```

**Watch for.**
- The dioxus version and features follow the platform's crates; the
  application's own project files are the source of truth (`"..."` above
  stands for the version).
- When applications DO share code of their own (a palette, components), a
  local path crate beside them that each names in its Cargo.toml keeps one
  copy (see "Keep the code several frontends share in a local path crate").
- Each crate names only the web-sys features ITS code uses (sales adds
  `Performance` for its timing; home and admin do not).

**See also.** AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS and SHARING RUST
CODE BETWEEN FRONTENDS.

### Decide which heavy add-in crates each application compiles in

**When you want this.** A site has several frontend applications and only some
of them draw with an engine: a 3D scene library in one, a 2D animation library
in another, a little of both on the content site. Every crate a frontend names
can end up in a download, so each application should name only the add-in
crates it really draws with - and the one that only sometimes draws should
keep them behind a lazily loaded piece.

**The shape.** Each frontend crate's Cargo.toml is the list of what that
application may compile in, with a comment on each heavy dependency saying
where it is used. The build program registers every crate bundle any
application needs (registering is global and costs nothing for an application
that does not name a crate), keeps `CrateMode.PlatformCratesOnly` so no crate
beyond the vendored set can appear, and names the applications. The decision
in practice:

- the scene application names the WebGpu crate and the graphics crate only;
- the animation application names the WebGpu crate and the animation crate only;
- the content site names all three, and its Cargo.toml says they are used ONLY
  by one lazily loaded piece, so its main file, route pieces and shared chunk
  carry none of them;
- the shared path crate names only what every application already has.

**Code.**

```toml
# Pattern
# frontends/park/Cargo.toml - the scene application
[dependencies]
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
example-shared = { path = "../shared" }
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset", "wasm-split"] }
# The WebGPU context, the canvas host and the maths (re-exports wgpu and glam).
codebrix-webgpu = "..."
# The graphics library: used only by the scene piece (src/scene.rs).
codebrix-webgpu-graphics = "..."
# (No animation crate: this application draws no 2D animation.)
```

```toml
# Pattern
# frontends/site/Cargo.toml - the content site
[dependencies]
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
example-shared = { path = "../shared" }
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset", "wasm-split"] }
# Used ONLY by the one lazily loaded piece in src/lazy/: the main file, the route
# pieces and the shared chunk carry no wgpu.
codebrix-webgpu = "..."
codebrix-webgpu-graphics = "..."
codebrix-webgpu-animation = "..."
```

```csharp
// Pattern
// The bundles every application needs, registered before anything is materialized.
GraphicsCrates.Register();
AnimationCrates.Register();

var options = new PlatformFrontendOptions
{
    BackendProjectPath = BackendProject(root),
    CrateMode = CrateMode.PlatformCratesOnly,   // nothing beyond the vendored set
    Output = output,
};
options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Path.Combine(root, "frontends", "site"), WasmSplit = true });
options.Applications.Add(new FrontendApplicationOptions { Name = "park", FrontendDirectory = Path.Combine(root, "frontends", "park"), WasmSplit = true });
options.Applications.Add(new FrontendApplicationOptions { Name = "studio", FrontendDirectory = Path.Combine(root, "frontends", "studio"), WasmSplit = true });
```

**Watch for.**
- The project file is the source of truth for the versions; the `"..."` above
  stands for them.
- Naming a crate in Cargo.toml does not by itself put its code in the main
  file: only code the main file reaches is linked there. The comment is the
  promise; the size table and the budget tests are how it is kept.
- With `CrateMode.PlatformCratesOnly` a crate that is not in the vendor folder
  is cargo's "no matching package", so an application cannot quietly grow a
  dependency nobody decided on.

**See also.** AGENT-README.txt, CRATE BUNDLES; "Keep every WebGPU crate in one
lazily loaded piece" and "Put the whole GPU player behind one lazy loader"
in BLUEPRINTS-CodeSplittingAndLazyLoading.md; "Hold each application's
downloads to budgets in a test" in BLUEPRINTS-DeploymentAndSize.md; "Keep the
engine packages out of the backend with a test".

## Listing the applications and serving them

### Name several frontend applications in one build program

**Also seen in.** CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/build/GraphicsDemo.BuildFrontend/Program.cs (two named frontends behind one backend)

**When you want this.** One backend should host more than one Dioxus
application - a public landing site, a working application and an
administration console, say - each with its own pages, look and download.
Listing them in the build program gives you one build, one set of generated
client code and one place where the application names are written.

**The shape.** The build program fills `PlatformFrontendOptions.Applications`
with one `FrontendApplicationOptions` per frontend crate folder, first one
first. The entry without a `Name` is the default application, served at the
site root (its internal name is "app"); the others are served below their
names. `FrontendDirectory` and `ApplicationName` on the options themselves
stay unset when `Applications` is used. Everything else in the options
(backend project, crate mode, output) is shared by all of them, and
`WasmSplit` is decided per application.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
    /// <summary>
    /// The sample's frontend applications. The first has no name, so it is served at the site
    /// root; "sales" and "admin" are served below their names. "sales" is built with bundle
    /// splitting and "admin" is not. Every application's Cargo.toml declares the <c>devtools</c>
    /// feature, which <c>serve</c> switches on for hot reload.
    /// </summary>
    /// <param name="root">The sample's folder.</param>
    /// <param name="output">Where progress is written.</param>
    /// <returns>The options for the platform's FrontendBuilder.</returns>
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output)
    {
        var options = new PlatformFrontendOptions
        {
            BackendProjectPath = BackendProject(root),
            CrateMode = CrateMode.PlatformCratesOnly,
            ServeFeatures = { "devtools" },
            Output = output,
        };
        options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Path.Combine(root, "frontends", "home") });
        options.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = Path.Combine(root, "frontends", "sales"), WasmSplit = true });
        options.Applications.Add(new FrontendApplicationOptions { Name = "admin", FrontendDirectory = Path.Combine(root, "frontends", "admin"), WasmSplit = false });
        return options;
    }
```

The folders on disk are one Dioxus crate each, side by side: `frontends/home`,
`frontends/sales` and `frontends/admin`, each with its own Cargo.toml, committed
Cargo.lock, Dioxus.toml, index.html, tailwind.css and `src/`.

**Watch for.**
- A name is lowercase letters, digits and hyphens, starts with a letter, does
  not end with a hyphen and is at most
  `FrontendApplication.MaximumNameLength` characters; "api" and "assets" are
  the platform's, and no application may be named "app". Capitals are refused,
  not lowered: the name is the address and the folder exactly.
- At most one application has no name. When every application has a name,
  "/" answers only a page of your own in `wwwroot/`, else 404.
- No two applications may share a frontend folder; the `PlatformFrontend`
  constructor throws `ArgumentException` saying which rule was broken.
- The names exist in ONE place, the build program. The backend names no
  application and Dioxus.toml carries no base path (see the next recipes).
- `ServeFeatures = { "devtools" }` is shared by every application too: `serve`
  builds each with its Cargo.toml's `devtools` feature (hot reload); `build`
  and `run` never enable it.

**See also.** AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS and
FRONTENDBUILDER API REFERENCE: BUILDING A FRONTEND; "Serve every frontend
application from a backend that names none of them".

### Serve every frontend application from a backend that names none of them

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite and SoundAndPicture (one application at the root, same two calls)

**When you want this.** You have several frontend applications and want the
backend to serve each at its address - the root one at `/`, a named one at
`/sales` and every deep link below it - without keeping a second list of
names in the backend that can drift from the build program's.

**The shape.** The frontend build writes every built application into the
backend project's `frontend-built/` folder (the root application at the top,
each named one in a sub-folder of its name) and a manifest,
`codebrix-frontends.toml`, beside them. `app.UsePlatformBackend()` reads that
manifest once at start-up and serves what it names: files as files, and every
other address below an application falls back to that application's
`index.html`. Nothing below `/api` ever falls back. The backend's own routing,
controllers and hubs come after the call.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs
        var app = builder.Build();

        // Second call: the security headers, the request-marker and hub-origin checks, and the
        // frontend applications. It reads the manifest the frontend build wrote into
        // frontend-built/ (in the project folder, the content root) and serves what was built:
        // the application without a name at the site root, "sales" below /sales and "admin"
        // below /admin. This backend lists no application anywhere.
        app.UsePlatformBackend();

        app.UseRouting();
        app.MapControllers();
```

The build program hands `BuildAsync` the backend project's folder; the
library appends `frontend-built` itself:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        await frontend.MaterializeAsync(cancellationToken);
        var backendDirectory = Path.GetDirectoryName(BackendProject(root));
        var built = name == null
            ? await frontend.BuildAsync(configuration, backendDirectory, cancellationToken)
            : await frontend.BuildAsync(name, configuration, backendDirectory, cancellationToken);
```

**Watch for.**
- Restart the backend after a new frontend build: it reads the manifest once,
  when it starts.
- The manifest, the built folder's `.gitignore` and a `.br`/`.gz` copy asked for
  by its own name answer 404; an unknown `/api` address answers 404 with the
  platform's problem body.
- `frontend-built/` is build output, the build's alone: a full build leaves
  exactly the built applications in it. The backend's own hand-written files
  go in `wwwroot/`, which the sample does not have at all because it has no
  files of its own to serve.
- A published backend carries `frontend-built/` (without its `.gitignore`) into
  the published folder; start it with that folder as the current directory
  (its content root).

**See also.** AGENT-README.txt, BACKEND: HOW THE FRONTEND APPLICATIONS ARE
SERVED and THE BUILT FRONTEND FOLDER AND wwwroot/; "Switch off static web
assets in the backend project" in BLUEPRINTS-ProjectLayoutAndBuild.md.

### Let the build program give each application its base path

**When you want this.** A named application must know it lives below
`/sales`: the router must strip the prefix and the asset addresses must carry
it. You want the name written once, so moving an application to another
address is a one-line change in the build program.

**The shape.** The build program passes each named application's name to dx
as `--base-path <name>` when it builds or serves it. Dioxus.toml therefore
sets only the dx application name and the page title (which fills
`{app_title}` in index.html) - never a base path. The routes inside the
application are written from its own root.

**Code.**

```toml
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/Dioxus.toml
# Settings for `dx` (the Dioxus build tool). Only the page title is set here (it fills
# `{app_title}` in index.html). The application's base path is NOT set here: the build program
# gives dx the application's name, so the name is written in one place only.
[application]
name = "splitter-admin"

[web.app]
title = "Admin"
```

Inside the application, `#[route("/")]` is `https://host/admin/`:

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/routes.rs
/// The pages, in the order of the navigation.
#[derive(Clone, Debug, PartialEq, Routable)]
#[rustfmt::skip]
pub enum Route {
    #[layout(AdminShell)]
        #[route("/")]
        Users {},
        #[route("/audit")]
        Audit {},
        #[route("/system")]
        System {},
        #[route("/settings")]
        Settings {},
        #[route("/:..segments")]
        NotFound { segments: UnknownPath },
}
```

**Watch for.**
- `index.html` is not rewritten for the base path: a hand-written address in
  it must carry the name itself (see "Link the favicon below the application's
  own address in index.html").
- A catch-all route inside a named application sees the segments AFTER the
  name; the not-found page puts the prefix back when it shows the address
  (`"/admin{segments.display()}"` in `frontends/admin/src/pages/not_found.rs`).

**See also.** AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS (a named
application) and `PlatformFrontend.GetDxBuildArguments`.

### Link the favicon below the application's own address in index.html

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs, SoundAndPicture/frontend/src/main.rs (the same unhashed favicon asset at the root)

**When you want this.** The browser asks for the site icon before the
WebAssembly has started, so `index.html` names it at a fixed address. In a
named application that address starts with the application's name.

**The shape.** The Rust side declares the icon as an asset WITHOUT a hash
suffix, so dx copies it to a fixed path below the application's own
`assets/`; `index.html` links that same path by hand. The root application's
link has no prefix; a named one's starts with its name.

**Code.**

```html
<!-- From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/index.html -->
<!DOCTYPE html>
<html lang="en" class="scheme-light bg-gray-50">
    <head>
        <title>{app_title}</title>
        <meta content="text/html;charset=utf-8" http-equiv="Content-Type">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta charset="UTF-8">
        <!-- The address starts with this application's name, as the build program gives it to dx. -->
        <link rel="icon" type="image/x-icon" href="/sales/assets/favicon.ico">
    </head>
    <body class="min-h-dvh bg-gray-50 font-sans text-gray-900 antialiased">
        <div id="main"></div>
    </body>
</html>
```

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/main.rs
/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// The site icon (the CodeBrix icon as an .ico file). Served without a hash suffix, at the fixed
/// path `index.html` also links, so the browser finds it before the application has started.
const FAVICON: Asset = asset!("/assets/favicon.ico", AssetOptions::builder().with_hash_suffix(false));
```

The root application's index.html links `href="/assets/favicon.ico"`
(`frontends/home/index.html`), and admin's links `/admin/assets/favicon.ico`.

**Watch for.**
- If the application is renamed in the build program, this one hand-written
  address must follow it.

## Building them together

### Build all frontend applications, or only one, from the same command

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs (one application)

**When you want this.** A full build of three applications takes a while;
while you work on one, you want to rebuild only that one and leave the
others' built output where it is.

**The shape.** `PlatformFrontend.BuildAsync(configuration, backendDirectory,
token)` builds every application; `BuildAsync(name, configuration,
backendDirectory, token)` builds one ("app", null or "" for the root
application) and replaces only its part of `frontend-built/`. The result's
`Applications` holds one result per application built, each with its name,
the folder it went to, how many files were copied and whether it was split.
The build program reads the optional name from its command line.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
    private static async Task BuildAsync(PlatformFrontend frontend, string root, string name, FrontendConfiguration configuration, CancellationToken cancellationToken)
    {
        await frontend.MaterializeAsync(cancellationToken);
        var backendDirectory = Path.GetDirectoryName(BackendProject(root));
        var built = name == null
            ? await frontend.BuildAsync(configuration, backendDirectory, cancellationToken)
            : await frontend.BuildAsync(name, configuration, backendDirectory, cancellationToken);
        // After EVERY build: a full build (and one of the root application) removes the files it
        // did not write itself. WriteBuiltFile gives it compressed copies, as the build gives its own.
        frontend.WriteBuiltFile(backendDirectory, "THIRD-PARTY-NOTICES.txt", PlatformCrates.ReadNotices(), configuration, cancellationToken);
        foreach (var application in built.Applications)
        {
            Console.WriteLine($"  {application.ApplicationName,-6} {application.BuiltFileCount,3} files in {application.BuiltApplicationDirectory}"
                + (application.WasmSplit ? " (bundle splitting)" : string.Empty));
        }
    }

    /// <summary>The application name after the command, if there is one (options start with '-').</summary>
    private static string Name(string[] args) => args.Skip(1).FirstOrDefault(a => !a.StartsWith('-'));
```

Invoked as `dotnet run --project build/ApplicationSplitter.BuildFrontend --
build [name] [--debug]`, with `app` naming the root application.

**Watch for.**
- `MaterializeAsync` comes first: neither `BuildAsync` nor `ServeAsync` runs it
  by itself.
- Building one application writes the manifest for ALL registered
  applications; another application's missing output is not an error at
  build time (the backend reports what it finds).
- A file the build program writes into `frontend-built/` itself (the notices)
  is removed by a full build and by a build of the root application: write it
  after every build (see "Serve the platform's notices beside the built
  sites" in BLUEPRINTS-DeploymentAndSize.md).

**See also.** AGENT-README.txt, FRONTENDBUILDER API REFERENCE, STEP 3
(BUILDING ONE APPLICATION, FrontendBuildResult).

### Write the same generated client into every frontend application

**When you want this.** Every application of the site calls the same backend:
each needs the generated REST functions, hub types and models, and each must
set the platform's clients up before its first request.

**The shape.** `MaterializeAsync` builds the backend and writes the client
code generated from it into `src/generated/` of EVERY frontend - the same code
in each. An application that does not call an endpoint simply leaves its
function unused (the generated module allows dead code). Each application
makes the one set-up call, `generated::configure_platform`, in its root
component's first render.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/main.rs
#[component]
fn App() -> Element {
    // The platform's REST and SignalR clients, set up for this backend, on the first render.
    use_hook(generated::configure_platform);
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        Router::<Route> {}
    }
}
```

What the generator writes for this backend (generated code, shown so you
know what the call does; never edit it):

```rust
// Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/generated/mod.rs
// @generated by CodeBrix.WebPlatform.BackendMapper from ApplicationSplitter.Api. Do not edit: this file is rewritten on every build.
//
// The client code for the backend's REST endpoints, SignalR hubs and file sources, and what the
// backend declares about itself (its request marker and where an expired session is renewed). Not
// every application calls every endpoint, so unused items here are expected and are not reported.
#![allow(dead_code, unused_imports)]

pub mod models;
pub mod api;
pub mod hubs;
// ...
/// The value the backend demands in `X-Requested-With` on every request that changes state
/// (its `[assembly: WireRequestMarker]`).
pub const REQUEST_MARKER: &str = "ApplicationSplitter";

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
- `src/generated/` is build output with its own `.gitignore`; a fresh clone
  does not compile, with cargo or dx, until `generate` (or a build) has written
  it, `platform/` and `.cargo/`.
- Each application has its own copy of the platform's shared crate in
  `platform/codebrix-webplatform/`; the generated code uses it.

**See also.** AGENT-README.txt, STEP 2 (what MaterializeAsync writes for each
frontend application) and THE ONE SET-UP CALL.

### Share one vendor folder of crates between all frontend applications

**When you want this.** Several frontends build offline from the platform's
crates; you do not want three copies of the crates on disk or three
materialize steps that can disagree.

**The shape.** With `Applications` in use, `MaterializeAsync` writes the crates
ONCE, into `platform/vendor` of the FIRST application's folder, and writes into
every frontend a `.cargo/config.toml` that points cargo at that one folder and
switches the network off. The first application here is `home`, so `sales` and
`admin` point at `../home/platform/vendor`. The file is build output, rewritten
from the build program's `CrateMode` every time.

**Code.**

The cargo configuration the build writes into `frontends/admin` (build output,
shown so you can read what cargo is told):

```toml
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/.cargo/config.toml
# Written by CodeBrix.WebPlatform.FrontendBuilder when the frontend is materialized.
# Build output: never edit it and do not commit it; it is rewritten from the build program's
# options (PlatformFrontendOptions.CrateMode) every time.
# ...
[source.crates-io]
replace-with = "codebrix-webplatform-crates"

[source.codebrix-webplatform-crates]
directory = "../home/platform/vendor"

[net]
offline = true

# The platform's shared crate by NAME: a path crate of the application's own that names
# codebrix-webplatform (or its codebrix-webplatform-types or codebrix-webplatform-macros) by
# version gets this frontend's own copy, the crate the frontend compiles in, so that their types
# are the same.
[patch.crates-io]
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
codebrix-webplatform-types = { path = "platform/codebrix-webplatform/types" }
codebrix-webplatform-macros = { path = "platform/codebrix-webplatform/macros" }
```

The build program asks for the offline mode explicitly:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        var options = new PlatformFrontendOptions
        {
            BackendProjectPath = BackendProject(root),
            CrateMode = CrateMode.PlatformCratesOnly,
            ServeFeatures = { "devtools" },
            Output = output,
        };
```

**Watch for.**
- After `generate`, plain `cargo check --target wasm32-unknown-unknown
  --offline` works in each frontend folder.
- Each frontend still has its own `Cargo.lock` (committed) and its own
  `target/`; only the vendored crates are shared.
- Reordering the applications moves the vendor folder to the new first one.
- `PlatformCratesOnly` means no crate beyond those in the vendored set (the
  platform's crates and those of the registered crate bundles); a crate the
  folder does not hold is cargo's "no matching package".

**See also.** AGENT-README.txt, STEP 2 (THE LAYOUT IS FIXED) and THE PLATFORM'S
CRATES.

## Moving between the applications

### Give the root application a landing page that opens the others

**When you want this.** The site's root should introduce the applications and
send the visitor into one of them.

**The shape.** The root application (no name) is an ordinary Dioxus
application with its own pages; its calls to action are plain anchors to
`/sales` and `/admin`, and it may describe the others from constants of its
own. It shares nothing with them but the backend (it, too, makes the set-up
call and shows the clock hub).

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/home/src/pages/home.rs
                    div { class: "mt-10 flex flex-wrap gap-3",
                        a { href: "/sales", class: BTN_PRIMARY,
                            "Open Sales"
                            Icon { name: IconName::ArrowRight, class: "size-4" }
                        }
                        a { href: "/admin", class: BTN_SECONDARY,
                            "Open Admin"
                            Icon { name: IconName::ArrowRight, class: "size-4" }
                        }
                    }
```

**Watch for.**
- If every application had a name, nothing of the platform's would be at `/`;
  a page of your own in `wwwroot/index.html` would answer there instead.

**See also.** "Link between frontend applications with a plain anchor" in
BLUEPRINTS-RoutingAndNavigation.md; "Name the other applications' addresses
once and route links by their prefix".

### Name the other applications' addresses once and route links by their prefix

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter (plain anchors written by hand)

**When you want this.** Links come from content or from shared components, so
the code that renders a link does not know whether its address belongs to the
current application (go through the router, no download) or to another one (a
full page load into another WebAssembly). A wrong guess either breaks the
router or reloads the page for nothing.

**The shape.** The shared crate names the applications' base paths once, as
constants. A link value carries `internal: bool`; two constructors make the
choice explicit for hand-written links. For content-driven addresses the
current application decides with one function: an address that starts with
`/` and is not another application's base path (or below it) is internal.
One `Go` component renders `Link` for internal addresses and a plain anchor
otherwise.

**Code.**

```rust
// Pattern
// In the shared crate.
pub mod addresses {
    pub const SITE: &str = "/";
    pub const PARK: &str = "/park";
    pub const STUDIO: &str = "/studio";
}

#[derive(Clone, Debug, PartialEq)]
pub struct NavLink {
    pub label: String,
    pub href: String,
    /// True only for an address of the CURRENT application's router.
    pub internal: bool,
}

impl NavLink {
    pub fn internal(label: &str, href: &str) -> NavLink {
        NavLink { label: label.to_string(), href: href.to_string(), internal: true }
    }

    pub fn external(label: &str, href: &str) -> NavLink {
        NavLink { label: label.to_string(), href: href.to_string(), internal: false }
    }
}
```

```rust
// Pattern
// In the site (served at "/"): every other application's base path is "other".
pub fn is_internal(href: &str) -> bool {
    let other = |base: &str| href == base || href.starts_with(&format!("{base}/"));
    href.starts_with('/') && !other(shared::components::addresses::PARK) && !other(shared::components::addresses::STUDIO)
}

#[component]
pub fn Go(#[props(into)] href: String, #[props(into, default)] class: String, children: Element) -> Element {
    if is_internal(&href) {
        rsx! { Link { to: href, class, {children} } }
    } else {
        rsx! { a { href: "{href}", class, {children} } }
    }
}
```

**Watch for.**
- In a named application (`/park`) the router's addresses are relative to its
  base path, so its own "home" is `/` through `Link`, while the root site's
  home is `NavLink::external("...", "/")` - the same text, a different meaning.
- A plain anchor into another application downloads that application's main
  file; there is no way to share a loaded piece across applications. That is
  the price of the split, and why each application's main file is kept small.

**See also.** "Link between frontend applications with a plain anchor" and
"Mark the current page in a navigation shared by several applications" in
BLUEPRINTS-RoutingAndNavigation.md; "Give the root application a landing page
that opens the others".

### Serve one copy of the fonts for every application

**Also seen in.** CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs (a folder asset for one application)

**When you want this.** Three applications set text in the same faces. If each
carried its own copy, a visitor moving between them would download the fonts
three times, under three addresses.

**The shape.** Only the root application holds the font files, as a FOLDER
asset (`AssetOptions::folder()`), which keeps its file names and serves them
without a hash at the fixed address `/assets/fonts/`. The shared stylesheet's
`@font-face` rules name those fixed URLs, so every application's stylesheet
points at the one copy. Each application preloads the faces its first paint
needs by the same literal URL; the root application can build the URL from the
asset, the others write it out.

**Code.**

```rust
// Pattern
// The root application's main.rs.
const FONTS: Asset = asset!("/assets/fonts", AssetOptions::folder());

#[component]
fn App() -> Element {
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        // Fonts are fetched in CORS mode, hence crossorigin.
        document::Link { rel: "preload", href: format!("{FONTS}/display/Display.ttf"), r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
        document::Link { rel: "preload", href: format!("{FONTS}/text/Text.ttf"), r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
        Router::<Route> {}
    }
}
```

```rust
// Pattern
// A named application's main.rs: the root application's copy, by its fixed address.
document::Link { rel: "preload", href: "/assets/fonts/display/Display.ttf", r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
document::Link { rel: "preload", href: "/assets/fonts/text/Text.ttf", r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
```

```css
/* Pattern */
/* The shared theme every application's tailwind.css imports. */
@font-face {
  font-family: "Display";
  src: url("/assets/fonts/display/Display.ttf") format("truetype");
  font-display: swap;
}
```

**Watch for.**
- The fonts exist only once the root application is built: a build of one
  named application alone, served on its own, finds no fonts.
- Static-file serving gives the folder ETag/Last-Modified caching and the
  build's Brotli copies, with no backend code; a font action in the backend is
  only needed for files an engine reads itself.
- Preload only the faces the first paint uses; the others arrive when CSS asks
  for them.

**See also.** "Import one theme file into every frontend's Tailwind input" in
BLUEPRINTS-StylingAndTheming.md (the shared theme stylesheet).

## Code the applications share

### Keep the code several frontends share in a local path crate

**When you want this.** Two or more frontend applications behind one backend
need the same components, palette, geometry or drawings. Copying them into each
frontend drifts; a crate of your own beside the frontends keeps one copy.

**The shape.** A folder `frontends/shared/` holds an ordinary library crate
that the developer owns and commits. Each frontend names it in its Cargo.toml
as a path dependency, beside the platform's crate. At the crate root each
frontend renames it once to `shared`, so every module reads
`crate::shared::...`. The build program does nothing special for it: nothing is
copied; cargo compiles it inside each frontend, against that frontend's
vendored crates, so its own dependencies must be ones the vendored set holds,
named as the frontends name them.

**Code.**

```text
frontends/
    shared/      Cargo.toml, src/lib.rs, theme.css     the application's own crate
    site/        Cargo.toml: example-shared = { path = "../shared" }
    park/        Cargo.toml: example-shared = { path = "../shared" }
    studio/      Cargo.toml: example-shared = { path = "../shared" }
```

```toml
# Pattern
[package]
name = "example-shared"
version = "0.1.0"
edition = "2021"
publish = false

# A local path crate of the application's own. It is compiled inside each frontend, where the
# frontend's .cargo/config.toml points cargo at the vendored crates; its dependencies are named
# as the frontends name them, at the platform's versions.

[lib]
path = "src/lib.rs"

[dependencies]
dioxus = { version = "...", default-features = false, features = ["minimal", "router"] }
web-sys = { version = "...", features = ["Document", "Element", "Window"] }

[dev-dependencies]
serde_json = "1"
```

Each frontend's Cargo.toml names the crate beside the platform's:

```toml
# Pattern
[dependencies]
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
# The source the frontends share (palette, geometry, drawings, components).
example-shared = { path = "../shared" }
dioxus = { version = "...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset", "wasm-split"] }
```

```rust
// Pattern
//! frontends/shared/src/lib.rs
//! The source shared by the frontends: the palette, the mark geometry, the drawings and the
//! small components every application needs. Each frontend names this crate by path and
//! brings it in at its crate root as `shared`. Tailwind reads its class names through an
//! `@source` line in each frontend's tailwind.css. Commit it; nothing writes into this folder.

pub mod art;
pub mod components;
pub mod emblem;
pub mod palette;
```

```rust
// Pattern
// frontends/park/src/main.rs
mod layout;
mod pages;
mod routes;

use dioxus::prelude::*;
// The application's shared path crate, under the name its paths use: crate::shared::...
use example_shared as shared;
```

```rust
// Pattern
// frontends/park/src/layout.rs
use crate::shared::components::{Footer, LoadingMark, NavBar, NavLink, Tone};
```

The build program lists the frontends as usual; the shared folder is not one
of them:

```csharp
// Pattern
var options = new PlatformFrontendOptions
{
    BackendProjectPath = BackendProject(root),
    CrateMode = CrateMode.PlatformCratesOnly,
    Output = output,
};
options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Path.Combine(root, "frontends", "site"), WasmSplit = split });
options.Applications.Add(new FrontendApplicationOptions { Name = "park", FrontendDirectory = Path.Combine(root, "frontends", "park"), WasmSplit = split });
options.Applications.Add(new FrontendApplicationOptions { Name = "studio", FrontendDirectory = Path.Combine(root, "frontends", "studio"), WasmSplit = split });

// The frontends' shared Rust (frontends/shared) is a path crate each of them names in its
// Cargo.toml: nothing is copied; cargo compiles it inside each frontend with that frontend's
// vendored crates.
var materialized = await frontend.MaterializeAsync(cancellationToken);
```

**What may live in it.** Anything with no dependency outside the vendored set:
pure data and maths (a palette, geometry, timing), drawings built as data, and
Dioxus components that use only `dioxus` and the `web-sys` features it names
itself. Code that needs a crate only one frontend carries (a GPU library, the
generated client) stays in that frontend; a shared component that needs
something from the frontend takes it as a prop (see "Hand the platform's timer
into a shared component instead of naming the platform crate").

**Watch for.**
- A dependency the vendor folder does not hold is cargo's "no matching
  package": keep the crate's dependencies to the platform's crates and those
  of the registered crate bundles.
- Name dioxus with only the features the shared code uses (`minimal`,
  `router`); the frontends switch on `web`, `document`, `asset` and the rest.
- Unit tests in the crate run natively; a dev-dependency such as `serde_json`
  is only for those tests.
- `cargo` run in the shared folder alone has no vendored configuration; check
  it through a frontend.
- With code splitting, code of the shared crate that several pieces use goes
  once into a shared chunk like any other shared code.

**See also.** AGENT-README.txt, SHARING RUST CODE BETWEEN FRONTENDS; "Keep the
shared crate's dependencies to what every application already has"; "Import
one theme file into every frontend's Tailwind input" in
BLUEPRINTS-StylingAndTheming.md.

### Keep the shared crate's dependencies to what every application already has

**When you want this.** Several applications share components (a navigation
bar, a footer, a loading mark, a carousel of still pictures). Whatever the
shared crate depends on, every application compiles in, so a heavy dependency
there would undo the split.

**The shape.** A local path crate beside the frontends, named by each in its
Cargo.toml and brought in at the crate root under one short name, so paths read
`crate::shared::...`. Its own dependencies are dioxus with only the features it
uses (`minimal`, `router`) and web-sys with the few features its code needs.
It never names an engine crate: anything that draws with WebGPU stays in the
frontend that loads it lazily. A shared component that needs something only
some applications have takes it as a value or a function pointer from the
caller instead of naming the crate.

**Code.**

```toml
# Pattern
# frontends/shared/Cargo.toml
[package]
name = "example-shared"
version = "0.1.0"
edition = "2021"
publish = false

[lib]
path = "src/lib.rs"

[dependencies]
dioxus = { version = "...", default-features = false, features = ["minimal", "router"] }
web-sys = { version = "...", features = ["Document", "Element", "Window"] }
```

```rust
// Pattern
// src/main.rs of each frontend: the shared crate under the name its paths use.
use example_shared as shared;

// A shared component whose timer comes from the caller (the shared crate names
// no timer of its own).
#[derive(Clone, Copy)]
pub struct Sleep(pub fn(i32) -> Pin<Box<dyn Future<Output = ()>>>);

impl PartialEq for Sleep {
    fn eq(&self, _other: &Sleep) -> bool {
        true // one timer; a function pointer cannot be compared meaningfully
    }
}

// The caller, in a frontend:
Slideshow {
    pictures: list,
    sleep: Sleep(|ms| Box::pin(codebrix_webplatform::browser::sleep_ms(ms))),
    labels,
}
```

**Watch for.**
- The shared crate's dependencies must all be in the vendored set, named as
  the frontends name them, or the default crate mode cannot build it offline.
- The platform's own crate is in every frontend anyway: a path crate may name
  `codebrix-webplatform = "*"` by name, and the cargo configuration each
  frontend gets patches it to that frontend's copy (AGENT-README, SHARING RUST
  CODE BETWEEN FRONTENDS). Passing a function in is for dependencies that only
  SOME applications have.
- Tailwind does not see the shared crate's class names: each frontend's
  tailwind.css adds an `@source` line for `../shared/src`.
- In a split application, shared-crate code that several pieces use goes once
  into a shared chunk like any other shared code.

**See also.** "Keep the code several frontends share in a local path crate"
(the crate's layout); "Hand the platform's timer into a shared component
instead of naming the platform crate" (the function-pointer prop in full);
AGENT-README.txt, SHARING RUST CODE BETWEEN FRONTENDS.

### Hand the platform's timer into a shared component instead of naming the platform crate

**When you want this.** A component in the shared crate needs something the
platform crate provides - here a timer - but you want the shared crate to
depend on `dioxus` and `web-sys` only, so it stays small and free of the
platform crate.

**The shape.** The shared crate declares a small `Copy` type that wraps a
function pointer returning a boxed future, with a `PartialEq` that always
answers true (it is one timer; function pointers do not compare meaningfully,
and Dioxus props must be comparable). The component awaits it. Each frontend
passes a closure that calls `codebrix_webplatform::browser::sleep_ms`.

**Code.**

```rust
// Pattern
// shared/src/components/slideshow.rs
use std::future::Future;
use std::pin::Pin;

use dioxus::prelude::*;

/// The timer the component waits with: a function that resolves after so many milliseconds
/// (the frontend passes `Sleep(|ms| Box::pin(codebrix_webplatform::browser::sleep_ms(ms)))`).
/// Two are always equal: it is one timer.
#[derive(Clone, Copy)]
pub struct Sleep(pub fn(i32) -> Pin<Box<dyn Future<Output = ()>>>);

impl PartialEq for Sleep {
    fn eq(&self, _other: &Sleep) -> bool {
        true
    }
}

const TICK_MS: i32 = 250;

#[component]
pub fn Slideshow(pictures: Vec<String>, sleep: Sleep) -> Element {
    let mut index = use_signal(|| 0usize);
    let count = pictures.len();
    use_hook(move || {
        spawn(async move {
            loop {
                (sleep.0)(TICK_MS).await;
                // ...advance `index` when enough ticks have passed
            }
        });
    });
    // ...
    rsx! { /* ... */ }
}
```

```rust
// Pattern
// park/src/pages/ride.rs
use crate::shared::components::{Sleep, Slideshow};

rsx! {
    Slideshow { pictures, sleep: Sleep(|ms| Box::pin(codebrix_webplatform::browser::sleep_ms(ms))) }
}
```

**Watch for.**
- A non-capturing closure coerces to the `fn` pointer type; a capturing one
  does not compile here, which is the point - the timer has no state.
- The alternative the AGENT-README documents is to name `codebrix-webplatform`
  in the shared crate BY NAME (`codebrix-webplatform = "*"`, never by path):
  each frontend's cargo configuration patches that name to its own copy, so the
  types are the same in both crates. Pass a function when the shared crate
  needs one call; name the crate when it needs its types.
- Start the loop in `use_hook` so it is spawned once per component, not on
  every render.

**See also.** "Keep the code several frontends share in a local path crate";
"Keep the shared crate's dependencies to what every application already has";
"Show a carousel of still pictures where the browser has no WebGPU" in
BLUEPRINTS-ComponentsAndForms.md.

### Frame every application's pages with the shared bar, loading mark and footer

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/src/layout.rs
(the SuspenseBoundary around the Outlet, in one application's own layout)

**When you want this.** Each application keeps its own layout (it is part of
the application's main file, never split) but the frame looks the same
everywhere because its parts come from the shared crate.

**The shape.** A short layout per application: it sets its base classes on
`<html>` and `<body>`, builds its links, and renders the shared `NavBar`, a
`main` with a `SuspenseBoundary` whose fallback is the shared `LoadingMark`
while a page's piece downloads, the `Outlet`, and the shared `Footer`.

**Code.**

```rust
// Pattern
// studio/src/layout.rs
use dioxus::prelude::*;

use crate::routes::Route;
use crate::shared::components::{Footer, LoadingMark, NavBar, NavLink, Tone};

/// Puts the studio's base classes on <html> and <body>: the dark ground.
fn prepare_document() {
    if let Some(document) = web_sys::window().and_then(|w| w.document()) {
        if let Some(html) = document.document_element() {
            html.set_class_name("scheme-dark bg-surface-dark");
        }
        if let Some(body) = document.body() {
            body.set_class_name("min-h-dvh bg-surface-dark text-surface");
        }
    }
}

fn links() -> Vec<NavLink> {
    vec![NavLink::internal("The films", "/"), NavLink::internal("First film", "/film/first-film")]
}

#[component]
pub fn StudioLayout() -> Element {
    use_hook(prepare_document);
    let route: Route = use_route();
    let current = route.to_string();
    rsx! {
        div { class: "flex min-h-dvh flex-col",
            NavBar { home: NavLink::external("Home", "/"), links: links(), tone: Tone::Dark, current }
            main { id: "content", class: "flex-1",
                SuspenseBoundary {
                    fallback: |_| rsx! { LoadingMark { class: "min-h-[60vh] text-accent-soft" } },
                    Outlet::<Route> {}
                }
            }
            Footer {}
        }
    }
}
```

**Watch for.**
- The home link is external in a named application (the root application's
  `/`), internal in the root application itself.
- The loading mark takes its colour from the text colour, so each application
  tints it with a class.

**See also.** "Keep the layout on screen while a page's piece downloads" in
BLUEPRINTS-LazyLoadingStatesAndPreloading.md; "Keep the code several frontends
share in a local path crate".

## Keeping each application light

### Keep the engine packages out of the backend with a test

**When you want this.** The engine add-ins ship as NuGet packages too (the
build program needs them for their crate bundles). Only the frontends draw with
them; the backend serves model files as files. You want a reference to an
engine package from the backend, or from a test of it, to fail the build's
tests rather than slip in.

**The shape.** A test in the backend's test project walks the `backend/` and
`tests/` folders (skipping `bin/` and `obj/`), reads every project file's
`PackageReference` and `ProjectReference` lines and every C# file's `using`
lines, and refuses any that name the engine packages' namespace. The build
program, which is the one project that must reference them, lives under
`build/` and is not walked.

**Code.**

```csharp
// Pattern
public class NoEngineInTheBackendTests
{
    private static readonly Regex Engine = new Regex(@"CodeBrix\.WebPlatform\.WebGpu", RegexOptions.CultureInvariant);

    [Fact]
    public void No_backend_or_test_project_references_an_engine_package()
    {
        //Arrange
        var offenders = new List<string>();

        //Act
        foreach (var file in Files("*.csproj"))
        {
            var references = File.ReadAllLines(file).Where(l => l.Contains("<PackageReference", StringComparison.Ordinal) || l.Contains("<ProjectReference", StringComparison.Ordinal));
            if (Engine.IsMatch(string.Join("\n", references))) offenders.Add(file);
        }

        //Assert
        offenders.Should().BeEmpty("the backend serves model files and needs no engine code");
    }

    [Fact]
    public void No_backend_or_test_source_uses_an_engine_namespace()
    {
        //Arrange
        var offenders = new List<string>();

        //Act
        foreach (var file in Files("*.cs"))
        {
            if (file.EndsWith(nameof(NoEngineInTheBackendTests) + ".cs", StringComparison.Ordinal)) continue;
            if (File.ReadAllLines(file).Any(l => l.TrimStart().StartsWith("using", StringComparison.Ordinal) && Engine.IsMatch(l))) offenders.Add(file);
        }

        //Assert
        offenders.Should().BeEmpty("the backend serves model files and needs no engine code");
    }

    private static IEnumerable<string> Files(string pattern)
    {
        foreach (var top in new[] { "backend", "tests" })
        {
            foreach (var file in Directory.EnumerateFiles(ApplicationFolder.Path(top), pattern, SearchOption.AllDirectories))
            {
                var separator = Path.DirectorySeparatorChar.ToString();
                if (file.Contains(separator + "bin" + separator, StringComparison.Ordinal) || file.Contains(separator + "obj" + separator, StringComparison.Ordinal)) continue;
                yield return file;
            }
        }
    }
}
```

**Watch for.**
- The test skips its own file, which names the namespace in its pattern.
- `ApplicationFolder.Path` is a small helper of the test project that finds the
  solution file above the test's own folder.

**See also.** "Decide which heavy add-in crates each application compiles in".
