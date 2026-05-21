namespace Bundler.Configuration;

class AppSettings
{
    public DateTimeOffset? ReferenceTimeUtc { get; init; }
    public int MaxBundleSize { get; init; } = 5;
    public int AgeThresholdHours { get; init; } = 24;
    public string DataDirectory { get; init; } = "data";
    public string OutputDirectory { get; init; } = "output";
}
