namespace Bundler.Models;

record UserFavorite(
    Guid UserId,
    Guid TeamId,
    DateTimeOffset FavoritedAtUtc
);
