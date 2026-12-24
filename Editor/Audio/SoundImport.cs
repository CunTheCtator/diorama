using System;

namespace Diorama.Editor;

public sealed record SoundImport(byte[] Content, string Extension, TimeSpan Duration)
{
    public static SoundImport Read(byte[] content, string fileName)
    {
        byte[] playable = Resampler.MakePlayable(content);
        using SoundFile file = SoundFile.Read(playable, fileName);
        return new SoundImport(playable, file.Extension, file.Duration);
    }
}
