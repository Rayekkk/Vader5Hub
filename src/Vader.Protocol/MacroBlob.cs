using System.Buffers.Binary;
using System.Text;

namespace Vader.Protocol;

// A slot's macro blob. 24-byte header (version, count, ten offsets in 4-byte units from byte 24), then
// per macro a 32-byte header and 4 bytes per action, all little-endian, FF after the last macro.
public static class MacroBlob
{
    public const int Length = 1620;
    private const int CountIndex = 2;
    private const int OffsetsIndex = 4;
    private const int HeaderLength = 24;
    private const int MacroHeaderLength = 32;
    private const int ActionLength = 4;
    private const int OffsetUnit = 4;
    private const int ActionCountIndex = 1;
    private const int TriggerIndex = 3;
    private const int IntervalIndex = 4;
    private const int NameIndex = 12;
    private const int NameLength = 20;
    private const byte Unused = 0xFF;

    public static MacroSet Parse(ReadOnlySpan<byte> blob)
    {
        if (blob.Length < HeaderLength)
        {
            throw new InvalidDataException($"A macro blob is at least {HeaderLength} bytes.");
        }
        int version = BinaryPrimitives.ReadUInt16LittleEndian(blob);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(blob[CountIndex..]);
        // Space Station reads a count outside 1..10 as no macros at all.
        if (count < 1 || count > MacroLimits.MaxMacros)
        {
            return new MacroSet(version, []);
        }
        var macros = new List<Macro>();
        for (int k = 0; k < count; k++)
        {
            int start = Start(blob, k);
            // A broken next offset leaves this macro running to the end; its own action count still bounds it.
            int end = k == count - 1 ? blob.Length : Math.Min(Start(blob, k + 1), blob.Length);
            if (start >= HeaderLength && end - start >= MacroHeaderLength)
            {
                macros.Add(ParseMacro(blob[start..end]));
            }
        }
        return new MacroSet(version, macros);
    }

    // Throws when MacroLimits.Find names a problem: the pad is never sent a blob it might misread.
    public static byte[] Build(MacroSet set)
    {
        MacroProblem problem = MacroLimits.Find(set);
        if (problem != MacroProblem.None)
        {
            throw new ArgumentException($"The macros cannot be written: {problem}.", nameof(set));
        }
        var blob = new byte[Length];
        blob.AsSpan().Fill(Unused);
        BinaryPrimitives.WriteUInt16LittleEndian(blob, (ushort)set.Version);
        BinaryPrimitives.WriteUInt16LittleEndian(blob.AsSpan(CountIndex), (ushort)set.Macros.Count);
        int units = 0;
        for (int k = 0; k < set.Macros.Count; k++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(blob.AsSpan(OffsetsIndex + 2 * k), (ushort)units);
            WriteMacro(blob.AsSpan(HeaderLength + OffsetUnit * units), set.Macros[k]);
            units += (MacroHeaderLength + ActionLength * set.Macros[k].Actions.Count) / OffsetUnit;
        }
        return blob;
    }

    // True when the blob is exactly what Build makes of what Parse reads from it, or the pad's own empty blob (so the
    // backup taken before the first macro write can be restored).
    public static bool IsCanonical(ReadOnlySpan<byte> blob)
    {
        if (blob.Length != Length)
        {
            return false;
        }
        MacroSet set = Parse(blob);
        return MacroLimits.Find(set) == MacroProblem.None && (Build(set).AsSpan().SequenceEqual(blob) || IsFactoryEmpty(blob));
    }

    // As recorded on slots 0 and 1, no macros, the offsets 00 and FF after them.
    private static bool IsFactoryEmpty(ReadOnlySpan<byte> blob)
    {
        return BinaryPrimitives.ReadUInt16LittleEndian(blob[CountIndex..]) == 0
            && !blob[OffsetsIndex..HeaderLength].ContainsAnyExcept((byte)0)
            && !blob[HeaderLength..].ContainsAnyExcept(Unused);
    }

    private static int Start(ReadOnlySpan<byte> blob, int k)
    {
        return HeaderLength + OffsetUnit * BinaryPrimitives.ReadUInt16LittleEndian(blob[(OffsetsIndex + 2 * k)..]);
    }

    private static Macro ParseMacro(ReadOnlySpan<byte> segment)
    {
        int stated = BinaryPrimitives.ReadUInt16LittleEndian(segment[ActionCountIndex..]);
        int count = Math.Min(stated, (segment.Length - MacroHeaderLength) / ActionLength);
        var actions = new MacroAction[count];
        for (int i = 0; i < count; i++)
        {
            var action = segment.Slice(MacroHeaderLength + ActionLength * i, ActionLength);
            actions[i] = new MacroAction(BinaryPrimitives.ReadUInt16LittleEndian(action), action[2], (MacroEvent)action[3]);
        }
        int interval = BinaryPrimitives.ReadUInt16LittleEndian(segment[IntervalIndex..]);
        return new Macro(segment[0], (MacroTrigger)segment[TriggerIndex], interval, actions, ReadName(segment.Slice(NameIndex, NameLength)));
    }

    private static void WriteMacro(Span<byte> target, Macro macro)
    {
        target[0] = macro.Key;
        BinaryPrimitives.WriteUInt16LittleEndian(target[ActionCountIndex..], (ushort)macro.Actions.Count);
        target[TriggerIndex] = (byte)macro.Trigger;
        BinaryPrimitives.WriteUInt16LittleEndian(target[IntervalIndex..], (ushort)macro.IntervalMs);
        WriteName(target.Slice(NameIndex, NameLength), macro.Name);
        for (int i = 0; i < macro.Actions.Count; i++)
        {
            MacroAction action = macro.Actions[i];
            var cell = target.Slice(MacroHeaderLength + ActionLength * i, ActionLength);
            BinaryPrimitives.WriteUInt16LittleEndian(cell, (ushort)action.AtMs);
            cell[2] = action.Key;
            cell[3] = (byte)action.Event;
        }
    }

    // Unused name bytes are FF; Space Station decodes them as U+FFFD, which would turn into EF BF BD on a rewrite.
    private static string ReadName(ReadOnlySpan<byte> area)
    {
        int end = area.IndexOfAny(Unused, (byte)0);
        return Encoding.UTF8.GetString(end < 0 ? area : area[..end]);
    }

    private static void WriteName(Span<byte> area, string name)
    {
        int chars = name.Length;
        while (chars > 0 && (Encoding.UTF8.GetByteCount(name.AsSpan(0, chars)) > NameLength || char.IsHighSurrogate(name[chars - 1])))
        {
            chars--;
        }
        Encoding.UTF8.GetBytes(name.AsSpan(0, chars), area);
    }
}
