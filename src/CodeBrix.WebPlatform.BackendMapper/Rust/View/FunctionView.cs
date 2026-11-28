namespace CodeBrix.WebPlatform.BackendMapper.Rust.View;

/// <summary>An endpoint as the api template sees it: one Rust function.</summary>
internal sealed class FunctionView
{
    public string Name { get; set; }

    public string Doc { get; set; }

    public string Parameters { get; set; }

    public bool IsFile { get; set; }

    public bool HasResponse { get; set; }

    public string ReturnType { get; set; }

    public string Method { get; set; }

    public string Auth { get; set; }

    /// <summary>A statement that builds <c>query_string</c>, or empty.</summary>
    public string QueryStatement { get; set; }

    /// <summary>An expression for the path with its query string: a string literal, or a <c>format!</c> call.</summary>
    public string Path { get; set; }

    /// <summary><c>None</c> or <c>Some(client::body(body)?)</c>.</summary>
    public string Body { get; set; }

    /// <summary>For a file endpoint: the name of the function that reads the file as bytes; otherwise empty.</summary>
    public string BytesName { get; set; } = string.Empty;

    /// <summary>For a file endpoint: the doc line of the function that reads the file as bytes; otherwise empty.</summary>
    public string BytesDoc { get; set; } = string.Empty;

    /// <summary>For a file endpoint: the Rust type that function's <c>ApiResult</c> carries; otherwise empty.</summary>
    public string BytesReturnType { get; set; } = string.Empty;

    /// <summary>For a file endpoint: the path argument that function hands the shared client (a string literal, or a borrowed <c>format!</c> call); otherwise empty.</summary>
    public string BytesPath { get; set; } = string.Empty;

    /// <summary>For a file endpoint: the name of the function that reads the body in pieces as they arrive; otherwise empty.</summary>
    public string StreamName { get; set; } = string.Empty;

    /// <summary>For a file endpoint: the doc line of the function that reads the body in pieces; otherwise empty.</summary>
    public string StreamDoc { get; set; } = string.Empty;

    /// <summary>True for a file endpoint whose parts may be requested (<c>CanSeek</c>): the template writes the
    /// reader of a part and the reader of the body in pieces from an offset.</summary>
    public bool CanSeek { get; set; }

    /// <summary>For a file endpoint that can seek: the name of the function that reads a part of the file; otherwise empty.</summary>
    public string RangeName { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the doc line of the function that reads a part of the file; otherwise empty.</summary>
    public string RangeDoc { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the parameters of the function that reads a part of the file
    /// (the endpoint's own, then the part asked for); otherwise empty.</summary>
    public string RangeParameters { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the name of the parameter that says which part is asked for; otherwise empty.</summary>
    public string RangeArgument { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the name of the function that reads the body in pieces from an offset; otherwise empty.</summary>
    public string StreamFromName { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the doc line of the function that reads the body in pieces from an offset; otherwise empty.</summary>
    public string StreamFromDoc { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the parameters of the function that reads the body in pieces from
    /// an offset (the endpoint's own, then the offset); otherwise empty.</summary>
    public string StreamFromParameters { get; set; } = string.Empty;

    /// <summary>For a file endpoint that can seek: the name of the parameter that holds the offset; otherwise empty.</summary>
    public string StreamFromArgument { get; set; } = string.Empty;
}
