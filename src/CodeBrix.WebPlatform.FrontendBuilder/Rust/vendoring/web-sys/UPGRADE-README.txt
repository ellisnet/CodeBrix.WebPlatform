================================================================================
UPGRADE NOTES: web-sys (the browser's bindings) - the platform's crate that is
patched by rule
================================================================================

Read the generic procedure, UPGRADING A VENDORED LIBRARY in the
MAINTAINER-README.txt at the repository root, first, and THE PLATFORM CRATE
PATCHED BY RULE: web-sys there. This file holds what is particular to web-sys.

WHERE IT COMES FROM
-------------------
The `web-sys` crate on crates.io, from https://github.com/wasm-bindgen/wasm-bindgen
(crates/web-sys). Licensed MIT OR Apache-2.0. PATCHED BY RULE: the
pristine archive beside this file (web-sys-<version>.crate, with its
crates.io checksum in the .sha256 file) is what the maintainer tool makes the
platform's copy from (`LibraryChecker patch-web-sys`); PATCH-NOTES.txt says
what the patch is and why; RELEASE-RECORD.txt and RELEASED-FEATURES.txt are
generated with it. Every file the patch modifies carries a notice of the
change at its top, written by the same tool (PATCH-NOTES.txt, THE CHANGE
NOTICE; the licence elected for web-sys is Apache-2.0, whose section 4(b)
asks for it).

WHEN TO MOVE TO ANOTHER web-sys (the repository owner's ruling, 2026-11-28)
--------------------------------------------------------------------------
Upstream's changes to web-sys do not affect the platform at all until the
repository owner decides, at the core level, to take a new version. It is
the owner's decision, made only for a compelling reason, and it is a big project:
never propose it as routine, and never let a re-vendor move it on the side
(`LibraryChecker patch-web-sys` and `revendor` refuse a crate set whose
web-sys is not the archive's version).
Reasons that can make it compelling:
  - crates that web developers want to use need a newer web-sys, and those
    developers feel stuck (the trigger the owner named);
  - a security fix in web-sys, js-sys or wasm-bindgen;
  - a newer Rust toolchain that no longer builds the old wasm-bindgen;
  - a Dioxus upgrade that needs a newer wasm-bindgen.

WHAT IT INVOLVES
----------------
web-sys moves with js-sys and wasm-bindgen, and wasm-bindgen requires its
macro crates and the wasm-bindgen PROGRAM at exactly the same version: the
packaged wasm-bindgen tool of the host-tools packages is built per platform
(tools/dx-native-tools), so a web-sys upgrade also means the owner rebuilds
the host tools on all five platforms. Check every place the version flows to:
  1. the crate set (Rust/platform-crates/Cargo.toml) and the shared crate,
     re-resolved and re-vendored (`LibraryChecker revendor`);
  2. the new pristine archive replaces the old one here (and its .sha256 -
     the archive from crates.io, checked against the checksum crates.io's
     index records), then `LibraryChecker patch-web-sys`: READ the new
     RELEASE-RECORD.txt - a new release can add replacing forms, rename
     items or make a released item disappear, and every add-in that names a
     released feature must be checked against it. The change notice in
     each modified file then names the new version by itself; check that
     the new archive still ships no NOTICE file and still carries its
     LICENSE-APACHE (the gate fails otherwise: Apache-2.0 section 4(d) and
     4(a), PATCH-NOTES.txt, THE LICENCE);
  3. dioxus's and wasm-bindgen-cli's notes (Rust/vendoring/dioxus,
     tools/dx-native-tools/vendoring/wasm-bindgen-cli) and the host tools;
  4. every package that brings a crate bundle: each carries the platform's
     web-sys as its master and pins its crates to the exact version, so each
     is rebuilt against the new platform release;
  5. the gate, the notices, the samples, and the add-ins' own gates.

THE RELEASE RULE IS NOT A VERSION MATTER
----------------------------------------
Changing the rule (libs/CodeBrix.WebPlatform.LibraryChecker/WebSys), or the
wording of the change notice, changes the platform's copy of the SAME
version. Any such change must keep every
released declaration additive, must never release a replacing form, and is
told to the owner. Frontends compile the changed crate again on their next
materialize (MAINTAINER-README.txt, the paragraph on cargo not compiling a
changed vendored crate again by itself).

================================================================================
END OF UPGRADE NOTES
================================================================================
