namespace Dowloader.App.Services;

public sealed class QueueSaveThrottle
{
    private readonly TimeSpan _minimumInterval;
    private DateTimeOffset _lastSaveAt = DateTimeOffset.MinValue;

    public QueueSaveThrottle(TimeSpan minimumInterval)
    {
        _minimumInterval = minimumInterval;
    }

    public bool ShouldSave(DateTimeOffset now)
    {
        if (now - _lastSaveAt < _minimumInterval)
        {
            return false;
        }

        _lastSaveAt = now;
        return true;
    }

    public void MarkSaved(DateTimeOffset now)
    {
        _lastSaveAt = now;
    }
}
