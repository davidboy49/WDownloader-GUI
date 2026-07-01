using Dowloader.App.Services;

namespace Dowloader.App.Models;

public sealed class QueueSummary
{
    public int Total { get; init; }
    public int Queued { get; init; }
    public int Ready { get; init; }
    public int Active { get; init; }
    public int Completed { get; init; }
    public int Failed { get; init; }
    public int Skipped { get; init; }
    public long EstimatedBytes { get; init; }

    public override string ToString()
    {
        var size = EstimatedBytes > 0 ? $" | Est. {FileSizeFormatter.Format(EstimatedBytes)}" : string.Empty;
        return $"Total {Total} | Queued {Queued} | Ready {Ready} | Active {Active} | Completed {Completed} | Failed {Failed} | Skipped {Skipped}{size}";
    }
}
