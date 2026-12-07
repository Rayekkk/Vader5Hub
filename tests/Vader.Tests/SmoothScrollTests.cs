using Vader.App.Views;

namespace Vader.Tests;

public sealed class SmoothScrollTests
{
    [Fact]
    public void A_notch_moves_100_px_at_three_lines_and_a_page_when_Windows_scrolls_by_pages()
    {
        Assert.Equal(100, SmoothScroll.Distance(-120, 3, 600), 9);
        Assert.Equal(-200, SmoothScroll.Distance(240, 3, 600), 9);
        Assert.Equal(600, SmoothScroll.Distance(-120, -1, 600), 9);
        Assert.Equal(25, SmoothScroll.Distance(-30, 3, 600), 9);
    }

    [Fact]
    public void Whole_notches_are_a_wheel_and_fractions_a_touchpad()
    {
        Assert.False(SmoothScroll.IsTouchpad(-120));
        Assert.False(SmoothScroll.IsTouchpad(240));
        Assert.True(SmoothScroll.IsTouchpad(-30));
    }

    [Fact]
    public void A_notch_glides_200_ms_and_a_long_jump_100_ms()
    {
        Assert.Equal(0.2, ScrollCurve.Duration(100), 9);
        Assert.Equal(0.15, ScrollCurve.Duration(300), 9);
        Assert.Equal(0.1, ScrollCurve.Duration(900), 9);
    }

    [Fact]
    public void A_glide_eases_in_and_out_symmetrically_and_ends_on_its_target()
    {
        var curve = new ScrollCurve(0, 100, 10);

        Assert.Equal(0, curve.ValueAt(10), 6);
        Assert.Equal(50, curve.ValueAt(10.1), 3);
        Assert.InRange(curve.ValueAt(10.02), 0, 5);
        Assert.Equal(100, curve.ValueAt(10.2), 6);
        Assert.False(curve.IsDone(10.19));
        Assert.True(curve.IsDone(10.201));
    }

    [Fact]
    public void A_notch_mid_glide_keeps_the_page_where_it_is_and_as_fast_as_it_was()
    {
        var curve = new ScrollCurve(0, 100, 0);
        double place = curve.ValueAt(0.08);
        double speed = curve.VelocityAt(0.08);

        curve.Retarget(200, 0.08);

        Assert.Equal(place, curve.ValueAt(0.08), 6);
        Assert.Equal(speed, curve.VelocityAt(0.0800001), 0);
        Assert.Equal(200, curve.Target);
        Assert.Equal(200, curve.ValueAt(1), 6);
    }

    [Fact]
    public void Every_point_of_a_glide_lies_between_its_ends()
    {
        var curve = new ScrollCurve(0, 100, 0);
        curve.Retarget(150, 0.05);

        for (double t = 0; t <= 0.4; t += 0.005)
        {
            Assert.InRange(curve.ValueAt(t), 0, 150.000001);
        }
    }
}
