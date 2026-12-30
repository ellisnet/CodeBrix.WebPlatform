using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>
/// What became of one page, as the program that drew it reports it (the JSON file of the shared
/// Rust crate's <c>prerender/renderer</c>, whose module comment is the contract).
/// </summary>
internal sealed class PageOutcome
{
    /// <summary>The number of the report's format this build reads.</summary>
    internal const int Format = 1;

    internal PageOutcome(PageOutcomeKind kind, IReadOnlyList<FrontendSkipReason> reasons, long documentBytes = 0)
    {
        Kind = kind;
        Reasons = reasons;
        DocumentBytes = documentBytes;
    }

    /// <summary>What became of it.</summary>
    internal PageOutcomeKind Kind { get; }

    /// <summary>Why it has no document, the most important reason first; empty when it has one.</summary>
    internal IReadOnlyList<FrontendSkipReason> Reasons { get; }

    /// <summary>The size of its document.</summary>
    internal long DocumentBytes { get; }

    /// <summary>One reason.</summary>
    internal static PageOutcome Of(PageOutcomeKind kind, string code, string text) => new(kind, new[] { new FrontendSkipReason(code, text) });

    /// <summary>Reads a report.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The outcome; <c>null</c> when there is no complete report.</returns>
    internal static PageOutcome Read(string file)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(file));
            var report = document.RootElement;
            var format = report.GetProperty("format").GetInt32();
            var reasons = new List<FrontendSkipReason>();
            foreach (var reason in report.GetProperty("reasons").EnumerateArray())
            {
                reasons.Add(new FrontendSkipReason(reason.GetProperty("code").GetString(), reason.GetProperty("text").GetString()));
            }

            var kind = (format, report.GetProperty("outcome").GetString()) switch
            {
                (Format, "prerendered") => PageOutcomeKind.PreRendered,
                (Format, "skipped") when reasons.Count > 0 => PageOutcomeKind.Skipped,
                (Format, "failed") when reasons.Count > 0 => PageOutcomeKind.Failed,
                _ => (PageOutcomeKind?)null,
            };
            return kind == null
                ? Of(PageOutcomeKind.Failed, "report", "The frontend and the build program do not fit together: the report of a page cannot be read. Run MaterializeAsync with this build program before the build, so that the frontend is compiled with this version's shared crate.")
                : new PageOutcome(kind.Value, reasons, report.GetProperty("documentBytes").GetInt64());
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException || e is KeyNotFoundException || e is InvalidOperationException || e is FormatException)
        {
            return null;
        }
    }
}
