using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The "Custom" effect: the 10 stored frames of 10 LEDs (mode 7), made from a ready pattern (its colours
// and direction recalculate the frames at once) or painted with a brush and copied frame to frame. Once the frames are no
// longer the pattern's (painted, a saved effect loaded, another profile), the pattern shows as hand painted, so
// nothing recalculates over the paint. Every change is written at once with the pad's brightness and period.
public sealed partial class CustomLightsViewModel : ObservableObject
{
    private static readonly Rgb[] BrushColors =
    [
        new(0xFF, 0x00, 0x00), new(0xFF, 0x80, 0x00), new(0xFF, 0xFF, 0x00), new(0x00, 0xFF, 0x40), new(0x00, 0xC8, 0xFF),
        new(0x30, 0x40, 0xFF), new(0xB0, 0x00, 0xFF), new(0xFF, 0xFF, 0xFF), Rgb.Black,
    ];

    // LightTexts.Patterns' order.
    private const int HandPainted = 0;
    private const int FlowPattern = 1;
    private const int GradientPattern = 2;
    private const int BreathPattern = 3;
    private const int SolidPattern = 4;
    private const int RainbowPattern = 5;

    private readonly Action<Func<byte[], byte[]>> write;
    private bool showing;

    public CustomLightsViewModel(Action<Func<byte[], byte[]>> write, LightTexts texts, IColorPicker picker)
    {
        this.write = write;
        Colours = new LightColorsViewModel(texts, picker, Generate, LightStyles.MaxColors);
        Frames = [.. Enumerable.Range(0, Lights.Frames).Select(f => new FrameRow(f))];
        Brushes = [.. BrushColors.Select(c => new PaletteItem(c))];
        Brushes[0].Selected = true;
        Frames[0].Selected = true;
    }

    public IReadOnlyList<FrameRow> Frames { get; }

    public IReadOnlyList<PaletteItem> Brushes { get; }

    public LightColorsViewModel Colours { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesDirection))]
    public partial int PatternIndex { get; set; }

    // 0 right, 1 left, along the preview (LED 1 on the left).
    [ObservableProperty]
    public partial int DirectionIndex { get; set; }

    public bool UsesDirection => PatternIndex is FlowPattern or RainbowPattern;

    public bool HasPattern => PatternIndex != HandPainted;

    private Rgb Brush => Brushes.First(p => p.Selected).Color;

    private int SelectedFrame => Frames.First(f => f.Selected).Number - 1;

    public void Show(Rgb[,] stored)
    {
        foreach (LedCell cell in Frames.SelectMany(r => r.Cells))
        {
            cell.Color = stored[cell.Frame, cell.Led];
        }
        if (PatternIndex != HandPainted && !stored.Cast<Rgb>().SequenceEqual(Pattern().Cast<Rgb>()))
        {
            showing = true;
            PatternIndex = HandPainted;
            showing = false;
        }
    }

    // The pattern in use, for an effect being saved.
    public LightPreset Describe(LightPreset preset)
    {
        return PatternIndex == HandPainted ? preset
            : preset with { Pattern = PatternIndex, Colors = [.. Colours.Colors.Select(c => LightPreset.Hex(c.Color))], Left = DirectionIndex == 1 };
    }

    // Shows a saved effect's pattern without writing it: the effect's own frames are written next.
    public void Restore(LightPreset preset)
    {
        showing = true;
        try
        {
            PatternIndex = preset.Pattern;
            Colours.Show(preset.ColorList());
            DirectionIndex = preset.Left ? 1 : 0;
        }
        finally
        {
            showing = false;
        }
    }

    partial void OnPatternIndexChanged(int value)
    {
        Colours.Mode = value switch
        {
            FlowPattern or GradientPattern => LightMode.Gradient,
            BreathPattern => LightMode.Breath,
            SolidPattern => LightMode.On,
            _ => LightMode.Off,
        };
        Generate();
    }

    partial void OnDirectionIndexChanged(int value) => Generate();

    [RelayCommand]
    private void PickBrush(PaletteItem item)
    {
        foreach (PaletteItem p in Brushes)
        {
            p.Selected = p == item;
        }
    }

    [RelayCommand]
    private void SelectFrame(FrameRow row)
    {
        foreach (FrameRow r in Frames)
        {
            r.Selected = r == row;
        }
    }

    [RelayCommand]
    private void Paint(LedCell cell)
    {
        Rgb color = Brush;
        SelectFrame(Frames[cell.Frame]);
        Edit(frames => frames[cell.Frame, cell.Led] = color);
    }

    // Copies the selected frame over the next one and selects that, so an animation is built a step at a time.
    [RelayCommand]
    private void CopyFrame()
    {
        int from = SelectedFrame;
        int to = (from + 1) % Lights.Frames;
        Edit(frames =>
        {
            for (int led = 0; led < Lights.Leds; led++)
            {
                frames[to, led] = frames[from, led];
            }
        });
        SelectFrame(Frames[to]);
    }

    [RelayCommand]
    private void Clear()
    {
        Edit(frames => Array.Clear(frames));
    }

    private void Generate()
    {
        if (showing || PatternIndex == HandPainted)
        {
            return;
        }
        Rgb[,] pattern = Pattern();
        Edit(frames => Array.Copy(pattern, frames, pattern.Length));
    }

    private Rgb[,] Pattern()
    {
        bool left = DirectionIndex == 1;
        return PatternIndex switch
        {
            FlowPattern => LightStyles.Frames(LightStyle.Flow, Colours.For(LightMode.Gradient), left),
            GradientPattern => LightStyles.Frames(LightStyle.Gradient, Colours.For(LightMode.Gradient), reverse: false),
            BreathPattern => LightStyles.Frames(LightStyle.Breath, Colours.For(LightMode.Breath), reverse: false),
            SolidPattern => LightStyles.Frames(LightStyle.Solid, Colours.For(LightMode.On), reverse: false),
            RainbowPattern => LightStyles.Frames(LightStyle.Rainbow, [], left),
            _ => new Rgb[Lights.Frames, Lights.Leds],
        };
    }

    private void Edit(Action<Rgb[,]> change)
    {
        write(b =>
        {
            Rgb[,] frames = Lights.PlayedFrames(b);
            change(frames);
            LightSettings now = Lights.Parse(b);
            return Lights.WithFrames(b, frames, now.Brightness, Math.Max(1, now.Period));
        });
    }
}
