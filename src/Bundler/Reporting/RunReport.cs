namespace Bundler.Reporting;

record SkipsByReason(int Malformed, int NoFavorite, int OrphanContentItem);
record BundlesReady(int Full, int AgeExpired);

record RunReport(
    Guid RunId,
    DateTimeOffset StartedAtUtc,
    long DurationMs,
    int NotificationsRead,
    int NotificationsParsed,
    int NotificationsSkipped,
    SkipsByReason SkipsByReason,
    BundlesReady BundlesReady,
    int BundlesPending,
    int FilesWritten
);
