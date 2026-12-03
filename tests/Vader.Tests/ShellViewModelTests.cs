using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;
using Vader.Core.Ipc;


using BlockKind = Vader.Protocol.BlockKind;

namespace Vader.Tests;

public sealed class ShellViewModelTests
{
    private static readonly UiTexts T = UiTexts.Polish;

    [Fact]
    public void Steam_owning_the_pad_reads_ready_with_every_check_done()
    {
        StatusView view = StatusView.From(Online(Pad() with { SteamRunning = true, SteamOwnsPad = true, XInputHidden = true }), T);

        Assert.Equal(T.SteamReady, view.Headline);
        Assert.Equal(StatusTone.Good, view.Tone);
        Assert.All(view.Checks, c => Assert.True(c.Done));
        Assert.Equal(SteamMode.Never, view.ActionMode);
        Assert.Null(view.Attention);
    }

    [Fact]
    public void Each_state_gets_its_own_headline()
    {
        Assert.Equal(T.ServiceOffline, StatusView.From(ServiceState.Offline, T).Headline);
        Assert.Equal(T.OtherVersion, StatusView.From(new ServiceState(true, null), T).Headline);
        Assert.Equal(T.NoPad, StatusView.From(Online(BridgeStatus.NoPad(SteamMode.Auto)), T).Headline);
        Assert.Equal(T.SteamWaiting, StatusView.From(Online(Pad() with { SteamRunning = true }), T).Headline);
        Assert.Equal(T.AlwaysReady, StatusView.From(Online(Pad() with { SteamMode = SteamMode.Always }), T).Headline);
        Assert.Equal(T.XInputMode, StatusView.From(Online(Pad()), T).Headline);
        // Old firmware keeps Steam mode off in the pad, so the pad is an Xbox pad and the attention says why.
        StatusView old = StatusView.From(Online(Pad() with { SteamRunning = true, Attention = AttentionCode.OldFirmware }), T);
        Assert.Equal(T.XInputMode, old.Headline);
        Assert.Equal(T.Attention[AttentionCode.OldFirmware], old.Attention);
    }

    [Fact]
    public void Never_offers_Steam_mode_back_and_Auto_without_Steam_offers_nothing()
    {
        StatusView never = StatusView.From(Online(Pad() with { SteamMode = SteamMode.Never }), T);
        Assert.Equal(SteamMode.Auto, never.ActionMode);
        Assert.Equal(T.BackToSteam, never.ActionText);
        Assert.Null(StatusView.From(Online(Pad()), T).ActionMode);
    }

    [Fact]
    public void Pad_lines_show_link_battery_and_firmware()
    {
        BridgeStatus cable = Pad() with { Connection = PadConnection.Cable, BatteryLevel = 3, Charging = true, ReceiverFirmware = "0000" };

        Assert.Equal("Kabel USB · 60 % · ładuje się", StatusView.PadLine(cable, T));
        Assert.Equal("Kabel USB · ładuje się", StatusView.Link(cable, T, charging: true));
        Assert.Equal("7.1.5.4", StatusView.Firmware(cable.PadFirmware));
        Assert.Null(StatusView.Firmware(cable.ReceiverFirmware));
        Assert.Equal(T.NotConnected, StatusView.PadLine(null, T));
    }

    [Fact]
    public void A_connected_pad_gets_its_slot_names_read_and_the_factory_name_shown_plain()
    {
        var connection = new FakeConnection(Online(Pad()));
        connection.Titles[0] = "配置1";
        connection.Titles[2] = "Wyścigi";

        var model = new ShellViewModel(connection, T, null);

        Assert.Equal(4, connection.Sent.Count(r => r.Kind == RequestKind.ReadBlock && r.Block == BlockKind.Profile));
        Assert.Equal(["1 · Profil 1", "2 · Profil 2", "3 · Wyścigi", "4 · Profil 4"], model.Slots.Select(s => s.Label));
        Assert.True(model.Slots[1].IsActive);
        Assert.Equal("2 · Profil 2", model.ActiveProfile);
    }

    [Fact]
    public void The_users_choices_go_to_the_service_and_its_status_does_not_echo_back()
    {
        var connection = new FakeConnection(Online(Pad()));
        var model = new ShellViewModel(connection, T, null);
        connection.Sent.Clear();

        model.Slots[3].IsActive = true;
        model.SteamModeIndex = (int)SteamMode.Never;
        connection.Push(Online(Pad() with { SteamMode = SteamMode.Always, ActiveSlot = 2 }));

        // The new slot's lights are read for the pad graphic; nothing else goes out.
        var sent = connection.Sent.Where(r => r.Kind != RequestKind.ReadBlock).ToList();
        Assert.Equal([RequestKind.SwitchSlot, RequestKind.SetSteamMode], sent.Select(r => r.Kind));
        Assert.Equal(3, sent[0].Slot);
        Assert.Equal(SteamMode.Never, sent[1].Mode);
        Assert.Equal((int)SteamMode.Always, model.SteamModeIndex);
        Assert.True(model.Slots[2].IsActive);
        Assert.False(model.Slots[3].IsActive);
    }

    [Fact]
    public void Losing_the_pad_reads_the_names_again_when_it_returns()
    {
        var connection = new FakeConnection(Online(Pad()));
        var model = new ShellViewModel(connection, T, null);

        connection.Push(Online(BridgeStatus.NoPad(SteamMode.Auto)));
        Assert.False(model.PadConnected);
        Assert.All(model.Slots, s => Assert.False(s.IsActive));
        connection.Push(Online(Pad()));

        Assert.Equal(8, connection.Sent.Count(r => r.Kind == RequestKind.ReadBlock && r.Block == BlockKind.Profile));
    }

    private static ServiceState Online(BridgeStatus status)
    {
        return new ServiceState(true, status);
    }

    private static BridgeStatus Pad()
    {
        return new BridgeStatus(true, PadConnection.Dongle, 4, false, "7154", "0467", SteamMode.Auto, false, false, false,
            AttentionCode.None, IpcProtocol.Version, ActiveSlot: 1);
    }
}
