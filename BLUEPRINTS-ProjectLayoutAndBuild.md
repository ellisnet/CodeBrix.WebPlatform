# CodeBrix.WebPlatform Blueprints: Project layout and the build program

These recipes cover how a CodeBrix.WebPlatform application is laid out on
disk and how it is built: the one solution that holds the backend, its
libraries, the build program and the tests; the backend's project file, with
the static web assets switch and the one version property every platform
package shares; the frontend crate's Cargo.toml, Dioxus.toml and index.html;
and what the build writes into the source tree, every folder of which
ignores itself in git. Most of the file is about the build program - the
small .NET console program beside the application that calls the
FrontendBuilder: its project file with the FrontendBuilder (which brings
wasm-opt through the WasmShrink package) and the host-tools package of each
build machine (which brings dx, wasm-bindgen and the packaged Tailwind), so
nothing is installed by hand; its options in one place, its command line
and exit codes, the machine check, the materialize step that makes plain
cargo work offline on a fresh clone, the crate bundles of the add-in
packages, and the development server with hot reload. Two comparisons close
the file: every sample's build program side by side, and the two forms the
options take for one application or several.

Reach for this file when you start a new application, when you add a
frontend, an add-in package or a check of your own to an existing build
program, or when a fresh clone does not compile and you want to know which
step writes what. Release builds, shrinking, size reports and the notices a
built site serves are in BLUEPRINTS-DeploymentAndSize.md; running the
application in containers is in BLUEPRINTS-DockerDeployment.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Put the application's projects in one solution with Tests and Build folders](#put-the-applications-projects-in-one-solution-with-tests-and-build-folders)
- [Lay out an application that uses graphics and sound together](#lay-out-an-application-that-uses-graphics-and-sound-together)
- [Organise the frontend source into a few module folders by role](#organise-the-frontend-source-into-a-few-module-folders-by-role)
- [Leave the build's own folders out of git without any ignore rules](#leave-the-builds-own-folders-out-of-git-without-any-ignore-rules)
- [Set up the backend project file for a platform backend](#set-up-the-backend-project-file-for-a-platform-backend)
- [Switch off static web assets in the backend project](#switch-off-static-web-assets-in-the-backend-project)
- [Keep every package version of a family in one property per project file](#keep-every-package-version-of-a-family-in-one-property-per-project-file)
- [Embed exactly the files a selection manifest names, from a folder outside the project](#embed-exactly-the-files-a-selection-manifest-names-from-a-folder-outside-the-project)
- [Write the frontend's Cargo.toml](#write-the-frontends-cargotoml)
- [Name the platform crate and the add-ins' crates in the frontend's Cargo.toml](#name-the-platform-crate-and-the-add-ins-crates-in-the-frontends-cargotoml)
- [Compare the frontends' Cargo.toml features](#compare-the-frontends-cargotoml-features)
- [Write the host page and keep its title in Dioxus.toml](#write-the-host-page-and-keep-its-title-in-dioxustoml)
- [Set the page title in Dioxus.toml and the page's frame in index.html](#set-the-page-title-in-dioxustoml-and-the-pages-frame-in-indexhtml)
- [Let the build write the cargo configuration that keeps the build offline](#let-the-build-write-the-cargo-configuration-that-keeps-the-build-offline)
- [Let the platform keep each frontend's Cargo.lock in step](#let-the-platform-keep-each-frontends-cargolock-in-step)
- [Give the application a build program that calls the FrontendBuilder](#give-the-application-a-build-program-that-calls-the-frontendbuilder)
- [Reference the FrontendBuilder and the host-tools package for every build machine](#reference-the-frontendbuilder-and-the-host-tools-package-for-every-build-machine)
- [Keep the application's FrontendBuilder settings in one class](#keep-the-applications-frontendbuilder-settings-in-one-class)
- [Describe one frontend application served at the site root](#describe-one-frontend-application-served-at-the-site-root)
- [Find the application folder from wherever the build program runs](#find-the-application-folder-from-wherever-the-build-program-runs)
- [Derive every path the build program uses from the layout](#derive-every-path-the-build-program-uses-from-the-layout)
- [Give the build program a command line with clear exit codes](#give-the-build-program-a-command-line-with-clear-exit-codes)
- [Give the build program check, generate, build, run and serve commands](#give-the-build-program-check-generate-build-run-and-serve-commands)
- [Run outside programs from the build program with one small runner](#run-outside-programs-from-the-build-program-with-one-small-runner)
- [Check the machine before slow work, and add checks of your own](#check-the-machine-before-slow-work-and-add-checks-of-your-own)
- [Materialize the frontend so plain cargo works, offline, on a fresh clone](#materialize-the-frontend-so-plain-cargo-works-offline-on-a-fresh-clone)
- [Know what the build does once and what it does per application](#know-what-the-build-does-once-and-what-it-does-per-application)
- [Register the crate bundles of two add-in families in one build program](#register-the-crate-bundles-of-two-add-in-families-in-one-build-program)
- [Print what each crate bundle brought when you materialize](#print-what-each-crate-bundle-brought-when-you-materialize)
- [Run the dev server with hot reload from the build program](#run-the-dev-server-with-hot-reload-from-the-build-program)
- [Pass the hot-reload feature to serve](#pass-the-hot-reload-feature-to-serve)
- [Serve one application of several with hot reload](#serve-one-application-of-several-with-hot-reload)
- [Pass /api from the dx development server to the backend](#pass-api-from-the-dx-development-server-to-the-backend)
- [Compare the samples' build programs](#compare-the-samples-build-programs)
- [Compare how the samples' build programs declare their applications](#compare-how-the-samples-build-programs-declare-their-applications)

## Related blueprints

- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - release builds, wasm-opt, size reports, budgets, compression and the notices file the build program writes
- [BLUEPRINTS-DockerDeployment.md](BLUEPRINTS-DockerDeployment.md) - the build program's run and stop commands, the image and the Compose services
- [BLUEPRINTS-AppStructureAndStartup.md](BLUEPRINTS-AppStructureAndStartup.md) - the backend's Program.cs and the frontend's main.rs that live in the folders laid out here
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - several frontend applications in one build program, sharing one vendor folder
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - the packaged Tailwind and the stylesheet the build generates
- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the contract materialize reads and the client code it writes into src/generated
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - tests of the build program's options, paths, runner and rules
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - build topics no sample shows yet, such as the Styling and WasmShrink add-ins' own options and calling their tools directly

---

## The application's folders and solution

### Put the application's projects in one solution with Tests and Build folders

**Also seen in.** every sample's `.slnx` file; `CodeBrix.WebPlatform/samples/ApplicationSplitter/ApplicationSplitter.slnx`
lists only the backend, the build program in `/Build/` and the maintainer
file under `/Solution Items/` (that sample has no test projects)

**When you want this.** Laying out a platform application's .NET side: the
backend, its libraries, the build program and all test projects build and
test with plain `dotnet build` / `dotnet test --solution` on one solution
file - which is also the marker the build program finds the application by.

**The shape.** The solution lists the backend (`backend/<App>.Api`), its
libraries (`backend/libs/<App>.Core`, `backend/libs/<App>.DataAccess`), the
build program in a `/Build/` folder, and every test project - the backend's
under `backend/tests/` and the build program's beside it under `build/` - in
a `/Tests/` folder. The Rust frontend is not in it.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/WorkSite/WorkSite.slnx -->
<Solution>
  <Folder Name="/Tests/">
    <Project Path="backend/tests/WorkSite.Api.Tests/WorkSite.Api.Tests.csproj" />
    <Project Path="backend/tests/WorkSite.Core.Tests/WorkSite.Core.Tests.csproj" />
    <Project Path="backend/tests/WorkSite.DataAccess.Tests/WorkSite.DataAccess.Tests.csproj" />
    <Project Path="build/WorkSite.BuildFrontend.Tests/WorkSite.BuildFrontend.Tests.csproj" />
  </Folder>
  <Project Path="backend/libs/WorkSite.Core/WorkSite.Core.csproj" />
  <Project Path="backend/libs/WorkSite.DataAccess/WorkSite.DataAccess.csproj" />
  <Project Path="backend/WorkSite.Api/WorkSite.Api.csproj" />
  <Folder Name="/Build/">
    <Project Path="build/WorkSite.BuildFrontend/WorkSite.BuildFrontend.csproj" />
  </Folder>
</Solution>
```

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
The backend alone builds and tests with plain dotnet:

    dotnet build WorkSite.slnx
    dotnet test --solution WorkSite.slnx
```

**Watch for.**
- The repository's root solution does NOT include the sample: an
  application is a separate world that consumes the published packages.
- The frontend's own unit tests run with `cargo test --offline` in
  `frontend/`, after `generate` has run once.

### Lay out an application that uses graphics and sound together

**Also seen in.** the WorkSite and ApplicationSplitter samples (one backend, one
build program, a solution of their own); GraphicsDemo in
CodeBrix.WebPlatform.WebGpu and AudioDemo in CodeBrix.WebPlatform.Audio (one
add-in family each).

**When you want this.** You are starting an application whose frontend draws
with the WebGpu packages and plays sound with the Audio package, and you want
a folder layout where the backend, the files it serves, the build program,
the frontend and the tests each have one obvious place.

**The shape.** One backend project (`backend/<App>.Api`) hosts the frontend
and the API; a plain class library beside it (`backend/<App>.Assets`) owns the
files the backend serves; one build program (`build/<App>.BuildFrontend`)
registers the crate bundles and drives the FrontendBuilder; one Dioxus crate
(`frontend/`) is the frontend application, served at the site root; a test
project (`tests/<App>.Assets.Tests`) tests the assets library. The sample's
own solution file holds all of them; the repository's root solution does not
include it.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/SoundAndPicture/SoundAndPicture.slnx -->
<Solution>
  <Folder Name="/Solution Items/">
    <File Path="MAINTAINER-README.txt" />
    <File Path="backend/SoundAndPicture.Assets/Sounds/SOUND-FILES.txt" />
  </Folder>
  <Folder Name="/Build/">
    <Project Path="build/SoundAndPicture.BuildFrontend/SoundAndPicture.BuildFrontend.csproj" />
  </Folder>
  <Project Path="backend/SoundAndPicture.Api/SoundAndPicture.Api.csproj" />
  <Project Path="backend/SoundAndPicture.Assets/SoundAndPicture.Assets.csproj" />
  <Folder Name="/Tests/">
    <Project Path="tests/SoundAndPicture.Assets.Tests/SoundAndPicture.Assets.Tests.csproj" />
  </Folder>
</Solution>
```

The maintainer file gives the same layout as a tree, with each build-output
folder marked: `src/generated/`, `platform/`, `.cargo/`, `assets/generated/`
and `target/` inside `frontend/`, and `frontend-built/` inside the backend
project. Each of them ignores itself in git.

**Watch for.**
- The build program sits in a solution folder of its own (`/Build/`) and the
  test project in `/Tests/`; the solution items carry the maintainer file and
  the file that records how the sound files were made.
- The frontend's `Cargo.lock` is committed; everything the builds write is
  not.

**See also.** "Register the crate bundles of two add-in families in one
build program"; AGENT-README.txt, OVERVIEW.

### Organise the frontend source into a few module folders by role

**When you want this.** A frontend grows past a handful of pages and you want
a place for everything that a newcomer can guess.

**The shape.** `main.rs` declares one module per role and keeps only the root
component. `api` is the doorway to the generated REST contract plus helpers;
`generated` is the build's client code; `components` holds reusable interface
pieces; `layouts` the frames pages render in; `pages` one module per page,
split into `public` and `app`; `live` what the application does with the
SignalR hubs; `state` application-wide signals; `util` pure helpers with no
browser or framework dependency, unit-tested natively; `platform` the few
browser calls that are the application's own; `routes` the route enum.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
//! The WorkSite web frontend: a single-page application written in Rust with Dioxus, compiled
//! to WebAssembly, styled with Tailwind CSS, talking to the .NET backend over REST (the client
//! code generated in `generated`) and SignalR (the platform's client, with the features in `live`).

mod api;
mod components;
mod generated;
mod layouts;
mod live;
mod pages;
mod platform;
mod routes;
mod state;
mod util;
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/mod.rs
//! Pure helpers with no browser or framework dependency. Everything here is unit-tested on the
//! host with `cargo test`.

pub mod colors;
pub mod dates;
pub mod format;
pub mod query;
pub mod report;
pub mod validate;
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/live/mod.rs
//! The live features: what the application does with the backend's SignalR hubs (the hub types
//! are generated in `crate::generated::hubs`; the client underneath is the platform's
//! `codebrix_webplatform::signalr`).
//!
//! Public pages: world clocks (`clocks`), the activity ticker (`activity`) and the "try it"
//! estimator (`estimator`). The signed-in app: the running timer (`timer`), reloading data that
//! changed elsewhere (`changes`), notifications (`notifications`), report progress
//! (`report_progress`), the project activity feed (`project_feed`), signing out when the session
//! ends elsewhere and the connection indicator (`app_hubs`).
//!
//! Each module keeps its decisions in plain functions and types that native `cargo test` drives
//! against the platform's `signalr::testing::FakeHub`; the components around them are thin.
//! Handlers may touch any signal: the client runs them inside the Dioxus runtime itself.
```

**Watch for.** The split between `util` (no browser, no Dioxus) and the rest is
what lets `cargo test` run on the host: keep anything that decides something in
a pure function there or in a plain function inside the feature module, and keep
components thin.

### Leave the build's own folders out of git without any ignore rules

**Also seen in.** every sample: `CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/src/generated/.gitignore`
is the same file, and the ApplicationSplitter sample's frontends carry the
same folders, each with its own `Cargo.lock`

**When you want this.** Before the first commit of a platform application:
deciding what is source and what the build writes, or wondering why
`src/generated/` and `assets/generated/` never show in `git status`.

**The shape.** Each folder the build writes carries its own `.gitignore`: a
header saying what wrote it, then the single line `*`, which ignores the
`.gitignore` too. In a WorkSite frontend these are `src/generated/` (written by
the BackendMapper), `assets/generated/` (the Tailwind stylesheet), `.cargo/`,
`platform/` (the shared crate and the vendored crates) and `target/`. The
application commits `Cargo.toml`, `Cargo.lock`, its own `src/` (everything but
`src/generated/`), `tailwind.css`, `Dioxus.toml`, `index.html` and its own
assets.

**Code.**

```gitignore
# Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/.gitignore
# Written by CodeBrix.WebPlatform.BackendMapper: this folder is generated code (build output).
# Git ignores everything in it, this file included. Never edit or commit what is here; it is
# generated again from the backend, and this file is written again when it is missing.
*
```

The FrontendBuilder writes its own wording into the folders it owns, such as
`assets/generated/`; the effect is the same:

```text
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/assets/generated/.gitignore
# Written by CodeBrix.WebPlatform.FrontendBuilder: this folder is build output.
# Git ignores everything in it, this file included. Never edit or commit what is here; the
# build writes this file again when it is missing.
*
```

The sample's maintainer file says the same for the whole application. The
application's own ignore rules cover only what is its own: the secrets file
and the build program's `artifacts/` folder. `bin/` and `obj/` are left to
the repository's own `.gitignore`.

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
Never commit: samples/WorkSite/.env and samples/WorkSite/artifacts (the
root .gitignore names both), and what the build writes: the backend
project's frontend-built/, and in the frontend target/, src/generated/,
platform/codebrix-webplatform/, platform/vendor/, .cargo/ and
assets/generated/. Each of those folders holds a .gitignore of the
platform's (it ignores itself), so no rule for them is needed anywhere.
frontend/Cargo.lock IS committed: it is the application's own. Its third
line is the platform's marker line, so the build keeps it in step when a
platform crate moves (AGENT-README.txt, THE FRONTEND'S Cargo.lock): commit
what the build changed there, and never move the line.
```

The asset layout a developer owns, as WorkSite has it:

- `frontend/assets/favicon.svg` - linked by `index.html` at a fixed address;
- `frontend/assets/fonts/Roboto.ttf` - a folder asset (fixed names);
- `frontend/assets/fonts/OFL.txt` - the font's licence, beside it;
- `frontend/assets/screenshots/*.png` - images the public pages show (hashed
  assets);
- `frontend/assets/generated/` - build output: the Tailwind stylesheet.

**Watch for.**
- The build writes only into its own folders, never anywhere else in `src/`
  or `assets/`, so a `.gitignore` of your own there stays yours.
- A missing `.gitignore` in one of the build's folders is written again by
  the next build.
- Tailwind honours these files, so it never reads class names out of build
  output.
- With several frontends, `platform/vendor/` exists in the first application
  only (the vendor folder is shared); every other folder is per application.
- There is no `wwwroot/` in WorkSite: the application has no hand-written
  files to serve. `wwwroot/` holds only the developer's own files (the
  offline file, for example); the build never writes into it.
- A fresh clone does not compile, with cargo or with dx, until the build
  program's `generate` command has written `src/generated/`, `platform/`,
  `.cargo/` and the Tailwind stylesheet `main.rs` names; after that, plain
  `cargo check` and `cargo test --offline` work in `frontend/` (the sample's
  MAINTAINER-README, "A FRESH CLONE").

**See also.** AGENT-README.txt, GIT: WHAT IS BUILD OUTPUT; "Let the platform
keep each frontend's Cargo.lock in step".

## The backend project

### Set up the backend project file for a platform backend

**Also seen in.** every sample's `backend/<App>.Api/<App>.Api.csproj`

**When you want this.** You are creating the backend project. A platform
backend is an ordinary ASP.NET Core Web SDK project with one platform package;
the one setting worth knowing is the static web assets switch.

**The shape.** The Web SDK, nullable reference types and implicit
usings off (the family's .NET conventions), static web assets off, project
references to the application's two libraries (the wire classes in
WorkSite.Core, the data access in WorkSite.DataAccess), and package
references to the Backend library and ASP.NET Core's JwtBearer
authentication. The Backend library brings a build file that copies
`frontend-built/` into the build and publish output, so the project names
nothing for it.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/WorkSite.Api.csproj -->
<Project Sdk="Microsoft.NET.Sdk.Web">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <!--
      The built frontend is in frontend-built/ beside this file (build output: FrontendBuilder
      writes it there, and the folder ignores itself in git). The Backend package serves it as
      plain files and carries the folder into the build and publish output. The SDK's
      static-web-assets layer is switched off so that a development or test host serves exactly
      those files and nothing else from this project folder.
    -->
    <StaticWebAssetsEnabled>false</StaticWebAssetsEnabled>
    <RootNamespace>WorkSite.Api</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\libs\WorkSite.Core\WorkSite.Core.csproj" />
    <ProjectReference Include="..\libs\WorkSite.DataAccess\WorkSite.DataAccess.csproj" />
  </ItemGroup>

  <ItemGroup>
    <!--
      The published package. The same version as CodeBrix.WebPlatform.Core in
      ..\libs\WorkSite.Core\WorkSite.Core.csproj and WebPlatformPackageVersion in
      ..\..\build\WorkSite.BuildFrontend\WorkSite.BuildFrontend.csproj.
    -->
    <PackageReference Include="(the Backend library)" Version="..." />
    <PackageReference Include="(ASP.NET Core JwtBearer authentication)" Version="..." />
  </ItemGroup>

</Project>
```

**Watch for.**
- There is no `wwwroot/` in WorkSite: the application has no files of its own
  to serve. `wwwroot/` is the developer's folder (the offline file, a page of
  your own); the build never writes there.
- `frontend-built/` beside the project file is build output: the frontend
  build fills it with the built site, Brotli and gzip copies, the notices file
  and the `codebrix-frontends.toml` manifest the backend reads once at
  start-up; the folder holds its own `.gitignore`. Never edit or commit it.
  Build the frontend before building or publishing the backend.
- The Backend library, Core (referenced by WorkSite.Core) and the build
  program's FrontendBuilder must name one version; the comment in the project
  file says where the other two are. The application's own project file is the
  source of truth for the exact package it references.

**See also.** AGENT-README.txt, THE BUILT FRONTEND FOLDER AND wwwroot/ and
HOW THE FRONTEND APPLICATIONS ARE SERVED; the sample's MAINTAINER-README.txt,
LAYOUT and THE PLATFORM'S PACKAGES; "Switch off static web assets in the
backend project".

### Switch off static web assets in the backend project

**Also seen in.** `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/WorkSite.Api.csproj`,
`CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/SoundAndPicture.Api.csproj`
and every other platform backend project file

**When you want this.** The backend serves the built frontends from
`frontend-built/` as plain files and the Backend library carries that folder
into the build and publish output. A development or test host must serve
exactly those files and nothing else from the project folder.

**The shape.** The Web SDK project sets `StaticWebAssetsEnabled` to false and
references the Backend library (which brings Core with it). The family's
conventions sit beside it: nullable and implicit usings off.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/ApplicationSplitter.Api.csproj -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <!--
      The built frontend applications are in frontend-built/ beside this file (build output: the
      build program writes them there, and the folder ignores itself in git). The Backend package
      serves them as plain files and carries the folder into the build and publish output. The
      SDK's static-web-assets layer is switched off so that a development or test host serves
      exactly those files and nothing else from this project folder.
    -->
    <StaticWebAssetsEnabled>false</StaticWebAssetsEnabled>
    <RootNamespace>ApplicationSplitter.Api</RootNamespace>
    <IsPackable>false</IsPackable>
    <Version>1.0.0</Version>
  </PropertyGroup>
```

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/ApplicationSplitter.Api.csproj -->
  <ItemGroup>
    <!-- The platform's backend library; it brings CodeBrix.WebPlatform.Core with it. -->
    <PackageReference Include="(the Backend library)" Version="$(WebPlatformPackageVersion)" />
  </ItemGroup>
```

**Watch for.**
- The platform's packages are published together: the sample sets ONE
  property, `WebPlatformPackageVersion`, in each of its two project files (the
  backend and the build program) and both references use it. The project
  files are the source of truth for the version.
- The sample has no nuget.config and no local feed: it builds on the published
  packages. The package identifier is replaced by the library's name above;
  the application's own project file is the source of truth.
- Build the frontend before building or publishing the backend: the build
  and publish output carry whatever `frontend-built/` holds at that moment.

**See also.** "Set up the backend project file for a platform backend";
"Keep every package version of a family in one property per project file";
AGENT-README.txt, BACKEND: HOW THE FRONTEND APPLICATIONS ARE SERVED.

### Keep every package version of a family in one property per project file

**When you want this.** The backend and the build program both reference
CodeBrix.WebPlatform packages, and the build program also references two
add-in families, each of which pins CodeBrix.WebPlatform.Core exactly. The
versions must move together or NuGet reports a conflict.

**The shape.** One MSBuild property per family (the platform, the WebGpu
packages, the Audio package) in each project file, with a comment that says
which other file must carry the same platform value; every package reference
uses the property. All of them are published packages from nuget.org: there
is no local feed. The version values are elided below, and the package
identifier is replaced by the library's name; the application's own project
files are the source of truth.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/SoundAndPicture.BuildFrontend.csproj -->
  <PropertyGroup>
    <!--
      ONE version for every CodeBrix.WebPlatform package (the same as in the backend's project file), the ONE version
      of the CodeBrix.WebPlatform.WebGpu packages (built and published together) and the version of the
      CodeBrix.WebPlatform.Audio package. The WebGpu packages and the Audio package each pin
      CodeBrix.WebPlatform.Core EXACTLY: both must pin the WebPlatformPackageVersion below, or NuGet reports a version
      conflict. All of them are published packages from nuget.org: set a version here only once nuget.org serves it
      (see MAINTAINER-README.txt, THE PACKAGES).
    -->
    <WebPlatformPackageVersion>...</WebPlatformPackageVersion>
    <WebGpuPackageVersion>...</WebGpuPackageVersion>
    <AudioPackageVersion>...</AudioPackageVersion>
  </PropertyGroup>
```

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/SoundAndPicture.Api.csproj -->
  <PropertyGroup>
    <!--
      ONE version for every CodeBrix.WebPlatform package, the same as in the build program's project file
      (build/SoundAndPicture.BuildFrontend): published, from nuget.org (see MAINTAINER-README.txt, THE PACKAGES).
    -->
    <WebPlatformPackageVersion>...</WebPlatformPackageVersion>
  </PropertyGroup>

  <ItemGroup>
    <!-- The platform's backend library; it brings CodeBrix.WebPlatform.Core with it. -->
    <PackageReference Include="(the Backend library)" Version="$(WebPlatformPackageVersion)" />
  </ItemGroup>
```

**Watch for.**
- Choose add-in package versions that pin the SAME platform version as the
  FrontendBuilder and the Backend package you reference; the add-in's own
  documentation names the platform version it was built against.
- Set a new version only once nuget.org serves it.

### Embed exactly the files a selection manifest names, from a folder outside the project

**When you want this.** A large library of third-party models sits in a shared
folder of the repository, and a scene needs only a few dozen of its files. A
generator writes a selection manifest (JSON) naming them. You want the backend
assembly to carry exactly those files - no copy into the project, no hand-kept
list - and the list to follow the manifest when it is regenerated.

**The shape.** In the assets project file, a property reads the manifest's text
with a property function and a regular expression keeps only the quoted paths
under the library's root, joined by semicolons. Those become items, made
distinct, each with a `LogicalName` that keeps the folders below the library's
root under a prefix of its own (so relative image paths inside each `.gltf`
still resolve), and then `EmbeddedResource` items rooted at the repository.

**Code.**

```xml
<!-- Pattern -->
<PropertyGroup>
  <ExampleRepositoryRoot>$(MSBuildThisFileDirectory)..\..\..\</ExampleRepositoryRoot>
  <ExampleSelection>$(ExampleRepositoryRoot)Assets\selection.json</ExampleSelection>
  <!-- Every quoted "Assets/SharedLibrary/...(.gltf|.bin|.png|.jpg)" path of the selection, joined by ';'. -->
  <ExampleSelectedFiles Condition="Exists('$(ExampleSelection)')">$([MSBuild]::Unescape($([System.Text.RegularExpressions.Regex]::Replace($([System.IO.File]::ReadAllText('$(ExampleSelection)')), '(?s).*?"(Assets/SharedLibrary/[^"]+?\.(?:gltf|bin|png|jpg))"|(?s).+', '$1;'))))</ExampleSelectedFiles>
</PropertyGroup>

<ItemGroup>
  <ExampleSelectedPath Include="$(ExampleSelectedFiles)" />
  <ExampleSelectedFile Include="@(ExampleSelectedPath->Distinct())" LogicalName="$([System.String]::Copy('%(Identity)').Replace('Assets/SharedLibrary/', 'Shared/'))" Visible="false" />
  <!-- The transform keeps each item's LogicalName. -->
  <EmbeddedResource Include="@(ExampleSelectedFile->'$(ExampleRepositoryRoot)%(Identity)')" />
</ItemGroup>
```

Code over the same assembly then finds the files by resource name below the
prefix `Shared/`, the same way it finds the project's own embedded files, so a
class that serves embedded files can take the prefix as a constructor argument
and serve both sets.

**Watch for.** The regular expression's second alternative, `(?s).+`, swallows
whatever follows the last match so it adds nothing; without it the tail of the
manifest ends up in the property. MSBuild evaluates the property when the
project loads, so a regenerated manifest needs a rebuild, not just a build of
the frontends. Keep the shared folder read-only to the application: nothing is
copied, converted or resized into the repository.

## The frontend crate

### Write the frontend's Cargo.toml

**Also seen in.** every sample frontend's `Cargo.toml` (see "Compare the
frontends' Cargo.toml features")

**When you want this.** Starting a platform frontend, or checking which
dependencies an application crate should name itself.

**The shape.** The frontend names the shared crate by path (the folder the
FrontendBuilder writes into `platform/`), `dioxus` with only the features the
application uses, `serde` and `serde_json` for the generated models, and
`web-sys` with the browser features ITS OWN code needs. A `devtools` feature
exists only for hot reload under `dx serve`. The release profile optimises for
size.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/Cargo.toml
[package]
name = "worksite-frontend"
version = "0.1.0"
edition = "2021"
publish = false
description = "The WorkSite web frontend: Rust and Dioxus compiled to WebAssembly."
license = "Apache-2.0"

[dependencies]
# The platform's shared crate (the one set-up call, REST transport, SignalR client, error type,
# query strings, dates, browser helpers), written into `platform/` by the frontend build; the
# generated client code (src/generated) uses it.
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
dioxus ={ version = "=...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset"] }
serde = { version = "1", features = ["derive"] }
serde_json = "1"
# Already part of the Dioxus dependency tree. Named here to switch on the browser bindings this
# application and dioxus-web's router history need (the platform's dioxus-web uses `Location` without
# enabling it unless its `devtools` feature is on). The shared crate switches on what its own
# code (the SignalR client among it) needs.
web-sys = { version = "0.3", features = [
    "Document", "DomTokenList", "Element", "HtmlElement", "Location", "Window",
] }

[features]
# Hot reload for `dx serve`; never enabled for a build that ships.
devtools = ["dioxus/devtools"]

[profile.release]
opt-level = "z"
lto = true
codegen-units = 1
panic = "abort"
# No `strip`: wasm-bindgen needs the custom sections the linker writes; wasm-opt shrinks the file afterwards.
```

**Watch for.**
- `dioxus` is pinned with `=` to the exact version the platform's crates are
  built against; the versions are the platform's (one `Cargo.lock` resolves the
  application and the shared crate together). The version is elided above;
  the application's own `Cargo.toml` is the source of truth.
- `default-features = false` plus `minimal`, `web`, `router`, `document`,
  `mounted` and `asset`: `document` gives `document::Stylesheet` and friends,
  `mounted` gives `onmounted` (used to focus a button), `asset` gives
  `asset!()`.
- No `strip` in the release profile: wasm-bindgen needs the custom sections the
  linker writes; wasm-opt shrinks the file afterwards.
- The shared crate switches on the web-sys features its own code needs; name
  only the ones your code uses.
- `devtools` must never be enabled for a build that ships.

**See also.** AGENT-README.txt "FRONTENDBUILDER API REFERENCE: THE SHARED RUST
CRATE"; "Let the build write the cargo configuration that keeps the build
offline"; "Name the platform crate and the add-ins' crates in the frontend's
Cargo.toml"; "Size the release profile for a small WebAssembly file" in
BLUEPRINTS-DeploymentAndSize.md.

### Name the platform crate and the add-ins' crates in the frontend's Cargo.toml

**Also seen in.** GraphicsDemo (codebrix-webgpu, codebrix-webgpu-graphics),
AudioDemo (codebrix-audio), WorkSite (the platform crates only).

**When you want this.** The frontend uses the platform's shared crate, Dioxus,
and crates from two registered bundles, plus a few web-sys bindings of its own.

**The shape.** The shared crate `codebrix-webplatform` is named by PATH: the
build program writes it into `platform/`. Dioxus is named at the platform's
exact version with only the features the platform offers. The bundles' crates
are named by version like any crate (the bundle supplies them offline). The
browser binding crates are named at the exact versions the platform's crate
set carries, with only the web-sys features the application calls. A
`devtools` feature turns on Dioxus hot reload for `dx serve` only. The version
values are elided below; the application's own Cargo.toml is the source of
truth.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/Cargo.toml
[dependencies]
# The platform's shared crate (the one set-up call, REST transport, the shared timeline), written into `platform/` by
# the build program; the generated client code (src/generated) uses it.
codebrix-webplatform = { path = "platform/codebrix-webplatform" }
dioxus = { version = "=...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset"] }
serde = { version = "1", features = ["derive"] }
serde_json = "1"
# The WebGPU context, the canvas host with its layers and clock, and the maths, from the CodeBrix.WebPlatform.WebGpu
# package's crate bundle (the build program registers it through the Graphics package). It re-exports wgpu and glam.
codebrix-webgpu = "..."
# The graphics library (the GraphicsContext and its SpriteBatch of shapes), from the
# CodeBrix.WebPlatform.WebGpu.Graphics package's crate bundle.
codebrix-webgpu-graphics = "..."
# The audio engine, from the CodeBrix.WebPlatform.Audio package's crate bundle (the build program registers it).
codebrix-audio = "..."
# The browser bindings, at the versions the platform's crate set carries: the page's address (query switches), the
# clock and animation frames the pages wait on, the console and the title.
web-sys = { version = "=...", features = ["Document", "Element", "Location", "Node", "Performance", "Window", "console"] }
js-sys = "=..."
wasm-bindgen = "=..."
wasm-bindgen-futures = "=..."

[features]
# Hot reload for `dx serve`; never enabled for a build that ships.
devtools = ["dioxus/devtools"]
```

**Watch for.**
- The frontend does not name the crates the bundles need underneath
  (wgpu, glam, lewton, ogg): `codebrix-webgpu` re-exports wgpu and glam, so
  the frontend writes `codebrix_webgpu::glam` and `codebrix_webgpu::wgpu`.
- Use the version a bundle carries: its folder in the package's crate archive
  names it, and the build program's materialize output lists it (see "Print
  what each crate bundle brought when you materialize").
- Until the build program has run once, plain cargo and editor tooling report
  a bundle's crate as "no matching package".

**See also.** AGENT-README.txt, THE PLATFORM'S CRATES; the Audio package's
AGENT-README, THE FRONTEND SIDE.

### Compare the frontends' Cargo.toml features

**Also seen in.** every sample frontend's `Cargo.toml` in the CodeBrix.WebPlatform repositories

**When you want this.** Choosing the Dioxus features for a new frontend. The samples use one
small set and add to it only where the application needs it.

**The shape.** Every frontend names dioxus with `default-features = false` and the features
below; the version is pinned to the platform's (the frontend's own Cargo.toml is the source
of truth).

```toml
# Adapted from CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/Cargo.toml
dioxus = { version = "=...", default-features = false, features = ["minimal", "web", "router", "document", "mounted", "asset", "wasm-split"] }
```

| Frontends | dioxus features |
|---|---|
| WorkSite, SoundAndPicture, AudioDemo, PlotterDemo, GameEngineDemo, ControlGallery, ApplicationSplitter home and admin | minimal, web, router, document, mounted, asset |
| ApplicationSplitter sales | the same + wasm-split (it is built with WasmSplit = true) |
| BrixInvaders, CardsAndDiceDemo, GoddessTempleDiscovery, GraphicsDemo graphics and animation | minimal, web, document, mounted, asset (no router: one page, or views switched by state) |

**Watch for.**
- `wasm-split` in Cargo.toml and `WasmSplit = true` in the build program go together; one
  without the other is not a split build.
- `document` is what `document::Stylesheet` and `document::Link` come from; every frontend
  needs it for the stylesheet.

### Write the host page and keep its title in Dioxus.toml

**Also seen in.** every sample frontend's `index.html` and `Dioxus.toml`

**When you want this.** Every frontend needs the HTML page dx builds around the
WebAssembly. Keep it as small as possible: everything else is done from Rust.

**The shape.** `index.html` holds the viewport meta tag, the favicon link at
its fixed address and the `#main` element Dioxus mounts into. Its
`{app_title}` placeholder is filled from `Dioxus.toml`, which sets only the
title and leaves everything else at dx's defaults.

**Code.**

```html
<!-- From CodeBrix.WebPlatform/samples/WorkSite/frontend/index.html -->
<!DOCTYPE html>
<html lang="en">
    <head>
        <title>{app_title}</title>
        <meta content="text/html;charset=utf-8" http-equiv="Content-Type">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta charset="UTF-8">
        <link rel="icon" type="image/svg+xml" href="/assets/favicon.svg">
    </head>
    <body>
        <div id="main"></div>
    </body>
</html>
```

```toml
# From CodeBrix.WebPlatform/samples/WorkSite/frontend/Dioxus.toml
# Settings for `dx` (the Dioxus build tool). Only the page title is set here (it fills
# `{app_title}` in index.html); everything else keeps dx's defaults.
[application]
name = "WorkSite"

[web.app]
title = "WorkSite"
```

**Watch for.**
- The page carries no classes on `html` or `body`; WorkSite puts them on from
  Rust (see "Put the page language and base classes on html and body from
  Rust" in BLUEPRINTS-BrowserInterop.md).
- No script tags: the application writes no JavaScript.

**See also.** "Set the page title in Dioxus.toml and the page's frame in
index.html", for a page that is dark from the first paint.

### Set the page title in Dioxus.toml and the page's frame in index.html

**Also seen in.** every platform frontend (WorkSite, ApplicationSplitter, the
add-in samples).

**When you want this.** The browser tab needs a title, the page a dark
background before the WebAssembly has started, and the site icon must be found
before the application runs.

**The shape.** `Dioxus.toml` sets the application name and the page title;
`index.html` uses `{app_title}` for it, puts Tailwind classes for the colour
scheme and background on `html` and `body` (so the page is dark from the
first paint), links the icon at a fixed path, and holds the `main` element
Dioxus mounts into.

**Code.**

```toml
# From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/Dioxus.toml
# Settings for `dx` (the Dioxus build tool). Only the page title is set here (it fills `{app_title}` in index.html).
[application]
name = "soundandpicture"

[web.app]
title = "SoundAndPicture"
```

```html
<!-- From CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/index.html -->
<!DOCTYPE html>
<html lang="en" class="scheme-dark bg-slate-950">
    <head>
        <title>{app_title}</title>
        <meta content="text/html;charset=utf-8" http-equiv="Content-Type">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta charset="UTF-8">
        <link rel="icon" type="image/x-icon" href="/assets/favicon.ico">
    </head>
    <body class="min-h-dvh bg-slate-950 font-sans text-slate-100 antialiased">
        <div id="main"></div>
    </body>
</html>
```

**Watch for.**
- The icon at `/assets/favicon.ico` works only because the frontend declares
  that asset without a hash suffix (see "Report a panic on the console and
  keep the start address before launching" in
  BLUEPRINTS-AppStructureAndStartup.md).
- No inline `style` attribute here or anywhere: the site's
  Content-Security-Policy forbids them.

**See also.** "Generate the stylesheet from the Rust files with the packaged
Tailwind" in BLUEPRINTS-StylingAndTheming.md; "Write the host page and keep
its title in Dioxus.toml", for a page with no classes of its own.

### Let the build write the cargo configuration that keeps the build offline

**Also seen in.** every materialized frontend's `.cargo/config.toml`, WorkSite's
among them

**When you want this.** You want to know why plain `cargo check --offline
--target wasm32-unknown-unknown` works in `frontend/` after `generate`, why
cargo never touches the network, and why a crate you added to `Cargo.toml`
that the frontend did not get from the platform or a bundle fails with cargo
unable to find it.

**The shape.** `MaterializeAsync` writes `.cargo/config.toml` from the build
program's `CrateMode`. In `CrateMode.PlatformCratesOnly` it replaces crates.io
with the vendored folder, sets cargo offline, and patches the shared crate's
name to the frontend's own copy. The file is BUILD OUTPUT and is rewritten
every time: never edit or commit it. The block below is that generated file,
shown so you can recognise it.

**Code.**

```toml
# Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/frontend/.cargo/config.toml
# Written by CodeBrix.WebPlatform.FrontendBuilder when the frontend is materialized.
# Build output: never edit it and do not commit it; it is rewritten from the build program's
# options (PlatformFrontendOptions.CrateMode) every time.
#
# CrateMode.PlatformCratesOnly: every crate comes from the vendored folder (the platform's crates
# and those of the crate bundles the build program registered) and cargo never uses the network.
# A crate that is not in that folder is an error; to add crates of the application's own, switch
# the build program to CrateMode.ApplicationAddsCrates.
[source.crates-io]
replace-with = "codebrix-webplatform-crates"

[source.codebrix-webplatform-crates]
directory = "platform/vendor"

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

**Watch for.**
- The `[patch.crates-io]` entries mean a path crate of the application's own
  that names `codebrix-webplatform` or `codebrix-webplatform-types` by version
  gets the frontend's own copy, so their types are the same.
- Never edit this file and never commit it; the crate mode is the build
  program's `CrateMode` option, and WorkSite's frontend gets the same file
  from the default mode.

**See also.** AGENT-README.txt, THE PLATFORM'S CRATES and GIT: WHAT IS BUILD
OUTPUT; "Describe one frontend application served at the site root".

### Let the platform keep each frontend's Cargo.lock in step

**When you want this.** Each frontend's `Cargo.lock` is the application's own
and is committed, but a platform upgrade can move a crate to a version the
lock file does not name.

**The shape.** The first materialize writes the platform's lock file as the
starting point with a MARKER LINE as its third line. While the marker is there,
materialize runs `cargo update --offline -p <crate>` for exactly the entries a
platform upgrade made stale; commit what it changed. Removing the line hands
the file to you (materialize then only reports the command to run).

**Code.**

```toml
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/Cargo.lock
# This file is automatically @generated by Cargo.
# It is not intended for manual editing.
# CodeBrix.WebPlatform keeps this file in step with the platform's crates. Remove this line to manage the file yourself.
version = 4
```

**Watch for.**
- Never move the marker line: cargo keeps a comment on the third line but
  deletes one at the end of the file.
- Each of the three frontends has its own lock file even though they share the
  vendor folder.

**See also.** AGENT-README.txt, THE FRONTEND'S Cargo.lock.

## The build program

### Give the application a build program that calls the FrontendBuilder

**Also seen in.** CodeBrix.WebPlatform/samples/ApplicationSplitter/build (several
frontend applications), CodeBrix.WebPlatform/samples/SoundAndPicture/build, the
add-in repositories' samples (GraphicsDemo, BrixInvaders, ...) - each has a
`*.BuildFrontend` program built the same way (see "Compare the samples'
build programs")

**When you want this.** Every platform application. The frontend is a Rust
crate, but the client code it calls is generated from the compiled backend,
the platform's crates have to be written into it, and dx has to run with the
packaged tools. A small .NET console program does all of that with one
command, the same way on Windows, macOS and Linux - no shell scripts.

**The shape.** A console project under `build/` references the FrontendBuilder
library. One class (`Builder`) holds the commands; each generic step is one
call on a `PlatformFrontend` the class creates lazily from the application's
options: `CheckPrerequisitesAsync`, `MaterializeAsync` (the `generate`
command), `BuildAsync` and `ServeAsync`. The application's own steps
(containers, `.env`, a certificate, the notices file) sit beside those calls
in their own small classes.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
/// <summary>
/// The commands of WorkSite.BuildFrontend. The generic frontend work - the prerequisite check, writing
/// the generated client code, the shared crate, the platform's crates and the cargo
/// configuration into the frontend, running dx, the platform's notices - is done by
/// CodeBrix.WebPlatform.FrontendBuilder's <see cref="PlatformFrontend"/>, with WorkSite's
/// settings from <see cref="WorkSiteFrontend"/>; WorkSite's own steps are in <see cref="Steps"/>.
/// </summary>
public sealed class Builder
{
    private readonly ToolRunner _runner;
    private readonly BuilderPaths _paths;
    private readonly Prerequisites _prerequisites;
    private readonly DevCertificateStep _certificate;
    private readonly ContainerStep _containers;
    private PlatformFrontend _frontend;

    /// <summary>
    /// Creates the builder for a WorkSite folder.
    /// </summary>
    /// <param name="layout">The WorkSite folders.</param>
    /// <param name="output">Where progress and program output go.</param>
    public Builder(WorkSiteLayout layout, TextWriter output)
    {
        _runner = new ToolRunner(output);
        _paths = new BuilderPaths(layout);
        _prerequisites = new Prerequisites(_runner, _paths);
        _certificate = new DevCertificateStep(_runner);
        _containers = new ContainerStep(_runner, _paths);
    }

    /// <summary>The paths this builder works with.</summary>
    public BuilderPaths Paths => _paths;

    /// <summary>
    /// The platform's frontend builder with WorkSite's settings. Created on first use.
    /// </summary>
    public PlatformFrontend Frontend
        => _frontend ??= new PlatformFrontend(WorkSiteFrontend.CreateOptions(_paths, _runner.Output));
```

The `generate` command is the platform's materialize step and nothing else:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    public Task GenerateAsync(CancellationToken cancellationToken = default) => Frontend.MaterializeAsync(cancellationToken);
```

The `build` command checks first (materialize builds the backend, which is
slow), materializes, then has dx build the Release site straight into the
backend project's folder:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    public async Task BuildAsync(CancellationToken cancellationToken = default)
    {
        Require((await Frontend.CheckPrerequisitesAsync(cancellationToken).ConfigureAwait(false)).Problems);
        await GenerateAsync(cancellationToken).ConfigureAwait(false);
        if (!File.Exists(_paths.Layout.NoticesFile))
        {
            throw new BuilderException($"{_paths.Layout.NoticesFile} does not exist; it is WorkSite's own notices file and is part of the sample.");
        }

        var built = await Frontend.BuildAsync(FrontendConfiguration.Release, _paths.ApiProjectDirectory, cancellationToken).ConfigureAwait(false);
        // After every build (a full build removes the files it did not write itself); written
        // with its compressed copies, as the build writes its own files.
        Frontend.WriteBuiltFile(_paths.ApiProjectDirectory, BuilderPaths.BuiltNoticesFileName,
            CombineNotices(File.ReadAllText(_paths.Layout.NoticesFile), PlatformCrates.ReadNotices()), FrontendConfiguration.Release, cancellationToken);
        _runner.Say($"The frontend is built: {built.BuiltFileCount + 1} files in {built.BuiltFrontendDirectory}");
    }
```

**Watch for.**
- `MaterializeAsync` must run before `BuildAsync` or `ServeAsync`; neither
  does it by itself (AGENT-README, STEP 3). That is why both commands call
  `GenerateAsync` first.
- `BuildAsync` and `ServeAsync` run the prerequisite check themselves and
  refuse when something is missing, but calling `CheckPrerequisitesAsync`
  first is still worth it: it fails before the backend build that
  materialize starts (AGENT-README, STEP 3 names WorkSite's build program as
  the example).
- The second argument of `BuildAsync` is the backend PROJECT FOLDER (its
  content root), not `frontend-built/`; the library appends the fixed folder
  name itself and fills it with exactly the built site, its `.br`/`.gz`
  copies and the manifest the backend reads.
- `built.BuiltFileCount` counts dx's files only; WorkSite adds one for its
  notices file when it reports the total.
- Every step failure is a `FrontendBuildException` whose message says what to
  do; a contract gap in the backend carries BackendMapper's exception, with
  every problem, as the inner exception.

**See also.** AGENT-README.txt, FRONTENDBUILDER API REFERENCE: BUILDING A
FRONTEND (STEP 1, STEP 2, STEP 3).

### Reference the FrontendBuilder and the host-tools package for every build machine

**Also seen in.** every sample's `build/*.BuildFrontend/*.csproj`, for example
`CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/ApplicationSplitter.BuildFrontend.csproj`
and
`CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/SoundAndPicture.BuildFrontend.csproj`

**When you want this.** Setting up the build program's project file. dx and
wasm-bindgen are native programs, so they come in one host-tools package per
build platform (operating system and processor); the project names all of
them, each only on its own platform, so the solution restores on any of the
build machines and downloads only the programs of the machine it runs on.

**The shape.** One property holds the single version every CodeBrix.WebPlatform
package of the application uses. The FrontendBuilder reference brings Core,
BackendMapper, WasmShrink (wasm-opt), the libgit2 library dx needs and the
Rust tooling, and copies the platform's crates beside the program
(`frontend-crates/`). Five conditional item groups pick the host-tools
package for the operating system and process architecture; each copies its
programs to `frontend-tools/<rid>/` beside the build program, where the
FrontendBuilder looks first.

**Code.**

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/WorkSite.BuildFrontend.csproj -->
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <TargetFramework>net10.0</TargetFramework>
  <AssemblyName>WorkSite.BuildFrontend</AssemblyName>
  <RootNamespace>WorkSite.BuildFrontend</RootNamespace>
  <IsPackable>false</IsPackable>
</PropertyGroup>

<PropertyGroup>
  <!--
    The published CodeBrix.WebPlatform packages, from nuget.org: ONE version for all of them, as
    they are published together (THE SAMPLES' PACKAGES in the root MAINTAINER-README.txt).
  -->
  <WebPlatformPackageVersion><!-- the one version --></WebPlatformPackageVersion>
</PropertyGroup>

<ItemGroup>
  <!--
    CodeBrix.WebPlatform.FrontendBuilder brings CodeBrix.WebPlatform.Core, .BackendMapper,
    .WasmShrink (wasm-opt), CodeBrix.LibGit2 (the libgit2 library dx needs to start) and
    CodeBrix.RustTools with it, and copies the platform's crates beside this program
    (frontend-crates/).
  -->
  <PackageReference Include="(the FrontendBuilder package)" Version="$(WebPlatformPackageVersion)" />
</ItemGroup>

<!--
  dx and wasm-bindgen: the host-tools package of the machine this program is built and run on.
  All five are named, each only on its own platform, so the sample restores on any of them; the
  package copies its programs beside this program (frontend-tools/<rid>/).
-->
<ItemGroup Condition="$([MSBuild]::IsOSPlatform('Linux')) And '$([System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture)' == 'X64'">
  <PackageReference Include="(the FrontendBuilder LinuxX64 host-tools package)" Version="$(WebPlatformPackageVersion)" />
</ItemGroup>
<!-- ... the same for Linux Arm64, Windows X64, OSX Arm64 and OSX X64 ... -->
```

**Watch for.**
- The build program needs no other package: Tailwind comes through the
  host-tools package's Styling dependency (nothing to install, and a
  Tailwind on PATH is never used), wasm-opt through WasmShrink.
- There is no `nuget.config` and no local feed; the build program's tests
  check that (see "Guard the application's own rules with ordinary tests" in
  BLUEPRINTS-Testing-BuildProgramAndFrontend.md).
- The backend's Core and Backend references name the same version by hand
  (MAINTAINER-README, THE PLATFORM'S PACKAGES): move all three together.
- A split build needs the FrontendBuilder and the host-tools package at the
  same version (it fails when dx does not report its shared chunks).
- No C compiler is installed either: dx and wasm-bindgen arrive prebuilt.
  Rust (rustup) with the `wasm32-unknown-unknown` target is the developer's
  own.

**See also.** AGENT-README.txt, HOST TOOLS and INSTALLATION; "Get wasm-opt
into the build without installing it" in BLUEPRINTS-DeploymentAndSize.md;
"Get the packaged Tailwind into the build without installing anything" in
BLUEPRINTS-StylingAndTheming.md.

### Keep the application's FrontendBuilder settings in one class

**Also seen in.** `CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs`
(its options list several `FrontendApplicationOptions`)

**When you want this.** The options object is the whole description of the
frontend for the platform. Building it in one static method gives the
commands one source of truth, and gives a test one thing to check.

**The shape.** A static class returns a `PlatformFrontendOptions` built from
the application's paths: the frontend crate folder, the backend project (which
materialize builds in Release), the backend assembly to map, the type
mapping, the cargo features `serve` turns on, and where progress goes.
Everything else - crate mode, tool paths, the folder layout inside the
frontend - is left to the platform's defaults.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/WorkSiteFrontend.cs
public static class WorkSiteFrontend
{
    /// <summary>The frontend's cargo feature that switches on hot reload for <c>serve</c>.</summary>
    public const string DevToolsFeature = "devtools";

    /// <summary>
    /// The .NET-to-Rust type mapping WorkSite generates its client code with. It is the
    /// platform's default mapping; this is the place to change it for the whole application, for
    /// example <c>types.Map&lt;decimal&gt;(new RustType("Money") { Import = "crate::money::Money" })</c>.
    /// </summary>
    /// <returns>The mapping.</returns>
    public static RustTypeMap CreateTypeMap() => new RustTypeMap();

    /// <summary>
    /// The options WorkSite's frontend is built with.
    /// </summary>
    /// <param name="paths">The WorkSite paths.</param>
    /// <param name="output">Where progress lines go.</param>
    /// <returns>The options.</returns>
    public static PlatformFrontendOptions CreateOptions(BuilderPaths paths, TextWriter output)
        => new PlatformFrontendOptions
        {
            FrontendDirectory = paths.Layout.Frontend,
            BackendProjectPath = paths.ApiProject,
            BackendAssemblyPath = paths.ApiAssembly,
            Types = CreateTypeMap(),
            ServeFeatures = { DevToolsFeature },
            Output = output,
        };
}
```

**Watch for.**
- The layout inside the frontend is fixed and is not an option:
  `src/generated`, `platform/codebrix-webplatform`, `platform/vendor`,
  `.cargo/config.toml`, `target/dx-home`, `tailwind.css` and
  `assets/generated/tailwind.css`. A Dioxus.toml that moves the Tailwind
  files makes materialize fail first.
- Nothing about the backend itself (the request marker, the session-refresh
  path) is set here: the backend declares it with attributes and the
  generated code carries it.
- `ClientOptions` is left unset, so the generated hub code calls the shared
  crate's SignalR client (`codebrix_webplatform::signalr`); the AGENT-README
  says to leave `SignalRModulePath` alone.
- `ServeFeatures` is a get-only list: add to it with the collection
  initializer, as here. The feature must exist in the frontend's Cargo.toml
  (it enables dioxus/devtools for hot reload).

**See also.** AGENT-README.txt, PlatformFrontendOptions (FRONTENDBUILDER API
REFERENCE) and BACKENDMAPPER API REFERENCE: TYPE MAPPING.

### Describe one frontend application served at the site root

**Also seen in.** the WorkSite build program (one application); ApplicationSplitter
(several, through `Applications`).

**When you want this.** The site has a single frontend application and it
should answer at `/`, with the backend handing every path its API does not
answer to that application's page.

**The shape.** `PlatformFrontendOptions` with `FrontendDirectory` set and no
`ApplicationName`: an application without a name is served at the site root.
`BackendProjectPath` names the backend project (built in Release by
`MaterializeAsync` so its contract can be read); `CrateMode.PlatformCratesOnly`
keeps the frontend to the platform's crates and the registered bundles,
offline; `Output` receives progress lines. The method is public so a test can
make the same options.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    /// <summary>
    /// The sample's one frontend application, frontend/, without a name: it is served at the site root, and the
    /// backend answers every path its API does not with the application's page. Its Cargo.toml declares the
    /// <c>devtools</c> feature, which <c>serve</c> switches on for hot reload.
    /// </summary>
    /// <param name="root">The sample's folder.</param>
    /// <param name="output">Where progress is written.</param>
    /// <returns>The options for the platform's FrontendBuilder.</returns>
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output) => new PlatformFrontendOptions
    {
        FrontendDirectory = Path.Combine(root, "frontend"),
        BackendProjectPath = BackendProject(root),
        CrateMode = CrateMode.PlatformCratesOnly,
        ServeFeatures = { "devtools" },
        Output = output,
    };
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    private static string BackendProject(string root)
        => Path.Combine(root, "backend", "SoundAndPicture.Api", "SoundAndPicture.Api.csproj");
```

**Watch for.**
- `CrateMode.PlatformCratesOnly` is the default; the sample sets it
  explicitly. In this mode the frontend may name only the platform's crates
  and those of the registered bundles; the platform's other crate mode,
  `CrateMode.ApplicationAddsCrates`, is the one for a frontend that names
  crates of its own (AGENT-README.txt, THE PLATFORM'S CRATES).
- `ServeFeatures` names the frontend's `devtools` feature, which `serve`
  switches on and a build never does (see "Pass the hot-reload feature to
  serve").

**See also.** AGENT-README.txt, FRONTENDBUILDER API REFERENCE: BUILDING A
FRONTEND and THE PLATFORM'S CRATES.

### Find the application folder from wherever the build program runs

**Also seen in.** every other sample's build program has a `FindSampleRoot`
method, for example
`CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs`
(walks up from the program's own folder only)

**When you want this.** The build program is started with
`dotnet run --project build/...` from the sample folder, from the repository
root, or from an editor whose working folder is the program's output folder.
It should find the application in all of those cases without a setting.

**The shape.** The application's solution file is the marker. `Find` walks up
from a starting folder and, at each level, also looks in
`samples/<App>` below it; `Main` tries the current folder first, then the
program's own folder, and `--root` overrides both. Every other path hangs off
the root.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/WorkSiteLayout.cs
    public static WorkSiteLayout Find(string start)
    {
        if (string.IsNullOrWhiteSpace(start))
        {
            return null;
        }

        for (var directory = new DirectoryInfo(Path.GetFullPath(start)); directory != null; directory = directory.Parent)
        {
            if (IsRoot(directory.FullName))
            {
                return new WorkSiteLayout(directory.FullName);
            }

            var nested = Path.Combine(directory.FullName, "samples", "WorkSite");
            if (IsRoot(nested))
            {
                return new WorkSiteLayout(nested);
            }
        }

        return null;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Program.cs
        var layout = root != null
            ? (WorkSiteLayout.IsRoot(root) ? new WorkSiteLayout(root) : null)
            : WorkSiteLayout.Find(Directory.GetCurrentDirectory()) ?? WorkSiteLayout.Find(AppContext.BaseDirectory);
        if (layout == null)
        {
            Console.Error.WriteLine("The WorkSite folder (samples/WorkSite) was not found. Run from inside it or pass --root.");
            return 2;
        }
```

A build program kept in one file does the same with a private method: walk up
from the program's own folder, then from the current folder (for a program
built elsewhere with `--artifacts-path`), until a folder holds the
application's solution file, and fail with a message that says what to do:

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    /// <summary>
    /// The sample's folder (the one with SoundAndPicture.slnx): above the program's own folder, or - when the program
    /// was built elsewhere, with --artifacts-path - the current folder or one above it.
    /// </summary>
    private static string FindSampleRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "SoundAndPicture.slnx")))
                {
                    return directory.FullName;
                }
            }
        }

        throw new InvalidOperationException("The sample's folder (the one with SoundAndPicture.slnx) was not found above " + AppContext.BaseDirectory + " or the current folder. Run the build program from inside the sample's folder.");
    }
```

**Watch for.**
- The tests use the same `Find(AppContext.BaseDirectory)` to reach the real
  sample folder from the test output folder (see "Guard the application's
  own rules with ordinary tests" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).
- Build every other path from the root with `Path.Combine`, never from the
  current folder: the program's own folder is its build output folder, and
  the current folder is wherever it happened to be started.

### Derive every path the build program uses from the layout

**When you want this.** The build program reads and writes many places:
the backend project and the assembly to map, the built-frontend folder, the
publish folder, the Compose file, the settings file. Naming each one once, as
a property computed from the root, keeps the commands free of path
arithmetic and lets a test pin the layout.

**The shape.** `BuilderPaths` wraps the layout. The assembly to map is the
Release build (materialize builds the backend in Release). The built-frontend
folder uses the platform's fixed name from Core rather than a string of its
own.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/BuilderPaths.cs
    /// <summary>The backend project folder.</summary>
    public string ApiProjectDirectory => Path.Combine(Layout.Backend, "WorkSite.Api");

    /// <summary>The backend project file.</summary>
    public string ApiProject => Path.Combine(ApiProjectDirectory, "WorkSite.Api.csproj");

    /// <summary>The backend assembly the client code is generated from (the Release build).</summary>
    public string ApiAssembly => Path.Combine(ApiProjectDirectory, "bin", "Release", "net10.0", "WorkSite.Api.dll");

    /// <summary>
    /// The folder the frontend build writes the built site into: frontend-built in the backend
    /// project folder (build output; the folder ignores itself in git). The backend serves it,
    /// and publishing the backend carries it along.
    /// </summary>
    public string BuiltFrontend => Path.Combine(ApiProjectDirectory, CodeBrix.WebPlatform.Core.Applications.BuiltFrontend.FolderName);

    /// <summary>The folder the build program writes build artifacts to (git ignores it).</summary>
    public string Artifacts => Path.Combine(Layout.Root, "artifacts");

    /// <summary>The published backend, which is the web image's build context.</summary>
    public string PublishDirectory => Path.Combine(Artifacts, "publish");

    /// <summary>The Compose file.</summary>
    public string ComposeFile => Path.Combine(Layout.Root, "docker", "compose.yaml");

    /// <summary>The settings file for the containers (git ignores it).</summary>
    public string EnvFile => Path.Combine(Layout.Root, ".env");

    /// <summary>The committed example of the settings file.</summary>
    public string EnvExampleFile => Path.Combine(Layout.Root, ".env.example");
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/BuilderPathsTests.cs
    [Fact]
    public void the_paths_hang_off_the_WorkSite_folder()
    {
        //Arrange
        var root = Path.Combine(Path.GetTempPath(), "repo", "samples", "WorkSite");
        var paths = new BuilderPaths(new WorkSiteLayout(root));

        //Assert
        paths.BuiltFrontend.Should().Be(Path.Combine(root, "backend", "WorkSite.Api", "frontend-built"));
        paths.PublishDirectory.Should().Be(Path.Combine(root, "artifacts", "publish"));
        paths.ComposeFile.Should().Be(Path.Combine(root, "docker", "compose.yaml"));
        paths.EnvFile.Should().Be(Path.Combine(root, ".env"));
        paths.BuiltNoticesFile.Should().Be(Path.Combine(root, "backend", "WorkSite.Api", "frontend-built", "THIRD-PARTY-NOTICES.txt"));
    }
```

**Watch for.** `BuiltFrontend.FolderName` (`frontend-built`) is fixed by the
platform: the build writes there and the backend serves from there. Do not
invent another name.

### Give the build program a command line with clear exit codes

**When you want this.** The build program is run by people, by editors and by
other scripts. A usage text, a fixed set of commands, Ctrl+C that cancels the
running step (and kills the programs it started), and exit codes that tell
"failed" from "used wrongly" make it pleasant in all three.

**The shape.** `Main` parses the arguments by hand (no command-line package),
finds the application folder, wires Ctrl+C to a `CancellationTokenSource`,
dispatches to the `Builder`, and turns the two expected exception types - the
application's own `BuilderException` and the platform's
`FrontendBuildException` - into a one-line "FAILED:" message and exit code 1.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Program.cs
    private const string Usage = """
        WorkSite.BuildFrontend - builds and runs the WorkSite sample. Works the same on Windows, macOS and Linux.

        Usage:  dotnet run --project build/WorkSite.BuildFrontend -- <command> [--root <WorkSite folder>]

        Everyday:
          run            check, build everything, start the two containers, print the site's address
                         (--skip-build reuses the frontend already built into the backend)
          stop           stop and remove the containers (the database is kept)
          build          generate, then build the frontend, with the notices, into the backend
                         project's frontend-built folder
          generate       build the backend, generate the Rust client code for its endpoints and hubs,
                         and write the platform's shared crate, crates and cargo configuration into
                         the frontend (after this, plain cargo works there, offline)
          serve          dx serve with hot reload, for frontend development
          check          report whether everything needed is installed, and where dx, wasm-bindgen,
                         Tailwind, wasm-opt and the libgit2 library dx needs come from (installs
                         nothing)

        Set-up:
          env            create .env with random secrets, if it does not exist
          cert           export the HTTPS development certificate for the web container

        Exit code 0 on success, 1 when a step failed, 2 for a usage error.
        """;
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Program.cs
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };
        var builder = new Builder(layout, Console.Out);
        try
        {
            switch (command.ToLowerInvariant())
            {
                case "check":
                    return await builder.CheckAsync(cancellation.Token).ConfigureAwait(false) ? 0 : 1;
                case "generate":
                    await builder.GenerateAsync(cancellationToken: cancellation.Token).ConfigureAwait(false);
                    return 0;
                case "build":
                    await builder.BuildAsync(cancellation.Token).ConfigureAwait(false);
                    return 0;
                case "serve":
                    return await builder.ServeAsync(cancellation.Token).ConfigureAwait(false);
                case "env":
                    builder.CreateEnvFile();
                    return 0;
                case "cert":
                    await builder.ExportCertificateAsync(cancellation.Token).ConfigureAwait(false);
                    return 0;
                case "run":
                    await builder.RunAsync(skipBuild, cancellation.Token).ConfigureAwait(false);
                    return 0;
                case "stop":
                    await builder.StopAsync(cancellation.Token).ConfigureAwait(false);
                    return 0;
                default:
                    Console.Error.WriteLine($"Unknown command '{command}'.{Environment.NewLine}{Environment.NewLine}{Usage}");
                    return 2;
            }
        }
        catch (Exception exception) when (exception is BuilderException or FrontendBuildException)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine("FAILED: " + exception.Message);
            return 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Cancelled.");
            return 1;
        }
```

The application's own failures use one small exception type whose message
says what to do, and a helper that turns a list of problems into it:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    private static void Require(IReadOnlyList<string> problems)
    {
        if (problems.Count > 0)
        {
            throw new BuilderException("Something this step needs is missing:" + Environment.NewLine + string.Join(Environment.NewLine, problems.Select(p => "  - " + p)));
        }
    }
```

**Watch for.**
- `serve` returns dx's own exit code; cancelling the token stops dx.
- Only the two expected exception types are caught; anything else is a bug
  and keeps its stack trace.

**See also.** "Give the build program check, generate, build, run and serve
commands", the same command line in a single file.

### Give the build program check, generate, build, run and serve commands

**Also seen in.** `CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs`
(the same `Main`, with an application name for `build` and `serve`); the
build programs of the add-in samples (GraphicsDemo, AudioDemo, BrixInvaders
and the rest) follow the same command set.

**When you want this.** Every platform application needs one .NET program
that checks the machine, writes the generated code and crates into the
frontend, builds it into the backend, and starts things for development - no
shell scripts.

**The shape.** `Main` registers the bundles, makes one `PlatformFrontend`
from the options, reads `--debug` for the configuration, and switches on the
first argument: `check` prints the prerequisite report and fails when
anything is `Missing`; `generate` only materializes (after which plain cargo
works in `frontend/`); `build` materializes and builds into the backend's
`frontend-built/`; `run` builds and then starts the backend in Release at a
fixed address; `serve` materializes and runs `dx serve`. Ctrl+C cancels one
token that every step takes, and a `FrontendBuildException` is printed as its
message (it says what failed and what to do) with exit code 1.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    private const string Url = "http://localhost:5240";

    private const string Usage = """
        Usage: dotnet run --project build/SoundAndPicture.BuildFrontend -- <command>

          check            say what this machine has and what it lacks for a build
          generate         write the generated client code, the shared crate and the crates (the
                           platform's, the graphics bundles' and the audio bundle's) into the frontend
                           (after this, plain cargo works there)
          build [--debug]  generate, then build the frontend into the backend project's
                           frontend-built folder
          run [--debug]    build, then start the backend (http://localhost:5240/)
          serve            generate, then run `dx serve` (hot reload)
        """;
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    public static async Task<int> Main(string[] args)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        // The crate bundles: registered BEFORE anything is materialized, or the frontend's dependencies on
        // codebrix-webgpu, codebrix-webgpu-graphics and codebrix-audio are "no matching package". The order does not
        // matter; crates two bundles both carry (the browser binding crates) are written once.
        GraphicsCrates.Register();
        AudioCrates.Register();

        var root = FindSampleRoot();
        var frontend = new PlatformFrontend(CreateOptions(root, Console.Out));
        var configuration = args.Contains("--debug") ? FrontendConfiguration.Debug : FrontendConfiguration.Release;
        try
        {
            switch (args.FirstOrDefault())
            {
                case "check":
                    var report = await frontend.CheckPrerequisitesAsync(stop.Token);
                    foreach (var item in report.Items)
                    {
                        Console.WriteLine($"  {item.Kind,-12} {item.Status,-8} {item.Message}");
                    }

                    return report.Items.All(i => i.Status != PrerequisiteStatus.Missing) ? 0 : 1;

                case "generate":
                    await MaterializeAsync(frontend, stop.Token);
                    return 0;

                case "build":
                    await BuildAsync(frontend, root, configuration, stop.Token);
                    return 0;

                case "run":
                    await BuildAsync(frontend, root, configuration, stop.Token);
                    return Run("dotnet", $"run --project \"{BackendProject(root)}\" --configuration Release --no-launch-profile --urls {Url}", root);

                case "serve":
                    await MaterializeAsync(frontend, stop.Token);
                    return await frontend.ServeAsync(stop.Token);

                default:
                    Console.WriteLine(Usage);
                    return args.Length == 0 ? 0 : 2;
            }
        }
        catch (FrontendBuildException exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
```

The `run` command starts the backend as a child process and returns its exit
code:

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    private static int Run(string program, string arguments, string workingDirectory)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { WorkingDirectory = workingDirectory, UseShellExecute = false });
        process.WaitForExit();
        return process.ExitCode;
    }
```

**Watch for.**
- `run` passes `--no-launch-profile --urls`, so the address is the build
  program's constant and not a launch profile's.
- After a `build`, build the backend again before starting it with
  `--no-build`: the backend's output folder carries a copy of
  `frontend-built/` (MAINTAINER-README.txt, BUILDING AND RUNNING THE SAMPLE).
- `MaterializeAsync` must run before `BuildAsync` or `ServeAsync`; neither
  does it by itself, which is why every command but `check` calls it first.
- `check` never throws for something missing; it reports each prerequisite
  (Rust, Tailwind, wasm-opt, dx and wasm-bindgen, libgit2) and the program
  turns a `Missing` into exit code 1. `BuildAsync` and `ServeAsync` run the
  same check themselves and refuse to start.
- `generate` builds the backend (`MaterializeAsync` reads its assembly), so
  it is the slow step before the first `cargo check`.
- An unknown command prints the usage and exits with 2; no command at all
  prints it and exits with 0.

**See also.** AGENT-README.txt, FRONTENDBUILDER API REFERENCE: BUILDING A
FRONTEND (STEP 1 to STEP 3); "Give the build program a command line with
clear exit codes", the same commands split into classes.

### Run outside programs from the build program with one small runner

**When you want this.** The application's own steps start `dotnet` and
`docker`. A runner that passes arguments as a list (no quoting), captures the
output for error messages, can stay quiet, kills the whole process tree on
cancel, and tells "not found" from "failed" is all those steps need.

**The shape.** `ToolRunner.RunAsync` returns a `ToolResult` (`ExitCode`,
`NotFound`, `Output`, `Succeeded`). `Tail` keeps the last lines of a
program's output for a `BuilderException` message. The frontend build itself
does not go through it: the FrontendBuilder runs dx.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/ToolRunner.cs
        using var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => Handle(e.Data);
        process.ErrorDataReceived += (_, e) => Handle(e.Data);
        try
        {
            process.Start();
        }
        catch (Exception exception) when (exception is Win32Exception or FileNotFoundException)
        {
            return new ToolResult { ExitCode = -1, NotFound = true, Output = exception.Message };
        }

        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Already gone.
            }

            throw;
        }

        process.WaitForExit();
        return new ToolResult { ExitCode = process.ExitCode, Output = captured.ToString() };
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/ToolResult.cs
public sealed class ToolResult
{
    /// <summary>The program's exit code; -1 when it could not be started.</summary>
    public int ExitCode { get; init; }

    /// <summary>True when the program was not found.</summary>
    public bool NotFound { get; init; }

    /// <summary>Everything the program wrote, standard output and standard error together.</summary>
    public string Output { get; init; } = string.Empty;

    /// <summary>True when the program ran and exited with code 0.</summary>
    public bool Succeeded => !NotFound && ExitCode == 0;
}
```

**Watch for.**
- Standard input is redirected and closed at once, so a program that asks a
  question cannot hang the build.
- The second, parameterless `WaitForExit()` makes sure the asynchronous
  output handlers have finished before the captured text is read.
- Its tests run `dotnet --version`, a failing `dotnet` command and a program
  that does not exist (see "Test the build program's tool runner and
  certificate step with throw-away files" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

## Checking the machine and materializing the frontend

### Check the machine before slow work, and add checks of your own

**When you want this.** A `check` command that tells a new developer, in one
run, everything missing on the machine and how to fix it - the platform's
needs (Rust with the WebAssembly target, the packaged Tailwind, wasm-opt, dx
and wasm-bindgen, the libgit2 library dx loads) and the application's own
(here Docker with Compose).

**The shape.** `CheckPrerequisitesAsync` never throws for something missing;
it returns a report whose `Items` print as ready-made lines and whose
`Problems` lists the missing ones. The application probes its own tools with
its process runner and merges the two lists.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    public async Task<bool> CheckAsync(CancellationToken cancellationToken = default)
    {
        var report = await Frontend.CheckPrerequisitesAsync(cancellationToken).ConfigureAwait(false);
        var problems = new List<string>(report.Problems);
        foreach (var item in report.Items)
        {
            _runner.Say("  " + item);
        }

        var containers = await _prerequisites.CheckContainersAsync(cancellationToken).ConfigureAwait(false);
        foreach (var problem in containers)
        {
            _runner.Say("  MISSING  " + problem);
        }

        problems.AddRange(containers);
        _runner.Say(problems.Count == 0 ? "Everything required is installed." : $"{problems.Count} required item(s) missing.");
        return problems.Count == 0;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/Prerequisites.cs
    public async Task<IReadOnlyList<string>> CheckContainersAsync(CancellationToken cancellationToken = default)
    {
        var problems = new List<string>();
        var compose = await _runner.RunAsync("docker", new[] { "compose", "version" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (compose.NotFound)
        {
            problems.Add("docker was not found. Install Docker (Docker Engine on Linux, Docker Desktop on Windows and macOS).");
        }
        else if (!compose.Succeeded)
        {
            problems.Add("`docker compose` is not available. Install the Docker Compose plugin.");
        }
        else
        {
            var info = await _runner.RunAsync("docker", new[] { "info", "--format", "{{.ServerVersion}}" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!info.Succeeded)
            {
                problems.Add("The Docker engine is not running, or this user may not use it.");
            }
        }

        return problems;
    }
```

**Watch for.**
- The build program installs nothing; every message says how to install.
- The platform's check starts dx once (`dx --version`) with the libgit2
  library, so a passing check means dx really starts.
- `docker compose version` alone does not prove the engine runs; the second
  probe (`docker info`) does.

**See also.** AGENT-README.txt, STEP 1 - CheckPrerequisitesAsync
(`PrerequisiteReport`, `PrerequisiteItem`); "Check for Docker and Compose
before any container work" in BLUEPRINTS-DockerDeployment.md; "Check that
wasm-opt is available before a split build starts" in
BLUEPRINTS-DeploymentAndSize.md.

### Materialize the frontend so plain cargo works, offline, on a fresh clone

**Also seen in.** every sample's build program has a `generate` command

**When you want this.** Right after cloning, after changing the backend's
contract, or before running `cargo test` on the frontend. Until materialize
has run, the frontend does not compile with cargo or dx: the generated client
code, the shared crate, the vendored platform crates, the cargo configuration
and the generated Tailwind stylesheet are all build output.

**The shape.** `generate` is one call, `MaterializeAsync`. It builds the
backend in Release, maps it with BackendMapper, writes
`src/generated` (`api.rs`, `hubs.rs`, `models.rs`, `mod.rs` and a
`.gitignore`), the shared crate into `platform/codebrix-webplatform`, the
platform's crates into `platform/vendor`, `.cargo/config.toml` pointing cargo
at that folder, a starting `Cargo.lock` if there is none, and the Tailwind
stylesheet if it is missing. Only changed files are rewritten.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    /// <summary>
    /// <c>generate</c>: builds the backend, generates the Rust client code for its REST endpoints
    /// and hubs into the frontend's <c>src/generated</c> folder, and writes the platform's shared
    /// crate and crates into the frontend's <c>platform</c> folder and the cargo configuration
    /// into its <c>.cargo</c> folder (the platform's Materialize). <c>build</c> and <c>serve</c>
    /// do this first; run it alone to make the frontend compile with plain cargo, offline.
    /// </summary>
    /// <param name="cancellationToken">Stops the backend build.</param>
    /// <exception cref="FrontendBuildException">The backend does not build, or its contract is not
    /// fully declared.</exception>
    public Task GenerateAsync(CancellationToken cancellationToken = default) => Frontend.MaterializeAsync(cancellationToken);
```

The build program's own test shows what materialize writes, and that a
second run writes nothing:

```csharp
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend.Tests/WorkSiteFrontendTests.cs
        //Act
        var first = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);
        var second = await frontend.MaterializeAsync(TestContext.Current.CancellationToken);

        //Assert
        first.GeneratedFiles.Should().HaveCount(4);
        second.WasUpToDate.Should().BeTrue();
        Directory.EnumerateFiles(options.GeneratedClientDirectory).Select(Path.GetFileName).Order(StringComparer.Ordinal).Should().Equal(".gitignore", "api.rs", "hubs.rs", "mod.rs", "models.rs");
        File.ReadAllText(Path.Combine(options.GeneratedClientDirectory, RustClientGenerator.IgnoreFileName)).Should().Be(RustClientGenerator.IgnoreFileText, "the generated folder ignores itself in git");
        File.ReadAllText(Path.Combine(options.GeneratedClientDirectory, "hubs.rs")).Should().Contain("use codebrix_webplatform::signalr::{self as signalr,");
        File.ReadAllText(Path.Combine(options.GeneratedClientDirectory, "mod.rs")).Should()
            .Contain("pub const REQUEST_MARKER: &str = \"WorkSite\";")
            .And.Contain("pub const SESSION_REFRESH_PATH: &str = \"/api/auth/refresh\";")
            .And.Contain("pub fn configure_platform(on_session_refreshed: impl Fn(UserResponse) + 'static, on_session_ended: impl Fn() + 'static)");
        File.Exists(Path.Combine(options.SharedCrateDirectory, "src", "lib.rs")).Should().BeTrue();
        File.Exists(Path.Combine(options.SharedCrateDirectory, "src", "signalr", "mod.rs")).Should().BeTrue();
        first.VendorChanged.Should().BeTrue();
        // ... (a check that a dioxus-<version> folder exists under VendorDirectory, whatever the version)
        File.ReadAllText(options.CargoConfigurationFile).Should().Contain("directory = \"platform/vendor\"");
```

**Watch for.**
- Materialize fails, listing every gap, when the backend's contract is not
  fully declared. That is the moment a contract change reaches the
  frontend: run `generate`, then fix what the Rust compiler reports.
- On a fresh clone the order is: clone, `generate`, `cargo check`. If the
  packaged Tailwind is missing, materialize says the stylesheet was not
  generated (it does not fail), and cargo fails on the `asset!()` until a
  build has run (MAINTAINER-README, A FRESH CLONE).
- `frontend/Cargo.lock` is committed; its third line is the platform's
  marker line, which lets materialize bring stale platform-crate entries in
  step with `cargo update --offline -p ...`. Commit what the build changed
  there and never move the line.

**See also.** AGENT-README.txt, STEP 2 - MaterializeAsync, and THE FRONTEND'S
Cargo.lock.

### Know what the build does once and what it does per application

**When you want this.** You want to know what grows with each extra
application - in build time, on disk and in the build program - before you
add one.

**The shape.** `MaterializeAsync` does three things ONCE for the whole site:
builds the backend, maps it, and writes the platform's crates and the
registered bundles' into ONE vendor folder (in the first application's
`platform/vendor`). It then does, PER APPLICATION, in its own folder: the
generated client code, the platform's shared crate, `.cargo/config.toml`,
the Cargo.lock check, and a missing Tailwind stylesheet. `BuildAsync` then
runs dx once per application, each from a clean `target/dx`, and fills
`frontend-built/` once all are built.

**Code.**

The build program's own usage text is the plainest summary:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
    private const string Usage = """
        Usage: dotnet run --project build/ApplicationSplitter.BuildFrontend -- <command>

          check            say what this machine has and what it lacks for a build
          generate         write the generated client code, the shared crate and the crates
                           into each of the three frontends (after this, plain cargo works there)
          build [name] [--debug]
                           generate, then build the three frontends into the backend project's
                           frontend-built folder; with a name (app for the one at the site root,
                           or sales, or admin) only that one, leaving the others' output in place
          run [--debug]    build, then start the backend (http://localhost:5210/)
          serve [name]     generate, then run `dx serve` (hot reload) for one application:
                           no name for the one at the site root, or sales, or admin
        """;
```

**Watch for.**
- Each application has its own `target/` (cargo's compiled crates, kept
  between builds) and its own dx data folder (`target/dx-home`): a second
  application compiles the shared crates again for itself.
- Only changed files are rewritten when materializing, so cargo does not
  recompile an unchanged application (AGENT-README.txt, PERFORMANCE TIPS).
- Each application keeps its own committed Cargo.lock with the platform's
  marker line; a package update that moves a crate brings each of them in
  step.
- The vendor folder follows the FIRST application: reordering the list moves
  it.

**See also.** AGENT-README.txt, STEP 2 - MaterializeAsync and STEP 3; "Share
one vendor folder of crates between all frontend applications" in
BLUEPRINTS-SplittingIntoSeveralApplications.md; "Print what each crate bundle
brought when you materialize".

## Crate bundles from add-in packages

### Register the crate bundles of two add-in families in one build program

**Also seen in.** GraphicsDemo (CodeBrix.WebPlatform.WebGpu, graphics bundles
only), AudioDemo (CodeBrix.WebPlatform.Audio, audio bundle only).

**When you want this.** The frontend names crates that come from two add-in
packages (here the graphics crates and the audio crate). Each package brings
its crates as a crate bundle, and nothing registers itself: a package that is
only referenced adds no crate.

**The shape.** The build program references each package and makes each
package's one registration call before anything is materialized. The order of
the calls does not matter, and crates two bundles both carry (the browser
binding crates) are written once. `GraphicsCrates.Register()` registers the
WebGpu package's bundle first, so the graphics package's one call covers both
WebGpu bundles.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
        // The crate bundles: registered BEFORE anything is materialized, or the frontend's dependencies on
        // codebrix-webgpu, codebrix-webgpu-graphics and codebrix-audio are "no matching package". The order does not
        // matter; crates two bundles both carry (the browser binding crates) are written once.
        GraphicsCrates.Register();
        AudioCrates.Register();
```

The project file references the packages that carry the bundles, beside the
FrontendBuilder:

```xml
<!-- Adapted from CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/SoundAndPicture.BuildFrontend.csproj -->
  <ItemGroup>
    <!--
      CodeBrix.WebPlatform.FrontendBuilder brings Core, BackendMapper, WasmShrink (wasm-opt), CodeBrix.LibGit2 and
      CodeBrix.RustTools with it, and copies the platform's crates beside this program (frontend-crates/).
    -->
    <PackageReference Include="(the FrontendBuilder package)" Version="$(WebPlatformPackageVersion)" />
    <!--
      The graphics crate codebrix-webgpu-graphics as a crate bundle, and through its dependency the WebGpu package's
      bundle (wgpu, glam and the canvas host codebrix-webgpu): the packages copy webgpu-graphics-crates/ and
      webgpu-crates/ beside this program, and Program registers them (GraphicsCrates.Register registers the WebGpu
      bundle first).
    -->
    <PackageReference Include="(the CodeBrix.WebPlatform.WebGpu.Graphics package)" Version="$(WebGpuPackageVersion)" />
    <!--
      The audio crates (codebrix-audio, lewton, ogg and the browser binding crates at the platform's versions) as a
      crate bundle: the package copies audio-crates/ beside this program, and Program registers the bundle.
    -->
    <PackageReference Include="(the CodeBrix.WebPlatform.Audio package)" Version="$(AudioPackageVersion)" />
  </ItemGroup>
```

The package identifiers are replaced by the libraries' names above; the
application's own project file is the source of truth.

**Watch for.**
- Register BEFORE `MaterializeAsync` (and so before any build or serve that
  materializes); otherwise the frontend's dependencies on `codebrix-webgpu`,
  `codebrix-webgpu-graphics` and `codebrix-audio` are "no matching package".
- Each add-in family pins CodeBrix.WebPlatform.Core exactly. The WebGpu
  packages and the Audio package must pin the same platform version as the
  FrontendBuilder the build program references, or NuGet reports a version
  conflict and the two cannot be used together.
- A bundle must not bring a version of a crate that the platform or another
  bundle carries in a different version; on such a clash nothing is written
  and one FrontendBuildException lists every crate (AGENT-README.txt, CRATE
  BUNDLES).
- After moving to a new add-in package whose crate version did not change,
  nothing has to be deleted by hand: cargo by itself would keep its compiled
  copy of a vendored crate whose version and path are unchanged, but the
  materialize step sees a crate whose content changed under the same version,
  has it compiled again on the next build, and names it in
  `MaterializeResult.RecompiledCrates` (AGENT-README.txt, FRONTENDBUILDER API
  REFERENCE: BUILDING A FRONTEND).

**See also.** "Print what each crate bundle brought when you materialize";
AGENT-README.txt, CRATE BUNDLES; the Audio package's AGENT-README, THE BUILD
PROGRAM SIDE.

### Print what each crate bundle brought when you materialize

**When you want this.** You register several crate bundles and want the build
program's output to say which crates each one added to the vendor folder and
which it shared with the platform or an earlier bundle - the first thing to
look at when a crate is missing or a clash is reported.

**The shape.** `MaterializeAsync` returns a result whose `CrateBundles` holds
one outcome per registered bundle: its name, where it came from, the crates
it added (`AddedCrates`) and the ones already carried identically
(`SharedCrates`, of which one copy is kept). The build program prints them
after every materialize, so `generate`, `build`, `run` and `serve` all show
them.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    private static async Task MaterializeAsync(PlatformFrontend frontend, CancellationToken cancellationToken)
    {
        var materialized = await frontend.MaterializeAsync(cancellationToken);
        // What each crate bundle brought: the crates it added to the vendor folder, and the ones the platform (or an
        // earlier bundle) already carried identically, of which one copy is kept.
        foreach (var bundle in materialized.CrateBundles)
        {
            Console.WriteLine($"  crate bundle \"{bundle.Name}\" from {bundle.Origin}: {bundle.AddedCrates.Count} crates added, {bundle.SharedCrates.Count} shared");
            Console.WriteLine("    added:  " + string.Join(", ", bundle.AddedCrates));
            Console.WriteLine("    shared: " + string.Join(", ", bundle.SharedCrates));
        }
    }
```

**See also.** AGENT-README.txt, CRATE BUNDLES (step 4).

## The development server

### Run the dev server with hot reload from the build program

**Also seen in.** every sample build program's `serve` command

**When you want this.** Working on pages: dx serve rebuilds and hot-reloads
the frontend as you edit. The build program starts it with the packaged dx,
the packaged Tailwind first on its PATH, its own DX_HOME and the libgit2
library dx needs - things a bare `dx serve` would not get.

**The shape.** `serve` checks, materializes, then calls `ServeAsync`, which
runs `dx serve --platform web --features devtools` in the frontend folder
(the feature comes from `ServeFeatures` in the options) and returns dx's exit
code when the token is cancelled.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    /// <summary>
    /// <c>serve</c>: runs <c>dx serve</c> with hot reload for frontend development. The REST
    /// calls and the hubs need a backend; the frontend's Dioxus.toml sets no proxy for
    /// <c>/api</c>, so under <c>serve</c> they fail.
    /// </summary>
    /// <param name="cancellationToken">Stops dx.</param>
    /// <returns>dx's exit code.</returns>
    public async Task<int> ServeAsync(CancellationToken cancellationToken = default)
    {
        Require((await Frontend.CheckPrerequisitesAsync(cancellationToken).ConfigureAwait(false)).Problems);
        await GenerateAsync(cancellationToken).ConfigureAwait(false);
        return await Frontend.ServeAsync(cancellationToken).ConfigureAwait(false);
    }
```

**Watch for.**
- The REST calls and the hubs need a running backend. WorkSite's Dioxus.toml
  sets no proxy, so under `serve` they fail; a `[[web.proxy]]` table in the
  frontend's Dioxus.toml passes `/api` on to a backend (see "Pass /api from
  the dx development server to the backend").
- Hubs answer 403 forbidden_origin through the dev server's proxy, because
  the browser's Origin is the dev server's. The AGENT-README's answer is to
  list the dev server's origin in `AdditionalHubOrigins`, in Development
  only.
- `ServeAsync` neither splits the bundle nor compresses anything; use
  `build` to see the real output.

**See also.** AGENT-README.txt, STEP 3 (ServeAsync, THE DEV SERVER AND THE
BACKEND); "Pass the hot-reload feature to serve".

### Pass the hot-reload feature to serve

**Also seen in.** every sample's build program sets `ServeFeatures = { "devtools" }` (or the
same through a constant, as GraphicsDemo does); every frontend's Cargo.toml declares the
feature

**When you want this.** The `serve` command runs `dx serve` for hot reload. The frontends keep
Dioxus's devtools behind a cargo feature so no shipped build carries it, and the build program
has to switch that feature on for `serve` only.

**The shape.** The frontend's Cargo.toml declares `devtools = ["dioxus/devtools"]`. The build
program lists the feature in `ServeFeatures`; ServeAsync passes it as `--features devtools`
and BuildAsync never does.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/WorkSiteFrontend.cs
    /// <summary>The frontend's cargo feature that switches on hot reload for <c>serve</c>.</summary>
    public const string DevToolsFeature = "devtools";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/WorkSiteFrontend.cs
    public static PlatformFrontendOptions CreateOptions(BuilderPaths paths, TextWriter output)
        => new PlatformFrontendOptions
        {
            FrontendDirectory = paths.Layout.Frontend,
            BackendProjectPath = paths.ApiProject,
            BackendAssemblyPath = paths.ApiAssembly,
            Types = CreateTypeMap(),
            ServeFeatures = { DevToolsFeature },
            Output = output,
        };
```

```csharp
// From CodeBrix.WebPlatform.PlayTest/samples/ControlGallery/build/ControlGallery.BuildFrontend/Program.cs
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output) => new PlatformFrontendOptions
    {
        FrontendDirectory = Path.Combine(root, "frontend"),
        BackendProjectPath = BackendProject(root),
        CrateMode = CrateMode.PlatformCratesOnly,
        ServeFeatures = { "devtools" },
        Output = output,
    };
```

**Watch for.**
- With several applications, `FrontendApplicationOptions.ServeFeatures` can set the features
  per application; empty means the options' list.
- A feature named in `ServeFeatures` must exist in the frontend's Cargo.toml, and the two
  go together: `serve` passes exactly the listed features as `--features`, so a feature
  the build program does not list is never switched on, and dioxus/devtools (the hot
  reload) stays off.
- `ServeFeatures` is a get-only list: add to it with the collection initializer, as here.

**See also.** "Run the dev server with hot reload from the build program"; "Serve one
application of several with hot reload".

### Serve one application of several with hot reload

**When you want this.** You are working on the pages of one application and
want dx's development server with hot reload for it, at its own base path.

**The shape.** `ServeAsync(name, token)` runs `dx serve` in that application's
folder with `--base-path <name>` for a named one, after a `MaterializeAsync`.
With no name it serves the application without a name. It returns dx's exit
code when it ends; cancelling the token stops it. The frontend crate offers a
`devtools` feature for hot reload that a shipped build never enables; the
options' `ServeFeatures` switch it on for `serve` only (see "Pass the
hot-reload feature to serve").

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
                case "serve":
                    await frontend.MaterializeAsync(stop.Token);
                    return await frontend.ServeAsync(Name(args), stop.Token);
```

```toml
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/Cargo.toml
[features]
# Hot reload for `dx serve`; never enabled for a build that ships.
devtools = ["dioxus/devtools"]
```

**Watch for.**
- Serving never splits the bundle, whatever `WasmSplit` says: the split points
  are ordinary code that is already loaded. Use `build` or `run` to see the
  pieces.
- Serving compresses nothing (dx answers the browser itself).
- The application's REST calls need the backend running; without a
  `[[web.proxy]]` table (home and admin have none) they fail under `serve`,
  which is expected. See "Pass /api from the dx development server to the
  backend".
- dx serves at http://localhost:8080 (`/sales` below it for sales).

**See also.** AGENT-README.txt, ServeAsync and THE DEV SERVER AND THE BACKEND.

### Pass /api from the dx development server to the backend

**When you want this.** Under `serve` the pages come from dx's development
server at http://localhost:8080, but their REST calls and the hub must reach
the real backend.

**The shape.** A `[[web.proxy]]` table in the frontend's Dioxus.toml names the
backend's address; its path is the prefix passed on, with the full path and
query, WebSockets included. The proxy is at the site root, so it works for an
application served below a name. The backend runs separately, in Development,
at the port named.

**Code.**

```toml
# From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/sales/Dioxus.toml
# Settings for `dx` (the Dioxus build tool). The page title is set here (it fills `{app_title}` in
# index.html), and the development proxy below. The application's base path is NOT set here: the
# build program gives dx the application's name, so the name is written in one place only.
[application]
name = "splitter-sales"

[web.app]
title = "Sales"

# For `serve sales` only (dx's development server, http://localhost:8080/sales): dx passes every
# request below /api - the REST calls and the clock hub - on to the backend, which must be running
# at this address (the port `run` uses). A build ignores this. For the hub to connect through the
# proxy, the backend accepts the dx server's origin in Development (backend Program.cs).
[[web.proxy]]
backend = "http://localhost:5210/api"
```

The backend is started in a second terminal, from the sample folder, with
`dotnet run --project backend/ApplicationSplitter.Api -- --environment
Development --urls http://localhost:5210` (MAINTAINER-README.txt, THE
DEVELOPMENT PROXY); it serves the last build's sites too.

**Watch for.**
- REST calls work through the proxy as they are (the `X-Requested-With`
  marker passes through). Hubs answer 403 `forbidden_origin` unless the
  backend lists the dev server's origin in `AdditionalHubOrigins`, in
  Development only (the sample's backend Program.cs does this).
- Only the application that needs it gets the table; home and admin have none.

**See also.** AGENT-README.txt, THE DEV SERVER AND THE BACKEND.

## Comparing the samples' build programs

### Compare the samples' build programs

**When you want this.** Starting a build program for a new application, and deciding which
sample to copy: they share one skeleton (check, generate, build, run, serve) and differ in
the applications they declare, the crate bundles they register, the notices they write and a
few options. Every sample's build program is under `samples/<App>/build/<App>.BuildFrontend/`
in its repository.

**The shape.** Every build program builds a `PlatformFrontendOptions`, creates one
`PlatformFrontend`, registers its crate bundles first, and maps commands to
CheckPrerequisitesAsync, MaterializeAsync, BuildAsync (then WriteBuiltFile for the notices)
and ServeAsync. The table lists the variations.

| Sample | Commands | Applications (folder, served at) | Splitting | Shrinking | Crate bundles registered | Notices written into frontend-built/ | Other options and extras |
|---|---|---|---|---|---|---|---|
| WorkSite | check, generate, build, serve, env, cert, run [--skip-build], stop; --root, --help | one: frontend/ at / | off (unset) | default; always Release | none | THIRD-PARTY-NOTICES.txt = WorkSite's own file, then the platform's | settings in WorkSiteFrontend.cs: Types, BackendAssemblyPath, ServeFeatures devtools; checks prerequisites before build and serve; Docker steps; a test project |
| ApplicationSplitter | check, generate, build [name] [--debug], run [--debug], serve [name] | three: frontends/home at /, frontends/sales at /sales, frontends/admin at /admin | sales on, admin off, home unset | default; sales always shrunk | none | THIRD-PARTY-NOTICES.txt = the platform's | prints "(bundle splitting)" per application; looks for the sample folder above the program only |
| SoundAndPicture | check, generate, build [--debug], run [--debug], serve | one: frontend/ at / | off | default | Graphics (brings WebGpu), Audio | platform + WebGpu + Graphics + Audio | prints each bundle's added and shared crates |
| GraphicsDemo | check, generate, build [name] [--debug], run [--debug], serve name | two named: frontends/graphics at /graphics, frontends/animation at /animation; / is the backend's own wwwroot/index.html | both set false | default | Graphics, Animation (each brings WebGpu) | platform + WebGpu + Graphics + Animation; and SAMPLE-THIRD-PARTY-NOTICES.txt = the sample's own file | prints each bundle and each application's file count |
| BrixInvaders | check, generate, build [--debug], run [--debug], serve | one at / | off | default | GameEngine (brings WebGpu, Graphics, Audio) | platform + WebGpu + Graphics + Audio + GameEngine, then the sample's own file appended (SiteNotices) | prints each bundle's added and shared crates |
| GameEngineDemo | same five | one at / | off | default | GameEngine | platform + WebGpu + Graphics + Audio + GameEngine | prints each bundle's added crates |
| CardsAndDiceDemo | same five | one at / | off | default | CardsAndDice (brings the engine's and the rest) | platform + WebGpu + Graphics + Audio + GameEngine + Animation + CardsAndDice | prints each bundle's added crates |
| GoddessTempleDiscovery | same five | one at / | off | default | CardsAndDice | the same seven | refuses to materialize without frontend/Cargo.toml; prints each bundle's counts only |
| AudioDemo | same five | one at / | off | default | Audio | platform + Audio | prints the bundle's added and shared crates |
| PlotterDemo | same five | one at / | off | default | Plotter (brings WebGpu, Animation) | platform + WebGpu + Animation + Plotter | prints each bundle's added crates |
| ControlGallery | same five | one at / | off | default | Graphics | platform + WebGpu + Graphics | RollForward Major in the csproj; prints the build time; no bundle report; finds its folder by the backend project |

Every build program except WorkSite's, ApplicationSplitter's and GraphicsDemo's also prints
the compiler warnings dx reported (`built.CompilerWarnings`) after a build.

Every build program: CrateMode.PlatformCratesOnly (explicitly, or by default in WorkSite);
`ServeFeatures` naming the frontends' `devtools` feature, so `serve` gives hot reload;
Output to the console; the five conditional host-tools references; no Shrink,
KeepFunctionNames, CompressOutput, GenerateMissingStylesheet, SharedChunkThreshold or
SharedChunkLimit; FrontendBuildException caught and printed with exit code 1, usage errors
exit code 2.

The options of a build program with several applications, every one of them named:

```csharp
// From CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/build/GraphicsDemo.BuildFrontend/Program.cs
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output)
    {
        var options = new PlatformFrontendOptions
        {
            BackendProjectPath = BackendProject(root),
            CrateMode = CrateMode.PlatformCratesOnly,
            // `serve` builds with the frontends' devtools feature (dioxus/devtools: hot reload);
            // build and run never enable it.
            ServeFeatures = { DevToolsFeature },
            Output = output,
        };
        options.Applications.Add(new FrontendApplicationOptions { Name = "graphics", FrontendDirectory = Path.Combine(root, "frontends", "graphics"), WasmSplit = false });
        options.Applications.Add(new FrontendApplicationOptions { Name = "animation", FrontendDirectory = Path.Combine(root, "frontends", "animation"), WasmSplit = false });
        return options;
    }
```

**Watch for.**
- Copy WorkSite's build program when you want settings in their own class, checks of your
  own and tests; copy SoundAndPicture's (or the add-in sample of the add-in you use) for a
  single file; copy ApplicationSplitter's or GraphicsDemo's for several applications.
- The notices: a crate bundle's notices are NOT in PlatformCrates.ReadNotices; every sample
  that registers bundles writes each bundle's ReadNotices() too. Where the sample's own
  notices file goes differs: prepended (WorkSite), appended (BrixInvaders), a second file
  (GraphicsDemo), or not served at all.

**See also.** "Compare how the samples' build programs declare their applications", for
the one-application and several-application forms of the options; "Write one notices file
for the platform's crates and every bundle's" in BLUEPRINTS-DeploymentAndSize.md.

### Compare how the samples' build programs declare their applications

**When you want this.** You are writing a build program and want to see the
two forms the options take - one application, or a list of them - as the
samples use them, and what else each sample sets.

**The shape.** ONE application: `FrontendDirectory` (and `ApplicationName` to
serve it below a name). SEVERAL: leave both unset and add one
`FrontendApplicationOptions` per application to `Applications`, first one
first; everything else in the options is shared by all of them. No sample
uses `ApplicationName`.

**Code.**

One application, at the site root:

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/build/SoundAndPicture.BuildFrontend/Program.cs
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output) => new PlatformFrontendOptions
    {
        FrontendDirectory = Path.Combine(root, "frontend"),
        BackendProjectPath = BackendProject(root),
        CrateMode = CrateMode.PlatformCratesOnly,
        ServeFeatures = { "devtools" },
        Output = output,
    };
```

Three applications, the first without a name (at `/`), one of them split:

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/build/ApplicationSplitter.BuildFrontend/Program.cs
        options.Applications.Add(new FrontendApplicationOptions { FrontendDirectory = Path.Combine(root, "frontends", "home") });
        options.Applications.Add(new FrontendApplicationOptions { Name = "sales", FrontendDirectory = Path.Combine(root, "frontends", "sales"), WasmSplit = true });
        options.Applications.Add(new FrontendApplicationOptions { Name = "admin", FrontendDirectory = Path.Combine(root, "frontends", "admin"), WasmSplit = false });
```

Two applications, both named, so nothing of the platform's is at `/`:

```csharp
// From CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/build/GraphicsDemo.BuildFrontend/Program.cs
        options.Applications.Add(new FrontendApplicationOptions { Name = "graphics", FrontendDirectory = Path.Combine(root, "frontends", "graphics"), WasmSplit = false });
        options.Applications.Add(new FrontendApplicationOptions { Name = "animation", FrontendDirectory = Path.Combine(root, "frontends", "animation"), WasmSplit = false });
```

How the family's samples compare:

| Sample | Applications | Split | Crate bundles registered |
|---|---|---|---|
| ApplicationSplitter | `Applications`: home (no name), sales, admin | sales only | none |
| GraphicsDemo | `Applications`: graphics, animation (both named) | neither | `GraphicsCrates`, `AnimationCrates` |
| WorkSite | `FrontendDirectory` (one, root) | no | none |
| SoundAndPicture | `FrontendDirectory` (one, root) | no | `GraphicsCrates`, `AudioCrates` |
| AudioDemo | `FrontendDirectory` (one, root) | no | `AudioCrates` |
| BrixInvaders, GameEngineDemo | `FrontendDirectory` (one, root) | no | `GameEngineCrates` |
| CardsAndDiceDemo, GoddessTempleDiscovery | `FrontendDirectory` (one, root) | no | `CardsAndDiceCrates` |
| PlotterDemo | `FrontendDirectory` (one, root) | no | `PlotterCrates` |
| ControlGallery | `FrontendDirectory` (one, root) | no | `GraphicsCrates` |

Every sample except WorkSite sets `CrateMode = CrateMode.PlatformCratesOnly`
explicitly (WorkSite leaves the default, which is the same mode), and every
sample lists the `devtools` feature in `ServeFeatures`.

**Watch for.**
- Moving from one application to several changes only `CreateOptions` and the
  folder layout (`frontend/` becomes `frontends/<name>/`); the backend changes
  not at all.
- `WasmSplit` set on the first application is also the default of every
  later one that sets none; set it on each application explicitly, as both
  samples do.
- With `Applications`, the per-application paths on the options
  (`GeneratedClientDirectory` and the rest) are null, except
  `VendorDirectory`, which is the first application's.

**See also.** AGENT-README.txt, FRONTENDBUILDER API REFERENCE: BUILDING A
FRONTEND, and COMPLETE EXAMPLES 4; "Name several frontend applications in one
build program" in BLUEPRINTS-SplittingIntoSeveralApplications.md; "Compare
the samples' build programs".
