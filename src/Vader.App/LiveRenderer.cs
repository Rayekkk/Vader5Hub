using System.Globalization;
using System.IO;
using System.Windows;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.App.Views;
using Vader.Core.Blocks;
using Vader.Core.PcSide;
using Wpf.Ui.Appearance;

namespace Vader.App;

// Renders the live window in sample states off-screen, light and dark, for review from files.
internal static class LiveRenderer
{
    internal static int RenderAll(Application app, string folder, CultureInfo culture)
    {
        Directory.CreateDirectory(folder);
        UiTexts texts = UiTexts.For(null, culture);
        foreach (var mode in new[] { ApplicationTheme.Light, ApplicationTheme.Dark })
        {
            Theme.Load(app, mode);
            string suffix = mode == ApplicationTheme.Dark ? "dark" : "light";
            foreach (var (name, state) in SampleConnection.All)
            {
                var model = new ShellViewModel(new SampleConnection(state), texts, null);
                PageRenderer.Render(new Shell { DataContext = model }, Path.Combine(folder, $"live-{name}-{suffix}.png"));
            }
            var explained = Steam(texts);
            explained.ToggleExplanationCommand.Execute(null);
            PageRenderer.Render(new Shell { DataContext = explained }, Path.Combine(folder, $"live-steam-explained-{suffix}.png"));
            // The editor pages as they are outside Steam; Buttons also under Steam, where it is locked.
            ShellViewModel locked = Steam(texts);
            locked.Page = ShellPage.Buttons;
            PageRenderer.Render(new Shell { DataContext = locked }, Path.Combine(folder, $"page-buttons-steam-{suffix}.png"));
            // A Flydigi effect: Solid, one colour.
            var flow = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null) { Page = ShellPage.Lights };
            flow.Editors.Lights.EffectIndex = 3;
            PageRenderer.Render(new Shell { DataContext = flow }, Path.Combine(folder, $"page-lights-flow-{suffix}.png"));
            // Breath: the list of colours, the second one selected.
            var breath = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null) { Page = ShellPage.Lights };
            breath.Editors.Lights.EffectIndex = 1;
            breath.Editors.Lights.Colours.SelectCommand.Execute(breath.Editors.Lights.Colours.Colors[1]);
            PageRenderer.Render(new Shell { DataContext = breath }, Path.Combine(folder, $"page-lights-breath-{suffix}.png"));
            // Custom made from a pattern: three colours flowing to the left.
            var pattern = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null) { Page = ShellPage.Lights };
            CustomLightsViewModel custom = pattern.Editors.Lights.Custom;
            custom.PatternIndex = 1;
            custom.Colours.AddCommand.Execute(null);
            custom.DirectionIndex = 1;
            PageRenderer.Render(new Shell { DataContext = pattern }, Path.Combine(folder, $"page-lights-pattern-{suffix}.png"), 1300);
            foreach (ShellPage page in new[] { ShellPage.Overview, ShellPage.Buttons, ShellPage.Sticks, ShellPage.Gyro, ShellPage.Vibration, ShellPage.Lights, ShellPage.Macros, ShellPage.Test, ShellPage.Profiles, ShellPage.Settings })
            {
                ShellViewModel model = Editors.IsProfilePage(page) || page == ShellPage.Lights
                    ? new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null)
                    : Steam(texts);
                model.Page = page;
                model.Test.Show(SampleConnection.SampleInput);
                PageRenderer.Render(new Shell { DataContext = model }, Path.Combine(folder, $"page-{page.ToString().ToLowerInvariant()}-{suffix}.png"));
                PageRenderer.Render(new Shell { DataContext = model }, Path.Combine(folder, $"narrow-{page.ToString().ToLowerInvariant()}-{suffix}.png"), MainWindow.SmallestHeight + 120, MainWindow.SmallestWidth);
            }
            // A macro being edited: the second step's editors open and the change not yet applied.
            var editing = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null) { Page = ShellPage.Macros };
            MacroItem combo = editing.Editors.Macros.Macros[1];
            editing.Editors.Macros.Selected = combo;
            combo.SelectedStep = combo.Steps[1];
            combo.Steps[1].DelayMs = 35;
            PageRenderer.Render(new Shell { DataContext = editing }, Path.Combine(folder, $"page-macros-editing-{suffix}.png"));
            PageRenderer.Render(new Shell { DataContext = editing }, Path.Combine(folder, $"narrow-macros-editing-{suffix}.png"), MainWindow.SmallestHeight + 120, MainWindow.SmallestWidth);
            // The PC side: keys and a mouse button on the paddles, the gyro as a mouse, two games.
            var pc = new PcSettings(
                [PcProfile.Empty, new PcProfile([new PcBinding(19, PcTarget.Key, 0xA0), new PcBinding(20, PcTarget.Mouse, (int)MouseButton.Right)], new GyroMouse(On: true), new StickMouse(MouseStick.Right)), PcProfile.Empty, PcProfile.Empty],
                [new GameRule(@"C:\Games\Cyberpunk 2077ind\Cyberpunk2077.exe", "Cyberpunk 2077", 1), new GameRule(@"C:\Games\ForzaHorizon5\ForzaHorizon5.exe", "Forza Horizon 5", 2)],
                true, AfterGame.Previous, GyroBias.None);
            foreach (ShellPage page in new[] { ShellPage.Buttons, ShellPage.Sticks, ShellPage.Gyro, ShellPage.Profiles })
            {
                var withPc = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null, pcStore: new MemoryPcStore(pc)) { Page = page };
                if (page == ShellPage.Gyro)
                {
                    withPc.Editors.Gyro.Mode = 3;
                }
                // The stick mouse section sits below the triggers.
                double height = page == ShellPage.Sticks ? 1260 : PageRenderer.Height;
                PageRenderer.Render(new Shell { DataContext = withPc }, Path.Combine(folder, $"page-pc-{page.ToString().ToLowerInvariant()}-{suffix}.png"), height);
            }
            RenderFileQuestion(texts, Path.Combine(folder, $"page-profiles-file-{suffix}.png"));
            var reset = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null) { Page = ShellPage.Profiles };
            reset.Profiles.File.ResetCommand.Execute(null);
            PageRenderer.Render(new Shell { DataContext = reset }, Path.Combine(folder, $"page-profiles-reset-{suffix}.png"), 1500);
            // The dock: a wave gradient, then the user's own animation.
            foreach (var (name, effect) in new[] { ("dock", 5), ("dock-custom", DockViewModel.CustomIndex) })
            {
                var withDock = new ShellViewModel(new SampleConnection(LiveSamples.WithDock(SampleConnection.All[1].State)), texts, null,
                    dock: LiveSamples.DockServices())
                { Page = ShellPage.Dock };
                withDock.Dock.EffectIndex = effect;
                LiveSamples.SampleAnimation(withDock.Dock, effect);
                PageRenderer.Render(new Shell { DataContext = withDock }, Path.Combine(folder, $"page-{name}-{suffix}.png"), 1150);
            }
            var released = new ShellViewModel(new SampleConnection(LiveSamples.WithDock(SampleConnection.All[1].State, released: true)), texts, null,
                dock: LiveSamples.DockServices())
            { Page = ShellPage.Dock };
            PageRenderer.Render(new Shell { DataContext = released }, Path.Combine(folder, $"page-dock-released-{suffix}.png"));
            LiveSamples.RenderFirmware(texts, Path.Combine(folder, $"page-settings-firmware-{suffix}.png"));
            LiveSamples.RenderRoundness(texts, Path.Combine(folder, $"page-test-round-{suffix}.png"));
            LiveSamples.RenderMyEffects(texts, Path.Combine(folder, $"page-lights-mine-{suffix}.png"));
            // Every key held at once, to check each highlight sits on its key.
            ShellViewModel all = Steam(texts);
            all.Page = ShellPage.Test;
            all.Test.Show(SampleConnection.SampleInput with { Report = SampleConnection.SampleInput.Report with { Buttons = (Protocol.PadButtons)0x0BFF_FFFF } });
            PageRenderer.Render(new Shell { DataContext = all }, Path.Combine(folder, $"page-test-all-keys-{suffix}.png"));
        }
        app.Shutdown();
        return 0;
    }

    // The Profiles page after a file was picked: the card that asks before loading it.
    private static void RenderFileQuestion(UiTexts texts, string file)
    {
        ServiceState state = SampleConnection.All[1].State;
        var sample = new ProfileFile(ProfileFile.CurrentFormat, new DateTime(2026, 11, 28, 18, 5, 0), state.Status?.PadFirmware, "Racing",
            SampleBlocks.Profile(2, "Racing"), SampleBlocks.Lights(off: false), SampleBlocks.Macros(),
            new PcProfile([new PcBinding(20, PcTarget.Key, 0xA0)], new GyroMouse(On: true)));
        var model = new ShellViewModel(new SampleConnection(state), texts, null, profileFiles: new PickedFile(sample.ToJson())) { Page = ShellPage.Profiles };
        _ = model.Profiles.File.OpenCommand.ExecuteAsync(null);
        PageRenderer.Render(new Shell { DataContext = model }, file, 1500);
    }

    private sealed class PickedFile(byte[] content) : IProfileFiles
    {
        public string? Save(string name, byte[] content, string filter) => null;

        public (string Name, byte[]? Content)? Open(string filter) => ("Racing.vaderprofile", content);
    }

    private static ShellViewModel Steam(UiTexts texts)
    {
        return new ShellViewModel(new SampleConnection(SampleConnection.All[0].State), texts, null);
    }
}
