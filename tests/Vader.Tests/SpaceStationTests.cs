using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;
using Vader.Core.Ipc;
using PadConnection = Vader.Core.Ipc.PadConnection;

namespace Vader.Tests;

public sealed class SpaceStationTests
{
    [Fact]
    public void A_space_station_service_holding_the_pad_can_be_switched_off_from_the_notice()
    {
        var connection = new FakeConnection(State(SpaceStationStart.Automatic, AttentionCode.SpaceStation));
        var shell = new ShellViewModel(connection, UiTexts.Polish, null);

        Assert.True(shell.CanDisableSpaceStation);
        shell.DisableSpaceStationCommand.Execute(null);

        Request sent = connection.Sent.Single(r => r.Kind == RequestKind.SetSpaceStation);
        Assert.Equal(0, sent.Value);
    }

    [Fact]
    public void The_notice_has_no_button_when_only_the_window_runs_or_the_service_is_already_off()
    {
        var shell = new ShellViewModel(new FakeConnection(State(SpaceStationStart.Disabled, AttentionCode.SpaceStation)), UiTexts.Polish, null);
        Assert.False(shell.CanDisableSpaceStation);

        var none = new ShellViewModel(new FakeConnection(State(SpaceStationStart.Automatic, AttentionCode.None)), UiTexts.Polish, null);
        Assert.False(none.CanDisableSpaceStation);
    }

    [Fact]
    public void Settings_show_the_service_start_and_only_the_users_switch_sends_a_change()
    {
        var connection = new FakeConnection(State(SpaceStationStart.Disabled, AttentionCode.None));
        var shell = new ShellViewModel(connection, UiTexts.Polish, null);
        HardwareViewModel h = shell.Hardware;

        Assert.True(h.SpaceStationInstalled);
        Assert.False(h.SpaceStationOn);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.SetSpaceStation);

        h.SpaceStationOn = true;

        Assert.Equal(1, connection.Sent.Single(r => r.Kind == RequestKind.SetSpaceStation).Value);
    }

    [Fact]
    public void Without_space_station_installed_the_settings_row_is_hidden()
    {
        var shell = new ShellViewModel(new FakeConnection(State(SpaceStationStart.Missing, AttentionCode.None)), UiTexts.Polish, null);

        Assert.False(shell.Hardware.SpaceStationInstalled);
    }

    private static ServiceState State(SpaceStationStart start, string attention)
    {
        var status = new BridgeStatus(attention == AttentionCode.None, PadConnection.Cable, 5, false, "7154", null, SteamMode.Never,
            false, false, false, attention, IpcProtocol.Version, SpaceStation: start);
        return new ServiceState(true, status);
    }
}
