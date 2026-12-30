using System.Collections.Generic;
using CodeBrix.WebPlatform.FrontendBuilder.Applications;
using CodeBrix.WebPlatform.FrontendBuilder.Pages;

namespace CodeBrix.WebPlatform.FrontendBuilder.PreRendering;

/// <summary>One application whose pages this build prerenders.</summary>
/// <param name="Plan">The application.</param>
/// <param name="Binary">The name of its program: its package's.</param>
/// <param name="Site">The folder dx built its site into.</param>
/// <param name="Pages">The pages, in the order of the list of the site's pages.</param>
/// <param name="KnownWarnings">The compiler's warnings of the browser's build, which are not said again.</param>
internal sealed record PreRenderApplication(ApplicationPlan Plan, string Binary, string Site, IReadOnlyList<FrontendPage> Pages, IReadOnlyCollection<string> KnownWarnings);
