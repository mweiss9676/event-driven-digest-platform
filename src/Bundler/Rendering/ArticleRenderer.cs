using Bundler.Models;

namespace Bundler.Rendering;

class ArticleRenderer : EmailRendererBase
{
    protected override string RenderSubject(IReadOnlyList<ValidatedNotification> items)
        => $"{items.Count} new {(items.Count == 1 ? "article" : "articles")} for your teams";

    protected override string RenderBodyLine(RenderedItem item)
        => $"Read: {item.Title} — {item.Url}";
}
