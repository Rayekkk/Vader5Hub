using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;
using PadConnection = Vader.Core.Ipc.PadConnection;

namespace Vader.Tests;

public sealed class PageViewModelTests
{
    private static readonly UiTexts T = UiTexts.Polish;
    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0);

    [Fact]
    public async Task Renaming_reads_the_profile_and_writes_it_back_with_only_the_new_name_and_a_backup_stamp()
    {
        var (connection, shell) = Open();
        connection.Titles[1] = "Stary";
        SlotItem slot = shell.Slots[1];
        shell.Profiles.StartRenameCommand.Execute(slot);
        slot.Draft = "  FPS ";

        await shell.Profiles.SaveRenameCommand.ExecuteAsync(slot);

        Request write = connection.Sent.Single(r => r.Kind == RequestKind.WriteBlock);
        Assert.Equal(1, write.Slot);
        Assert.Equal(BlockKind.Profile, write.Block);
        Assert.Equal("FPS", ProfileTitle.Read(write.Data));
        Assert.Equal("2026-12-03_12-00-00", write.Stamp);
        Assert.Equal("FPS", slot.Title);
        Assert.False(slot.Renaming);
        Assert.Equal(T.Profiles.Renamed, shell.Profiles.Message);
    }

    [Fact]
    public async Task A_refused_rename_keeps_the_editor_open_and_says_why()
    {
        var (connection, shell) = Open();
        connection.Results[RequestKind.WriteBlock] = ResultKind.NotActive;
        SlotItem slot = shell.Slots[1];
        shell.Profiles.StartRenameCommand.Execute(slot);
        slot.Draft = "FPS";

        await shell.Profiles.SaveRenameCommand.ExecuteAsync(slot);

        Assert.True(slot.Renaming);
        Assert.Equal(T.Profiles.Results[ResultKind.NotActive], shell.Profiles.Message);
    }

    [Fact]
    public async Task Backups_list_one_row_per_slot_newest_first_and_restore_every_block_of_the_row()
    {
        var (connection, shell) = Open();
        connection.Backups.Add(new Backup(Now.AddHours(-2), [new BackupSlot(1, "p", "l", null)]));
        connection.Backups.Add(new Backup(Now.AddDays(-1), [new BackupSlot(2, "p", null, null)]));
        shell.Page = ShellPage.Profiles;

        Assert.Equal(["Dziś, 10:00", "Wczoraj, 12:00"], shell.Profiles.Backups.Select(b => b.When));
        Assert.Equal("2 · Profil 2: ustawienia i podświetlenie", shell.Profiles.Backups[0].What);
        Assert.Equal("Ostatnia kopia: dziś, 10:00", shell.Slots[1].Note);
        Assert.Equal(T.Profiles.NoBackup, shell.Slots[0].Note);

        BackupItem row = shell.Profiles.Backups[0];
        shell.Profiles.AskRestoreCommand.Execute(row);
        Assert.True(row.Confirming);
        await shell.Profiles.RestoreCommand.ExecuteAsync(row);

        var restores = connection.Sent.Where(r => r.Kind == RequestKind.RestoreBackup).ToList();
        Assert.Equal([BlockKind.Profile, BlockKind.Lights], restores.Select(r => r.Block!.Value));
        Assert.All(restores, r => Assert.Equal("2026-12-03_10-00-00", r.Stamp));
    }

    [Fact]
    public void Settings_show_the_pads_values_and_a_change_sends_its_code()
    {
        var (connection, shell) = Open();
        // A real pad, from Space Station's log.
        connection.Hardware = new HardwareSettings(0xFB, 0x72, 0x01, 0x00, 15, 0, 2, 17);
        shell.Page = ShellPage.Settings;
        HardwareViewModel h = shell.Hardware;

        Assert.True(h.Loaded);
        Assert.Equal(2, h.Precision.Index);
        Assert.Equal(1, h.Sensitivity.Index);
        Assert.Equal(2, h.Sleep.Index);
        Assert.True(h.Debounce.IsOn && h.Calibration.IsOn && h.Rebound.IsOn);
        Assert.False(h.FastSwap.IsOn);

        h.Sleep.Index = 5;
        h.FastSwap.IsOn = true;

        var changes = connection.Sent.Where(r => r.Kind == RequestKind.ChangeHardware).ToList();
        Assert.Equal((HardwareSetting.Sleep, 0), (changes[0].Setting!.Value, changes[0].Value!.Value));
        Assert.Equal((HardwareSetting.FastSwap, 1), (changes[1].Setting!.Value, changes[1].Value!.Value));
    }

    [Fact]
    public void The_test_page_watches_input_only_while_open_and_shows_what_is_held()
    {
        var (connection, shell) = Open();
        shell.Page = ShellPage.Test;
        connection.Feed(new InputSnapshot(new InputReport(0, 32767, -32768, 0, PadButtons.A | PadButtons.M1, 0, 255,
            new Vector3(16384, 0, 0), new Vector3(0, 0, 4096), 0, 0, true), 487));
        shell.Page = ShellPage.Overview;
        connection.Feed(new InputSnapshot(default, 1));

        Assert.Equal([1, 0], connection.Sent.Where(r => r.Kind == RequestKind.WatchInput).Select(r => r.Value!.Value));
        TestViewModel t = shell.Test;
        Assert.Equal(["A", "M1"], t.Keys.Where(k => k.Down).Select(k => k.Name));
        Assert.Equal(PadButtons.A | PadButtons.M1, t.Held);
        Assert.Equal((53.0, 0.0), (t.LeftX, t.LeftY));
        Assert.Equal(0.0, t.RightX, 1);
        Assert.Equal(255, t.RightTrigger);
        Assert.Equal("487 odczytów/s · Odbiornik 2,4 GHz", t.RateText);
        Assert.StartsWith("X 1000,0", t.GyroText);
    }

    private static (FakeConnection Connection, ShellViewModel Shell) Open()
    {
        var status = new BridgeStatus(true, PadConnection.Dongle, 4, false, "7154", "0467", SteamMode.Auto, false, false, false,
            AttentionCode.None, IpcProtocol.Version, ActiveSlot: 1);
        var connection = new FakeConnection(new ServiceState(true, status));
        return (connection, new ShellViewModel(connection, T, null, now: () => Now));
    }
}
