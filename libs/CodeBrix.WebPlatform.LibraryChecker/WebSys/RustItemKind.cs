namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// What a declaration in web-sys's generated source is, as far as the release rule needs to know.
/// </summary>
public enum RustItemKind
{
    /// <summary>An <c>extern "C" { ... }</c> block of declarations for wasm-bindgen.</summary>
    ExternBlock,

    /// <summary>An <c>impl Type { ... }</c> block (inherent items).</summary>
    InherentImpl,

    /// <summary>An <c>impl Trait for Type { ... }</c> block.</summary>
    TraitImpl,

    /// <summary>A <c>pub enum</c>.</summary>
    Enum,

    /// <summary>A <c>pub mod name { ... }</c> with a body (a namespace such as <c>css</c>).</summary>
    Module,

    /// <summary>A <c>mod name;</c> declaration (the features file names each binding file so).</summary>
    ModuleDeclaration,

    /// <summary>A <c>pub type Name;</c> inside an extern block: a JavaScript type.</summary>
    TypeDeclaration,

    /// <summary>A function: declared in an extern block, or written in an impl block or a module.</summary>
    Function,

    /// <summary>A <c>pub const</c>.</summary>
    Constant,

    /// <summary>A <c>use</c> or <c>pub use</c> line.</summary>
    Use,

    /// <summary>Anything else: the rule does not understand it, so it is never released.</summary>
    Other,
}
