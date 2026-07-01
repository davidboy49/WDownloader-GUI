namespace Dowloader.App.Models;

public enum DownloadStatus
{
    Queued,
    FetchingInfo,
    Ready,
    Skipped,
    Downloading,
    Paused,
    Stopped,
    Completed,
    Failed
}
