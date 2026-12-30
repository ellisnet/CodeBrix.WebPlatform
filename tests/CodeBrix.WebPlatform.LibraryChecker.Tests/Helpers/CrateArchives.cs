using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.Helpers;

/// <summary>
/// Writes <c>.crate</c> archives (a gzip-compressed tar with one top-level folder) with the
/// <c>.sha256</c> file beside them, as the repository keeps them.
/// </summary>
internal static class CrateArchives
{
    /// <summary>Writes <c>&lt;directory&gt;/&lt;name&gt;-&lt;version&gt;.crate</c> and its checksum file.</summary>
    /// <returns>The archive's path.</returns>
    public static string Write(string directory, string name, string version, IDictionary<string, string> files)
    {
        var path = Path.Combine(directory, $"{name}-{version}.crate");
        Directory.CreateDirectory(directory);
        using (var file = File.Create(path))
        using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar))
        {
            foreach (var pair in files)
            {
                tar.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, $"{name}-{version}/{pair.Key}")
                {
                    DataStream = new MemoryStream(Encoding.UTF8.GetBytes(pair.Value)),
                });
            }
        }

        File.WriteAllText(path + ".sha256", Checksum(path) + "  " + Path.GetFileName(path) + "\n");
        return path;
    }

    /// <summary>The SHA-256 of a file, lowercase hexadecimal.</summary>
    public static string Checksum(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
