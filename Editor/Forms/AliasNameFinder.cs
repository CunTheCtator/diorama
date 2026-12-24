using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama.Editor;

public sealed class AliasNameFinder : ScriptNameFinder
{
    private readonly Dictionary<string, HashSet<string>> _localNamesByLabel = new();

    private int _lineCount;
    private int _commandCount;

    protected override string Description => Counter.Describe((_commandCount, "command"), (_lineCount, "voice line"));

    public AliasNameFinder(NovelFile file, string name) : base(file, name)
    {
        int[] starts = Enumerable.Range(0, Tokens.Count).Where(index => Tokens[index] is { Kind: TokenKind.Command, Value: "label" }).ToArray();

        for (int label = 0; label < starts.Length; label++)
            FindInLabel(starts[label], label + 1 < starts.Length ? starts[label + 1] : Tokens.Count);
    }

    public string FindLabelWithLocal(string name) => _localNamesByLabel.FirstOrDefault(label => label.Value.Contains(name)).Key;

    private void FindInLabel(int start, int end)
    {
        HashSet<string> localNames = Enumerable.Range(start, end - start)
            .Where(index => Tokens[index] is { Kind: TokenKind.Command, Value: "alias" })
            .Select(index => Tokens[index + 1].Value)
            .ToHashSet();

        if (localNames.Contains(Name))
            return;

        int oldCount = _lineCount + _commandCount;

        for (int index = start; index < end; index++)
        {
            if (Tokens[index].Kind == TokenKind.Command)
                FindInCommand(Tokens[index], GetValues(index));
            else if (Tokens[index] is { Kind: TokenKind.Keyword, Value: "voice" } && Tokens[index - 1].Kind == TokenKind.String && IsName(Tokens[index + 1]))
                Add(Tokens[index + 1], ref _lineCount);
        }

        if (_lineCount + _commandCount > oldCount)
            _localNamesByLabel[Tokens[start + 1].Value] = localNames;
    }

    private void FindInCommand(Token command, Token[] values)
    {
        int nameIndex = command.Value switch
        {
            "scene" => 0,
            "show" or "play" => 1,
            _ => -1
        };
        int argumentCount = values.TakeWhile(token => token.Kind != TokenKind.Keyword).Count();

        if (nameIndex < 0)
            CheckPluginCommand(command, values);
        else if (nameIndex < argumentCount && IsName(values[nameIndex]))
            Add(values[nameIndex], ref _commandCount);

        int mask = Array.FindIndex(values, token => token is { Kind: TokenKind.Keyword, Value: "mask" }) + 1;

        if (command.Value == "scene" && mask > 0 && mask < values.Length && IsName(values[mask]))
            Add(values[mask], ref _commandCount);
    }
}
