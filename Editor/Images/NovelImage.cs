using System.IO;

namespace Diorama.Editor;

public sealed record NovelImage(string Path, ImageKind Kind, string Character = null, CharacterLayer Layer = CharacterLayer.Whole)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

    public string Section => Kind switch
    {
        ImageKind.Background => "Backgrounds",
        ImageKind.Illustration => "Illustrations",
        ImageKind.Interface => "Interface",
        ImageKind.Mask => "Masks for scene changes",
        ImageKind.Other => "Other images",
        _ => Layer switch
        {
            CharacterLayer.Outfit => $"{Character}: outfits",
            CharacterLayer.Face => $"{Character}: faces",
            CharacterLayer.Item => $"{Character}: held items",
            _ => Character
        }
    };

    public string Command => Kind switch
    {
        ImageKind.Background or ImageKind.Illustration => $"@scene {Name} #fade",
        ImageKind.Character when Layer == CharacterLayer.Body => null,
        ImageKind.Character when Layer == CharacterLayer.Outfit => $"@show {Character} #outfit {Name}",
        ImageKind.Character when Layer == CharacterLayer.Item => $"@show {Character} #holding {Name}",
        ImageKind.Character => $"@show {Character} {Name} #fade",
        _ => null
    };
}
