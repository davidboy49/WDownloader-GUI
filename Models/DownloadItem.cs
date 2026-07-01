using System.ComponentModel;
using System.Runtime.CompilerServices;
using Dowloader.App.Services;

namespace Dowloader.App.Models;

public sealed class DownloadItem : INotifyPropertyChanged
{
    private string _title = "Waiting for metadata";
    private string _platform = "Unknown";
    private string _thumbnailUrl = string.Empty;
    private TimeSpan? _duration;
    private long? _estimatedFileSizeBytes;
    private DownloadStatus _status = DownloadStatus.Queued;
    private double _progress;
    private string _speed = string.Empty;
    private string _eta = string.Empty;
    private string _message = string.Empty;
    private int _attemptCount;
    private string _lastError = string.Empty;
    private string _outputPath = string.Empty;

    public DownloadItem(string url)
    {
        Url = url;
        Id = CreateStableId(url);
    }

    public string Id { get; }
    public string Url { get; }

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public string Platform
    {
        get => _platform;
        set => SetField(ref _platform, value);
    }

    public string ThumbnailUrl
    {
        get => _thumbnailUrl;
        set => SetField(ref _thumbnailUrl, value);
    }

    public TimeSpan? Duration
    {
        get => _duration;
        set
        {
            if (SetField(ref _duration, value))
            {
                OnPropertyChanged(nameof(DurationText));
            }
        }
    }

    public string DurationText => Duration is null ? "-" : $"{(int)Duration.Value.TotalHours:00}:{Duration.Value.Minutes:00}:{Duration.Value.Seconds:00}";

    public long? EstimatedFileSizeBytes
    {
        get => _estimatedFileSizeBytes;
        set
        {
            if (SetField(ref _estimatedFileSizeBytes, value))
            {
                OnPropertyChanged(nameof(EstimatedSizeText));
            }
        }
    }

    public string EstimatedSizeText => FileSizeFormatter.Format(EstimatedFileSizeBytes);

    public DownloadStatus Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    public double Progress
    {
        get => _progress;
        set => SetField(ref _progress, Math.Clamp(value, 0, 100));
    }

    public string Speed
    {
        get => _speed;
        set => SetField(ref _speed, value);
    }

    public string Eta
    {
        get => _eta;
        set => SetField(ref _eta, value);
    }

    public string Message
    {
        get => _message;
        set => SetField(ref _message, value);
    }

    public int AttemptCount
    {
        get => _attemptCount;
        set => SetField(ref _attemptCount, Math.Max(0, value));
    }

    public string LastError
    {
        get => _lastError;
        set => SetField(ref _lastError, value);
    }

    public string OutputPath
    {
        get => _outputPath;
        set => SetField(ref _outputPath, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private static string CreateStableId(string value)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant()));
        return Convert.ToHexString(bytes)[..16];
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
