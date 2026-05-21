using Bundler.Clock;
using Bundler.Models;

namespace Bundler.Bundling;

record BundleResult(
    IReadOnlyList<ReadyBundle> Ready,
    IReadOnlyList<(BundleKey Key, int Count)> Pending
);

static class BundleBuilder
{
    public static BundleResult Build(
        IReadOnlyList<ValidatedNotification> validated,
        IClock clock,
        int maxBundleSize,
        TimeSpan ageThreshold)
    {
        var groups = validated
            .GroupBy(vn => new BundleKey(
                vn.Notification.UserId,
                vn.Notification.ItemType,
                DateOnly.FromDateTime(vn.Notification.CreatedAtUtc.UtcDateTime)));

        var ready = new List<ReadyBundle>();
        var pending = new List<(BundleKey, int)>();

        foreach (var group in groups)
        {
            var items = group
                .OrderByDescending(vn => vn.Content.PublishedAtUtc)
                .Take(maxBundleSize)
                .ToList();

            var reason = Evaluate(items, clock, maxBundleSize, ageThreshold);
            if (reason is not null)
                ready.Add(new ReadyBundle(group.Key, items, reason.Value));
            else
                pending.Add((group.Key, items.Count));
        }

        return new BundleResult(ready, pending);
    }

    private static ReadyReason? Evaluate(
        List<ValidatedNotification> items,
        IClock clock,
        int maxBundleSize,
        TimeSpan ageThreshold)
    {
        if (items.Count == maxBundleSize)
            return ReadyReason.Full;

        var oldest = items.Min(vn => vn.Notification.CreatedAtUtc);
        if (clock.UtcNow - oldest > ageThreshold)
            return ReadyReason.AgeExpired;

        return null;
    }
}
