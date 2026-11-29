================================================================================
UPGRADE NOTES: flate2 (DEFLATE, zlib and gzip for every frontend)
================================================================================

Read the generic procedure, UPGRADING A VENDORED LIBRARY in the
MAINTAINER-README.txt at the repository root, first. This file holds what is
particular to flate2 and the crates it brings.

WHERE THEY COME FROM
--------------------
The `flate2` crate (https://crates.io/crates/flate2, from
https://github.com/rust-lang/flate2-rs): compressing and decompressing
DEFLATE streams, in the raw, zlib and gzip framings, through readers and
writers. It brings crates the platform's set did not carry before:
`miniz_oxide` (the pure-Rust DEFLATE implementation, flate2's default
backend), `crc32fast` (the gzip checksum), `adler2` (the zlib checksum),
`simd-adler32` (miniz_oxide's faster Adler-32) and `zlib-rs`, which the lock
names as an optional dependency of flate2 but which nothing compiles (it must
be in the vendor folder for an offline resolve) - and a SECOND version of
miniz_oxide, 0.8.9, beside flate2's 0.9.1 (WHY THE SET CARRIES miniz_oxide
0.8.9, below). flate2 and crc32fast are
"MIT OR Apache-2.0", miniz_oxide "MIT OR Zlib OR Apache-2.0", adler2 "0BSD OR
MIT OR Apache-2.0" (Apache-2.0 is used for all of these), simd-adler32 "MIT",
zlib-rs "Zlib". cfg-if, which crc32fast uses, was in the set already.

They are in ../../vendor exactly as crates.io published them, never patched.
flate2 was approved by the repository owner BY NAME at this version
(2026-11-28), so that every package and application that needs DEFLATE uses
ONE copy, the platform's; a newer version is a new approval. The folders were
taken from the CodeBrix.WebPlatform.WebGpu package's crate set (where the PNG
decoder brought them first), byte for byte: their .cargo-checksum.json files
are that set's, and each "package" checksum equals crates.io's (the lock's,
and the sha256 of the crates.io archive). The WebGpu package's crate set now
takes them from the platform's archive (the platform's copy is their master).

WHY THE SET CARRIES miniz_oxide 0.8.9
-------------------------------------
The CodeBrix.WebPlatform.WebGpu package's PNG decoder, png 0.18.1, needs
miniz_oxide on the 0.8 line DIRECTLY (with its `simd` feature), beside
flate2's 0.9.1. The platform's strict rule lets a package carry only the
platform's versions of a crate the platform carries, so once the platform
carries miniz_oxide 0.9.1 (with flate2), the 0.8.9 that the PNG decoder needs
must come from the platform too. The crate set names it as a renamed
dependency (`miniz_oxide_0_8`), exactly as the set carries syn 2 and syn 3;
its folder is the WebGpu set's copy byte for byte (checksum file and crates.io
checksum compared). Nothing in the platform uses it. It can go when that
decoder moves to a release on the newer line: remove the line, re-resolve,
and check that the WebGpu package's `revendor --plan` no longer lists it.

WHAT IS PINNED
--------------
../../platform-crates/Cargo.toml names `flate2` exactly, with its default
features: `rust_backend` (miniz_oxide) and `runtime_detection`. No C library
backend is offered: the `zlib`, `zlib-ng`, `zlib-ng-compat`, `zlib-default`
and `cloudflare_zlib` features (libz-sys, libz-ng-sys, cloudflare-zlib-sys)
and the `zlib-rs` backend stay off, and none of their C crates is vendored.
crc32fast's build script only asks rustc for its version (to switch on
intrinsics); none of these crates has a build script that compiles or links
C code, and `cc`, libz-sys and the like are not brought by them.
A frontend that names `flate2 = "=1.1.11"` (or a requirement this version
meets) and switches one of those features on gets "no matching package" for
the C crate in the default crate mode: the pure-Rust backend is the one the
platform carries.

HOW IT IS USED
--------------
Nothing in the shared crate uses it. It is offered to every frontend by name,
as roxmltree is: an application, or a package's crate (the WebGpu package's
png decoder; a game engine reading compressed map layers), names it and gets
the platform's copy. It compiles for wasm32-unknown-unknown with no browser
API.

THINGS TO WATCH
---------------
  - zlib-rs carries src/deflate/test-data/paper-100k.pdf, a third-party PDF
    document without terms of its own, used only by zlib-rs's tests; carried,
    never compiled.
  - crc32fast and simd-adler32 carry GitHub workflow files of their own
    projects (.github/workflows); part of the crates as published, never run.
  - On an upgrade: the WebGpu package's png asks for flate2 "1.0.35" (any
    1.x from 1.0.35) and for miniz_oxide 0.8 of its own, which stays in that
    package's set; a newer flate2 here must still meet png's requirement, or
    the WebGpu package cannot take it. Every add-in that carries flate2 takes
    the platform's new copy with its next `revendor`, and moving it is a new
    platform crate set, which the owner approves first.

================================================================================
END OF UPGRADE NOTES
================================================================================
