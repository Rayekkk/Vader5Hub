using System.Windows;
using System.Windows.Input;

namespace Vader.App.Views;

// Hands the next key pressed on an element to a command as its Windows virtual-key code, while the command can run
// (the row waits for a key). Other keys keep their usual meaning.
public static class KeyCapture
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(KeyCapture), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DependencyObject element)
    {
        return (ICommand?)element.GetValue(CommandProperty);
    }

    public static void SetCommand(DependencyObject element, ICommand? value)
    {
        element.SetValue(CommandProperty, value);
    }

    private static void OnCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is UIElement target)
        {
            target.PreviewKeyDown -= OnKeyDown;
            target.PreviewKeyDown += OnKeyDown;
        }
    }

    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        int virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (sender is DependencyObject element && GetCommand(element) is { } command && command.CanExecute(virtualKey))
        {
            command.Execute(virtualKey);
            e.Handled = true;
        }
    }
}
