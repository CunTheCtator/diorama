using System;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public sealed class Checksum
{
    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(value => CreateEntry((uint)value)).ToArray();

    private uint _state = uint.MaxValue;

    public uint Value => ~_state;

    public static uint Of(ReadOnlySpan<byte> content)
    {
        var checksum = new Checksum();
        checksum.Add(content);
        return checksum.Value;
    }

    public void Add(ReadOnlySpan<byte> content)
    {
        uint state = _state;

        foreach (byte value in content)
            state = (state >> 8) ^ Table[(byte)(state ^ value)];

        _state = state;
    }

    private static uint CreateEntry(uint value)
    {
        for (int bit = 0; bit < 8; bit++)
            value = (value & 1) == 1 ? (value >> 1) ^ 0xEDB88320 : value >> 1;

        return value;
    }
}
