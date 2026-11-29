using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.WebPlatform.LibraryChecker.WebSys;

/// <summary>
/// What <see cref="WebSysPatch.Build"/> made: the patched crate, the decisions and the records.
/// </summary>
public sealed class WebSysPatchResult
{
    internal WebSysPatchResult(string folder, string version, string packageChecksum, IReadOnlyList<WebSysDecision> decisions, int modifiedFileCount, string notice, string recordText, string featuresText)
    {
        Folder = folder;
        Version = version;
        PackageChecksum = packageChecksum;
        Decisions = decisions;
        ModifiedFileCount = modifiedFileCount;
        Notice = notice;
        RecordText = recordText;
        FeaturesText = featuresText;
    }

    /// <summary>The patched crate's folder (<c>web-sys-&lt;version&gt;</c>).</summary>
    public string Folder { get; }

    /// <summary>The crate's version.</summary>
    public string Version { get; }

    /// <summary>The crates.io checksum of the archive (lowercase hexadecimal).</summary>
    public string PackageChecksum { get; }

    /// <summary>Every <c>#[cfg(web_sys_unstable_apis)]</c> line's decision, in file and line order.</summary>
    public IReadOnlyList<WebSysDecision> Decisions { get; }

    /// <summary>The number of lines removed.</summary>
    public int ReleasedCount => Decisions.Count(d => d.Released);

    /// <summary>The number of files the patch modified: each lost at least one line and carries <see cref="Notice"/>.</summary>
    public int ModifiedFileCount { get; }

    /// <summary>The change notice at the top of every modified file (<see cref="WebSysPatch.ChangeNotice"/>).</summary>
    public string Notice { get; }

    /// <summary>The release record (RELEASE-RECORD.txt).</summary>
    public string RecordText { get; }

    /// <summary>The released-features list (RELEASED-FEATURES.txt).</summary>
    public string FeaturesText { get; }
}
