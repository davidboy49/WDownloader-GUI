using Dowloader.App.Models;
using System.IO;

namespace Dowloader.App.Services;

public static class YtDlpArgumentBuilder
{
    public static IReadOnlyList<string> BuildDownloadArguments(DownloadItem item, AppSettings settings, string ffmpegPath = "")
    {
        var arguments = new List<string>
        {
            "--newline",
            "--continue",
            "--no-overwrites",
            "--restrict-filenames",
            "--embed-thumbnail",
            "--merge-output-format",
            "mp4",
            settings.AllowPlaylists ? "--yes-playlist" : "--no-playlist",
            "-f",
            DownloadFormatOptions.ToYtDlpFormat(settings.PreferredQuality),
            "-P",
            settings.OutputFolder,
            "-o",
            "%(extractor_key)s/%(title).160s [%(id)s].%(ext)s"
        };

        var speedLimit = SpeedLimitOptions.ToYtDlpRate(settings.SpeedLimitMbps);
        if (!string.IsNullOrWhiteSpace(speedLimit))
        {
            arguments.Add("--limit-rate");
            arguments.Add(speedLimit);
        }

        if (settings.UseDownloadArchive)
        {
            arguments.Add("--download-archive");
            arguments.Add(Path.Combine(AppPaths.GetAppDataFolder(), "download-archive.txt"));
        }

        AddCookiesArguments(arguments, settings);
        AddFfmpegLocationArguments(arguments, ffmpegPath);
        arguments.Add(item.Url);
        return arguments;
    }

    public static void AddCookiesArguments(ICollection<string> arguments, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.CookiesFilePath))
        {
            return;
        }

        arguments.Add("--cookies");
        arguments.Add(settings.CookiesFilePath.Trim());
    }

    public static void AddFfmpegLocationArguments(ICollection<string> arguments, string ffmpegPath)
    {
        if (string.IsNullOrWhiteSpace(ffmpegPath) || !Path.IsPathFullyQualified(ffmpegPath))
        {
            return;
        }

        arguments.Add("--ffmpeg-location");
        arguments.Add(ffmpegPath);
    }
}
