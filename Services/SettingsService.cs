using System.IO;
using System.Text.Json;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public SettingsService() : this(Path.Combine(AppPaths.GetAppDataFolder(), "settings.json"))
    {
    }

    public SettingsService(string settingsPath)
    {
        _settingsPath = settingsPath;
    }

    public AppSettings Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return SettingsNormalizer.Normalize(new AppSettings());
        }

        try
        {
            return SettingsNormalizer.Normalize(JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath)));
        }
        catch
        {
            QuarantineCorruptSettings();
            return SettingsNormalizer.Normalize(new AppSettings());
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath) ?? ".");
        BackupCurrentSettings();
        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(SettingsNormalizer.Normalize(settings), JsonOptions));
    }

    private void BackupCurrentSettings()
    {
        if (!File.Exists(_settingsPath))
        {
            return;
        }

        File.Copy(_settingsPath, GetBackupPath(), overwrite: true);
    }

    private void QuarantineCorruptSettings()
    {
        if (!File.Exists(_settingsPath))
        {
            return;
        }

        var corruptPath = Path.Combine(
            Path.GetDirectoryName(_settingsPath) ?? ".",
            $"settings.corrupt-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json");

        try
        {
            File.Move(_settingsPath, corruptPath, overwrite: true);
        }
        catch
        {
            // Loading settings must keep the app usable even if quarantine fails.
        }
    }

    private string GetBackupPath()
    {
        return Path.Combine(Path.GetDirectoryName(_settingsPath) ?? ".", "settings.backup.json");
    }
}
