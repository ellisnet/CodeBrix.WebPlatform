# CodeBrix.WebPlatform Blueprints: Developer tools beside an application

These recipes cover the developer tools that sit beside a CodeBrix.WebPlatform
application without becoming part of it: a `tools/` folder outside the
solution whose generators are deterministic and can prove that what is
committed is what they make, a small console program that runs the backend's
own code and writes its answers to files so a native tool sees exactly the
bytes the browser is sent, and a native program that compiles the frontend's
own drawing modules and draws frames with the same crates the pages draw
with, reading the pixels back for stills and review pictures.

Reach for this file when pictures, models or other assets should be
reproducible from source, when you want stills that match what a page draws,
or when a tool needs the backend's answers with no server running. None of
these tools takes part in the application's build or its offline frontend
build. Blocks introduced by `// Pattern` show a technique no application in
this repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Keep the tools that make and check assets beside the application, deterministic and checkable](#keep-the-tools-that-make-and-check-assets-beside-the-application-deterministic-and-checkable)
- [Write the backend's answers to files with the backend's own code for a native tool](#write-the-backends-answers-to-files-with-the-backends-own-code-for-a-native-tool)
- [Compile a frontend's drawing modules natively with #[path] includes and stand-ins](#compile-a-frontends-drawing-modules-natively-with-path-includes-and-stand-ins)
- [Render frames to PNG files natively with the crates the frontends draw with](#render-frames-to-png-files-natively-with-the-crates-the-frontends-draw-with)

## Related blueprints

- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the solution and folder layout the tools sit beside, and the materialized crates
- [BLUEPRINTS-AnimationPlayersAndFilms.md](BLUEPRINTS-AnimationPlayersAndFilms.md) - scene code kept browser-free so these tools can compile it
- [BLUEPRINTS-Building3DApplications.md](BLUEPRINTS-Building3DApplications.md) - the models and scenes these tools generate, check and draw
- [BLUEPRINTS-CodeSplittingAndLazyLoading.md](BLUEPRINTS-CodeSplittingAndLazyLoading.md) - the catalogue of still pictures these tools render for browsers without WebGPU
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - developer tools no sample of this repository includes yet

---

## Where the tools live

### Keep the tools that make and check assets beside the application, deterministic and checkable

**When you want this.** Every model, font file, icon and picture the
application serves should be reproducible from source, and a re-run should
prove that what is committed is what the tools make. The tools must not become
part of the application or its build.

**The shape.** A `tools/` folder beside `backend/`, `frontends/` and `build/`,
not referenced by the solution. One entry per tool in `tools/README.txt`:
what it makes or checks and its command. Generators use fixed seeds and write
through deterministic code paths (insertion-ordered JSON, LF line endings, no
timestamps, rounded numbers), so `--check` can rebuild into a temporary folder
and compare byte for byte with what is committed. Checkers are small console
programs (a strict glTF loader over a folder, for use while writing a
generator; the tests make the same check for good).

**Code.**

```text
tools/
  README.txt          one entry per tool: what it makes or checks, and its command
  generate-models/    the 3D models: generate <name> | --check | --list
  check-models/       every .gltf below a folder, loaded in strict mode
  fonts/              the downloaded originals (each with its licence) and the step
                      that writes the served font files; --check
  icons/              the page icon, drawn from the same geometry data as the mark
  render-stills/      the native renderer: stills and review pictures
  timing/             frame times and page checks in a real browser
```

A generator's `--check` compares two folders - what is committed and what it
has just made in a temporary folder - and reports readable lines, an empty
list meaning identical: every relative path present in the regenerated tree
but missing from the committed one ("missing from" the committed folder),
every path committed but not produced by the generator, and every path in
both whose bytes differ (with both lengths, so a reader sees whether the
change is small). The paths are compared sorted, so the report is the same
on every run, and any line at all makes the check fail.

A checker walks the folders it is given in a fixed order and loads every model
in the loader's strict mode, one line per file:

```csharp
// Pattern
int failed = 0, count = 0;
foreach (string root in args)
{
    foreach (string file in Directory.GetFiles(root, "*.gltf", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
    {
        count++;
        try
        {
            // LoadStrict: the glTF loader the tool uses, in its strict validation mode; it
            // throws on the first problem and otherwise returns a one-line summary.
            string summary = LoadStrict(file);
            Console.WriteLine($"STRICT OK   {Path.GetFileName(file)}: {summary}");
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine($"STRICT FAIL {file}: {ex.GetType().Name}: {ex.Message}");
        }
    }
}

Console.WriteLine($"{count - failed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
```

**Watch for.** A generator's output folder layout is a contract with the
backend: if the model library finds models by file name, the generator run
should fail when two folders hold the same name or a model sits at the wrong
depth. Tools read shared asset folders and never change them. A tool that
needs more than the .NET SDK and Rust (another language and its packages, a
browser) says so in its README entry; the application must still build and run
without it.

**See also.** "Render frames to PNG files natively with the crates the
frontends draw with" (the render-stills entry); "Write the backend's answers to
files with the backend's own code for a native tool".

## Feeding a native tool what the browser is sent

### Write the backend's answers to files with the backend's own code for a native tool

**When you want this.** A native tool (a renderer, a checker) needs exactly what
the browser is sent - a scene description, a binary data file - but has no
backend to call. Running the backend's own code in a small console program and
writing its answers to a folder gives the tool the same bytes with no server.

**The shape.** A console project outside the solution references the assets
library and the API project (where the catalogue lives). It builds every
description with the same call the controller makes, serializes it with the
options ASP.NET's controllers write with - the web defaults and the relaxed
encoder - so each file is byte for byte the action's answer, writes the binary
files the descriptions name, and deletes any file of its folder this run did
not write, so nothing stale stays.

**Code.**

```csharp
// Pattern
public static class Program
{
    /// <summary>The JSON the backend's controllers write, so a file here is what the action answers.</summary>
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static int Main(string[] args)
    {
        string folder = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "scenes"));
        string pathsFolder = Path.Combine(folder, "paths");
        Directory.CreateDirectory(pathsFolder);
        SceneLibrary library = new SceneLibrary();
        HashSet<string> written = new HashSet<string>(StringComparer.Ordinal);
        int failed = 0;
        foreach (SceneSummary summary in SceneIndex.All)
        {
            SceneDescription description = SceneIndex.Describe(library, summary.Id);
            string file = Path.Combine(folder, summary.Id + ".json");
            File.WriteAllBytes(file, JsonSerializer.SerializeToUtf8Bytes(description, Json));
            written.Add(file);
            foreach (ScenePath path in description.Paths)
            {
                string pathFile = Path.Combine(pathsFolder, path.Name + ".path");
                if (!written.Add(pathFile)) continue;
                (byte[] bytes, string _) = library.Paths.GetBytes(path.Name);
                if (bytes == null) { failed++; continue; }
                File.WriteAllBytes(pathFile, bytes);
            }
        }

        // Nothing stale: the folder's own files this run did not write go.
        foreach (string stale in Directory.EnumerateFiles(folder, "*.json").Concat(Directory.EnumerateFiles(pathsFolder, "*.path")).Where(f => !written.Contains(f)).ToList())
        {
            File.Delete(stale);
        }

        return failed == 0 ? 0 : 1;
    }
}
```

**Watch for.** Compare one written file with what a running backend answers
once, when you set the tool up: a different serializer setting (escaping,
naming) is the usual difference. Run the step again whenever a recipe, a
manifest or a model changes; keep its output folder ignored by git.

**See also.** "Compile a frontend's drawing modules natively with #[path]
includes and stand-ins" (the tool that reads these files).

## Drawing natively with the frontends' own code

### Compile a frontend's drawing modules natively with #[path] includes and stand-ins

**Also seen in.** CodeBrix.WebPlatform.WebGpu/AGENT-README.txt, DRAWING WITHOUT A CANVAS (REUSING A CANVAS LAYER'S CODE)

**When you want this.** The native renderer should draw a frame with the
frontend's own scene code - not a copy that drifts. If the drawing core has no
browser code, a library crate in the tool's workspace can compile the very same
files natively.

**The shape.** Keep the frontend's drawing in a browser-free core (a renderer
that takes an encoder, a view, the time and the size) with a thin canvas layer
over it. The tool's library crate rebuilds the module tree the core expects -
`crate::engine::...`, `crate::generated::models`, `crate::shared` - around the
frontend's files with `#[path]` attributes, read-only. The browser-only modules
(the canvas layer, controls, fetching) are left out; in their place the crate
reads the same files from the folders the backend serves them from. Where a
file names something from a browser-only crate, a small stand-in module takes
its place under the same path.

**Code.**

```rust
// Pattern
//! The frontend's scene engine as far as a scene is drawn, compiled natively from the
//! frontend's own files (read-only #[path] includes).

// The generated contract file names the platform crate (`codebrix_webplatform::dates::Date`);
// here that name is this crate, whose `dates` module stands in for the platform's.
extern crate self as codebrix_webplatform;

// The frontend names its shared path crate `crate::shared`.
pub use example_shared as shared;

pub mod dates;
pub mod disk;
pub mod engine;
pub mod generated;
```

```rust
// Pattern
//! engine.rs: the frontend's own drawing modules, unchanged. The browser-bound
//! modules (layer, controls, load, cache) are not part of it.

#[path = "../../frontend/src/engine/renderer.rs"]
pub mod renderer;
#[path = "../../frontend/src/engine/lights.rs"]
pub mod lights;
#[path = "../../frontend/src/engine/meshes.rs"]
pub mod meshes;
```

```rust
// Pattern
//! generated.rs: the frontend's generated contract types, as the build wrote them.

#[path = "../../frontend/src/generated/models.rs"]
pub mod models;
```

```rust
// Pattern
//! dates.rs: a stand-in for the platform crate's calendar date, the one name the
//! generated file takes from it. It reads and writes the same JSON ("YYYY-MM-DD").

use serde::{Deserialize, Serialize};

#[derive(Clone, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Serialize, Deserialize)]
#[serde(transparent)]
pub struct Date(pub String);
```

For drawing code that fetches its own files through one small "host" module
(fetch these files, write a console line), the stand-in host reads the same
files from disk synchronously and keeps the console lines for the tool's log:

```rust
// Pattern
use std::cell::RefCell;
use std::path::PathBuf;

thread_local! {
    static FOLDER: RefCell<Option<PathBuf>> = const { RefCell::new(None) };
    static LINES: RefCell<Vec<String>> = const { RefCell::new(Vec::new()) };
}

/// Where this thread's drawings read their files: the folder the backend serves them from.
pub fn serve_from(folder: PathBuf) {
    FOLDER.with(|f| *f.borrow_mut() = Some(folder));
}

/// A line on the "console": kept for the caller to report.
pub fn log(line: &str) {
    LINES.with(|l| l.borrow_mut().push(line.to_string()));
}

/// Reads `files` of `item` from `<folder>/<item>/` in order and gives each to `arrived` at once.
pub fn fetch_files(item: &'static str, files: &'static [&'static str], arrived: fn(&str, Vec<u8>)) {
    let Some(folder) = FOLDER.with(|f| f.borrow().clone()) else { return };
    for &file in files {
        if let Ok(bytes) = std::fs::read(folder.join(item).join(file)) {
            arrived(file, bytes);
        }
    }
}
```

**Watch for.** The design rule is on the frontend side: a module the tool
includes must reach the browser only through the one host module and name
fonts and files only through plain constant modules, or it will not compile
natively. The generated contract types come from the frontend's `src/generated`
folder, so the tool builds only after the frontends were generated once. Drive
time-dependent state (particles, eased cameras) from zero in fixed steps up to
each picture's time, so a picture is what a page that had run from the start
would show.

**See also.** "Route a film's browser calls through one host module so it also
compiles natively" in BLUEPRINTS-Testing-FrontendNativeAndInPage.md (the
frontend side of the rule); "Render frames to PNG files natively with the
crates the frontends draw with"; "Write the backend's answers to files with
the backend's own code for a native tool".

### Render frames to PNG files natively with the crates the frontends draw with

**Also seen in.** CodeBrix.WebPlatform.WebGpu/AGENT-README.txt, DRAWING WITHOUT A CANVAS (the API side)

**When you want this.** Stills for browsers without WebGPU, pictures for review,
pictures that must be the same on every run: taking them from a browser makes
them depend on its window, timing and GPU lock. A native program that draws
with the very crates the frontends use, on a GPU that drives no display, gives
repeatable pictures of exactly what a page draws.

**The shape.** A Rust program outside the frontends and outside the
application's build. Once it has a wgpu instance, an adapter and a device of
its own, it wraps them with `GpuContext::from_parts` (and
`GraphicsContext::wrap_gpu_context` for the graphics crate), so the library
crates draw on that device as they do on a page's. A 2D drawing is recorded
into a `VectorScene` and drawn by the animation crate's `OffscreenRenderer`
into a texture the program cleared; the texture is copied into a buffer with
rows padded to 256 bytes, mapped after `device.poll`, unpadded, and the tight
RGBA rows are written out as a picture file.

**Code.**

```rust
// Pattern
use codebrix_webgpu::GpuContext;
use codebrix_webgpu_animation::rendering::{OffscreenRenderer, RenderStats, VectorScene};
use codebrix_webgpu_graphics::GraphicsContext;

/// Wraps the device the program opened for the library crates.
pub fn wrap(instance: wgpu::Instance, adapter: wgpu::Adapter, device: wgpu::Device, queue: wgpu::Queue) -> GraphicsContext {
    let gpu = GpuContext::from_parts(instance, adapter, device, queue);
    GraphicsContext::wrap_gpu_context(&gpu)
}

/// The canvas view's format: linear premultiplied colour, sRGB-encoded on write.
pub const FORMAT: wgpu::TextureFormat = wgpu::TextureFormat::Rgba8UnormSrgb;

/// Draws a recorded scene into a new texture and reads it back as tight RGBA rows.
pub fn draw(renderer: &mut OffscreenRenderer, gpu: &GpuContext, scene: &VectorScene, width: u32, height: u32) -> Result<(Vec<u8>, RenderStats), String> {
    let device = gpu.device();
    let texture = device.create_texture(&wgpu::TextureDescriptor {
        label: Some("offscreen-still"),
        size: wgpu::Extent3d { width, height, depth_or_array_layers: 1 },
        mip_level_count: 1,
        sample_count: 1,
        dimension: wgpu::TextureDimension::D2,
        format: FORMAT,
        usage: wgpu::TextureUsages::RENDER_ATTACHMENT | wgpu::TextureUsages::COPY_SRC,
        view_formats: &[],
    });
    let view = texture.create_view(&wgpu::TextureViewDescriptor::default());
    let mut encoder = device.create_command_encoder(&wgpu::CommandEncoderDescriptor { label: Some("offscreen-still") });
    // The renderer only loads its target: clear it first, as a canvas host does.
    encoder.begin_render_pass(&wgpu::RenderPassDescriptor {
        label: Some("clear"),
        color_attachments: &[Some(wgpu::RenderPassColorAttachment { view: &view, depth_slice: None, resolve_target: None, ops: wgpu::Operations { load: wgpu::LoadOp::Clear(wgpu::Color::TRANSPARENT), store: wgpu::StoreOp::Store } })],
        depth_stencil_attachment: None,
        timestamp_writes: None,
        occlusion_query_set: None,
        multiview_mask: None,
    });
    let stats = renderer.render(gpu, &mut encoder, &view, width, height, scene);
    let buffer = record_copy(device, &mut encoder, &texture);
    gpu.queue().submit([encoder.finish()]);
    let pixels = read_buffer(device, &buffer, width, height)?;
    Ok((pixels, stats))
}
```

```rust
// Pattern
/// A buffer copy's rows are aligned to wgpu::COPY_BYTES_PER_ROW_ALIGNMENT (256).
pub fn padded_bytes_per_row(width: u32, bytes_per_pixel: u32) -> u32 {
    let align = wgpu::COPY_BYTES_PER_ROW_ALIGNMENT;
    (width * bytes_per_pixel).div_ceil(align) * align
}

/// Maps the buffer (natively that needs device.poll) and returns the rows without their padding.
pub fn read_buffer(device: &wgpu::Device, buffer: &wgpu::Buffer, width: u32, height: u32) -> Result<Vec<u8>, String> {
    let slice = buffer.slice(..);
    let (sender, receiver) = std::sync::mpsc::channel();
    slice.map_async(wgpu::MapMode::Read, move |result| {
        let _ = sender.send(result);
    });
    device.poll(wgpu::PollType::wait_indefinitely()).map_err(|e| format!("Waiting for the GPU failed: {e}"))?;
    receiver.recv().map_err(|_| "The readback was never answered.".to_string())?.map_err(|e| format!("The readback buffer could not be mapped: {e}"))?;
    let row = padded_bytes_per_row(width, 4) as usize;
    let tight = width as usize * 4;
    let pixels = {
        let mapped = slice.get_mapped_range().map_err(|e| format!("The readback buffer could not be read: {e}"))?;
        (0..height as usize).flat_map(|r| mapped[r * row..r * row + tight].to_vec()).collect()
    };
    buffer.unmap();
    Ok(pixels)
}
```

`record_copy` is `copy_texture_to_buffer` into a `COPY_DST | MAP_READ` buffer of
`padded_bytes_per_row(width, 4) * height` bytes with `bytes_per_row` set to the
padded row. A 3D scene is drawn the same way through the graphics crate (its
`HeadlessRenderTarget`, the model renderer's opaque, sky and blended passes, the
`ToneMapper` into an `Rgba8UnormSrgb` texture) and read back with the same two
functions.

**Watch for.** Read every view file and check every argument before touching a
GPU, and refuse a GPU that drives a display (or a software adapter) unless a
flag allows it: a long render on the display's GPU can stall the desktop. Keep
one `OffscreenRenderer` for the whole run - it holds its pipelines and uploaded
pictures. The tool is a developer tool, never part of the application or its
offline frontend build. Offer a `--check-determinism` switch that renders each
picture twice and compares the pixels.

**See also.** "Compile a frontend's drawing modules natively with #[path]
includes and stand-ins" (drawing the frontend's own scene code with these
functions); CodeBrix.WebPlatform.WebGpu AGENT-README.txt, DRAWING WITHOUT A
CANVAS.
