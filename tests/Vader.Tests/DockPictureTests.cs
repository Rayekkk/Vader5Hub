using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.Tests;

public sealed class DockPictureTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("vader-dock-").FullName;

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void A_GIF_gives_one_frame_each_and_every_LED_takes_its_colour()
    {
        string path = Save(new GifBitmapEncoder(), Solid(255, 0, 0), Solid(0, 0, 255));

        var picture = DockPicture.Load(path);

        Assert.Equal(2, picture.Frames.Count);
        Assert.All(DockSampler.Sample(picture.Frames[0], picture.Width, picture.Height), c => Assert.Equal(new Rgb(255, 0, 0), c));
        Assert.All(DockSampler.Sample(picture.Frames[1], picture.Width, picture.Height), c => Assert.Equal(new Rgb(0, 0, 255), c));
    }

    [Fact]
    public void A_picture_split_down_the_middle_lights_each_half_of_the_dock_in_its_colour()
    {
        var pixels = new byte[400 * 200 * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            bool left = i / 4 % 400 < 200;
            pixels[i + (left ? 2 : 1)] = 255;
            pixels[i + 3] = 255;
        }

        var leds = DockSampler.Sample(pixels, 400, 200);

        int first = 0;
        int last = DockLayout.Rows[0] - 1;
        Assert.Equal(new Rgb(255, 0, 0), leds[first]);
        Assert.Equal(new Rgb(0, 255, 0), leds[last]);
    }

    private static BitmapSource Solid(byte r, byte g, byte b)
    {
        var pixels = new byte[32 * 32 * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 255;
        }
        return BitmapSource.Create(32, 32, 96, 96, PixelFormats.Bgra32, null, pixels, 32 * 4);
    }

    private string Save(BitmapEncoder encoder, params BitmapSource[] frames)
    {
        foreach (var frame in frames)
        {
            encoder.Frames.Add(BitmapFrame.Create(frame));
        }
        string path = Path.Combine(folder, "picture.gif");
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }
}
