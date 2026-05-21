using System.Diagnostics;
using Bundler.Bundling;
using Bundler.Clock;
using Bundler.Configuration;
using Bundler.Matching;
using Bundler.Models;
using Bundler.Output;
using Bundler.Parsing;
using Bundler.Rendering;
using Bundler.Reporting;
using Microsoft.Extensions.Configuration;

var startedAt = DateTimeOffset.UtcNow;
var sw = Stopwatch.StartNew();
var runId = Guid.NewGuid();

// --- Configuration ---
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var settings = config.Get<AppSettings>() ?? new AppSettings();
IClock clock = new FixedClock(settings.ReferenceTimeUtc ?? startedAt);
var ageThreshold = TimeSpan.FromHours(settings.AgeThresholdHours);
var maxBundleSize = settings.MaxBundleSize;

// --- Paths ---
var currentWorkingDirectory = Directory.GetCurrentDirectory();
var dataDirectory = Path.GetFullPath(settings.DataDirectory, currentWorkingDirectory);
var outputDirectory = Path.GetFullPath(settings.OutputDirectory, currentWorkingDirectory);
Directory.CreateDirectory(outputDirectory);

// --- Parse CSVs in parallel ---
var notificationsTask   = CsvParser.ParsePendingNotificationsAsync(Path.Combine(dataDirectory, "pending_notifications.csv"));
var favoritesTask     = CsvParser.ParseUserFavoritesAsync(Path.Combine(dataDirectory, "user_favorites.csv"));
var contentTask = CsvParser.ParseContentItemsAsync(Path.Combine(dataDirectory, "content_items.csv"));
await Task.WhenAll(notificationsTask, favoritesTask, contentTask);

var (notifications, notificationsErrors)   = notificationsTask.Result;
var (favorites,     favoritesErrors)     = favoritesTask.Result;
var (contentItems,  contentErrors) = contentTask.Result;

var allParseErrors = notificationsErrors.Concat(favoritesErrors).Concat(contentErrors).ToList();
int notificationsRead = notifications.Count + notificationsErrors.Count;

// --- Match & Validate ---
var (validated, skips) = NotificationMatcher.Match(notifications, favorites, contentItems);

// --- Bundle ---
var bundleResult = BundleBuilder.Build(validated, clock, maxBundleSize, ageThreshold);

// --- Render & Write ---
int filesWritten = 0;
foreach (var bundle in bundleResult.Ready)
{
    var renderer = RendererFactory.GetRenderer(bundle.Key.ItemType);
    var payload = renderer.Render(bundle, runId);
    await OutputWriter.WriteBundleAsync(payload, outputDirectory);
    filesWritten++;
}

// --- Run Report ---
sw.Stop();
var skipsByReason = new SkipsByReason(
    Malformed: allParseErrors.Count,
    NoFavorite: skips.Count(s => s.Reason == SkipReason.NoFavorite),
    OrphanContentItem: skips.Count(s => s.Reason == SkipReason.OrphanContentItem));

var bundlesReady = new BundlesReady(
    Full: bundleResult.Ready.Count(b => b.Reason == ReadyReason.Full),
    AgeExpired: bundleResult.Ready.Count(b => b.Reason == ReadyReason.AgeExpired));

var report = new RunReport(
    RunId: runId,
    StartedAtUtc: startedAt,
    DurationMs: sw.ElapsedMilliseconds,
    NotificationsRead: notificationsRead,
    NotificationsParsed: notifications.Count,
    NotificationsSkipped: allParseErrors.Count + skips.Count,
    SkipsByReason: skipsByReason,
    BundlesReady: bundlesReady,
    BundlesPending: bundleResult.Pending.Count,
    FilesWritten: filesWritten);

await OutputWriter.WriteRunReportAsync(report, outputDirectory);
OutputWriter.PrintSummary(report);
