using System.IO;

namespace Dowloader.App.Models;

public sealed class AppSettings
{
    public string OutputFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Dowloader");
    public int MaxDurationMinutes { get; set; } = 60;
    public int MaxConcurrentDownloads { get; set; } = 2;
    public int MetadataCacheHours { get; set; } = 24;
    public string PreferredQuality { get; set; } = "Best";
    public double SpeedLimitMbps { get; set; }
    public double MaxFileSizeGb { get; set; }
    public double MinimumFreeSpaceGb { get; set; } = 2;
    public bool AllowPlaylists { get; set; }
    public bool UseDownloadArchive { get; set; } = true;
    public string CookiesFilePath { get; set; } = string.Empty;
}
