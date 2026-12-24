using System.IO;
using NLayer;

namespace Diorama;

public sealed class Mp3Decoder : SoundDecoder
{
    private readonly MpegFile _file;

    public override int SampleRate => _file.SampleRate;
    public override int Channels => _file.Channels;
    public override long Length => _file.Length / (sizeof(float) * _file.Channels);

    public Mp3Decoder(byte[] content)
    {
        _file = new MpegFile(new MemoryStream(content));
    }

    public override int Read(float[] samples, int offset, int count) => _file.ReadSamples(samples, offset, count);

    public override void Restart() => _file.Position = 0;

    public override void Dispose() => _file.Dispose();
}
