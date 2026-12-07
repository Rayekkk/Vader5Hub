using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;
using Vader.Core.Ipc;
using Vader.Protocol.Dock;

namespace Vader.Tests;

public sealed class DockLayoutTests
{
    [Fact]
    public void The_dock_has_162_leds_placed_inside_the_unit_square()
    {
        Assert.Equal(162, DockLayout.Count);
        Assert.Equal(162, DockLayout.Places.Count);
        Assert.All(DockLayout.Places, p => Assert.InRange(p.X, 0, 1));
        Assert.Equal(1, DockLayout.Places.Max(p => p.Y));
    }
}

public sealed class DockViewModelTests
{
    private static readonly DockInfo SleepOn = new(0, "1.0.2.3", true, false, false, false);

    [Fact]
    public async Task Switching_the_battery_level_on_switches_sleeping_on_the_dock_off_first()
    {
        var connection = Connected(SleepOn);
        var dock = new DockViewModel(connection, DockTexts.English, DockServices.None);
        dock.OnState(connection.State.Status!.Dock);
        Assert.True(dock.SleepWhileCharging);

        dock.BatteryAnimation = true;
        await Task.Yield();

        Assert.Equal(
            [(DockOption.SleepWhileCharging, 0), (DockOption.BatteryAnimation, 1)],
            connection.Sent.Select(r => (r.DockOption!.Value, r.Value!.Value)));
    }

    [Fact]
    public void Showing_the_docks_state_sends_nothing_and_adopts_its_stored_effect()
    {
        var connection = Connected(SleepOn, new DockLedConfig(DockMode.Rainbow, 80, 4, DockDirection.Up, []));
        var dock = new DockViewModel(connection, DockTexts.English, DockServices.None);

        dock.OnState(connection.State.Status!.Dock);

        Assert.Empty(connection.Sent);
        Assert.Equal(DockMode.Rainbow, dock.Effect.Mode);
        Assert.Equal(80, dock.Brightness);
        Assert.Equal(4, dock.Period);
        Assert.Equal(3, dock.DirectionIndex);
        Assert.True(dock.CanEdit);
    }

    [Fact]
    public void The_release_switch_shows_the_service_state_and_sends_only_when_turned()
    {
        var connection = Connected(SleepOn);
        var dock = new DockViewModel(connection, DockTexts.English, DockServices.None);

        dock.OnState(new DockState(null, null, false, null, Released: true));
        int shown = connection.Sent.Count;
        string message = dock.Message;
        dock.Released = false;

        Assert.Equal(0, shown);
        Assert.Equal(DockTexts.English.Released, message);
        Assert.Equal("", dock.Message);
        Assert.Equal((RequestKind.ReleaseDock, 0), (connection.Sent.Single().Kind, connection.Sent.Single().Value!.Value));
    }

    [Fact]
    public void The_status_line_follows_the_pad_on_the_dock()
    {
        var connection = Connected(SleepOn);
        var dock = new DockViewModel(connection, DockTexts.English, DockServices.None);

        dock.OnState(connection.State.Status!.Dock);
        string away = dock.FirmwareLine;
        dock.OnState(connection.State.Status!.Dock! with { PadSeated = true, PadBattery = 6 });

        Assert.EndsWith(DockTexts.English.PadAway, away);
        Assert.EndsWith(DockTexts.English.PadSeated, dock.FirmwareLine);
    }

    [Fact]
    public async Task Apply_sends_the_effect_with_its_frames_and_brightness_kept_apart()
    {
        var connection = Connected(SleepOn);
        var dock = new DockViewModel(connection, DockTexts.English, DockServices.None) { EffectIndex = 5, Brightness = 70 };

        await dock.ApplyCommand.ExecuteAsync(null);

        byte[] blob = connection.Sent.Single(r => r.Kind == RequestKind.UploadDock).Data!;
        Assert.Equal([50, 2, 70, (byte)DockMode.WaveGradient, (byte)DockDirection.Right, 2], blob[..6]);
        Assert.Equal(DockTexts.English.Sent, dock.Message);
    }

    [Fact]
    public void A_picture_keeps_at_most_200_frames_and_its_interval_becomes_tens_of_ms()
    {
        var dock = new DockViewModel(Connected(SleepOn), DockTexts.English, DockServices.None) { EffectIndex = DockViewModel.CustomIndex };
        Assert.Null(dock.Build());
        var frames = Enumerable.Range(0, 230).Select(_ => new byte[4 * 4 * 4]).ToList();

        dock.Animation.Use("long.gif", new DockPicture(4, 4, frames, [.. Enumerable.Repeat(70, 230)]));

        var animation = dock.Build()!;
        Assert.Equal(200, animation.Frames.Count);
        Assert.Equal(7, animation.Period);
        Assert.Equal(DockMode.Custom, animation.Mode);
    }

    private static FakeConnection Connected(DockInfo info, DockLedConfig? led = null)
    {
        var status = BridgeStatus.NoPad(SteamMode.Auto) with { Dock = new DockState(info, led, false, null) };
        return new FakeConnection(new ServiceState(true, status));
    }
}
