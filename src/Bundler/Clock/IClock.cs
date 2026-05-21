namespace Bundler.Clock;

interface IClock
{
    DateTimeOffset UtcNow { get; }
}
