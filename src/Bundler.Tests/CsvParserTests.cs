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
}
