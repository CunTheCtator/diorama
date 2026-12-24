using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record CharacterProfile(string Id, string DisplayName, Color NameColor, float Scale, string Outfit)
{
    public const string DefaultOutfit = "default";
    public const string OldNamesKey = "oldNames";

    public IReadOnlyList<string> OldNames { get; init; } = Array.Empty<string>();

    public static IReadOnlyDictionary<string, CharacterProfile> AllFrom(SettingsFile file)
    {
        file.Root.CheckKeys();
        Dictionary<string, CharacterProfile> characters = file.Blocks.ToDictionary(pair => pair.Key, pair => From(pair.Key, pair.Value));

        foreach (CharacterProfile character in characters.Values)
        {
            foreach (string oldName in character.OldNames)
            {
                if (characters.Values.FirstOrDefault(other => other != character && other.HasBeen(oldName)) is CharacterProfile other)
                    throw file.Blocks[character.Id].CreateError(OldNamesKey, $"'{oldName}' is an old name of '{character.Id}', so '{other.Id}' can't have it too.");
            }
        }

        return characters;
    }

    public bool HasBeen(string name) => name == Id || OldNames.Contains(name);

    private static CharacterProfile From(string id, SettingsBlock block)
    {
        block.CheckKeys("name", "color", "scale", "outfit", OldNamesKey);

        return new CharacterProfile(
            id,
            block.GetText("name"),
            block.GetColor("color", Color.White),
            block.GetPositiveNumber("scale", 1f),
            block.GetText("outfit", DefaultOutfit)
        )
        {
            OldNames = block.GetText(OldNamesKey, "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
        };
    }
}
