using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// One platform a frontend's crates are compiled for - the browser's
/// (<c>wasm32-unknown-unknown</c>) or the build machine's, where build scripts and proc macros
/// run - with the <c>cfg</c> values rustc prints for it, so that the condition of a
/// platform-specific dependency (<c>[target.'cfg(windows)'.dependencies]</c>, or a target name)
/// can be judged. The answer is THREE-VALUED and leans to "may apply": a condition on a name
/// rustc does not print and does not own (a <c>--cfg</c> a build passes, as dx does for
/// <c>getrandom_backend</c>, or a target feature switched on by flags) is "unknown", and an
/// unknown condition, or one that cannot be read, counts as one that applies.
/// </summary>
internal sealed class CargoTargetPlatform
{
    /// <summary>The browser's target: every frontend is compiled for it.</summary>
    internal const string WebAssemblyTriple = "wasm32-unknown-unknown";

    // Names rustc decides by itself: absent from its list means false, not unknown.
    private static readonly HashSet<string> OwnedNames = new(StringComparer.Ordinal)
    {
        "unix", "windows", "test", "doc", "doctest", "miri", "debug_assertions", "proc_macro",
        "target_thread_local", "overflow_checks", "ub_checks", "contract_checks", "emscripten_wasm_eh",
    };

    private static readonly HashSet<string> OwnedKeys = new(StringComparer.Ordinal)
    {
        "target_os", "target_family", "target_arch", "target_env", "target_abi", "target_vendor",
        "target_endian", "target_pointer_width", "target_has_atomic", "target_has_atomic_load_store",
        "target_has_atomic_equal_alignment", "target_has_atomic_primitive_alignment", "panic",
        "relocation_model", "sanitize", "fmt_debug", "target_object_format", "target_has_reliable_f16",
        "target_has_reliable_f128",
    };

    // Values of these keys can be switched on by flags (RUSTFLAGS, -C target-feature): an absent
    // value is unknown.
    private static readonly HashSet<string> OpenKeys = new(StringComparer.Ordinal) { "target_feature" };

    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private readonly HashSet<(string Key, string Value)> _pairs = new();
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);

    /// <summary>A platform from rustc's <c>--print cfg</c> output for it.</summary>
    /// <param name="triple">The target name (<c>x86_64-unknown-linux-gnu</c>).</param>
    /// <param name="printedCfg">What <c>rustc --print cfg [--target triple]</c> printed.</param>
    internal CargoTargetPlatform(string triple, string printedCfg)
    {
        Triple = triple;
        foreach (var raw in (printedCfg ?? string.Empty).Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var equals = line.IndexOf('=');
            if (equals < 0)
            {
                _names.Add(line);
                continue;
            }

            var key = line.Substring(0, equals).Trim();
            var value = line.Substring(equals + 1).Trim().Trim('"');
            _pairs.Add((key, value));
            _keys.Add(key);
        }
    }

    /// <summary>The target name.</summary>
    internal string Triple { get; }

    /// <summary>
    /// Whether a dependency with this platform condition is used on this platform: true, false,
    /// or null for "cannot be known here" (which a caller treats as "may be used").
    /// </summary>
    /// <param name="condition">cargo's condition (<c>cfg(...)</c> or a target name); null or
    /// empty for a dependency of every platform.</param>
    internal bool? Applies(string condition)
    {
        if (string.IsNullOrWhiteSpace(condition))
        {
            return true;
        }

        var text = condition.Trim();
        if (!text.StartsWith("cfg(", StringComparison.Ordinal))
        {
            return string.Equals(text, Triple, StringComparison.Ordinal);
        }

        try
        {
            var parser = new Parser(text, this);
            var result = parser.ParseCfg();
            return parser.AtEnd ? result : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Whether the dependency may be used on this platform (true unless it surely is not).</summary>
    /// <param name="condition">cargo's condition; null for every platform.</param>
    internal bool MayApply(string condition) => Applies(condition) != false;

    private bool? Name(string name)
    {
        if (name == "true")
        {
            return true;
        }

        if (name == "false")
        {
            return false;
        }

        if (_names.Contains(name))
        {
            return true;
        }

        return OwnedNames.Contains(name) || _keys.Contains(name) || OwnedKeys.Contains(name) ? false : null;
    }

    private bool? Pair(string key, string value)
    {
        if (_pairs.Contains((key, value)))
        {
            return true;
        }

        if (OpenKeys.Contains(key))
        {
            return null;
        }

        return _keys.Contains(key) || OwnedKeys.Contains(key) ? false : null;
    }

    private sealed class Parser
    {
        private readonly string _text;
        private readonly CargoTargetPlatform _platform;
        private int _at;

        internal Parser(string text, CargoTargetPlatform platform)
        {
            _text = text;
            _platform = platform;
        }

        internal bool AtEnd
        {
            get
            {
                SkipSpace();
                return _at == _text.Length;
            }
        }

        internal bool? ParseCfg()
        {
            Expect("cfg");
            Expect("(");
            var result = Expression();
            Expect(")");
            return result;
        }

        private bool? Expression()
        {
            var word = Identifier();
            SkipSpace();
            if (word is "all" or "any" or "not" && Peek() == '(')
            {
                Expect("(");
                var parts = new List<bool?>();
                SkipSpace();
                while (Peek() != ')')
                {
                    parts.Add(Expression());
                    SkipSpace();
                    if (Peek() == ',')
                    {
                        _at++;
                        SkipSpace();
                    }
                    else
                    {
                        break;
                    }
                }

                Expect(")");
                return word switch
                {
                    "all" => parts.Any(p => p == false) ? false : parts.Any(p => p == null) ? null : true,
                    "any" => parts.Any(p => p == true) ? true : parts.Any(p => p == null) ? null : false,
                    _ => parts.Count == 1 ? !parts[0] : throw new FormatException("not() takes one condition"),
                };
            }

            if (Peek() == '=')
            {
                _at++;
                return _platform.Pair(word, String());
            }

            return _platform.Name(word);
        }

        private string Identifier()
        {
            SkipSpace();
            var start = _at;
            if (_at < _text.Length && (char.IsLetter(_text[_at]) || _text[_at] == '_'))
            {
                _at++;
                while (_at < _text.Length && (char.IsLetterOrDigit(_text[_at]) || _text[_at] == '_'))
                {
                    _at++;
                }
            }

            if (_at == start)
            {
                throw new FormatException("a name was expected");
            }

            return _text.Substring(start, _at - start);
        }

        private string String()
        {
            SkipSpace();
            if (Peek() != '"')
            {
                throw new FormatException("a string was expected");
            }

            _at++;
            var value = new StringBuilder();
            while (_at < _text.Length && _text[_at] != '"')
            {
                if (_text[_at] == '\\' && _at + 1 < _text.Length)
                {
                    _at++;
                }

                value.Append(_text[_at]);
                _at++;
            }

            if (_at == _text.Length)
            {
                throw new FormatException("a string was not closed");
            }

            _at++;
            return value.ToString();
        }

        private void Expect(string token)
        {
            SkipSpace();
            if (string.CompareOrdinal(_text, _at, token, 0, token.Length) != 0)
            {
                throw new FormatException($"'{token}' was expected");
            }

            _at += token.Length;
        }

        private char Peek()
        {
            SkipSpace();
            return _at < _text.Length ? _text[_at] : '\0';
        }

        private void SkipSpace()
        {
            while (_at < _text.Length && char.IsWhiteSpace(_text[_at]))
            {
                _at++;
            }
        }
    }
}
