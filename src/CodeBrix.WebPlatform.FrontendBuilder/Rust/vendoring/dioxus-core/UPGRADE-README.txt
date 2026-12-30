================================================================================
UPGRADE NOTES: dioxus-core (the virtual page of Dioxus) - a platform crate that carries
hand-written patches
================================================================================

Read the generic procedure, UPGRADING A VENDORED LIBRARY in the
MAINTAINER-README.txt at the repository root, first, and PLATFORM CRATES PATCHED
BY HAND there. This file holds what is particular to this crate.

WHERE IT COMES FROM
-------------------
The `dioxus-core` crate on crates.io, from the Dioxus project
(https://github.com/DioxusLabs/dioxus, packages/core).
Licensed MIT OR Apache-2.0. The pristine archive beside this file (with its
crates.io checksum in the .sha256 file) and the numbered patch files are what
the maintainer tool makes the platform's copy from (`LibraryChecker
patch-crates`); PATCH-NOTES.txt says what each patch does and why.

WHEN IT MOVES
-------------
Never by itself: it is one of the crates of the Dioxus release, at the same
version as `dioxus`, so it moves when Dioxus moves (Rust/vendoring/dioxus/
UPGRADE-README.txt), and EVERY DIOXUS UPGRADE REPLAYS ITS PATCHES.
`LibraryChecker patch-crates` and `revendor` refuse a crate set whose dioxus-core
is not the archive's version.

HOW TO MOVE IT
--------------
 1. Replace the archive and its .sha256 file with those of the new version: the
    .crate file crates.io serves (cargo keeps the one it downloaded in its
    registry cache), checked against the checksum crates.io's index records -
    the one the crate set's Cargo.lock gets.
 2. Unpack the new archive and apply the patches to it in order. First read,
    for each, "When it can be dropped" in PATCH-NOTES.txt: upstream may have
    made it unnecessary. One that no longer applies is made again by hand
    against the new source, guided by its entry.
 3. Write the patch files again (each the difference between two successive
    states), bring PATCH-NOTES.txt up to date, and run the re-vendoring with
    Dioxus's own (`LibraryChecker revendor` makes this crate from the new
    archive and patches).
 4. Check that the new archive still ships no NOTICE file; when it carries a
    licence text of its own, the one here is no longer put in, and PATCH-NOTES.txt,
    THE LICENCE, changes. The gate fails on what is not in order.
 5. Run the shared crate's tests, for the browser's target and natively, and
    look at an application in a browser.

THINGS TO WATCH
---------------
  - The two patches stay or go TOGETHER: the first alone lets Dioxus write to
    the application's root element (PATCH-NOTES.txt).
  - Every crate of Dioxus that draws is compiled against this one. The patches
    add no public name, so none of the others has to change with them.
  - The tools' crates hold a dioxus-core of their own, at the version of the
    packaged dx. It stays as published.

================================================================================
END OF UPGRADE NOTES
================================================================================
