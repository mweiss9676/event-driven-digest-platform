using Bundler.Models;

namespace Bundler.Parsing;

static class CsvParser
{
    public static async Task<(IReadOnlyList<PendingNotification> Rows, IReadOnlyList<ParseError> Errors)>
        ParsePendingNotificationsAsync(string path)
    {
        var lines = await File.ReadAllLinesAsync(path);
        return ParseRows(lines, path, ParsePendingNotification);
    }

    public static async Task<(IReadOnlyList<UserFavorite> Rows, IReadOnlyList<ParseError> Errors)>
        ParseUserFavoritesAsync(string path)
    {
        var lines = await File.ReadAllLinesAsync(path);
        return ParseRows(lines, path, ParseUserFavorite);
    }

    public static async Task<(IReadOnlyList<ContentItem> Rows, IReadOnlyList<ParseError> Errors)>
        ParseContentItemsAsync(string path)
    {
        var lines = await File.ReadAllLinesAsync(path);
        return ParseRows(lines, path, ParseContentItem);
    }

    private static (IReadOnlyList<T> Rows, IReadOnlyList<ParseError> Errors) ParseRows<T>(string[] lines, string path, Func<string[], Dictionary<string, int>, T> factory)
    {
        var errors = new List<ParseError>();
        var rows = new List<T>();
        if (lines.Length < 2) return (rows, errors);

        var headers = BuildHeaderMap(lines[0]);
        var fileName = Path.GetFileName(path);

        for (int i = 1; i < lines.Length; i++)
        {
            var raw = lines[i];
            if (string.IsNullOrWhiteSpace(raw)) continue;
            try
            {
                rows.Add(factory(raw.Split(','), headers));
            }
            catch (Exception ex)
            {
                errors.Add(new ParseError(fileName, i + 1, raw, ex.Message));
            }
        }

        return (rows, errors);
    }

    private static PendingNotification ParsePendingNotification(string[] cols, Dictionary<string, int> h)
        => new(ReadGuid(cols, h, "notification_id"),
               ReadGuid(cols, h, "user_id"),
               ReadCol(cols, h, "item_type"),
               ReadGuid(cols, h, "item_id"),
               ReadGuid(cols, h, "team_id"),
               ReadDto(cols, h, "created_at_utc"));

    private static UserFavorite ParseUserFavorite(string[] cols, Dictionary<string, int> h)
        => new(ReadGuid(cols, h, "user_id"),
               ReadGuid(cols, h, "team_id"),
               ReadDto(cols, h, "favorited_at_utc"));

    private static ContentItem ParseContentItem(string[] cols, Dictionary<string, int> h)
        => new(ReadGuid(cols, h, "item_id"),
               ReadCol(cols, h, "item_type"),
               ReadGuid(cols, h, "team_id"),
               ReadCol(cols, h, "title"),
               ReadDto(cols, h, "published_at_utc"),
               ReadCol(cols, h, "url"));

    private static Dictionary<string, int> BuildHeaderMap(string headerLine)
        => headerLine.Split(',')
                     .Select((name, idx) => (name.Trim(), idx))
                     .ToDictionary(t => t.Item1, t => t.idx,
                                   StringComparer.OrdinalIgnoreCase);

    private static string ReadCol(string[] cols, Dictionary<string, int> headers, string name)
    {
        if (!headers.TryGetValue(name, out var idx))
            throw new FormatException($"Missing column '{name}'");
        if (idx >= cols.Length)
            throw new FormatException($"Row too short for column '{name}'");
        return cols[idx].Trim();
    }

    private static Guid ReadGuid(string[] cols, Dictionary<string, int> headers, string name)
        => Guid.Parse(ReadCol(cols, headers, name));

    private static DateTimeOffset ReadDto(string[] cols, Dictionary<string, int> headers, string name)
        => DateTimeOffset.Parse(ReadCol(cols, headers, name),
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.RoundtripKind);
}
