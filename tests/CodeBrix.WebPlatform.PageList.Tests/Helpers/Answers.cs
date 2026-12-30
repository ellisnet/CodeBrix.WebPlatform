using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace CodeBrix.WebPlatform.PageList.Tests.Helpers;

/// <summary>Runs page classes and reads the answer back, one text for each record.</summary>
internal static class Answers
{
    internal static IReadOnlyList<string> Of(SitePagesClasses classes)
    {
        using var stream = new MemoryStream();
        using (var writer = new PageListWriter(stream))
        {
            PageLister.Run(classes, writer);
            writer.End();
        }

        return Read(stream.ToArray());
    }

    internal static IReadOnlyList<string> Read(byte[] answer)
    {
        using var reader = new BinaryReader(new MemoryStream(answer));
        var records = new List<string>();
        if (reader.ReadByte() != PageListFormat.Version)
        {
            throw new InvalidDataException("Not the version of these tests.");
        }

        while (true)
        {
            switch (reader.ReadByte())
            {
                case PageListFormat.End:
                    records.Add("end");
                    return records;
                case PageListFormat.Class:
                    records.Add($"class {reader.ReadString()} of {reader.ReadString()}");
                    break;
                case PageListFormat.PassedOver:
                    records.Add($"not {reader.ReadString()}: {reader.ReadString()}");
                    break;
                case PageListFormat.Failure:
                    records.Add("failure " + reader.ReadString());
                    return records;
                case PageListFormat.Page when !reader.ReadBoolean():
                    records.Add("null");
                    break;
                default:
                    var address = reader.ReadString();
                    records.Add(reader.ReadBoolean()
                        ? address + " " + new DateTimeOffset(reader.ReadInt64(), new TimeSpan(reader.ReadInt64())).ToString("O", CultureInfo.InvariantCulture)
                        : address);
                    break;
            }
        }
    }
}
