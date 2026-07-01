using System.IO;

namespace Dowloader.App.Services;

public static class AppPaths
{
    private static string? _overrideFolder;

    public static void UseOverrideFolder(string folder)
    {
        _overrideFolder = folder;
    }

    public static string GetAppDataFolder()
    {
        var folder = _overrideFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dowloader");
        Directory.CreateDirectory(folder);
        return folder;
    }
}
