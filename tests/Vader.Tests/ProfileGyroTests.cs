using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class ProfileGyroTests
{
    [Fact]
    public void Gyro_reads_the_factory_block_and_writes_the_GYRO_md_example_touching_only_137_to_144()
    {
        var factory = LoggedProfile();
        var p = new ProfileBlock((byte[])factory.Clone());
        Assert.Equal("000C000419140000", HexOf(factory.AsSpan(137, 8)));
        Assert.Equal(GyroMode.Off, p.Gyro);
        Assert.Equal(12, p.GyroKey);
        Assert.False(p.GyroHold);
        Assert.Equal(4, p.GyroBoost);
        Assert.Equal(25, p.GyroSensitivity);
        Assert.Equal(0, p.GyroKey2);

        // Right stick, hold LT, no second button, sensitivity 50, boost 15.
        p.SetGyro(GyroMode.RightStick);
        p.SetGyroHold(true);
        p.SetGyroSensitivity(50);
        p.SetGyroBoost(15);
        Assert.Equal("020C010F323200FF", HexOf(p.Bytes.AsSpan(137, 8)));

        var commands = BlockWrites.Changes(Blocks.Profile, 0, factory, p.Bytes);
        Assert.Equal(3, commands.Count);
        Assert.Equal("5AA5A40600060214C6", HexOf(commands[0].AsSpan(0, 9)));
        Assert.Equal("5AA5A517007F7F7F00000000FFFFFF00000000FFFFFF020C0142", HexOf(commands[1].AsSpan(0, 26)));
        Assert.Equal("5AA5A517010F323200FF00003CFF320050FF32000133720501C9", HexOf(commands[2].AsSpan(0, 26)));
        Assert.All(Changed(factory, p.Bytes), i => Assert.InRange(i, 137, 144));
        // Smoothing kept.
        Assert.Equal(HexOf(factory.AsSpan(830, 6)), HexOf(p.Bytes.AsSpan(830, 6)));
    }

    [Fact]
    public void Gyro_setters_change_only_their_own_bytes_and_the_use_mode_follows_the_stick()
    {
        var factory = LoggedProfile();
        var p = new ProfileBlock((byte[])factory.Clone());
        string Block() => HexOf(p.Bytes.AsSpan(137, 8));

        // Both sensitivity bytes, nothing else.
        p.SetGyroSensitivity(30);
        Assert.Equal("000C00041E1E0000", Block());
        var commands = BlockWrites.Changes(Blocks.Profile, 0, factory, p.Bytes);
        Assert.Single(commands, c => c[Frame.CommandIndex] == Commands.WriteProfileStart);
        // Steering on the left stick; off keeps the rest.
        p.SetGyro(GyroMode.LeftStick);
        Assert.Equal("010C00041E1E0100", Block());
        p.SetGyro(GyroMode.Off);
        Assert.Equal("000C00041E1E0100", Block());
        p.SetGyroKey(19);
        Assert.Equal(19, p.GyroKey);

        // Key 2 only while held; holding again keeps it, and so does leaving hold.
        Assert.Throws<InvalidOperationException>(() => p.SetGyroKey2(5));
        p.SetGyroHold(true);
        Assert.Null(p.GyroKey2);
        p.SetGyroKey2(11);
        Assert.Equal(11, p.GyroKey2);
        p.SetGyroHold(true);
        Assert.Equal(11, p.GyroKey2);
        p.SetGyroHold(false);
        Assert.Equal("001300041E1E010B", Block());
        // The PC side moves the mouse: mode 3 and no key 1, as Space Station leaves them.
        var copy = new ProfileBlock((byte[])p.Bytes.Clone());
        copy.SetGyro(GyroMode.Mouse);
        Assert.Equal((GyroMode.Mouse, 0xFF), (copy.Gyro, copy.GyroKey));

        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetGyro((GyroMode)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetGyroSensitivity(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetGyroBoost(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetGyroKey(24));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetGyroKey(0xFF));
    }

    [Fact]
    public void A_stick_mode_after_Space_Stations_mouse_block_gets_LT_back_as_key_1()
    {
        var mouse = new ProfileBlock(LoggedProfile());
        Convert.FromHexString("03FF0000191900FF").CopyTo(mouse.Bytes, 137);
        Assert.Equal(GyroMode.Mouse, mouse.Gyro);
        mouse.SetGyro(GyroMode.RightStick);
        Assert.Equal("020C0000191900FF", HexOf(mouse.Bytes.AsSpan(137, 8)));
    }
}
