using System.Text;
using System.Text.Json.Nodes;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.App.Views;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App;

// More live renders: pages whose state comes from a click or from moving the pad.
internal static class LiveSamples
{
    // Custom with three saved effects; the first is the one the sample pad plays.
    internal static void RenderMyEffects(UiTexts texts, string file)
    {
        Rgb red = new(0xFF, 0, 0);
        Rgb blue = new(0x30, 0x40, 0xFF);
        var police = new Rgb[Lights.Frames, Lights.Leds];
        for (int f = 0; f < Lights.Frames; f++)
        {
            for (int led = 0; led < Lights.Leds; led++)
            {
                police[f, led] = (led < Lights.Leds / 2) == (f % 2 == 0) ? red : blue;
            }
        }
        var presets = new MemoryLightPresets(new Core.PcSide.LightPresetList(
        [
            Core.PcSide.LightPreset.From("Tęcza po mojemu", LightStyles.Frames(LightStyle.Rainbow, [], reverse: false), 20, 4),
            Core.PcSide.LightPreset.From("Policja", police, 80, 3),
            Core.PcSide.LightPreset.From("Ognisko", LightStyles.Frames(LightStyle.Flow, [new(0xFF, 0x30, 0), new(0xFF, 0x90, 0)], reverse: false), 60, 2),
        ]));
        var model = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null, lights: new LightServices(presets, new NoColorPicker()))
        {
            Page = ShellPage.Lights,
        };
        PageRenderer.Render(new Shell { DataContext = model }, file, 1400);
    }

    // The Settings page after both checks found something newer: pad firmware and this program.
    internal static void RenderFirmware(UiTexts texts, string file)
    {
        var support = new SupportServices(new OfferingServer(), new NoSpaceStationApp(), new NoDiagnostics(), new OfferingUpdates());
        var model = new ShellViewModel(new SampleConnection(SampleConnection.All[1].State), texts, null, support: support) { Page = ShellPage.Settings };
        _ = model.Hardware.Firmware.CheckCommand.ExecuteAsync(null);
        _ = model.Hardware.Update.CheckCommand.ExecuteAsync(null);
        PageRenderer.Render(new Shell { DataContext = model }, file, toEnd: true);
    }

    // The Test page after both sticks were circled: the left one with a square range, the right one round.
    internal static void RenderRoundness(UiTexts texts, string file)
    {
        var model = new ShellViewModel(new SampleConnection(SampleConnection.All[0].State), texts, null) { Page = ShellPage.Test };
        InputSnapshot sample = SampleConnection.SampleInput;
        for (int i = 0; i < 360; i += 2)
        {
            double a = i * Math.PI / 180;
            double square = 1 / Math.Max(Math.Abs(Math.Cos(a)), Math.Abs(Math.Sin(a)));
            short Axis(double v) => (short)Math.Clamp(v * 32767, -32767, 32767);
            InputReport report = sample.Report with
            {
                LeftX = Axis(square * Math.Cos(a) * 0.97),
                LeftY = Axis(square * Math.Sin(a) * 0.97),
                RightX = Axis(Math.Cos(a) * 0.99),
                RightY = Axis(Math.Sin(a) * 0.99),
            };
            model.Test.Show(sample with { Report = report });
        }
        PageRenderer.Render(new Shell { DataContext = model }, file, 1500);
    }

    private sealed class OfferingUpdates : IAppUpdates
    {
        public Version Current { get; } = new(1, 0, 0);

        public Task<Core.AppRelease?> LatestAsync(CancellationToken cancel)
        {
            return Task.FromResult<Core.AppRelease?>(new(new Version(1, 1, 0), "", "Vader5Hub-1.1.0-Setup-x64.exe", "", new byte[32], 1));
        }

        public Task<string> DownloadAsync(Core.AppRelease release, CancellationToken cancel) => throw new NotSupportedException();

        public bool InstallAndExit(string installer) => false;
    }

    private sealed class OfferingServer : IFirmwareServer
    {
        public Task<byte[]> AskAsync(byte[] request, CancellationToken cancel)
        {
            var pad = new JsonObject { ["version"] = "7.1.5.6", ["info"] = "Sample note one" + Environment.NewLine + "Sample note two", ["is_push"] = true };
            var answer = new JsonObject { ["code"] = 200, ["data"] = new JsonObject { ["chip_list"] = new JsonObject { ["main_chip"] = pad } } };
            return Task.FromResult(Encoding.UTF8.GetBytes(answer.ToJsonString()));
        }
    }

    // A dock that answered, as the Dock page's renders show it, or one left to another program.
    internal static ServiceState WithDock(ServiceState state, bool released = false)
    {
        var info = new Protocol.Dock.DockInfo(0, "0.0.3.9", false, true, true, true);
        DockState dock = released ? new DockState(null, null, false, null, Released: true) : new DockState(info, null, true, 80);
        return state with { Status = state.Status! with { Dock = dock } };
    }

    internal static DockServices DockServices() => new(new NoColorPicker(), () => null, _ => null, null);

    // The custom render shows a sample picture: a gold bolt on a dark blue sky, in 60 frames.
    internal static void SampleAnimation(DockViewModel dock, int effect)
    {
        if (effect != DockViewModel.CustomIndex)
        {
            return;
        }
        const int size = 120;
        var frames = new List<byte[]>();
        for (int f = 0; f < 60; f++)
        {
            var pixels = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    double bolt = Math.Abs(x / (double)size - (0.62 - y / (double)size * 0.35 + (y > size * 0.45 ? 0.18 : 0)));
                    Rgb c = bolt < 0.07 ? new Rgb(255, 196, 40) : new Rgb(10, (byte)(20 + y / 3), (byte)(70 + y / 2));
                    int at = (y * size + x) * 4;
                    pixels[at] = c.B;
                    pixels[at + 1] = c.G;
                    pixels[at + 2] = c.R;
                    pixels[at + 3] = 255;
                }
            }
            frames.Add(pixels);
        }
        dock.Animation.Use("lightning.gif", new DockPicture(size, size, frames, [.. Enumerable.Repeat(60, frames.Count)]));
        dock.Animation.FrameTo = 48;
    }
}
