using System.Collections.Generic;
using System.Linq;

namespace Diorama.Editor;

public sealed class RecordRename : NameChange
{
    private readonly IReadOnlyCollection<string> _names;

    public override string Note => $"Variables that hold \"{OldName}\" as text stay as they are, and saves from before lose it.";

    public RecordRename(NovelFolder novel, PluginContentFile content, string oldName) : base(novel, oldName)
    {
        NovelFile file = novel.OpenSettings(content.Path);
        SettingsFile settings = new SettingsEditor(file).Parse();
        SettingsBlock block = settings.Blocks[oldName];
        _names = settings.Blocks.Keys.ToArray();

        RecordNameFinder[] scripts = novel.Files
            .Where(other => other.IsScript)
            .Select(script => new RecordNameFinder(script, oldName, novel.PluginCatalog, content.Path))
            .ToArray();
        AddUses(new[] { new NameUses(file, new[] { file.Document.GetLineByNumber(block.Line).Offset + block.NameColumn }, "1 block") });
        AddUses(PluginNameFinder.FindInContent(novel, value => value.RecordFile == content.Path, oldName));
        AddUses(scripts.Select(script => script.GetUses()));
        PluginUses = FindPluginUses(scripts, novel.FindPluginsWith(text => text == oldName));
    }

    public override string FindProblem(string name) => FindProblem(_names, name);

    public static string FindProblem(IEnumerable<string> names, string name)
    {
        if (!SettingsBlock.IsVariableName(name))
            return "The name can only have letters, digits and _, and starts with a letter.";

        return names.Contains(name) ? $"'{name}' already exists." : null;
    }
}
