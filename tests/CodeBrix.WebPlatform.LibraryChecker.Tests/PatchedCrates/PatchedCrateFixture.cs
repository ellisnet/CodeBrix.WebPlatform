using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.WebPlatform.LibraryChecker.Maintenance;
using CodeBrix.WebPlatform.LibraryChecker.Tests.Helpers;

namespace CodeBrix.WebPlatform.LibraryChecker.Tests.PatchedCrates;

/// <summary>
/// A made-up repository whose platform crates hold one crate set up for hand-written patches,
/// <c>gizmo</c> 1.2.3, in good order: archive, checksum, notes, lock file, root notices.
/// </summary>
internal sealed class PatchedCrateFixture : IDisposable
{
    public const string Rust = "src/CodeBrix.WebPlatform.FrontendBuilder/Rust/";
    public const string Records = Rust + "vendoring/gizmo/";
    public const string Vendored = Rust + "vendor/gizmo-1.2.3/";

    /// <summary>Changes src/lib.rs, with its comment.</summary>
    public const string Patch = "--- a/src/lib.rs\n+++ b/src/lib.rs\n@@ -1,3 +1,4 @@\n #![no_std]\n-pub fn old() {}\n+// CodeBrix change: another name.\n+pub fn new() {}\n pub fn kept() {}\n";

    /// <summary>Adds a file, on top of <see cref="Patch"/>.</summary>
    public const string SecondPatch = "--- a/src/more.rs\n+++ b/src/more.rs\n@@ -0,0 +1,2 @@\n+// CodeBrix change: a file of our own.\n+pub fn more() {}\n";

    private readonly TempFolder _folder = new();

    public PatchedCrateFixture(IDictionary<string, string> files = null)
    {
        Layout = new RepositoryLayout(_folder.Path);
        _folder.Write("CodeBrix.WebPlatform.slnx", "<Solution />");
        _folder.Write("tools/licensing/license-allowlist.json", "{}");
        var archive = CrateArchives.Write(Path.Combine(_folder.Path, Records), "gizmo", "1.2.3", files ?? DefaultFiles());
        _folder.Write(Rust + "platform-crates/Cargo.lock", Lock("1.2.3", CrateArchives.Checksum(archive)));
        _folder.Write(Records + "UPGRADE-README.txt", "How to move it.\n");
        _folder.Write(Records + "LICENSE-APACHE", ApacheText);
        _folder.Write(Rust + "vendor/other-1.0.0/src/lib.rs", "pub fn other() {}\n");
        Notes();
        RootNotices("web-sys");
    }

    /// <summary>What the gate recognises the Apache-2.0 text by.</summary>
    public static string ApacheText => "Apache License\nVersion 2.0, January 2004\n\n4. Redistribution. You may ...\n";

    public RepositoryLayout Layout { get; }

    public static Dictionary<string, string> DefaultFiles() => new()
    {
        [".gitignore"] = "target\n",
        ["Cargo.toml"] = "[package]\nname = \"gizmo\"\nversion = \"1.2.3\"\nlicense = \"MIT OR Apache-2.0\"\n",
        ["README.md"] = "# gizmo\n",
        ["src/lib.rs"] = "#![no_std]\npub fn old() {}\npub fn kept() {}\n",
    };

    public static string Lock(string version, string checksum)
        => $"version = 4\n\n[[package]]\nname = \"gizmo\"\nversion = \"{version}\"\nsource = \"registry+https://github.com/rust-lang/crates.io-index\"\nchecksum = \"{checksum}\"\n";

    public void Write(string relativePath, string contents) => _folder.Write(relativePath, contents);

    public string Read(string relativePath) => _folder.Read(relativePath);

    public bool Exists(string relativePath) => _folder.Exists(relativePath);

    public string FullPath(string relativePath) => Path.Combine(_folder.Path, relativePath);

    /// <summary>Puts patch files in, with notes and root notices that name them, numbered from 0001.</summary>
    public PatchedCrateFixture WithPatches(params string[] patches)
    {
        var names = new List<string>();
        foreach (var patch in patches)
        {
            names.Add($"{names.Count + 1:0000}-change.patch");
            _folder.Write(Records + names[^1], patch);
        }

        Notes(names.ToArray());
        RootNotices("gizmo", "web-sys");
        return this;
    }

    /// <summary>Makes the vendored crate, as the maintainer does.</summary>
    public PatchedCrateFixture Made()
    {
        new VendorCommand(Layout, null).PatchCrates();
        return this;
    }

    public void Notes(params string[] patches) => _folder.Write(Records + "PATCH-NOTES.txt", "The patches:\n" + string.Join("\n", patches) + "\n");

    public void RootNotices(params string[] modified)
        => _folder.Write("THIRD-PARTY-NOTICES.txt", "The platform's Rust crates\n\n  Where:    in the package\n" + string.Concat(Array.ConvertAll(modified, n => $"  {n}:  MODIFIED. What was changed.\n")));

    public void Dispose() => _folder.Dispose();
}
