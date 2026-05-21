namespace Bundler.Models;

record ContentItem(
    Guid ItemId,
    string ItemType,
    Guid TeamId,
    string Title,
    DateTimeOffset PublishedAtUtc,
    string Url
);
