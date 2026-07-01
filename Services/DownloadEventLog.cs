using System.IO;
using System.Text.Json;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed class DownloadEventLog
{
    public const long DefaultMaxBytes = 5L * 1024L * 1024L;
    private readonly string _logPath;
    private readonly long _maxBytes;

    public DownloadEventLog() : this(Path.Combine(AppPaths.GetAppDataFolder(), "download-events.jsonl"), DefaultMaxBytes)
    {
    }

    public DownloadEventLog(string logPath, long maxBytes = DefaultMaxBytes)
    {
        _logPath = logPath;
        _maxBytes = Math.Max(1, maxBytes);
    }

    public void Append(DownloadItem item)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_logPath) ?? ".");
            RotateIfNeeded();
            var entry = new DownloadEvent
            {
                Url = item.Url,
                Status = item.Status,
                Message = item.Message
            };
            File.AppendAllText(_logPath, JsonSerializer.Serialize(entry) + Environment.NewLine);
        }
        catch
        {
            // Download state should not fail because diagnostic logging is temporarily unavailable.
        }
    }

    private void RotateIfNeeded()
    {
        if (!File.Exists(_logPath) || new FileInfo(_logPath).Length < _maxBytes)
        {
            return;
        }

        var previousPath = Path.Combine(Path.GetDirectoryName(_logPath) ?? ".", "download-events.previous.jsonl");
        File.Move(_logPath, previousPath, overwrite: true);
    }
}
