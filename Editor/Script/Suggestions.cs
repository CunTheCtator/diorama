using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Diorama.Editor;

public sealed class Suggestions
{
    private static readonly string[] Commands =
    {
        "label", "jump", "end", "if", "else", "menu", "scene", "show", "hide", "play", "stop", "alias", "nvl", "adv", "clear",
        "move", "bob", "camera", "shake"
    };
    private static readonly string[] Positions = { "left", "midleft", "center", "midright", "right" };
    private static readonly Regex LastWord = new(@"[\p{L}\p{Nd}_]*$");
    private static readonly Regex LabelStart = new(@"@label\s+([\p{L}\p{Nd}_]+)");
    private static readonly Regex Alias = new(@"@alias\s+([\p{L}\p{Nd}_]+)");
    private static readonly Regex Variable = new(@"\$([\p{L}_][\p{L}\p{Nd}_]*)");
    private static readonly Regex PluginCommand = new(@"\bCommands\s*\.\s*Register\(\s*""([^""]+)""");
    private static readonly Regex ExpressionStart = new(@"^(?:\$[\p{L}\p{Nd}_]+\s*[-+*/%]?=|(?:.*\s)?@(?:else\s+)?if(?=[\s(!]))");
    private static readonly Regex MenuStart = new(@"^@menu\s");
    private static readonly Regex ChoiceStart = new(@"^""(?:[^""\\]|\\.)*""\s*#");
    private static readonly string[] Tags = { "b", "i", "w", "color", "size", "speed" };
    private static readonly Regex TagStart = new(@"(?<!\{)\{(?:(/?)|([\p{L}\p{Nd}_]+)=)$");
    private static readonly Regex OpenedTag = new(@"\{\{|\{(/?)([a-z][\p{L}\p{Nd}_]*)(?:=[^{}]*)?\}");
    private static readonly Regex Argument = new(@"""[^""]*""|\S+");
    private static readonly Regex TextInQuotes = new(@"""[^""]*""?");
    private static readonly Regex LastFunctionName = new(@"([\p{L}_][\p{L}\p{Nd}_]*)$");
    private static readonly Regex EndingBlock = new(@"\bendings\s*\{([^}]*)\}");
    private static readonly Regex EndingName = new(@"^\s*([\p{L}\p{Nd}_]+)\s", RegexOptions.Multiline);
    private static readonly Regex CharacterStart = new(@"^\s*([^\s""{}]+)\s*\{", RegexOptions.Multiline);

    private readonly NovelFolder _novel;

    private PluginCatalog Plugins => _novel.PluginCatalog;

    public Suggestions(NovelFolder novel)
    {
        _novel = novel;
    }

    public IReadOnlyList<string> Labels => FindNames(LabelStart, file => file.IsScript);
    public IReadOnlyList<string> CharacterIds => FindNames(CharacterStart, file => file.Name == "characters.cdio");

    public static string GetTypedWord(string lineStart) => LastWord.Match(lineStart).Value;

    public IReadOnlyList<string> Find(string lineStart)
    {
        string typed = GetTypedWord(lineStart);

        return FindCandidates(lineStart[..^typed.Length].TrimStart(), typed)
            .Where(name => name.TrimStart('"').StartsWith(typed, StringComparison.OrdinalIgnoreCase) && name != typed)
            .Distinct()
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private IEnumerable<string> FindCandidates(string before, string typed)
    {
        if (IsInText(before, typed) && TagStart.Match(before) is { Success: true } tag)
            return FindInTag(before, tag);

        if (before.EndsWith('@'))
            return Commands.Concat(FindNames(PluginCommand, file => file.IsPlugin)).Concat(Plugins.Commands.Keys);

        if (before.EndsWith('$'))
            return FindVariables();

        if (before.EndsWith('['))
            return FindVariables().Concat(Plugins.Values);

        if (before.EndsWith('#') && FindOptionsInMenu(before) is { } options)
            return options.Keys;

        if (before.EndsWith('#'))
            return FindOptions(before.Split(' ')[0]);

        if (before.Length == 0)
            return typed.Length > 0 ? CharacterIds : Array.Empty<string>();

        if (ExpressionStart.Match(before) is { Success: true } start)
            return FindInExpression(before[start.Length..]);

        string[] words = before.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (!before.EndsWith(' '))
            return Array.Empty<string>();

        if (FindOptionsInMenu(before) is { } known)
            return FindNames(FindOptionValue(known, before));

        if (words[0].StartsWith('@') && Plugins.Commands.TryGetValue(words[0][1..], out PluginUsage command))
            return FindNames(FindParameter(command, before));

        if (FindValues(words) is IEnumerable<string> values)
            return values;

        if (words[^1] == "#voice")
            return FindSounds("voice").Concat(FindGlobalAliases("audio/voice/", SoundFile.Extensions.ToArray()));

        return (words[0], words.Length) switch
        {
            ("@jump", 1) => Labels,
            ("@end", 1) => FindEndings(),
            ("@scene", 1) => FindFiles("images/backgrounds", "*.png").Concat(FindFiles("images/cgs", "*.png")).Concat(FindAliases()),
            ("@show" or "@hide" or "@move" or "@bob", 1) => CharacterIds,
            ("@bob", 2) => new[] { "stop" },
            ("@camera", 1) => new[] { "reset" },
            ("@show", 2) => FindExpressions(words[1]).Concat(FindGlobalAliases($"images/characters/{words[1]}/", ".png")),
            ("@play", 1) => new[] { "music", "sfx" },
            ("@play", 2) => FindSounds(words[1]).Concat(FindGlobalAliases($"audio/{words[1]}/", SoundFile.Extensions.ToArray())),
            ("@stop", 1) => new[] { "music" },
            _ => Array.Empty<string>()
        };
    }

    private static bool IsInText(string before, string typed)
    {
        if (before.Length == 0 || before[0] is '@' or '$' or '#' or '}')
            return false;

        return before == "{" ? typed.Length > 0 : !before.Contains('"') || TextInQuotes.Matches(before).Any(text => text.Index + text.Length == before.Length);
    }

    private IEnumerable<string> FindInTag(string before, Match tag)
    {
        if (tag.Groups[2].Success)
            return Plugins.TextTags.GetValueOrDefault(tag.Groups[2].Value)?.FindArgument(0)?.Choices ?? Array.Empty<string>();

        if (tag.Groups[1].Length == 0)
            return Tags.Concat(Plugins.TextTags.Keys);

        var open = new Stack<string>();

        foreach (Match earlier in OpenedTag.Matches(before).Where(earlier => earlier.Groups[2].Success && earlier.Groups[2].Value != "w"))
        {
            if (earlier.Groups[1].Length == 0)
                open.Push(earlier.Groups[2].Value);
            else if (open.Contains(earlier.Groups[2].Value))
                while (open.Pop() != earlier.Groups[2].Value) { }
        }

        return open.Take(1);
    }

    private IReadOnlyDictionary<string, PluginUsage> FindOptionsInMenu(string before)
    {
        return MenuStart.IsMatch(before) ? Plugins.MenuOptions : ChoiceStart.IsMatch(before) ? Plugins.ChoiceOptions : null;
    }

    private static PluginValue FindOptionValue(IReadOnlyDictionary<string, PluginUsage> options, string before)
    {
        string[] words = Argument.Matches(before).Select(match => match.Value).ToArray();
        int option = Array.FindLastIndex(words, word => word.StartsWith('#'));
        return option < 0 ? null : options.GetValueOrDefault(words[option][1..])?.FindArgument(words.Length - 1 - option);
    }

    private static PluginValue FindParameter(PluginUsage command, string before)
    {
        string[] words = Argument.Matches(before).Select(match => match.Value).ToArray();
        int option = Array.FindLastIndex(words, word => word.StartsWith('#'));

        if (option < 0)
            return command.FindArgument(words.Length - 1);

        return option == words.Length - 1 ? command.FindOption(words[option][1..]) : null;
    }

    private IEnumerable<string> FindInExpression(string expression)
    {
        string text = TextInQuotes.Replace(expression, match => match.Value.Length > 1 && match.Value.EndsWith('"') ? new string('_', match.Length) : new string('"', match.Length));

        if (text.Length == 0 || text.EndsWith('"') || !(char.IsWhiteSpace(text[^1]) || text[^1] is '(' or '!' or ','))
            return Array.Empty<string>();

        IEnumerable<string> names = FindVariables().Concat(Plugins.Values).Concat(Plugins.Functions.Keys);
        return FindNames(FindFunctionArgument(text)).Concat(names);
    }

    private PluginValue FindFunctionArgument(string expression)
    {
        int depth = 0;
        int argument = 0;

        for (int index = expression.Length - 1; index >= 0; index--)
        {
            if (expression[index] == ')')
            {
                depth++;
            }
            else if (expression[index] == ',' && depth == 0)
            {
                argument++;
            }
            else if (expression[index] == '(' && depth-- == 0)
            {
                string name = LastFunctionName.Match(expression[..index]).Value;
                return Plugins.Functions.GetValueOrDefault(name)?.FindArgument(argument);
            }
        }

        return null;
    }

    private IEnumerable<string> FindNames(PluginValue parameter)
    {
        if (parameter is null)
            return Array.Empty<string>();

        return parameter.Kind == PluginValueKind.Variable
            ? FindVariables()
            : parameter.Choices.Select(name => LastWord.Match(name).Length == name.Length ? name : $"\"{name}\"");
    }

    private IEnumerable<string> FindValues(string[] words) => words[^1] switch
    {
        "#at" => words[0] == "@camera" ? Positions.Concat(CharacterIds) : Positions,
        "#ease" => new[] { "smooth", "linear", "in", "out" },
        "#wipe" => new[] { "left", "right", "top", "bottom" },
        "#outfit" when words.Length > 2 => FindFiles($"images/characters/{words[1]}/{CharacterImages.Outfits}", "*.png"),
        "#holding" when words.Length > 2 => FindFiles($"images/characters/{words[1]}/{CharacterImages.Items}", "*.png").Append(CharacterImages.NoItem),
        "#mask" => new[] { "circle", "blinds" }.Concat(FindFiles("images/masks", "*.png")),
        _ => null
    };

    private string[] FindOptions(string firstWord) => firstWord switch
    {
        "@show" => new[] { "at", "fade", "outfit", "holding" },
        "@scene" => new[] { "fade", "wipe", "mask" },
        "@hide" => new[] { "fade" },
        "@move" => new[] { "at", "y", "scale", "over", "ease" },
        "@bob" => new[] { "height", "every", "times" },
        "@camera" => new[] { "at", "y", "zoom", "over", "ease" },
        "@shake" => new[] { "strength", "over" },
        _ when firstWord.StartsWith('@') => Plugins.Commands.GetValueOrDefault(firstWord[1..])?.Options.Select(option => option.Name).ToArray() ?? Array.Empty<string>(),
        _ => new[] { "voice" }
    };

    private IEnumerable<string> FindExpressions(string character)
    {
        string directory = $"images/characters/{character}";
        string[] faces = FindFiles($"{directory}/{CharacterImages.Faces}", "*.png").ToArray();

        return FindFiles(directory, "*.png").Where(name => faces.Length == 0 || name != CharacterImages.Body).Concat(faces);
    }

    private IEnumerable<string> FindSounds(string kind)
    {
        return SoundFile.Extensions.SelectMany(extension => FindFiles($"audio/{kind}", "*" + extension));
    }

    private IEnumerable<string> FindVariables()
    {
        return FindNames(Variable, file => file.IsScript);
    }

    private IEnumerable<string> FindEndings()
    {
        string gallery = _novel.Files.FirstOrDefault(file => file.Name == GalleryConfig.FileName)?.Text ?? "";
        return EndingName.Matches(EndingBlock.Match(gallery).Groups[1].Value).Select(match => match.Groups[1].Value);
    }

    private IEnumerable<string> FindAliases() => FindNames(Alias, file => file.IsScript).Concat(FindGlobalAliases("images/", ".png"));

    private IEnumerable<string> FindGlobalAliases(string directory, params string[] extensions)
    {
        return _novel.Aliases
            .Where(alias => alias.Value.StartsWith(directory, StringComparison.Ordinal) && extensions.Contains(Path.GetExtension(alias.Value)))
            .Select(alias => alias.Key);
    }

    private IReadOnlyList<string> FindNames(Regex pattern, Func<NovelFile, bool> isIncluded)
    {
        return _novel.Files
            .Where(isIncluded)
            .SelectMany(file => pattern.Matches(file.Text))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToArray();
    }

    private IEnumerable<string> FindFiles(string relativeDirectory, string pattern)
    {
        string directory = Path.Combine(_novel.GameDirectory, relativeDirectory);

        return Directory.Exists(directory)
            ? Directory.GetFiles(directory, pattern).Select(Path.GetFileNameWithoutExtension)
            : Array.Empty<string>();
    }
}
