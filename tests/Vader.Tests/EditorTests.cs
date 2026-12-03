using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;
using Vader.Core.Ipc;
using Vader.Protocol;
using PadConnection = Vader.Core.Ipc.PadConnection;

namespace Vader.Tests;

public sealed class EditorTests
{
    private static readonly UiTexts T = UiTexts.Polish;
    internal static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0);

    [Fact]
    public void A_profile_page_reads_the_active_slot_and_every_change_writes_it_with_one_backup_stamp()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Vibration;
        VibrationViewModel v = shell.Editors.Vibration;

        Assert.True(v.Loaded);
        v.Strength = 70;
        v.GripOn = false;

        var writes = connection.Sent.Where(r => r.Kind == RequestKind.WriteBlock).ToList();
        Assert.Equal(2, writes.Count);
        Assert.All(writes, w => Assert.Equal((1, BlockKind.Profile, "2026-12-03_12-00-00"), (w.Slot!.Value, w.Block!.Value, w.Stamp)));
        var written = new ProfileBlock(writes[1].Data!);
        Assert.Equal(70, written.VibrationStrength);
        Assert.False(written.RumbleOn);
        Assert.Equal([145], TestData.Changed(writes[0].Data!, writes[1].Data!));
    }

    [Fact]
    public void Showing_a_block_writes_nothing_and_a_refused_write_shows_the_pads_block_again()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Gyro;
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);

        connection.Results[RequestKind.WriteBlock] = ResultKind.Stale;
        int before = shell.Editors.Gyro.Sensitivity;
        shell.Editors.Gyro.Sensitivity = before + 10;

        Assert.Equal(before, shell.Editors.Gyro.Sensitivity);
        Assert.Equal(T.Profiles.Refusal(ResultKind.Stale), shell.Editors.Message);
    }

    [Fact]
    public void Steam_owning_the_pad_locks_the_profile_pages_and_play_outside_steam_asks_for_never()
    {
        var (connection, shell) = Open(steamOwns: true);

        Assert.True(shell.Editors.SteamOwnsPad);
        shell.PlayOutsideSteamCommand.Execute(null);

        Assert.Equal(SteamMode.Never, connection.Sent.Single(r => r.Kind == RequestKind.SetSteamMode).Mode);
    }

    [Fact]
    public void A_paddle_mapped_to_a_standard_key_can_get_turbo_and_its_row_says_so()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Buttons;
        KeyRow m2 = shell.Editors.Buttons.Paddles[1];
        Assert.False(m2.TurboUsable);

        m2.TargetIndex = 1;
        m2.TurboIndex = (int)TurboMode.Hold;
        m2.Rate = 15;

        var block = new ProfileBlock(connection.Stored[BlockKind.Profile]);
        Assert.Equal(4, block.KeyTarget(19));
        Assert.Equal((TurboMode.Hold, 15), block.KeyTurbo(19));
        Assert.True(m2.TurboUsable);
        Assert.Equal("Turbo: 15 naciśnięć na sekundę, gdy trzymasz.", m2.Detail);
    }

    [Fact]
    public void Moving_a_trigger_start_past_its_end_pushes_the_end_to_keep_the_pads_gap()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Sticks;
        TriggerCard rt = shell.Editors.Sticks.RightTrigger;

        rt.Start = 95;

        var block = new ProfileBlock(connection.Stored[BlockKind.Profile]);
        Assert.Equal(ProfileBlock.TriggerMinRange, block.TriggerEnd(Side.Right) - block.TriggerStart(Side.Right));
        Assert.Equal(100, rt.End);
    }

    [Fact]
    public void The_vibration_test_says_when_windows_shows_no_xbox_pad()
    {
        var rumble = new FakeRumble(answer: false);
        var (_, shell) = Open(rumble: rumble);

        shell.Editors.Vibration.TestCommand.Execute(null);

        Assert.Equal(1.0, rumble.Strength);
        Assert.Equal(T.Editor.TestNoPad, shell.Editors.Vibration.TestMessage);
    }

    [Fact]
    public void A_torn_write_is_sent_once_more_and_a_reconnect_keeps_the_first_backup_stamp()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Vibration;
        connection.NextWrites.Enqueue(ResultKind.NoReply);

        shell.Editors.Vibration.Strength = 70;

        var writes = connection.Sent.Where(r => r.Kind == RequestKind.WriteBlock).ToList();
        Assert.Equal(2, writes.Count);
        Assert.Equal(writes[0].Data, writes[1].Data);
        Assert.Equal("", shell.Editors.Message);
        Assert.Equal(70, new ProfileBlock(connection.Stored[BlockKind.Profile]).VibrationStrength);

        BridgeStatus pad = connection.State.Status!;
        connection.Push(new ServiceState(true, BridgeStatus.NoPad(SteamMode.Auto)));
        connection.Push(new ServiceState(true, pad));
        shell.Page = ShellPage.Overview;
        shell.Page = ShellPage.Vibration;
        shell.Editors.Vibration.Strength = 40;

        Assert.All(connection.Sent.Where(r => r.Kind == RequestKind.WriteBlock), w => Assert.Equal("2026-12-03_12-00-00", w.Stamp));
    }

    [Fact]
    public async Task Changes_made_while_a_write_is_under_way_survive_opening_another_profile_page()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Gyro;
        var held = new TaskCompletionSource();
        connection.HeldWrites = held;

        shell.Editors.Gyro.Sensitivity = 30;
        shell.Editors.Gyro.Sensitivity = 40;
        shell.Page = ShellPage.Vibration;
        connection.HeldWrites = null;
        held.SetResult();
        await shell.Editors.Profile.Idle;

        Assert.Equal(40, new ProfileBlock(connection.Stored[BlockKind.Profile]).GyroSensitivity);
        Assert.Equal(40, shell.Editors.Gyro.Sensitivity);
    }

    internal static (FakeConnection Connection, ShellViewModel Shell) Open(bool steamOwns = false, IRumble? rumble = null, LightServices? lights = null)
    {
        var status = new BridgeStatus(true, PadConnection.Dongle, 4, false, "7154", "0467", SteamMode.Auto, steamOwns, steamOwns, steamOwns,
            AttentionCode.None, IpcProtocol.Version, ActiveSlot: 1);
        var connection = new FakeConnection(new ServiceState(true, status));
        connection.Stored[BlockKind.Profile] = TestData.LoggedProfile();
        connection.Stored[BlockKind.Lights] = TestData.LoggedLights();
        return (connection, new ShellViewModel(connection, T, null, now: () => Now, rumble: rumble ?? new FakeRumble(answer: true), lights: lights));
    }

    private sealed class FakeRumble(bool answer) : IRumble
    {
        public double Strength { get; private set; }

        public Task<bool> PulseAsync(double strength, TimeSpan length, CancellationToken cancel)
        {
            Strength = strength;
            return Task.FromResult(answer);
        }
    }
}
