namespace Bundler.Models;

record BundleKey(
    Guid UserId,
    string ItemType,
    DateOnly Date
);
