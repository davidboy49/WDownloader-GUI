using System.Globalization;

namespace Dowloader.App.Services;

public static class FreeSpaceOptions
{
    public const double DefaultMinimumGb = 2;
    public const double MaxMinimumGb = 1024;
    private const long BytesPerGb = 1024L * 1024L * 1024L;

    public static double NormalizeGb(double value)
    {
        if (value < 0)
        {
            return DefaultMinimumGb;
        }

        return Math.Min(Math.Round(value, 2), MaxMinimumGb);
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
