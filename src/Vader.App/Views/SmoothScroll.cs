using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Vader.App.Views;

// Wheel scrolling as Chromium does it on Windows: a notch moves the page by Windows' lines per notch at 33⅓ px a line
// and glides there along ScrollCurve; a touchpad's precise steps move the page at once, as the touchpad already sends
// a smooth stream. Scrollers that move by items (CanContentScroll) keep the usual wheel, and so does everything when
// Windows turns animations off.
public static class SmoothScroll
{
    // Windows reports 120 per wheel notch; a touchpad reports smaller steps in proportion.
    public const double NotchDelta = 120;
    // Chromium's pixels per wheel line: 100 px a notch at Windows' default three lines.
    public const double LineHeight = 100.0 / 3;

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SmoothScroll), new PropertyMetadata(false, OnEnabledChanged));

    private static readonly DependencyProperty GlideProperty = DependencyProperty.RegisterAttached(
        "Glide", typeof(ScrollGlide), typeof(SmoothScroll), new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject element)
    {
        return (bool)element.GetValue(IsEnabledProperty);
    }

    public static void SetIsEnabled(DependencyObject element, bool value)
    {
        element.SetValue(IsEnabledProperty, value);
    }

    // How far a wheel turn of delta moves the page: Windows' lines per notch, or a whole page when it is set to
    // scroll by pages. Positive is down.
    public static double Distance(int delta, int wheelScrollLines, double viewportHeight)
    {
        double notch = wheelScrollLines < 0 ? viewportHeight : wheelScrollLines * LineHeight;
        return -delta / NotchDelta * notch;
    }

    // A wheel sends whole notches; a touchpad's precise steps are fractions of one.
    public static bool IsTouchpad(int delta)
    {
        return delta % (int)NotchDelta != 0;
    }

    private static void OnEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not ScrollViewer viewer)
        {
            return;
        }
        viewer.PreviewMouseWheel -= OnWheel;
        viewer.PreviewMouseDown -= OnTakeOver;
        viewer.PreviewKeyDown -= OnTakeOver;
        viewer.Unloaded -= OnTakeOver;
        if ((bool)e.NewValue)
        {
            viewer.PreviewMouseWheel += OnWheel;
            viewer.PreviewMouseDown += OnTakeOver;
            viewer.PreviewKeyDown += OnTakeOver;
            viewer.Unloaded += OnTakeOver;
        }
        else
        {
            OnTakeOver(viewer, EventArgs.Empty);
        }
    }

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var viewer = (ScrollViewer)sender;
        if (!SystemParameters.ClientAreaAnimation || viewer.CanContentScroll || viewer.ScrollableHeight <= 0 || !OwnsWheel(viewer, e.OriginalSource))
        {
            return;
        }
        e.Handled = true;
        if (viewer.GetValue(GlideProperty) is not ScrollGlide glide)
        {
            glide = new ScrollGlide(viewer);
            viewer.SetValue(GlideProperty, glide);
        }
        double distance = Distance(e.Delta, SystemParameters.WheelScrollLines, viewer.ViewportHeight);
        glide.Move(distance, IsTouchpad(e.Delta));
    }

    // A click on the scroll bar, a key or leaving the window moves the page some other way; the glide gives way.
    private static void OnTakeOver(object sender, EventArgs e)
    {
        if (sender is ScrollViewer viewer && viewer.GetValue(GlideProperty) is ScrollGlide glide)
        {
            glide.Stop();
        }
    }

    // The wheel is this scroller's unless a scroller inside it can move, or it turned over a popup (an open list),
    // whose visual tree does not lead back here.
    private static bool OwnsWheel(ScrollViewer viewer, object source)
    {
        for (var node = source as DependencyObject; node is not null; node = Parent(node))
        {
            if (node == viewer)
            {
                return true;
            }
            if (node is ScrollViewer inner && inner.ScrollableHeight > 0)
            {
                return false;
            }
        }
        return false;
    }

    private static DependencyObject? Parent(DependencyObject node)
    {
        return node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
    }
}

// One scroller's glide, moved on every rendered frame. It keeps its own position: ScrollToVerticalOffset lands only
// on the next layout pass, so VerticalOffset trails a running glide and starting from it would pull the page back.
internal sealed class ScrollGlide(ScrollViewer viewer)
{
    private readonly long origin = Stopwatch.GetTimestamp();
    private ScrollCurve? curve;

    public void Move(double distance, bool precise)
    {
        double now = Now();
        double from = curve?.Target ?? viewer.VerticalOffset;
        double to = Math.Clamp(from + distance, 0, viewer.ScrollableHeight);
        if (precise)
        {
            Stop();
            viewer.ScrollToVerticalOffset(to);
            return;
        }
        if (curve is null)
        {
            curve = new ScrollCurve(viewer.VerticalOffset, to, now);
            CompositionTarget.Rendering += OnFrame;
        }
        else
        {
            curve.Retarget(to, now);
        }
    }

    public void Stop()
    {
        if (curve is not null)
        {
            curve = null;
            CompositionTarget.Rendering -= OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        if (curve is not { } running)
        {
            return;
        }
        double now = Now();
        viewer.ScrollToVerticalOffset(running.ValueAt(now));
        if (running.IsDone(now))
        {
            Stop();
        }
    }

    private double Now()
    {
        return Stopwatch.GetElapsedTime(origin).TotalSeconds;
    }
}
