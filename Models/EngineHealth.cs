namespace Dowloader.App.Models;

public sealed class EngineHealth
{
    public EngineToolStatus YtDlp { get; set; } = new() { Name = "yt-dlp" };
    public EngineToolStatus Ffmpeg { get; set; } = new() { Name = "ffmpeg" };
    public string Message { get; set; } = string.Empty;
}
