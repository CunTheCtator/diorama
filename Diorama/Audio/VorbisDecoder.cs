using System.IO;
using NVorbis;

namespace Diorama;

public sealed class VorbisDecoder : SoundDecoder
{
    private readonly VorbisReader _reader;

    public override int SampleRate => _reader.SampleRate;
    public override int Channels => _reader.Channels;
    public override long Length => _reader.TotalSamples;

    public VorbisDecoder(byte[] content)
    {
        _reader = new VorbisReader(new MemoryStream(content));
    }

    public override int Read(float[] samples, int offset, int count) => _reader.ReadSamples(samples, offset, count);

    public override void Restart() => _reader.SamplePosition = 0;

    public override void Dispose() => _reader.Dispose();
}
