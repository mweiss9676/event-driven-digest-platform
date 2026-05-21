using Bundler.Matching;
using Bundler.Models;
using Bundler.Reporting;

namespace Bundler.Tests;

public class NotificationMatcherTests
{
    private static readonly Guid UserId   = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid TeamId   = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    private static readonly Guid ItemId   = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
    private static readonly Guid NotifId  = Guid.Parse("dddddddd-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset When = new(2026, 5, 12, 10, 0, 0, TimeSpan.Zero);

    private static PendingNotification MakeNotification(
        Guid? notifId = null, Guid? userId = null, Guid? teamId = null, Guid? itemId = null)
        => new(notifId ?? NotifId, userId ?? UserId, "Article", itemId ?? ItemId, teamId ?? TeamId, When);

    private static ContentItem MakeContent(Guid? itemId = null, Guid? teamId = null)
        => new(itemId ?? ItemId, "Article", teamId ?? TeamId, "Test Title", When, "https://example.com");

    private static UserFavorite MakeFavorite(Guid? userId = null, Guid? teamId = null)
        => new(userId ?? UserId, teamId ?? TeamId, When);

    [Fact]
    public void Match_ValidatesNotification_WhenBothChecksPass()
    {
        var notifications = new[] { MakeNotification() };
        var favorites     = new[] { MakeFavorite() };
        var content       = new[] { MakeContent() };

        var (validated, skips) = NotificationMatcher.Match(notifications, favorites, content);

        Assert.Single(validated);
        Assert.Empty(skips);
        Assert.Equal(ItemId, validated[0].Content.ItemId);
    }

    [Fact]
    public void Match_SkipsOrphan_WhenContentItemMissing()
    {
        var notifications = new[] { MakeNotification() };
        var favorites     = new[] { MakeFavorite() };
        var content       = Array.Empty<ContentItem>();

        var (validated, skips) = NotificationMatcher.Match(notifications, favorites, content);

        Assert.Empty(validated);
        Assert.Single(skips);
        Assert.Equal(SkipReason.OrphanContentItem, skips[0].Reason);
        Assert.Equal(NotifId, skips[0].NotificationId);
    }

    [Fact]
    public void Match_SkipsNoFavorite_WhenUserTeamPairAbsent()
    {
        var otherTeam = Guid.NewGuid();
        var notifications = new[] { MakeNotification() };
        var favorites     = new[] { MakeFavorite(teamId: otherTeam) }; // favorite is for a different team
        var content       = new[] { MakeContent() };

        var (validated, skips) = NotificationMatcher.Match(notifications, favorites, content);

        Assert.Empty(validated);
        Assert.Single(skips);
        Assert.Equal(SkipReason.NoFavorite, skips[0].Reason);
    }

    [Fact]
    public void Match_OrphanTakesPrecedenceOverNoFavorite()
    {
        // Notification has no content item AND no favorite — should be OrphanContentItem, not NoFavorite.
        var notifications = new[] { MakeNotification() };
        var favorites     = Array.Empty<UserFavorite>();
        var content       = Array.Empty<ContentItem>();

        var (validated, skips) = NotificationMatcher.Match(notifications, favorites, content);

        Assert.Empty(validated);
        Assert.Single(skips);
        Assert.Equal(SkipReason.OrphanContentItem, skips[0].Reason);
    }

    [Fact]
    public void Match_HandlesAllThreeOutcomes_InOneBatch()
    {
        var validNotifId  = Guid.NewGuid();
        var orphanNotifId = Guid.NewGuid();
        var noFavNotifId  = Guid.NewGuid();
        var orphanItemId  = Guid.NewGuid();
        var noFavUserId   = Guid.NewGuid();

        var notifications = new[]
        {
            MakeNotification(notifId: validNotifId),
            MakeNotification(notifId: orphanNotifId, itemId: orphanItemId),
            MakeNotification(notifId: noFavNotifId,  userId: noFavUserId),
        };
        var favorites = new[] { MakeFavorite() };           // only covers UserId/TeamId
        var content   = new[] { MakeContent() };            // only covers ItemId

        var (validated, skips) = NotificationMatcher.Match(notifications, favorites, content);

        Assert.Single(validated);
        Assert.Equal(2, skips.Count);
        Assert.Contains(skips, s => s.Reason == SkipReason.OrphanContentItem);
        Assert.Contains(skips, s => s.Reason == SkipReason.NoFavorite);
    }

    [Fact]
    public void Match_ReturnsEmpty_WhenAllInputsEmpty()
    {
        var (validated, skips) = NotificationMatcher.Match(
            Array.Empty<PendingNotification>(),
            Array.Empty<UserFavorite>(),
            Array.Empty<ContentItem>());

        Assert.Empty(validated);
        Assert.Empty(skips);
    }
}
