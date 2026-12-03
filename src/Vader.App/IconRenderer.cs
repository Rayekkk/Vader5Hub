using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vader.App.Views;

namespace Vader.App;

// The app icon's 1024 px master: the window's pad graphic on a graphite tile, its LED strip lit in the stick rings'
// gold. tools/Make-Icon.ps1 turns it into the .ico and the PNGs.
internal static class IconRenderer
{
    private const int Size = 1024;
    private const double Corner = 0.22;
    private const double PadWidth = 0.86;

    internal static int Render(Application app, string file)
    {
        var pad = new PadGraphic { Width = Size * PadWidth, Height = Size * PadWidth * 2 / 3 };
        pad.Strip = (Brush)pad.Resources["Ring"];
        var tile = new Border
        {
            Width = Size,
            Height = Size,
            CornerRadius = new CornerRadius(Size * Corner),
            Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x3E, 0x46), Color.FromRgb(0x16, 0x18, 0x1C), 90),
            Child = pad,
        };
        tile.Measure(new Size(Size, Size));
        tile.Arrange(new Rect(0, 0, Size, Size));
        tile.UpdateLayout();
        var bitmap = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(tile);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(file))
        {
            encoder.Save(stream);
        }
        app.Shutdown();
        return 0;
    }
}
