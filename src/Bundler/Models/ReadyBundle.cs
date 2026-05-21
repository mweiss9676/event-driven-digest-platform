namespace Bundler.Models;

record ReadyBundle(
    BundleKey Key,
    IReadOnlyList<ValidatedNotification> Items,
    ReadyReason Reason
);
