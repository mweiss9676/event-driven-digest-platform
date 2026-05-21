using System.Text.Json;
using System.Text.Json.Serialization;
using Bundler.Models;
using Bundler.Reporting;

namespace Bundler.Output;

static class OutputWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task<string> WriteBundleAsync(EmailPayload payload, string outputDir)
    {
        var ts = DateTimeOffset.UtcNow.ToString("yyyyMMddTHHmmssZ");
        var fileName = $"{payload.UserId}_{payload.ItemType}_{ts}.json";
        var path = Path.Combine(outputDir, fileName);
        await WriteJsonAsync(path, payload);
        return path;
    }

    public static async Task WriteRunReportAsync(RunReport report, string outputDir)
    {
        var path = Path.Combine(outputDir, "run-report.json");
        await WriteJsonAsync(path, report);
    }

    public static void PrintSummary(RunReport report)
    {
        Console.WriteLine($"Run ID       : {report.RunId}");
        Console.WriteLine($"Duration     : {report.DurationMs} ms");
        Console.WriteLine($"Notifications: {report.NotificationsRead} read, " +
                          $"{report.NotificationsParsed} parsed, " +
                          $"{report.NotificationsSkipped} skipped " +
                          $"(malformed={report.SkipsByReason.Malformed}, " +
                          $"no_favorite={report.SkipsByReason.NoFavorite}, " +
                          $"orphan={report.SkipsByReason.OrphanContentItem})");
        Console.WriteLine($"Bundles ready: {report.BundlesReady.Full + report.BundlesReady.AgeExpired} " +
                          $"(full={report.BundlesReady.Full}, age_expired={report.BundlesReady.AgeExpired})");
        Console.WriteLine($"Bundles pending: {report.BundlesPending}");
        Console.WriteLine($"Files written: {report.FilesWritten}");
    }

    private static async Task WriteJsonAsync<T>(string path, T value)
    {
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, value, JsonOptions);
    }
}
