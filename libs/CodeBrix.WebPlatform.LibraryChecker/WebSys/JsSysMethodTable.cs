using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// The method names of the js-sys types (and of wasm-bindgen's JsValue) that web-sys types reach
/// through Deref, read from the vendored js-sys and wasm-bindgen sources. The release rule needs
/// them to tell whether a new method on a stable web-sys type would hide a method the type has
/// today through Deref. The reading is deliberately GENEROUS: every function written against a
/// type counts as one of its methods, so the rule can only keep too much back, never too little.
/// </summary>
public sealed class JsSysMethodTable
{
    /// <summary>The key of wasm-bindgen's JsValue, the end of every Deref chain.</summary>
    public const string JsValue = "JsValue";

    private static readonly Regex TypeLine = new("^\\s*pub\\s+type\\s+(\\w+)", RegexOptions.CultureInvariant);
    private static readonly Regex Extends = new("extends\\s*=\\s*\"?([\\w:]+)\"?", RegexOptions.CultureInvariant);
    private static readonly Regex ThisMethod = new("pub\\s+(?:unsafe\\s+)?fn\\s+(\\w+)\\s*(?:<[^(]*?>)?\\s*\\(\\s*this\\s*:\\s*&\\s*(?:'\\w+\\s+)?(?:mut\\s+)?([\\w:]+)", RegexOptions.CultureInvariant | RegexOptions.Singleline);
    private static readonly Regex InherentImpl = new("^impl(?:<.*?>)?\\s+([\\w:]+)(?:<.*>)?\\s*\\{\\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex ImplFunction = new("^\\s+pub\\s+(?:const\\s+)?(?:unsafe\\s+)?fn\\s+(\\w+)", RegexOptions.CultureInvariant);
    private static readonly Regex TopLevelType = new("^\\s{0,4}pub\\s+(?:type|struct|enum|trait|mod|union)\\s+(\\w+)", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, HashSet<string>> _methods = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _derefTargets = new(StringComparer.Ordinal);
    private readonly HashSet<string> _typeNames = new(StringComparer.Ordinal);

    private JsSysMethodTable()
    {
    }

    /// <summary>The names js-sys declares as types or modules (for the glob-import rule).</summary>
    public IReadOnlyCollection<string> TypeNames => _typeNames;

    /// <summary>
    /// Reads js-sys and wasm-bindgen.
    /// </summary>
    /// <param name="jsSysFolder">The vendored js-sys crate's folder.</param>
    /// <param name="wasmBindgenFolder">The vendored wasm-bindgen crate's folder.</param>
    public static JsSysMethodTable Load(string jsSysFolder, string wasmBindgenFolder)
    {
        var table = new JsSysMethodTable();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(jsSysFolder, "src"), "*.rs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            table.Read(File.ReadAllText(file), "js_sys::", isJsSys: true);
        }

        table.Read(File.ReadAllText(Path.Combine(wasmBindgenFolder, "src", "lib.rs")), string.Empty, isJsSys: false);
        return table;
    }

    /// <summary>
    /// The methods a type has: its own, as far as this table knows them.
    /// </summary>
    /// <param name="type">A key: <c>js_sys::Object</c>, or <see cref="JsValue"/>.</param>
    public IReadOnlyCollection<string> MethodsOf(string type)
        => _methods.TryGetValue(type, out var names) ? names : (IReadOnlyCollection<string>)Array.Empty<string>();

    /// <summary>
    /// The type a js-sys type derefs to: its first <c>extends</c>, else <see cref="JsValue"/>; null
    /// for JsValue itself.
    /// </summary>
    /// <param name="type">A key: <c>js_sys::Object</c>, or <see cref="JsValue"/>.</param>
    public string DerefTarget(string type)
        => type == JsValue ? null : _derefTargets.TryGetValue(type, out var target) ? target : JsValue;

    private void Read(string text, string prefix, bool isJsSys)
    {
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        for (var i = 0; i < lines.Length; i++)
        {
            Match match;
            if (isJsSys && (match = TypeLine.Match(lines[i])).Success)
            {
                var name = prefix + match.Groups[1].Value;
                var attributes = new List<string>();
                for (var k = i - 1; k >= 0; k--)
                {
                    var previous = lines[k].Trim();
                    if (previous.Length == 0 || previous.EndsWith(';') || previous.EndsWith('{') || previous == "}")
                    {
                        break;
                    }

                    attributes.Insert(0, previous);
                }

                var extends = Extends.Match(string.Join(" ", attributes));
                if (extends.Success && !_derefTargets.ContainsKey(name))
                {
                    _derefTargets[name] = Key(extends.Groups[1].Value);
                }
            }

            if (isJsSys && (match = TopLevelType.Match(lines[i])).Success)
            {
                _typeNames.Add(match.Groups[1].Value);
            }

            if ((match = InherentImpl.Match(lines[i])).Success && !lines[i].Contains(" for ", StringComparison.Ordinal))
            {
                var owner = match.Groups[1].Value == JsValue ? JsValue : prefix + RustSourceParser.TypeName(match.Groups[1].Value);
                for (var k = i + 1; k < lines.Length && lines[k] != "}"; k++)
                {
                    var function = ImplFunction.Match(lines[k]);
                    if (function.Success)
                    {
                        Add(owner, function.Groups[1].Value);
                    }
                }
            }
        }

        if (isJsSys)
        {
            foreach (Match method in ThisMethod.Matches(text))
            {
                Add(prefix + RustSourceParser.TypeName(method.Groups[2].Value), method.Groups[1].Value);
            }
        }
    }

    private static string Key(string written)
    {
        var name = RustSourceParser.TypeName(written);
        return name == JsValue ? JsValue : "js_sys::" + name;
    }

    private void Add(string owner, string method)
    {
        if (!_methods.TryGetValue(owner, out var names))
        {
            _methods[owner] = names = new HashSet<string>(StringComparer.Ordinal);
        }

        names.Add(method);
    }
}
