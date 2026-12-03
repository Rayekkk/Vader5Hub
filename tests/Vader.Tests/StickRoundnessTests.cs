using System.Globalization;
using Vader.App.ViewModels;

namespace Vader.Tests;

public sealed class StickRoundnessTests
{
    // 80°–90°, just right of straight up.
    private const int UpSector = 8;
    private static readonly CultureInfo Pl = CultureInfo.GetCultureInfo("pl-PL");

    [Fact]
    public void A_circle_at_full_scale_is_even_and_counted_only_once_every_direction_was_reached()
    {
        var card = new RoundCard("L", RoundnessTexts.Polish, Pl);

        Circle(card, 1.0, 0.5);
        Assert.Equal("", card.ErrorText);
        Assert.Contains("18 z 36", card.Detail, StringComparison.Ordinal);
        Circle(card, 1.0, 1.0);

        Assert.Equal("0,0 %", card.ErrorText);
        Assert.Equal(RoundnessTexts.Polish.Even, card.Detail);
        Assert.Equal(StickRoundness.Sectors, card.Outline.Count);
    }

    [Fact]
    public void A_square_range_reaches_past_the_circle_on_the_diagonals()
    {
        var round = new StickRoundness();
        for (int i = -32767; i <= 32767; i += 512)
        {
            short v = (short)i;
            round.Add(v, 32767);
            round.Add(v, -32767);
            round.Add(32767, v);
            round.Add(-32767, v);
        }

        Assert.True(round.Complete);
        (int sector, double deviation) = round.Worst;
        double angle = StickRoundness.Angle(sector) * 180 / Math.PI;
        Assert.InRange(deviation, 0.38, 0.42);
        Assert.InRange(angle % 90, 40, 50);
        Assert.InRange(round.MeanError, 0.1, 0.3);
    }

    [Fact]
    public void Small_tilts_do_not_count_and_one_short_direction_is_named()
    {
        var card = new RoundCard("L", RoundnessTexts.Polish, Pl);
        var round = new StickRoundness();
        Assert.False(round.Add(1000, 1000));

        Circle(card, 1.0, 1.0, skipUp: true);
        double up = StickRoundness.Angle(UpSector);
        card.Add((short)(24000 * Math.Cos(up)), (short)(24000 * Math.Sin(up)));

        Assert.Contains("w górę", card.Detail, StringComparison.Ordinal);
        Assert.Contains("−27 %", card.Detail, StringComparison.Ordinal);
        card.Reset();
        Assert.Empty(card.Outline);
    }

    private static void Circle(RoundCard card, double radius, double turns, bool skipUp = false)
    {
        int steps = (int)(StickRoundness.Sectors * turns);
        for (int i = 0; i < steps; i++)
        {
            double a = StickRoundness.Angle(i);
            if (skipUp && i == UpSector)
            {
                continue;
            }
            card.Add((short)(radius * 32767 * Math.Cos(a)), (short)(radius * 32767 * Math.Sin(a)));
        }
    }
}
