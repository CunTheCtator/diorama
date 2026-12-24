using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public sealed class EndingRename : NameChange
{
    private readonly IReadOnlyCollection<string> _names;

    public override string Note => "Players who have already unlocked this ending need to reach it again.";

    public EndingRename(NovelFolder novel, string oldName) : base(novel, oldName)
    {
        NovelFile gallery = novel.OpenGallery();
        SettingsBlock block = new SettingsEditor(gallery).Parse().Blocks["endings"];
        SettingsEntry entry = block.Entries[oldName];
        EndingNameFinder[] scripts = novel.Files.Where(file => file.IsScript).Select(file => new EndingNameFinder(file, oldName)).ToArray();

        _names = block.Entries.Keys.ToArray();
        AddUses(new[] { new NameUses(gallery, new[] { gallery.Document.GetLineByNumber(entry.Line).Offset + entry.KeyColumn }, "1 ending") });
        AddUses(scripts.Select(script => script.GetUses()));
        PluginUses = FindPluginUses(scripts, novel.FindPluginsWith(text => text == oldName));
    }

    public override string FindProblem(string name) => FindProblem(_names, name);

    public static string FindProblem(IEnumerable<string> names, string name)
    {
        if (!Dialogs.IsName(name) || !name.Any(char.IsLetter))
            return "The name can only have letters, digits and _, and needs a letter.";

        return names.Contains(name) ? $"The ending '{name}' already exists." : null;
    }
}
