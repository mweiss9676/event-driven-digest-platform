using Bundler.Models;

namespace Bundler.Rendering;

class PhotogalleryRenderer : EmailRendererBase
{
    protected override string RenderSubject(IReadOnlyList<ValidatedNotification> items)
        => $"{items.Count} new {(items.Count == 1 ? "photo gallery" : "photo galleries")} for your teams";

    protected override string RenderBodyLine(RenderedItem item)
        => $"View: {item.Title} — {item.Url}";
}
