using Vader.Core.Session;
using Vader.Device;
using Vader.Service;

namespace Vader.Tests;

public sealed class HidingControlTests : IDisposable
{
    private const string Root = @"USB\VID_37D7&PID_2401\Flydigi_Vader_5_Pro";
    private const string Function = @"USB\VID_37D7&PID_2401&MI_00\7&1&0000";
    private const string Child = @"HID\VID_37D7&PID_2401&IG_00\8&1&0000";

    private readonly string folder = Directory.CreateTempSubdirectory("vader-hiding-").FullName;
    private readonly Driver driver = new();
    private readonly HidingControl hiding;
    private readonly PadScan pad = new([Root], [Function, Child]);
    private readonly PadScan none = new([], []);

    public HidingControlTests()
    {
        var setup = new HideSetup(driver, Path.Combine(folder, "hiding.json"), "Vader5HubService.exe", new ListLog(), _ => [Function, Child]);
        hiding = new HidingControl(setup);
    }

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void A_rule_is_kept_while_the_pad_is_away_and_released_when_no_longer_wanted()
    {
        hiding.Apply(true, pad, 0);
        Assert.Equal(HidingState.Held, hiding.Observe(0));

        hiding.Apply(true, none, 100);
        Assert.Equal([Function, Child], driver.BlockedInstanceIds);

        hiding.Apply(false, none, 200);
        Assert.Equal(HidingState.None, hiding.Observe(200));
        Assert.Empty(driver.BlockedInstanceIds);
        Assert.False(driver.IsActive);
    }

    [Fact]
    public void With_no_pad_a_rule_is_armed_over_the_instances_the_pad_had_last_time()
    {
        hiding.Apply(true, none, 0);
        Assert.Equal(HidingState.None, hiding.Observe(0));

        hiding.Apply(true, pad, 100);
        hiding.Apply(false, none, 200);
        Assert.Empty(driver.BlockedInstanceIds);

        hiding.Apply(true, none, 300);
        Assert.Equal(HidingState.Held, hiding.Observe(300));
        Assert.Equal([Function, Child], driver.BlockedInstanceIds);

        hiding.Apply(true, pad, 400);
        Assert.Equal([Function, Child], driver.BlockedInstanceIds);
    }

    [Fact]
    public void A_failed_attempt_is_reported_once()
    {
        driver.IsAppListInverted = true;

        hiding.Apply(true, pad, 0);

        Assert.Equal(HidingState.Failed, hiding.Observe(0));
        Assert.Equal(HidingState.None, hiding.Observe(100));
        Assert.Empty(driver.BlockedInstanceIds);
    }

    [Fact]
    public void Missing_HidHide_is_reported_until_a_later_check_finds_it()
    {
        driver.IsInstalled = false;
        hiding.Apply(true, pad, 0);

        Assert.Equal(HidingState.Missing, hiding.Observe(0));
        Assert.Equal(HidingState.Missing, hiding.Observe(SessionTimings.HideRetryMs));

        driver.IsInstalled = true;
        Assert.Equal(HidingState.Missing, hiding.Observe(SessionTimings.HideRetryMs + 1));
        Assert.Equal(HidingState.None, hiding.Observe(2 * SessionTimings.HideRetryMs));
    }

    private sealed class Driver : IHidHide
    {
        private readonly List<string> blocked = [];

        public bool IsInstalled { get; set; } = true;

        public bool IsOperational => true;

        public bool IsActive { get; set; }

        public bool IsAppListInverted { get; set; }

        public IReadOnlyList<string> BlockedInstanceIds => [.. blocked];

        public void AddBlockedInstanceId(string instanceId)
        {
            blocked.Add(instanceId);
        }

        public void RemoveBlockedInstanceId(string instanceId)
        {
            blocked.Remove(instanceId);
        }
    }
}
