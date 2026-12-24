using System;
using System.IO;
using System.Text;

namespace Diorama;

public sealed class WavDecoder : SoundDecoder
{
    private const int IntegerFormat = 1;
    private const int FloatFormat = 3;
    private const int ExtensibleFormat = 0xFFFE;

    private readonly ReadOnlyMemory<byte> _data;
    private readonly int _format;
    private readonly int _bits;

    private int _position;

    private int SampleSize => _bits / 8;
    private int SampleCount => (int)Length * Channels;

    public override int SampleRate { get; }
    public override int Channels { get; }
    public override long Length => _data.Length / (SampleSize * Channels);

    public WavDecoder(byte[] content)
    {
        ReadOnlySpan<byte> description = FindChunk(content, "fmt ").Span;
        _data = FindChunk(content, "data");
        _format = BitConverter.ToUInt16(description);
        _bits = BitConverter.ToUInt16(description[14..]);
        Channels = BitConverter.ToUInt16(description[2..]);
        SampleRate = BitConverter.ToInt32(description[4..]);

        if (_format == ExtensibleFormat)
            _format = BitConverter.ToUInt16(description[24..]);

        if (Channels == 0 || (_format, _bits) is not ((IntegerFormat, 8 or 16 or 24 or 32) or (FloatFormat, 32 or 64)))
            throw new InvalidDataException("This kind of WAV isn't supported.");
    }

    public override int Read(float[] samples, int offset, int count)
    {
        int readCount = Math.Min(count, SampleCount - _position);
        ReadOnlySpan<byte> data = _data.Span;

        for (int index = 0; index < readCount; index++)
            samples[offset + index] = ReadSample(data[(_position++ * SampleSize)..]);

        return readCount;
    }

    public override void Restart() => _position = 0;

    private float ReadSample(ReadOnlySpan<byte> bytes) => (_format, _bits) switch
    {
        (IntegerFormat, 8) => (bytes[0] - 128) / 128f,
        (IntegerFormat, 16) => BitConverter.ToInt16(bytes) / 32768f,
        (IntegerFormat, 24) => ((bytes[0] << 8 | bytes[1] << 16 | bytes[2] << 24) >> 8) / 8388608f,
        (IntegerFormat, 32) => BitConverter.ToInt32(bytes) / 2147483648f,
        (FloatFormat, 32) => BitConverter.ToSingle(bytes),
        _ => (float)BitConverter.ToDouble(bytes)
    };

    private static ReadOnlyMemory<byte> FindChunk(byte[] content, string name)
    {
        for (long offset = 12; offset + 8 <= content.Length;)
        {
            long size = BitConverter.ToUInt32(content, (int)offset + 4);
            long start = offset + 8;

            if (Encoding.ASCII.GetString(content, (int)offset, 4) == name)
                return content.AsMemory((int)start, (int)Math.Min(size, content.Length - start));

            offset = start + size + size % 2;
        }

        throw new InvalidDataException($"The '{name.Trim()}' part is missing.");
    }
}
