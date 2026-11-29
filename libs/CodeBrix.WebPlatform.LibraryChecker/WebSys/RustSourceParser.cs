using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// Reads the declarations of web-sys's GENERATED source - files written by wasm-bindgen's
/// generator and formatted by rustfmt, where every declaration starts at the indentation of its
/// block (four spaces per level) and ends either on a line ending in <c>;</c> or at the line that
/// is exactly the closing brace at its own indentation. Anything that does not fit that shape is
/// refused with a <see cref="FormatException"/>, so that the release rule never guesses.
/// </summary>
public static class RustSourceParser
{
    private static readonly Regex Visibility = new("^pub(\\([^)]*\\))?\\s+", RegexOptions.CultureInvariant);
    private static readonly Regex ImplHeader = new("^impl(?:<[^{]*?>)?\\s+(.+?)\\s*\\{$", RegexOptions.CultureInvariant);
    private static readonly Regex EnumHeader = new("^enum\\s+(\\w+)", RegexOptions.CultureInvariant);
    private static readonly Regex ModHeader = new("^mod\\s+(\\w+)\\s*(;|\\{)", RegexOptions.CultureInvariant);
    private static readonly Regex TypeHeader = new("^type\\s+(\\w+)", RegexOptions.CultureInvariant);
    private static readonly Regex FnHeader = new("^(?:const\\s+)?(?:unsafe\\s+)?(?:extern\\s+\"[^\"]*\"\\s+)?fn\\s+(\\w+)", RegexOptions.CultureInvariant);
    private static readonly Regex ConstHeader = new("^const\\s+(\\w+)\\s*:", RegexOptions.CultureInvariant);
    private static readonly Regex MethodFlag = new("\\bmethod\\b", RegexOptions.CultureInvariant);
    private static readonly Regex StaticMethodOf = new("static_method_of\\s*=\\s*\"?([\\w:]+)\"?", RegexOptions.CultureInvariant);
    private static readonly Regex ConstructorFlag = new("\\bconstructor\\b", RegexOptions.CultureInvariant);
    private static readonly Regex ThisParameter = new("\\(\\s*this\\s*:\\s*&\\s*(?:'\\w+\\s+)?(?:mut\\s+)?([\\w:]+)", RegexOptions.CultureInvariant);
    private static readonly Regex ReturnType = new("->\\s*(?:Result\\s*<\\s*)?([\\w:]+)", RegexOptions.CultureInvariant);
    private static readonly Regex SelfParameter = new("fn\\s+\\w+\\s*(?:<[^(]*>)?\\s*\\(\\s*(?:&\\s*(?:'\\w+\\s+)?)?(?:mut\\s+)?self\\b", RegexOptions.CultureInvariant);
    private static readonly Regex ExtendsPattern = new("extends\\s*=\\s*\"?([\\w:]+)\"?", RegexOptions.CultureInvariant);

    /// <summary>
    /// Parses one source file.
    /// </summary>
    /// <param name="relativePath">The file's path inside the crate, with forward slashes.</param>
    /// <param name="text">The file's text.</param>
    /// <returns>The file's top-level declarations, each with its members.</returns>
    /// <exception cref="FormatException">The file does not have the generated shape.</exception>
    public static IReadOnlyList<RustItem> Parse(string relativePath, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        var items = new List<RustItem>();
        new FileParser(relativePath, lines).ParseRange(0, lines.Length, 0, null, "crate", items);
        return items;
    }

    /// <summary>
    /// Every declaration of a list and of their blocks, depth first, in source order.
    /// </summary>
    /// <param name="items">Top-level declarations.</param>
    public static IEnumerable<RustItem> Flatten(IEnumerable<RustItem> items)
    {
        foreach (var item in items)
        {
            yield return item;
            foreach (var member in Flatten(item.Members))
            {
                yield return member;
            }
        }
    }

    /// <summary>
    /// Counts the brackets of a line outside string literals: round and square together, and curly
    /// apart.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="round">The change in round plus square bracket depth.</param>
    /// <param name="curly">The change in curly bracket depth.</param>
    internal static void CountBrackets(string line, out int round, out int curly)
    {
        round = 0;
        curly = 0;
        var inString = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inString)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inString = true;
                    break;
                case '/' when i + 1 < line.Length && line[i + 1] == '/':
                    return;
                case '(' or '[':
                    round++;
                    break;
                case ')' or ']':
                    round--;
                    break;
                case '{':
                    curly++;
                    break;
                case '}':
                    curly--;
                    break;
            }
        }

        if (inString)
        {
            throw new FormatException("a string literal continues onto the next line");
        }
    }

    private sealed class FileParser
    {
        private readonly string _file;
        private readonly string[] _lines;

        public FileParser(string file, string[] lines)
        {
            _file = file;
            _lines = lines;
        }

        public void ParseRange(int from, int to, int indent, RustItem parent, string scope, List<RustItem> items)
        {
            var attributes = new List<RustAttribute>();
            var first = -1;
            var i = from;
            while (i < to)
            {
                var line = _lines[i];
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    i++;
                    continue;
                }

                var actual = line.Length - line.TrimStart(' ').Length;
                if (actual != indent || line.StartsWith('\t'))
                {
                    throw Problem(i, $"expected an indentation of {indent} spaces, found {actual}");
                }

                if (trimmed.StartsWith("#![", StringComparison.Ordinal))
                {
                    if (attributes.Count > 0)
                    {
                        throw Problem(i, "an inner attribute after outer attributes");
                    }

                    i = EndOfBalanced(i, to) + 1;
                    continue;
                }

                if (trimmed.StartsWith("#[", StringComparison.Ordinal))
                {
                    var end = EndOfBalanced(i, to);
                    attributes.Add(new RustAttribute(Join(i, end), i, end));
                    if (first < 0)
                    {
                        first = i;
                    }

                    i = end + 1;
                    continue;
                }

                var (headerEnd, opensBlock) = EndOfHeader(i, to);
                var last = opensBlock ? Closing(headerEnd + 1, to, indent) : headerEnd;
                var header = Join(i, headerEnd);
                var item = Make(header, i, first < 0 ? i : first, last, attributes, parent, scope);
                if (opensBlock)
                {
                    if (item.Kind is RustItemKind.ExternBlock or RustItemKind.InherentImpl or RustItemKind.TraitImpl or RustItemKind.Module)
                    {
                        var childScope = item.Kind == RustItemKind.Module ? scope + "::" + item.Name : scope;
                        ParseRange(headerEnd + 1, last, indent + 4, item, childScope, item.Members);
                    }
                    else
                    {
                        for (var k = headerEnd + 1; k < last; k++)
                        {
                            if (_lines[k].Contains("web_sys_unstable_apis", StringComparison.Ordinal) && !_lines[k].TrimStart().StartsWith("#[doc", StringComparison.Ordinal))
                            {
                                throw Problem(k, "the unstable switch is named inside a body the rule does not read");
                            }
                        }
                    }
                }

                items.Add(item);
                attributes = new List<RustAttribute>();
                first = -1;
                i = last + 1;
            }

            if (attributes.Count > 0)
            {
                throw Problem(attributes[^1].LastLine, "attributes with no declaration after them");
            }
        }

        private RustItem Make(string header, int headerLine, int firstLine, int lastLine, List<RustAttribute> attributes, RustItem parent, string scope)
        {
            var text = Visibility.Replace(header, string.Empty);
            var declaration = Join(headerLine, lastLine);
            RustItem item;
            Match match;
            if (text.StartsWith("extern \"C\"", StringComparison.Ordinal) && text.EndsWith('{'))
            {
                item = new RustItem(RustItemKind.ExternBlock, string.Empty, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
            }
            else if ((match = ImplHeader.Match(text)).Success)
            {
                var target = match.Groups[1].Value;
                var forIndex = target.IndexOf(" for ", StringComparison.Ordinal);
                if (forIndex >= 0)
                {
                    item = new RustItem(RustItemKind.TraitImpl, TypeName(target.Substring(forIndex + 5)), _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent)
                    {
                        TraitName = target.Substring(0, forIndex).Trim(),
                    };
                }
                else
                {
                    item = new RustItem(RustItemKind.InherentImpl, TypeName(target), _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
                }
            }
            else if ((match = EnumHeader.Match(text)).Success)
            {
                item = new RustItem(RustItemKind.Enum, match.Groups[1].Value, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
            }
            else if ((match = ModHeader.Match(text)).Success)
            {
                var kind = match.Groups[2].Value == ";" ? RustItemKind.ModuleDeclaration : RustItemKind.Module;
                item = new RustItem(kind, match.Groups[1].Value, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
            }
            else if ((match = TypeHeader.Match(text)).Success && parent?.Kind == RustItemKind.ExternBlock)
            {
                item = new RustItem(RustItemKind.TypeDeclaration, match.Groups[1].Value, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
                item.Extends = ExtendsPattern.Matches(item.WasmBindgenText).Select(m => TypeName(m.Groups[1].Value, keepJsSys: true)).ToList();
            }
            else if ((match = FnHeader.Match(text)).Success)
            {
                item = new RustItem(RustItemKind.Function, match.Groups[1].Value, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
                SetOwner(item);
            }
            else if ((match = ConstHeader.Match(text)).Success)
            {
                item = new RustItem(RustItemKind.Constant, match.Groups[1].Value, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
                if (parent?.Kind == RustItemKind.InherentImpl)
                {
                    item.Owner = parent.Name;
                }
            }
            else if (text.StartsWith("use ", StringComparison.Ordinal))
            {
                item = new RustItem(RustItemKind.Use, string.Empty, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
            }
            else
            {
                item = new RustItem(RustItemKind.Other, string.Empty, _file, scope, firstLine, headerLine, lastLine, attributes, declaration, parent);
            }

            return item;
        }

        private static void SetOwner(RustItem item)
        {
            var parent = item.Parent;
            if (parent?.Kind == RustItemKind.ExternBlock)
            {
                var wasmBindgen = item.WasmBindgenText;
                Match match;
                if (MethodFlag.IsMatch(wasmBindgen) && (match = ThisParameter.Match(item.Declaration)).Success)
                {
                    item.Owner = TypeName(match.Groups[1].Value);
                    item.IsMethod = true;
                }
                else if ((match = StaticMethodOf.Match(wasmBindgen)).Success)
                {
                    item.Owner = TypeName(match.Groups[1].Value);
                }
                else if (ConstructorFlag.IsMatch(wasmBindgen) && (match = ReturnType.Match(item.Declaration)).Success)
                {
                    item.Owner = TypeName(match.Groups[1].Value);
                }
            }
            else if (parent?.Kind is RustItemKind.InherentImpl or RustItemKind.TraitImpl)
            {
                item.Owner = parent.Name;
                item.IsMethod = SelfParameter.IsMatch(item.Declaration);
            }
        }

        private int EndOfBalanced(int start, int to)
        {
            var depth = 0;
            for (var i = start; i < to; i++)
            {
                CountBracketsAt(i, out var round, out var curly);
                depth += round + curly;
                if (depth == 0)
                {
                    return i;
                }
            }

            throw Problem(start, "an attribute that never closes");
        }

        private (int End, bool OpensBlock) EndOfHeader(int start, int to)
        {
            var round = 0;
            var curly = 0;
            for (var i = start; i < to; i++)
            {
                CountBracketsAt(i, out var r, out var c);
                round += r;
                curly += c;
                var trimmed = _lines[i].Trim();
                if (round == 0 && curly == 0 && (trimmed.EndsWith(';') || trimmed.EndsWith('}')))
                {
                    return (i, false);
                }

                if (round == 0 && curly == 1 && trimmed.EndsWith('{'))
                {
                    return (i, true);
                }

                if (round < 0 || curly < 0)
                {
                    break;
                }
            }

            throw Problem(start, "a declaration whose end was not found");
        }

        private int Closing(int from, int to, int indent)
        {
            var closing = new string(' ', indent) + "}";
            for (var i = from; i < to; i++)
            {
                if (_lines[i] == closing)
                {
                    return i;
                }
            }

            throw Problem(from - 1, "a block whose closing brace was not found");
        }

        private void CountBracketsAt(int line, out int round, out int curly)
        {
            try
            {
                CountBrackets(_lines[line], out round, out curly);
            }
            catch (FormatException exception)
            {
                throw Problem(line, exception.Message);
            }
        }

        private string Join(int from, int to)
        {
            var text = new StringBuilder();
            for (var i = from; i <= to; i++)
            {
                if (text.Length > 0)
                {
                    text.Append(' ');
                }

                text.Append(_lines[i].Trim());
            }

            return text.ToString();
        }

        private FormatException Problem(int line, string message) => new($"{_file}:{line + 1}: {message}");
    }

    /// <summary>
    /// A type's own name from a written type: generics, references and the path are dropped;
    /// with <paramref name="keepJsSys"/>, a js-sys type keeps a <c>js_sys::</c> prefix.
    /// </summary>
    /// <param name="written">The type as written (<c>"::js_sys::Object"</c>, <c>Array&lt;T&gt;</c>).</param>
    /// <param name="keepJsSys">Keep the js-sys prefix.</param>
    internal static string TypeName(string written, bool keepJsSys = false)
    {
        var text = written.Trim().Trim('"').TrimStart('&').Trim();
        var generic = text.IndexOf('<');
        if (generic >= 0)
        {
            text = text.Substring(0, generic);
        }

        var segments = text.Split("::", StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return text;
        }

        var name = segments[^1].Trim();
        return keepJsSys && segments.Length > 1 && segments[^2] == "js_sys" ? "js_sys::" + name : name;
    }

    /// <summary>
    /// Parses every <c>.rs</c> file below a folder.
    /// </summary>
    /// <param name="crateFolder">The crate's folder.</param>
    /// <param name="sourceFolder">The folder inside it to read (<c>src</c>).</param>
    /// <param name="failures">Each file that does not have the generated shape, with the reason.</param>
    /// <returns>Every file's declarations, by relative path.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<RustItem>> ParseFolder(string crateFolder, string sourceFolder, IDictionary<string, string> failures)
    {
        var result = new SortedDictionary<string, IReadOnlyList<RustItem>>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(crateFolder, sourceFolder), "*.rs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(crateFolder, path).Replace('\\', '/');
            try
            {
                result[relative] = Parse(relative, File.ReadAllText(path));
            }
            catch (FormatException exception)
            {
                failures[relative] = exception.Message;
            }
        }

        return result;
    }
}
