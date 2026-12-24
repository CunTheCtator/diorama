using System;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class UnixChecksum
{
    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(value => CreateEntry((uint)value << 24)).ToArray();

    public static uint Of(ReadOnlySpan<byte> content)
    {
        uint state = 0;

        foreach (byte value in content)
            state = Add(state, value);

        for (int length = content.Length; length > 0; length >>= 8)
            state = Add(state, (byte)length);

        return ~state;
    }

    private static uint Add(uint state, byte value) => (state << 8) ^ Table[(byte)(state >> 24 ^ value)];

    private static uint CreateEntry(uint value)
    {
        for (int bit = 0; bit < 8; bit++)
            value = (value & 0x80000000) != 0 ? (value << 1) ^ 0x04C11DB7 : value << 1;

        return value;
    }
}
