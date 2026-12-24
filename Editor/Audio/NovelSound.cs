namespace Diorama.Editor;

public sealed record NovelSound(string Path, SoundKind Kind)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

    public string Section => Kind switch
    {
        SoundKind.Music => "Music",
        SoundKind.Effect => "Sound effects",
        SoundKind.Voice => "Voice lines",
        _ => "Other sounds"
    };

    public string Command => Kind switch
    {
        SoundKind.Music => $"@play music {Name}",
        SoundKind.Effect => $"@play sfx {Name}",
        SoundKind.Voice => $"#voice {Name}",
        _ => null
    };
}
