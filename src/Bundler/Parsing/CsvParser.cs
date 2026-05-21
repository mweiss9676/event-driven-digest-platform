using System.Globalization;
using Bundler.Models;
using CsvHelper;
using CsvHelper.Configuration;

namespace Bundler.Parsing;

static class CsvParser
{
    // Normalises both CSV header names and C# member names so snake_case headers
    // match PascalCase properties: "notification_id" and "NotificationId" both → "notificationid".
    private static readonly CsvConfiguration Config = new(CultureInfo.InvariantCulture)
    {
        HasHeaderRecord = true,
        MissingFieldFound = null,
        HeaderValidated = null,
        PrepareHeaderForMatch = args => args.Header
            .Replace("_", "")
            .ToLowerInvariant(),
    };

    public static Task<(IReadOnlyList<PendingNotification> Rows, IReadOnlyList<ParseError> Errors)>
        ParsePendingNotificationsAsync(string path)
        => ParseAsync<PendingNotification>(path);

    public static Task<(IReadOnlyList<UserFavorite> Rows, IReadOnlyList<ParseError> Errors)>
        ParseUserFavoritesAsync(string path)
        => ParseAsync<UserFavorite>(path);

    public static Task<(IReadOnlyList<ContentItem> Rows, IReadOnlyList<ParseError> Errors)>
        ParseContentItemsAsync(string path)
        => ParseAsync<ContentItem>(path);

    private static async Task<(IReadOnlyList<T> Rows, IReadOnlyList<ParseError> Errors)>
        ParseAsync<T>(string path)
    {
        var rows = new List<T>();
        var errors = new List<ParseError>();
        var fileName = Path.GetFileName(path);

        using var reader = new StreamReader(path);
        using var csv = new CsvReader(reader, Config);

        await csv.ReadAsync();
        csv.ReadHeader();

        while (await csv.ReadAsync())
        {
            try
            {
                rows.Add(csv.GetRecord<T>()!);
            }
            catch (Exception ex)
            {
                errors.Add(new ParseError(
                    fileName,
                    csv.Context.Parser?.Row ?? 0,
                    csv.Context.Parser?.RawRecord?.Trim() ?? string.Empty,
                    ex.Message));
            }
        }

        return (rows, errors);
    }
}
