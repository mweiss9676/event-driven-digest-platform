using Bundler.Parsing;

namespace Bundler.Tests;

public class CsvParserTests
{
    private static string TempCsv(string content)
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task ParseNotification_ReadsValidRow()
    {
        var path = TempCsv(
            "notification_id,user_id,item_type,item_id,team_id,created_at_utc\n" +
            "e8654289-f9f2-4936-90c5-275c4127d0fd,d0cd69b4-7cd2-495f-9d43-67265a4fbc94,Article," +
            "07f64269-dc57-4436-b25f-8292b7e01b5f,22b5378b-fcfb-4856-86db-6bf3546e8c98,2026-05-12T11:07:00+00:00");
        try
        {
            var (rows, errors) = await CsvParser.ParsePendingNotificationsAsync(path);
            Assert.Empty(errors);
            Assert.Single(rows);
            Assert.Equal("Article", rows[0].ItemType);
            Assert.Equal(new DateTimeOffset(2026, 5, 12, 11, 7, 0, TimeSpan.Zero), rows[0].CreatedAtUtc);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseNotification_SkipsMalformedRow()
    {
        var path = TempCsv(
            "notification_id,user_id,item_type,item_id,team_id,created_at_utc\n" +
            "not-a-guid,d0cd69b4-7cd2-495f-9d43-67265a4fbc94,Article," +
            "07f64269-dc57-4436-b25f-8292b7e01b5f,22b5378b-fcfb-4856-86db-6bf3546e8c98,2026-05-12T11:07:00+00:00\n" +
            "e8654289-f9f2-4936-90c5-275c4127d0fd,d0cd69b4-7cd2-495f-9d43-67265a4fbc94,Article," +
            "07f64269-dc57-4436-b25f-8292b7e01b5f,22b5378b-fcfb-4856-86db-6bf3546e8c98,2026-05-12T11:07:00+00:00");
        try
        {
            var (rows, errors) = await CsvParser.ParsePendingNotificationsAsync(path);
            Assert.Single(errors);
            Assert.Single(rows);
            Assert.Equal(2, errors[0].LineNumber);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseNotification_SkipsBlankLines()
    {
        var path = TempCsv(
            "notification_id,user_id,item_type,item_id,team_id,created_at_utc\n" +
            "\n" +
            "e8654289-f9f2-4936-90c5-275c4127d0fd,d0cd69b4-7cd2-495f-9d43-67265a4fbc94,Article," +
            "07f64269-dc57-4436-b25f-8292b7e01b5f,22b5378b-fcfb-4856-86db-6bf3546e8c98,2026-05-12T11:07:00+00:00");
        try
        {
            var (rows, errors) = await CsvParser.ParsePendingNotificationsAsync(path);
            Assert.Empty(errors);
            Assert.Single(rows);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseNotification_ToleratesShuffledColumnOrder()
    {
        // Columns in a different order than the canonical CSV — parser must use header names, not positions.
        var path = TempCsv(
            "created_at_utc,item_type,notification_id,team_id,item_id,user_id\n" +
            "2026-05-12T11:07:00+00:00,Video,e8654289-f9f2-4936-90c5-275c4127d0fd," +
            "22b5378b-fcfb-4856-86db-6bf3546e8c98,07f64269-dc57-4436-b25f-8292b7e01b5f," +
            "d0cd69b4-7cd2-495f-9d43-67265a4fbc94");
        try
        {
            var (rows, errors) = await CsvParser.ParsePendingNotificationsAsync(path);
            Assert.Empty(errors);
            Assert.Single(rows);
            Assert.Equal("Video", rows[0].ItemType);
            Assert.Equal(Guid.Parse("d0cd69b4-7cd2-495f-9d43-67265a4fbc94"), rows[0].UserId);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseNotification_SkipsBadDate()
    {
        var path = TempCsv(
            "notification_id,user_id,item_type,item_id,team_id,created_at_utc\n" +
            "e8654289-f9f2-4936-90c5-275c4127d0fd,d0cd69b4-7cd2-495f-9d43-67265a4fbc94,Article," +
            "07f64269-dc57-4436-b25f-8292b7e01b5f,22b5378b-fcfb-4856-86db-6bf3546e8c98,not-a-date");
        try
        {
            var (rows, errors) = await CsvParser.ParsePendingNotificationsAsync(path);
            Assert.Empty(rows);
            Assert.Single(errors);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseNotification_ReturnsEmpty_WhenFileHasHeaderOnly()
    {
        var path = TempCsv("notification_id,user_id,item_type,item_id,team_id,created_at_utc\n");
        try
        {
            var (rows, errors) = await CsvParser.ParsePendingNotificationsAsync(path);
            Assert.Empty(rows);
            Assert.Empty(errors);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseUserFavorite_ReadsValidRow()
    {
        var path = TempCsv(
            "user_id,team_id,favorited_at_utc\n" +
            "d0cd69b4-7cd2-495f-9d43-67265a4fbc94,22b5378b-fcfb-4856-86db-6bf3546e8c98,2026-05-10T09:00:00+00:00");
        try
        {
            var (rows, errors) = await CsvParser.ParseUserFavoritesAsync(path);
            Assert.Empty(errors);
            Assert.Single(rows);
            Assert.Equal(Guid.Parse("d0cd69b4-7cd2-495f-9d43-67265a4fbc94"), rows[0].UserId);
            Assert.Equal(Guid.Parse("22b5378b-fcfb-4856-86db-6bf3546e8c98"), rows[0].TeamId);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ParseContentItem_ReadsValidRow()
    {
        var path = TempCsv(
            "item_id,item_type,team_id,title,published_at_utc,url\n" +
            "07f64269-dc57-4436-b25f-8292b7e01b5f,Ranking,22b5378b-fcfb-4856-86db-6bf3546e8c98," +
            "State Rankings Week 12,2026-05-11T08:00:00+00:00,https://www.maxpreps.com/rankings/x");
        try
        {
            var (rows, errors) = await CsvParser.ParseContentItemsAsync(path);
            Assert.Empty(errors);
            Assert.Single(rows);
            Assert.Equal("Ranking", rows[0].ItemType);
            Assert.Equal("State Rankings Week 12", rows[0].Title);
            Assert.Equal("https://www.maxpreps.com/rankings/x", rows[0].Url);
        }
        finally { File.Delete(path); }
    }
}
