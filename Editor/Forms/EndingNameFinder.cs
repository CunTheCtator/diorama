namespace Diorama.Editor;

public sealed class EndingNameFinder : ScriptNameFinder
{
    private int _count;

    protected override string Description => Counter.Describe((_count, "command"));

    public EndingNameFinder(NovelFile file, string name) : base(file, name)
    {
        for (int index = 0; index < Tokens.Count; index++)
        {
            if (Tokens[index].Kind != TokenKind.Command)
                continue;

            Token[] values = GetValues(index);

            if (Tokens[index].Value != "end")
                CheckPluginCommand(Tokens[index], values);
            else if (values.Length > 0 && IsName(values[0]))
                Add(values[0], ref _count);
        }
    }
}
