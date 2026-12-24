using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.Editor;

public static class CharacterNames
{
    public static string FindProblem(IEnumerable<CharacterProfile> characters, string name, string renamed = null)
    {
        if (!Dialogs.IsName(name) || !name.Any(char.IsLetter))
            return "The name can only have letters, digits and _, and needs a letter.";

        if (StagePositions.Parse(name) is not null)
            return $"'{name}' is a place on the stage, so '@camera #at {name}' would be unclear.";

        if (characters.FirstOrDefault(character => character.Id != renamed && character.HasBeen(name)) is not CharacterProfile other)
            return null;

        return other.Id == name
            ? $"The character '{name}' already exists."
            : $"'{name}' is an old name of '{other.Id}', so old saves would mix them up.";
    }

    public static string FindFolderProblem(NovelFolder novel, string oldName, string name)
    {
        return Directory.Exists(GetFolder(novel, name)) && !string.Equals(oldName, name, StringComparison.OrdinalIgnoreCase)
            ? $"There is already a folder 'images/characters/{name}'."
            : null;
    }

    public static string GetFolder(NovelFolder novel, string name) => Path.Combine(novel.GameDirectory, "images", "characters", name);
}
