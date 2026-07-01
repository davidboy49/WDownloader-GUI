using System.Globalization;

namespace Dowloader.App.Services;

public static class SpeedLimitOptions
{
    public static double NormalizeMbps(double value)
    {
        return value > 0 ? Math.Round(value, 2) : 0;
    }

    public static double ParseMbps(string? value, double fallback)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? NormalizeMbps(parsed)
            : fallback;
    }

    public static string ToYtDlpRate(double megabytesPerSecond)
    {
        var normalized = NormalizeMbps(megabytesPerSecond);
        return normalized <= 0 ? string.Empty : $"{normalized.ToString("0.##", CultureInfo.InvariantCulture)}M";
    }
}
