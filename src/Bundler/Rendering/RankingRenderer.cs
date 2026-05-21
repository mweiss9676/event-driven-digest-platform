using Bundler.Models;

namespace Bundler.Rendering;

class RankingRenderer : EmailRendererBase
{
    protected override string RenderSubject(IReadOnlyList<ValidatedNotification> items)
        => $"Week's rankings are in — {items.Count} {(items.Count == 1 ? "update" : "updates")} for your teams";

    protected override string RenderBodyLine(RenderedItem item)
        => $"Rankings: {item.Title} — {item.Url}";
}
