using System.Text.Json;
using Vader.Protocol;

namespace Vader.Core.PcSide;

// Where the PC side's settings are kept (a file for the user; a fake in tests).
public interface IPcStore
{
    PcSettings Read();

    bool Write(PcSettings settings);
}

// What a pad key does on the PC instead of on the pad.
public enum PcTarget
{
    Key,
    Mouse,
}

public enum MouseButton
{
    Left,
    Right,
    Middle,
    Back,
    Forward,
    WheelUp,
    WheelDown,
}

// Code is a Windows virtual-key code for Key and a MouseButton for Mouse.
public sealed record PcBinding(int PadKey, PcTarget Target, int Code);

// The gyro moving the mouse. Key is the id of the pad key that switches it on, or Always.
// Speeds are mouse counts per 2 degrees of turn; Smoothing 0..100.
public sealed record GyroMouse(
    bool On = false,
    int Key = 12,
    bool Hold = true,
    int SpeedX = 40,
    int SpeedY = 30,
    bool InvertY = false,
    int Smoothing = 20,
    bool AutoCalibrate = true)
{
    public const int Always = -1;
}

public enum MouseStick
{
    Off,
    Left,
    Right,
}

// A stick moving the mouse. Key as in GyroMouse. Speed 1..100 is the pointer's speed at
// full tilt; Precision 0..100 slows small tilts; Click makes the stick's press the left mouse button.
public sealed record StickMouse(
    MouseStick Stick = MouseStick.Off,
    int Key = GyroMouse.Always,
    bool Hold = true,
    int Speed = 50,
    int Precision = 40,
    bool Click = true);

// Stick is null in files written before it existed; Parse fills it in.
public sealed record PcProfile(IReadOnlyList<PcBinding> Bindings, GyroMouse Gyro, StickMouse? Stick = null)
{
    public static PcProfile Empty { get; } = new([], new GyroMouse(), new StickMouse());

    public StickMouse StickSettings => Stick ?? new StickMouse();

    // Whether the pad's input stream is needed at all for this profile.
    public bool Used => Bindings.Count > 0 || Gyro.On || StickSettings.Stick != MouseStick.Off;
}

// A game whose window in front switches the pad to Slot. Path is the game's .exe.
public sealed record GameRule(string Path, string Name, int Slot);

public enum AfterGame
{
    Previous,
    First,
    Keep,
}

// The gyro's reading at rest in raw units, taken away before it moves the mouse; At is when the user
// calibrated it.
public sealed record GyroBias(double X, double Y, double Z, DateTime? At = null)
{
    public static GyroBias None { get; } = new(0, 0, 0);
}

// The PC side's settings, one PcProfile per pad slot; kept by the user in a file both the window and the tray read.
// Anything unreadable or out of range falls back to the defaults, so a damaged file never stops the tray.
public sealed record PcSettings(IReadOnlyList<PcProfile> Profiles, IReadOnlyList<GameRule> Games, bool SwitchForGames, AfterGame AfterGame, GyroBias Bias)
{
    // C, Z, M1..M4, LM, RM. XInput has no such buttons, so a key sent from the PC never doubles one the
    // game also sees.
    public static IReadOnlyList<int> BindableKeys { get; } = [18, 19, 20, 21, 16, 17, 22, 23];

    public static PcSettings Default { get; } = new([.. Enumerable.Repeat(PcProfile.Empty, SlotVersions.SlotCount)], [], true, AfterGame.Previous, GyroBias.None);

    public PcProfile Profile(int slot)
    {
        return slot >= 0 && slot < Profiles.Count ? Profiles[slot] : PcProfile.Empty;
    }

    public PcSettings WithProfile(int slot, PcProfile profile)
    {
        var all = Profiles.ToArray();
        all[slot] = profile;
        return this with { Profiles = all };
    }

    public static PcSettings Parse(byte[] json)
    {
        try
        {
            PcSettings? read = JsonSerializer.Deserialize(json, PcJsonContext.Default.PcSettings);
            return read is null ? Default : Clean(read);
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    public byte[] ToJson()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, PcJsonContext.Default.PcSettings);
    }

    private static PcSettings Clean(PcSettings read)
    {
        var profiles = new PcProfile[SlotVersions.SlotCount];
        for (int slot = 0; slot < profiles.Length; slot++)
        {
            profiles[slot] = Clean(slot < (read.Profiles?.Count ?? 0) ? read.Profiles![slot] : null);
        }
        GameRule[] games = [.. (read.Games ?? []).Where(g => g is not null && !string.IsNullOrWhiteSpace(g.Path) && g.Slot is >= 0 and < SlotVersions.SlotCount)];
        AfterGame after = Enum.IsDefined(read.AfterGame) ? read.AfterGame : AfterGame.Previous;
        return new PcSettings(profiles, games, read.SwitchForGames, after, read.Bias ?? GyroBias.None);
    }

    internal static PcProfile Clean(PcProfile? profile)
    {
        if (profile is null)
        {
            return PcProfile.Empty;
        }
        PcBinding[] bindings = [.. (profile.Bindings ?? [])
            .Where(b => b is not null && BindableKeys.Contains(b.PadKey) && Enum.IsDefined(b.Target))
            .Where(b => b.Target == PcTarget.Mouse ? Enum.IsDefined((MouseButton)b.Code) : b.Code is > 0 and < 256)
            .DistinctBy(b => b.PadKey)];
        GyroMouse g = profile.Gyro ?? new GyroMouse();
        var gyro = g with
        {
            SpeedX = Math.Clamp(g.SpeedX, 1, 100),
            SpeedY = Math.Clamp(g.SpeedY, 1, 100),
            Smoothing = Math.Clamp(g.Smoothing, 0, 100),
        };
        StickMouse s = profile.Stick ?? new StickMouse();
        var stick = s with
        {
            Stick = Enum.IsDefined(s.Stick) ? s.Stick : MouseStick.Off,
            Speed = Math.Clamp(s.Speed, 1, 100),
            Precision = Math.Clamp(s.Precision, 0, 100),
            Key = KnownKey(s.Key),
        };
        return new PcProfile(bindings, gyro with { Key = KnownKey(g.Key) }, stick);
    }

    private static int KnownKey(int key)
    {
        return key == GyroMouse.Always || ProfileBlock.MappableKeys.Contains(key) ? key : new GyroMouse().Key;
    }
}
