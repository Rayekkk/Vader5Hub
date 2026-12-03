using System.Windows;
using System.Windows.Input;

namespace Vader.App.Views;

// Runs the attached command with the element's data on a left click and while the left button is dragged over it,
// so frames can be painted in one stroke.
internal static class PaintDrag
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(PaintDrag), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DependencyObject element)
    {
        return (ICommand?)element.GetValue(CommandProperty);
    }

    public static void SetCommand(DependencyObject element, ICommand? value)
    {
        element.SetValue(CommandProperty, value);
    }

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }
        element.MouseLeftButtonDown -= OnDown;
        element.MouseEnter -= OnEnter;
        if (e.NewValue is not null)
        {
            element.MouseLeftButtonDown += OnDown;
            element.MouseEnter += OnEnter;
        }
    }

    private static void OnDown(object sender, MouseButtonEventArgs e)
    {
        Run(sender);
    }

    private static void OnEnter(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            Run(sender);
        }
    }

    private static void Run(object sender)
    {
        if (sender is FrameworkElement element && GetCommand(element) is { } command && command.CanExecute(element.DataContext))
        {
            command.Execute(element.DataContext);
        }
    }
}
