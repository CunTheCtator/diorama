using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Diorama.Editor;

public static class PluginNameFinder
{
    private static readonly Regex ListItem = new(@"\S+");
    private static readonly Regex TagWithValue = new(@"\{\{|\{([a-z][\p{L}\p{Nd}_]*)=\s*([^{}]*?)\s*\}");

    public static IEnumerable<Token> FindInScript(IReadOnlyList<Token> tokens, PluginCatalog plugins, Func<PluginValue, bool> isWanted, string name)
    {
        for (int index = 0; index < tokens.Count; index++)
        {
            Token token = tokens[index];
            IEnumerable<(PluginValue Value, Token Token)> values = Array.Empty<(PluginValue, Token)>();

            if (token.Kind == TokenKind.Command && plugins.Commands.TryGetValue(token.Value, out PluginUsage command))
                values = FindCommandValues(tokens, index, command);
            else if (token.Kind == TokenKind.Word && IsOperator(tokens[index + 1], "(") && plugins.Functions.TryGetValue(token.Value, out PluginUsage function))
                values = FindFunctionValues(tokens, index + 2, function);
            else if (token.Kind == TokenKind.Command && token.Value == "menu")
                values = FindOptionValues(tokens, index, plugins.MenuOptions);
            else if (token.Kind == TokenKind.String && IsChoice(tokens, index))
                values = FindOptionValues(tokens, index, plugins.ChoiceOptions);

            foreach ((PluginValue value, Token used) in values)
            {
                if (used.Value == name && value is not null && isWanted(value))
                    yield return used;
            }
        }
    }

    public static IEnumerable<int> FindInTags(
        IReadOnlyList<Token> tokens, string text, PluginCatalog plugins, Func<PluginValue, bool> isWanted, string name)
    {
        return tokens
            .Where(token => token.Kind is TokenKind.String or TokenKind.Narration)
            .SelectMany(token => TagWithValue.Matches(text.Substring(token.Start, token.Length)).Select(tag => (token.Start, Tag: tag)))
            .Where(found => found.Tag.Groups[2].Success && found.Tag.Groups[2].Value == name)
            .Where(found => plugins.TextTags.GetValueOrDefault(found.Tag.Groups[1].Value)?.FindArgument(0) is PluginValue value && isWanted(value))
            .Select(found => found.Start + found.Tag.Groups[2].Index);
    }

    public static IEnumerable<NameUses> FindInContent(NovelFolder novel, Func<PluginValue, bool> isWanted, string name)
    {
        foreach (PluginContentFile content in novel.PluginCatalog.Files)
        {
            Dictionary<string, PluginValue> values = content.Values.Where(isWanted).ToDictionary(value => value.Name);

            if (values.Count == 0 || novel.Files.FirstOrDefault(file => file.Name == content.Path) is not NovelFile file)
                continue;

            SettingsFile settings = new SettingsEditor(file).Parse();
            IEnumerable<SettingsBlock> blocks = content.HasRecords ? settings.Blocks.Values : new[] { settings.Root };
            int[] offsets = blocks
                .SelectMany(block => block.Entries)
                .Where(entry => values.ContainsKey(entry.Key))
                .SelectMany(entry => FindInEntry(file, entry.Value, values[entry.Key].IsList, name))
                .ToArray();

            yield return new NameUses(file, offsets, Counter.Describe(offsets.Length, "setting"));
        }
    }

    private static IEnumerable<(PluginValue, Token)> FindCommandValues(IReadOnlyList<Token> tokens, int commandIndex, PluginUsage command)
    {
        PluginValue option = null;
        bool hasOption = false;
        int argument = 0;

        for (int index = commandIndex + 1; tokens[index].Kind is TokenKind.Word or TokenKind.Number or TokenKind.String or TokenKind.Keyword; index++)
        {
            if (tokens[index].Kind == TokenKind.Keyword)
            {
                option = command.FindOption(tokens[index].Value);
                hasOption = true;
            }
            else
            {
                yield return (hasOption ? option : command.FindArgument(argument++), tokens[index]);
            }
        }
    }

    private static bool IsChoice(IReadOnlyList<Token> tokens, int index)
    {
        return index == 0 || tokens[index - 1].Kind is TokenKind.EndOfLine or TokenKind.OpenBrace or TokenKind.CloseBrace;
    }

    private static IEnumerable<(PluginValue, Token)> FindOptionValues(
        IReadOnlyList<Token> tokens, int ownerIndex, IReadOnlyDictionary<string, PluginUsage> options)
    {
        PluginUsage option = null;
        int argument = 0;

        for (int index = ownerIndex + 1; tokens[index].Kind is TokenKind.Word or TokenKind.Number or TokenKind.String or TokenKind.Keyword; index++)
        {
            if (tokens[index].Kind == TokenKind.Keyword)
            {
                option = options.GetValueOrDefault(tokens[index].Value);
                argument = 0;
            }
            else
            {
                yield return (option?.FindArgument(argument++), tokens[index]);
            }
        }
    }

    private static IEnumerable<(PluginValue, Token)> FindFunctionValues(IReadOnlyList<Token> tokens, int firstIndex, PluginUsage function)
    {
        int depth = 1;
        int argument = 0;

        for (int index = firstIndex; tokens[index].Kind is TokenKind.Word or TokenKind.Number or TokenKind.String or TokenKind.Operator; index++)
        {
            Token token = tokens[index];

            if (IsOperator(token, "("))
                depth++;
            else if (IsOperator(token, ")") && --depth == 0)
                yield break;
            else if (IsOperator(token, ",") && depth == 1)
                argument++;
            else if (depth == 1 && token.Kind != TokenKind.Operator && IsWholeArgument(tokens, index))
                yield return (function.FindArgument(argument), token);
        }
    }

    private static bool IsWholeArgument(IReadOnlyList<Token> tokens, int index)
    {
        return tokens[index - 1] is { Kind: TokenKind.Operator, Value: "(" or "," } && tokens[index + 1] is { Kind: TokenKind.Operator, Value: ")" or "," };
    }

    private static IEnumerable<int> FindInEntry(NovelFile file, SettingsEntry entry, bool isList, string name)
    {
        int start = file.Document.GetLineByNumber(entry.Line).Offset + entry.ValueColumn + (entry.IsQuoted ? 1 : 0);

        if (!isList)
            return entry.Value == name ? new[] { start } : Array.Empty<int>();

        return ListItem.Matches(entry.Value).Where(item => item.Value == name).Select(item => start + item.Index);
    }

    private static bool IsOperator(Token token, string value) => token.Kind == TokenKind.Operator && token.Value == value;
}
