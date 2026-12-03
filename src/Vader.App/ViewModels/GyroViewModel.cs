using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Gyro page. Mouse mode (3) leaves the cursor to the tray (GyroMouseViewModel, PcAgent), so the PC
// side's GyroMouse.On follows it; aiming or steering follows the stick as Space Station ties them.
public sealed partial class GyroViewModel : ProfilePage
{
    private const int MouseMode = (int)GyroMode.Mouse;

    private readonly BlockEditor editor;
    private readonly PcEditor pc;

    public GyroViewModel(BlockEditor editor, EditorTexts texts, PcEditor pc) : base(editor)
    {
        this.editor = editor;
        this.pc = pc;
        Texts = texts;
        KeyNames = [.. ProfileBlock.MappableKeys.Select(ButtonTexts.Name)];
        Key2Names = [texts.NoKey, .. KeyNames];
    }

    public EditorTexts Texts { get; }

    public IReadOnlyList<string> KeyNames { get; }

    public IReadOnlyList<string> Key2Names { get; }

    // 0 off, 1 left stick, 2 right stick, 3 mouse.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOn), nameof(IsMouse))]
    public partial int Mode { get; set; }

    [ObservableProperty]
    public partial int KeyIndex { get; set; }

    // 0 click, 1 hold.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HoldsKey))]
    public partial int Action { get; set; }

    [ObservableProperty]
    public partial int Key2Index { get; set; }

    [ObservableProperty]
    public partial int Sensitivity { get; set; }

    [ObservableProperty]
    public partial int Boost { get; set; }

    // The pad's own gyro settings act only when it drives a stick.
    public bool IsOn => Mode is 1 or 2;

    public bool IsMouse => Mode == MouseMode;

    public bool HoldsKey => IsOn && Action == 1;

    protected override void Show(ProfileBlock block)
    {
        Mode = Enum.IsDefined(block.Gyro) ? (int)block.Gyro : 0;
        MouseFollows(Mode);
        // -1, an empty list, for a key this window does not offer; nothing is written until one is chosen.
        KeyIndex = IndexOf(block.GyroKey);
        Action = block.GyroHold ? 1 : 0;
        Key2Index = block.GyroKey2 is { } key2 ? Offered(key2) : 0;
        Sensitivity = Math.Min(block.GyroSensitivity, 100);
        Boost = Math.Min(block.GyroBoost, 100);
    }

    partial void OnModeChanged(int value)
    {
        Change(b => b.SetGyro((GyroMode)value));
        MouseFollows(value);
    }

    // Also when shown: a slot set to mouse in Space Station moves the cursor here too.
    private void MouseFollows(int mode)
    {
        bool on = mode == MouseMode;
        if (editor.Slot is { } slot && pc.Settings.Profile(slot).Gyro.On != on)
        {
            pc.ChangeProfile(slot, p => p with { Gyro = p.Gyro with { On = on } });
        }
    }

    partial void OnKeyIndexChanged(int value)
    {
        if (value >= 0)
        {
            Change(b => b.SetGyroKey(ProfileBlock.MappableKeys[value]));
        }
    }

    partial void OnActionChanged(int value) => Change(b => b.SetGyroHold(value == 1));

    partial void OnKey2IndexChanged(int value)
    {
        // The pad keeps a second key only while held; -1 is a list without a selection.
        if (value >= 0 && HoldsKey)
        {
            Change(b => b.SetGyroKey2(value > 0 ? ProfileBlock.MappableKeys[value - 1] : null));
        }
    }

    partial void OnSensitivityChanged(int value) => Change(b => b.SetGyroSensitivity(value));

    partial void OnBoostChanged(int value) => Change(b => b.SetGyroBoost(value));

    private static int Offered(int key)
    {
        int i = IndexOf(key);
        return i < 0 ? -1 : i + 1;
    }

    private static int IndexOf(int key)
    {
        for (int i = 0; i < ProfileBlock.MappableKeys.Count; i++)
        {
            if (ProfileBlock.MappableKeys[i] == key)
            {
                return i;
            }
        }
        return -1;
    }
}
