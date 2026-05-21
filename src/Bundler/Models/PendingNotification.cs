namespace Bundler.Models;

record PendingNotification(
    Guid NotificationId,
    Guid UserId,
    string ItemType,
    Guid ItemId,
    Guid TeamId,
    DateTimeOffset CreatedAtUtc
);
