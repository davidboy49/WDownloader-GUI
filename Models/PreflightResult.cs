namespace Dowloader.App.Models;

public sealed class PreflightResult
{
    public bool IsSuccess => Errors.Count == 0;
    public List<string> Errors { get; } = [];

    public string ToStatusMessage()
    {
        return IsSuccess ? "Preflight passed." : string.Join(" ", Errors);
    }
}
