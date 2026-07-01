using Dowloader.App.Models;

namespace Dowloader.App.Services;

public static class SettingsNormalizer
{
    public const int DefaultMaxDurationMinutes = 60;
    public const int DefaultConcurrentDownloads = 2;
    public const int DefaultMetadataCacheHours = 24;
    public const int MaxConcurrentDownloads = 8;
    public const int MaxMetadataCacheHours = 720;
    public const int MaxDurationMinutes = 1440;

    public static AppSettings Normalize(AppSettings? settings)
    {
        settings ??= new AppSettings();
        settings.OutputFolder = string.IsNullOrWhiteSpace(settings.OutputFolder)
            ? new AppSettings().OutputFolder
            : settings.OutputFolder.Trim();
        settings.MaxDurationMinutes = ClampOrDefault(settings.MaxDurationMinutes, 1, MaxDurationMinutes, DefaultMaxDurationMinutes);
        settings.MaxConcurrentDownloads = ClampOrDefault(settings.MaxConcurrentDownloads, 1, MaxConcurrentDownloads, DefaultConcurrentDownloads);
        settings.MetadataCacheHours = ClampOrDefault(settings.MetadataCacheHours, 1, MaxMetadataCacheHours, DefaultMetadataCacheHours);
        settings.PreferredQuality = DownloadFormatOptions.Normalize(settings.PreferredQuality);
        settings.SpeedLimitMbps = SpeedLimitOptions.NormalizeMbps(settings.SpeedLimitMbps);
        settings.MaxFileSizeGb = FileSizeLimitOptions.NormalizeGb(settings.MaxFileSizeGb);
        settings.MinimumFreeSpaceGb = FreeSpaceOptions.NormalizeGb(settings.MinimumFreeSpaceGb);
        settings.CookiesFilePath = settings.CookiesFilePath?.Trim() ?? string.Empty;
        return settings;
    }

    public static int ParseBoundedInt(string text, int fallback, int min, int max)
    {
        return int.TryParse(text, out var value)
            ? ClampOrDefault(value, min, max, fallback)
            : fallback;
    }

    private static int ClampOrDefault(int value, int min, int max, int fallback)
    {
        if (value < min)
        {
            return fallback;
        }

        return Math.Min(value, max);
    }
}
