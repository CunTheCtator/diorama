using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class RenamedCharacters
{
    private const string ImageDirectory = "images/characters/";

    private readonly Dictionary<string, string> _currentNames = new();
    private readonly Dictionary<string, string> _originalNames = new();

    public bool IsEmpty => _originalNames.Count == 0;

    public RenamedCharacters(IEnumerable<CharacterProfile> characters)
    {
        foreach (CharacterProfile character in characters.Where(character => character.OldNames.Count > 0))
        {
            _originalNames.Add(character.Id, character.OldNames[0]);

            foreach (string oldName in character.OldNames.Where(name => name != character.Id))
                _currentNames[oldName] = character.Id;
        }
    }

    public string GetOriginalName(string name) => _originalNames.GetValueOrDefault(name, name);

    public string GetCurrentName(string name) => _currentNames.GetValueOrDefault(name, name);

    public SaveData Update(SaveData save) => IsEmpty ? save : save with
    {
        Line = Update(save.Line),
        Background = UpdateImage(save.Background),
        Characters = Update(save.Characters),
        Page = Update(save.Page),
        Aliases = save.Aliases.ToDictionary(alias => alias.Key, alias => UpdateImage(alias.Value)),
        Outfits = Update(save.Outfits),
        HeldItems = Update(save.HeldItems),
        Backlog = save.Backlog.Select(Update).ToArray()
    };

    private SceneSnapshot Update(SceneSnapshot scene) => scene with
    {
        Line = Update(scene.Line),
        Background = UpdateImage(scene.Background),
        Characters = Update(scene.Characters),
        Page = Update(scene.Page)
    };

    private SavedLine Update(SavedLine line) => line?.Speaker is null ? line : line with { Speaker = GetCurrentName(line.Speaker) };

    private IReadOnlyList<SavedLine> Update(IReadOnlyList<SavedLine> lines) => lines?.Select(Update).ToArray();

    private IReadOnlyList<SavedCharacter> Update(IReadOnlyList<SavedCharacter> characters)
    {
        return characters
            .Select(character => character with { Name = GetCurrentName(character.Name), Image = UpdateImage(character.Image) })
            .ToArray();
    }

    private IReadOnlyDictionary<string, string> Update(IReadOnlyDictionary<string, string> layers)
    {
        var updated = new Dictionary<string, string>();

        foreach ((string character, string layer) in layers)
            updated.TryAdd(GetCurrentName(character), layer);

        return updated;
    }

    private string UpdateImage(string path)
    {
        return path is null ? null : TextureLibrary.JoinLayers(TextureLibrary.GetLayers(path).Select(UpdateLayer));
    }

    private string UpdateLayer(string path)
    {
        if (!path.StartsWith(ImageDirectory, StringComparison.Ordinal))
            return path;

        int end = path.IndexOf('/', ImageDirectory.Length);

        return end < 0 ? path : ImageDirectory + GetCurrentName(path[ImageDirectory.Length..end]) + path[end..];
    }
}
