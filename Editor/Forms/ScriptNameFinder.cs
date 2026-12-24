using System.Collections.Generic;
using System.Linq;

namespace Diorama.Editor;

public abstract class ScriptNameFinder
{
    private readonly IReadOnlyList<int> _originalOffsets;
    private readonly CommandRegistry _commands = new();
    private readonly List<int> _offsets = new();
    private readonly List<string> _pluginCommands = new();

    protected NovelFile File { get; }
    protected string Name { get; }
    protected string Text { get; }
    protected IReadOnlyList<Token> Tokens { get; }
    protected abstract string Description { get; }

    public IReadOnlyList<string> PluginCommands => _pluginCommands;

    protected ScriptNameFinder(NovelFile file, string name)
    {
        File = file;
        Name = name;
        Text = file.Text.ReplaceLineEndings("\n");
        _originalOffsets = FindOriginalOffsets(file.Text);
        BuiltInCommands.Register(_commands, null, null);
        Parser.Parse(file.Text, file.Name);
        Tokens = Lexer.Tokenize(file.Text, file.Name);
    }

    public NameUses GetUses() => new(File, _offsets, Description);

    protected Token[] GetValues(int commandIndex)
    {
        return Tokens.Skip(commandIndex + 1)
            .TakeWhile(token => token.Kind is TokenKind.Word or TokenKind.Number or TokenKind.String or TokenKind.Keyword)
            .ToArray();
    }

    protected bool IsName(Token token) => token.Kind != TokenKind.Keyword && token.Value == Name;

    protected void Add(Token token, ref int count) => Add(token.Kind == TokenKind.String ? token.Start + 1 : token.Start, ref count);

    protected void Add(int offset, ref int count)
    {
        _offsets.Add(_originalOffsets[offset]);
        count++;
    }

    protected void CheckPluginCommand(Token command, IEnumerable<Token> values)
    {
        if (!CommandRegistry.IsReserved(command.Value) && !_commands.TryGet(command.Value, out _) && values.Any(IsName))
            _pluginCommands.Add($"{File.Name}, line {command.Line}: @{command.Value}");
    }

    private static int[] FindOriginalOffsets(string text)
    {
        return Enumerable.Range(0, text.Length + 1)
            .Where(index => index == 0 || index == text.Length || text[index] != '\n' || text[index - 1] != '\r')
            .ToArray();
    }
}
