using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>What cargo writes with <c>--message-format=json</c>: one JSON object a line, among lines of its own and of build scripts.</summary>
internal sealed class CargoMessages
{
    private CargoMessages()
    {
    }

    /// <summary>The compiler's errors, each as its whole text.</summary>
    internal IReadOnlyList<string> Errors { get; private init; }

    /// <summary>The compiler's warnings, each as its whole text and none twice, without the lines that only count them.</summary>
    internal IReadOnlyList<string> Warnings { get; private init; }

    /// <summary>The programs that were built, by the name of the target.</summary>
    internal IReadOnlyDictionary<string, string> Programs { get; private init; }

    /// <summary>Every line that is not one of cargo's messages.</summary>
    internal string OtherOutput { get; private init; }

    /// <summary>Reads cargo's output.</summary>
    /// <param name="output">Everything cargo wrote, standard output and standard error together.</param>
    internal static CargoMessages Read(string output)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var programs = new Dictionary<string, string>(StringComparer.Ordinal);
        var others = new List<string>();
        foreach (var line in (output ?? string.Empty).Split('\n'))
        {
            if (!TryRead(line, errors, warnings, programs))
            {
                others.Add(line);
            }
        }

        return new CargoMessages { Errors = errors.Distinct().ToArray(), Warnings = warnings.Distinct().ToArray(), Programs = programs, OtherOutput = string.Join('\n', others) };
    }

    private static bool TryRead(string line, List<string> errors, List<string> warnings, Dictionary<string, string> programs)
    {
        if (!line.StartsWith('{'))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            var message = document.RootElement;
            switch (Text(message, "reason"))
            {
                case null:
                    return false;
                case "compiler-artifact" when Text(message, "executable") is string program:
                    programs[Text(message.GetProperty("target"), "name")] = program;
                    break;
                case "compiler-message":
                    var diagnostic = message.GetProperty("message");
                    var level = Text(diagnostic, "level");
                    var text = Text(diagnostic, "rendered")?.TrimEnd();
                    if (string.IsNullOrEmpty(text))
                    {
                        break;
                    }

                    if (level != null && level.StartsWith("error", StringComparison.Ordinal))
                    {
                        errors.Add(text);
                    }
                    else if (level == "warning" && HasPlace(diagnostic))
                    {
                        warnings.Add(text);
                    }

                    break;
            }

            return true;
        }
        catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Whether a warning is about a place in the code. "3 warnings emitted" is not.</summary>
    private static bool HasPlace(JsonElement diagnostic) => diagnostic.TryGetProperty("spans", out var spans) && spans.ValueKind == JsonValueKind.Array && spans.GetArrayLength() > 0;

    private static string Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
