using System.IO;
using System.Text.Json;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed class MetadataCache
{
    public const int DefaultMaxEntries = 1000;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _cachePath;
    private readonly int _maxEntries;
    private readonly Dictionary<string, MediaMetadata> _entries = new(StringComparer.OrdinalIgnoreCase);

    public MetadataCache() : this(Path.Combine(AppPaths.GetAppDataFolder(), "metadata-cache.json"), DefaultMaxEntries)
    {
    }

    public MetadataCache(string cachePath, int maxEntries = DefaultMaxEntries)
    {
        _cachePath = cachePath;
        _maxEntries = Math.Max(1, maxEntries);
        Load();
    }

    public int Count => _entries.Count;

    public bool TryGetFresh(string url, TimeSpan maxAge, out MediaMetadata metadata)
    {
        if (_entries.TryGetValue(url, out metadata!) && DateTimeOffset.UtcNow - metadata.FetchedAt <= maxAge)
        {
            return true;
        }

        metadata = new MediaMetadata();
        return false;
    }

    public void Upsert(MediaMetadata metadata)
    {
        metadata.FetchedAt = DateTimeOffset.UtcNow;
        _entries[metadata.Url] = metadata;
        Save();
    }

    private void Load()
    {
        if (!File.Exists(_cachePath))
        {
            return;
        }

        try
        {
            foreach (var entry in JsonSerializer.Deserialize<List<MediaMetadata>>(File.ReadAllText(_cachePath)) ?? [])
            {
                if (!string.IsNullOrWhiteSpace(entry.Url))
                {
                    _entries[entry.Url] = entry;
                }
            }
        }
        catch
        {
            _entries.Clear();
        }
    }

    private void Save()
    {
        var retained = _entries.Values
            .OrderByDescending(x => x.FetchedAt)
            .Take(_maxEntries)
            .ToList();
        _entries.Clear();
        foreach (var entry in retained)
        {
            _entries[entry.Url] = entry;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_cachePath) ?? ".");
        File.WriteAllText(_cachePath, JsonSerializer.Serialize(retained, JsonOptions));
    }
}
