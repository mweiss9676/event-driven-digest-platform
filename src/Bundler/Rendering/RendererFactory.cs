namespace Bundler.Rendering;

static class RendererFactory
{
    private static readonly Dictionary<string, EmailRendererBase> Renderers =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Article"]      = new ArticleRenderer(),
            ["Photogallery"] = new PhotogalleryRenderer(),
            ["Video"]        = new VideoRenderer(),
            ["Ranking"]      = new RankingRenderer(),
        };

    public static EmailRendererBase GetRenderer(string itemType)
    {
        if (!Renderers.TryGetValue(itemType, out var renderer))
            throw new InvalidOperationException($"No renderer registered for item_type '{itemType}'");
        return renderer;
    }
}
