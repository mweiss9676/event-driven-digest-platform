using Bundler.Models;
using Bundler.Rendering;

namespace Bundler.Tests;

public class RendererTests
{
    private static readonly Guid UserId  = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid RunId   = Guid.Parse("eeeeeeee-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset When = new(2026, 5, 12, 10, 0, 0, TimeSpan.Zero);

    private static ValidatedNotification MakeNotification(string itemType, int seq = 0)
    {
        var teamId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
        var notification = new PendingNotification(
            Guid.NewGuid(), UserId, itemType, Guid.NewGuid(), teamId, When);
        var content = new ContentItem(
            notification.ItemId, itemType, teamId, $"Title {seq}", When, $"https://example.com/{seq}");
        return new ValidatedNotification(notification, content);
    }

    private static ReadyBundle MakeBundle(string itemType, int count, ReadyReason reason = ReadyReason.AgeExpired)
    {
        var items = Enumerable.Range(0, count).Select(i => MakeNotification(itemType, i)).ToList();
        var key = new BundleKey(UserId, itemType, DateOnly.FromDateTime(When.UtcDateTime));
        return new ReadyBundle(key, items, reason);
    }

    // --- ArticleRenderer ---

    [Fact]
    public void ArticleRenderer_Subject_Singular()
    {
        var renderer = RendererFactory.GetRenderer("Article");
        var payload = renderer.Render(MakeBundle("Article", 1), RunId);
        Assert.Equal("1 new article for your teams", payload.Subject);
    }

    [Fact]
    public void ArticleRenderer_Subject_Plural()
    {
        var renderer = RendererFactory.GetRenderer("Article");
        var payload = renderer.Render(MakeBundle("Article", 5), RunId);
        Assert.Equal("5 new articles for your teams", payload.Subject);
    }

    // --- RankingRenderer (distinct format) ---

    [Fact]
    public void RankingRenderer_Subject_Plural()
    {
        var renderer = RendererFactory.GetRenderer("Ranking");
        var payload = renderer.Render(MakeBundle("Ranking", 3), RunId);
        Assert.Equal("Week's rankings are in — 3 updates for your teams", payload.Subject);
    }

    [Fact]
    public void RankingRenderer_Subject_Singular()
    {
        var renderer = RendererFactory.GetRenderer("Ranking");
        var payload = renderer.Render(MakeBundle("Ranking", 1), RunId);
        Assert.Equal("Week's rankings are in — 1 update for your teams", payload.Subject);
    }

    // --- Render() payload shape ---

    [Fact]
    public void Render_PopulatesPayloadFields()
    {
        var bundle = MakeBundle("Article", 3, ReadyReason.Full);
        var payload = RendererFactory.GetRenderer("Article").Render(bundle, RunId);

        Assert.Equal(RunId,       payload.RunId);
        Assert.Equal(UserId,      payload.UserId);
        Assert.Equal("Article",   payload.ItemType);
        Assert.Equal("Full",      payload.ReadyReason);
        Assert.Equal(3,           payload.Items.Count);
        Assert.Equal("Title 0",   payload.Items[0].Title);
        Assert.Equal("https://example.com/0", payload.Items[0].Url);
    }

    // --- Body line rendering (per-type format) ---

    [Theory]
    [InlineData("Article",      "Read: Title 0 — https://example.com/0")]
    [InlineData("Video",        "Watch: Title 0 — https://example.com/0")]
    [InlineData("Photogallery", "View: Title 0 — https://example.com/0")]
    [InlineData("Ranking",      "Rankings: Title 0 — https://example.com/0")]
    public void Renderer_BodyLine_HasTypeSpecificPrefix(string itemType, string expectedBodyLine)
    {
        var payload = RendererFactory.GetRenderer(itemType).Render(MakeBundle(itemType, 1), RunId);
        Assert.Single(payload.BodyLines);
        Assert.Equal(expectedBodyLine, payload.BodyLines[0]);
    }

    [Fact]
    public void Render_BodyLines_CountMatchesItemCount()
    {
        var payload = RendererFactory.GetRenderer("Article").Render(MakeBundle("Article", 3), RunId);
        Assert.Equal(3, payload.BodyLines.Count);
    }

    // --- RendererFactory ---

    [Theory]
    [InlineData("Article")]
    [InlineData("Photogallery")]
    [InlineData("Video")]
    [InlineData("Ranking")]
    public void RendererFactory_ReturnsRenderer_ForAllKnownTypes(string itemType)
    {
        var renderer = RendererFactory.GetRenderer(itemType);
        Assert.NotNull(renderer);
    }

    [Fact]
    public void RendererFactory_Throws_ForUnknownType()
    {
        Assert.Throws<InvalidOperationException>(() => RendererFactory.GetRenderer("Unknown"));
    }

    [Fact]
    public void RendererFactory_IsCaseInsensitive()
    {
        var lower = RendererFactory.GetRenderer("article");
        var upper = RendererFactory.GetRenderer("Article");
        Assert.Same(lower, upper);
    }
}
