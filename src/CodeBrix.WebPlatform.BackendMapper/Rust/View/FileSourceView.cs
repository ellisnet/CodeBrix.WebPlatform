namespace CodeBrix.WebPlatform.BackendMapper.Rust.View;

/// <summary>A file source as the file_sources template sees it: one Rust module of client functions.</summary>
internal sealed class FileSourceView
{
    /// <summary>The source's name as the backend declares it, inside a Rust string literal.</summary>
    public string WireName { get; set; }

    /// <summary>The Rust module's name.</summary>
    public string Module { get; set; }

    /// <summary>The full name of the .NET type that implements the source, for the doc comment.</summary>
    public string ClrName { get; set; }

    /// <summary>The source's address, inside a Rust string literal.</summary>
    public string Path { get; set; }

    /// <summary><c>Auth::Session</c> or <c>Auth::Public</c>.</summary>
    public string Auth { get; set; }

    /// <summary>"needs sign-in" or "open to everyone", for the doc comments.</summary>
    public string SignInDoc { get; set; }
}
