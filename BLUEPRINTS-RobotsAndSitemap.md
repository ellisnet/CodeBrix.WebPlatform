# CodeBrix.WebPlatform Blueprints: robots.txt and the sitemap

These recipes cover how a site tells search engines which pages it has and
which addresses a crawler should leave alone. A CodeBrix.WebPlatform
application is a C#/.NET backend and one or more frontends written in Rust and
compiled to WebAssembly, with as little JavaScript as possible and no Node.js;
a small .NET build program ties them together. That build program is where both
files are made: a release build reads the frontends' own route enums, asks the
backend for the pages only it can know, and writes `robots.txt`, `sitemap.xml`
and the files the sitemap names into the built frontend. Nothing is generated
while the site runs, nothing is written by hand, and nothing is kept in step
by hand: a new route is in the sitemap with the next release build.

A developer does four things: switches the files on, gives the site's public
address, adds one derive (`Sitemap`) with a few markings to each route enum,
and writes one small class in the backend that lists the pages of the routes
with a dynamic segment, such as `/articles/:slug`. The build then says what it
listed, what it left out and why, and stops, before it touches the built
frontend, for what it cannot write correctly.

Reach for this file when a site has public pages that people should find with a
search engine, when a part of a site should not be crawled, or when a build
says that a page is left out of the sitemap. The same route enum, markings and
page class decide which pages are prerendered, so that the text of a page is in
the HTML the server sends: that is BLUEPRINTS-PrerenderedPages.md.

Blocks introduced by `// Pattern` (`# Pattern`, `<!-- Pattern -->` in other
kinds of file) show a technique no application in this repository
demonstrates; they are illustrative and name no source file. In a file a build
writes, that line is this document's and not the file's.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Turn on robots.txt and the sitemap for a release build](#turn-on-robotstxt-and-the-sitemap-for-a-release-build)
- [Set the settings in the build program's project file](#set-the-settings-in-the-build-programs-project-file)
- [Give several applications their own settings](#give-several-applications-their-own-settings)
- [Mark the routes and read what the build writes](#mark-the-routes-and-read-what-the-build-writes)
- [Choose between leaving a page out and disallowing it](#choose-between-leaving-a-page-out-and-disallowing-it)
- [Mark a whole application as signed-in](#mark-a-whole-application-as-signed-in)
- [Mark the routes of a child router](#mark-the-routes-of-a-child-router)
- [Keep the first segment of a disallowed route fixed](#keep-the-first-segment-of-a-disallowed-route-fixed)
- [List the pages of dynamic routes from one class in the backend](#list-the-pages-of-dynamic-routes-from-one-class-in-the-backend)
- [Read the page class's data without starting the backend](#read-the-page-classs-data-without-starting-the-backend)
- [Check the addresses of the page class in a test](#check-the-addresses-of-the-page-class-in-a-test)
- [Read what the build says about the pages](#read-what-the-build-says-about-the-pages)
- [Know what stops the build and what it leaves behind](#know-what-stops-the-build-and-what-it-leaves-behind)
- [Report the site files from the build program](#report-the-site-files-from-the-build-program)
- [Test the files on the running backend](#test-the-files-on-the-running-backend)

## Related blueprints

- [BLUEPRINTS-PrerenderedPages.md](BLUEPRINTS-PrerenderedPages.md) - the pages themselves in the HTML the server sends, decided by the same route enum and page class
- [BLUEPRINTS-RoutingAndNavigation.md](BLUEPRINTS-RoutingAndNavigation.md) - the route enum the derive stands on, the catch-all route and the not-found page
- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program these settings belong to
- [BLUEPRINTS-SplittingIntoSeveralApplications.md](BLUEPRINTS-SplittingIntoSeveralApplications.md) - several frontend applications behind one backend, which share one robots.txt and one sitemap
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the libraries that hold the data the page class reads
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - what really keeps a visitor out of a signed-in page
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - topics no sample shows yet

---

## Switching the files on

### Turn on robots.txt and the sitemap for a release build

**When you want this.** The site has public pages, and search engines should
get a complete list of them and stay away from the rest.

**The shape.** Three options on `PlatformFrontendOptions` in the build
program: `RobotsTxt`, `Sitemap` and `BaseUrl`. All of them are off, or not
set, until you set them. They act in release builds only
(`FrontendConfiguration.Release`): a debug build and `ServeAsync` never write
the files, and a debug build removes those of an earlier release build.
`BaseUrl` is the site's public address, because a sitemap holds complete
addresses.

**Code.**

```csharp
// Pattern
var frontend = new PlatformFrontend(new PlatformFrontendOptions
{
    FrontendDirectory = "frontend",
    BackendProjectPath = "backend/Journal.Api/Journal.Api.csproj",
    RobotsTxt = true,
    Sitemap = true,
    BaseUrl = "https://www.example.com/",
    Output = Console.Out,
});
await frontend.MaterializeAsync(stop.Token);
var built = await frontend.BuildAsync(FrontendConfiguration.Release, "backend/Journal.Api", stop.Token);
```

The files go to the top of the backend project's `frontend-built/` folder,
with `.br` and `.gz` copies like every built file, and the backend serves them
at the site's root without a line of code: `/robots.txt`, `/sitemap.xml` and
`/sitemap-app.xml`.

**Watch for.**
- `BaseUrl` is the address of the site ALONE: `http` or `https`, the host and
  an optional port, with or without one slash at the end. A path
  (`https://www.example.com/portal/`), a query, a fragment, a user name or a
  password is refused. A crawler looks for `robots.txt` at the root of a host
  only.
- `BaseUrl` is required as soon as the sitemap is on for any application, and
  is checked before anything is compiled. `RobotsTxt` alone does not need it;
  `robots.txt` then has no `Sitemap:` line.
- The route enum must derive `Sitemap` (next group of recipes). A frontend
  without it stops the build, with the line to add.
- A wrong setting stops a release build at once, with every wrong setting in
  one message. A debug build only says that a release build would stop.

**See also.** "Mark the routes and read what the build writes"; "Set the
settings in the build program's project file"; AGENT-README.txt, ROBOTS.TXT
AND THE SITEMAP.

### Set the settings in the build program's project file

**When you want this.** The site has one frontend application, and you prefer
to see such switches in a project file, or to set one from the command line of
a build server.

**The shape.** Four MSBuild properties in the BUILD PROGRAM's `.csproj` (not
the backend's). The FrontendBuilder package compiles the ones that are set into
the program, and the builder reads them when the program runs.

**Code.**

```xml
<!-- Pattern -->
<PropertyGroup>
  <WebPlatformRobotsTxt>true</WebPlatformRobotsTxt>
  <WebPlatformSitemap>true</WebPlatformSitemap>
  <WebPlatformBaseUrl>https://www.example.com/</WebPlatformBaseUrl>
  <WebPlatformPreRender>true</WebPlatformPreRender>
</PropertyGroup>
```

They are ordinary properties, so one can come from the command line:

```bash
# Pattern
dotnet run --project build/Journal.BuildFrontend -p:WebPlatformBaseUrl=https://staging.example.com/ -- build
```

**Watch for.**
- A value set in the C# options wins. When the two differ the build says so in
  one line; remove one of them.
- They are for a build with ONE application. With several entries in
  `Applications` they are ignored, with one warning for each, because a project
  file cannot say which application it means.
- The switches take `true` or `false`, in any letter case. An empty property is
  one that is not set.
- `GenerateAssemblyInfo` or `GenerateAssemblyMetadataAttributes` set to `false`
  would lose the values, so such a build program does not compile, and the
  error says why.
- The builder reads the program that is running. A build called from inside
  another program (a test, a larger tool) sees that program's properties; use
  the C# options there.

### Give several applications their own settings

**When you want this.** A public site at the root and a signed-in application
beside it: the public pages belong in the sitemap, the other application's do
not.

**The shape.** `Sitemap` (and `PreRender`) can be set for the whole build and
again for one application. An application's own value counts; without one it
takes the whole build's. `RobotsTxt` and `BaseUrl` exist for the whole build
only: a site has one `robots.txt` and one address.

**Code.**

```csharp
// Pattern
var options = new PlatformFrontendOptions
{
    BackendProjectPath = "backend/Journal.Api/Journal.Api.csproj",
    RobotsTxt = true,
    Sitemap = true,
    BaseUrl = "https://www.example.com/",
    Output = Console.Out,
};
options.Applications.Add(new FrontendApplicationOptions
    { FrontendDirectory = "frontends/site" });                    // https://www.example.com/
options.Applications.Add(new FrontendApplicationOptions
    { Name = "orders", FrontendDirectory = "frontends/orders",
      Sitemap = false });                                         // https://www.example.com/orders
```

**Watch for.**
- `RobotsTxt` needs the `Sitemap` derive on the route enum of EVERY
  application, also of one that is not in the sitemap: each application's
  markings give lines of the one file. `Sitemap` needs it on the applications
  it is on for.
- Every release build writes the files for the whole site, also a build of one
  application (`BuildAsync("orders", ...)`): it takes the other applications'
  routes from what their last release build recorded. An application that was
  never built that way is named in the output; build every application once in
  Release.
- Leaving an application out of the sitemap does not hide it. For that, mark it
  as signed-in (see "Mark a whole application as signed-in").

## Marking the routes

### Mark the routes and read what the build writes

**When you want this.** You have a router's route enum and want to know what to
add to it and what comes out.

**The shape.** `Sitemap` is a derive macro of the shared crate and stands
beside `Routable` on the route enum the application's `Router` is given. A
route without a marking is public. Areas are marked on the enum, single routes
on their variants. The build reads the routes from the compiled frontend; the
derive adds nothing to what a visitor downloads.

**Code.** The routes of a journal, with a desk where its editors sign in:

```rust
// Pattern
use codebrix_webplatform::Sitemap;
use dioxus::prelude::*;

#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[sitemap(signed_in("/desk"))]
#[rustfmt::skip]
pub enum Route {
    #[layout(Frame)]
        #[route("/")]
        Home {},
        #[route("/articles")]
        Articles {},
        #[route("/articles/:slug")]
        Article { slug: String },
        #[route("/articles/:slug/print")]
        #[sitemap(disallow)]
        PrintArticle { slug: String },
        #[route("/about")]
        About {},
        #[route("/search?:q")]
        #[sitemap(disallow)]
        Search { q: String },
        #[route("/sign-in?:next")]
        #[sitemap(leave_out)]
        SignIn { next: String },
        #[route("/desk")]
        Desk {},
        #[route("/desk/how-to-write")]
        #[sitemap(include)]
        HowToWrite {},
        #[route("/desk/drafts/:id")]
        Draft { id: u32 },
        #[route("/:..segments")]
        NotFound { segments: Vec<String> },
}
```

With the page class of "List the pages of dynamic routes from one class in the
backend", which returns two articles and a draft, a release build writes this
`robots.txt`:

```text
# Pattern
# Written by the frontend build of CodeBrix.WebPlatform; every build writes this file again or removes it.
# Everything is allowed that no line below disallows. The longest line that fits an address counts; the longest are first.
User-agent: *
Allow: /desk/how-to-write/$
Allow: /desk/how-to-write/?
Allow: /desk/how-to-write$
Allow: /desk/how-to-write?
Disallow: /articles/*/print/$
Disallow: /articles/*/print/?
Disallow: /articles/*/print$
Disallow: /articles/*/print?
Disallow: /search/$
Disallow: /search/?
Disallow: /search$
Disallow: /search?
Disallow: /desk$
Disallow: /desk/
Disallow: /desk?

Sitemap: https://www.example.com/sitemap.xml
```

`sitemap.xml` is always an index. It names one file for each application that
has a page to list; the root application's is `sitemap-app.xml`:

```xml
<!-- Pattern -->
<sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
<sitemap><loc>https://www.example.com/sitemap-app.xml</loc></sitemap>
</sitemapindex>
```

```xml
<!-- Pattern -->
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
<url><loc>https://www.example.com/</loc></url>
<url><loc>https://www.example.com/articles</loc></url>
<url><loc>https://www.example.com/about</loc></url>
<url><loc>https://www.example.com/desk/how-to-write</loc></url>
<url><loc>https://www.example.com/articles/the-old-lighthouse</loc><lastmod>2026-03-04T09:30:00+01:00</lastmod></url>
<url><loc>https://www.example.com/articles/caf%C3%A9-life</loc></url>
</urlset>
```

(Each `.xml` file also has its XML declaration and the comment about the
build at its top.) The sign-in page, the search page, the print pages, the
desk, the draft and the catch-all route are not listed.

**Watch for.**
- In `robots.txt` a `$` ends an address and a `*` stands for any text, slashes
  too. The lines are written so that `/search` does not take `/search-tips`,
  with or without a query and with or without a slash at the end.
- `use dioxus::prelude::*;` must be in the module of the enum, and the frontend
  needs dioxus's `router` feature, as for the router itself. No line is added
  to `Cargo.toml` for the derive.
- A redirect (`#[redirect(..)]`) needs no marking: it is never listed.
- `robots.txt` is a request to well-behaved crawlers and is readable by
  everyone, the marked addresses included. It protects nothing: the API behind
  a signed-in page needs `[Authorize]` as always.

**See also.** "Choose between leaving a page out and disallowing it"; "Declare
the routes with two layouts and a catch-all not-found page" in
BLUEPRINTS-RoutingAndNavigation.md.

### Choose between leaving a page out and disallowing it

**When you want this.** A page should not be found through a search engine, and
there are several ways to say so.

**The shape.** Each marking answers three questions: is the page in the
sitemap, what does `robots.txt` say about it, and may it be prerendered.

| Marking | Where it stands | Sitemap | `robots.txt` | Prerendered |
|---|---|---|---|---|
| none, outside every signed-in area | | listed | nothing | yes |
| `#[sitemap(signed_in("/desk"))]` | on the enum, repeatable | not listed | the whole area disallowed | never |
| `#[sitemap(include)]` | on a route inside a signed-in area | listed | the page allowed | never |
| `#[sitemap(leave_out)]` | on a route | not listed | nothing | yes, outside a signed-in area |
| `#[sitemap(disallow)]` | on a route | not listed | the page disallowed | never |
| `#[pre_render(off)]` | on a route | unchanged | unchanged | no |
| `#[pre_render(off("/lab"))]` | on the enum, repeatable | unchanged | unchanged | no |

- `leave_out` is for a page that is fine to visit and pointless to list: a
  sign-in page, a thank-you page. With prerendering on, a page with a password
  field takes `#[pre_render(off)]` as well.
- `disallow` is for a page a crawler should not even open: search results, a
  print form of another page, an endless calendar.
- `signed_in` is for an area nobody sees without signing in.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[sitemap(signed_in("/desk"), signed_in("/teams/:team/plans"))]
#[pre_render(off("/lab"))]
#[rustfmt::skip]
enum Route {
    #[route("/")]
    Home {},
    #[route("/thank-you")]
    #[sitemap(leave_out)]
    ThankYou {},
    #[route("/calendar/:year/:month")]
    #[sitemap(disallow)]
    Calendar { year: i32, month: u32 },
    #[route("/lab")]
    Lab {},
    #[route("/teams/:team")]
    Team { team: String },
    #[route("/teams/:team/plans")]
    Plans { team: String },
    #[route("/desk")]
    Desk {},
}
```

**Watch for.**
- A route has ONE sitemap word. Two are a compile error that names the route.
- `include` is for a route inside a signed-in area; anywhere else it is an
  error, because a public page needs no marking.
- An area is an address and everything below it, segment by segment: `/desk`
  holds `/desk/drafts` and not `/desktop`. It may have dynamic segments, whose
  names need not be the route's. An area no route is in is an error.
- A search engine that is not allowed to open a page can still show its bare
  address when other sites link to it. For a page that must not appear at all,
  use `leave_out` and put `document::Meta { name: "robots", content: "noindex" }`
  into the page, so that a crawler can read it. Such a page is not prerendered.
- With `RobotsTxt` off, `disallow` only keeps a page out of the sitemap, as
  `leave_out` does. The build names the routes in one line.
- Two routes with the same addresses need the same markings: the router only
  ever shows the first.

### Mark a whole application as signed-in

**When you want this.** One of the site's applications has no public page.

**The shape.** `signed_in("/")` on its route enum. In `robots.txt` this
becomes the start page and one area for each first segment of the
application's routes, never `Disallow: /`, which would also keep crawlers from
the API and the files that public pages load.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[sitemap(signed_in("/"))]
#[rustfmt::skip]
enum Route {
    #[route("/")]
    Overview {},
    #[route("/open")]
    Open {},
    #[route("/open/:id")]
    Order { id: u32 },
    #[route("/:..segments")]
    NotFound { segments: Vec<String> },
}
```

Served below `/orders`, it adds these lines to the site's `robots.txt`:

```text
# Pattern
Disallow: /orders/open$
Disallow: /orders/open/
Disallow: /orders/open?
Disallow: /orders/$
Disallow: /orders/?
Disallow: /orders$
Disallow: /orders?
```

**Watch for.**
- Addresses in a marking are written as the enum writes its routes: from the
  application's own root, without its name.
- An application that has nothing to list gets no sitemap file.
- `/api` and each application's `assets/` are never disallowed, whatever is
  marked: a search engine that draws a page needs both.

### Mark the routes of a child router

**When you want this.** A part of the site has a route enum of its own, joined
to the main one with `#[child(..)]`.

**The shape.** Both enums derive `Sitemap`. The child marks its own routes and
its own areas, with addresses as it writes them, without the parent's part. The
variant that holds the child takes no marking; an area on the parent covers the
whole child.

**Code.**

```rust
// Pattern
#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[sitemap(signed_in("/account"))]
#[rustfmt::skip]
enum Route {
    #[route("/")]
    Home {},
    #[child("/guide")]
    Guide { child: GuideRoute },
    #[child("/account")]
    Account { child: AccountRoute },
}

#[derive(Clone, Debug, PartialEq, Routable, Sitemap)]
#[rustfmt::skip]
enum GuideRoute {
    #[route("/")]
    Rooms {},
    #[route("/rooms/:number")]
    Room { number: u32 },
    #[route("/rooms/:number/sound")]
    #[sitemap(leave_out)]
    RoomSound { number: u32 },
}
```

**Watch for.** A child enum without the derive is a compile error that says to
add it. Mistakes only the whole table can show, such as an `include` outside
every signed-in area, are reported by the build, all at once and with the
routes named.

### Keep the first segment of a disallowed route fixed

**When you want this.** The build stops, or notes, that an address starts with
a dynamic segment.

**The shape.** A route such as `/:page` or `/:tenant/settings` begins with any
text at all, so a line for it in `robots.txt` would also take other pages, and
the files that pages load; a crawler would then read those pages empty. The
build refuses `disallow` on such a route. For a signed-in area that begins that
way it writes no line and says so in a note.

**Code.** Give the route a fixed first segment, or leave it out of the sitemap
only:

```rust
// Pattern
    #[route("/pages/:page")]
    #[sitemap(disallow)]
    Page { page: String },

    #[route("/:tenant/settings")]
    #[sitemap(leave_out)]
    Settings { tenant: String },
```

**Watch for.** Dynamic segments further on are no trouble. The build works out
the `Allow` lines that keep the public pages open: with `/drafts/:id`
disallowed, the routes `/drafts` and `/drafts/new` still are not.

## The pages of dynamic routes

### List the pages of dynamic routes from one class in the backend

**When you want this.** The build knows that there is a route
`/articles/:slug`; only the backend knows which articles there are.

**The shape.** One small class beside the data implements `ISitePages`
(`CodeBrix.WebPlatform.Core.Pages`) and returns the addresses. It is registered
nowhere: the build finds it in the backend, or in a library the backend uses. A
release build with `Sitemap` or `PreRender` on builds the backend, makes the
class with its public constructor without parameters and calls `ListPages`
once, before the frontend is compiled.

**Code.**

```csharp
// Pattern
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Core.Pages;

namespace Journal.Content;

/// <summary>The pages of the site that the routes alone do not tell: the articles.</summary>
public sealed class SitePages : ISitePages
{
    /// <inheritdoc />
    public IEnumerable<SitePage> ListPages()
        => ArticleLibrary.All.Select(a => new SitePage("/articles/" + Uri.EscapeDataString(a.Slug), a.LastChanged));
}
```

**Watch for.**
- THE BACKEND IS NOT STARTED for this: there is no dependency injection, no
  configuration and no request. The class opens what it needs itself.
- An address starts at the site's root, with the application's name in front
  for a named one (`/orders/open/7`), and without `https://...`. Encoded or not
  is the same page, but a slash, a question mark, a hash or a percent sign that
  is part of a NAME must be encoded, which `Uri.EscapeDataString` does.
- `LastChanged` is the date the page's content changed, or null. Never the
  build's date: a search engine that finds dates wrong stops reading them.
- Return everything you know. An address of a route that is left out or in a
  signed-in area is dropped and counted. To keep one page out, do not return
  it.
- Fixed routes (`/about`) need no entry. Returning one gives that page its date.
- Return the same order for the same data, so that the built files stay the
  same.
- When two addresses open the same page (`/rooms/7` and `/rooms/blue-room`),
  return one of them, and let the site's own links use that one. The other still
  opens; it is in no sitemap and has no prerendered document.
- Pages created after the site was built are in the sitemap with the next
  release build.

**See also.** "Read the page class's data without starting the backend"; "Read
what the build says about the pages".

### Read the page class's data without starting the backend

**When you want this.** The pages are in a database or in files, and the class
that lists them has no configuration to read a connection string from.

**The shape.** The class runs in a process of its own with the backend's
assemblies and .NET runtime. Its current directory is the backend project's
folder when `BackendProjectPath` names the project, and
`AppContext.BaseDirectory` is the built backend's folder. Settings reach it as
environment variables: the build program's own, and those of
`PlatformFrontendOptions.BackendEnvironmentVariables`.

**Code.** The build program hands the connection string over:

```csharp
// Pattern
options.BackendEnvironmentVariables["ConnectionStrings__Journal"] = settings.JournalConnection;
```

and the class reads it, and lists the pages row by row:

```csharp
// Pattern
public sealed class SitePages : ISitePages
{
    /// <inheritdoc />
    public IEnumerable<SitePage> ListPages()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Journal")
            ?? throw new InvalidOperationException("ConnectionStrings__Journal is not set. The build program passes it in BackendEnvironmentVariables.");
        using var articles = new ArticleReader(connection);
        foreach (var article in articles.ReadPublished())     // by slug, so the order never changes
        {
            yield return new SitePage("/articles/" + Uri.EscapeDataString(article.Slug), article.LastChanged);
        }
    }
}
```

**Watch for.**
- The database must be reachable from the machine that builds the site.
- An exception in the class stops the build with its message and the
  developer's own part of the stack trace; so does `null` in place of a list. A
  sitemap that silently lost half the site would be worse.
- A class that waits for something that never comes is stopped after
  `SitePagesTimeLimit` (five minutes unless you set it;
  `Timeout.InfiniteTimeSpan` for no limit).
- What the class writes to the console is in the build's output.
- `yield return` keeps a long list out of memory.
- Several classes are all asked, the backend's own assembly first. An
  `internal` class is found too; an abstract or a generic one is passed over.
- With `BackendAssemblyPath` alone the backend is not built first: the assembly
  is taken as it is, and the build says when it was built.

### Check the addresses of the page class in a test

**When you want this.** A slug with a dot or a slash in it should be found by a
test, not by reading the output of a release build.

**The shape.** `SitePageAddress.Normalize` in the Core library is the same code
the build judges an address with. It returns the address in its one written
form, or null and the reason.

**Code.**

```csharp
// Pattern
[Fact]
public void ListPages_gives_addresses_a_page_can_have()
{
    //Arrange
    var problems = new List<string>();

    //Act
    foreach (var page in new SitePages().ListPages())
    {
        if (SitePageAddress.Normalize(page.Address, out var problem) == null)
        {
            problems.Add($"{page.Address}: {problem}");
        }
    }

    //Assert
    problems.Should().BeEmpty();
}
```

**Watch for.** An address whose last segment has a dot (`/articles/version-1.2`)
cannot be a page's: the backend answers such an address as a file's, so a
visitor who opens it gets a 404. Encoding the dot (`%2E`) changes nothing.
A link inside the application still leads to the page, because the router asks
nobody; it is the visitor who reloads the page or was sent the address who gets
the 404. So when names can hold a dot, give the route something else: the item's
id, a slug made without dots, or a fixed last segment behind the name
(`/articles/:slug/read`) - and make the links the same way.

## The build's report

### Read what the build says about the pages

**When you want this.** After a release build you want to know that every public
page is in the sitemap, and what to do about the ones that are not.

**The shape.** The build writes its findings to `Output`, grouped and with a
few examples of each kind, so that the report is as short for a very large site
as for a small one. Nothing in it stops the build.

**Code.** The journal of the recipes above, with nothing wrong:

```text
# Pattern
The site's pages, with 3 addresses from Journal.Content.SitePages (Journal.Content):
  the frontend: 6 for the sitemap.
  1 address was dropped: 1 of '/desk/drafts/:id', in a signed-in area.
Wrote robots.txt: 15 lines from the markings of the routes, and the address of the sitemap.
Wrote sitemap.xml, which names 1 file:
  sitemap-app.xml: 6 addresses.
```

What to do about the lines that ask for something:

| The build says | What to do |
|---|---|
| `... addresses the backend returned are left out. Correct them in ListPages, or do not return them:` | Each line has the reason: no `/` at the start, an empty or `..` segment, a dot in the last segment, an address no route takes, a redirect's, the same page twice. Correct the class. |
| `no page is known of this route with a dynamic segment` | Let `ListPages` return its pages, or mark the route: `#[sitemap(leave_out)]`, and `#[pre_render(off)]` when prerendering is on. |
| `... pages of routes without a dynamic segment are left out, because a visitor who opens the address does not get the page` | Give the route another address: its last segment has a dot, or the address belongs to `/api`, `/assets` or another application. |
| `... addresses are not used, because Sitemap and PreRender are off there` | Nothing, when that is what you want. |
| `No route table is recorded for ...` | Build every application once in Release. |
| `robots.txt keeps crawlers from ... files` | A file in `wwwroot/` or in a frontend's public folder lies below a marked address. Move it, when a public page shows it. |
| `no sitemap.xml was written, because no application has a page to list` | Look at the markings: everything is left out. |

**Watch for.** "Dropped" is not a problem: those are addresses of routes you
marked. "Left out" is: a page the class returned is not in the sitemap.

**See also.** "Know what stops the build and what it leaves behind";
AGENT-README.txt, ROBOTS.TXT AND THE SITEMAP, WHAT THE BUILD SAYS.

### Know what stops the build and what it leaves behind

**When you want this.** A release build ended with an error about the sitemap or
`robots.txt`, or you want to keep a file of your own.

**The shape.** Whatever stops the build does so before `frontend-built/` is
touched, so the site of the last good build is still whole.

| It stops | When |
|---|---|
| before anything is compiled | a setting is wrong, or `BaseUrl` is missing with the sitemap on |
| before dx is started | the backend does not build, or its page class cannot be made, fails, returns null or takes too long |
| after dx | a route enum lacks the derive, or its markings contradict each other |
| after dx | an address, complete with the site's own, has 2,048 characters or more, or the site needs more than 50,000 sitemap files: the limits of the sitemap protocol |
| after dx | `disallow` stands on a route with a dynamic first segment |
| after dx | the root application's public folder has a `robots.txt` or a `sitemap*.xml` of its own while the build writes that kind of file |

To keep a hand-written `robots.txt`, leave `RobotsTxt` off and put the file into
`wwwroot/`:

```csharp
// Pattern
var options = new PlatformFrontendOptions
{
    FrontendDirectory = "frontend",
    BackendProjectPath = "backend/Journal.Api/Journal.Api.csproj",
    // RobotsTxt stays unset: backend/Journal.Api/wwwroot/robots.txt is served.
    Sitemap = true,
    BaseUrl = "https://www.example.com/",
};
```

**Watch for.**
- With `RobotsTxt` on, the built file is served and one of the same name in
  `wwwroot/` is hidden (unless `FilePrecedence` is `WebRootWins`); the backend's
  start-up warning names the address.
- A hand-written file needs its own line `Sitemap:
  https://www.example.com/sitemap.xml`, and must not disallow `/api` or
  `/assets`.
- `WriteBuiltFile` refuses `robots.txt` and `sitemap*.xml` while the build
  writes them.
- A sitemap file is split when it reaches the protocol's limits (50,000
  addresses, or 50 MB uncompressed): the parts are `sitemap-app-2.xml` and so
  on.
- Switching a setting off removes its files with the next build.

### Report the site files from the build program

**When you want this.** The build program prints a summary of its own, or
should fail when the sitemap is suspiciously small.

**The shape.** `FrontendBuildResult.SiteFiles` holds what was written. The
files are the whole site's, so it is the same object in the result of every
application; it is null when no backend project folder was given.

**Code.**

```csharp
// Pattern
var files = built.SiteFiles;
foreach (var sitemap in files.Sitemaps)
{
    Console.WriteLine($"{Path.GetFileName(sitemap.Path)}: {sitemap.AddressCount} pages of {sitemap.ApplicationName}");
}

if (files.Sitemaps.Sum(s => s.AddressCount ?? 0) < settings.FewestPublicPages)
{
    Console.Error.WriteLine("The sitemap lists fewer pages than the site has had for a long time. Look at the page class.");
    return 1;
}
```

**Watch for.** `AddressCount` is null for a file that an earlier build wrote and
this one left as it was, because it built another application and does not know
that one's routes.

### Test the files on the running backend

**When you want this.** An end-to-end test should show that a crawler gets both
files, and that nothing the pages need is disallowed.

**The shape.** The files are ordinary files of `frontend-built/`, so any test
that hosts the backend with a built frontend can ask for them.

**Code.**

```csharp
// Pattern
[Fact]
public async Task robots_txt_names_the_sitemap_and_leaves_the_api_open()
{
    //Act
    var robots = await _client.GetStringAsync("/robots.txt", TestContext.Current.CancellationToken);
    var index = await _client.GetStringAsync("/sitemap.xml", TestContext.Current.CancellationToken);

    //Assert
    robots.Should().Contain("Sitemap: https://www.example.com/sitemap.xml");
    robots.Should().NotContain("Disallow: /api").And.NotContain("Disallow: /assets");
    index.Should().Contain("<loc>https://www.example.com/sitemap-app.xml</loc>");
}
```

**Watch for.** The files are there after a RELEASE frontend build only; run the
test where that build has been made. While the site is offline
(`app-offline.html`) they answer 503 like every built file.

**See also.** BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md, for a test host
that serves the built frontend.
