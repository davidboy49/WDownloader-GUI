using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed partial class YtDlpService
{
    private const string YtDlpWindowsReleaseUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
    private readonly EngineLocator _engineLocator = new();

    public async Task<EngineHealth> GetEngineHealthAsync(CancellationToken cancellationToken)
    {
        var ytDlpPath = _engineLocator.ResolveYtDlpPath();
        var ffmpegPath = _engineLocator.ResolveFfmpegPath();
        var health = new EngineHealth();
        health.YtDlp = new EngineToolStatus
        {
            Name = "yt-dlp",
            ExecutablePath = ytDlpPath,
            Version = await TryRunFirstLineAsync(ytDlpPath, ["--version"], cancellationToken),
            IsBundled = _engineLocator.IsBundled(ytDlpPath)
        };
        health.Ffmpeg = new EngineToolStatus
        {
            Name = "ffmpeg",
            ExecutablePath = ffmpegPath,
            Version = await TryRunFirstLineAsync(ffmpegPath, ["-version"], cancellationToken),
            IsBundled = _engineLocator.IsBundled(ffmpegPath)
        };
        health.Message = !health.YtDlp.IsAvailable || !health.Ffmpeg.IsAvailable
            ? "Add yt-dlp.exe and ffmpeg.exe to the app Tools folder or install them on PATH."
            : "Downloader tools are available.";
        return health;
    }

    public async Task<string> UpdateYtDlpAsync(CancellationToken cancellationToken)
    {
        var ytDlpPath = _engineLocator.ResolveYtDlpPath();
        if (!_engineLocator.IsBundled(ytDlpPath))
        {
            return await InstallBundledYtDlpAsync(
                $"Current yt-dlp is external ({ytDlpPath}). Installing a bundled current Windows build instead.",
                cancellationToken);
        }

        try
        {
            return await RunCaptureAsync(ytDlpPath, ["-U"], cancellationToken, includeStderrInOutput: true);
        }
        catch (InvalidOperationException ex) when (IsExternalPackageInstallMessage(ex.Message))
        {
            return await InstallBundledYtDlpAsync(
                "The detected yt-dlp was installed through Python/PyPI and cannot self-update. Installing a bundled current Windows build instead.",
                cancellationToken);
        }
    }

    public async Task<MediaMetadata> FetchMetadataAsync(string url, AppSettings settings, CancellationToken cancellationToken)
    {
        var arguments = new List<string> { "--dump-json", "--skip-download", "--no-playlist" };
        YtDlpArgumentBuilder.AddCookiesArguments(arguments, settings);
        arguments.Add(url);
        var stdout = await RunCaptureAsync(_engineLocator.ResolveYtDlpPath(), arguments, cancellationToken);
        using var document = JsonDocument.Parse(stdout);
        var root = document.RootElement;

        return new MediaMetadata
        {
            Url = url,
            Title = GetString(root, "title") ?? url,
            Platform = GetString(root, "extractor_key") ?? GetString(root, "extractor") ?? "Unknown",
            ThumbnailUrl = GetString(root, "thumbnail") ?? string.Empty,
            DurationSeconds = GetDouble(root, "duration"),
            EstimatedFileSizeBytes = GetLong(root, "filesize") ?? GetLong(root, "filesize_approx")
        };
    }

    public Process StartDownload(DownloadItem item, AppSettings settings, Action<double, string, string, string> onProgress, Action<string> onMessage)
    {
        var outputFolder = settings.OutputFolder;
        Directory.CreateDirectory(outputFolder);
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "yt-dlp",
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            },
            EnableRaisingEvents = true
        };

        foreach (var argument in YtDlpArgumentBuilder.BuildDownloadArguments(item, settings, _engineLocator.ResolveFfmpegPath()))
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.StartInfo.FileName = _engineLocator.ResolveYtDlpPath();

        process.OutputDataReceived += (_, args) => HandleDownloadLine(args.Data, onProgress, onMessage);
        process.ErrorDataReceived += (_, args) => HandleDownloadLine(args.Data, onProgress, onMessage);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private async Task<string> InstallBundledYtDlpAsync(string reason, CancellationToken cancellationToken)
    {
        var bundledPath = _engineLocator.ResolveBundledYtDlpPath();
        var toolsFolder = Path.GetDirectoryName(bundledPath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(toolsFolder);

        var tempPath = Path.Combine(toolsFolder, $"yt-dlp.{Guid.NewGuid():N}.tmp");
        try
        {
            using var httpClient = new HttpClient();
            using var response = await httpClient.GetAsync(YtDlpWindowsReleaseUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var destination = File.Create(tempPath))
            {
                await source.CopyToAsync(destination, cancellationToken);
            }

            File.Move(tempPath, bundledPath, overwrite: true);
            var version = await TryRunFirstLineAsync(bundledPath, ["--version"], cancellationToken);
            return $"{reason}{Environment.NewLine}Installed bundled yt-dlp {version} at {bundledPath}.";
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Unable to install bundled yt-dlp from {YtDlpWindowsReleaseUrl}: {ex.Message}", ex);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static async Task<string> RunCaptureAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken, bool includeStderrInOutput = false)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };

        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();
        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? $"yt-dlp exited with code {process.ExitCode}." : stderr.Trim());
        }

        if (!includeStderrInOutput || string.IsNullOrWhiteSpace(stderr))
        {
            return stdout;
        }

        return string.IsNullOrWhiteSpace(stdout) ? stderr : $"{stdout.TrimEnd()}{Environment.NewLine}{stderr}";
    }

    private static async Task<string> TryRunFirstLineAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        try
        {
            var output = await RunCaptureAsync(fileName, arguments, cancellationToken);
            return output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "Unknown";
        }
        catch
        {
            return "Not found";
        }
    }

    private static void HandleDownloadLine(string? line, Action<double, string, string, string> onProgress, Action<string> onMessage)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        var match = DownloadProgressRegex().Match(line);
        if (match.Success && double.TryParse(match.Groups["percent"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
        {
            onProgress(percent, match.Groups["speed"].Value.Trim(), match.Groups["eta"].Value.Trim(), line);
            return;
        }

        onMessage(line);
    }

    public static string TryExtractOutputPath(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return string.Empty;
        }

        var destinationMatch = DestinationRegex().Match(line);
        if (destinationMatch.Success)
        {
            return CleanOutputPath(destinationMatch.Groups["path"].Value);
        }

        var quotedPathMatch = QuotedOutputPathRegex().Match(line);
        if (quotedPathMatch.Success)
        {
            return CleanOutputPath(quotedPathMatch.Groups["path"].Value);
        }

        var alreadyDownloadedMatch = AlreadyDownloadedRegex().Match(line);
        if (alreadyDownloadedMatch.Success)
        {
            return CleanOutputPath(alreadyDownloadedMatch.Groups["path"].Value);
        }

        return string.Empty;
    }

    private static string CleanOutputPath(string value)
    {
        return value.Trim().Trim('"');
    }

    private static string? GetString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static double? GetDouble(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var value) && value.TryGetDouble(out var number) ? number : null;
    }

    private static long? GetLong(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.TryGetInt64(out var integer))
        {
            return integer;
        }

        return value.TryGetDouble(out var number) ? (long)Math.Max(0, number) : null;
    }

    private static bool IsExternalPackageInstallMessage(string message)
    {
        return message.Contains("pip", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("pypi", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("wheel", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\[download\]\s+(?<percent>\d+(?:\.\d+)?)%.*?(?:at\s+(?<speed>\S+))?.*?(?:ETA\s+(?<eta>\S+))?", RegexOptions.IgnoreCase)]
    private static partial Regex DownloadProgressRegex();

    [GeneratedRegex(@"\bDestination:\s+(?<path>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex DestinationRegex();

    [GeneratedRegex(@"\b(?:Merging formats into|Deleting original file|Moving file)\s+""(?<path>[^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex QuotedOutputPathRegex();

    [GeneratedRegex(@"^\[download\]\s+(?<path>.+?)\s+has already been downloaded$", RegexOptions.IgnoreCase)]
    private static partial Regex AlreadyDownloadedRegex();
}
