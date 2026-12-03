using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Vibration page. Grip strength still acts under Steam, trigger vibration does not.
public sealed partial class VibrationViewModel(BlockEditor editor, EditorTexts texts, IRumble rumble) : ProfilePage(editor)
{
    private static readonly TimeSpan TestLength = TimeSpan.FromMilliseconds(700);

    public EditorTexts Texts => texts;

    [ObservableProperty]
    public partial bool GripOn { get; set; }

    [ObservableProperty]
    public partial int Strength { get; set; }

    [ObservableProperty]
    public partial bool TriggersOn { get; set; }

    [ObservableProperty]
    public partial int Level { get; set; }

    [ObservableProperty]
    public partial int Weakest { get; set; }

    [ObservableProperty]
    public partial int Strongest { get; set; }

    [ObservableProperty]
    public partial int Shield { get; set; }

    [ObservableProperty]
    public partial string TestMessage { get; set; } = "";

    protected override void Show(ProfileBlock block)
    {
        GripOn = block.RumbleOn;
        Strength = Math.Min(block.VibrationStrength, 100);
        TriggersOn = block.TriggerRumbleOn;
        Level = block.TriggerRumbleLevel;
        Weakest = block.TriggerRumbleMin;
        Strongest = block.TriggerRumbleMax;
        Shield = block.TriggerRumbleShield;
    }

    partial void OnGripOnChanged(bool value) => Change(b => b.SetRumbleOn(value));

    partial void OnStrengthChanged(int value) => Change(b => b.SetVibrationStrength(value));

    partial void OnTriggersOnChanged(bool value) => Change(b => b.SetTriggerRumbleOn(value));

    partial void OnLevelChanged(int value) => Change(b => b.SetTriggerRumbleLevel(Math.Max(1, value)));

    partial void OnShieldChanged(int value) => Change(b => b.SetTriggerRumbleShield(Math.Max(1, value)));

    // The value just moved wins and pushes the other.
    partial void OnWeakestChanged(int value) => Change(b => b.SetTriggerRumbleRange(Math.Max(1, value), Math.Max(value, Strongest)));

    partial void OnStrongestChanged(int value) => Change(b => b.SetTriggerRumbleRange(Math.Max(1, Math.Min(Weakest, value)), Math.Max(1, value)));

    [RelayCommand]
    private async Task TestAsync()
    {
        TestMessage = "";
        bool sent = await rumble.PulseAsync(1.0, TestLength, CancellationToken.None).ConfigureAwait(true);
        TestMessage = sent ? texts.TestDone : texts.TestNoPad;
    }
}
