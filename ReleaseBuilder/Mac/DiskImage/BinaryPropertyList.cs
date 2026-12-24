using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class BinaryPropertyList
{
    private const int LongLength = 15;

    public static byte[] Create(IReadOnlyDictionary<string, object> values)
    {
        object[] items = values.Keys.Concat(values.Values).ToArray();
        BigEndianWriter writer = new BigEndianWriter().Ascii("bplist00");
        var offsets = new List<int> { writer.Length };

        WriteStart(writer, 0xD0, values.Count);

        for (int reference = 1; reference <= items.Length; reference++)
            writer.Short(reference);

        foreach (object item in items)
        {
            offsets.Add(writer.Length);
            Write(writer, item);
        }

        int tableOffset = writer.Length;

        foreach (int offset in offsets)
            writer.Short(offset);

        return writer
            .Zeros(6)
            .Byte(2)
            .Byte(2)
            .Long((ulong)offsets.Count)
            .Long(0)
            .Long((ulong)tableOffset)
            .ToArray();
    }

    private static void Write(BigEndianWriter writer, object value)
    {
        switch (value)
        {
            case bool flag:
                writer.Byte(flag ? 0x09 : 0x08);
                break;
            case int number:
                writer.Byte(0x12).Int((uint)number);
                break;
            case double number:
                writer.Byte(0x23).Double(number);
                break;
            case string text:
                WriteStart(writer, 0x50, text.Length);
                writer.Ascii(text);
                break;
            case byte[] content:
                WriteStart(writer, 0x40, content.Length);
                writer.Bytes(content);
                break;
            default:
                throw new ArgumentException($"A property list can't hold a {value.GetType().Name} here.");
        }
    }

    private static void WriteStart(BigEndianWriter writer, int kind, int length)
    {
        if (length < LongLength)
            writer.Byte(kind | length);
        else
            writer.Byte(kind | LongLength).Byte(0x11).Short(length);
    }
}
