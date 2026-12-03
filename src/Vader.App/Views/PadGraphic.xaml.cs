using System.Windows;
using System.Windows.Media;

namespace Vader.App.Views;

public partial class PadGraphic
{
    // The light strip as the pad plays it; null keeps the drawing's own strip colours.
    public static readonly DependencyProperty StripProperty =
        DependencyProperty.Register(nameof(Strip), typeof(Brush), typeof(PadGraphic), new PropertyMetadata(null));

    public PadGraphic()
    {
        InitializeComponent();
    }

    public Brush? Strip
    {
        get => (Brush?)GetValue(StripProperty);
        set => SetValue(StripProperty, value);
    }
}
