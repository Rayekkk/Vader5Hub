namespace Vader.Protocol.Dock;

// The dock's factory animation as Space Station ships it (Configs\Charger\cd2\default\default_mapping_<type>.dat):
// a protobuf message whose field 7 is the effect (1 mode, 2 period, 3 brightness, 4 colours, 6 direction, 7 frames),
// a colour being {1 red, 2 green, 3 blue} and a frame {1 brightness, 2 colours}. Only those fields are read.
public static class DockDefaultFile
{
    private const int EffectField = 7;

    // Null when the bytes do not hold an effect with whole frames.
    public static DockAnimation? Parse(byte[] file)
    {
        try
        {
            var effect = Fields(file).LastOrDefault(f => f.Number == EffectField).Bytes;
            return effect is null ? null : Effect(effect);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static DockAnimation? Effect(byte[] bytes)
    {
        var fields = Fields(bytes);
        var colors = fields.Where(f => f.Number == 4 && f.Bytes is not null).Select(f => Color(f.Bytes!)).ToList();
        var frames = fields.Where(f => f.Number == 7 && f.Bytes is not null).Select(f => Frame(f.Bytes!)).ToList();
        if (frames.Count is 0 or > DockAnimation.MaxFrames || frames.Any(fr => fr.Length != DockLayout.Count))
        {
            return null;
        }
        return new DockAnimation((DockMode)Number(fields, 1, 0), Number(fields, 2, 1), Number(fields, 3, 100),
            (DockDirection)Number(fields, 6, 0), colors, frames);
    }

    private static int Number(List<Field> fields, int number, int fallback)
    {
        return fields.Where(f => f.Number == number && f.Bytes is null).Select(f => (int)f.Value).DefaultIfEmpty(fallback).Last();
    }

    private static Rgb[] Frame(byte[] bytes)
    {
        return [.. Fields(bytes).Where(c => c.Number == 2 && c.Bytes is not null).Select(c => Color(c.Bytes!))];
    }

    private static Rgb Color(byte[] bytes)
    {
        var parts = Fields(bytes).Where(f => f.Bytes is null).GroupBy(f => f.Number).ToDictionary(g => g.Key, g => (byte)g.Last().Value);
        return new Rgb(parts.GetValueOrDefault(1), parts.GetValueOrDefault(2), parts.GetValueOrDefault(3));
    }

    private readonly record struct Field(int Number, ulong Value, byte[]? Bytes);

    // Varint (wire type 0) and length-delimited (2) fields; anything else is not part of these files.
    private static List<Field> Fields(byte[] data)
    {
        int at = 0;
        var fields = new List<Field>();
        while (at < data.Length)
        {
            ulong key = Varint(data, ref at);
            int number = (int)(key >> 3);
            switch (key & 7)
            {
                case 0:
                    fields.Add(new Field(number, Varint(data, ref at), null));
                    break;
                case 2:
                    int length = checked((int)Varint(data, ref at));
                    if (length < 0 || at + length > data.Length)
                    {
                        throw new FormatException("A field runs past the end.");
                    }
                    fields.Add(new Field(number, 0, data[at..(at + length)]));
                    at += length;
                    break;
                default:
                    throw new FormatException("Unexpected wire type.");
            }
        }
        return fields;
    }

    private static ulong Varint(byte[] data, ref int at)
    {
        ulong value = 0;
        for (int shift = 0; shift < 64; shift += 7)
        {
            if (at >= data.Length)
            {
                throw new FormatException("A number runs past the end.");
            }
            byte b = data[at++];
            value |= (ulong)(b & 0x7F) << shift;
            if (b < 0x80)
            {
                return value;
            }
        }
        throw new FormatException("A number is too long.");
    }
}
