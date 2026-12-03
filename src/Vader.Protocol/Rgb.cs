using System.Globalization;

namespace Vader.Protocol;

// One LED colour as the light block stores it, written as #RRGGBB.
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb Black = new(0, 0, 0);

    public override string ToString()
    {
        return $"#{R:X2}{G:X2}{B:X2}";
    }

    // Six hex digits, with or without '#'; null when the text is not a colour.
    public static Rgb? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var digits = text.Trim().TrimStart('#');
        if (digits.Length != 6 || !uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
        {
            return null;
        }
        return new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }
}
