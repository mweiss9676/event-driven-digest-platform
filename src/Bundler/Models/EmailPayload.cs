namespace Bundler.Models;

record EmailPayload(
    Guid BundleId,
    Guid RunId,
    Guid UserId,
    string ItemType,
    DateOnly Date,
    string Subject,
    IReadOnlyList<string> BodyLines,
    IReadOnlyList<RenderedItem> Items,
    string ReadyReason,
    DateTimeOffset GeneratedAtUtc
);
