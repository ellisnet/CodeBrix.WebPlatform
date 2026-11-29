using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// THE RELEASE RULE of the platform's web-sys (the repository owner's ruling of 2026-11-28: every
/// unstable item that only ADDS is released; every item that REPLACES a stable form, or that
/// cannot be proved additive, stays hidden for ever). It reads the crates.io source of web-sys
/// and decides, for every <c>#[cfg(web_sys_unstable_apis)]</c> line, whether removing it is
/// PROVABLY ADDITIVE for a build without the switch, by these checks on the declaration the line
/// hides and on everything inside it that the line hides with it:
/// <list type="bullet">
/// <item>REPLACES - it has the name of a declaration marked
/// <c>#[cfg(not(web_sys_unstable_apis))]</c> (the stable form it would replace);</item>
/// <item>COLLIDES - it has the name of a stable declaration in the same place (module, type or
/// trait impl);</item>
/// <item>AMBIGUOUS - another hidden declaration has the same name;</item>
/// <item>SHADOWS - an item it adds to a STABLE type has the name of a trait item every web-sys
/// type has (Clone, PartialEq, JsCast, ...; an inherent item is found first), or a method it adds
/// has the name of a method the type reaches through Deref today (its stable ancestors, js-sys
/// and JsValue);</item>
/// <item>GLOB - a new type, module or enum would be ambiguous with a name of the Rust prelude,
/// wasm-bindgen's prelude or js-sys for code that imports both with <c>*</c> (web-sys's own
/// files do);</item>
/// <item>CONVERSION - a trait impl with type parameters between two types that exist today
/// (it could change type inference in code that compiles today);</item>
/// <item>UNREAD - anything the parser cannot read, a declaration it does not know, every
/// <c>mod name;</c> declaration, and every <c>use</c> declaration but a private one inside a
/// module the same line releases (a re-export or a glob is never proved additive; a new module's
/// own imports change nothing outside it);</item>
/// <item>DEPENDS / INSIDE - it uses a type that stays hidden, or sits in a block that stays
/// hidden (worked out until nothing changes).</item>
/// </list>
/// A line passes when none applies. Nothing else in the crate is touched: the stable world (with
/// the switch NOT set) gains declarations and loses none, and no stable declaration changes.
/// </summary>
public static class WebSysReleaseRule
{
    /// <summary>The trait items every web-sys type has, or may have, which an inherent item of the same name would hide.</summary>
    public static readonly IReadOnlyList<string> TraitItemNames = new[]
    {
        "as_mut", "as_ref", "borrow", "borrow_mut", "clamp", "clone", "clone_from", "clone_into", "cmp", "default",
        "deref", "deref_mut", "describe", "dyn_into", "dyn_ref", "eq", "expect_throw", "fmt", "from", "from_abi",
        "ge", "gt", "has_type", "hash", "hash_slice", "instanceof", "into", "into_abi", "into_iter", "is_instance_of",
        "is_none", "is_type_of", "le", "lt", "max", "min", "ne", "none", "partial_cmp", "ref_from_abi", "to_owned",
        "to_string", "try_from", "try_into", "type_id", "unchecked_from_js", "unchecked_from_js_ref", "unchecked_into",
        "unchecked_ref", "unwrap_throw", "upcast", "upcast_ref",
    };

    /// <summary>The names of the Rust prelude and of wasm-bindgen's prelude, which web-sys's own files import with <c>*</c>.</summary>
    public static readonly IReadOnlyList<string> PreludeNames = new[]
    {
        "AsMut", "AsRef", "Box", "Clone", "Closure", "Copy", "Default", "DoubleEndedIterator", "Drop", "Eq", "Err",
        "ExactSizeIterator", "Extend", "Fn", "FnMut", "FnOnce", "From", "FromIterator", "Into", "IntoIterator",
        "Iterator", "JsCast", "JsError", "JsValue", "None", "Nullable", "Ok", "Option", "Ord", "PartialEq",
        "PartialOrd", "Result", "ScopedClosure", "Send", "Sized", "Some", "String", "Sync", "ToOwned", "ToString",
        "TryFrom", "TryInto", "Unpin", "UnwrapThrowExt", "Upcast", "Vec", "wasm_bindgen",
    };

    private static readonly Regex Identifier = new("\\b[A-Za-z_][A-Za-z0-9_]*\\b", RegexOptions.CultureInvariant);

    /// <summary>
    /// Decides every line of one web-sys source tree.
    /// </summary>
    /// <param name="crateFolder">The pristine (crates.io) web-sys folder.</param>
    /// <param name="jsSys">The js-sys / JsValue methods.</param>
    /// <returns>One decision per <c>#[cfg(web_sys_unstable_apis)]</c> line, in file and line order.</returns>
    public static IReadOnlyList<WebSysDecision> Decide(string crateFolder, JsSysMethodTable jsSys)
    {
        ArgumentNullException.ThrowIfNull(jsSys);
        var failures = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var files = RustSourceParser.ParseFolder(crateFolder, "src", failures);
        var decisions = new List<WebSysDecision>();

        // Files the parser refused: every line of the switch in them stays.
        foreach (var (file, reason) in failures)
        {
            var lines = File.ReadAllLines(Path.Combine(crateFolder, file));
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim() == RustItem.UnstableLine)
                {
                    var decision = new WebSysDecision(file, i + 1, FeatureOf(file), $"line {i + 1}", null);
                    decision.Keep("UNREAD", $"the file could not be read by the rule ({reason})");
                    decisions.Add(decision);
                }
            }
        }

        var all = files.Values.SelectMany(RustSourceParser.Flatten).ToList();
        var world = new World(all, jsSys);
        var candidates = all.Where(i => i.IsUnstable).ToList();
        var byItem = new Dictionary<RustItem, WebSysDecision>();
        foreach (var candidate in candidates)
        {
            var decision = new WebSysDecision(candidate.File, candidate.UnstableLineIndex + 1, candidate.FileFeature, candidate.Describe(), candidate);
            byItem[candidate] = decision;
            decisions.Add(decision);
            foreach (var released in world.ReleasedWith(candidate))
            {
                world.CheckStatic(released, candidate, decision);
            }
        }

        // Lines of the switch the rule does not read (another form than the exact attribute, or a
        // line outside any declaration's attributes) - there are none in the parsed files today;
        // if a new release brings one, its declaration stays (and the patch check fails loudly).
        foreach (var item in all.Where(i => !i.IsUnstable && i.Attributes.Any(a => a.Text.Contains("web_sys_unstable_apis", StringComparison.Ordinal) && a.Text != RustItem.StableOnlyLine && !a.Text.StartsWith("#[doc", StringComparison.Ordinal))))
        {
            var decision = new WebSysDecision(item.File, item.HeaderLine + 1, item.FileFeature, item.Describe(), item);
            decision.Keep("UNREAD", "the switch is named in a form the rule does not read");
            decisions.Add(decision);
        }

        // Dependencies, to a fixed point: a released declaration may use only what is present
        // without the switch.
        bool changed;
        do
        {
            changed = false;
            foreach (var candidate in candidates)
            {
                var decision = byItem[candidate];
                if (!decision.Released)
                {
                    continue;
                }

                for (var parent = candidate.Parent; parent != null; parent = parent.Parent)
                {
                    if (parent.IsUnstable && !byItem[parent].Released)
                    {
                        decision.Keep("INSIDE", $"it is inside {parent.Describe()} ({parent.File}:{parent.UnstableLineIndex + 1}), which stays hidden");
                        changed = true;
                        break;
                    }
                }

                if (!decision.Released)
                {
                    continue;
                }

                foreach (var released in world.ReleasedWith(candidate))
                {
                    var missing = world.HiddenTypeUsedBy(released, item => !item.IsUnstable || byItem[item].Released);
                    if (missing != null)
                    {
                        decision.Keep("DEPENDS", $"it uses `{missing}`, which stays hidden");
                        changed = true;
                        break;
                    }
                }
            }
        }
        while (changed);

        return decisions.OrderBy(d => d.File, StringComparer.Ordinal).ThenBy(d => d.Line).ToList();
    }

    private static string FeatureOf(string file)
        => file.StartsWith("src/features/gen_", StringComparison.Ordinal) ? Path.GetFileNameWithoutExtension(file).Substring("gen_".Length) : string.Empty;

    /// <summary>
    /// Everything the rule knows about the crate: the declarations by the name they take, the
    /// stable types and their Deref targets, and the stable methods of each type.
    /// </summary>
    private sealed class World
    {
        private static readonly Regex JsName = new("\\bjs_name\\s*=\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
        private static readonly Regex Accessor = new("\\b(getter|setter)\\b", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, List<RustItem>> _byKey = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<RustItem>> _byJsMember = new(StringComparer.Ordinal);
        private readonly Dictionary<string, RustItem> _types = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _stableMethods = new(StringComparer.Ordinal);
        private readonly HashSet<string> _globNames;
        private readonly JsSysMethodTable _jsSys;

        public World(IEnumerable<RustItem> items, JsSysMethodTable jsSys)
        {
            _jsSys = jsSys;
            _globNames = new HashSet<string>(PreludeNames.Concat(jsSys.TypeNames), StringComparer.Ordinal);
            foreach (var item in items)
            {
                var key = Key(item);
                if (key != null)
                {
                    if (!_byKey.TryGetValue(key, out var list))
                    {
                        _byKey[key] = list = new List<RustItem>();
                    }

                    list.Add(item);
                }

                var member = JsMember(item);
                if (member != null)
                {
                    if (!_byJsMember.TryGetValue(member, out var bound))
                    {
                        _byJsMember[member] = bound = new List<RustItem>();
                    }

                    bound.Add(item);
                }

                if (item.Kind is RustItemKind.TypeDeclaration or RustItemKind.Enum && item.Scope == "crate" && (!_types.ContainsKey(item.Name) || !item.IsHiddenWithoutTheSwitch))
                {
                    _types[item.Name] = item;
                }

                if (item.Kind == RustItemKind.Function && item.IsMethod && item.Owner.Length > 0 && !item.IsHiddenWithoutTheSwitch)
                {
                    if (!_stableMethods.TryGetValue(item.Owner, out var names))
                    {
                        _stableMethods[item.Owner] = names = new HashSet<string>(StringComparer.Ordinal);
                    }

                    names.Add(item.Name);
                }
            }
        }

        /// <summary>The candidate and what its line releases with it (not the members with lines of their own).</summary>
        public IEnumerable<RustItem> ReleasedWith(RustItem candidate)
        {
            yield return candidate;
            foreach (var member in candidate.Members)
            {
                if (!member.IsUnstable)
                {
                    foreach (var inner in ReleasedWith(member))
                    {
                        yield return inner;
                    }
                }
            }
        }

        public void CheckStatic(RustItem item, RustItem candidate, WebSysDecision decision)
        {
            var group = ReleasedWith(candidate).ToHashSet();
            if (item.Kind == RustItemKind.Other)
            {
                decision.Keep("UNREAD", $"`{Shorten(item.Declaration)}` is a declaration the rule does not read");
                return;
            }

            // A `mod name;` (a whole file of declarations) is never proved additive by this rule,
            // and neither is a `use` (a re-export, or a glob that could make names ambiguous) -
            // except a PRIVATE one inside a module that this same line releases: that module does
            // not exist without the switch, so its private imports can change nothing outside it.
            if (item.Kind == RustItemKind.ModuleDeclaration
                || (item.Kind == RustItemKind.Use && !IsPrivateImportOfNewModule(item, group)))
            {
                decision.Keep("UNREAD", $"`{Shorten(item.Declaration)}` is a {(item.Kind == RustItemKind.Use ? "use declaration" : "module declaration")}, which the rule does not prove additive");
                return;
            }

            var key = Key(item);
            if (key != null && _byKey.TryGetValue(key, out var namesakes))
            {
                foreach (var other in namesakes.Where(o => o != item))
                {
                    if (other.IsStableOnlyHere)
                    {
                        decision.Keep("REPLACES", $"{Subject(item, candidate)} has the name of the stable {other.Describe()} ({other.File}:{other.HeaderLine + 1}), which is marked cfg(not(web_sys_unstable_apis)): it would replace that stable form");
                        return;
                    }

                    if (!other.IsHiddenWithoutTheSwitch)
                    {
                        decision.Keep("COLLIDES", $"{Subject(item, candidate)} has the name of the stable {other.Describe()} ({other.File}:{other.HeaderLine + 1})");
                        return;
                    }

                    if (!group.Contains(other))
                    {
                        decision.Keep("AMBIGUOUS", $"{Subject(item, candidate)} has the name of another hidden declaration, {other.Describe()} ({other.File}:{other.HeaderLine + 1})");
                        return;
                    }
                }
            }

            var jsMember = JsMember(item);
            if (jsMember != null && _byJsMember.TryGetValue(jsMember, out var sameMember))
            {
                var stableForm = sameMember.FirstOrDefault(o => o != item && o.IsStableOnlyHere);
                if (stableForm != null)
                {
                    decision.Keep("REPLACES", $"{Subject(item, candidate)} binds the same JavaScript member ({jsMember}) as the stable {stableForm.Describe()} ({stableForm.File}:{stableForm.HeaderLine + 1}), which is marked cfg(not(web_sys_unstable_apis)): it is part of the form that replaces it");
                    return;
                }
            }

            if (item.Kind is RustItemKind.Function or RustItemKind.Constant && item.Owner.Length > 0 && item.Parent?.Kind != RustItemKind.TraitImpl && IsStableType(item.Owner))
            {
                if (TraitItemNames.Contains(item.Name, StringComparer.Ordinal))
                {
                    decision.Keep("SHADOWS", $"{Subject(item, candidate)} would hide the trait item `{item.Name}` that `{item.Owner}` has today (an inherent item is found first)");
                    return;
                }

                if (item.IsMethod)
                {
                    var hidden = AncestorMethod(item.Owner, item.Name);
                    if (hidden != null)
                    {
                        decision.Keep("SHADOWS", $"{Subject(item, candidate)} would hide the method `{hidden}::{item.Name}` that `{item.Owner}` reaches through Deref today");
                        return;
                    }
                }
            }

            if (item.Kind is RustItemKind.TypeDeclaration or RustItemKind.Enum or RustItemKind.Module && _globNames.Contains(item.Name))
            {
                decision.Keep("GLOB", $"{Subject(item, candidate)} would be ambiguous with `{item.Name}` of the Rust prelude, wasm-bindgen's prelude or js-sys for code that imports both with *");
                return;
            }

            if (item.Kind == RustItemKind.TraitImpl && item.TraitName.Contains('<', StringComparison.Ordinal) && IsStableType(item.Name))
            {
                var arguments = Identifier.Matches(item.TraitName.Substring(item.TraitName.IndexOf('<'))).Select(m => m.Value).Where(_types.ContainsKey).ToList();
                if (arguments.Count > 0 && arguments.All(IsStableType))
                {
                    decision.Keep("CONVERSION", $"{Subject(item, candidate)} adds `{item.TraitName}` between types that exist today, which could change type inference in code that compiles today");
                }
            }
        }

        private static bool IsPrivateImportOfNewModule(RustItem item, HashSet<RustItem> group)
            => !item.Declaration.TrimStart().StartsWith("pub", StringComparison.Ordinal)
                && item.Parent is { Kind: RustItemKind.Module } module
                && group.Contains(module)
                && module.IsUnstable;

        /// <summary>
        /// The first type in this item's text that is hidden and not present after the patch.
        /// </summary>
        public string HiddenTypeUsedBy(RustItem item, Func<RustItem, bool> lineIsRemoved)
        {
            var text = item.Kind is RustItemKind.ExternBlock or RustItemKind.InherentImpl or RustItemKind.TraitImpl or RustItemKind.Module
                ? FirstLine(item.Declaration)
                : item.Declaration;
            var attributes = string.Join(" ", item.Attributes.Where(a => !a.Text.StartsWith("#[doc", StringComparison.Ordinal)).Select(a => a.Text));
            foreach (var name in Identifier.Matches(attributes + " " + text).Select(m => m.Value).Distinct(StringComparer.Ordinal))
            {
                if (item.Kind is RustItemKind.TypeDeclaration or RustItemKind.Enum && name == item.Name)
                {
                    continue;
                }

                if (_byKey.TryGetValue("T:" + item.Scope + ":" + name, out var declared) || _byKey.TryGetValue("T:crate:" + name, out declared))
                {
                    if (!declared.Any(d => IsPresent(d, lineIsRemoved)))
                    {
                        return name;
                    }
                }
            }

            return null;
        }

        private static bool IsPresent(RustItem item, Func<RustItem, bool> lineIsRemoved)
        {
            for (var current = item; current != null; current = current.Parent)
            {
                if (current.IsUnstable && !lineIsRemoved(current))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsStableType(string name) => _types.TryGetValue(name, out var type) && !type.IsHiddenWithoutTheSwitch;

        private string AncestorMethod(string owner, string method)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { owner };
            var current = DerefTarget(owner);
            while (current != null && visited.Add(current))
            {
                if (current.StartsWith("js_sys::", StringComparison.Ordinal) || current == JsSysMethodTable.JsValue)
                {
                    if (_jsSys.MethodsOf(current).Contains(method))
                    {
                        return current;
                    }

                    current = _jsSys.DerefTarget(current);
                    continue;
                }

                if (_stableMethods.TryGetValue(current, out var names) && names.Contains(method))
                {
                    return current;
                }

                current = DerefTarget(current);
            }

            return null;
        }

        private string DerefTarget(string type)
        {
            if (!_types.TryGetValue(type, out var declaration))
            {
                return type.StartsWith("js_sys::", StringComparison.Ordinal) ? _jsSys.DerefTarget(type) : JsSysMethodTable.JsValue;
            }

            if (declaration.Kind == RustItemKind.Enum)
            {
                return null;
            }

            var first = declaration.Extends.FirstOrDefault();
            if (first == null)
            {
                return JsSysMethodTable.JsValue;
            }

            return first.StartsWith("js_sys::", StringComparison.Ordinal) || _types.ContainsKey(first) ? first : "js_sys::" + first;
        }

        /// <summary>
        /// The JavaScript member an extern function of a type binds: <c>Performance.mark (call)</c>,
        /// <c>Element.scrollTop (getter)</c>; null for anything else.
        /// </summary>
        private static string JsMember(RustItem item)
        {
            if (item.Kind != RustItemKind.Function || item.Parent?.Kind != RustItemKind.ExternBlock || item.Owner.Length == 0)
            {
                return null;
            }

            var wasmBindgen = item.WasmBindgenText;
            var name = JsName.Match(wasmBindgen);
            var accessor = Accessor.Match(wasmBindgen);
            return $"{item.Owner}.{(name.Success ? name.Groups[1].Value : item.Name)} ({(accessor.Success ? accessor.Groups[1].Value : "call")})";
        }

        private static string Key(RustItem item)
        {
            switch (item.Kind)
            {
                case RustItemKind.TypeDeclaration or RustItemKind.Enum or RustItemKind.Module:
                    return "T:" + item.Scope + ":" + item.Name;
                case RustItemKind.TraitImpl:
                    return "I:" + item.TraitName + " for " + item.Name;
                case RustItemKind.Function or RustItemKind.Constant when item.Parent?.Kind == RustItemKind.TraitImpl:
                    return null;
                case RustItemKind.Function or RustItemKind.Constant when item.Owner.Length > 0:
                    return "A:" + item.Owner + ":" + item.Name;
                case RustItemKind.Function or RustItemKind.Constant:
                    return "V:" + item.Scope + ":" + item.Name;
                default:
                    return null;
            }
        }

        private static string Subject(RustItem item, RustItem candidate)
            => item == candidate ? "it" : $"{item.Describe()}, which it releases with it,";

        private static string FirstLine(string text)
        {
            var brace = text.IndexOf('{');
            return brace >= 0 ? text.Substring(0, brace + 1) : text;
        }

        private static string Shorten(string text) => text.Length <= 60 ? text : text.Substring(0, 57) + "...";
    }
}
