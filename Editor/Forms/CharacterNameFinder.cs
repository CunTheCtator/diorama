using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Diorama.Editor;

public sealed class CharacterNameFinder : ScriptNameFinder
{
    private static readonly HashSet<string> CharacterCommands = new() { "show", "hide", "move", "bob" };

    private readonly Regex _folder;
    private readonly bool _canBeCameraTarget;
    private readonly PluginCatalog _plugins;

    private int _lineCount;
    private int _commandCount;
    private int _aliasCount;
    private int _pluginCount;

    public bool HasVariable => Tokens.Any(token => token.Kind == TokenKind.Variable && token.Value == Name);

    protected override string Description => Counter.Describe((_lineCount, "dialogue line"), (_commandCount, "command"), (_aliasCount, "alias"), (_pluginCount, "plugin use"));

    public CharacterNameFinder(NovelFile file, string name, PluginCatalog plugins) : base(file, name)
    {
        _folder = CreateFolderPattern(name);
        _plugins = plugins;
        _canBeCameraTarget = StagePositions.Parse(name) is null
            && !double.TryParse(name, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);

        for (int index = 0; index < Tokens.Count; index++)
        {
            if (Tokens[index].Kind == TokenKind.Command)
                FindInCommand(Tokens[index], GetValues(index));
            else if (IsSpeaker(index))
                Add(Tokens[index], ref _lineCount);
        }

        foreach (Token token in PluginNameFinder.FindInScript(Tokens, plugins, value => value.IsCharacter, name))
            Add(token, ref _pluginCount);

        foreach (int offset in PluginNameFinder.FindInTags(Tokens, Text, plugins, value => value.IsCharacter, name))
            Add(offset, ref _pluginCount);
    }

    public static Regex CreateFolderPattern(string name) => new($@"^""?(?:\.?[/\\]+)*images[/\\]+characters[/\\]+({Regex.Escape(name)})(?=[/\\])");

    private bool IsSpeaker(int index)
    {
        return Tokens[index].Kind == TokenKind.Word
            && Tokens[index].Value == Name
            && Tokens[index + 1].Kind == TokenKind.String
            && (index == 0 || Tokens[index - 1].Kind is TokenKind.EndOfLine or TokenKind.OpenBrace or TokenKind.CloseBrace);
    }

    private void FindInCommand(Token command, Token[] values)
    {
        if (CharacterCommands.Contains(command.Value))
        {
            if (values.Length > 0 && IsName(values[0]))
                Add(values[0], ref _commandCount);
        }
        else if (command.Value == "camera")
        {
            int target = Array.FindIndex(values, token => token is { Kind: TokenKind.Keyword, Value: "at" }) + 1;

            if (_canBeCameraTarget && target > 0 && target < values.Length && IsName(values[target]))
                Add(values[target], ref _commandCount);
        }
        else if (command.Value == "alias")
        {
            if (values.Length == 2 && _folder.Match(Text.Substring(values[1].Start, values[1].Length)) is { Success: true } match)
                Add(values[1].Start + match.Groups[1].Index, ref _aliasCount);
        }
        else if (!_plugins.Commands.ContainsKey(command.Value))
        {
            CheckPluginCommand(command, values);
        }
    }
}
