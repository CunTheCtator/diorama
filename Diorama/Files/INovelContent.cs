using System.Collections.Generic;

namespace Diorama;

public interface INovelContent
{
    GameFiles Files { get; }
    AliasTable Aliases { get; }
    GameConfig Config { get; }
    InterfaceLook Look { get; }
    GalleryConfig GalleryConfig { get; }
    IReadOnlyDictionary<string, CharacterProfile> Characters { get; }
    CharacterImages CharacterImages { get; }

    void CheckImage(string path);

    void CheckSound(string path);
}
