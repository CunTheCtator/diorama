using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class BigEndianWriter
{
    private readonly MemoryStream _stream = new();

    public int Length => (int)_stream.Length;

    public BigEndianWriter Byte(int value)
    {
        _stream.WriteByte((byte)value);
        return this;
    }

    public BigEndianWriter Short(int value) => Byte(value >> 8).Byte(value);

    public BigEndianWriter Int(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return Bytes(bytes);
    }

    public BigEndianWriter Long(ulong value) => Int((uint)(value >> 32)).Int((uint)value);

    public BigEndianWriter Double(double value) => Long((ulong)BitConverter.DoubleToInt64Bits(value));

    public BigEndianWriter Bytes(ReadOnlySpan<byte> value)
    {
        _stream.Write(value);
        return this;
    }

    public BigEndianWriter Zeros(int count) => Bytes(new byte[count]);

    public BigEndianWriter Ascii(string value) => Bytes(Encoding.ASCII.GetBytes(value));

    public BigEndianWriter Utf16(string value) => Bytes(Encoding.BigEndianUnicode.GetBytes(value));

    public BigEndianWriter PadTo(int length) => Zeros(length - Length);

    public byte[] ToArray() => _stream.ToArray();
}
