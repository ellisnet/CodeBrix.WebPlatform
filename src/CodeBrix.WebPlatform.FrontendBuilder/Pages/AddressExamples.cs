using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>
/// Addresses counted by what is the matter with them, with a few of each kept as examples, so
/// that a report stays short whatever the number of addresses.
/// </summary>
internal sealed class AddressExamples
{
    /// <summary>How many addresses of one kind are kept.</summary>
    internal const int Kept = 3;

    /// <summary>How much of a long address is shown.</summary>
    internal const int ShownLength = 120;

    private readonly List<(string Reason, List<string> Examples)> _kinds = new();

    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    /// <summary>How many addresses there are.</summary>
    internal int Count => _counts.Values.Sum();

    /// <summary>Counts an address.</summary>
    /// <param name="reason">What is the matter, as a clause.</param>
    /// <param name="address">The address, or <c>null</c> for none.</param>
    internal void Add(string reason, string address)
    {
        if (!_counts.TryGetValue(reason, out var count))
        {
            _kinds.Add((reason, new List<string>()));
        }

        _counts[reason] = count + 1;
        if (address != null && count < Kept)
        {
            _kinds.Find(k => k.Reason == reason).Examples.Add(Show(address));
        }
    }

    /// <summary>One line for each kind: the reason, how many, and the examples.</summary>
    internal IEnumerable<string> Lines()
    {
        foreach (var (reason, examples) in _kinds)
        {
            var count = _counts[reason];
            yield return $"{count} because {reason}"
                + (examples.Count == 0 ? string.Empty : ": " + string.Join(", ", examples) + (count > examples.Count ? $" and {count - examples.Count} more" : string.Empty));
        }
    }

    /// <summary>An address for a line of a message: in quotes, shortened, without anything that breaks the line.</summary>
    internal static string Show(string address)
    {
        var isCut = address.Length > ShownLength;
        var text = new StringBuilder("'");
        foreach (var c in isCut ? address.Substring(0, char.IsHighSurrogate(address[ShownLength - 1]) ? ShownLength - 1 : ShownLength) : address)
        {
            text.Append(char.IsControl(c) ? $"\\u{(int)c:X4}" : c.ToString());
        }

        return text.Append(isCut ? "...'" : "'").ToString();
    }
}
