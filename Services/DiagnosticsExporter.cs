using System.IO;
using System.IO.Compression;
using System.Text;

namespace Dowloader.App.Services;

public sealed class DiagnosticsExporter
{
    private static readonly string[] IncludedFiles =
    [
        "settings.json",
        "settings.backup.json",
        "queue.json",
        "metadata-cache.json",
        "download-events.jsonl",
        "download-events.previous.jsonl",
        "download-archive.txt"
    ];

    public string Export(string targetFolder)
    {
        Directory.CreateDirectory(targetFolder);
        var appDataFolder = AppPaths.GetAppDataFolder();
        var timestamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss");
        var bundlePath = Path.Combine(targetFolder, $"Dowloader-diagnostics-{timestamp}.zip");

        using var archive = ZipFile.Open(bundlePath, ZipArchiveMode.Create);
        foreach (var fileName in IncludedFiles)
        {
            var path = Path.Combine(appDataFolder, fileName);
            if (File.Exists(path))
            {
                archive.CreateEntryFromFile(path, fileName, CompressionLevel.Optimal);
            }
        }

        var manifest = BuildManifest(appDataFolder);
        var entry = archive.CreateEntry("manifest.txt", CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(manifest);

        return bundlePath;
    }

    private static string BuildManifest(string appDataFolder)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Dowloader diagnostics bundle");
        builder.AppendLine($"Created: {DateTimeOffset.Now:O}");
        builder.AppendLine($"App data: {appDataFolder}");
        builder.AppendLine();
        builder.AppendLine("Included files:");

        foreach (var fileName in IncludedFiles)
        {
            var path = Path.Combine(appDataFolder, fileName);
            if (!File.Exists(path))
            {
                builder.AppendLine($"- {fileName}: missing");
                continue;
            }

            var info = new FileInfo(path);
            builder.AppendLine($"- {fileName}: {info.Length} bytes, modified {info.LastWriteTime:O}");
        }

        return builder.ToString();
    }
}
