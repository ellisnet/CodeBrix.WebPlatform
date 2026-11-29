using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// One declaration of web-sys's generated source, with its own attributes, where it is, and the
/// declarations inside it (for a block). Made by <see cref="RustSourceParser"/>.
/// </summary>
public sealed class RustItem
{
    /// <summary>The exact text of the line that hides an item unless the switch is set.</summary>
    public const string UnstableLine = "#[cfg(web_sys_unstable_apis)]";

    /// <summary>The exact text of the line that keeps a stable form only while the switch is NOT set.</summary>
    public const string StableOnlyLine = "#[cfg(not(web_sys_unstable_apis))]";

    private static readonly Regex FeaturePattern = new("feature\\s*=\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);

    internal RustItem(RustItemKind kind, string name, string file, string scope, int firstLine, int headerLine, int lastLine, IReadOnlyList<RustAttribute> attributes, string declaration, RustItem parent)
    {
        Kind = kind;
        Name = name ?? string.Empty;
        File = file;
        Scope = scope;
        FirstLine = firstLine;
        HeaderLine = headerLine;
        LastLine = lastLine;
        Attributes = attributes;
        Declaration = declaration;
        Parent = parent;
    }

    /// <summary>What the item is.</summary>
    public RustItemKind Kind { get; }

    /// <summary>
    /// The item's Rust name: a type's, a function's or a constant's; for an impl block the type it
    /// is for; empty for an extern block.
    /// </summary>
    public string Name { get; }

    /// <summary>For a <see cref="RustItemKind.TraitImpl"/>, the trait; otherwise empty.</summary>
    public string TraitName { get; internal set; } = string.Empty;

    /// <summary>The file, relative to the crate folder, with forward slashes.</summary>
    public string File { get; }

    /// <summary>The module the item is declared in: <c>crate</c>, or <c>crate::css</c> inside a namespace.</summary>
    public string Scope { get; }

    /// <summary>The first line of the item (its first attribute), zero-based.</summary>
    public int FirstLine { get; }

    /// <summary>The line the declaration itself starts on, zero-based.</summary>
    public int HeaderLine { get; }

    /// <summary>The item's last line, zero-based.</summary>
    public int LastLine { get; }

    /// <summary>The item's own attributes, in order.</summary>
    public IReadOnlyList<RustAttribute> Attributes { get; }

    /// <summary>The declaration's text (from the header line to the last line, attributes left out).</summary>
    public string Declaration { get; }

    /// <summary>The block the item is declared in; null at the top of a file.</summary>
    public RustItem Parent { get; }

    /// <summary>The declarations inside the item (for an extern block, an impl block or a module).</summary>
    public List<RustItem> Members { get; } = new();

    /// <summary>
    /// For a function: the type it belongs to (an extern <c>method</c>, a <c>static_method_of</c>, a
    /// <c>constructor</c>, or a function written in an impl block); empty for a free function.
    /// </summary>
    public string Owner { get; internal set; } = string.Empty;

    /// <summary>For a function: true when it is called with method syntax (it takes the value itself).</summary>
    public bool IsMethod { get; internal set; }

    /// <summary>For a type declaration: the types it extends, first one first (the first is the Deref target).</summary>
    public IReadOnlyList<string> Extends { get; internal set; } = Array.Empty<string>();

    /// <summary>The zero-based line of the item's own <see cref="UnstableLine"/>, or -1.</summary>
    public int UnstableLineIndex => Attributes.FirstOrDefault(a => a.Text == UnstableLine)?.FirstLine ?? -1;

    /// <summary>True when the item's own attributes include <see cref="UnstableLine"/>.</summary>
    public bool IsUnstable => UnstableLineIndex >= 0;

    /// <summary>True when the item's own attributes include <see cref="StableOnlyLine"/>.</summary>
    public bool IsStableOnly => Attributes.Any(a => a.Text == StableOnlyLine);

    /// <summary>True when the item or a block around it carries <see cref="UnstableLine"/>.</summary>
    public bool IsHiddenWithoutTheSwitch => IsUnstable || (Parent?.IsHiddenWithoutTheSwitch ?? false);

    /// <summary>True when the item or a block around it carries <see cref="StableOnlyLine"/>.</summary>
    public bool IsStableOnlyHere => IsStableOnly || (Parent?.IsStableOnlyHere ?? false);

    /// <summary>The cargo features its own <c>#[cfg(feature = ...)]</c> attributes name.</summary>
    public IReadOnlyList<string> Features
        => Attributes.Where(a => a.Text.StartsWith("#[cfg(", StringComparison.Ordinal))
            .SelectMany(a => FeaturePattern.Matches(a.Text).Select(m => m.Groups[1].Value))
            .ToList();

    /// <summary>
    /// The cargo feature of the binding file the item is in (<c>gen_Gamepad.rs</c>: <c>Gamepad</c>);
    /// empty outside the binding files.
    /// </summary>
    public string FileFeature
    {
        get
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(File);
            return File.StartsWith("src/features/gen_", StringComparison.Ordinal) ? name.Substring("gen_".Length) : string.Empty;
        }
    }

    /// <summary>The wasm-bindgen attributes' text, joined (empty when there are none).</summary>
    public string WasmBindgenText
        => string.Join(" ", Attributes.Where(a => a.Text.StartsWith("#[wasm_bindgen", StringComparison.Ordinal)).Select(a => a.Text));

    /// <summary>A short description for the records: <c>Gamepad::vibration_actuator</c>, <c>type GamepadHapticActuator</c>.</summary>
    public string Describe()
    {
        var scope = Scope == "crate" ? string.Empty : Scope.Substring("crate::".Length) + "::";
        return Kind switch
        {
            RustItemKind.ExternBlock => $"extern block of {DescribeBlockContents()}",
            RustItemKind.InherentImpl => $"impl {Name}",
            RustItemKind.TraitImpl => $"impl {TraitName} for {Name}",
            RustItemKind.Enum => $"enum {scope}{Name}",
            RustItemKind.Module => $"mod {scope}{Name}",
            RustItemKind.TypeDeclaration => $"type {scope}{Name}",
            RustItemKind.Function when Owner.Length > 0 => $"{Owner}::{Name}",
            RustItemKind.Function => $"fn {scope}{Name}",
            RustItemKind.Constant when Parent?.Kind is RustItemKind.InherentImpl => $"{Parent.Name}::{Name}",
            RustItemKind.Constant => $"const {scope}{Name}",
            _ => $"line {HeaderLine + 1}",
        };
    }

    private string DescribeBlockContents()
    {
        var types = Members.Where(m => m.Kind == RustItemKind.TypeDeclaration).Select(m => m.Name).ToList();
        if (types.Count > 0)
        {
            return "type " + string.Join(", ", types);
        }

        var owners = Members.Where(m => m.Owner.Length > 0).Select(m => m.Owner).Distinct(StringComparer.Ordinal).ToList();
        return owners.Count > 0 ? "members of " + string.Join(", ", owners) : $"{Members.Count} declaration(s)";
    }

    /// <inheritdoc />
    public override string ToString() => $"{File}:{HeaderLine + 1} {Describe()}";
}
