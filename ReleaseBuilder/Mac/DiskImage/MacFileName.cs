using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class MacFileName
{
    private const int FirstSyllable = 0xAC00;
    private const int LastSyllable = 0xD7A3;
    private const int FirstLead = 0x1100;
    private const int FirstVowel = 0x1161;
    private const int LastConsonantBase = 0x11A7;
    private const int VowelCount = 21;
    private const int FinalCount = 28;

    private static readonly Dictionary<char, string> _decompositions = new();
    private static readonly Dictionary<char, int> _markOrders = new();

    static MacFileName()
    {
        foreach (string line in Encoding.ASCII.GetString(EmbeddedFile.Read("MacFileNames.txt")).Split('\n', StringSplitOptions.TrimEntries))
        {
            if (line.Length == 0)
            {
                continue;
            }

            char character = ParseCharacter(line[..4]);

            if (line[4] == '=')
            {
                _decompositions[character] = string.Concat(line[5..].Split(' ').Select(ParseCharacter));
            }
            else
            {
                _markOrders[character] = int.Parse(line[5..], CultureInfo.InvariantCulture);
            }
        }
    }

    public static string Decompose(string name)
    {
        var characters = new List<char>();

        foreach (char character in name.SelectMany(DecomposeCharacter))
        {
            int order = GetMarkOrder(character);
            int index = characters.Count;

            while (order > 0 && index > 0 && GetMarkOrder(characters[index - 1]) > order)
            {
                index--;
            }

            characters.Insert(index, character);
        }

        return string.Concat(characters);
    }

    private static string DecomposeCharacter(char character)
    {
        if (character is < (char)FirstSyllable or > (char)LastSyllable)
        {
            return _decompositions.GetValueOrDefault(character, character.ToString());
        }

        int syllable = character - FirstSyllable;
        char lead = (char)(FirstLead + syllable / (VowelCount * FinalCount));
        char vowel = (char)(FirstVowel + syllable / FinalCount % VowelCount);
        int final = syllable % FinalCount;

        return final == 0 ? $"{lead}{vowel}" : $"{lead}{vowel}{(char)(LastConsonantBase + final)}";
    }

    private static int GetMarkOrder(char character) => _markOrders.GetValueOrDefault(character);

    private static char ParseCharacter(string code) => (char)int.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
