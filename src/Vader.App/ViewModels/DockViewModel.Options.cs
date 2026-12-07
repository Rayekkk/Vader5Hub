using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Core.Ipc;
using Vader.Protocol.Dock;

namespace Vader.App.ViewModels;

// The dock's state line, its four options and the switch that leaves it to another program. Each switch sends its own
// request at once and shows what the service last reported, so a refused change springs back.
public sealed partial class DockViewModel
{
    // Set while the switches show the service's state, so that showing it sends nothing.
    private bool showing;

    // The dock is left to another program (e.g. SignalRGB): the service keeps it closed.
    [ObservableProperty]
    public partial bool Released { get; set; }

    // The switch is offered while a dock is connected and Space Station does not hold it.
    [ObservableProperty]
    public partial bool CanRelease { get; set; }

    [ObservableProperty]
    public partial bool BatteryAnimation { get; set; }

    [ObservableProperty]
    public partial bool SleepWhileCharging { get; set; }

    [ObservableProperty]
    public partial bool LightingSync { get; set; }

    [ObservableProperty]
    public partial bool LightsOffWithPc { get; set; }

    partial void OnReleasedChanged(bool value)
    {
        if (!showing)
        {
            Message = "";
            _ = connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.ReleaseDock, Value: value ? 1 : 0));
        }
    }

    partial void OnBatteryAnimationChanged(bool value) => Change(DockOption.BatteryAnimation, value);

    partial void OnSleepWhileChargingChanged(bool value) => Change(DockOption.SleepWhileCharging, value);

    partial void OnLightingSyncChanged(bool value) => Change(DockOption.LightingSync, value);

    partial void OnLightsOffWithPcChanged(bool value) => Change(DockOption.LightsOffWithPc, value);

    private void ShowDock(DockState? dock)
    {
        showing = true;
        Released = dock?.Released ?? false;
        showing = false;
        CanRelease = dock is { SpaceStation: false } && !Sending;
        ShowOptions(dock?.Info);
    }

    // Firmware and whether the pad sits on the dock; the dock reports the latter every second while it has power.
    private string StatusLine(DockState? dock)
    {
        if (dock?.Info is not { } info)
        {
            return "";
        }
        string pad = dock.PadSeated ? Texts.PadSeated : Texts.PadAway;
        return info.Firmware is { } firmware ? string.Format(CultureInfo.CurrentCulture, Texts.FirmwareFormat, firmware) + " · " + pad : pad;
    }

    private void ShowOptions(DockInfo? info)
    {
        showing = true;
        BatteryAnimation = info?.BatteryAnimation ?? false;
        SleepWhileCharging = info?.SleepWhileCharging ?? false;
        LightingSync = info?.LightingSync ?? false;
        LightsOffWithPc = info?.LightsOffWithPc ?? false;
        showing = false;
    }

    private void Change(DockOption option, bool on)
    {
        if (!showing)
        {
            _ = SendOptionAsync(option, on);
        }
    }

    // The battery level and sleeping on the dock exclude each other, as Space Station keeps them: switching one on
    // switches the other off first.
    private async Task SendOptionAsync(DockOption option, bool on)
    {
        DockOption? other = option switch
        {
            DockOption.BatteryAnimation => DockOption.SleepWhileCharging,
            DockOption.SleepWhileCharging => DockOption.BatteryAnimation,
            _ => null,
        };
        if (on && other is { } o && connection.State.Status?.Dock?.Info?[o] == true)
        {
            await SendAsync(o, false).ConfigureAwait(true);
        }
        await SendAsync(option, on).ConfigureAwait(true);
        ShowOptions(connection.State.Status?.Dock?.Info);
    }

    private Task<ServerMessage> SendAsync(DockOption option, bool on)
    {
        return connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.SetDockOption, Value: on ? 1 : 0, DockOption: option));
    }
}
