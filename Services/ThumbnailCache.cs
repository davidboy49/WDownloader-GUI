using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace Dowloader.App.Services;

public sealed class ThumbnailCache
{
    public const int DefaultMaxFiles = 1000;
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly string _thumbnailFolder;
    private readonly int _maxFiles;

    public ThumbnailCache() : this(Path.Combine(AppPaths.GetAppDataFolder(), "thumbnails"), DefaultMaxFiles)
    {
    }

    public ThumbnailCache(string thumbnailFolder, int maxFiles = DefaultMaxFiles)
    {
        _thumbnailFolder = thumbnailFolder;
        _maxFiles = Math.Max(1, maxFiles);
    }

    public string GetCachePath(string thumbnailUrl)
    {
        Directory.CreateDirectory(_thumbnailFolder);
        var extension = GetExtension(thumbnailUrl);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(thumbnailUrl.Trim()))).ToLowerInvariant();
        return Path.Combine(_thumbnailFolder, $"{hash}{extension}");
    }

    public async Task<string> GetOrCreateAsync(string thumbnailUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(thumbnailUrl) ||
            !Uri.TryCreate(thumbnailUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            return thumbnailUrl;
        }

        var cachePath = GetCachePath(thumbnailUrl);
        if (File.Exists(cachePath))
        {
            return cachePath;
        }

        try
        {
            using var response = await HttpClient.GetAsync(uri, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var output = File.Create(cachePath);
            await input.CopyToAsync(output, cancellationToken);
            Prune();
            return cachePath;
        }
        catch
        {
            return thumbnailUrl;
        }
    }

    private static string GetExtension(string thumbnailUrl)
    {
        if (Uri.TryCreate(thumbnailUrl, UriKind.Absolute, out var uri))
        {
            var extension = Path.GetExtension(uri.AbsolutePath);
            if (extension is ".jpg" or ".jpeg" or ".png" or ".webp")
            {
                return extension;
            }
        }

        return ".jpg";
    }

    public int Prune()
    {
        if (!Directory.Exists(_thumbnailFolder))
        {
            return 0;
        }

        var files = Directory.EnumerateFiles(_thumbnailFolder)
            .Select(path => new FileInfo(path))
            .Where(file => IsSupportedThumbnailExtension(file.Extension))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ToList();

        var removed = 0;
        foreach (var file in files.Skip(_maxFiles))
        {
            try
            {
                file.Delete();
                removed += 1;
            }
            catch
            {
                // Best-effort cache cleanup must not break downloads.
            }
        }

        return removed;
    }

    private static bool IsSupportedThumbnailExtension(string extension)
    {
        return extension is ".jpg" or ".jpeg" or ".png" or ".webp";
    }
}
