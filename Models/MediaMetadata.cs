namespace Dowloader.App.Models;

public sealed class MediaMetadata
{
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ThumbnailUrl { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }
    public long? EstimatedFileSizeBytes { get; set; }
    public DateTimeOffset FetchedAt { get; set; } = DateTimeOffset.UtcNow;
}
