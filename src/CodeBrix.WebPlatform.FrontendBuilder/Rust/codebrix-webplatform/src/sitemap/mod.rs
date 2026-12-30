//! The route table of a router's route enum, for the frontend build: what
//! `#[derive(Sitemap)]` implements, and the helpers its code is written with.
//!
//! An application writes the derive and its markings and nothing else; see [`macro@Sitemap`] for
//! them. The table goes to the build only, in a custom section of the file the compiler writes, which
//! the build takes out of the files that ship; no code of this module is in them either.
//!
//! The derive names the router's types by the paths the router's own derive uses, because this
//! crate does not depend on the router: a frontend without one compiles none of it.

#[cfg(test)]
mod tests;

pub use codebrix_webplatform_macros::Sitemap;

/// A route enum whose routes, with their markings, are known to the frontend build. Implemented
/// by `#[derive(Sitemap)]`, never by hand: a parent router's table holds the tables of its child
/// routers through it.
#[diagnostic::on_unimplemented(
    message = "the child router `{Self}` does not derive `Sitemap`",
    label = "a child router of a route enum that derives `Sitemap`",
    note = "write `Sitemap` beside `Routable` in the derive of `{Self}` too (`use codebrix_webplatform::Sitemap;`), so that the build knows its routes and their markings"
)]
pub trait Sitemap {
    /// The enum's route table, in the format the derive macro's source describes.
    #[doc(hidden)]
    const TABLE: &'static [u8];
}

/// The four bytes a table starts with.
const MAGIC: &[u8; 4] = b"CBSM";

/// Writes bytes at a place and gives the place after them.
#[doc(hidden)]
pub const fn write_bytes(out: &mut [u8], at: usize, bytes: &[u8]) -> usize {
    let end = at + bytes.len();
    out.split_at_mut(at).1.split_at_mut(bytes.len()).0.copy_from_slice(bytes);
    end
}

/// Writes a count or a length (2 bytes).
#[doc(hidden)]
pub const fn write_count(out: &mut [u8], at: usize, count: usize) -> usize {
    assert!(count <= u16::MAX as usize, "a route table holds at most 65535 entries, and texts of at most 65535 bytes");
    write_bytes(out, at, &(count as u16).to_le_bytes())
}

/// Writes a text: its length, then its bytes.
#[doc(hidden)]
pub const fn write_text(out: &mut [u8], at: usize, text: &str) -> usize {
    let at = write_count(out, at, text.len());
    write_bytes(out, at, text.as_bytes())
}

/// The size of a table with this name, a router's table of this size, and these parts after it.
#[doc(hidden)]
pub const fn size_of_table(name: &str, site_map: usize, parts: &[&[u8]]) -> usize {
    let mut size = MAGIC.len() + 2 + 4 + 2 + name.len() + site_map;
    let mut at = 0;
    while at < parts.len() {
        size += parts[at].len();
        at += 1;
    }
    size
}

/// Writes what a table starts with, up to the router's table: the mark, the format, the length of
/// the rest (`out` is the whole table) and the enum's name.
#[doc(hidden)]
pub const fn start_table(out: &mut [u8], format: u16, name: &str) -> usize {
    let rest = out.len() - MAGIC.len() - 2 - 4;
    let at = write_bytes(out, 0, MAGIC);
    let at = write_bytes(out, at, &format.to_le_bytes());
    let at = write_bytes(out, at, &(rest as u32).to_le_bytes());
    write_text(out, at, name)
}

/// Writes the parts after the router's table, which end the table.
#[doc(hidden)]
pub const fn finish_table(out: &mut [u8], at: usize, parts: &[&[u8]]) {
    let mut at = at;
    let mut index = 0;
    while index < parts.len() {
        at = write_bytes(out, at, parts[index]);
        index += 1;
    }
    assert!(at == out.len(), "the route table is not as long as it was worked out to be");
}
