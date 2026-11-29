namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// What the release rule decided for ONE <c>#[cfg(web_sys_unstable_apis)]</c> line of web-sys:
/// the line is removed (the declaration it hides is released) or kept, with the reason.
/// </summary>
public sealed class WebSysDecision
{
    internal WebSysDecision(string file, int line, string feature, string description, RustItem item)
    {
        File = file;
        Line = line;
        Feature = feature;
        Description = description;
        Item = item;
    }

    /// <summary>The file, relative to the crate folder, with forward slashes.</summary>
    public string File { get; }

    /// <summary>The line of the <c>#[cfg(web_sys_unstable_apis)]</c> attribute, one-based.</summary>
    public int Line { get; }

    /// <summary>The cargo feature of the file (<c>Gamepad</c> for <c>gen_Gamepad.rs</c>); empty outside the binding files.</summary>
    public string Feature { get; }

    /// <summary>What the line hides: <c>Gamepad::vibration_actuator</c>, <c>type GpuDevice</c>.</summary>
    public string Description { get; }

    /// <summary>The declaration (null when its file could not be read).</summary>
    public RustItem Item { get; }

    /// <summary>True when the line is removed.</summary>
    public bool Released => Reason == null;

    /// <summary>Why the line is kept (the declaration is never released); null when it is released.</summary>
    public string Reason { get; internal set; }

    /// <summary>The short name of the rule that kept it (<c>REPLACES</c>, <c>SHADOWS</c> ...); null when released.</summary>
    public string Rule { get; internal set; }

    internal void Keep(string rule, string reason)
    {
        if (Reason == null)
        {
            Rule = rule;
            Reason = reason;
        }
    }

    /// <inheritdoc />
    public override string ToString() => $"{File}:{Line} {Description}: {(Released ? "released" : Rule + " " + Reason)}";
}
