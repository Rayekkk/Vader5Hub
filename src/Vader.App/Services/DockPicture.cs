using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vader.App.Services;

// A picture or GIF for the dock as whole frames: each one BGRA32, Width × Height, with its delay. GIF frames are
// composed over the earlier ones as the format describes, and everything is scaled down, since 162 LEDs need little.
public sealed record DockPicture(int Width, int Height, IReadOnlyList<byte[]> Frames, IReadOnlyList<int> DelaysMs)
{
    // The dock holds at most 255 frames; more are dropped on loading.
    public const int MaxFrames = 255;

    private const int MaxSide = 160;
    // Browsers play a GIF delay under 20 ms as 100 ms; so does this.
    private const int MinDelayMs = 20;
    private const int SlowDelayMs = 100;

    // Throws on a file that is not a picture WPF can decode (NotSupportedException, FileFormatException, IOException).
    public static DockPicture Load(string path)
    {
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        int width = Logical(decoder, "/logscrdesc/Width") ?? decoder.Frames[0].PixelWidth;
        int height = Logical(decoder, "/logscrdesc/Height") ?? decoder.Frames[0].PixelHeight;
        var canvas = new GifCanvas(width, height);
        double scale = Math.Min(1, MaxSide / (double)Math.Max(width, height));
        int outWidth = Math.Max(1, (int)Math.Round(width * scale));
        int outHeight = Math.Max(1, (int)Math.Round(height * scale));
        var frames = new List<byte[]>();
        var delays = new List<int>();
        foreach (BitmapFrame frame in decoder.Frames.Take(MaxFrames))
        {
            canvas.Draw(frame);
            frames.Add(Shrink(canvas.Snapshot(), width, height, scale));
            delays.Add(Delay(frame));
            canvas.Dispose(frame);
        }
        return new DockPicture(outWidth, outHeight, frames, delays);
    }

    private static int? Logical(BitmapDecoder decoder, string query)
    {
        try
        {
            return decoder.Metadata?.GetQuery(query) is ushort value && value > 0 ? value : null;
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static int Delay(BitmapFrame frame)
    {
        int ms = GifCanvas.Query(frame, "/grctlext/Delay") * 10;
        return ms < MinDelayMs ? SlowDelayMs : ms;
    }

    private static byte[] Shrink(byte[] pixels, int width, int height, double scale)
    {
        if (scale >= 1)
        {
            return pixels;
        }
        var source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        var scaled = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        var result = new byte[scaled.PixelWidth * scaled.PixelHeight * 4];
        scaled.CopyPixels(result, scaled.PixelWidth * 4, 0);
        return result;
    }
}
