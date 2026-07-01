namespace Dowloader.App.Models;

public sealed class QueueFilter
{
    public string SearchText { get; init; } = string.Empty;
    public string Status { get; init; } = "All";

    public bool Matches(DownloadItem item)
    {
        if (!MatchesStatus(item))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var search = SearchText.Trim();
        return Contains(item.Title, search) ||
               Contains(item.Platform, search) ||
               Contains(item.Url, search) ||
               Contains(item.Message, search);
    }

    private bool MatchesStatus(DownloadItem item)
    {
        return Status switch
        {
            "All" => true,
            "Active" => item.Status is DownloadStatus.FetchingInfo or DownloadStatus.Downloading,
            "Finished" => item.Status is DownloadStatus.Completed or DownloadStatus.Skipped,
            "Problem" => item.Status is DownloadStatus.Failed or DownloadStatus.Skipped,
            _ => Enum.TryParse<DownloadStatus>(Status, out var parsed) && item.Status == parsed
        };
    }

    private static bool Contains(string value, string search)
    {
        return value.Contains(search, StringComparison.OrdinalIgnoreCase);
    }
}
