namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// One outer attribute of a declaration (<c>#[...]</c>), which may span several lines.
/// </summary>
public sealed class RustAttribute
{
    internal RustAttribute(string text, int firstLine, int lastLine)
    {
        Text = text;
        FirstLine = firstLine;
        LastLine = lastLine;
    }

    /// <summary>The attribute's text: its lines trimmed and joined with single spaces.</summary>
    public string Text { get; }

    /// <summary>Its first line, zero-based.</summary>
    public int FirstLine { get; }

    /// <summary>Its last line, zero-based.</summary>
    public int LastLine { get; }

    /// <inheritdoc />
    public override string ToString() => Text;
}
