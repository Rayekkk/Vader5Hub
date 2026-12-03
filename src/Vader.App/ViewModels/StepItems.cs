using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// What a step can press: the 16 buttons a macro plays, then the nine positions of each stick.
public sealed record StepTarget(StepKind Kind, byte Key, string Name)
{
    public const int ButtonCount = 16;

    public static IReadOnlyList<StepTarget> All(MacroTexts texts)
    {
        var all = new List<StepTarget>();
        for (byte key = 0; key < ButtonCount; key++)
        {
            all.Add(new StepTarget(StepKind.Hold, key, ButtonTexts.Name(key)));
        }
        foreach (var (kind, stick) in new[] { (StepKind.LeftStick, texts.LeftStick), (StepKind.RightStick, texts.RightStick) })
        {
            for (int p = 0; p < texts.Positions.Count; p++)
            {
                all.Add(new StepTarget(kind, (byte)((int)StickPosition.Center + p), $"{stick} {texts.Positions[p]}"));
            }
        }
        return all;
    }
}

// One row of the step list; Changed tells the macro to recount.
public sealed partial class StepItem : ObservableObject
{
    private readonly MacroTexts texts;
    private readonly IReadOnlyList<StepTarget> targets;
    private readonly Action changed;
    private readonly bool ready;

    public StepItem(MacroStep step, MacroTexts texts, IReadOnlyList<StepTarget> targets, Action changed)
    {
        this.texts = texts;
        this.targets = targets;
        this.changed = changed;
        Kind = step.Kind;
        Key = step.Key;
        DelayMs = step.DelayMs;
        HoldMs = step.HoldMs;
        TargetIndex = IndexOf(Kind, Key);
        Describe();
        ready = true;
    }

    public IReadOnlyList<StepTarget> Targets => targets;

    public StepKind Kind { get; private set; }

    public byte Key { get; private set; }

    [ObservableProperty]
    public partial int DelayMs { get; set; }

    [ObservableProperty]
    public partial int HoldMs { get; set; }

    [ObservableProperty]
    public partial int TargetIndex { get; set; }

    [ObservableProperty]
    public partial string Cap { get; set; } = "";

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    public partial string Delay { get; set; } = "";

    [ObservableProperty]
    public partial bool IsHold { get; set; }

    // A hold lasts at least the pad's time unit, 1 ms.
    public MacroStep Step => new(Kind, Key, DelayMs, Kind == StepKind.Hold ? Math.Max(1, HoldMs) : 0);

    // The first step shows "start", the others the pause before them.
    internal void Place(bool first)
    {
        Delay = first && DelayMs == 0 ? texts.Start : string.Format(CultureInfo.CurrentCulture, texts.DelayFormat, DelayMs);
    }

    partial void OnDelayMsChanged(int value)
    {
        Edited();
    }

    partial void OnHoldMsChanged(int value)
    {
        Edited();
    }

    // A button keeps a Press or Release step as it is; from a stick it becomes a hold of the default length.
    partial void OnTargetIndexChanged(int value)
    {
        if (value < 0 || value >= targets.Count || IndexOf(Kind, Key) == value)
        {
            return;
        }
        StepTarget target = targets[value];
        bool keepKind = target.Kind == StepKind.Hold && Kind is StepKind.Press or StepKind.Release;
        if (!keepKind)
        {
            Kind = target.Kind;
            HoldMs = Kind == StepKind.Hold && HoldMs == 0 ? MacroSteps.DefaultHoldMs : HoldMs;
        }
        Key = target.Key;
        Edited();
    }

    private void Edited()
    {
        // The constructor's own property sets are not edits.
        if (!ready)
        {
            return;
        }
        Describe();
        changed();
    }

    private void Describe()
    {
        IsHold = Kind == StepKind.Hold;
        int index = IndexOf(Kind, Key);
        string name = index < 0 ? $"#{Key}" : targets[index].Name;
        Cap = Kind switch
        {
            StepKind.LeftStick => "L " + Arrow(Key),
            StepKind.RightStick => "R " + Arrow(Key),
            _ => ButtonTexts.Name(Key),
        };
        Text = Kind switch
        {
            StepKind.Hold => string.Format(CultureInfo.CurrentCulture, texts.HoldFormat, HoldMs),
            StepKind.Press => string.Format(CultureInfo.CurrentCulture, texts.PressFormat, name),
            StepKind.Release => string.Format(CultureInfo.CurrentCulture, texts.ReleaseFormat, name),
            _ => name,
        };
    }

    private int IndexOf(StepKind kind, byte key)
    {
        StepKind listed = kind is StepKind.Press or StepKind.Release ? StepKind.Hold : kind;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].Kind == listed && targets[i].Key == key)
            {
                return i;
            }
        }
        return -1;
    }

    private static string Arrow(byte position)
    {
        int p = position - (int)StickPosition.Center;
        return p is >= 0 and < 9 ? "•↑↗→↘↓↙←↖"[p].ToString() : "?";
    }
}
