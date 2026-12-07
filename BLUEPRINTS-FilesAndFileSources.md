# CodeBrix.WebPlatform Blueprints: Assets, files and file sources

These recipes cover the files an application is made of and the files its
backend hands out. On the frontend side: the stylesheet, the page icon and the
meta tags placed from the root component as dx assets, screenshots as hashed
image assets in frames that keep the layout still, and fonts preloaded - or
served once by the root application for every application of a site. On the
backend side: an assets library whose files are copied beside every project
that references it, an index of those files by name with a content type and a
strong entity tag, a record of how every generated media file was made, a
checked JSON data file turned into a compact binary answer, and pictures
rendered ahead of time for a browser without WebGPU.

The file-source recipes show the platform's declared sources beyond what the
samples use: a source of the backend's own with a last-change time for its
files, a source only signed-in users or a policy may read, one source served
your own way through the registry, the platform's serving switched off, and
compression of the JSON answers as well as the file answers. Reach for this
file when you add a file the page needs, when the backend should serve files
by name, or when you are deciding how a set of files is cached and who may
fetch it. Files the backend builds per request - CSV, zip, PDF and Excel - are
in BLUEPRINTS-BackendGeneratedDocuments.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Put the stylesheet, the icon and the meta tags on the page from the root component](#put-the-stylesheet-the-icon-and-the-meta-tags-on-the-page-from-the-root-component)
- [Show screenshots as hashed image assets that keep the layout still](#show-screenshots-as-hashed-image-assets-that-keep-the-layout-still)
- [Preload the fonts every page sets text in](#preload-the-fonts-every-page-sets-text-in)
- [Serve the fonts and the page icon once from the root application for all applications](#serve-the-fonts-and-the-page-icon-once-from-the-root-application-for-all-applications)
- [Keep the files the backend serves in an assets library copied beside it](#keep-the-files-the-backend-serves-in-an-assets-library-copied-beside-it)
- [Index the served files once, by lower-case file name, with a content type and a strong entity tag](#index-the-served-files-once-by-lower-case-file-name-with-a-content-type-and-a-strong-entity-tag)
- [Record how every generated media file was made, beside the files](#record-how-every-generated-media-file-was-made-beside-the-files)
- [Turn a checked JSON data file into a compact binary file served with an ETag](#turn-a-checked-json-data-file-into-a-compact-binary-file-served-with-an-etag)
- [Serve pre-rendered stills to a browser without WebGPU](#serve-pre-rendered-stills-to-a-browser-without-webgpu)
- [Write a file source of the backend's own and give its files a last-change time](#write-a-file-source-of-the-backends-own-and-give-its-files-a-last-change-time)
- [Restrict a file source to signed-in users or to a policy](#restrict-a-file-source-to-signed-in-users-or-to-a-policy)
- [Serve one declared source your own way through the registry](#serve-one-declared-source-your-own-way-through-the-registry)
- [Switch the platform's serving of file sources off](#switch-the-platforms-serving-of-file-sources-off)
- [Compress the JSON answers as well as the file answers](#compress-the-json-answers-as-well-as-the-file-answers)

## Related blueprints

- [BLUEPRINTS-BackendGeneratedDocuments.md](BLUEPRINTS-BackendGeneratedDocuments.md) - files built per request and downloaded by the page
- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - `[WireFile]` actions and the generated url, bytes and stream functions
- [BLUEPRINTS-StylingAndTheming.md](BLUEPRINTS-StylingAndTheming.md) - the packaged Tailwind stylesheet and the application's own typeface
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the host page, Dioxus.toml and where build output lives
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - the root and named applications that share fonts and an icon
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - compression, caching and what a built site carries
- [BLUEPRINTS-Testing-BuildProgramAndFrontend.md](BLUEPRINTS-Testing-BuildProgramAndFrontend.md) - testing an assets library against the real files
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Assets the frontend bundles

### Put the stylesheet, the icon and the meta tags on the page from the root component

**Also seen in.** the `src/main.rs` of every other frontend in `samples/`

**When you want this.** Any frontend: the generated Tailwind stylesheet and the
page's icon are dx assets, and the description and theme colour belong in the
head.

**The shape.** Each file is an `Asset` constant made with `asset!()`, which dx
copies into the built site (normally with a hash in its name) and turns into
its served address. The root component renders `document::Stylesheet`,
`document::Link` and `document::Meta` elements, which Dioxus places in the
document head.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
/// The stylesheet the platform generates with Tailwind (build output, in assets/generated/).
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// Served without a hash suffix, at the fixed path `/assets/favicon.svg` that `index.html` also
/// links, so the browser finds the icon before the app has started.
const FAVICON: Asset = asset!("/assets/favicon.svg", AssetOptions::builder().with_hash_suffix(false));
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/svg+xml", href: FAVICON }
        document::Meta { name: "description", content: "WorkSite: record the hours you work for clients and projects, and see where your time goes." }
        document::Meta { name: "theme-color", content: "#4f46e5" }
```

**Watch for.**
- The stylesheet is build output in `assets/generated/` (the FrontendBuilder
  writes it with the packaged Tailwind); the application names it, never
  edits it.
- The favicon is asked for WITHOUT a hash suffix because `index.html` also
  links it at the fixed address `/assets/favicon.svg`, so the browser finds the
  icon before the WebAssembly has started.
- Do not set the page title with `document::Title`: the shared crate's
  `browser::set_title` is the call that works under the platform's
  Content-Security-Policy (AGENT-README "THE PAGE TITLE"). WorkSite sets its
  title through a small page-title component (see "Give every page its own
  title through one small component" in BLUEPRINTS-BrowserInterop.md).

**See also.** "Serve the application's own typeface from a fixed-name asset
folder" in BLUEPRINTS-StylingAndTheming.md; "Write the host page and keep its
title in Dioxus.toml" in BLUEPRINTS-ProjectLayoutAndBuild.md.

### Show screenshots as hashed image assets that keep the layout still

**Also seen in.** `samples/WorkSite/frontend/src/pages/public/home.rs`, `samples/WorkSite/frontend/src/pages/public/tour.rs`

**When you want this.** Marketing pages show large images that should be
cached forever by the browser, load lazily below the fold, and not make the
page jump while they load.

**The shape.** Each image is an `asset!()` constant (dx gives it a hashed name,
so it can be cached aggressively). A frame component sets a fixed
`aspect-[1440/900]` box, `width`/`height` attributes, `loading` lazy (or eager
for the first image on the page) and `decoding="async"`. The asset is passed
to the component as a string with `.to_string()`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/common.rs
//! Pieces shared by the public pages: screenshot frames, section headings, feature cards.

use dioxus::prelude::*;

use crate::components::icons::{Icon, IconName};

pub const SHOT_DASHBOARD: Asset = asset!("/assets/screenshots/dashboard.png");
pub const SHOT_TIME: Asset = asset!("/assets/screenshots/time.png");
pub const SHOT_CLIENTS: Asset = asset!("/assets/screenshots/clients.png");
pub const SHOT_REPORTS: Asset = asset!("/assets/screenshots/reports.png");
pub const SHOT_MOBILE: Asset = asset!("/assets/screenshots/mobile.png");

/// A desktop screenshot (1440 x 900) in a simple browser window frame. The fixed aspect ratio
/// keeps the layout still while the image loads.
#[component]
pub fn BrowserShot(src: String, alt: String, #[props(default)] eager: bool) -> Element {
    rsx! {
        div { class: "overflow-hidden rounded-xl bg-white shadow-2xl ring-1 shadow-slate-900/10 ring-slate-900/10",
            div { class: "flex h-8 items-center gap-1.5 border-b border-slate-200 bg-slate-50 px-3", "aria-hidden": "true",
                span { class: "size-2.5 rounded-full bg-slate-300" }
                span { class: "size-2.5 rounded-full bg-slate-300" }
                span { class: "size-2.5 rounded-full bg-slate-300" }
                span { class: "ml-3 hidden h-4 w-48 rounded bg-slate-200/70 sm:block" }
            }
            div { class: "aspect-[1440/900] bg-slate-100",
                img {
                    src: "{src}",
                    alt: "{alt}",
                    width: 1440,
                    height: 900,
                    loading: if eager { "eager" } else { "lazy" },
                    decoding: "async",
                    class: "block h-full w-full object-cover object-top",
                }
            }
        }
    }
}

/// A phone screenshot (390 x 844) in a rounded device frame.
#[component]
pub fn PhoneShot(src: String, alt: String) -> Element {
    rsx! {
        div { class: "mx-auto w-full max-w-[260px] rounded-[2.25rem] bg-slate-900 p-2.5 shadow-2xl shadow-slate-900/20 ring-1 ring-slate-900/10",
            div { class: "aspect-[390/844] overflow-hidden rounded-[1.75rem] bg-slate-100",
                img {
                    src: "{src}",
                    alt: "{alt}",
                    width: 390,
                    height: 844,
                    loading: "lazy",
                    decoding: "async",
                    class: "block h-full w-full object-cover object-top",
                }
            }
        }
    }
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/home.rs
                div { class: "mx-auto mt-14 max-w-5xl sm:mt-16",
                    BrowserShot {
                        src: SHOT_DASHBOARD.to_string(),
                        alt: "The WorkSite dashboard: hours today, this week and this month, a bar chart of the last 14 days, top projects and recent entries.",
                        eager: true,
                    }
                }
```

**Watch for.** Write meaningful `alt` text: it is the only description a
screen-reader user gets of what the screenshot shows.

### Preload the fonts every page sets text in

**When you want this.** Every page's text is set in two faces whose
`@font-face` rules live in the stylesheet. Without a hint the browser
discovers them only after the stylesheet has been parsed and text needs them,
so text appears late or re-flows. Which fonts a page uses is the
application's own choice: it may supply any font whose licence lets it ship
it (AGENT-README.txt, FONTS); the platform's packages ship none.

**The shape.** The font folder is a folder asset without hashing (fixed
addresses). The root component adds one `document::Link { rel: "preload", as:
"font", crossorigin: "anonymous" }` per face every page uses, built from the
folder asset's address. In a several-application site the root application can
serve the fonts for all of them at its fixed `/assets/fonts/` address, so the
other applications' stylesheets point there and nothing is duplicated.

**Code.**

```rust
// Pattern
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// The fonts at the fixed address /assets/fonts/ (a folder asset keeps its files' names).
const FONTS: Asset = asset!("/assets/fonts", AssetOptions::folder());

#[component]
fn App() -> Element {
    use_hook(generated::configure_platform);
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        // Fonts are fetched in CORS mode, hence crossorigin.
        document::Link { rel: "preload", href: format!("{FONTS}/display/Display.ttf"), r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
        document::Link { rel: "preload", href: format!("{FONTS}/text/Text.ttf"), r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
        Router::<Route> {}
    }
}
```

**Watch for.**
- Preload only the faces every page (or the first screen) sets text in, not
  every weight in the theme.
- Font preloads are fetched in CORS mode, so the link carries
  `crossorigin: "anonymous"` even for the site's own address.
- Keep each family's licence file in the font folder beside its files.
- These are the PAGE's fonts (CSS `@font-face` in the theme). The fonts an
  animation draws with are separate: bytes registered in the Animation
  crate's `FontRegistry`.

**See also.** "Serve the application's own typeface from a fixed-name asset
folder" in BLUEPRINTS-StylingAndTheming.md for the folder and the
`@font-face` rules; "Serve the fonts and the page icon once from the root
application for all applications".

### Serve the fonts and the page icon once from the root application for all applications

**When you want this.** Several frontend applications use the same font files
and the same page icon. Bundling them into each application would make the
browser download the same files under different addresses.

**The shape.** The root application (the one with no name, served at `/`)
carries the font folder as a folder asset and the icon as an unhashed asset, so
both land at fixed addresses (`/assets/fonts/...`, `/assets/favicon.ico`). The
shared theme's `@font-face` rules point at those addresses, and every
application's `index.html` links the root's icon. The root component preloads
the faces every page sets text in. A build-program test checks that every font
address the theme names exists in the root application's folder.

**Code.**

```rust
// Pattern
// frontends/site/src/main.rs (the root application)
const TAILWIND_CSS: Asset = asset!("/assets/generated/tailwind.css");
/// The page icon, without a hash suffix, at the fixed path every application's index.html links.
const FAVICON: Asset = asset!("/assets/favicon.ico", AssetOptions::builder().with_hash_suffix(false));
/// The fonts of every application, at the fixed address /assets/fonts/ (a folder asset keeps its
/// files' names), each family's licence beside its files.
const FONTS: Asset = asset!("/assets/fonts", AssetOptions::folder());

#[component]
fn App() -> Element {
    use_hook(generated::configure_platform);
    rsx! {
        document::Stylesheet { href: TAILWIND_CSS }
        document::Link { rel: "icon", r#type: "image/x-icon", href: FAVICON }
        // The faces every page sets text in, asked for at once (fonts are fetched in CORS mode).
        document::Link { rel: "preload", href: format!("{FONTS}/exampletext/ExampleText.ttf"), r#as: "font", r#type: "font/ttf", crossorigin: "anonymous" }
        Router::<Route> {}
    }
}
```

```html
<!-- Pattern -->
<!-- frontends/park/index.html (a named application) -->
<!DOCTYPE html>
<html lang="en">
    <head>
        <title>{app_title}</title>
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta charset="UTF-8">
        <!-- The page icon is the root application's, served at "/assets/favicon.ico". -->
        <link rel="icon" type="image/x-icon" href="/assets/favicon.ico">
    </head>
    <body>
        <div id="main"></div>
    </body>
</html>
```

```csharp
// Pattern
[Fact]
public void Every_font_the_theme_names_is_in_the_root_application_font_folder()
{
    //Arrange
    var theme = File.ReadAllText(ApplicationFolder.Path("frontends", "shared", "theme.css"));
    var urls = Regex.Matches(theme, @"url\(""(/assets/fonts/[^""]+)""\)").Select(m => m.Groups[1].Value).ToList();

    //Act
    var missing = urls.Where(u => !File.Exists(ApplicationFolder.Path("frontends", "site", u.TrimStart('/')))).ToList();

    //Assert
    urls.Should().NotBeEmpty();
    missing.Should().BeEmpty();
}
```

**Watch for.**
- The named applications depend on the root application being deployed: built
  alone, a named application has no fonts and no icon.
- The fonts come from the same origin, so a Content-Security-Policy of
  `default-src 'self'` covers them.
- Keep a licence file beside each family's files in the font folder; a second
  test can check that every folder carries one.
- The families are the application's own choice (AGENT-README.txt, FONTS):
  any font whose licence lets the application ship it.
- The applications in this repository link each application's own icon below
  its name; this is the alternative when the icon is the same everywhere.

**See also.** "Preload the fonts every page sets text in";
BLUEPRINTS-SplittingIntoSeveralApplications.md for the root and the named
applications.

## Files the backend serves

### Keep the files the backend serves in an assets library copied beside it

**Also seen in.** `CodeBrix.WebPlatform.Audio/samples/AudioDemo/backend/AudioDemo.Assets/AudioDemo.Assets.csproj`; `CodeBrix.WebPlatform.WebGpu/samples/GraphicsDemo/backend/GraphicsDemo.Assets/` (the backend asset project of GraphicsDemo)

**When you want this.** The backend serves files of the application's own
(sounds, models, data) from disk, and you want them in one project that the
backend, a published backend and the tests all get without copying anything
by hand.

**The shape.** A plain class library whose project file marks its folder of
files `CopyToOutputDirectory` and `CopyToPublishDirectory`; every project that
references it (the backend, the test project) gets the files below
`Sounds/` in its own output folder, and a published backend carries them.
The library's code finds them beside its assembly.

**Code.**

```xml
<!-- From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Assets/SoundAndPicture.Assets.csproj -->
  <ItemGroup>
    <!--
      The sample's sound files (made for the sample with ffmpeg; Sounds/SOUND-FILES.txt says how), copied as they are
      into the output folder of every project that references this one (the backend, the tests) and into a published
      backend, below Sounds/. SoundLibrary finds them there, and the backend serves them as FILES from disk (a physical
      file answer, never a byte array built per request). Sounds/effects/ holds the short sounds the frontend loads
      whole, Sounds/tracks/ the Ogg/Vorbis file it streams.
    -->
    <None Include="Sounds\**\*" CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
  </ItemGroup>
```

```xml
<!-- From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/SoundAndPicture.Api.csproj -->
  <ItemGroup>
    <!-- The sample's sound files (SoundAndPicture.Assets): copied beside this backend, served from disk. -->
    <ProjectReference Include="..\SoundAndPicture.Assets\SoundAndPicture.Assets.csproj" />
  </ItemGroup>
```

**Watch for.**
- The backend serves them as files from disk (a physical-file answer), never
  as a byte array built per request.

**See also.** "Index the served files once, by lower-case file name, with a
content type and a strong entity tag".

### Index the served files once, by lower-case file name, with a content type and a strong entity tag

**When you want this.** Controllers must answer a file by name quickly and
safely: only files of known kinds from a known folder, any case of the name,
a content type, and an entity tag that changes with the content.

**The shape.** A `SoundFile` describes one file - name, full path, content
type, length and a strong entity tag (the quoted lower-case hex SHA-256 of its
bytes), computed once when it is made; the bytes stay on disk. A
`SoundLibrary` finds every file of a known extension in two sub-folders when
it is made, keys them by lower-case file name, and answers null for anything
else. It is registered once as a singleton and injected into the controllers.
Adding a sound is adding its file, with no code to change.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Assets/SoundFile.cs
    /// <summary>Describes a file on disk (its entity tag is computed from its bytes once, here).</summary>
    /// <param name="name">The file's name: its file name in lower case (for example "music.ogg").</param>
    /// <param name="path">The full path of the file.</param>
    /// <param name="contentType">The file's content type (for example "audio/ogg").</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public SoundFile(string name, string path, string contentType)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(contentType);
        Name = name;
        Path = path;
        ContentType = contentType;
        using FileStream stream = File.OpenRead(path);
        Length = stream.Length;
        ETag = "\"" + Convert.ToHexStringLower(SHA256.HashData(stream)) + "\"";
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Assets/SoundLibrary.cs
    /// <summary>Finds the files in the Sounds/ folder beside this assembly.</summary>
    /// <exception cref="DirectoryNotFoundException">The folder is missing.</exception>
    public SoundLibrary()
        : this(Path.Combine(AppContext.BaseDirectory, "Sounds"))
    {
    }

    /// <summary>Finds the files in a sounds folder (with effects/ and tracks/ below it).</summary>
    /// <param name="soundsFolder">The folder.</param>
    /// <exception cref="ArgumentNullException"><paramref name="soundsFolder"/> is null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder, or one of its two sub-folders, is missing.</exception>
    public SoundLibrary(string soundsFolder)
    {
        ArgumentNullException.ThrowIfNull(soundsFolder);
        effects = Find(Path.Combine(soundsFolder, EffectsFolderName));
        tracks = Find(Path.Combine(soundsFolder, TracksFolderName));
        EffectNames = SortedNames(effects);
        TrackNames = SortedNames(tracks);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Assets/SoundLibrary.cs
    /// <summary>The content type of a sound file by its extension; null for a file of another kind.</summary>
    /// <param name="path">The file's name or path.</param>
    /// <returns>The content type, or null.</returns>
    public static string ContentTypeOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".ogg" => OggContentType,
            ".flac" => FlacContentType,
            _ => null,
        };
    }

    private static SoundFile Get(Dictionary<string, SoundFile> files, string name)
    {
        if (name == null) return null;
        return files.TryGetValue(name.ToLowerInvariant(), out SoundFile file) ? file : null;
    }

    private static Dictionary<string, SoundFile> Find(string folder)
    {
        if (!Directory.Exists(folder))
        {
            throw new DirectoryNotFoundException("The sound folder '" + folder + "' is missing. The SoundAndPicture.Assets project copies Sounds/ into the output folder of every project that references it.");
        }

        Dictionary<string, SoundFile> files = new Dictionary<string, SoundFile>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(folder))
        {
            string contentType = ContentTypeOf(path);
            if (contentType == null) continue;
            string name = Path.GetFileName(path).ToLowerInvariant();
            files[name] = new SoundFile(name, path, contentType);
        }

        return files;
    }
```

Registered once in the backend:

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/Program.cs
        // The sound files (SoundAndPicture.Assets): found once beside the backend, served from disk for every request.
        builder.Services.AddSingleton<SoundLibrary>();
```

**Watch for.**
- Looking a name up in a dictionary of files found at start-up means a name
  such as `../tracks/music.ogg` or `SOUND-FILES.txt` simply is not there - no
  path is ever built from the request (the tests prove it).
- A missing folder throws with a message that says which project copies it.
- Every member is safe to call from several threads at once, as a singleton
  serving concurrent requests must be.
- An Ogg file is `audio/ogg`, not `application/octet-stream`.

**See also.** "Test an assets library against the real files copied beside
the tests" in BLUEPRINTS-Testing-BuildProgramAndFrontend.md.

### Record how every generated media file was made, beside the files

**When you want this.** The application ships media files it made itself, and
anyone must be able to see where they came from and make them again.

**The shape.** A text file in the media folder (and in the solution items)
lists every file with what it is, its format and length, and the exact
command that made it; the commands use options that make the output the same
bytes every time. The sample's sound files are made with ffmpeg's expression
generator (no recording, nothing downloaded), so they are the sample's own
work under the repository's licence and need no notice. A new sound is a new
file and its lines in this file.

**Code.**

From `CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Assets/Sounds/SOUND-FILES.txt`:

```text
effects/ - short sounds, mono, 48 kHz, FLAC, loaded whole by the frontend:
  hit.flac     the ball hitting the floor: a falling sine with a fast attack (0.3 s)
  chime.flac   a shape appearing on the beat grid: a bell-like tone with harmonics (1.2 s)
  tick.flac    a short 1.5 kHz click (40 ms), the self-test's cue sound
  hum.flac     the moving sound source: five harmonics of 110 Hz with a slow swell, exactly 2 s
               (whole periods of every part), so that it loops without a seam; mono, as a
               positioned sound should be
```

**Watch for.**
- Effects are FLAC (lossless, exactly as long as made); the long track is
  Ogg/Vorbis, streamed. A positioned sound should be mono.
- A looping sound must hold whole periods of every frequency in it to loop
  without a seam; the tests check that from the file's header.

**See also.** "Assert media properties from a file's header in a unit test"
in BLUEPRINTS-Testing-BuildProgramAndFrontend.md.

### Turn a checked JSON data file into a compact binary file served with an ETag

**When you want this.** A generator writes data as readable JSON - a path of
thousands of samples, say - but the browser needs it as numbers in a buffer.
Converting once on the backend keeps the committed file readable, keeps
parsing code out of the WebAssembly, and makes the download a fraction of the
JSON. Checking the JSON on the way catches a generator bug before a browser
sees it.

**The shape.** A `Parse` that reads the JSON with `JsonDocument`, checks its
format name and version, the field list and every sample, and throws
`InvalidDataException` with a message saying what is wrong; a `ToBytes` that
writes a fixed little-endian layout (a magic, a version, a header, then a
fixed record per sample); a library that finds the files by name and keeps, per
name, the parsed value, its bytes and a strong ETag, made once on first use.
A `[WireFile]` action answers the bytes as `application/octet-stream`.

**Code.**

```csharp
// Pattern
/// <summary>
/// THE BINARY FORM (little-endian): "PTH1"; u16 major version; u16 minor version; u32 flags
/// (bit 0: closed); u32 sample count; f32 length; f32 spacing; then per sample nine f32 -
/// position, tangent and up. 24 bytes of header, 36 a sample.
/// </summary>
public byte[] ToBytes()
{
    byte[] bytes = new byte[HeaderBytes + SampleBytes * Samples.Count];
    Span<byte> span = bytes;
    span[0] = (byte)'P';
    span[1] = (byte)'T';
    span[2] = (byte)'H';
    span[3] = (byte)'1';
    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(4), MajorVersion);
    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(6), 0);
    BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(8), Closed ? 1u : 0u);
    BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(12), (uint)Samples.Count);
    BinaryPrimitives.WriteSingleLittleEndian(span.Slice(16), Length);
    BinaryPrimitives.WriteSingleLittleEndian(span.Slice(20), Spacing);
    int offset = HeaderBytes;
    foreach (PathSample sample in Samples)
    {
        foreach (float value in new[] { sample.Position.X, sample.Position.Y, sample.Position.Z, sample.Tangent.X, sample.Tangent.Y, sample.Tangent.Z, sample.Up.X, sample.Up.Y, sample.Up.Z })
        {
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset), value);
            offset += 4;
        }
    }

    return bytes;
}
```

```csharp
// Pattern
public (byte[] Bytes, string ETag) GetBytes(string name)
{
    if (name == null || !files.TryGetValue(name, out string file)) return (null, null);
    (MotionPath Path, byte[] Bytes, string ETag) entry = loaded.GetOrAdd(name, _ => new Lazy<(MotionPath, byte[], string)>(() =>
    {
        MotionPath path = MotionPath.Parse(library.ReadText(file));
        byte[] bytes = path.ToBytes();
        return (path, bytes, "\"" + Convert.ToHexStringLower(SHA256.HashData(bytes)) + "\"");
    })).Value;
    return (entry.Bytes, entry.ETag);
}
```

```csharp
// Pattern
[HttpGet("paths/{name}.bin")]
[WireFile]
public IActionResult Path(string name)
{
    (byte[] bytes, string etag) = library.Paths.GetBytes(name);
    if (bytes == null) return new ApiProblemResult(ApiProblems.NotFound("There is no path named '" + name + "'."));
    Response.Headers.CacheControl = "public, no-cache";
    return File(bytes, "application/octet-stream", null, new EntityTagHeaderValue(etag));
}
```

The generated client gives the action a `path_bytes(name)` function (and
`path_stream(name)`); the frontend reads the header and the records from the
`Vec<u8>`.

**Watch for.** Check each step of a spaced sequence against the previous sample
plus the spacing, not `index * spacing`: a spacing written to a few decimals
drifts on a long path although every step is exact. Write the layout in the
type's summary and test it byte by byte (magic, count, length, the last
sample's first and last value), because the reader on the other side is in
another language.

### Serve pre-rendered stills to a browser without WebGPU

**When you want this.** A page whose centre is a live 3D scene or animation is
empty in a browser without WebGPU. Pictures of the same scene, rendered ahead of
time, let that visitor still see it - as a carousel with captions and
alternative text - and cost a browser with WebGPU nothing.

**The shape.** The pictures live in the assets library under `Stills/<id>/`,
with a `stills.json` per id that names each file with its caption, alternative
text and size, and carries a format name and version. A `StillLibrary` reads
every list once, refusing a list of another format or one that names a file
that is not embedded. Two actions serve them: the list as JSON (empty for an
id with no stills) and each picture as a `[WireFile]` answer with a strong
ETag. The frontend asks for the list only when it has found no WebGPU adapter.

**Code.**

```json5
// Pattern
{
 "format": "example.stills",
 "version": 1,
 "id": "first-ride",
 "stills": [
  {"file": "01-morning.webp", "caption": "Morning", "alt": "The ride seen from the square in the morning.", "width": 1200, "height": 800}
 ]
}
```

```csharp
// Pattern
private Dictionary<string, IReadOnlyList<StillFile>> Read()
{
    Dictionary<string, IReadOnlyList<StillFile>> read = new Dictionary<string, IReadOnlyList<StillFile>>(StringComparer.Ordinal);
    foreach (string path in resources.Keys)
    {
        if (!path.EndsWith("/" + ListFile, StringComparison.Ordinal)) continue;
        string id = path.Substring(0, path.Length - ListFile.Length - 1);
        using JsonDocument document = JsonDocument.Parse(Bytes(path));
        JsonElement root = document.RootElement;
        if (root.GetProperty("format").GetString() != "example.stills" || root.GetProperty("version").GetInt32() != 1) throw new InvalidDataException("Stills/" + path + " is not an \"example.stills\" list of version 1.");
        List<StillFile> stills = new List<StillFile>();
        foreach (JsonElement still in root.GetProperty("stills").EnumerateArray())
        {
            string file = still.GetProperty("file").GetString();
            byte[] bytes = Bytes(id + "/" + file) ?? throw new InvalidDataException("Stills/" + path + " lists '" + file + "', which is not embedded.");
            stills.Add(new StillFile(file, still.GetProperty("caption").GetString(), still.GetProperty("alt").GetString(), still.GetProperty("width").GetInt32(), still.GetProperty("height").GetInt32(), bytes));
        }

        read[id] = stills;
    }

    return read;
}
```

```csharp
// Pattern
[ApiController]
[AllowAnonymous]
[Route("api/stills/{id}")]
public sealed class StillsController : ControllerBase
{
    private readonly SceneLibrary library;

    public StillsController(SceneLibrary library)
    {
        this.library = library;
    }

    /// <summary>A scene's stills, in order (empty for a scene that has none).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<Still>), StatusCodes.Status200OK)]
    public IActionResult List(string id)
    {
        List<Still> list = new List<Still>();
        foreach (StillFile still in library.Stills.Get(id) ?? new List<StillFile>()) list.Add(new Still { File = still.File, Caption = still.Caption, Alt = still.Alt, Width = still.Width, Height = still.Height });
        return Ok(list);
    }

    /// <summary>One still's picture.</summary>
    [HttpGet("{file}")]
    [WireFile]
    public IActionResult Picture(string id, string file)
    {
        StillFile still = library.Stills.Get(id, file);
        if (still == null) return new ApiProblemResult(ApiProblems.NotFound("The scene '" + id + "' has no still '" + file + "'."));
        Response.Headers.CacheControl = "public, no-cache";
        return File(still.Bytes, still.ContentType, null, new EntityTagHeaderValue(still.ETag));
    }
}
```

In the frontend the generated module has `list(id)` and `picture_bytes(id,
file)`; the width and height let the carousel reserve the picture's box before
the bytes arrive.

**Watch for.** Take the pictures with the same drawing code the page uses (see
"Render frames to PNG files natively with the crates the frontends draw with"
in BLUEPRINTS-DeveloperTools.md),
not from a browser, so they are repeatable and match what a WebGPU visitor
sees. WebP and JPEG are compressed already: they are not in the backend's
file-answer compression set and travel as they are.

## File sources

### Write a file source of the backend's own and give its files a last-change time

**Also seen in.** `CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/backend/BrixInvaders.Assets/BrixInvadersFileSource.cs`, `GameEngineDemo/backend/GameEngineDemo.Assets/GameEngineDemoFileSource.cs` (files on disk, each with its last write time) and `GoddessTempleDiscovery/backend/GoddessTempleDiscovery.Assets/GoddessTempleFileSource.cs` (embedded files, no last-change time), each declared in its sample's `WireDeclarations.cs`

**When you want this.** A set of files the backend holds (published rate cards,
templates) that the frontend fetches by name, with no controller of your own.

**The shape.** An abstract base keeps the files in memory and implements
`IFileSource`; each declared type is a small sealed subclass with a public
constructor without parameters that adds its files. `FileSourceFile` takes the
name, content type, length, a strong ETag (`ETagFromContent`) and an optional
`lastModified`, which the list answers as `lastModified` and the file answers
as `Last-Modified`.

**Code.**

```csharp
// Pattern
public abstract class InMemoryFileSource : IFileSource
{
    private readonly Dictionary<string, (FileSourceFile File, byte[] Bytes)> _files = new(StringComparer.Ordinal);
    private readonly List<FileSourceFile> _list = [];

    protected void AddText(string name, string contentType, string text, DateTimeOffset? lastModified = null)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var file = new FileSourceFile(name, contentType, bytes.Length, FileSourceFile.ETagFromContent(bytes), lastModified);
        _files.Add(name, (file, bytes));
        _list.Add(file);
    }

    /// <inheritdoc />
    public IReadOnlyList<FileSourceFile> ListFiles() => _list;

    /// <inheritdoc />
    public FileSourceFile FindFile(string name)
        => name != null && _files.TryGetValue(name, out var entry) ? entry.File : null;

    /// <inheritdoc />
    public ValueTask<Stream> OpenReadAsync(string name, CancellationToken cancellationToken)
        => new(name != null && _files.TryGetValue(name, out var entry)
            ? new MemoryStream(entry.Bytes, writable: false)
            : null);
}
```

```csharp
// Pattern
public sealed class RateCardsFileSource : InMemoryFileSource
{
    /// <summary>When the rate cards were last published.</summary>
    public static readonly DateTimeOffset Published = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Makes the files (once, at start-up).</summary>
    public RateCardsFileSource()
    {
        AddText("2026/standard.csv", "text/csv", "role,hourly\nlabourer,38.50\ncarpenter,52.00\nsite manager,74.25\n", Published);
        AddText("2026/overtime.csv", "text/csv", "role,hourly\nlabourer,57.75\ncarpenter,78.00\nsite manager,111.40\n", Published);
    }
}
```

The generator writes one module per source in `src/generated/file_sources.rs`,
named after the source (`rate-cards` is `rate_cards`), with `NAME`, `PATH`,
`url`, `list`, `bytes`, `stream`, `range` and `stream_from`; each takes the
file's name in the source (`rate_cards::bytes("2026/standard.csv")`).

**Watch for.** The declared type must be a class that is not abstract and not
generic: the abstract base is never named on a line. Everything is made in the
constructor and never changed, so every member is safe from several requests
at once. Names are compared exactly and may hold "/" segments.

**See also.** "Restrict a file source to signed-in users or to a policy";
AGENT-README.txt, CORE API REFERENCE: FILE SOURCES, and FILE SOURCES ("WHAT
THE TYPE MUST OFFER").

### Restrict a file source to signed-in users or to a policy

**When you want this.** Files only signed-in users may fetch (rate cards), or
only users a policy admits (payroll summaries for staff).

**The shape.** The one line on the backend assembly says who may call:
`FileSourceAccess.Authorize` alone means the default policy (any signed-in
user); `Policy = ..` names another; `Name = ..` overrides the name made from the
type's. Such a source counts as "needs sign-in": the backend then needs its
request marker and its `[WireSessionRefresh]` action (THE PLATFORM RULES,
SIGN-IN), and the generated functions renew an expired session. Answers carry
`Cache-Control: private, no-cache`.

**Code.**

```csharp
// Pattern
//The file sources: one line each, which is also the registration. The type's name gives the source's
//name (RateCardsFileSource is rate-cards) unless the line names it.
[assembly: WireFileSource(typeof(WorkSite.Api.FileSources.RateCardsFileSource), FileSourceAccess.Authorize)]
[assembly: WireFileSource(typeof(WorkSite.Api.FileSources.PayrollFileSource), FileSourceAccess.Authorize,
    Name = "payroll", Policy = WorkSite.Api.Auth.WorkSitePolicies.Staff)]
[assembly: WireFileSource(typeof(WorkSite.Api.FileSources.SitePhotosFileSource), FileSourceAccess.AllowAnonymous)]
```

```csharp
// Pattern
[Fact]
public async Task a_source_with_a_policy_answers_403_forbidden_to_a_user_it_does_not_admit()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await TestUsers.RegisterAsync(client);
    using var visitor = _factory.CreateApiClient();

    //Act
    var signedIn = await client.GetAsync("/api/file-sources/payroll/summary.txt");
    var anonymous = await visitor.GetAsync("/api/file-sources/payroll");

    //Assert
    await signedIn.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    await anonymous.ShouldBeEmptyUnauthorizedAsync();
}
```

**Watch for.** The policy must be registered (`AddAuthorization`) and the
pipeline must run `UseAuthentication()` and `UseAuthorization()` after
`UsePlatformBackend()`. The generated module looks the same for every access;
only its doc comment says "needs sign-in". Every file source of the
applications in this repository is open to everyone
(`FileSourceAccess.AllowAnonymous`).

**See also.** BLUEPRINTS-SecurityAndAuth.md for the request marker, the
session refresh action and policies.

### Serve one declared source your own way through the registry

**When you want this.** One source needs something the platform's serving does
not offer (a long cache lifetime for pictures that never change; the platform
serves sources with `no-cache` only).

**The shape.** `ExcludedFileSources.Add(name)` keeps the platform from serving
that source; the source is still made and offered through the
`FileSourceRegistry` service. A `[WireFile]` action of your own (outside
`/api/file-sources`) finds it by name and answers its files with the headers
it wants; the frontend calls that action's generated functions.

**Code.**

```csharp
// Pattern
        services.AddPlatformBackend(options =>
        {
            // ...
            //site-photos is served by SitePhotosController, with a longer cache lifetime.
            options.ExcludedFileSources.Add(SitePhotosFileSource.Name);
        });
```

```csharp
// Pattern
[ApiController]
[AllowAnonymous]
[Route("api/site-photos")]
public sealed class SitePhotosController : WorkSiteControllerBase
{
    private readonly IFileSource _photos;

    /// <summary>Creates the controller.</summary>
    /// <param name="sources">Every declared file source, made once by the platform.</param>
    public SitePhotosController(FileSourceRegistry sources)
    {
        _photos = sources.Find(SitePhotosFileSource.Name).Source;
    }

    [HttpGet("{name}")]
    [WireFile]
    public async Task<IActionResult> Photo(string name, CancellationToken cancellationToken)
    {
        var file = _photos.FindFile(name);
        var stream = file == null ? null : await _photos.OpenReadAsync(name, cancellationToken);
        if (stream == null)
        {
            return ItemNotFound();
        }

        Response.Headers.CacheControl = "public, max-age=86400";
        return File(stream, file.ContentType, file.LastModified, new EntityTagHeaderValue(file.ETag));
    }
}
```

What the generator writes for the action (in api.rs, module `site_photos`):

```rust
// Pattern
/// The address of `GET /api/site-photos/{name}` (open to everyone), a file for the browser to fetch.
pub fn photo_url(name: &str) -> String {
    format!("/api/site-photos/{}", encode(name))
}
```

**Watch for.** The generator cannot see run-time options, so `file_sources.rs`
still has a `site_photos` module for the excluded source; its calls answer 404
("There is no such API route."). Call the action's functions
(`api::site_photos::photo_url`) instead. Handing the file's ETag (and
Last-Modified) to `File(..)` gives the 304 answers for free. An
`ExcludedFileSources` entry that names no declared source makes
`UsePlatformBackend` throw while `ServeFileSources` is on (write the names in
lower case, exactly as the sources' addresses have them).

**See also.** "Switch the platform's serving of file sources off" for every
source at once.

### Switch the platform's serving of file sources off

**When you want this.** Every source is served some other way (by actions of
your own, or at the same addresses by endpoints mapped after
`UsePlatformBackend`), or a test host should not serve them.

**The shape.** `PlatformBackendOptions.ServeFileSources = false`: no source is
served, every source is still made and in the `FileSourceRegistry`. The options
are ordinary ASP.NET Core options, so a test factory can switch it off after
the application's own set-up.

**Code.**

```csharp
// Pattern
/// <summary>The standard factory with the platform's serving of file sources switched off.</summary>
public sealed class NoFileSourcesApiFactory : WorkSiteApiFactory
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.Configure<PlatformBackendOptions>(options => options.ServeFileSources = false));
    }
}
```

```csharp
// Pattern
[Fact]
public async Task no_source_is_served_but_every_source_is_still_made()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await TestUsers.RegisterAsync(client);

    //Act
    var response = await client.GetAsync("/api/file-sources/rate-cards/2026/standard.csv");
    var registry = _factory.Services.GetRequiredService<FileSourceRegistry>();

    //Assert
    await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    registry.Find("rate-cards").Source.FindFile("2026/standard.csv").Should().NotBeNull();
}
```

**Watch for.** In an application, set it in the `AddPlatformBackend(options =>
..)` call. The generated `file_sources` modules stay (the generator cannot see
the option) and answer 404 unless something serves those addresses.

## Compression

### Compress the JSON answers as well as the file answers

**When you want this.** Large JSON answers (long lists, reports) over a slow
link, in an application whose JSON holds no secret next to text someone else
controls (read THE RISK in COMPRESSION first).

**The shape.** `CompressResponses = ResponseCompression.FileAnswersAndJson`:
the `[WireFile]` answers (by `CompressedFileTypes`), the JSON answers of every
action and the problem bodies are compressed as they are sent, when the browser
asks for Brotli or gzip. Never compressed: hub endpoints, a CanSeek action's
answers, a file source's range and HEAD answers. The frontend needs nothing:
the browser decodes.

**Code.**

```csharp
// Pattern
        services.AddPlatformBackend(options =>
        {
            //The JSON answers and the [WireFile] answers are compressed as they are sent. Every JSON
            //answer here holds only the signed-in user's own data (see THE RISK in the
            //platform's documentation before doing the same).
            options.CompressResponses = ResponseCompression.FileAnswersAndJson;
            // ...
        });
```

```csharp
// Pattern
[Fact]
public async Task a_whole_file_of_a_source_is_compressed_with_a_weak_etag_but_a_part_never_is()
{
    //Arrange
    using var client = _factory.CreateApiClient();
    await TestUsers.RegisterAsync(client);
    var part = Get("/api/file-sources/rate-cards/2026/standard.csv", "br");
    part.Headers.Range = new RangeHeaderValue(0, 9);

    //Act
    var whole = await client.SendAsync(Get("/api/file-sources/rate-cards/2026/standard.csv", "br"));
    var partial = await client.SendAsync(part);

    //Assert
    whole.Content.Headers.ContentEncoding.Should().Equal("br");
    whole.Headers.ETag.IsWeak.Should().BeTrue();
    partial.StatusCode.Should().Be(HttpStatusCode.PartialContent);
    partial.Content.Headers.ContentEncoding.Should().BeEmpty();
    partial.Headers.ETag.IsWeak.Should().BeFalse();
    (await partial.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("role,hourl");
}
```

**Watch for.** Do not add `AddResponseCompression` / `UseResponseCompression`
of your own as well. A compressed whole file carries a weak ETag, so a later
`If-Range` never matches it and gets the whole file rather than a part of
other bytes. A test client must ask (`Accept-Encoding`) to see compression;
`ByteStream::total_size()` is `None` for a compressed `_stream` answer.

No sample uses `FileAnswersAndJson`. The GameEngine repository's samples
switch on `FileAnswers` alone for their public game files (for example
`CodeBrix.WebPlatform.GameEngine/samples/BrixInvaders/backend/BrixInvaders.Api/Program.cs`,
whose comment explains why that is safe there); WorkSite keeps the default,
`None`.

**See also.** BLUEPRINTS-DeploymentAndSize.md for compression in front of a
built site.
