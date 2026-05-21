namespace Bundler.Models;

record RenderedItem(
    string Title,
    string Url,
    DateTimeOffset PublishedAtUtc
);
