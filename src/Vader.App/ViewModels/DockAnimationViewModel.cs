using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.App.ViewModels;

// The user's own animation: a picture or GIF sampled under the dock's LEDs, the frames kept and how fast they play.
public sealed partial class DockAnimationViewModel(DockTexts texts, DockServices services, Action changed) : ObservableObject
{
    // Space Station sends at most 200 frames of a GIF.
    public const int MaxFrames = 200;
    // Space Station stores the frame interval as period = ms / 10.
    private const int MsPerPeriod = 10;
    private const int DefaultIntervalMs = 100;

    private Rgb[][] all = [];

    public DockTexts Texts => texts;

    [ObservableProperty]
    public partial string FileName { get; set; } = "";

    [ObservableProperty]
    public partial int FrameCount { get; set; }

    [ObservableProperty]
    public partial int FrameFrom { get; set; } = 1;

    [ObservableProperty]
    public partial int FrameTo { get; set; } = 1;

    [ObservableProperty]
    public partial int FrameIntervalMs { get; set; } = DefaultIntervalMs;

    [ObservableProperty]
    public partial string Problem { get; set; } = "";

    public string FramesText => string.Format(CultureInfo.CurrentCulture, texts.FramesFormat, FrameFrom, FrameTo, FrameCount);

    // The frames kept, first to last.
    public IReadOnlyList<Rgb[]> Frames => FrameCount == 0 ? [] : all[(FrameFrom - 1)..FrameTo];

    // Null without a picture.
    public DockAnimation? Build()
    {
        if (FrameCount == 0)
        {
            return null;
        }
        int period = Math.Clamp((int)Math.Round(FrameIntervalMs / (double)MsPerPeriod, MidpointRounding.AwayFromZero), 1, byte.MaxValue);
        return new DockAnimation(DockMode.Custom, period, 100, DockDirection.None, [], Frames);
    }

    [RelayCommand]
    private void ChooseFile()
    {
        try
        {
            if (services.ChoosePicture() is { } chosen)
            {
                Use(chosen.Name, chosen.Picture);
            }
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Problem = texts.NotAPicture;
        }
    }

    public void Use(string name, DockPicture picture)
    {
        all = [.. picture.Frames.Select(f => DockSampler.Sample(f, picture.Width, picture.Height))];
        FileName = name;
        Problem = "";
        FrameCount = all.Length;
        FrameFrom = 1;
        FrameTo = Math.Min(all.Length, MaxFrames);
        FrameIntervalMs = (int)Math.Round(picture.DelaysMs.Average());
        Changed();
    }

    partial void OnFrameFromChanged(int value)
    {
        int from = Math.Clamp(value, 1, Math.Max(1, FrameTo));
        if (from != value)
        {
            FrameFrom = from;
            return;
        }
        FrameTo = Math.Min(FrameTo, from + MaxFrames - 1);
        Changed();
    }

    partial void OnFrameToChanged(int value)
    {
        int to = Math.Clamp(value, Math.Min(FrameFrom, FrameCount), Math.Min(FrameCount, FrameFrom + MaxFrames - 1));
        if (FrameCount > 0 && to != value)
        {
            FrameTo = to;
            return;
        }
        Changed();
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(FramesText));
        changed();
    }
}
