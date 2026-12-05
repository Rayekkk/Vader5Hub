using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.App.ViewModels;

// Takes each LED's colour from a BGRA32 picture laid over the dock: the picture is scaled to cover the dock's outline,
// centred, and an LED gets the average of the square of picture it sits on. Transparent pixels count as black.
public static class DockSampler
{
    public static Rgb[] Sample(byte[] bgra, int width, int height)
    {
        double boxWidth = DockLayout.Rows.Max();
        double boxHeight = 1 + (DockLayout.Rows.Count - 1) * DockLayout.RowStep;
        // Picture pixels per LED step, so that the whole outline lies inside the picture.
        double step = Math.Min(width / boxWidth, height / boxHeight);
        double left = (width - boxWidth * step) / 2;
        double top = (height - boxHeight * step) / 2;
        var leds = new Rgb[DockLayout.Count];
        for (int i = 0; i < leds.Length; i++)
        {
            (double x, double y) = DockLayout.Places[i];
            double cx = left + (0.5 + x * (boxWidth - 1)) * step;
            double cy = top + (0.5 + y * (DockLayout.Rows.Count - 1) * DockLayout.RowStep) * step;
            leds[i] = Average(bgra, width, height, cx, cy, step / 2);
        }
        return leds;
    }

    private static Rgb Average(byte[] bgra, int width, int height, double cx, double cy, double half)
    {
        int x0 = Math.Clamp((int)Math.Floor(cx - half), 0, width - 1);
        int x1 = Math.Clamp((int)Math.Ceiling(cx + half) - 1, x0, width - 1);
        int y0 = Math.Clamp((int)Math.Floor(cy - half), 0, height - 1);
        int y1 = Math.Clamp((int)Math.Ceiling(cy + half) - 1, y0, height - 1);
        long r = 0;
        long g = 0;
        long b = 0;
        int count = 0;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                int at = (y * width + x) * 4;
                int alpha = bgra[at + 3];
                b += bgra[at] * alpha / 255;
                g += bgra[at + 1] * alpha / 255;
                r += bgra[at + 2] * alpha / 255;
                count++;
            }
        }
        return new Rgb((byte)(r / count), (byte)(g / count), (byte)(b / count));
    }
}
