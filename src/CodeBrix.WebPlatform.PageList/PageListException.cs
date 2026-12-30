using System;

namespace CodeBrix.WebPlatform.PageList;

/// <summary>The pages cannot be listed; the message says why and what to do, for the backend's developer.</summary>
internal sealed class PageListException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">The sentences.</param>
    internal PageListException(string message)
        : base(message)
    {
    }
}
