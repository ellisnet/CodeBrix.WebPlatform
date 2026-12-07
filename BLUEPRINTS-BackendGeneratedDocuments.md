# CodeBrix.WebPlatform Blueprints: Backend-generated documents

These recipes cover files the backend builds from one user's data on request
and the page downloads. They start with the backend project itself: the
document libraries it references and the application's own font files it
embeds. Then a CSV export, from the action to the button, and zip archives
made with the CodeBrix.Compression library - in memory with a known length, or
written straight into the response as they are made - with entry names that
open cleanly in any archive tool. The PDF recipes use the
CodeBrix.PdfDocuments library for a fixed layout drawn at exact coordinates,
with page footers added once the page count is known and text shortened to fit
its column, and the CodeBrix.PdfDocCreate library for a report whose length is
not known in advance, with styles, headers and footers and tables that
continue across pages; both are given the application's own embedded fonts so
a document looks the same on every server. The workbook recipes use the
FreePPlus library for typed cells and number formats, a styled and frozen head
row with filter buttons, column widths measured with the same embedded font,
and totals written as formulas Excel recalculates.

Reach for this file when a page needs a download that is more than JSON: a
spreadsheet the user will work on, a printable report, or several files in one
archive. The `[WireFile]` contract that every one of these actions uses, and
the generated functions the page calls, are in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md; keeping such a download out of
every cache is in BLUEPRINTS-SecurityAndAuth.md.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Add the document libraries and the application's own fonts to the backend project](#add-the-document-libraries-and-the-applications-own-fonts-to-the-backend-project)
- [Export the signed-in user's data as a CSV download](#export-the-signed-in-users-data-as-a-csv-download)
- [Build a zip archive in memory with the CodeBrix.Compression library](#build-a-zip-archive-in-memory-with-the-codebrixcompression-library)
- [Name zip entries as relative folder paths with UTF-8 names and a set time stamp](#name-zip-entries-as-relative-folder-paths-with-utf-8-names-and-a-set-time-stamp)
- [Stream a zip archive into the response as it is made](#stream-a-zip-archive-into-the-response-as-it-is-made)
- [Choose between the CodeBrix.PdfDocuments and CodeBrix.PdfDocCreate libraries](#choose-between-the-codebrixpdfdocuments-and-codebrixpdfdoccreate-libraries)
- [Give generated PDFs only the fonts the application embeds](#give-generated-pdfs-only-the-fonts-the-application-embeds)
- [Draw a ruled table PDF at exact coordinates with the CodeBrix.PdfDocuments library](#draw-a-ruled-table-pdf-at-exact-coordinates-with-the-codebrixpdfdocuments-library)
- [Add "Page n of m" footers once the page count is known](#add-page-n-of-m-footers-once-the-page-count-is-known)
- [Shorten text with an ellipsis to fit a fixed-width column](#shorten-text-with-an-ellipsis-to-fit-a-fixed-width-column)
- [Lay out a report with the CodeBrix.PdfDocCreate library: styles, page setup, header and footer](#lay-out-a-report-with-the-codebrixpdfdoccreate-library-styles-page-setup-header-and-footer)
- [Build tables that continue across pages with the CodeBrix.PdfDocCreate library](#build-tables-that-continue-across-pages-with-the-codebrixpdfdoccreate-library)
- [Build an Excel workbook with typed cells and number formats using the FreePPlus library](#build-an-excel-workbook-with-typed-cells-and-number-formats-using-the-freepplus-library)
- [Style a sheet's head row, freeze it and add filter buttons](#style-a-sheets-head-row-freeze-it-and-add-filter-buttons)
- [Set column widths, and auto-fit text columns measured with the embedded font](#set-column-widths-and-auto-fit-text-columns-measured-with-the-embedded-font)
- [Total a sheet with formulas Excel recalculates](#total-a-sheet-with-formulas-excel-recalculates)

## Related blueprints

- [BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md](BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md) - `[WireFile]` actions, query values and the generated download functions
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - `Cache-Control: no-store` for one user's files and the session a download needs
- [BLUEPRINTS-FilesAndFileSources.md](BLUEPRINTS-FilesAndFileSources.md) - files served as they are, file sources and response compression
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the services that load the rows a document is built from
- [BLUEPRINTS-Testing-DocumentsCachesAndContent.md](BLUEPRINTS-Testing-DocumentsCachesAndContent.md) - reading generated archives, PDFs and workbooks back in tests
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## The libraries and fonts in the backend project

### Add the document libraries and the application's own fonts to the backend project

**When you want this.** Before writing the first builder of a document the
backend generates for download. The libraries are ordinary NuGet references
of the API project; the fonts the documents use travel inside the assembly,
so a PDF never depends on the fonts the server or its container image has
installed. No sample in this repository carries this project file; the block
below is an illustration with WorkSite's names.

**The shape.** One item group references CodeBrix.Compression (zip),
CodeBrix.PdfDocuments (drawing at coordinates), CodeBrix.PdfDocCreate (a
document model it lays out) and FreePPlus (Excel). PdfDocCreate brings
PdfDocuments with it and PdfDocuments brings Compression; naming all three
keeps the ones the code uses directly visible. Another item group embeds the
font faces under fixed resource names and copies the licence file to the
output beside the assembly. The typeface is the application's own choice:
here it is Roboto, the font the frontend sets its text in, with its licence
file `OFL.txt` beside the faces. Any font whose licence lets you ship it works
the same way.

**Code.**

```xml
<!-- Pattern -->
<ItemGroup>
  <!--
    The generated downloads: zip archives (CodeBrix.Compression), PDF drawn at exact
    coordinates (CodeBrix.PdfDocuments), PDF laid out from a document model
    (CodeBrix.PdfDocCreate, which renders through CodeBrix.PdfDocuments) and Excel
    workbooks (FreePPlus).
  -->
  <PackageReference Include="(the CodeBrix.Compression package)" Version="..." />
  <PackageReference Include="(the CodeBrix.PdfDocuments package)" Version="..." />
  <PackageReference Include="(the CodeBrix.PdfDocCreate package)" Version="..." />
  <PackageReference Include="(the FreePPlus package)" Version="..." />
</ItemGroup>

<ItemGroup>
  <!--
    The typeface of the generated documents travels inside the assembly, so a PDF or a
    workbook never depends on what fonts the server (or its container image) has
    installed. The licence file goes with the fonts.
  -->
  <EmbeddedResource Include="Fonts\Roboto-Regular.ttf" LogicalName="WorkSite.Api.Fonts.Roboto-Regular.ttf" />
  <EmbeddedResource Include="Fonts\Roboto-Bold.ttf" LogicalName="WorkSite.Api.Fonts.Roboto-Bold.ttf" />
  <None Include="Fonts\OFL.txt" CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

The package identifiers and versions are replaced by library names above; the
application's own project file is the source of truth.

**Watch for.**
- The `LogicalName` fixes the resource name the code asks for
  (`WorkSite.Api.Fonts.Roboto-Regular.ttf`); without it the name is built from
  the root namespace and folder, and changes when the folder is renamed.
- Record the fonts and the libraries in the application's own notices file
  (see "Write the application's own notices file by hand" in
  BLUEPRINTS-DeploymentAndSize.md).

**See also.** BLUEPRINTS-BackendGeneratedDocuments.md, for the builders that
use these libraries and fonts.

## A download made of one user's data

### Export the signed-in user's data as a CSV download

**When you want this.** An export: the user's own data, filtered, built on the
backend as a file and saved by the browser under a sensible name. A CSV is the
simplest document a backend can generate; the zip, PDF and workbook recipes in
this file answer the same way.

**The shape.** A `[WireFile]` GET under `[Authorize]` with its filters as
query values (more than two, so a generated `ExportQuery` struct), answering
`Content(text, "text/csv; charset=utf-8")` with a `Content-Disposition`
header and `Cache-Control: no-store`. The page builds the address with
`export_url` and, because a link cannot renew an expired session, first makes
one generated call that can.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
    /// <summary>Every entry in a date range as a CSV download.</summary>
    /// <param name="from">The first work date, inclusive; the first of the current month when absent.</param>
    /// <param name="to">The last work date, inclusive; the end of the current month when absent.</param>
    /// <param name="clientId">Only this client's entries.</param>
    /// <param name="projectId">Only this project's entries.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 <c>text/csv</c> as an attachment, with <c>Cache-Control: no-store</c> (one user's records are never kept in
    /// a cache); 400 for invalid parameters.
    /// </returns>
    [HttpGet("export.csv")]
    [WireFile]
    public async Task<IActionResult> Export([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] Guid? clientId, [FromQuery] Guid? projectId, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        var (start, end) = Range(errors, from, to);
        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        var rows = await _reports.GetExportRowsAsync(CurrentUserId, start, end, clientId, projectId, cancellationToken);
        Response.Headers.ContentDisposition = $"attachment; filename=\"{CsvExport.FileName(start, end)}\"";
        Response.Headers.CacheControl = "no-store";
        return Content(CsvExport.Build(rows), "text/csv; charset=utf-8");
    }
```

What the generator writes for the action (generated code; more than two
query values become one `ExportQuery` struct):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/api.rs
    /// The query-string values of [`export`].
    #[derive(Clone, Debug, Default, PartialEq)]
    pub struct ExportQuery {
        pub from: Option<Date>,
        pub to: Option<Date>,
        pub client_id: Option<String>,
        pub project_id: Option<String>,
    }
    // ...
    /// The address of `GET /api/reports/export.csv` (needs sign-in), a file for the browser to fetch.
    pub fn export_url(query: &ExportQuery) -> String {
        let query_string = QueryString::new().push_opt("from", query.from).push_opt("to", query.to).push_opt("clientId", query.client_id.as_ref()).push_opt("projectId", query.project_id.as_ref()).build();
        format!("/api/reports/export.csv{}", query_string)
    }
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/api/ext.rs
    /// The same-origin link the browser follows to download the CSV (cookies go with it).
    pub fn export_href(&self) -> String {
        reports::export_url(&ExportQuery {
            from: Some(self.from),
            to: Some(self.to),
            client_id: self.client_id.clone(),
            project_id: self.project_id.clone(),
        })
    }
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/app/reports.rs
                        onclick: move |_| {
                            if downloading() {
                                return;
                            }
                            let href = href.clone();
                            downloading.set(true);
                            // A plain link cannot renew an expired session, so make sure the session is
                            // fresh first (the client refreshes on 401), then let the browser fetch the file.
                            spawn(async move {
                                let fresh = api::auth::me().await;
                                downloading.set(false);
                                match fresh {
                                    Ok(_) => browser::navigate(&href),
                                    Err(ApiError::Unauthorized) => {}
                                    Err(err) => toast::error(err.message()),
                                }
                            });
                        },
```

**Watch for.**
- `Cache-Control: no-store` keeps one user's records out of every cache on
  the way; the action sets it before the body starts.
- With the Backend library's `CompressResponses = FileAnswers`, `[WireFile]`
  answers are compressed as they are sent; WorkSite leaves it off. Read THE
  RISK in the AGENT-README's COMPRESSION section before compressing an answer
  that holds one user's data together with text from the request.

**See also.** "Declare a CSV export as a [WireFile] action" in
BLUEPRINTS-EndpointKinds-RequestsAndAnswers.md for the `[WireFile]` contract
and the three generated functions; "Download a file from the backend after
making sure the session is fresh" in BLUEPRINTS-BackendContractAndClient.md
for the whole button; "Keep one user's generated file out of every cache" in
BLUEPRINTS-SecurityAndAuth.md; "Compress the JSON answers as well as the file
answers" in BLUEPRINTS-FilesAndFileSources.md.

## Zip archives

### Build a zip archive in memory with the CodeBrix.Compression library

**When you want this.** Several files belong in one download - here the CSV
export and a plain-text summary - and the archive is small enough to hold in
memory, so the answer can carry a `Content-Length` and the action can return
an ordinary `File(...)` result.

**The shape.** A `ZipOutputStream` over a `MemoryStream`. `IsStreamOwner =
false` keeps the memory stream open when the zip stream is disposed, so its
bytes can be read afterwards. Each entry is `PutNextEntry`, the bytes,
`CloseEntry`; `Finish` writes the central directory. The zip's first entry is
the same text the CSV export answers (`CsvExport.Build`).

**Code.**

```csharp
// Pattern
/// <summary>Builds the whole archive in memory.</summary>
/// <param name="summary">The report's totals.</param>
/// <param name="rows">The time entries.</param>
/// <param name="createdAt">The time stamp the entries carry.</param>
/// <returns>The archive's bytes.</returns>
public static byte[] Build(ReportSummary summary, IReadOnlyList<ExportRow> rows, DateTime createdAt)
{
    using var buffer = new MemoryStream();
    using (var zip = new ZipOutputStream(buffer))
    {
        zip.IsStreamOwner = false;
        zip.SetLevel(6);
        var names = EntryNames(summary.From, summary.To);
        Add(zip, names[0], CsvExport.Build(rows), createdAt);
        Add(zip, names[1], SummaryText(summary), createdAt);
        zip.Finish();
    }

    return buffer.ToArray();
}
```

```csharp
// Pattern
private static void Add(ZipOutputStream zip, string name, string text, DateTime createdAt)
{
    zip.PutNextEntry(new ZipEntry(name) { DateTime = createdAt });
    var bytes = Encoding.UTF8.GetBytes(text);
    zip.Write(bytes, 0, bytes.Length);
    zip.CloseEntry();
}
```

```csharp
// Pattern
var (summary, rows) = await LoadAsync(start, end, clientId, projectId, cancellationToken);
var bytes = ReportArchive.Build(summary, rows, DateTime.UtcNow);
PrivateDownload.NoStore(Response);
return File(bytes, ReportArchive.ContentType, ReportArchive.FileName(start, end));
```

**Watch for.**
- `Finish()` before the bytes are read (the CodeBrix.Compression library's
  AGENT-README: so the central directory is written); `CloseEntry()` after
  every entry.
- `SetLevel` takes 0 (store) to 9; the library's own advice is 5-6 for a
  balance, and 0 for content that is compressed already (a PDF or an .xlsx put
  into an archive).
- The media type is `application/zip`.
- `ZipFile.TestArchive(testData: true)` reads an archive back and checks every
  entry, which is what a unit test of the builder can assert.

**See also.** "Export the signed-in user's data as a CSV download" for the
first entry's text; "Keep one user's generated file out of every cache" in
BLUEPRINTS-SecurityAndAuth.md for the `PrivateDownload` helper.

### Name zip entries as relative folder paths with UTF-8 names and a set time stamp

**When you want this.** Every archive. The names are what the user sees when
the archive opens; a folder named after the range keeps several downloads apart
in one Downloads folder.

**The shape.** Entry names are relative, `/`-separated paths; a name ending in
a folder path puts the entry in that folder (no separate folder entry is
needed). A `new ZipEntry(name)` is marked as having a UTF-8 name, so names
outside ASCII survive. The entry's `DateTime` defaults to the moment the entry
object is made; setting it from one value makes all entries carry the same
time.

**Code.**

```csharp
// Pattern
/// <summary>The names of the entries, in archive order.</summary>
/// <param name="from">The first date of the report.</param>
/// <param name="to">The last date of the report.</param>
/// <returns>The entry names, "/"-separated and relative.</returns>
public static string[] EntryNames(DateOnly from, DateOnly to)
{
    var folder = $"worksite-report-{from:yyyy-MM-dd}-to-{to:yyyy-MM-dd}/";
    return [folder + CsvExport.FileName(from, to), folder + "summary.txt"];
}
```

```csharp
// Pattern
public static string SummaryText(ReportSummary summary)
{
    var text = new StringBuilder();
    text.Append("WorkSite time report").Append("\r\n");
    text.Append(CultureInfo.InvariantCulture, $"Period: {summary.From:yyyy-MM-dd} to {summary.To:yyyy-MM-dd}").Append("\r\n");
    text.Append(CultureInfo.InvariantCulture, $"Entries: {summary.EntryCount}").Append("\r\n");
    text.Append(CultureInfo.InvariantCulture, $"Total hours: {summary.TotalHours:0.00}").Append("\r\n");
    text.Append(CultureInfo.InvariantCulture, $"Billable hours: {summary.BillableHours:0.00}").Append("\r\n");
    text.Append(CultureInfo.InvariantCulture, $"Amount: {summary.TotalAmount:0.00}").Append("\r\n");
    foreach (var row in summary.Rows)
    {
        text.Append(CultureInfo.InvariantCulture, $"  {row.Label}: {row.Hours:0.00} h, {row.Amount:0.00}").Append("\r\n");
    }

    return text.ToString();
}
```

**Watch for.**
- The stream's default `NameTransform` (a `PathTransformer`) turns `\` into
  `/`, drops a path root and leading or trailing slashes, and joins doubled
  slashes; it does not remove `..`. Build names from your own values, never
  from user input as a path.
- The zip format stores the time without a time zone; the entries here carry
  `DateTime.UtcNow` from the action.
- Text inside the entries is UTF-8 (`Encoding.UTF8.GetBytes`); the CSV keeps its
  CRLF line ends.
- Read back, each entry's `IsUnicodeText` is true and its `DateTime` is the
  one value given.

### Stream a zip archive into the response as it is made

**When you want this.** The archive can be large, and holding it whole in
memory for each request is not wanted: the archive is written into the
response body entry by entry, and the browser starts receiving it at once.

**The shape.** The action loads its data, sets the headers (media type,
attachment, `no-store`) with the helper, then writes the archive into
`Response.Body` with the library's ASYNCHRONOUS calls only -
`PutNextEntryAsync`, `WriteAsync`, `CloseEntryAsync`, `FinishAsync` - and an
`await using` (the stream's `DisposeAsync`). ASP.NET Core refuses synchronous
writes to a response body. The action returns `EmptyResult`: the body is
already written.

**Code.**

```csharp
// Pattern
public static async Task WriteAsync(Stream output, ReportSummary summary, IReadOnlyList<ExportRow> rows,
    DateTime createdAt, CancellationToken cancellationToken)
{
    await using var zip = new ZipOutputStream(output);
    zip.IsStreamOwner = false;
    zip.SetLevel(6);
    var names = EntryNames(summary.From, summary.To);
    await AddAsync(zip, names[0], CsvExport.Build(rows), createdAt, cancellationToken);
    await AddAsync(zip, names[1], SummaryText(summary), createdAt, cancellationToken);
    await zip.FinishAsync(cancellationToken);
}
```

```csharp
// Pattern
private static async Task AddAsync(ZipOutputStream zip, string name, string text, DateTime createdAt,
    CancellationToken cancellationToken)
{
    await zip.PutNextEntryAsync(new ZipEntry(name) { DateTime = createdAt }, cancellationToken);
    var bytes = Encoding.UTF8.GetBytes(text);
    await zip.WriteAsync(bytes, cancellationToken);
    await zip.CloseEntryAsync(cancellationToken);
}
```

```csharp
// Pattern
[HttpGet("export-streamed.zip")]
[WireFile]
public async Task<IActionResult> StreamedZip([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
    [FromQuery] Guid? clientId, [FromQuery] Guid? projectId, CancellationToken cancellationToken)
{
    var errors = new ValidationErrors();
    var (start, end) = Range(errors, from, to);
    if (errors.HasErrors)
    {
        return Invalid(errors);
    }

    // Everything that can fail with an error answer happens before the first byte is sent.
    var (summary, rows) = await LoadAsync(start, end, clientId, projectId, cancellationToken);
    PrivateDownload.Attachment(Response, ReportArchive.ContentType, ReportArchive.FileName(start, end));
    await ReportArchive.WriteAsync(Response.Body, summary, rows, DateTime.UtcNow, cancellationToken);
    return new EmptyResult();
}
```

**Watch for.**
- `IsStreamOwner = false`, or disposing the zip stream disposes the response
  body.
- The answer has no `Content-Length` (the size is not known when the headers go
  out), so the browser shows no total for the download.
- On a stream that cannot seek the library cannot go back and patch each
  entry's header, so it writes the sizes after the data; the archive reads the
  same (the test compares it entry by entry with the in-memory one).
- Once the first byte is sent, a failure cannot become a problem body: load
  first, then set the headers, then write.
- A file the frontend reads IN PARTS (`[WireFile(CanSeek = true)]`) must be a
  file result over bytes, a file on disk or a seekable stream; a body written
  by the action gets no ranges (AGENT-README, FILES WHOSE PARTS MAY BE
  REQUESTED). This action is `[WireFile]` alone.
- To test the writer without a server, write into a stream that cannot seek
  and throws on synchronous writes, and compare the entries with the
  in-memory archive's.

**See also.** "Build a zip archive in memory with the CodeBrix.Compression
library" for the in-memory form and its `Content-Length`.

## PDF documents

### Choose between the CodeBrix.PdfDocuments and CodeBrix.PdfDocCreate libraries

**When you want this.** Before writing a PDF builder.

**The shape.** From the two libraries' AGENT-READMEs:

- The CodeBrix.PdfDocuments library is the low-level layer: a `PdfDocument`, an
  `XGraphics` per page, text, lines, images, charts and bar codes at exact
  coordinates. There is no automatic pagination or text flow: you decide every
  page break. It also opens, merges, encrypts and stamps existing PDFs and
  fills form fields. Pick it for a fixed layout (forms, labels, a timesheet of
  same-height rows), for work on existing PDFs, and for bar codes.
- The CodeBrix.PdfDocCreate library builds on it: a document model of sections,
  paragraphs, styles, tables, headers and footers, laid out and paginated for
  you, with fields for page numbers and bookmarks from headings. Pick it when
  the length is not known in advance (reports, invoices, letters). It draws no
  bar codes (the shape exists, nothing renders it) and draws nothing at exact
  coordinates.
- They combine: after `RenderDocument()`, `renderer.PdfDocument` is the
  PdfDocuments object, for security, extra annotations or merging.

**Code.**

The two builders' last steps side by side:

```csharp
// Pattern
using var output = new MemoryStream();
document.Save(output);
return output.ToArray();
```

```csharp
// Pattern
var renderer = new PdfDocumentRenderer(unicode: true) { Document = Compose(summary, rows, owner) };
renderer.RenderDocument();
using var output = new MemoryStream();
renderer.Save(output, closeStream: false);
return output.ToArray();
```

**Watch for.** Both use the same font resolution, so the one embedded-only
resolver serves both (see "Give generated PDFs only the fonts the
application embeds").

**See also.** "Draw a ruled table PDF at exact coordinates with the
CodeBrix.PdfDocuments library"; "Lay out a report with the
CodeBrix.PdfDocCreate library: styles, page setup, header and footer".

### Give generated PDFs only the fonts the application embeds

**When you want this.** Any PDF made on a server. A document should look the
same on a developer's desktop and in a slim container, so the application
supplies the fonts its documents use - its own choice, embedded in the
backend assembly - and a request for any other family fails at once, so a
misspelled or unplanned family name is caught by a test.

**The shape.** A static class owns the family name, reads the faces from the
embedded resources, and holds one `IFontResolver` that knows only that family:
`ResolveTypeface` maps (family, bold, italic) to a face name and throws for any
other family; `GetFont` returns the face's bytes. `Use()` assigns that one
instance to `GlobalFontSettings.FontResolver`. It is called at start-up, before
anything can create a PDF font, and again at the top of each builder so a
builder used outside the host (a unit test) has it too: assigning the same
instance again is ignored by the library, while assigning a different resolver
after a font has been used throws. The CodeBrix.PdfDocCreate library resolves
its fonts through the same setting.

**Code.**

```csharp
// Pattern
public static class ReportFonts
{
    /// <summary>The family name documents ask for.</summary>
    public const string Family = "Roboto";

    private const string RegularFace = "Roboto-Regular";
    private const string BoldFace = "Roboto-Bold";

    private static readonly Lazy<ImagingFonts.FontFamily> MeasuringFamily = new(LoadMeasuringFamily);

    /// <summary>The resolver every PDF of this application uses. Assigned once, by <see cref="Use"/>.</summary>
    public static IFontResolver Resolver { get; } = new EmbeddedOnlyResolver();

    /// <summary>
    /// Makes the embedded family the only one PDF documents can use. Call before the first
    /// document is built; calling again is harmless (the library ignores the same resolver
    /// being set twice).
    /// </summary>
    public static void Use() => GlobalFontSettings.FontResolver = Resolver;
    // ...
    public static byte[] ReadFace(string faceName)
    {
        var name = "WorkSite.Api.Fonts." + faceName + ".ttf";
        using var stream = typeof(ReportFonts).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The font resource '{name}' is not embedded in the assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
    // ...
    private sealed class EmbeddedOnlyResolver : IFontResolver
    {
        private readonly Dictionary<string, byte[]> _faces = new(StringComparer.Ordinal);

        public string DefaultFontName => Family;

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            if (!string.Equals(familyName, Family, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"A document asked for the font family '{familyName}'. Generated documents use only '{Family}', which the application embeds.");
            }

            // There is no italic face: the library slants the upright one.
            return new FontResolverInfo(isBold ? BoldFace : RegularFace, mustSimulateBold: false, mustSimulateItalic: isItalic);
        }

        public byte[] GetFont(string faceName)
        {
            lock (_faces)
            {
                if (!_faces.TryGetValue(faceName, out var bytes))
                {
                    bytes = ReadFace(faceName);
                    _faces[faceName] = bytes;
                }

                return bytes;
            }
        }
    }
}
```

```csharp
// Pattern
public static IServiceCollection AddWorkSite(this IServiceCollection services)
{
    //Generated PDFs use only the embedded fonts; set before anything can create a PDF font.
    ReportFonts.Use();
    // ...
}
```

```csharp
// Pattern
public void a_document_that_asks_for_a_font_the_application_does_not_embed_fails()
{
    //Arrange
    ReportFonts.Use();
    var document = new Document();
    var paragraph = document.AddSection().AddParagraph("Set in a family the application does not embed");
    paragraph.Format.Font.Name = "Arial";
    var renderer = new PdfDocumentRenderer(unicode: true) { Document = document };

    //Act
    var render = () => renderer.RenderDocument();

    //Assert
    render.Should().Throw<InvalidOperationException>().WithMessage("*'Arial'*");
}
```

**Watch for.**
- There is no italic face here: `mustSimulateItalic` asks the library to slant
  the upright face (its AGENT-README, MISSING BOLD / ITALIC FACES ARE
  SIMULATED). Embed an italic face when the designed one matters.
- Every font used is embedded in the PDF as a subset of the glyphs used. The
  embedded font names in the file are the family with the style
  (`Roboto#20Regular`, `Roboto,Bold`), which is what a test can look for.
- The setting is process-wide: one resolver serves every PDF of the process.

**See also.** "Set column widths, and auto-fit text columns measured with the
embedded font" for the same faces measuring workbook columns; "Serve the
application's own typeface from a fixed-name asset folder" in
BLUEPRINTS-StylingAndTheming.md for the page's fonts.

### Draw a ruled table PDF at exact coordinates with the CodeBrix.PdfDocuments library

**When you want this.** A fixed-layout page whose look you control to the
point - a timesheet, a label sheet, a form - where every row has the same
height, so where pages break can be computed. The CodeBrix.PdfDocuments
library does no layout of its own: the code places every string and line.

**The shape.** A `PdfDocument`; per page `AddPage()`, a size, and an
`XGraphics` from `XGraphics.FromPdfPage(page)` disposed at the end of the page.
The column table (left edge, width) is data; heads are drawn on a shaded band
at the top of every page; rows are drawn into rectangles with an
`XStringFormat` that aligns them left or right and centres them vertically.
With a fixed row height, the page count is arithmetic. The document is saved
into a `MemoryStream`.

**Code.**

```csharp
// Pattern
/// <summary>Entry rows that fit on one page below the column heads.</summary>
public const int RowsPerPage = 32;

private const double Margin = 40;
private const double RowHeight = 18;
private const double TableTop = 110;

// Left edge and width of each column; the last two are right-aligned.
private static readonly (string Head, double X, double Width)[] Columns =
[
    ("Date", Margin, 70),
    ("Client", Margin + 70, 105),
    ("Project", Margin + 175, 105),
    ("Description", Margin + 280, 135),
    ("Hours", Margin + 415, 50),
    ("Amount", Margin + 465, 50),
];

/// <summary>The download's file name.</summary>
/// <param name="from">The first date of the timesheet.</param>
/// <param name="to">The last date of the timesheet.</param>
/// <returns>The file name.</returns>
public static string FileName(DateOnly from, DateOnly to) => $"worksite-timesheet-{from:yyyy-MM-dd}-to-{to:yyyy-MM-dd}.pdf";

/// <summary>The number of pages a timesheet of this many rows takes (at least one).</summary>
/// <param name="rowCount">The number of entries.</param>
/// <returns>The page count.</returns>
public static int PageCount(int rowCount) => Math.Max(1, (rowCount + RowsPerPage - 1) / RowsPerPage);
```

```csharp
// Pattern
    public static byte[] Build(IReadOnlyList<ExportRow> rows, DateOnly from, DateOnly to, string owner)
    {
        ReportFonts.Use();
        var title = new XFont(ReportFonts.Family, 16, XFontStyle.Bold);
        var head = new XFont(ReportFonts.Family, 9, XFontStyle.Bold);
        var body = new XFont(ReportFonts.Family, 9);
        var right = new XStringFormat { Alignment = XStringAlignment.Far, LineAlignment = XLineAlignment.Center };
        var left = new XStringFormat { Alignment = XStringAlignment.Near, LineAlignment = XLineAlignment.Center };

        using var document = new PdfDocument();
        document.Info.Title = $"Timesheet {from:yyyy-MM-dd} to {to:yyyy-MM-dd}";
        document.Info.Author = owner;
        document.Info.Creator = "WorkSite";

        var pageCount = PageCount(rows.Count);
        var totalHours = 0m;
        var totalAmount = 0m;
        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var page = document.AddPage();
            page.Size = PageSize.A4;
            using var gfx = XGraphics.FromPdfPage(page);

            gfx.DrawString("Timesheet", title, XBrushes.Black, new XPoint(Margin, 60));
            gfx.DrawString($"{owner} \u00b7 {from:yyyy-MM-dd} to {to:yyyy-MM-dd}", body, XBrushes.DimGray, new XPoint(Margin, 80));

            // The column heads, on a shaded band, on every page.
            var y = TableTop;
            gfx.DrawRectangle(XBrushes.Gainsboro, new XRect(Margin, y, page.Width - 2 * Margin, RowHeight));
            foreach (var (text, x, width) in Columns)
            {
                var format = text is "Hours" or "Amount" ? right : left;
                gfx.DrawString(text, head, XBrushes.Black, new XRect(x + 3, y, width - 6, RowHeight), format);
            }

            y += RowHeight;
            // ... the rows of this page and, on the last page, the totals line
        }
        // ... the footers (next recipe)

        using var output = new MemoryStream();
        document.Save(output);
        return output.ToArray();
    }
```

```csharp
// Pattern
var last = Math.Min(rows.Count, (pageIndex + 1) * RowsPerPage);
for (var i = pageIndex * RowsPerPage; i < last; i++)
{
    var row = rows[i];
    string[] cells =
    [
        row.WorkDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        row.ClientName,
        row.ProjectName,
        row.Description,
        row.Hours.ToString("0.00", CultureInfo.InvariantCulture),
        row.Amount.HasValue ? row.Amount.Value.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty,
    ];
    for (var c = 0; c < Columns.Length; c++)
    {
        var (_, x, width) = Columns[c];
        var text = Fit(gfx, cells[c], body, width - 6);
        gfx.DrawString(text, body, XBrushes.Black, new XRect(x + 3, y, width - 6, RowHeight), c >= 4 ? right : left);
    }

    gfx.DrawLine(XPens.LightGray, Margin, y + RowHeight, page.Width - Margin, y + RowHeight);
    totalHours += row.Hours;
    totalAmount += row.Amount ?? 0m;
    y += RowHeight;
}
```

**Watch for.**
- `DrawString` with a point places the BASELINE there; with a rectangle and an
  `XStringFormat` the text is aligned inside the rectangle (the library's
  DRAWING TEXT).
- Coordinates are points (72 per inch) from the top left; A4 is 595 points
  wide, so the column widths here add up to the width inside 40-point margins.
- When rows can differ in height (wrapped text), measure each one
  (`XTextFormatter.GetLayout`) and break the page yourself, or use the
  CodeBrix.PdfDocCreate library, which does it for you.
- `PageCount` is easy to pin in a unit test: build documents of 0, 32, 33 and
  70 rows and read the page count back with `PdfReader` (1, 1, 2 and 3).

**See also.** "Add "Page n of m" footers once the page count is known" and
"Shorten text with an ellipsis to fit a fixed-width column" for the two
pieces this builder leaves out above.

### Add "Page n of m" footers once the page count is known

**When you want this.** A PDF drawn page by page whose footer names the total:
the total is known only after the last page is drawn.

**The shape.** After the drawing loop, go back over `document.Pages` and open
each page again with `XGraphicsPdfPageOptions.Append`, which draws over what is
already on the page.

**Code.**

```csharp
// Pattern
// The page count is known only now: go back over the pages and add the footers.
for (var pageIndex = 0; pageIndex < document.PageCount; pageIndex++)
{
    var page = document.Pages[pageIndex];
    using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
    gfx.DrawString($"Page {pageIndex + 1} of {document.PageCount}", body, XBrushes.DimGray,
        new XRect(Margin, page.Height - 40, page.Width - 2 * Margin, 14), XStringFormats.Center);
}
```

**Watch for.** `Prepend` would draw under the content (a background) and
`Replace` would discard it. The CodeBrix.PdfDocCreate library has page and
page-count FIELDS for the same footer (see "Lay out a report with the
CodeBrix.PdfDocCreate library: styles, page setup, header and footer").

### Shorten text with an ellipsis to fit a fixed-width column

**When you want this.** A fixed-layout table whose cells must stay on one line:
a long description would otherwise run into the next column.

**The shape.** `MeasureString` with the font the cell is drawn in; if the text
is too wide, drop characters until the shortened text plus an ellipsis fits.
A test measures in an `XGraphics.CreateMeasureContext`, with no page.

**Code.**

```csharp
// Pattern
internal static string Fit(XGraphics gfx, string text, XFont font, double width)
{
    if (string.IsNullOrEmpty(text) || gfx.MeasureString(text, font).Width <= width)
    {
        return text ?? string.Empty;
    }

    var length = text.Length;
    while (length > 0 && gfx.MeasureString(text[..length] + "\u2026", font).Width > width)
    {
        length--;
    }

    return text[..length] + "\u2026";
}
```

```csharp
// Pattern
public void TimesheetPdf_Fit_shortens_text_with_an_ellipsis_until_it_fits()
{
    //Arrange
    ReportFonts.Use();
    using var gfx = XGraphics.CreateMeasureContext(new XSize(500, 500), XGraphicsUnit.Point, XPageDirection.Downwards);
    var font = new XFont(ReportFonts.Family, 9);

    //Act
    var shortText = TimesheetPdf.Fit(gfx, "Design", font, 100);
    var longText = TimesheetPdf.Fit(gfx, new string('W', 80), font, 100);

    //Assert
    shortText.Should().Be("Design");
    longText.Should().EndWith("\u2026");
    gfx.MeasureString(longText, font).Width.Should().BeLessThanOrEqualTo(100);
}
```

**Watch for.** The ellipsis must be a glyph of the embedded font (Roboto has
it). The helper is `internal`, so the API project names its test project in an
`InternalsVisibleTo.cs`.

### Lay out a report with the CodeBrix.PdfDocCreate library: styles, page setup, header and footer

**When you want this.** A report whose length is not known in advance -
paragraphs, headings, tables that run over several pages - and you want the
library to break the lines and pages, repeat headers and footers, and number
the pages.

**The shape.** Build a `Document` (the model), then lay it out once with a
`PdfDocumentRenderer`. Styles first: the built-in `Normal` style names the
family once and every other style derives from it; built-in styles
(`Heading1`, `Header`, `Footer`) are fetched and changed, styles of your own
are added with `AddStyle`. A `Section` carries the page setup and the primary
header and footer; the footer uses page and page-count fields. Headings in
`Heading1`/`Heading2` become PDF bookmarks by themselves (their outline
levels). `new PdfDocumentRenderer(unicode: true)` is needed for text outside
Windows-1252.

**Code.**

```csharp
// Pattern
public static Document Compose(ReportSummary summary, IReadOnlyList<ExportRow> rows, string owner)
{
    var document = new Document();
    document.Info.Title = $"Time report {summary.From:yyyy-MM-dd} to {summary.To:yyyy-MM-dd}";
    document.Info.Author = owner;
    DefineStyles(document);

    var section = document.AddSection();
    section.PageSetup.PageFormat = PageFormat.A4;
    section.PageSetup.TopMargin = Unit.FromCentimeter(2.5);
    section.PageSetup.BottomMargin = Unit.FromCentimeter(2.5);
    section.PageSetup.LeftMargin = Unit.FromCentimeter(2);
    section.PageSetup.RightMargin = Unit.FromCentimeter(2);

    var header = section.Headers.Primary.AddParagraph();
    header.AddText($"WorkSite \u00b7 {owner}");
    header.Format.Alignment = ParagraphAlignment.Right;

    var footer = section.Footers.Primary.AddParagraph();
    footer.AddText("Page ");
    footer.AddPageField();
    footer.AddText(" of ");
    footer.AddNumPagesField();
    footer.Format.Alignment = ParagraphAlignment.Center;

    section.AddParagraph("Time report", StyleNames.Heading1);
    section.AddParagraph($"{summary.From:yyyy-MM-dd} to {summary.To:yyyy-MM-dd} \u00b7 {summary.EntryCount} entries");

    section.AddParagraph("Totals by client", StyleNames.Heading2);
    AddTotals(section, summary);

    section.AddParagraph("Entries", StyleNames.Heading2);
    AddEntries(section, rows);
    return document;
}
```

```csharp
// Pattern
private static void DefineStyles(Document document)
{
    // Every style derives from Normal, so the family is named once.
    var normal = document.Styles[StyleNames.Normal];
    normal.Font.Name = ReportFonts.Family;
    normal.Font.Size = 10;

    var heading1 = document.Styles[StyleNames.Heading1];
    heading1.Font.Size = 18;
    heading1.Font.Bold = true;
    heading1.ParagraphFormat.SpaceAfter = Unit.FromPoint(4);

    var heading2 = document.Styles[StyleNames.Heading2];
    heading2.Font.Size = 13;
    heading2.Font.Bold = true;
    heading2.ParagraphFormat.SpaceBefore = Unit.FromPoint(14);
    heading2.ParagraphFormat.SpaceAfter = Unit.FromPoint(6);
    heading2.ParagraphFormat.KeepWithNext = true;

    document.Styles[StyleNames.Header].Font.Size = 8;
    document.Styles[StyleNames.Header].Font.Color = Colors.DimGray;
    document.Styles[StyleNames.Footer].Font.Size = 8;
    document.Styles[StyleNames.Footer].Font.Color = Colors.DimGray;

    var tableText = document.AddStyle(TableText, StyleNames.Normal);
    tableText.Font.Size = 9;

    var figure = document.AddStyle(Figure, TableText);
    figure.ParagraphFormat.Alignment = ParagraphAlignment.Right;
}
```

```csharp
// Pattern
public static byte[] Build(ReportSummary summary, IReadOnlyList<ExportRow> rows, string owner)
{
    ReportFonts.Use();
    var renderer = new PdfDocumentRenderer(unicode: true) { Document = Compose(summary, rows, owner) };
    renderer.RenderDocument();
    using var output = new MemoryStream();
    renderer.Save(output, closeStream: false);
    return output.ToArray();
}
```

**Watch for.**
- Never `AddStyle` a built-in name: it replaces the style with an orphan and
  loses the heading's outline level (the CodeBrix.PdfDocCreate library's
  AGENT-README, pitfall 5).
- The default page is A4 with 2.5 cm margins, not US Letter; say what you want.
- A bare number in a `Unit` property is points; use `Unit.FromCentimeter` and
  friends.
- Render a `Document` once; build a new one per request (`Compose` makes a new
  one each call).
- The `Heading2` style here sets `KeepWithNext`, so a heading is kept with the
  table that follows it.
- Read back, the PDF's outline is "Time report" with "Totals by client" and
  "Entries" under it: the headings' bookmarks, with nothing else to do.

**See also.** "Build tables that continue across pages with the
CodeBrix.PdfDocCreate library" for `AddTotals` and `AddEntries`.

### Build tables that continue across pages with the CodeBrix.PdfDocCreate library

**When you want this.** A table of every entry in a range: it may be one page or
twenty, and each continued page should repeat the column heads.

**The shape.** `section.AddTable()`, one `AddColumn(width)` per column with a
style of its own (text columns, right-aligned figure columns), a head row with
`HeadingFormat = true` (it repeats at the top of every page the table
continues onto), shading and bold on that row, then one row per entry with a
paragraph in each cell. A totals row is an ordinary row with its own format and
a top border.

**Code.**

```csharp
// Pattern
    private static void AddTotals(Section section, ReportSummary summary)
    {
        var table = NewTable(section, (8.0, TableText), (3.0, Figure), (3.0, Figure), (3.0, Figure));
        HeadRow(table, "Client", "Hours", "Billable", "Amount");
        foreach (var row in summary.Rows)
        {
            Row(table, row.Label, Number(row.Hours), Number(row.BillableHours), Number(row.Amount));
        }

        var total = Row(table, "Total", Number(summary.TotalHours), Number(summary.BillableHours), Number(summary.TotalAmount));
        total.Format.Font.Bold = true;
        total.Borders.Top.Width = Unit.FromPoint(1);
    }

    private static void AddEntries(Section section, IReadOnlyList<ExportRow> rows)
    {
        var table = NewTable(section, (2.2, TableText), (3.2, TableText), (3.2, TableText), (5.4, TableText), (1.5, Figure), (1.5, Figure));
        HeadRow(table, "Date", "Client", "Project", "Description", "Hours", "Amount");
        foreach (var row in rows)
        {
            Row(table,
                row.WorkDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.ClientName,
                row.ProjectName,
                row.Description,
                Number(row.Hours),
                row.Amount.HasValue ? Number(row.Amount.Value) : string.Empty);
        }
    }

    private static Table NewTable(Section section, params (double WidthCm, string Style)[] columns)
    {
        var table = section.AddTable();
        table.Borders.Bottom.Width = Unit.FromPoint(0.5);
        table.Borders.Bottom.Color = Colors.LightGray;
        table.TopPadding = Unit.FromPoint(2);
        table.BottomPadding = Unit.FromPoint(2);
        foreach (var (width, style) in columns)
        {
            var column = table.AddColumn(Unit.FromCentimeter(width));
            column.Style = style;
        }

        return table;
    }

    private static void HeadRow(Table table, params string[] cells)
    {
        var row = Row(table, cells);
        row.HeadingFormat = true;
        row.Format.Font.Bold = true;
        row.Shading.Color = Colors.Gainsboro;
    }

    private static Row Row(Table table, params string[] cells)
    {
        var row = table.AddRow();
        for (var i = 0; i < cells.Length; i++)
        {
            row.Cells[i].AddParagraph(cells[i] ?? string.Empty);
        }

        return row;
    }

    private static string Number(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
```

**Watch for.**
- Column widths add up to the width inside the margins (17 cm on A4 with 2 cm
  side margins); a column with no width is 2.5 cm.
- `row.KeepWith` and `table.KeepTogether` control where a table may break;
  every cell is a document object, so a very wide table is costly (the
  library's PERFORMANCE TIPS).

## Excel workbooks

### Build an Excel workbook with typed cells and number formats using the FreePPlus library

**When you want this.** The user will work on the data in a spreadsheet: real
dates, numbers and true/false values (not text), several sheets, totals that
recalculate. The CSV export gives text; a workbook gives types.

**The shape.** An `ExcelPackage` (dispose it), its `Workbook.Properties`, one
`Worksheets.Add(name)` per sheet, values assigned cell by cell (`Cells[row,
col]`, 1-based). A `DateTime` with a date number format is a date in Excel;
`decimal` and `bool` values become numbers and booleans; a null leaves the cell
empty. Number formats are set per range. The package is saved with
`SaveAsAsync` into a `MemoryStream`, and the action answers the .xlsx media
type. The namespace is `OfficeOpenXml`.

**Code.**

```csharp
// Pattern
/// <summary>The media type of an .xlsx file.</summary>
public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

/// <summary>The Entries sheet's columns.</summary>
public static readonly string[] EntryColumns = ["Date", "Client", "Project", "Hours", "Billable", "Rate", "Amount", "Description"];

private const string Money = "#,##0.00";
private const string Hours = "0.00";
private const string Date = "yyyy-mm-dd";
```

```csharp
// Pattern
public static async Task<byte[]> BuildAsync(ReportSummary summary, IReadOnlyList<ExportRow> rows, string owner,
    CancellationToken cancellationToken)
{
    using var package = new ExcelPackage();
    package.Workbook.Properties.Title = $"Time report {summary.From:yyyy-MM-dd} to {summary.To:yyyy-MM-dd}";
    package.Workbook.Properties.Author = owner;

    // Column auto-fit measures text with the application's own embedded font.
    package.AutoFitFontResolver = ReportFonts.MeasuringFont;

    AddSummary(package.Workbook.Worksheets.Add("Summary"), summary);
    AddEntries(package.Workbook.Worksheets.Add("Entries"), rows);

    using var output = new MemoryStream();
    cancellationToken.ThrowIfCancellationRequested();
    await package.SaveAsAsync(output);
    return output.ToArray();
}
```

```csharp
// Pattern
Head(sheet, 1, EntryColumns);
var r = 2;
foreach (var row in rows)
{
    sheet.Cells[r, 1].Value = ToDate(row.WorkDate);
    sheet.Cells[r, 2].Value = row.ClientName;
    sheet.Cells[r, 3].Value = row.ProjectName;
    sheet.Cells[r, 4].Value = row.Hours;
    sheet.Cells[r, 5].Value = row.IsBillable;
    sheet.Cells[r, 6].Value = row.HourlyRate;
    sheet.Cells[r, 7].Value = row.Amount;
    sheet.Cells[r, 8].Value = row.Description;
    r++;
}

var last = Math.Max(2, r - 1);
sheet.Cells[2, 1, last, 1].Style.Numberformat.Format = Date;
sheet.Cells[2, 4, last, 4].Style.Numberformat.Format = Hours;
sheet.Cells[2, 6, last, 7].Style.Numberformat.Format = Money;
```

```csharp
// Pattern
// Excel has no date-only type: a date is a DateTime at midnight with a date number format.
private static DateTime ToDate(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);
```

**Watch for.**
- Dates go in as `DateTime` values (the contract's `DateOnly` is converted at
  midnight) with a date number format. Read back, the cell's `Value` is the
  serial number (a `double`); `GetValue<DateTime>()` and `.Text` (formatted)
  give the date.
- Number format codes are Excel's (`yyyy-mm-dd`, `#,##0.00`), lower-case `mm`
  for months in a date.
- Style ranges, not cells one by one (the FreePPlus library's AGENT-README,
  PERFORMANCE TIPS).
- A unit test can open the saved bytes with a new `ExcelPackage` and check the
  sheet names, a date cell with its format, the numbers, a boolean and an
  empty amount.

**See also.** "Style a sheet's head row, freeze it and add filter buttons",
"Set column widths, and auto-fit text columns measured with the embedded
font" and "Total a sheet with formulas Excel recalculates" for `Head`, the
widths and the Summary sheet's totals.

### Style a sheet's head row, freeze it and add filter buttons

**When you want this.** A sheet of many rows: the heads stay in view as the
user scrolls, stand out, and offer Excel's filter drop-downs.

**The shape.** Write the titles, then style the head range once: bold, white
text, a solid fill, a bottom border. `View.FreezePanes(2, 1)` freezes row 1;
setting `AutoFilter = true` on the head-plus-data range adds the filter
buttons.

**Code.**

```csharp
// Pattern
private static void Head(ExcelWorksheet sheet, int row, params string[] titles)
{
    for (var c = 0; c < titles.Length; c++)
    {
        sheet.Cells[row, c + 1].Value = titles[c];
    }

    var range = sheet.Cells[row, 1, row, titles.Length];
    range.Style.Font.Bold = true;
    range.Style.Font.Color.SetColor(255, 255, 255, 255);
    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
    range.Style.Fill.BackgroundColor.SetColor(255, 67, 56, 202);
    range.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
}
```

```csharp
// Pattern
sheet.View.FreezePanes(2, 1);
sheet.Cells[1, 1, last, EntryColumns.Length].AutoFilter = true;
```

**Watch for.** Colours are set with `SetColor(alpha, red, green, blue)` (or a
`Color` from the CodeBrix.Imaging library), not System.Drawing; the colour
reads back as `"FFFFFFFF"`-style ARGB text. Read back, the sheet's
`AutoFilterAddress` is the head-plus-data range (A1:H4 for three rows).

### Set column widths, and auto-fit text columns measured with the embedded font

**When you want this.** Columns that show their content without the user
dragging them: fixed widths for dates and figures, widths measured from the
content for names and descriptions, within limits.

**The shape.** `sheet.Column(n).Width` in Excel's character units for fixed
columns; `sheet.Column(n).AutoFit(min, max)` for measured ones, after the data
is in. The FreePPlus library measures text with real font metrics; the
package's `AutoFitFontResolver` hands it the application's embedded font, so
the widths are measured in the face the application chose, on every server.

**Code.**

```csharp
// Pattern
sheet.Column(1).Width = 12;
sheet.Column(4).Width = 9;
sheet.Column(5).Width = 10;
sheet.Column(6).Width = 10;
sheet.Column(7).Width = 12;

// Text columns fit their content, within limits, measured with the embedded font.
sheet.Column(2).AutoFit(12, 40);
sheet.Column(3).AutoFit(12, 40);
sheet.Column(8).AutoFit(20, 60);
```

```csharp
// Pattern
public static ImagingFonts.Font MeasuringFont(string name, float size, ImagingFonts.FontStyle style)
    => new(MeasuringFamily.Value, size, style);

private static ImagingFonts.FontFamily LoadMeasuringFamily()
{
    var collection = new ImagingFonts.FontCollection();
    using var regular = new MemoryStream(ReadFace(RegularFace));
    var family = collection.Add(regular);
    using var bold = new MemoryStream(ReadFace(BoldFace));
    collection.Add(bold);
    return family;
}
```

The resolver is set on the package before any auto-fit:
`package.AutoFitFontResolver = ReportFonts.MeasuringFont;` (in `BuildAsync`
above).

**Watch for.**
- Auto-fit after the data, and only on the columns that need it: it is the
  most expensive routine in a typical report (the FreePPlus library's
  AGENT-README, PERFORMANCE TIPS).
- The resolver is per package, is not saved into the workbook, and changes
  only measuring - the cells keep their own font name.
- The limits hold: a 200-character description stops at 60, and a fixed
  width reads back exactly as set.

**See also.** "Give generated PDFs only the fonts the application embeds"
for `ReportFonts` and `ReadFace`.

### Total a sheet with formulas Excel recalculates

**When you want this.** Totals the user can trust after editing a row in
Excel: formulas, not numbers computed on the server.

**The shape.** Assign `Formula` WITHOUT a leading `=`; the cell's `Value` stays
empty until something calculates it. Excel calculates when it opens the file;
code that needs the value (a test) calls `Calculate()` on the sheet.

**Code.**

```csharp
// Pattern
// The totals are formulas, so they stay right when someone edits a row in Excel.
var first = head + 1;
var last = Math.Max(first, r - 1);
sheet.Cells[r, 1].Value = "Total";
sheet.Cells[r, 2].Formula = $"SUM(B{first}:B{last})";
sheet.Cells[r, 3].Formula = $"SUM(C{first}:C{last})";
sheet.Cells[r, 4].Formula = $"SUM(D{first}:D{last})";
sheet.Cells[r, 5].Formula = $"SUM(E{first}:E{last})";
sheet.Cells[r, 1, r, 5].Style.Font.Bold = true;
sheet.Cells[r, 1, r, 5].Style.Border.Top.Style = ExcelBorderStyle.Thin;

sheet.Cells[first, 2, r, 3].Style.Numberformat.Format = Hours;
sheet.Cells[first, 4, r, 4].Style.Numberformat.Format = Money;
```

```csharp
// Pattern
var summary = package.Workbook.Worksheets["Summary"];
summary.Cells["A6"].Value.Should().Be("Report Co");
summary.Cells["B7"].Formula.Should().Be("SUM(B6:B6)");
summary.Calculate();
summary.Cells["B7"].GetValue<decimal>().Should().Be(6.5m);
summary.Cells["D7"].GetValue<decimal>().Should().Be(675m);
```

**Watch for.** Only the built-in functions the FreePPlus library lists are
computable by `Calculate()`; any other function is still written to the file
and calculated by Excel.

**See also.** "Build an Excel workbook with typed cells and number formats
using the FreePPlus library".
