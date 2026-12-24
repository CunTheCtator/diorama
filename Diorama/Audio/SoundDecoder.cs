using System;

namespace Diorama;

public abstract class SoundDecoder : IDisposable
{
    public abstract int SampleRate { get; }
    public abstract int Channels { get; }
    public abstract long Length { get; }

    public abstract int Read(float[] samples, int offset, int count);

    public abstract void Restart();

    public virtual void Dispose()
    {
    }
}
