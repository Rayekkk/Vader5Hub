using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One macro of the slot as the page edits it.
public sealed partial class MacroItem : ObservableObject
{
    private readonly MacroTexts texts;
    private readonly IReadOnlyList<StepTarget> targets;
    private readonly Action changed;
    private readonly bool ready;

    public MacroItem(Macro macro, MacroTexts texts, IReadOnlyList<StepTarget> targets, Action changed)
    {
        this.texts = texts;
        this.targets = targets;
        this.changed = changed;
        Key = macro.Key;
        // -1, an empty list, for a key Space Station does not offer; the macro keeps it.
        KeyIndex = Keys.ToList().IndexOf(macro.Key);
        Name = macro.Name;
        TriggerIndex = Math.Max(0, (int)macro.Trigger - 1);
        IntervalMs = macro.IntervalMs;
        foreach (MacroStep step in MacroSteps.FromActions(macro.Actions))
        {
            Steps.Add(NewStep(step));
        }
        Recount();
        ready = true;
    }

    // The keys Space Station lets the user map, paddles first.
    public static IReadOnlyList<int> Keys { get; } = [18, 19, 20, 21, 16, 17, 22, 23, .. ProfileBlock.MappableKeys.Where(k => k < 16)];

    public IReadOnlyList<string> KeyNames { get; } = [.. Keys.Select(ButtonTexts.Name)];

    public IReadOnlyList<string> Triggers => texts.Triggers;

    public ObservableCollection<StepItem> Steps { get; } = [];

    public byte Key { get; private set; }

    [ObservableProperty]
    public partial int KeyIndex { get; set; }

    // The row whose editors are open.
    [ObservableProperty]
    public partial StepItem? SelectedStep { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Loops))]
    public partial int TriggerIndex { get; set; }

    [ObservableProperty]
    public partial int IntervalMs { get; set; }

    [ObservableProperty]
    public partial string KeyName { get; set; } = "";

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    [ObservableProperty]
    public partial string StepsLine { get; set; } = "";

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    public bool Loops => TriggerIndex > 0;

    // Space Station stores the interval of a Once macro too; it is kept as read.
    public Macro Macro => new(Key, (MacroTrigger)(TriggerIndex + 1), IntervalMs, MacroSteps.ToActions(Steps.Select(s => s.Step)), Name);

    public int ActionCount => MacroSteps.ActionCount(Steps.Select(s => s.Step));

    internal void SetSteps(IEnumerable<MacroStep> steps)
    {
        Steps.Clear();
        foreach (MacroStep step in steps)
        {
            Steps.Add(NewStep(step));
        }
        Edited();
    }

    internal void AddStep()
    {
        Steps.Add(NewStep(new MacroStep(StepKind.Hold, 4, Steps.Count == 0 ? 0 : MacroSteps.DefaultDelayMs, MacroSteps.DefaultHoldMs)));
        Edited();
    }

    internal void RemoveStep(StepItem step)
    {
        if (Steps.Remove(step))
        {
            Edited();
        }
    }

    partial void OnKeyIndexChanged(int value)
    {
        if (value >= 0 && value < Keys.Count)
        {
            Key = (byte)Keys[value];
            Edited();
        }
    }

    partial void OnNameChanged(string value)
    {
        Edited();
    }

    partial void OnTriggerIndexChanged(int value)
    {
        Edited();
    }

    partial void OnIntervalMsChanged(int value)
    {
        Edited();
    }

    private StepItem NewStep(MacroStep step)
    {
        return new StepItem(step, texts, targets, Edited);
    }

    private void Edited()
    {
        // The constructor's own property sets are not edits.
        if (!ready)
        {
            return;
        }
        Recount();
        changed();
    }

    private void Recount()
    {
        IReadOnlyList<MacroStep> steps = [.. Steps.Select(s => s.Step)];
        int length = MacroSteps.LengthMs(steps);
        KeyName = ButtonTexts.Name(Key);
        Title = string.Format(CultureInfo.CurrentCulture, texts.OnKeyFormat, KeyName);
        Summary = string.Format(CultureInfo.CurrentCulture, texts.SummaryFormat, texts.Triggers[TriggerIndex], length);
        StepsLine = string.Format(CultureInfo.CurrentCulture, texts.StepsFormat, steps.Count, length, MacroSteps.ActionCount(steps));
        for (int i = 0; i < Steps.Count; i++)
        {
            Steps[i].Place(i == 0);
        }
    }
}
