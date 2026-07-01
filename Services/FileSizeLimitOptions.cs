using System.Globalization;

namespace Dowloader.App.Services;

public static class FileSizeLimitOptions
{
    public const double MaxLimitGb = 1024;
    private const long BytesPerGb = 1024L * 1024L * 1024L;

    public static double NormalizeGb(double value)
    {
        return value <= 0 ? 0 : Math.Min(Math.Round(value, 2), MaxLimitGb);
    }

    public static double ParseGb(string? value, double fallback)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? NormalizeGb(parsed)
            : fallback;
    }

    public static long ToBytes(double gigabytes)
    {
        var normalized = NormalizeGb(gigabytes);
        return normalized <= 0 ? 0 : (long)(normalized * BytesPerGb);
    }
}
