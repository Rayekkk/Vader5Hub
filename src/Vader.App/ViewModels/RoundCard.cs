using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Vader.App.ViewModels;

// One stick's card in the Test page's roundness section: its outline and the error once every direction was reached.
public sealed partial class RoundCard : ObservableObject
{
    // The outline is drawn in a 160 px square with the circle 140 px across.
    private const double Centre = 80;
    private const double Radius = 70;
    // Beyond this the outline would leave the square; the number still says how far.
    private const double MaxDrawn = 1.12;
    // Within 3 % of the circle everywhere counts as even.
    private const double Even = 0.03;

    private readonly StickRoundness roundness = new();
    private readonly RoundnessTexts texts;
    private readonly CultureInfo culture;

    public RoundCard(string title, RoundnessTexts texts, CultureInfo culture)
    {
        Title = title;
        this.texts = texts;
        this.culture = culture;
        Detail = string.Format(culture, texts.CoverageFormat, 0, StickRoundness.Sectors);
    }

    public string Title { get; }

    [ObservableProperty]
    public partial PointCollection Outline { get; set; } = [];

    [ObservableProperty]
    public partial string ErrorText { get; set; } = "";

    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    public void Add(short x, short y)
    {
        if (roundness.Add(x, y))
        {
            Show();
        }
    }

    public void Reset()
    {
        roundness.Reset();
        Show();
    }

    private void Show()
    {
        var points = new PointCollection();
        for (int i = 0; i < StickRoundness.Sectors; i++)
        {
            double r = roundness.Reach[i];
            if (r > 0)
            {
                double a = StickRoundness.Angle(i);
                double drawn = Math.Min(r, MaxDrawn) * Radius;
                // Up on the stick is up on the screen (the Test page's stick dots assume the same).
                points.Add(new Point(Centre + (drawn * Math.Cos(a)), Centre - (drawn * Math.Sin(a))));
            }
        }
        Outline = points;
        if (!roundness.Complete)
        {
            ErrorText = "";
            Detail = string.Format(culture, texts.CoverageFormat, roundness.Covered, StickRoundness.Sectors);
            return;
        }
        ErrorText = string.Format(culture, "{0:0.0} %", roundness.MeanError * 100);
        (int sector, double deviation) = roundness.Worst;
        Detail = Math.Abs(deviation) < Even
            ? texts.Even
            : string.Format(culture, texts.WorstFormat, texts.Directions[Direction(sector)], deviation * 100);
    }

    // One of eight, counter-clockwise from "right".
    private static int Direction(int sector)
    {
        return (int)Math.Round(StickRoundness.Angle(sector) / (Math.PI / 4)) % 8;
    }
}
