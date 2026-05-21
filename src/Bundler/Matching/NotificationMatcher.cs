using Bundler.Models;
using Bundler.Parsing;
using Bundler.Reporting;

namespace Bundler.Matching;

record SkipEntry(SkipReason Reason, Guid NotificationId, string Detail);

static class NotificationMatcher
{
    public static (IReadOnlyList<ValidatedNotification> Validated, IReadOnlyList<SkipEntry> Skips)
        Match(
            IReadOnlyList<PendingNotification> notifications,
            IReadOnlyList<UserFavorite> favorites,
            IReadOnlyList<ContentItem> contentItems)
    {
        var favSet = new HashSet<(Guid UserId, Guid TeamId)>(
            favorites.Select(f => (f.UserId, f.TeamId)));

        var contentMap = contentItems.ToDictionary(c => c.ItemId);

        var validated = new List<ValidatedNotification>();
        var skips = new List<SkipEntry>();

        foreach (var n in notifications)
        {
            if (!contentMap.TryGetValue(n.ItemId, out var content))
            {
                skips.Add(new SkipEntry(SkipReason.OrphanContentItem, n.NotificationId,
                    $"item_id {n.ItemId} not found in content_items"));
                continue;
            }

            if (!favSet.Contains((n.UserId, n.TeamId)))
            {
                skips.Add(new SkipEntry(SkipReason.NoFavorite, n.NotificationId,
                    $"user {n.UserId} has no favorite for team {n.TeamId}"));
                continue;
            }

            validated.Add(new ValidatedNotification(n, content));
        }

        return (validated, skips);
    }
}
