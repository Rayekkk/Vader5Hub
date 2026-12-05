using Vader.Core;
using Vader.Device;

namespace Vader.Tests;

public sealed class HideLeaseTests : IDisposable
{
    private const string Root = @"USB\VID_37D7&PID_2401\Flydigi_Vader_5_Pro";
    private const string Function = @"USB\VID_37D7&PID_2401&MI_00\7&1&0000";
    private const string Child = @"HID\VID_37D7&PID_2401&IG_00\8&1&0000";
    private const string NewChild = @"HID\VID_37D7&PID_2401&IG_01\8&2&0000";
    private const string CommandChannel = @"HID\VID_37D7&PID_2401&MI_01\8&3&0000";
    private const string Foreign = @"HID\VID_045E&PID_02FF&IG_00\9&1&0000";
    private const string App = @"C:\Program Files\Vader\Vader5HubService.exe";

    private readonly string folder = Directory.CreateTempSubdirectory("vader-hide-").FullName;
    private readonly FakeHidHide hidHide = new();
    private readonly ListLog log = new();
    private readonly List<string> tree = [Function, Child, CommandChannel];

    private string JournalPath => Path.Combine(folder, "hiding.json");

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void Create_hides_the_xinput_side_and_dispose_restores_the_previous_state()
    {
        using (var lease = HideLease.Create(Setup(), Root))
        {
            Assert.True(hidHide.IsActive);
            Assert.Equal([Function, Child], hidHide.Blocked);
            Assert.True(File.Exists(JournalPath));
            Assert.Equal(Root, lease.Root);
        }
        Assert.False(hidHide.IsActive);
        Assert.Empty(hidHide.Blocked);
        Assert.False(File.Exists(JournalPath));
    }

    [Fact]
    public void Arm_covers_every_XInput_child_the_pad_has_had()
    {
        Assert.Null(HideLease.Arm(Setup()));
        using (var lease = HideLease.Create(Setup(), Root))
        {
            lease.Extend([Function, NewChild]);
        }
        Assert.Empty(hidHide.Blocked);

        using (var armed = HideLease.Arm(Setup()))
        {
            Assert.NotNull(armed);
            Assert.Equal(Root, armed.Root);
            Assert.Equal([Function, Child, NewChild], hidHide.Blocked);
        }
        Assert.Empty(hidHide.Blocked);
    }

    [Fact]
    public void Rules_and_settings_that_existed_before_are_kept()
    {
        hidHide.IsActive = true;
        hidHide.Blocked.AddRange([Foreign, Child]);
        using (HideLease.Create(Setup(), Root))
        {
            Assert.Equal([Foreign, Child, Function], hidHide.Blocked);
        }
        Assert.True(hidHide.IsActive);
        Assert.Equal([Foreign, Child], hidHide.Blocked);
    }

    [Fact]
    public void Inactive_rules_of_other_programs_are_not_brought_into_force()
    {
        hidHide.Blocked.Add(Foreign);
        Assert.Throws<IOException>(() => HideLease.Create(Setup(), Root));
        Assert.False(hidHide.IsActive);
        Assert.Equal([Foreign], hidHide.Blocked);
        Assert.False(File.Exists(JournalPath));
    }

    [Fact]
    public void An_inverted_list_or_a_missing_driver_is_reported_and_left_alone()
    {
        hidHide.IsAppListInverted = true;
        Assert.Throws<IOException>(() => HideLease.CheckAvailable(hidHide));
        Assert.Throws<IOException>(() => HideLease.Create(Setup(), Root));
        hidHide.IsAppListInverted = false;
        hidHide.IsOperational = false;
        Assert.Throws<IOException>(() => HideLease.CheckAvailable(hidHide));
        Assert.Empty(hidHide.Blocked);
    }

    [Fact]
    public void A_change_the_driver_does_not_confirm_is_rolled_back()
    {
        hidHide.IgnoreAdds = true;
        Assert.Throws<IOException>(() => HideLease.Create(Setup(), Root));
        Assert.False(hidHide.IsActive);
        Assert.False(File.Exists(JournalPath));
    }

    [Fact]
    public void A_new_ig_child_joins_the_rule_and_leaves_with_it()
    {
        using (var lease = HideLease.Create(Setup(), Root))
        {
            Assert.False(lease.Covers([Function, NewChild]));
            lease.Extend([Function, NewChild, CommandChannel]);
            Assert.True(lease.Covers([Function, NewChild]));
            Assert.Equal([Function, Child, NewChild], hidHide.Blocked);
        }
        Assert.Empty(hidHide.Blocked);
        Assert.False(hidHide.IsActive);
    }

    [Fact]
    public void A_rule_left_by_a_crash_is_removed_on_the_next_start()
    {
        hidHide.Blocked.Add(Child);
        var crashed = HideLease.Create(Setup(), Root);
        crashed.Extend([NewChild]);
        Assert.Throws<IOException>(() => HideLease.Create(Setup(), Root));

        HideLease.Recover(Setup());

        Assert.Equal([Child], hidHide.Blocked);
        Assert.False(hidHide.IsActive);
        Assert.False(File.Exists(JournalPath));
        HideLease.Recover(Setup());
    }

    [Fact]
    public void A_damaged_journal_is_moved_aside_without_touching_hidhide()
    {
        hidHide.IsActive = true;
        hidHide.Blocked.Add(Function);
        File.WriteAllText(JournalPath, "{\"Root\":\"USB\\\\VID_37D7&PI");

        HideLease.Recover(Setup());

        Assert.False(File.Exists(JournalPath));
        Assert.True(File.Exists(JournalPath + ".damaged"));
        Assert.Equal([Function], hidHide.Blocked);
        Assert.Contains(log.Lines, line => line.Contains("Damaged", StringComparison.Ordinal));
        using var lease = HideLease.Create(Setup(), Root);
    }

    [Fact]
    public void A_journal_of_another_installation_is_refused()
    {
        _ = HideLease.Create(Setup(), Root);

        Assert.Throws<IOException>(() => HideLease.Recover(Setup(@"D:\Elsewhere\Vader5HubService.exe")));

        Assert.True(File.Exists(JournalPath));
        Assert.Equal([Function, Child], hidHide.Blocked);
        Assert.True(hidHide.IsActive);
    }

    [Fact]
    public void A_journal_that_would_unhide_other_devices_is_refused()
    {
        File.WriteAllText(JournalPath, $$"""
            {"AppPath":{{Json(App)}},"Root":{{Json(Root)}},"Instances":[{{Json(Function)}}],
             "AddedInstances":[{{Json(Foreign)}}],"Activated":true,"InitialBlocked":[]}
            """);
        hidHide.Blocked.Add(Foreign);

        Assert.Throws<IOException>(() => HideLease.Recover(Setup()));

        Assert.Equal([Foreign], hidHide.Blocked);
    }

    private HideSetup Setup(string app = App)
    {
        return new HideSetup(hidHide, JournalPath, app, log, _ => tree);
    }

    private static string Json(string text)
    {
        return System.Text.Json.JsonSerializer.Serialize(text);
    }

    private sealed class FakeHidHide : IHidHide
    {
        public List<string> Blocked { get; } = [];

        public bool IgnoreAdds { get; set; }

        public bool IsInstalled => true;

        public bool IsOperational { get; set; } = true;

        public bool IsActive { get; set; }

        public bool IsAppListInverted { get; set; }

        public IReadOnlyList<string> BlockedInstanceIds => Blocked.ToArray();

        public void AddBlockedInstanceId(string instanceId)
        {
            if (!IgnoreAdds && !Blocked.Contains(instanceId, StringComparer.OrdinalIgnoreCase))
            {
                Blocked.Add(instanceId);
            }
        }

        public void RemoveBlockedInstanceId(string instanceId)
        {
            Blocked.RemoveAll(id => string.Equals(id, instanceId, StringComparison.OrdinalIgnoreCase));
        }
    }

    private sealed class ListLog : ILog
    {
        public List<string> Lines { get; } = [];

        public void Write(string message)
        {
            Lines.Add(message);
        }
    }
}
