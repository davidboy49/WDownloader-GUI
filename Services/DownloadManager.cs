using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed partial class DownloadManager
{
    private readonly YtDlpService _ytDlp = new();
    private readonly MetadataCache _cache = new();
    private readonly ThumbnailCache _thumbnailCache = new();
    private readonly QueueStore _queueStore;
    private readonly DownloadEventLog _eventLog;
    private readonly Dictionary<string, Process> _activeProcesses = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _metadataGate = new(3);
    private readonly SemaphoreSlim _metadataThrottle = new(1);
    private readonly QueueSaveThrottle _passiveSaveThrottle = new(TimeSpan.FromSeconds(2));
    private CancellationTokenSource _metadataCancellation = new();

    public ObservableCollection<DownloadItem> Items { get; } = [];

    public DownloadManager() : this(new QueueStore(), new DownloadEventLog())
    {
    }

    public DownloadManager(QueueStore queueStore, DownloadEventLog eventLog)
    {
        _queueStore = queueStore;
        _eventLog = eventLog;
        foreach (var item in _queueStore.Load())
        {
            AttachItem(item);
            Items.Add(item);
        }
    }

    public int AddUrls(string text)
    {
        var urls = UrlParser
            .ExtractDistinctUrls(text)
            .Where(url => Items.All(item => !string.Equals(item.Url, url, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var url in urls)
        {
            var item = new DownloadItem(url)
            {
                Message = "Queued"
            };
            AttachItem(item);
            Items.Add(item);
            LogEvent(item);
        }

        SaveQueue();
        return urls.Count;
    }

    public async Task FetchMetadataForQueuedAsync(AppSettings settings)
    {
        await FetchMetadataForItemsAsync(Items, settings);
    }

    public async Task FetchMetadataForItemsAsync(IEnumerable<DownloadItem> items, AppSettings settings)
    {
        _metadataCancellation.Cancel();
        _metadataCancellation.Dispose();
        _metadataCancellation = new CancellationTokenSource();
        var token = _metadataCancellation.Token;

        var tasks = GetMetadataFetchTargets(items)
            .Select(item => FetchMetadataAsync(item, settings, token));

        await Task.WhenAll(tasks);
    }

    public static IReadOnlyList<DownloadItem> GetMetadataFetchTargets(IEnumerable<DownloadItem> items)
    {
        return items
            .Where(item => item.Status is DownloadStatus.Queued or DownloadStatus.Failed)
            .DistinctBy(item => item.Id)
            .ToList();
    }

    public async Task StartSelectedOrReadyAsync(IEnumerable<DownloadItem> selectedItems, AppSettings settings)
    {
        var selected = selectedItems.ToList();
        var candidates = selected.Count > 0
            ? selected
            : Items.Where(item => item.Status is DownloadStatus.Ready or DownloadStatus.Stopped or DownloadStatus.Paused).ToList();

        using var gate = new SemaphoreSlim(Math.Max(1, settings.MaxConcurrentDownloads));
        var tasks = candidates
            .Where(item => item.Status is DownloadStatus.Ready or DownloadStatus.Stopped or DownloadStatus.Paused)
            .Select(async item =>
            {
                await gate.WaitAsync();
                try
                {
                    await DownloadAsync(item, settings);
                }
                finally
                {
                    gate.Release();
                }
            });

        await Task.WhenAll(tasks);
    }

    public void Pause(IEnumerable<DownloadItem> items)
    {
        KillActiveProcesses(items, DownloadStatus.Paused, "Paused. Start will resume from the partial file when supported.");
    }

    public void Stop(IEnumerable<DownloadItem> items)
    {
        CancelMetadataFetches();
        foreach (var item in items.ToList())
        {
            if (_activeProcesses.ContainsKey(item.Id))
            {
                KillActiveProcesses([item], DownloadStatus.Stopped, "Stopped.");
                continue;
            }

            if (item.Status is DownloadStatus.Queued or DownloadStatus.FetchingInfo or DownloadStatus.Ready)
            {
                item.Status = DownloadStatus.Stopped;
                item.Message = "Stopped.";
                SaveQueue();
                LogEvent(item);
            }
        }
    }

    public void ShutdownActiveWork()
    {
        CancelMetadataFetches();
        var activeDownloads = Items.Where(item => item.Status == DownloadStatus.Downloading).ToList();
        KillActiveProcesses(activeDownloads, DownloadStatus.Stopped, "Stopped during app shutdown.");

        foreach (var item in activeDownloads.Where(item => item.Status == DownloadStatus.Downloading))
        {
            item.Status = DownloadStatus.Stopped;
            item.Message = "Stopped during app shutdown.";
            LogEvent(item);
        }

        SaveQueue();
    }

    public void CancelMetadataFetches()
    {
        if (!_metadataCancellation.IsCancellationRequested)
        {
            _metadataCancellation.Cancel();
        }

        foreach (var item in Items.Where(item => item.Status == DownloadStatus.FetchingInfo).ToList())
        {
            item.Status = DownloadStatus.Stopped;
            item.Message = "Metadata fetch stopped.";
            LogEvent(item);
        }

        SaveQueue();
    }

    public void RemoveCompletedOrSkipped()
    {
        foreach (var item in Items.Where(item => item.Status is DownloadStatus.Completed or DownloadStatus.Skipped).ToList())
        {
            Items.Remove(item);
        }

        SaveQueue();
    }

    public int Remove(IEnumerable<DownloadItem> items)
    {
        var candidates = items.ToList();
        CancelMetadataFetchesIfNeeded(candidates);

        var removable = candidates
            .Where(item => item.Status != DownloadStatus.Downloading && !_activeProcesses.ContainsKey(item.Id))
            .ToList();

        foreach (var item in removable)
        {
            Items.Remove(item);
        }

        SaveQueue();
        return removable.Count;
    }

    public int ClearAllStopped()
    {
        CancelMetadataFetchesIfNeeded(Items);

        var removable = Items
            .Where(item => item.Status != DownloadStatus.Downloading && !_activeProcesses.ContainsKey(item.Id))
            .ToList();

        foreach (var item in removable)
        {
            Items.Remove(item);
        }

        SaveQueue();
        return removable.Count;
    }

    private void CancelMetadataFetchesIfNeeded(IEnumerable<DownloadItem> items)
    {
        if (items.Any(item => item.Status == DownloadStatus.FetchingInfo))
        {
            CancelMetadataFetches();
        }
    }

    public QueueSummary GetSummary()
    {
        return new QueueSummary
        {
            Total = Items.Count,
            Queued = Items.Count(item => item.Status == DownloadStatus.Queued),
            Ready = Items.Count(item => item.Status == DownloadStatus.Ready),
            Active = Items.Count(item => item.Status is DownloadStatus.FetchingInfo or DownloadStatus.Downloading),
            Completed = Items.Count(item => item.Status == DownloadStatus.Completed),
            Failed = Items.Count(item => item.Status == DownloadStatus.Failed),
            Skipped = Items.Count(item => item.Status == DownloadStatus.Skipped),
            EstimatedBytes = Items.Where(item => item.EstimatedFileSizeBytes is not null).Sum(item => item.EstimatedFileSizeBytes!.Value)
        };
    }

    public void Retry(IEnumerable<DownloadItem> items)
    {
        foreach (var item in items.Where(item => item.Status is DownloadStatus.Failed or DownloadStatus.Skipped or DownloadStatus.Stopped).ToList())
        {
            item.Status = DownloadStatus.Queued;
            item.Progress = 0;
            item.Speed = string.Empty;
            item.Eta = string.Empty;
            item.Message = "Queued for retry";
            LogEvent(item);
        }

        SaveQueue();
    }

    private async Task FetchMetadataAsync(DownloadItem item, AppSettings settings, CancellationToken token)
    {
        await _metadataGate.WaitAsync(token);
        try
        {
            await DispatchAsync(() =>
            {
                item.Status = DownloadStatus.FetchingInfo;
                item.Message = "Fetching metadata";
                LogEvent(item);
            });

            var cacheAge = TimeSpan.FromHours(Math.Max(1, settings.MetadataCacheHours));
            var fromCache = _cache.TryGetFresh(item.Url, cacheAge, out var metadata);
            if (!fromCache)
            {
                await ThrottleMetadataRequestAsync(token);
                metadata = await _ytDlp.FetchMetadataAsync(item.Url, settings, token);
                _cache.Upsert(metadata);
            }

            if (!string.IsNullOrWhiteSpace(metadata.ThumbnailUrl))
            {
                metadata.ThumbnailUrl = await _thumbnailCache.GetOrCreateAsync(metadata.ThumbnailUrl, token);
            }

            await DispatchAsync(() =>
            {
                if (item.Status == DownloadStatus.Stopped)
                {
                    item.Message = "Stopped.";
                    SaveQueue();
                    return;
                }

                ApplyMetadata(item, metadata, settings, fromCache);
                LogEvent(item);
                SaveQueue();
            });
        }
        catch (OperationCanceledException)
        {
            await DispatchAsync(() =>
            {
                if (item.Status == DownloadStatus.FetchingInfo)
                {
                    item.Status = DownloadStatus.Stopped;
                    item.Message = "Metadata fetch stopped.";
                    LogEvent(item);
                    SaveQueue();
                }
            });
        }
        catch (Exception ex)
        {
            await DispatchAsync(() =>
            {
                var error = CleanError(ex.Message);
                item.Status = DownloadStatus.Failed;
                item.Message = error;
                item.LastError = error;
                LogEvent(item);
                SaveQueue();
            });
        }
        finally
        {
            _metadataGate.Release();
        }
    }

    private static void ApplyMetadata(DownloadItem item, MediaMetadata metadata, AppSettings settings, bool fromCache)
    {
        item.Title = string.IsNullOrWhiteSpace(metadata.Title) ? item.Url : metadata.Title;
        item.Platform = string.IsNullOrWhiteSpace(metadata.Platform) ? "Unknown" : metadata.Platform;
        item.ThumbnailUrl = metadata.ThumbnailUrl;
        item.Duration = metadata.DurationSeconds is null ? null : TimeSpan.FromSeconds(metadata.DurationSeconds.Value);
        item.EstimatedFileSizeBytes = metadata.EstimatedFileSizeBytes;

        if (item.Duration is not null && item.Duration.Value.TotalMinutes > settings.MaxDurationMinutes)
        {
            item.Status = DownloadStatus.Skipped;
            item.Message = $"Skipped: duration exceeds {settings.MaxDurationMinutes} minutes.";
            return;
        }

        var maxFileSizeBytes = FileSizeLimitOptions.ToBytes(settings.MaxFileSizeGb);
        if (maxFileSizeBytes > 0 && item.EstimatedFileSizeBytes is not null && item.EstimatedFileSizeBytes.Value > maxFileSizeBytes)
        {
            item.Status = DownloadStatus.Skipped;
            item.Message = $"Skipped: estimated size exceeds {settings.MaxFileSizeGb:0.##} GB.";
            return;
        }

        item.Status = DownloadStatus.Ready;
        item.Message = fromCache ? "Ready from cache" : "Ready";
    }

    private async Task DownloadAsync(DownloadItem item, AppSettings settings)
    {
        await DispatchAsync(() =>
        {
            item.AttemptCount += 1;
            item.LastError = string.Empty;
            item.Status = DownloadStatus.Downloading;
            item.Message = "Starting";
            LogEvent(item);
            SaveQueue();
        });

        try
        {
            var process = _ytDlp.StartDownload(
                item,
                settings,
                (progress, speed, eta, message) => Dispatch(() =>
                {
                    item.Progress = progress;
                    item.Speed = speed;
                    item.Eta = eta;
                    item.Message = message;
                }),
                message => Dispatch(() =>
                {
                    item.Message = message;
                    var outputPath = YtDlpService.TryExtractOutputPath(message);
                    if (!string.IsNullOrWhiteSpace(outputPath))
                    {
                        item.OutputPath = outputPath;
                    }
                }));

            _activeProcesses[item.Id] = process;
            await process.WaitForExitAsync();
            _activeProcesses.Remove(item.Id);

            await DispatchAsync(() =>
            {
                if (item.Status is DownloadStatus.Paused or DownloadStatus.Stopped)
                {
                    return;
                }

                if (process.ExitCode == 0)
                {
                    item.Status = DownloadStatus.Completed;
                    item.Progress = 100;
                    item.Message = "Completed";
                    item.LastError = string.Empty;
                }
                else
                {
                    var detail = CleanError(item.Message);
                    var error = string.IsNullOrWhiteSpace(detail) || detail.Equals("Starting", StringComparison.OrdinalIgnoreCase)
                        ? $"yt-dlp exited with code {process.ExitCode}."
                        : detail;
                    item.Status = DownloadStatus.Failed;
                    item.Message = error;
                    item.LastError = error;
                }

                LogEvent(item);
                SaveQueue();
            });
        }
        catch (Exception ex)
        {
            await DispatchAsync(() =>
            {
                var error = CleanError(ex.Message);
                item.Status = DownloadStatus.Failed;
                item.Message = error;
                item.LastError = error;
                LogEvent(item);
                SaveQueue();
            });
        }
    }

    private void KillActiveProcesses(IEnumerable<DownloadItem> items, DownloadStatus status, string message)
    {
        foreach (var item in items.ToList())
        {
            if (_activeProcesses.TryGetValue(item.Id, out var process) && !process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                _activeProcesses.Remove(item.Id);
                item.Status = status;
                item.Message = message;
                LogEvent(item);
                SaveQueue();
            }
        }
    }

    private void AttachItem(DownloadItem item)
    {
        item.PropertyChanged += (_, _) => SaveQueueBestEffort();
    }

    private void SaveQueue()
    {
        _queueStore.Save(Items);
        _passiveSaveThrottle.MarkSaved(DateTimeOffset.UtcNow);
    }

    private void SaveQueueBestEffort()
    {
        if (_passiveSaveThrottle.ShouldSave(DateTimeOffset.UtcNow))
        {
            _queueStore.Save(Items);
        }
    }

    private void LogEvent(DownloadItem item)
    {
        _eventLog.Append(item);
    }

    private static string CleanError(string message)
    {
        return message.Replace(Environment.NewLine, " ").Trim();
    }

    private static void Dispatch(Action action)
    {
        var dispatcher = Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.Invoke(action);
    }

    private static Task DispatchAsync(Action action)
    {
        var dispatcher = Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(action).Task;
    }

    private async Task ThrottleMetadataRequestAsync(CancellationToken token)
    {
        await _metadataThrottle.WaitAsync(token);
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(750), token);
        }
        finally
        {
            _metadataThrottle.Release();
        }
    }
}
