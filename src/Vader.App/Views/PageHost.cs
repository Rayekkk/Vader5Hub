using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Vader.App.ViewModels;

namespace Vader.App.Views;

// One page of the shell, built when it is first shown or, before that, in the background after the first frame.
// Building every page before the first frame doubled the start; building a page only on
// its first visit made that visit take up to 0.4 s, most of it templates and the first layout, which a collapsed page
// never gets. So the background step builds the page and lays it out once while Hidden (measured, not drawn). Each
// step is its own dispatcher operation below input and rendering, so a click waits for one page at most.
public sealed class PageHost : ContentControl
{
    public static readonly DependencyProperty CurrentProperty = DependencyProperty.Register(
        nameof(Current), typeof(ShellPage), typeof(PageHost), new PropertyMetadata(ShellPage.Overview, OnChanged));

    public static readonly DependencyProperty ForProperty = DependencyProperty.Register(
        nameof(For), typeof(ShellPage), typeof(PageHost), new PropertyMetadata(ShellPage.Overview, OnChanged));

    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page), typeof(DataTemplate), typeof(PageHost), new PropertyMetadata(null, OnChanged));

    public PageHost()
    {
        Visibility = Visibility.Collapsed;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, Prepare);
    }

    public ShellPage Current
    {
        get => (ShellPage)GetValue(CurrentProperty);
        set => SetValue(CurrentProperty, value);
    }

    public ShellPage For
    {
        get => (ShellPage)GetValue(ForProperty);
        set => SetValue(ForProperty, value);
    }

    public DataTemplate? Page
    {
        get => (DataTemplate?)GetValue(PageProperty);
        set => SetValue(PageProperty, value);
    }

    private static void OnChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var host = (PageHost)element;
        bool shown = host.Current == host.For;
        if (shown)
        {
            host.Build();
        }
        host.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Prepare()
    {
        if (Content is not null || Current == For)
        {
            return;
        }
        Build();
        Visibility = Visibility.Hidden;
        // Layout runs at Render priority, before this.
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Visibility = Current == For ? Visibility.Visible : Visibility.Collapsed);
    }

    private void Build()
    {
        if (Content is null && Page is { } page)
        {
            Content = page.LoadContent();
        }
    }
}
