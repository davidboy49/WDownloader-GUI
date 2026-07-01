namespace Dowloader.App.Services;

public static class DownloadFormatOptions
{
    public static readonly string[] QualityLabels =
    [
        "Best",
        "1080p",
        "720p",
        "480p",
        "Audio only"
    ];

    public static string Normalize(string? quality)
    {
        return QualityLabels.Contains(quality, StringComparer.OrdinalIgnoreCase) ? quality! : "Best";
    }

    public static string ToYtDlpFormat(string? quality)
    {
        return Normalize(quality) switch
        {
            "1080p" => "bv*[height<=1080]+ba/b[height<=1080]/best[height<=1080]",
            "720p" => "bv*[height<=720]+ba/b[height<=720]/best[height<=720]",
            "480p" => "bv*[height<=480]+ba/b[height<=480]/best[height<=480]",
            "Audio only" => "bestaudio/best",
            _ => "bv*+ba/best"
        };
    }
}
