using System.Text;
using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class PcSideTests
{
    private const int M1 = 18;
    private const int M2 = 19;
    private const int VkShift = 0x10;

    [Fact]
    public void Settings_survive_a_round_trip_and_a_damaged_file_gives_the_defaults()
    {
        PcSettings settings = PcSettings.Default.WithProfile(1, new PcProfile([new PcBinding(M2, PcTarget.Key, VkShift)], new GyroMouse(On: true)))
            with
        { Games = [new GameRule(@"C:\Games\Game.exe", "Game", 1)] };

        PcSettings read = PcSettings.Parse(settings.ToJson());

        Assert.Equal(settings.Profile(1).Bindings, read.Profile(1).Bindings);
        Assert.True(read.Profile(1).Gyro.On);
        Assert.Equal(settings.Games, read.Games);
        Assert.Equal(PcSettings.Default.Profiles.Count, PcSettings.Parse(Encoding.UTF8.GetBytes("{ nope")).Profiles.Count);
    }

    [Fact]
    public void Bindings_on_keys_xinput_has_and_impossible_codes_are_dropped_when_read()
    {
        PcSettings settings = PcSettings.Default.WithProfile(0, new PcProfile(
            [new PcBinding(4, PcTarget.Key, VkShift), new PcBinding(M1, PcTarget.Mouse, 99), new PcBinding(M2, PcTarget.Key, VkShift)], new GyroMouse()));

        PcSettings read = PcSettings.Parse(settings.ToJson());

        Assert.Equal([new PcBinding(M2, PcTarget.Key, VkShift)], read.Profile(0).Bindings);
    }

    [Fact]
    public void A_bound_paddle_holds_its_key_as_long_as_the_paddle_and_steam_releases_it()
    {
        var output = new FakeOutput();
        var input = new PcInput(output);
        var profile = new PcProfile([new PcBinding(M2, PcTarget.Key, VkShift), new PcBinding(M1, PcTarget.Mouse, (int)MouseButton.Right)], new GyroMouse());
        input.Use(profile, GyroBias.None);

        input.Feed(At(0, PadButtons.M2));
        input.Feed(At(2, PadButtons.M2 | PadButtons.M1));
        input.Feed(At(4, PadButtons.M1));
        input.Use(PcProfile.Empty, GyroBias.None);
        input.Feed(At(6, PadButtons.M2));

        Assert.Equal(["key 16 down", "mouse Right down", "key 16 up", "mouse Right up"], output.Log);
    }

    [Fact]
    public void The_last_keyboard_key_pressed_repeats_while_held_as_on_a_keyboard()
    {
        var output = new FakeOutput();
        var input = new PcInput(output);
        var shift = new PcBinding(M2, PcTarget.Key, VkShift);
        var k = new PcBinding(M1, PcTarget.Key, 0x4B);
        input.Use(new PcProfile([shift, k, new PcBinding(4, PcTarget.Mouse, (int)MouseButton.Left)], new GyroMouse()), GyroBias.None);

        input.Feed(At(0, PadButtons.M2));
        Assert.Equal(shift, input.Repeating);
        input.Feed(At(2, PadButtons.M2 | PadButtons.M1));
        Assert.Equal(k, input.Repeating);
        input.Repeat();
        // A mouse button never repeats, and pressing one does not stop the key's repeat.
        input.Feed(At(4, PadButtons.M2 | PadButtons.M1 | (PadButtons)(1u << 4)));
        Assert.Equal(k, input.Repeating);
        // Windows stops repeating when the last key pressed is released, even with another one still held.
        input.Feed(At(6, PadButtons.M2));
        Assert.Null(input.Repeating);
        input.Repeat();
        input.Feed(At(8, PadButtons.M1));
        input.Use(PcProfile.Empty, GyroBias.None);
        Assert.Null(input.Repeating);

        Assert.Equal(["key 16 down", "key 75 down", "key 75 down", "mouse Left down", "key 75 up", "mouse Left up", "key 16 up", "key 75 down", "key 75 up"], output.Log);
    }

    [Theory]
    [InlineData(0, 0, 250, 400)]
    [InlineData(1, 31, 500, 33)]
    [InlineData(3, 31, 1000, 33)]
    [InlineData(9, -1, 1000, 400)]
    public void Windows_repeat_settings_become_a_delay_and_an_interval(int delay, int speed, int firstMs, int everyMs)
    {
        (TimeSpan first, TimeSpan every) = KeyRepeatTiming.From(delay, speed);

        Assert.Equal(firstMs, first.TotalMilliseconds);
        Assert.Equal(everyMs, every.TotalMilliseconds);
    }

    [Fact]
    public void The_gyro_moves_the_mouse_only_while_its_key_is_held_and_without_its_bias()
    {
        var output = new FakeOutput();
        var input = new PcInput(output);
        input.Use(new PcProfile([], new GyroMouse(On: true, Key: 12, Smoothing: 0, SpeedX: 40)), new GyroBias(0, 0, 100));

        for (int i = 0; i <= 100; i++)
        {
            // 100 is the bias: at rest nothing moves even with LT held.
            input.Feed(At(i * 2, PadButtons.LT, gyroZ: 100));
        }
        Assert.Equal(0, output.Moved.X);
        for (int i = 101; i <= 600; i++)
        {
            // 1638 units below the bias = 100 °/s of turn to the right for one second: 100 ° × 40 × 0.5 = 2000 counts.
            input.Feed(At(i * 2, PadButtons.LT, gyroZ: -1538));
        }
        Assert.InRange(output.Moved.X, 1950, 2050);
        int before = output.Moved.X;
        input.Feed(At(1202, PadButtons.None, gyroZ: -1538));
        input.Feed(At(1204, PadButtons.None, gyroZ: -1538));
        Assert.Equal(before, output.Moved.X);
    }

    [Fact]
    public void A_still_pad_gives_its_bias_and_a_movement_starts_the_window_again()
    {
        var rest = new RestDetector(1_000_000);
        GyroBias? found = null;
        for (int i = 0; i <= 800 && found is null; i++)
        {
            short wobble = (short)(i % 2 == 0 ? 10 : -10);
            Vector3 gyro = i == 200 ? new Vector3(500, 0, 0) : new Vector3((short)(30 + wobble), -12, 4);
            found = rest.Add(gyro, i * 2000L);
        }

        Assert.NotNull(found);
        Assert.InRange(found.X, 29, 31);
        Assert.InRange(found.Y, -12.5, -11.5);
    }

    [Fact]
    public void A_game_in_front_switches_its_slot_and_leaving_it_goes_back()
    {
        var games = new GameSwitch();
        PcSettings settings = PcSettings.Default with { Games = [new GameRule(@"C:\G\game.exe", "Game", 2)] };

        Assert.Null(games.Decide(@"C:\G\GAME.exe", 0, settings));
        Assert.Equal(2, games.Decide(@"C:\G\game.exe", 0, settings));
        Assert.Null(games.Decide(@"C:\G\game.exe", 3, settings));
        Assert.Null(games.Decide(@"C:\Windows\explorer.exe", 3, settings));
        Assert.Equal(0, games.Decide(@"C:\Windows\explorer.exe", 3, settings));
        Assert.Null(games.Decide(@"C:\Windows\explorer.exe", 0, settings));
        Assert.Null(games.Decide(@"C:\G\game.exe", 0, settings with { SwitchForGames = false }));
    }

    [Fact]
    public void A_switch_the_service_did_not_make_is_asked_again()
    {
        var games = new GameSwitch();
        PcSettings settings = PcSettings.Default with { Games = [new GameRule(@"C:\G\game.exe", "Game", 2)] };
        Assert.Null(games.Decide(@"C:\G\game.exe", 0, settings));
        Assert.Equal(2, games.Decide(@"C:\G\game.exe", 0, settings));

        games.Failed();

        Assert.Equal(2, games.Decide(@"C:\G\game.exe", 0, settings));
        // Coming back afterwards still returns to the slot before the game.
        Assert.Null(games.Decide(@"C:\Windows\explorer.exe", 2, settings));
        Assert.Equal(0, games.Decide(@"C:\Windows\explorer.exe", 2, settings));
    }

    [Fact]
    public void A_stick_at_full_tilt_moves_the_pointer_at_its_speed_and_a_resting_one_not_at_all()
    {
        var output = new FakeOutput();
        var input = new PcInput(output);
        input.Use(new PcProfile([], new GyroMouse(), new StickMouse(MouseStick.Right, Speed: 50)), GyroBias.None);

        for (int ms = 0; ms <= 1000; ms += 2)
        {
            input.Feed(Stick(ms, x: 32767, y: 0));
        }
        Assert.InRange(output.Moved.X, 1490, 1500);
        Assert.Equal(0, output.Moved.Y);
        for (int ms = 1002; ms <= 2000; ms += 2)
        {
            input.Feed(Stick(ms, x: 2000, y: -3000));
        }
        Assert.InRange(output.Moved.X, 1490, 1500);
    }

    [Fact]
    public void Tilting_up_moves_the_pointer_up_and_the_stick_press_is_the_left_button_while_on()
    {
        var output = new FakeOutput();
        var input = new PcInput(output);
        input.Use(new PcProfile([], new GyroMouse(), new StickMouse(MouseStick.Left, Key: 12)), GyroBias.None);

        input.Feed(Stick(0, 0, 32767, PadButtons.LT));
        input.Feed(Stick(20, 0, 32767, PadButtons.LT | PadButtons.L3));
        input.Feed(Stick(40, 0, 32767, PadButtons.L3));
        input.Feed(Stick(60, 0, 32767, PadButtons.L3));

        Assert.True(output.Moved.Y < 0);
        Assert.Equal(0, output.Moved.X);
        Assert.Equal(["mouse Left down", "mouse Left up"], output.Log);
    }

    [Fact]
    public void A_file_from_before_the_stick_mouse_reads_with_it_off()
    {
        byte[] old = System.Text.Encoding.UTF8.GetBytes("""{"profiles":[{"bindings":[],"gyro":{"on":true}}],"games":[],"switchForGames":true,"afterGame":"previous","bias":{"x":0,"y":0,"z":0}}""");

        PcSettings read = PcSettings.Parse(old);

        Assert.Equal(new StickMouse(), read.Profile(0).StickSettings);
        Assert.True(read.Profile(0).Gyro.On);
    }

    private static InputSnapshot Stick(int ms, short x, short y, PadButtons buttons = PadButtons.None)
    {
        return new InputSnapshot(new InputReport { Buttons = buttons, RightX = x, RightY = y, LeftX = x, LeftY = y }, 500, ms * 1000L, Paced: false);
    }

    private static InputSnapshot At(int ms, PadButtons buttons, short gyroY = 0, short gyroZ = 0)
    {
        return new InputSnapshot(new InputReport { Buttons = buttons, Gyro = new Vector3(0, gyroY, gyroZ) }, 500, ms * 1000L, Paced: false);
    }

    private sealed class FakeOutput : IPcOutput
    {
        public List<string> Log { get; } = [];

        public (int X, int Y) Moved { get; private set; }

        public void Key(int virtualKey, bool down)
        {
            Log.Add($"key {virtualKey} {(down ? "down" : "up")}");
        }

        public void Mouse(MouseButton button, bool down)
        {
            Log.Add($"mouse {button} {(down ? "down" : "up")}");
        }

        public void Move(int dx, int dy)
        {
            Moved = (Moved.X + dx, Moved.Y + dy);
        }
    }
}
