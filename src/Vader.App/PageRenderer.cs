using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Vader.App;

// Renders a page off-screen to PNG, so the look is reviewed from files (--render-live).
internal static class PageRenderer
{
    internal const double Width = 1200;
    internal const double Height = 780;

    // toEnd scrolls the page to its end first: a window cannot be taller than the screen.
    internal static void Render(FrameworkElement content, string file, double height = Height, double width = Width, bool toEnd = false)
    {
        // Off-screen there is no Mica, so the theme's plain window background stands in for it.
        var root = new Border { Child = content };
        root.SetResourceReference(Border.BackgroundProperty, "ApplicationBackgroundBrush");
        var window = new Window
        {
            Content = root,
            Width = width,
            Height = height,
            Left = -30000,
            Top = -30000,
            WindowStyle = WindowStyle.None,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        window.Show();
        Settle(window);
        if (toEnd)
        {
            foreach (ScrollViewer scroller in Scrollers(content))
            {
                scroller.ScrollToEnd();
            }
            Settle(window);
        }
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        encoder.Save(stream);
        window.Close();
    }

    private static IEnumerable<ScrollViewer> Scrollers(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer scroller)
            {
                yield return scroller;
            }
            foreach (ScrollViewer inner in Scrollers(child))
            {
                yield return inner;
            }
        }
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
