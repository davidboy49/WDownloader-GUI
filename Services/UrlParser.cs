using System.Text.RegularExpressions;

namespace Dowloader.App.Services;

public static partial class UrlParser
{
    public static IReadOnlyList<string> ExtractDistinctUrls(string text)
    {
        return UrlRegex()
            .Matches(text)
            .Select(match => match.Value.Trim().TrimEnd('.', ',', ';', ')', ']'))
            .Where(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    [GeneratedRegex(@"https?://[^\s,""<>]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();
}
