namespace Dowloader.App.Models;

public sealed class QueueSnapshotItem
{
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ThumbnailUrl { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }
    public long? EstimatedFileSizeBytes { get; set; }
    public DownloadStatus Status { get; set; } = DownloadStatus.Queued;
    public double Progress { get; set; }
    public string Speed { get; set; } = string.Empty;
    public string Eta { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int AttemptCount { get; set; }
    public string LastError { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
