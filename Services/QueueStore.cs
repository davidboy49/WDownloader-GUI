using System.IO;
using System.Text.Json;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed class QueueStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _queuePath;

    public QueueStore() : this(Path.Combine(AppPaths.GetAppDataFolder(), "queue.json"))
    {
    }

    public QueueStore(string queuePath)
    {
        _queuePath = queuePath;
    }

    public IReadOnlyList<DownloadItem> Load()
    {
        if (!File.Exists(_queuePath))
        {
            return [];
        }

        try
        {
            var snapshots = JsonSerializer.Deserialize<List<QueueSnapshotItem>>(File.ReadAllText(_queuePath)) ?? [];
            return snapshots
                .Where(snapshot => !string.IsNullOrWhiteSpace(snapshot.Url))
                .Select(ToDownloadItem)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<DownloadItem> items)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_queuePath) ?? ".");
        var snapshots = items.Select(ToSnapshot).ToList();
        File.WriteAllText(_queuePath, JsonSerializer.Serialize(snapshots, JsonOptions));
    }

    private static QueueSnapshotItem ToSnapshot(DownloadItem item)
    {
        return new QueueSnapshotItem
        {
            Url = item.Url,
            Title = item.Title,
            Platform = item.Platform,
            ThumbnailUrl = item.ThumbnailUrl,
            DurationSeconds = item.Duration?.TotalSeconds,
            EstimatedFileSizeBytes = item.EstimatedFileSizeBytes,
            Status = NormalizePersistedStatus(item.Status),
            Progress = item.Progress,
            Speed = item.Speed,
            Eta = item.Eta,
            Message = item.Message,
            AttemptCount = item.AttemptCount,
            LastError = item.LastError,
            OutputPath = item.OutputPath,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    private static DownloadItem ToDownloadItem(QueueSnapshotItem snapshot)
    {
        var item = new DownloadItem(snapshot.Url)
        {
            Title = string.IsNullOrWhiteSpace(snapshot.Title) ? "Waiting for metadata" : snapshot.Title,
            Platform = string.IsNullOrWhiteSpace(snapshot.Platform) ? "Unknown" : snapshot.Platform,
            ThumbnailUrl = snapshot.ThumbnailUrl,
            Duration = snapshot.DurationSeconds is null ? null : TimeSpan.FromSeconds(snapshot.DurationSeconds.Value),
            EstimatedFileSizeBytes = snapshot.EstimatedFileSizeBytes,
            Status = NormalizeLoadedStatus(snapshot.Status),
            Progress = snapshot.Progress,
            Speed = snapshot.Speed,
            Eta = snapshot.Eta,
            Message = snapshot.Message,
            AttemptCount = snapshot.AttemptCount,
            LastError = snapshot.LastError,
            OutputPath = snapshot.OutputPath
        };

        if (item.Status == DownloadStatus.Queued && string.IsNullOrWhiteSpace(item.Message))
        {
            item.Message = "Restored from previous session";
        }

        return item;
    }

    private static DownloadStatus NormalizePersistedStatus(DownloadStatus status)
    {
        return status switch
        {
            DownloadStatus.FetchingInfo or DownloadStatus.Downloading => DownloadStatus.Stopped,
            _ => status
        };
    }

    private static DownloadStatus NormalizeLoadedStatus(DownloadStatus status)
    {
        return status switch
        {
            DownloadStatus.FetchingInfo or DownloadStatus.Downloading => DownloadStatus.Stopped,
            _ => status
        };
    }
}
