namespace Dowloader.App.Models;

public sealed class EngineToolStatus
{
    public string Name { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public string Version { get; init; } = "Not found";
    public bool IsBundled { get; init; }
    public bool IsAvailable => Version != "Not found";
}
