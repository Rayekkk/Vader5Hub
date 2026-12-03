using System.Windows;
using Vader.Protocol;

namespace Vader.App.Views;

public partial class PadKeysGraphic
{
    // The keys to light, from the pad's 0xEF report.
    public static readonly DependencyProperty HeldProperty =
        DependencyProperty.Register(nameof(Held), typeof(PadButtons), typeof(PadKeysGraphic), new PropertyMetadata(PadButtons.None));

    public PadKeysGraphic()
    {
        InitializeComponent();
    }

    public PadButtons Held
    {
        get => (PadButtons)GetValue(HeldProperty);
        set => SetValue(HeldProperty, value);
    }
}
