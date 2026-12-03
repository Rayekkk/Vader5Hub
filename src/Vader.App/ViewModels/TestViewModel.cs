using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One key on the Test page; lit while the pad reports it held.
public sealed partial class KeyItem(string name, PadButtons mask) : ObservableObject
{
    public string Name { get; } = name;

    public PadButtons Mask { get; } = mask;

    [ObservableProperty]
    public partial bool Down { get; set; }
}

// The Test page: the pad's inputs from the service's Input messages, watched only while the page is open.
public sealed partial class TestViewModel : ObservableObject
{
    // The stick area is 120 px across and the dot 14 px, so the dot's left/top runs 0–106 around 53.
    private const double StickCentre = 53;
    // Gyro ±32768 = ±2000 °/s, accelerometer 4096 = 1 g.
    private const double GyroScale = 2000.0 / 32768;
    private const double AccelScale = 1.0 / 4096;

    private readonly IBridgeConnection connection;
    private readonly UiTexts all;
    private readonly UiThread ui;
    private bool watching;
    private bool online;
    private string link = "";

    public TestViewModel(IBridgeConnection connection, UiTexts texts, UiThread ui)
    {
        this.connection = connection;
        this.ui = ui;
        all = texts;
        Keys = [.. KeyNames.Select(k => new KeyItem(k.Name, k.Mask))];
        LeftRound = new RoundCard(texts.Device.LeftStick, texts.Device.Round, texts.Profiles.Culture);
        RightRound = new RoundCard(texts.Device.RightStick, texts.Device.Round, texts.Profiles.Culture);
        connection.InputReceived += snapshot => ui.Post(() => Show(snapshot));
    }

    public DeviceTexts Texts => all.Device;

    public IReadOnlyList<KeyItem> Keys { get; }

    public RoundCard LeftRound { get; }

    public RoundCard RightRound { get; }

    [ObservableProperty]
    public partial bool HasInput { get; set; }

    [ObservableProperty]
    public partial string RateText { get; set; } = "";

    [ObservableProperty]
    public partial double LeftX { get; set; } = StickCentre;

    [ObservableProperty]
    public partial double LeftY { get; set; } = StickCentre;

    [ObservableProperty]
    public partial double RightX { get; set; } = StickCentre;

    [ObservableProperty]
    public partial double RightY { get; set; } = StickCentre;

    [ObservableProperty]
    public partial string LeftText { get; set; } = "";

    [ObservableProperty]
    public partial string RightText { get; set; } = "";

    [ObservableProperty]
    public partial int LeftTrigger { get; set; }

    [ObservableProperty]
    public partial int RightTrigger { get; set; }

    [ObservableProperty]
    public partial string GyroText { get; set; } = "";

    // The keys lit on the pad graphic.
    [ObservableProperty]
    public partial PadButtons Held { get; set; }

    [ObservableProperty]
    public partial string AccelText { get; set; } = "";

    // The page opened or closed; a reconnected service is asked again.
    internal Task WatchAsync(bool on)
    {
        watching = on;
        HasInput = false;
        return SendWatchAsync(on);
    }

    internal void OnState(ServiceState state)
    {
        bool wasOnline = online;
        online = state.Online;
        link = StatusView.Link(state.Status, all, charging: false);
        if (state.Status is not { Connected: true })
        {
            HasInput = false;
        }
        if (watching && online && !wasOnline)
        {
            _ = SendWatchAsync(true);
        }
    }

    internal void Show(InputSnapshot snapshot)
    {
        // Full-rate snapshots for the macro recorder would redraw the page ~500 times a second.
        if (!watching || !snapshot.Paced)
        {
            return;
        }
        InputReport r = snapshot.Report;
        HasInput = true;
        RateText = string.Format(CultureInfo.InvariantCulture, Texts.RateFormat, snapshot.Rate, link);
        (LeftX, LeftY, LeftText) = Stick(r.LeftX, r.LeftY);
        (RightX, RightY, RightText) = Stick(r.RightX, r.RightY);
        LeftRound.Add(r.LeftX, r.LeftY);
        RightRound.Add(r.RightX, r.RightY);
        LeftTrigger = r.LeftTrigger;
        RightTrigger = r.RightTrigger;
        Held = r.Buttons;
        foreach (KeyItem key in Keys)
        {
            key.Down = (r.Buttons & key.Mask) != 0;
        }
        GyroText = Axes(r.Gyro, GyroScale, "0.0", "°/s");
        AccelText = Axes(r.Accel, AccelScale, "0.00", "g");
    }

    [RelayCommand]
    private void ResetRound()
    {
        LeftRound.Reset();
        RightRound.Reset();
    }

    private Task<ServerMessage> SendWatchAsync(bool on)
    {
        return connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: (int)(on ? InputFeed.Paced : InputFeed.Off)));
    }

    // shortcut: positive Y is drawn upwards (the XInput convention); not yet checked against the pad's EF stream.
    private (double X, double Y, string Text) Stick(short x, short y)
    {
        double fx = Math.Clamp(x / 32767.0, -1, 1);
        double fy = Math.Clamp(y / 32767.0, -1, 1);
        CultureInfo c = all.Profiles.Culture;
        string text = $"X {Percent(fx, c)} · Y {Percent(fy, c)}";
        return (StickCentre + fx * StickCentre, StickCentre - fy * StickCentre, text);
    }

    private static string Percent(double fraction, CultureInfo c)
    {
        return string.Format(c, "{0:0} %", fraction * 100).Replace('-', '−');
    }

    private string Axes(Vector3 v, double scale, string format, string unit)
    {
        CultureInfo c = all.Profiles.Culture;
        string Axis(short value) => (value * scale).ToString(format, c).Replace('-', '−');
        return $"X {Axis(v.X)}   Y {Axis(v.Y)}   Z {Axis(v.Z)}  {unit}";
    }

    // Every key the report carries, in the order the page shows them.
    private static readonly (string Name, PadButtons Mask)[] KeyNames =
    [
        ("↑", PadButtons.Up), ("→", PadButtons.Right), ("↓", PadButtons.Down), ("←", PadButtons.Left),
        ("A", PadButtons.A), ("B", PadButtons.B), ("X", PadButtons.X), ("Y", PadButtons.Y), ("C", PadButtons.C), ("Z", PadButtons.Z),
        ("LB", PadButtons.LB), ("RB", PadButtons.RB), ("LT", PadButtons.LT), ("RT", PadButtons.RT), ("L3", PadButtons.L3), ("R3", PadButtons.R3),
        ("LM", PadButtons.LM), ("RM", PadButtons.RM), ("M1", PadButtons.M1), ("M2", PadButtons.M2), ("M3", PadButtons.M3), ("M4", PadButtons.M4),
        ("View", PadButtons.Select), ("Menu", PadButtons.Start), ("Home", PadButtons.Home), ("Turbo", PadButtons.Turbo), ("FN", PadButtons.FN),
    ];
}
