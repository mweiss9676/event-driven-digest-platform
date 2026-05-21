using Bundler.Bundling;
using Bundler.Clock;
using Bundler.Models;

namespace Bundler.Tests;

public class BundleBuilderTests
{
    private static readonly DateTimeOffset ReferenceTime =
        new(2026, 5, 21, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset RecentTime = ReferenceTime.AddHours(-1);
    private static readonly DateTimeOffset ExpiredTime = ReferenceTime.AddHours(-25);

    private static IClock Clock => new FixedClock(ReferenceTime);
    private const int MaxSize = 5;
    private static readonly TimeSpan AgeThreshold = TimeSpan.FromHours(24);

    private static ValidatedNotification MakeNotification(
        Guid userId, string itemType, DateTimeOffset createdAt, DateTimeOffset publishedAt,
        int seq = 0)
    {
        var teamId = Guid.NewGuid();
        var notification = new PendingNotification(
            Guid.NewGuid(), userId, itemType, Guid.NewGuid(), teamId, createdAt);
        var content = new ContentItem(
            notification.ItemId, itemType, teamId, $"Title {seq}",
            publishedAt, $"https://example.com/{seq}");
        return new ValidatedNotification(notification, content);
    }

    [Fact]
    public void Bundle_IsReady_WhenFull()
    {
        var userId = Guid.NewGuid();
        var items = Enumerable.Range(0, 5)
            .Select(i => MakeNotification(userId, "Article", RecentTime, RecentTime.AddMinutes(-i), i))
            .ToList();

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        var bundle = Assert.Single(result.Ready);
        Assert.Equal(ReadyReason.Full, bundle.Reason);
        Assert.Equal(5, bundle.Items.Count);
    }

    [Fact]
    public void Bundle_IsReady_WhenAgeExpired()
    {
        var userId = Guid.NewGuid();
        var items = Enumerable.Range(0, 3)
            .Select(i => MakeNotification(userId, "Video", ExpiredTime, ExpiredTime.AddMinutes(-i), i))
            .ToList();

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        var bundle = Assert.Single(result.Ready);
        Assert.Equal(ReadyReason.AgeExpired, bundle.Reason);
    }

    [Fact]
    public void Bundle_IsPending_WhenNeitherConditionMet()
    {
        var userId = Guid.NewGuid();
        var items = Enumerable.Range(0, 3)
            .Select(i => MakeNotification(userId, "Ranking", RecentTime, RecentTime.AddMinutes(-i), i))
            .ToList();

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        Assert.Empty(result.Ready);
        Assert.Single(result.Pending);
    }

    [Fact]
    public void Bundle_TrimsToNewest_WhenOver5()
    {
        var userId = Guid.NewGuid();
        // 6 items with distinct publish times; the oldest published should be dropped
        var items = Enumerable.Range(0, 6)
            .Select(i => MakeNotification(userId, "Article", ExpiredTime,
                publishedAt: ExpiredTime.AddHours(i), seq: i))
            .ToList();

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        var bundle = Assert.Single(result.Ready);
        Assert.Equal(5, bundle.Items.Count);
        // Kept items should be the 5 with highest published_at (indices 1-5, published hours 1-5)
        var titles = bundle.Items.Select(vn => vn.Content.Title).ToHashSet();
        Assert.DoesNotContain("Title 0", titles); // oldest published, should be dropped
    }

    [Fact]
    public void Bundle_GroupsByDay()
    {
        var userId = Guid.NewGuid();
        var day1 = new DateTimeOffset(2026, 5, 11, 10, 0, 0, TimeSpan.Zero);
        var day2 = new DateTimeOffset(2026, 5, 12, 10, 0, 0, TimeSpan.Zero);

        var items = new List<ValidatedNotification>
        {
            MakeNotification(userId, "Video", day1, day1),
            MakeNotification(userId, "Video", day2, day2),
        };

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        // Two different days → two separate bundles (both age-expired under our reference time)
        Assert.Equal(2, result.Ready.Count + result.Pending.Count);
        var keys = result.Ready.Select(b => b.Key.Date)
                         .Concat(result.Pending.Select(p => p.Key.Date))
                         .ToHashSet();
        Assert.Contains(DateOnly.FromDateTime(day1.UtcDateTime), keys);
        Assert.Contains(DateOnly.FromDateTime(day2.UtcDateTime), keys);
    }

    [Fact]
    public void Bundle_IsReady_AsFull_WhenFullAndAgeExpired()
    {
        // 5 items that are also age-expired — Full should take precedence over AgeExpired.
        var userId = Guid.NewGuid();
        var items = Enumerable.Range(0, 5)
            .Select(i => MakeNotification(userId, "Article", ExpiredTime, ExpiredTime.AddMinutes(-i), i))
            .ToList();

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        var bundle = Assert.Single(result.Ready);
        Assert.Equal(ReadyReason.Full, bundle.Reason);
    }

    [Fact]
    public void Bundle_GroupsByItemType()
    {
        // Same user, same day — Article and Video notifications should produce two separate bundles.
        var userId = Guid.NewGuid();
        var items = new List<ValidatedNotification>
        {
            MakeNotification(userId, "Article", ExpiredTime, ExpiredTime),
            MakeNotification(userId, "Video",   ExpiredTime, ExpiredTime),
        };

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        Assert.Equal(2, result.Ready.Count);
        var types = result.Ready.Select(b => b.Key.ItemType).ToHashSet();
        Assert.Contains("Article", types);
        Assert.Contains("Video", types);
    }

    [Fact]
    public void Bundle_Trim_UsePublishedAt_NotCreatedAt()
    {
        // The "decoy" item has the newest created_at but the oldest published_at.
        // Trim must sort by published_at desc — so the decoy is dropped, not kept.
        var userId = Guid.NewGuid();
        var oldPublished = ExpiredTime.AddDays(-5);
        var decoy = MakeNotification(userId, "Article",
            createdAt:   RecentTime,        // newest created_at — would survive a created_at sort
            publishedAt: oldPublished,      // oldest published_at — should be trimmed
            seq: 99);

        var others = Enumerable.Range(0, 5)
            .Select(i => MakeNotification(userId, "Article",
                createdAt:   ExpiredTime,
                publishedAt: ExpiredTime.AddMinutes(i), // all newer than decoy's published_at
                seq: i))
            .ToList();

        var result = BundleBuilder.Build(others.Append(decoy).ToList(), Clock, MaxSize, AgeThreshold);

        var bundle = Assert.Single(result.Ready);
        Assert.Equal(5, bundle.Items.Count);
        Assert.DoesNotContain(bundle.Items, vn => vn.Content.Title == "Title 99");
    }

    [Fact]
    public void Bundle_IsReady_AgeExpired_WithSingleItem()
    {
        var userId = Guid.NewGuid();
        var items = new List<ValidatedNotification>
        {
            MakeNotification(userId, "Ranking", ExpiredTime, ExpiredTime),
        };

        var result = BundleBuilder.Build(items, Clock, MaxSize, AgeThreshold);

        var bundle = Assert.Single(result.Ready);
        Assert.Equal(ReadyReason.AgeExpired, bundle.Reason);
        Assert.Single(bundle.Items);
    }

    [Fact]
    public void Bundle_ReturnsEmpty_WhenInputIsEmpty()
    {
        var result = BundleBuilder.Build([], Clock, MaxSize, AgeThreshold);

        Assert.Empty(result.Ready);
        Assert.Empty(result.Pending);
    }
}
