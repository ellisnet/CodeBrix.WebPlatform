namespace CodeBrix.WebPlatform.PageList;

/// <summary>
/// The answer of the page-list program: a file of records, each a byte that says what it is and
/// then its values, written with a <c>BinaryWriter</c> (texts are UTF-8 with their length before
/// them, so they may hold any character). A file is used and not the console, because the
/// backend's own code may write to the console. This source file is compiled into the program,
/// which writes the answer, and into FrontendBuilder, which reads it.
/// </summary>
internal static class PageListFormat
{
    /// <summary>The first byte of an answer. Raise it with every change to the records.</summary>
    internal const byte Version = 1;

    /// <summary>The last record: the list is complete. Without it the program ended before it was done.</summary>
    internal const byte End = 0;

    /// <summary>A class whose pages follow: its full name, the name of its assembly.</summary>
    internal const byte Class = 1;

    /// <summary>A page: whether there is one (false for a <c>null</c> in the list); then its
    /// address, whether it has a date, and with a date its ticks (local) and its offset in ticks.</summary>
    internal const byte Page = 2;

    /// <summary>A class that implements the interface but cannot be made: its full name, and why, as a clause.</summary>
    internal const byte PassedOver = 3;

    /// <summary>What went wrong, in sentences for the developer. Nothing follows it.</summary>
    internal const byte Failure = 4;
}
