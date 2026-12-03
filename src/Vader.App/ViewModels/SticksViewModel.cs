using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Sticks and triggers page.
public sealed partial class SticksViewModel : ProfilePage
{
    public SticksViewModel(BlockEditor editor, EditorTexts texts) : base(editor)
    {
        Texts = texts;
        LeftStick = new StickCard(Side.Left, texts.StickLeft, texts, Change);
        RightStick = new StickCard(Side.Right, texts.StickRight, texts, Change);
        LeftTrigger = new TriggerCard(Side.Left, texts.TriggerLeft, texts, Change);
        RightTrigger = new TriggerCard(Side.Right, texts.TriggerRight, texts, Change);
    }

    public EditorTexts Texts { get; }

    public StickCard LeftStick { get; }

    public StickCard RightStick { get; }

    public TriggerCard LeftTrigger { get; }

    public TriggerCard RightTrigger { get; }

    public IReadOnlyList<StickCard> StickCards => [LeftStick, RightStick];

    public IReadOnlyList<TriggerCard> TriggerCards => [LeftTrigger, RightTrigger];

    protected override void Show(ProfileBlock block)
    {
        LeftStick.Show(block);
        RightStick.Show(block);
        LeftTrigger.Show(block);
        RightTrigger.Show(block);
    }
}

// One stick: curve preset, dead zones and the shape of its range. The graph plots the 9 samples the pad evaluates.
public sealed partial class StickCard(Side side, string title, EditorTexts texts, Action<Action<ProfileBlock>> change) : ObservableObject
{
    private const double GraphWidth = 160;
    private const double GraphHeight = 120;
    // Space Station's dead zone range, in percent (ProfileBlock.SetStick).
    private const int MaxDeadzone = 50;

    public string Title => title;

    // -1 while the stick holds a custom curve from Space Station.
    [ObservableProperty]
    public partial int CurveIndex { get; set; }

    [ObservableProperty]
    public partial int Deadzone { get; set; }

    [ObservableProperty]
    public partial int Edge { get; set; }

    [ObservableProperty]
    public partial int Shape { get; set; }

    [ObservableProperty]
    public partial string Points { get; set; } = "";

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    // False when Space Station hands the stick to its PC side (centre 127).
    [ObservableProperty]
    public partial bool Usable { get; set; }

    internal void Show(ProfileBlock block)
    {
        Usable = !block.StickCentreIsKeyboard(side);
        if (!Usable)
        {
            Note = texts.KeptByPad;
            return;
        }
        StickCurve curve = block.StickCurveOf(side);
        CurveIndex = curve == StickCurve.Custom ? -1 : (int)curve;
        Note = curve == StickCurve.Custom ? texts.CustomCurve : "";
        // Shown within what SetStick takes (0..50), so the next change on this stick is written, not refused.
        Deadzone = Math.Clamp(block.StickDeadzone(side), 0, MaxDeadzone);
        Edge = Math.Clamp(block.StickEdge(side), 0, MaxDeadzone);
        Shape = block.StickShape(side);
        Points = Plot(block.StickOutput(side));
    }

    partial void OnCurveIndexChanged(int value)
    {
        if (value >= 0)
        {
            change(b => b.SetStick(side, (StickCurve)value, Deadzone, Edge));
        }
    }

    partial void OnDeadzoneChanged(int value) => change(b => b.SetStick(side, b.StickCurveOf(side), value, Edge));

    partial void OnEdgeChanged(int value) => change(b => b.SetStick(side, b.StickCurveOf(side), Deadzone, value));

    partial void OnShapeChanged(int value) => change(b => b.SetStickShape(side, value));

    private static string Plot(int[] output)
    {
        var points = new List<string>(output.Length);
        for (int i = 0; i < output.Length; i++)
        {
            double x = GraphWidth * i / (output.Length - 1);
            double y = GraphHeight * (1 - Math.Clamp(output[i], 0, 100) / 100.0);
            points.Add(string.Create(CultureInfo.InvariantCulture, $"{x:0.#},{y:0.#}"));
        }
        return string.Join(' ', points);
    }
}

// One trigger's used travel, shown in percent of the 0..255 the pad stores.
public sealed partial class TriggerCard(Side side, string title, EditorTexts texts, Action<Action<ProfileBlock>> change) : ObservableObject
{
    private const int Full = 255;

    public string Title => title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Travel), nameof(Before), nameof(Used), nameof(After))]
    public partial int Start { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Travel), nameof(Before), nameof(Used), nameof(After))]
    public partial int End { get; set; }

    public string Travel => string.Format(CultureInfo.CurrentCulture, texts.TriggerTravelFormat, Start, End);

    // Star widths of the travel bar.
    public string Before => Star(Start);

    public string Used => Star(End - Start);

    public string After => Star(100 - End);

    internal void Show(ProfileBlock block)
    {
        Start = Percent(block.TriggerStart(side));
        End = Percent(block.TriggerEnd(side));
    }

    partial void OnStartChanged(int value) => Apply(startMoved: true);

    partial void OnEndChanged(int value) => Apply(startMoved: false);

    private void Apply(bool startMoved)
    {
        // The value just moved wins and pushes the other to keep the pad's minimum range.
        var (start, end) = ProfileBlock.KeepTriggerGap(Raw(Start), Raw(End), startMoved);
        change(b => b.SetTriggerRange(side, start, end));
    }

    private static int Percent(int raw) => (int)Math.Round(raw * 100.0 / Full);

    private static int Raw(int percent) => (int)Math.Round(percent * Full / 100.0);

    private static string Star(int percent) => string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0, percent)}*");
}
