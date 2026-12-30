using System.Collections.Generic;
using System.Linq;
using CodeBrix.WebPlatform.Backend;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite;

/// <summary>The data of the pages, for everybody.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/articles")]
public sealed class ArticlesController : ControllerBase
{
    /// <summary>All articles.</summary>
    [HttpGet]
    public ActionResult<List<Article>> List() => Article.All.ToList();

    /// <summary>One article.</summary>
    /// <param name="id">Its id.</param>
    [HttpGet("{id}")]
    public ActionResult<Article> Get(string id) => Article.All.FirstOrDefault(a => a.Id == id) is Article article ? article : NotFound();

    /// <summary>Which start of the backend answers; a page shows it.</summary>
    [HttpGet("/api/start")]
    public ActionResult<string> Start() => PlatformBackendStart.IsForPreRendering ? "started to prerender the pages" : "started for the visitors";
}
