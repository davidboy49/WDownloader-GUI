using System.Globalization;

namespace Dowloader.App.Services;

public static class FileSizeFormatter
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Format(long? bytes)
    {
        if (bytes is null || bytes < 0)
        {
            return "-";
        }

        var value = (double)bytes.Value;
        var unitIndex = 0;
        while (value >= 1024 && unitIndex < Units.Length - 1)
        {
            value /= 1024;
            unitIndex += 1;
        }

        return unitIndex == 0
            ? $"{bytes.Value.ToString(CultureInfo.InvariantCulture)} {Units[unitIndex]}"
            : $"{value.ToString("0.##", CultureInfo.InvariantCulture)} {Units[unitIndex]}";
    }
}
