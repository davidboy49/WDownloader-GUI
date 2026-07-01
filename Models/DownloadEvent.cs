namespace Dowloader.App.Models;

public sealed class DownloadEvent
{
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    public string Url { get; set; } = string.Empty;
    public DownloadStatus Status { get; set; }
    public string Message { get; set; } = string.Empty;
}
