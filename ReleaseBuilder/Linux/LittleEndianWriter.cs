using System;
using System.IO;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class LittleEndianWriter
{
    private readonly MemoryStream _stream = new();

    public int Length => (int)_stream.Length;

    public LittleEndianWriter Short(int value) => Bytes(new[] { (byte)value, (byte)(value >> 8) });

    public LittleEndianWriter Int(uint value) => Short((int)(value & 0xFFFF)).Short((int)(value >> 16));

    public LittleEndianWriter Long(long value) => Int((uint)value).Int((uint)(value >> 32));

    public LittleEndianWriter Ascii(string value) => Bytes(Encoding.ASCII.GetBytes(value));

    public LittleEndianWriter Bytes(ReadOnlySpan<byte> value)
    {
        _stream.Write(value);
        return this;
    }

    public byte[] ToArray() => _stream.ToArray();
}
