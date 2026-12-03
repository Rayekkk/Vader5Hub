namespace Vader.Core.Ipc;

// Raises a channel client's events. A subscriber that throws is logged instead of ending the client's reading loop,
// which would leave it showing a stale status with every request unanswered and no reconnect.
public sealed class EventGuard(Action<string> log)
{
    // A handler failing on every input frame would otherwise write ~500 lines a second.
    public const int MaxReports = 20;

    private int reports;

    public void Raise(Action? handler)
    {
        try
        {
            handler?.Invoke();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Report(ex);
        }
    }

    public void Raise<T>(Action<T>? handler, T value)
    {
        try
        {
            handler?.Invoke(value);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Report(ex);
        }
    }

    private void Report(Exception ex)
    {
        if (Interlocked.Increment(ref reports) <= MaxReports)
        {
            log($"event handler failed: {ex}");
        }
    }
}
