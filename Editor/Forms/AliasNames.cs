using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama.Editor;

public sealed class AliasNames
{
    private readonly IReadOnlyDictionary<string, string> _aliases;
    private readonly IReadOnlyList<NovelImage> _images;
    private readonly IReadOnlyList<NovelSound> _sounds;

    public AliasNames(NovelFolder novel)
    {
        _aliases = novel.Aliases;
        _images = new ImageLibrary(novel.GameDirectory).GetImages();
        _sounds = new SoundLibrary(novel.GameDirectory).GetSounds();
    }

    public string FindProblem(string name)
    {
        if (!Dialogs.IsName(name) || !name.Any(char.IsLetter))
            return "The name can only have letters, digits and _, and needs a letter.";

        return _aliases.ContainsKey(name) ? $"The alias '{name}' already exists." : null;
    }

    public string FindWarning(string name, string path = null)
    {
        NovelImage[] images = _images.Where(image => image.Name == name && image.Path != path).ToArray();

        if (images.Any(image => image is { Kind: ImageKind.Character, Layer: CharacterLayer.Whole or CharacterLayer.Face }))
            return $"Replaces the {name} expression of every character";

        string replaced = images.Select(Describe).Concat(_sounds.Where(sound => sound.Name == name && sound.Path != path).Select(Describe))
            .FirstOrDefault(description => description is not null);

        return replaced is null ? null : $"Replaces the {replaced} with the same name";
    }

    private static string Describe(NovelImage image) => image.Kind switch
    {
        ImageKind.Background => "background",
        ImageKind.Illustration => "illustration",
        ImageKind.Interface => "interface image",
        ImageKind.Mask => "mask",
        _ => null
    };

    private static string Describe(NovelSound sound) => sound.Kind switch
    {
        SoundKind.Music => "music",
        SoundKind.Effect => "sound effect",
        SoundKind.Voice => "voice line",
        _ => null
    };
}
