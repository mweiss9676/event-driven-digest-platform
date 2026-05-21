using Bundler.Models;

namespace Bundler.Rendering;

class VideoRenderer : EmailRendererBase
{
    protected override string RenderSubject(IReadOnlyList<ValidatedNotification> items)
        => $"{items.Count} new {(items.Count == 1 ? "video" : "videos")} for your teams";

    protected override string RenderBodyLine(RenderedItem item)
        => $"Watch: {item.Title} — {item.Url}";
}
