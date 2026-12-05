using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Core.Ipc;
using Vader.Protocol.Dock;

namespace Vader.App.ViewModels;

// The dock's four options. Each switch sends its own request at once; the switches show what the dock last reported,
// so a refused change springs back.
public sealed partial class DockViewModel
{
    // Set while the switches show the service's state, so that showing it sends nothing.
    private bool showing;

    [ObservableProperty]
    public partial bool BatteryAnimation { get; set; }

    [ObservableProperty]
    public partial bool SleepWhileCharging { get; set; }

    [ObservableProperty]
    public partial bool LightingSync { get; set; }

    [ObservableProperty]
    public partial bool LightsOffWithPc { get; set; }

    partial void OnBatteryAnimationChanged(bool value) => Change(DockOption.BatteryAnimation, value);

    partial void OnSleepWhileChargingChanged(bool value) => Change(DockOption.SleepWhileCharging, value);

    partial void OnLightingSyncChanged(bool value) => Change(DockOption.LightingSync, value);

    partial void OnLightsOffWithPcChanged(bool value) => Change(DockOption.LightsOffWithPc, value);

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
