using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CodeBrix.WebPlatform.PageList;

namespace CodeBrix.WebPlatform.FrontendBuilder.Pages;

/// <summary>
/// What the page-list program answered (<see cref="PageListFormat"/>): which classes of the
/// backend it asked, and their pages. The pages stay in the file and are read from it one by one.
/// </summary>
internal sealed class PageListAnswer
{
    private readonly string _file;

    private PageListAnswer(string file, IReadOnlyList<string> classes, IReadOnlyList<string> passedOver, string failure, bool isComplete)
    {
        _file = file;
        Classes = classes;
        PassedOver = passedOver;
        Failure = failure;
        IsComplete = isComplete;
    }

    /// <summary>The classes that were asked, each as <c>name (assembly)</c>; empty when the backend has none.</summary>
    internal IReadOnlyList<string> Classes { get; }

    /// <summary>The classes that implement the interface and cannot be made, each with the reason, as a clause.</summary>
    internal IReadOnlyList<string> PassedOver { get; }

    /// <summary>What went wrong in the backend, for the developer; <c>null</c> for nothing.</summary>
    internal string Failure { get; }

    /// <summary>Whether the answer has its end: false when the program did not come to it.</summary>
    internal bool IsComplete { get; }

    /// <summary>Reads through an answer, whatever became of the program that wrote it.</summary>
    /// <param name="file">The file; it need not exist.</param>
    /// <exception cref="FrontendBuildException">The program that wrote it is of another version than this library.</exception>
    internal static PageListAnswer Open(string file)
    {
        var classes = new List<string>();
        var passedOver = new List<string>();
        string failure = null;
        var isComplete = false;
        try
        {
            foreach (var _ in Read(file, classes.Add, passedOver.Add, f => failure = f, () => isComplete = true))
            {
                //Only the other records are of interest here.
            }
        }
        catch (Exception exception) when (exception is EndOfStreamException or FileNotFoundException)
        {
            //The program ended before it was done.
        }

        return new PageListAnswer(file, classes, passedOver, failure, isComplete);
    }

    /// <summary>The pages, in the order in which the classes returned them, read from the file now.</summary>
    internal IEnumerable<ReturnedPage> ReadPages() => Read(_file, _ => { }, _ => { }, _ => { }, () => { });

    private static IEnumerable<ReturnedPage> Read(string file, Action<string> onClass, Action<string> onPassedOver, Action<string> onFailure, Action onEnd)
    {
        //Shared: a program that was stopped a moment ago may still have the file open.
        using var reader = new BinaryReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8);
        var version = reader.ReadByte();
        if (version != PageListFormat.Version)
        {
            throw new FrontendBuildException($"The page-list program beside the build program is not of the same version as CodeBrix.WebPlatform.FrontendBuilder (its answer has format {version}, not {PageListFormat.Version}). Rebuild the build program, so that its {PageListProgram.FolderName} folder is copied again.");
        }

        while (true)
        {
            var record = reader.ReadByte();
            switch (record)
            {
                case PageListFormat.Page:
                    yield return ReadPage(reader);
                    break;
                case PageListFormat.Class:
                    onClass($"{reader.ReadString()} ({reader.ReadString()})");
                    break;
                case PageListFormat.PassedOver:
                    onPassedOver($"{reader.ReadString()} is passed over: {reader.ReadString()}");
                    break;
                case PageListFormat.Failure:
                    onFailure(reader.ReadString());
                    yield break;
                case PageListFormat.End:
                    onEnd();
                    yield break;
                default:
                    throw new InvalidDataException($"The page list '{file}' has a record of an unknown kind ({record}).");
            }
        }
    }

    private static ReturnedPage ReadPage(BinaryReader reader)
    {
        if (!reader.ReadBoolean())
        {
            return default;
        }

        var address = reader.ReadString();
        return new ReturnedPage(address, reader.ReadBoolean() ? new DateTimeOffset(reader.ReadInt64(), new TimeSpan(reader.ReadInt64())) : null);
    }
}
