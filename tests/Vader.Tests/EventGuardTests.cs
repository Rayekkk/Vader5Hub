using Vader.Core.Ipc;

namespace Vader.Tests;

public sealed class EventGuardTests
{
    [Fact]
    public void A_failing_subscriber_is_logged_and_does_not_reach_the_reading_loop()
    {
        var lines = new List<string>();
        var guard = new EventGuard(lines.Add);
        Action<int> handler = _ => throw new InvalidOperationException("cross-thread");
        int seen = 0;
        handler += value => seen = value;

        guard.Raise(handler, 7);
        guard.Raise(() => throw new InvalidOperationException("state"));

        Assert.Equal(2, lines.Count);
        Assert.Contains("cross-thread", lines[0], StringComparison.Ordinal);
        // A multicast event stops at the failing subscriber, as an unguarded one would.
        Assert.Equal(0, seen);
    }

    [Fact]
    public void Reports_stop_after_the_cap_but_raising_goes_on()
    {
        var lines = new List<string>();
        var guard = new EventGuard(lines.Add);
        int calls = 0;

        for (int i = 0; i < EventGuard.MaxReports + 5; i++)
        {
            guard.Raise(() =>
            {
                calls++;
                throw new InvalidOperationException();
            });
        }

        Assert.Equal(EventGuard.MaxReports, lines.Count);
        Assert.Equal(EventGuard.MaxReports + 5, calls);
    }

    [Fact]
    public void Cancellation_is_not_swallowed()
    {
        var guard = new EventGuard(_ => { });

        _ = Assert.Throws<OperationCanceledException>(() => guard.Raise(() => throw new OperationCanceledException()));
    }
}
