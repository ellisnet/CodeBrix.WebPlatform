using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Mapping;

namespace CodeBrix.WebPlatform.FrontendBuilder.Tests.SampleSite;

/// <summary>One article of the site.</summary>
[WireRequired]
public sealed class Article
{
    /// <summary>All articles.</summary>
    internal static readonly IReadOnlyList<Article> All = new[]
    {
        new Article { Id = "harbour", Title = "The harbour in winter", Text = "Three boats stayed in the water, and the ice went round them. \"Quiet\", said the harbour master & went home." },
        new Article { Id = "café-au-lait", Title = "Milk, coffee and a long morning", Text = "The kitchen window looks east, so the first cup is drunk in the sun." },
    };

    /// <summary>What its address ends with.</summary>
    public string Id { get; set; }

    /// <summary>The headline.</summary>
    public string Title { get; set; }

    /// <summary>The text.</summary>
    public string Text { get; set; }
}
