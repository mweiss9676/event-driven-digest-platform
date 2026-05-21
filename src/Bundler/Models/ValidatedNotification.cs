namespace Bundler.Models;

record ValidatedNotification(
    PendingNotification Notification,
    ContentItem Content
);
