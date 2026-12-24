namespace Diorama.Editor;

public sealed class RecordNameFinder : ScriptNameFinder
{
    private readonly int _count;

    protected override string Description => Counter.Describe(_count, "place");

    public RecordNameFinder(NovelFile file, string name, PluginCatalog plugins, string recordFile) : base(file, name)
    {
        foreach (Token token in PluginNameFinder.FindInScript(Tokens, plugins, value => value.RecordFile == recordFile, name))
            Add(token, ref _count);

        foreach (int offset in PluginNameFinder.FindInTags(Tokens, Text, plugins, value => value.RecordFile == recordFile, name))
            Add(offset, ref _count);
    }
}
