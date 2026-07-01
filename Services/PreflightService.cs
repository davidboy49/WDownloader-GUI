using System.IO;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed class PreflightService
{
    private readonly YtDlpService _ytDlpService;

    public PreflightService() : this(new YtDlpService())
    {
    }

    public PreflightService(YtDlpService ytDlpService)
    {
        _ytDlpService = ytDlpService;
    }

    public async Task<PreflightResult> CheckAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var result = CheckOutputFolder(settings.OutputFolder);
        CheckCookiesFile(settings.CookiesFilePath, result);
        CheckOutputFreeSpace(settings.OutputFolder, settings.MinimumFreeSpaceGb, result);
        var health = await _ytDlpService.GetEngineHealthAsync(cancellationToken);

        if (!health.YtDlp.IsAvailable)
        {
            result.Errors.Add("yt-dlp is missing.");
        }

        if (!health.Ffmpeg.IsAvailable)
        {
            result.Errors.Add("ffmpeg is missing.");
        }

        return result;
    }

    public static void CheckCookiesFile(string cookiesFilePath, PreflightResult result)
    {
        if (string.IsNullOrWhiteSpace(cookiesFilePath))
        {
            return;
        }

        if (!File.Exists(cookiesFilePath))
        {
            result.Errors.Add("Cookies file does not exist.");
        }
    }

    public static PreflightResult CheckOutputFolder(string outputFolder)
    {
        var result = new PreflightResult();
        if (string.IsNullOrWhiteSpace(outputFolder))
        {
            result.Errors.Add("Output folder is empty.");
            return result;
        }

        try
        {
            Directory.CreateDirectory(outputFolder);
            var probePath = Path.Combine(outputFolder, $".dowloader-write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probePath, "ok");
            File.Delete(probePath);
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Output folder is not writable: {ex.Message}");
        }

        return result;
    }

    public static void CheckOutputFreeSpace(string outputFolder, double minimumFreeSpaceGb, PreflightResult result)
    {
        if (string.IsNullOrWhiteSpace(outputFolder) || minimumFreeSpaceGb <= 0)
        {
            return;
        }

        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(outputFolder));
            if (string.IsNullOrWhiteSpace(root))
            {
                result.Errors.Add("Output drive could not be determined.");
                return;
            }

            var drive = new DriveInfo(root);
            CheckMinimumFreeSpace(drive.AvailableFreeSpace, minimumFreeSpaceGb, result);
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Output drive free space could not be checked: {ex.Message}");
        }
    }

    public static void CheckMinimumFreeSpace(long availableBytes, double minimumFreeSpaceGb, PreflightResult result)
    {
        var requiredBytes = FreeSpaceOptions.ToBytes(minimumFreeSpaceGb);
        if (requiredBytes <= 0 || availableBytes >= requiredBytes)
        {
            return;
        }

        result.Errors.Add($"Output drive has less than {minimumFreeSpaceGb:0.##} GB free.");
    }
}
