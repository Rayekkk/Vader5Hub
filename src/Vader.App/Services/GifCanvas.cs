using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vader.App.Services;

// The logical screen a GIF draws on. Each frame covers part of it at an offset; its disposal says what is left
// before the next one: kept (0, 1), cleared to transparent (2) or put back as it was (3). Other pictures have one
// frame that covers everything.
internal sealed class GifCanvas(int width, int height)
{
    private const int RestoreBackground = 2;
    private const int RestorePrevious = 3;

    private readonly byte[] pixels = new byte[width * height * 4];
    private byte[]? saved;

    public static int Query(BitmapFrame frame, string query)
    {
        try
        {
            return frame.Metadata is BitmapMetadata meta && meta.GetQuery(query) is { } value ? Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture) : 0;
        }
        // Pictures other than GIF have no such entries; some decoders throw for an unknown query.
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return 0;
        }
    }

    public void Draw(BitmapFrame frame)
    {
        saved = Query(frame, "/grctlext/Disposal") == RestorePrevious ? (byte[])pixels.Clone() : null;
        var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth;
        int h = bgra.PixelHeight;
        var source = new byte[w * h * 4];
        bgra.CopyPixels(source, w * 4, 0);
        int left = Query(frame, "/imgdesc/Left");
        int top = Query(frame, "/imgdesc/Top");
        for (int y = 0; y < h && top + y < height; y++)
        {
            for (int x = 0; x < w && left + x < width; x++)
            {
                int from = (y * w + x) * 4;
                // GIF transparency is all or nothing: a clear pixel shows what is below.
                if (source[from + 3] != 0)
                {
                    Array.Copy(source, from, pixels, ((top + y) * width + left + x) * 4, 4);
                }
            }
        }
    }

    public byte[] Snapshot()
    {
        return (byte[])pixels.Clone();
    }

    // Applies the frame's disposal after it was shown.
    public void Dispose(BitmapFrame frame)
    {
        int disposal = Query(frame, "/grctlext/Disposal");
        if (disposal == RestorePrevious && saved is not null)
        {
            Array.Copy(saved, pixels, pixels.Length);
        }
        else if (disposal == RestoreBackground)
        {
            Clear(frame);
        }
    }

    private void Clear(BitmapFrame frame)
    {
        int left = Query(frame, "/imgdesc/Left");
        int top = Query(frame, "/imgdesc/Top");
        for (int y = top; y < Math.Min(height, top + frame.PixelHeight); y++)
        {
            int start = (y * width + left) * 4;
            int length = Math.Min(frame.PixelWidth, width - left) * 4;
            Array.Clear(pixels, start, Math.Max(0, length));
        }
    }
}
