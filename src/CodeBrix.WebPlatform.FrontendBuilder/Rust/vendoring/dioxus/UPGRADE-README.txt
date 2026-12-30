================================================================================
UPGRADE NOTES: dioxus (the frontend framework)
================================================================================

Read the generic procedure, UPGRADING A VENDORED LIBRARY in the
MAINTAINER-README.txt at the repository root, first. This file holds what is
particular to this library.

WHERE IT COMES FROM
-------------------
The `dioxus` crate on crates.io (https://crates.io/crates/dioxus), from the
Dioxus project (https://github.com/DioxusLabs/dioxus). Licensed
MIT OR Apache-2.0. Its source, and that of every crate it pulls in, is in
../vendor (the platform's crates, which the FrontendBuilder package ships)
exactly as published - except three of its crates, dioxus-core, dioxus-web and
wasm-splitter, each of which is its archive plus the numbered patches recorded
in its folder in Rust/vendoring (and web-sys, patched by rule).

HOW IT IS USED
--------------
The platform pins an exact version, with the default features off, in two
manifests: the shared crate's (../codebrix-webplatform/Cargo.toml, "minimal"
only) and the platform's crate set (../platform-crates/Cargo.toml), which
names every feature an application may switch on and so decides what is
vendored. The features offered, and why:
  - minimal   the macro, HTML elements, signals, hooks and launch
  - web       the browser renderer
  - router    client-side routing
  - document  page title and stylesheet links
  - mounted   access to mounted elements
  - asset     the asset!() macro, which `dx` resolves at build time
  - wasm-split  splitting the wasm bundle (brings in wasm-splitter,
              wasm-split-macro and async-once-cell)
The `devtools` feature (hot reload) is offered too: an application reaches it
through a `devtools` feature of its own, which no shipping build enables.
Not used, and not to be added: fullstack, server, ssr, liveview, desktop,
mobile, native. The server is ASP.NET; the frontend talks REST.

DIOXUS'S HTML RENDERER, `dioxus-ssr`, is one of the platform's crates all the
same: the crate set names it BY ITSELF, at Dioxus's version. It writes a
component tree as an HTML text, needs neither a browser nor a server, and
compiles for wasm32 and for the build machine alike, so one frontend can use it
in its browser build and in a native build. It has no cargo features. It is not
taken through dioxus's own `ssr` feature because that feature also switches the
configuration macros (dioxus-config-macro: server_only!, ssr! and the like) to
"server" in whatever build has it on. A frontend, or the shared crate, names it
as a dependency of its own (dioxus-ssr = "=<Dioxus's version>"). It brings in
one crate nothing else needs, `askama_escape` (the escaping of HTML text; MIT OR
Apache-2.0, https://crates.io/crates/askama_escape), at the version dioxus-ssr
asks for. dioxus-ssr's archive, like that of every crate of the Dioxus project,
has no licence file; its manifest declares MIT OR Apache-2.0, which is what the
gate judges and the notices record.

Only stable releases are used. Never take an alpha, beta or release
candidate. Write 0.7-style code only: components are #[component] functions
with their props as arguments, state is held in signals; the old
cx / Scope / use_state API does not exist in this version.

WHAT IT IS TIED TO
------------------
  - `dioxus-cli` (tools/dx-native-tools/sources/dioxus-cli, the `dx` of the
    host-tools packages) must be the same version.
  - `dioxus-ssr` (named in the crate set) must be the same version, and the
    patched crates `dioxus-core`, `dioxus-web` and `wasm-splitter` are: their
    archives and patches in Rust/vendoring move with every Dioxus upgrade.
  - `wasm-bindgen-cli` must equal the `wasm-bindgen` crate cargo resolves.
  - `reqwest` must stay on the release line Dioxus itself depends on.
  - `web-sys`, `js-sys`, `wasm-bindgen` and `wasm-bindgen-futures`, as the
    manifests name them, are crates Dioxus already depends on; let cargo
    keep them at the versions Dioxus resolves to.

HOW TO UPGRADE
--------------
 1. Change the pinned `dioxus` version in both manifests (the shared crate's
    and the crate set's), and `dioxus-ssr`'s beside it. Move the three patched
    crates: new archives, patches replayed (Rust/vendoring/dioxus-core,
    dioxus-web and wasm-splitter, UPGRADE-README.txt). See first whether
    dioxus-core still needs its patches (its PATCH-NOTES.txt says how). The re-vendoring refuses to run until
    archives and crate set name the same version.
 2. Re-resolve and re-vendor the platform's crates (`LibraryChecker revendor`,
    which needs network access to crates.io for this one step), and let
    cargo re-resolve the shared crate's own Cargo.lock.
 3. Run `LibraryChecker`. A Dioxus upgrade usually moves dozens of other
    crates; any new license goes to the repository owner.
 4. Upgrade `dioxus-cli` and `wasm-bindgen-cli` to match (their own notes,
    in tools/dx-native-tools/vendoring).
 5. Build the solution (the package re-packs the crates), run the shared
    crate's tests, refresh the sample's packages and build and test it, run
    the Node-free proof build, and regenerate the notices.

THINGS TO WATCH
---------------
  - dioxus-web uses the browser's `Location` binding in its router history
    but only enables it under its `devtools` feature. An application's
    frontend names `web-sys` with the `Location` feature for that reason (the
    shared crate does too). If a new
    version fixes this the feature can stay; it does no harm.
  - Dioxus's own dependencies can include pre-release crates (for example
    `const-serialize`). Those are Dioxus's choice, pinned by its manifest;
    the "stable releases only" rule is about the versions this project picks.
  - The platform's Sitemap derive (Rust/codebrix-webplatform/macros) reads a
    route enum the way dioxus-router-macro does, and works out the order in
    which the router tries the routes the way its route_tree.rs does. Compare
    that crate's lib.rs, segment.rs and route_tree.rs with the last version's,
    and SiteMapSegment / SegmentType in dioxus-router's routable.rs; the shared
    crate's tests (src/sitemap/tests.rs) compare the two on real route enums.
  - Trimming features changes Cargo.lock, and so what is vendored. After any
    feature change, re-vendor and re-run the checks.

================================================================================
END OF UPGRADE NOTES
================================================================================
