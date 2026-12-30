using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.Helpers;

/// <summary>
/// Reads a <c>robots.txt</c> as a crawler that follows RFC 9309 does: the rules of the group for
/// <c>*</c>; the longest pattern that takes the address counts, <c>Allow</c> among equals; <c>*</c>
/// is any text and <c>$</c> at the end the end of the address; both sides are percent-encoded the
/// same way first. It shares nothing with the code that writes the file.
/// </summary>
public sealed class RobotsReader
{
    private readonly List<(bool Allows, string Pattern, Regex Regex)> _rules = new();

    /// <summary>Reads the text of a file.</summary>
    public RobotsReader(string text)
    {
        var isOurs = false;
        foreach (var line in text.Split('\n').Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0))
        {
            var (name, value) = (line.Substring(0, line.IndexOf(':')).Trim().ToLowerInvariant(), line.Substring(line.IndexOf(':') + 1).Trim());
            switch (name)
            {
                case "user-agent":
                    isOurs = value == "*";
                    break;
                case "sitemap":
                    Sitemaps.Add(value);
                    break;
                case "allow" or "disallow" when isOurs && value.Length > 0:
                    var pattern = Normalize(value);
                    var isWhole = pattern.EndsWith('$');
                    var body = string.Join(".*", (isWhole ? pattern.Substring(0, pattern.Length - 1) : pattern).Split('*').Select(Regex.Escape));
                    _rules.Add((name == "allow", pattern, new Regex("^" + body + (isWhole ? "$" : string.Empty), RegexOptions.CultureInvariant | RegexOptions.Singleline)));
                    break;
                case "allow" or "disallow":
                    break;
                default:
                    throw new FormatException("Not a line of robots.txt: " + line);
            }
        }
    }

    /// <summary>The addresses of the sitemap lines.</summary>
    public List<string> Sitemaps { get; } = new();

    /// <summary>Whether the crawler may fetch an address: path and query, from the site's root.</summary>
    public bool Allows(string address)
    {
        var taking = _rules.Where(r => r.Regex.IsMatch(Normalize(address))).ToList();
        return taking.Count == 0 || taking.Where(r => r.Pattern.Length == taking.Max(t => t.Pattern.Length)).Any(r => r.Allows);
    }

    /// <summary>The answer of a crawler that takes the first rule that fits, whatever its length.</summary>
    public bool AllowsByTheFirstRule(string address)
        => _rules.Where(r => r.Regex.IsMatch(Normalize(address))).Select(r => r.Allows).DefaultIfEmpty(true).First();

    /// <summary>Percent-encodes what is not ASCII, and decodes the encoded letters, digits and <c>-._~</c>.</summary>
    private static string Normalize(string text)
    {
        var encoded = string.Concat(Encoding.UTF8.GetBytes(text).Select(b => b < 0x80 ? ((char)b).ToString() : "%" + b.ToString("X2")));
        return Regex.Replace(encoded, "%([0-9A-Fa-f]{2})", m =>
        {
            var c = (char)Convert.ToByte(m.Groups[1].Value, 16);
            return char.IsAsciiLetterOrDigit(c) || "-._~".Contains(c) ? c.ToString() : m.Value.ToUpperInvariant();
        });
    }
}
