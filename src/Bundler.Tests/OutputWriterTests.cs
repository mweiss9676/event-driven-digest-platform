using System.Text.Json;
using Bundler.Models;
using Bundler.Output;
using Bundler.Reporting;

namespace Bundler.Tests;

public class OutputWriterTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static EmailPayload MakePayload()
    {
        var userId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
        return new EmailPayload(
            BundleId:      Guid.NewGuid(),
            RunId:         Guid.NewGuid(),
            UserId:        userId,
            ItemType:      "Article",
            Date:          new DateOnly(2026, 5, 12),
            Subject:       "3 new articles for your teams",
            BodyLines:     new[] { "Read: Title 1 — https://example.com/1" },
            Items:         new[] { new RenderedItem("Title 1", "https://example.com/1", DateTimeOffset.UtcNow) },
            ReadyReason:   "Full",
            GeneratedAtUtc: DateTimeOffset.UtcNow);
    }

    private static RunReport MakeReport() =>
        new(RunId:                  Guid.NewGuid(),
            StartedAtUtc:           DateTimeOffset.UtcNow,
            DurationMs:             42,
            NotificationsRead:      100,
            NotificationsParsed:    99,
            NotificationsSkipped:   1,
            SkipsByReason:          new SkipsByReason(1, 0, 0),
            BundlesReady:           new BundlesReady(5, 3),
            BundlesPending:         2,
            FilesWritten:           8);

    [Fact]
    public async Task WriteBundleAsync_CreatesFile()
    {
        var dir = TempDir();
        try
        {
            var path = await OutputWriter.WriteBundleAsync(MakePayload(), dir);
            Assert.True(File.Exists(path));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task WriteBundleAsync_FilenameMatchesPattern()
    {
        var dir = TempDir();
        try
        {
            var payload = MakePayload();
            var path = await OutputWriter.WriteBundleAsync(payload, dir);
            var fileName = Path.GetFileName(path);
            Assert.StartsWith($"{payload.UserId}_Article_", fileName);
            Assert.EndsWith(".json", fileName);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task WriteBundleAsync_WritesSnakeCaseJson()
    {
        var dir = TempDir();
        try
        {
            var path = await OutputWriter.WriteBundleAsync(MakePayload(), dir);
            var json = await File.ReadAllTextAsync(path);
            using var doc = JsonDocument.Parse(json);
            Assert.True(doc.RootElement.TryGetProperty("bundle_id", out _),   "expected snake_case 'bundle_id'");
            Assert.True(doc.RootElement.TryGetProperty("ready_reason", out _), "expected snake_case 'ready_reason'");
            Assert.True(doc.RootElement.TryGetProperty("generated_at_utc", out _), "expected snake_case 'generated_at_utc'");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task WriteRunReportAsync_WritesFileAtExpectedPath()
    {
        var dir = TempDir();
        try
        {
            await OutputWriter.WriteRunReportAsync(MakeReport(), dir);
            var expected = Path.Combine(dir, "run-report.json");
            Assert.True(File.Exists(expected));

            var json = await File.ReadAllTextAsync(expected);
            using var doc = JsonDocument.Parse(json);
            Assert.True(doc.RootElement.TryGetProperty("files_written", out var fw));
            Assert.Equal(8, fw.GetInt32());
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
