using Vader.Protocol;

namespace Vader.App.Services;

// A profile and a light block made up for the off-screen renders, close to ones recorded from a real pad:
// M2 on turbo, the right stick quick, gyro on the right stick, a rainbow at brightness 20.
internal static class SampleBlocks
{
    private const int KeyEntries = 32;

    internal static byte[] Profile(int slot, string title)
    {
        var bytes = new byte[Blocks.Profile.Length];
        bytes[0] = 2;
        bytes[1] = 3;
        Array.Fill(bytes, (byte)0xFF, ProfileBlock.KeyMapIndex, KeyEntries * 3);
        var p = new ProfileBlock(bytes);
        p.SetTitle(title);
        p.SetKeyTarget(19, 4);
        p.SetKeyTurbo(19, TurboMode.Hold, 15);
        p.SetKeyTurbo(4, TurboMode.Toggle, 10);
        p.SetStick(Side.Left, StickCurve.Default, 5, 0);
        p.SetStick(Side.Right, StickCurve.Quick, 5, 0);
        p.SetTriggerRange(Side.Left, 0, 255);
        p.SetTriggerRange(Side.Right, 26, 191);
        p.SetGyro(slot == 1 ? GyroMode.RightStick : GyroMode.Off);
        p.SetGyroKey(12);
        p.SetGyroHold(true);
        p.SetGyroSensitivity(25);
        p.SetGyroBoost(4);
        p.SetRumbleOn(true);
        p.SetVibrationStrength(50);
        p.SetTriggerRumbleOn(true);
        p.SetTriggerRumbleLevel(50);
        p.SetTriggerRumbleRange(20, 45);
        p.SetTriggerRumbleShield(5);
        return bytes;
    }

    // Two sample macros and a reload on Z, for the Macros page; M1 and M2 hold them in Profile's key map
    // only where a test sets it, since the renders show the macro list, not the Buttons page.
    internal static byte[] Macros()
    {
        const byte a = 4;
        const byte b = 5;
        const byte x = 7;
        Macro[] macros =
        [
            new(18, MacroTrigger.Once, 50, [new(0, a, MacroEvent.Press), new(60, a, MacroEvent.Release)], "Quick shot"),
            new(19, MacroTrigger.WhileHeld, 100,
            [
                new(0, a, MacroEvent.Press), new(20, a, MacroEvent.Release), new(50, b, MacroEvent.Press), new(90, b, MacroEvent.Release),
                new(100, (byte)StickPosition.Up, MacroEvent.LeftStick), new(180, (byte)StickPosition.Center, MacroEvent.LeftStick),
            ], "Combo"),
            new(17, MacroTrigger.Toggle, 400, [new(0, x, MacroEvent.Press), new(800, x, MacroEvent.Release)], "Reload"),
        ];
        return MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, macros));
    }

    internal static byte[] Lights(bool off)
    {
        var blob = new byte[Blocks.Lights.Length];
        blob[1] = 3;
        blob[7] = Vader.Protocol.Lights.Leds;
        Array.Fill(blob, (byte)0xFF, 10, 10);
        if (off)
        {
            return Vader.Protocol.Lights.Build(blob, new LightSettings(LightMode.Off, 100, 1, []));
        }
        Rgb[,] rainbow = LightStyles.Frames(LightStyle.Rainbow, [], reverse: false);
        return Vader.Protocol.Lights.WithFrames(blob, rainbow, brightness: 20, period: 4);
    }
}
