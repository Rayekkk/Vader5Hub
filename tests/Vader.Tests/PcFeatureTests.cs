using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class PcFeatureTests
{
    private const int Slot = 1;

    [Fact]
    public void Mouse_mode_sets_the_pads_gyro_to_mouse_and_switches_the_trays_gyro_mouse_on_and_off()
    {
        var (connection, shell, store) = Open(ShellPage.Gyro);
        GyroViewModel gyro = shell.Editors.Gyro;

        gyro.Mode = 3;

        Assert.Equal(GyroMode.Mouse, new ProfileBlock(connection.Stored[BlockKind.Profile]).Gyro);
        Assert.True(store.Stored.Profile(Slot).Gyro.On);
        Assert.True(gyro.IsMouse);
        Assert.False(gyro.IsOn);
        gyro.Mode = 2;
        Assert.False(store.Stored.Profile(Slot).Gyro.On);
    }

    [Fact]
    public void Mouse_settings_are_stored_for_the_active_slot()
    {
        var (_, shell, store) = Open(ShellPage.Gyro);
        GyroMouseViewModel mouse = shell.Editors.GyroMouse;

        mouse.SpeedX = 70;
        mouse.InvertY = true;
        mouse.KeyIndex = mouse.KeyNames.Count - 1;

        GyroMouse stored = store.Stored.Profile(Slot).Gyro;
        Assert.Equal((70, true, GyroMouse.Always), (stored.SpeedX, stored.InvertY, stored.Key));
        Assert.Equal(PcProfile.Empty, store.Stored.Profile(0));
    }

    [Fact]
    public void Stick_mouse_settings_are_stored_for_the_active_slot_and_kept_while_it_is_off()
    {
        var (_, shell, store) = Open(ShellPage.Sticks);
        StickMouseViewModel mouse = shell.Editors.StickMouse;
        Assert.False(mouse.On);
        Assert.False(mouse.KeyChosen);

        mouse.Stick = 2;
        mouse.KeyIndex = 0;
        mouse.Action = 0;
        mouse.Speed = 80;
        mouse.Click = false;

        StickMouse stored = store.Stored.Profile(Slot).StickSettings;
        Assert.Equal(new StickMouse(MouseStick.Right, 12, Hold: false, Speed: 80, Click: false), stored);
        Assert.True(mouse.On);
        Assert.True(mouse.KeyChosen);
        Assert.True(store.Stored.Profile(Slot).Used);
        mouse.Stick = 0;
        Assert.Equal(80, store.Stored.Profile(Slot).StickSettings.Speed);
        Assert.False(store.Stored.Profile(Slot).Used);
    }

    [Fact]
    public void Calibration_watches_the_pad_until_it_rests_and_keeps_the_bias_with_its_time()
    {
        var (connection, shell, store) = Open(ShellPage.Gyro);
        GyroMouseViewModel mouse = shell.Editors.GyroMouse;

        mouse.CalibrateCommand.Execute(null);
        Assert.Equal((int)InputFeed.Full, connection.Sent.Last(r => r.Kind == RequestKind.WatchInput).Value);
        for (int i = 0; i <= 1600 && mouse.Calibrating; i++)
        {
            connection.Feed(new InputSnapshot(new InputReport { Gyro = new Vector3(12, -7, 3) }, 500, i * 2000L, Paced: false));
        }

        Assert.False(mouse.Calibrating);
        Assert.Equal((12.0, -7.0, EditorTests.Now), (store.Stored.Bias.X, store.Stored.Bias.Y, store.Stored.Bias.At!.Value));
        Assert.Equal((int)InputFeed.Off, connection.Sent.Last(r => r.Kind == RequestKind.WatchInput).Value);
    }

    [Fact]
    public void A_running_program_is_added_for_the_active_slot_and_its_slot_and_removal_are_stored()
    {
        var source = new FakeGames([new GameCandidate(@"C:\G\game.exe", "Game"), new GameCandidate(@"C:\G\other.exe", "Other")]);
        var (_, shell, store) = Open(ShellPage.Profiles, source);
        GamesViewModel games = shell.Games;

        games.OpenPickerCommand.Execute(null);
        Assert.Equal(2, games.Candidates.Count);
        games.PickCommand.Execute(games.Candidates[0]);

        Assert.Equal([new GameRule(@"C:\G\game.exe", "Game", Slot)], store.Stored.Games);
        games.OpenPickerCommand.Execute(null);
        Assert.Single(games.Candidates);
        games.Games[0].SlotIndex = 3;
        Assert.Equal(3, store.Stored.Games[0].Slot);
        games.AfterIndex = (int)AfterGame.Keep;
        Assert.Equal(AfterGame.Keep, store.Stored.AfterGame);
        games.RemoveCommand.Execute(games.Games[0]);
        Assert.Empty(store.Stored.Games);
    }

    private static (FakeConnection, ShellViewModel, MemoryPcStore) Open(ShellPage page, IGameSource? games = null)
    {
        var store = new MemoryPcStore();
        var (connection, _) = EditorTests.Open();
        var shell = new ShellViewModel(connection, UiTexts.Polish, null, now: () => EditorTests.Now, pcStore: store, gameSource: games) { Page = page };
        return (connection, shell, store);
    }

    private sealed class FakeGames(GameCandidate[] running) : IGameSource
    {
        public IReadOnlyList<GameCandidate> Running()
        {
            return running;
        }

        public GameCandidate? PickExe()
        {
            return null;
        }
    }
}
