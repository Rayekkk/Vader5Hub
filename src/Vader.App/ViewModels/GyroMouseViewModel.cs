using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Ipc;
using Vader.Core.PcSide;

namespace Vader.App.ViewModels;

// The Gyro page's mouse section: the active slot's GyroMouse in the PC settings, moved by the tray (PcAgent). It is
// shown when the gyro mode is Mouse and, like every setting but the lights and vibration, locked while Steam has the pad.
// "Calibrate now" watches the pad's full-rate input until it has rested for RestDetector.ManualWindowUs.
public sealed partial class GyroMouseViewModel : ObservableObject
{
    // The pad keys offered to switch it on (by key id): triggers, bumpers, paddles, LM, RM.
    private static readonly int[] Keys = [12, 13, 10, 11, 18, 19, 20, 21, 22, 23, GyroMouse.Always];
    private const long GiveUpUs = 10_000_000;

    private readonly BlockEditor profile;
    private readonly PcEditor pc;
    private readonly IBridgeConnection connection;
    private readonly Func<DateTime> now;
    private RestDetector? rest;
    private long startUs = -1;
    private bool showing;

    public GyroMouseViewModel(BlockEditor profile, PcEditor pc, IBridgeConnection connection, GyroMouseTexts texts, UiThread ui, Func<DateTime> now)
    {
        this.profile = profile;
        this.pc = pc;
        this.connection = connection;
        this.now = now;
        Texts = texts;
        KeyNames = [.. Keys.Select(k => k == GyroMouse.Always ? texts.Always : ButtonTexts.Name(k))];
        profile.Loaded += Show;
        connection.InputReceived += snapshot => ui.Post(() => OnInput(snapshot));
    }

    public GyroMouseTexts Texts { get; }

    public IReadOnlyList<string> KeyNames { get; }

    [ObservableProperty]
    public partial int KeyIndex { get; set; }

    // 0 click, 1 hold, as on the pad's gyro.
    [ObservableProperty]
    public partial int Action { get; set; }

    [ObservableProperty]
    public partial int SpeedX { get; set; }

    [ObservableProperty]
    public partial int SpeedY { get; set; }

    [ObservableProperty]
    public partial bool InvertY { get; set; }

    [ObservableProperty]
    public partial int Smoothing { get; set; }

    [ObservableProperty]
    public partial bool AutoCalibrate { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalibrateCommand))]
    public partial bool Calibrating { get; set; }

    [ObservableProperty]
    public partial string CalibrationText { get; set; } = "";

    internal void Show()
    {
        GyroMouse gyro = pc.Profile(profile.Slot).Gyro;
        showing = true;
        try
        {
            KeyIndex = Array.IndexOf(Keys, gyro.Key);
            Action = gyro.Hold ? 1 : 0;
            SpeedX = gyro.SpeedX;
            SpeedY = gyro.SpeedY;
            InvertY = gyro.InvertY;
            Smoothing = gyro.Smoothing;
            AutoCalibrate = gyro.AutoCalibrate;
            CalibrationText = Calibrating ? Texts.Calibrating : Calibrated(pc.Settings.Bias);
        }
        finally
        {
            showing = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCalibrate))]
    private async Task CalibrateAsync()
    {
        rest = new RestDetector(RestDetector.ManualWindowUs);
        startUs = -1;
        Calibrating = true;
        CalibrationText = Texts.Calibrating;
        _ = await Watch(InputFeed.Full).ConfigureAwait(true);
    }

    private bool CanCalibrate() => !Calibrating;

    internal void OnInput(InputSnapshot snapshot)
    {
        if (rest is null)
        {
            return;
        }
        startUs = startUs < 0 ? snapshot.AtUs : startUs;
        if (rest.Add(snapshot.Report.Gyro, snapshot.AtUs) is { } bias)
        {
            pc.Change(s => s with { Bias = bias with { At = now() } });
            Finish(Calibrated(pc.Settings.Bias));
        }
        else if (snapshot.AtUs - startUs > GiveUpUs)
        {
            Finish(Texts.Moved);
        }
    }

    // Leaving the page ends a calibration without a result.
    internal void Stop()
    {
        if (rest is not null)
        {
            Finish(Calibrated(pc.Settings.Bias));
        }
    }

    private void Finish(string text)
    {
        rest = null;
        Calibrating = false;
        CalibrationText = text;
        _ = Watch(InputFeed.Off);
    }

    private string Calibrated(GyroBias bias)
    {
        return bias.At is { } at ? string.Format(CultureInfo.CurrentCulture, Texts.CalibratedFormat, at) : Texts.NotCalibrated;
    }

    partial void OnKeyIndexChanged(int value) => Edit(g => value >= 0 ? g with { Key = Keys[value] } : g);

    partial void OnActionChanged(int value) => Edit(g => g with { Hold = value == 1 });

    partial void OnSpeedXChanged(int value) => Edit(g => g with { SpeedX = value });

    partial void OnSpeedYChanged(int value) => Edit(g => g with { SpeedY = value });

    partial void OnInvertYChanged(bool value) => Edit(g => g with { InvertY = value });

    partial void OnSmoothingChanged(int value) => Edit(g => g with { Smoothing = value });

    partial void OnAutoCalibrateChanged(bool value) => Edit(g => g with { AutoCalibrate = value });

    private void Edit(Func<GyroMouse, GyroMouse> change)
    {
        if (!showing && profile.Slot is not null)
        {
            pc.ChangeProfile(profile.Slot, p => p with { Gyro = change(p.Gyro) });
        }
    }

    private Task<ServerMessage> Watch(InputFeed feed)
    {
        return connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: (int)feed));
    }
}
