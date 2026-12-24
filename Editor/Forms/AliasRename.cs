using System;
using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public sealed class AliasRename : NameChange
{
    private readonly AliasNames _names;
    private readonly AliasNameFinder[] _scripts;

    public override string Note => "Labels that have their own @alias with this name keep it.";

    public AliasRename(NovelFolder novel, string oldName) : base(novel, oldName)
    {
        _names = new AliasNames(novel);
        _scripts = novel.Files.Where(file => file.IsScript).Select(file => new AliasNameFinder(file, oldName)).ToArray();
        AddUses(novel.Files.Where(file => file.Name == NovelFolder.AliasesFileName).Select(file => Find(file, "alias", FindKeys(file, null))));
        AddUses(_scripts.Select(script => script.GetUses()));
        AddUses(novel.Files.Where(file => file.Name == NovelFolder.ConfigFileName).Select(file => Find(file, "setting", FindValues(file, IsConfigName))));
        AddUses(novel.Files.Where(file => file.Name == InterfaceLook.FileName).Select(file => Find(file, "setting", FindValues(file, (_, key) => key == "image"))));
        AddUses(novel.Files.Where(file => file.Name == GalleryConfig.FileName).Select(file => Find(file, "image", FindKeys(file, "images", "hidden"))));
        PluginUses = FindPluginUses(_scripts, novel.FindPluginsWith(text => text == oldName));
    }

    public override string FindProblem(string name)
    {
        if (_names.FindProblem(name) is string problem)
            return problem;

        return _scripts.Select(script => script.FindLabelWithLocal(name)).FirstOrDefault(label => label is not null) is string label
            ? $"The label '{label}' has its own @alias '{name}', so it would show the wrong file."
            : null;
    }

    public override string FindWarning(string name) => _names.FindWarning(name);

    private static bool IsConfigName(string block, string key)
    {
        return block is null ? key == "icon" : block == "titleScreen" && key is "background" or "logo" or "music";
    }

    private static NameUses Find(NovelFile file, string unit, IEnumerable<int> offsets)
    {
        int[] found = offsets.ToArray();
        return new NameUses(file, found, Counter.Describe(found.Length, unit));
    }

    private IEnumerable<int> FindKeys(NovelFile file, params string[] blocks)
    {
        SettingsFile settings = new SettingsEditor(file).Parse();
        IEnumerable<SettingsBlock> searched = blocks is null ? new[] { settings.Root } : blocks.Select(settings.GetBlock);

        return searched
            .SelectMany(block => block.Entries)
            .Where(entry => entry.Key == OldName)
            .Select(entry => file.Document.GetLineByNumber(entry.Value.Line).Offset + entry.Value.KeyColumn);
    }

    private IEnumerable<int> FindValues(NovelFile file, Func<string, string, bool> isSearched)
    {
        SettingsFile settings = new SettingsEditor(file).Parse();

        return settings.Blocks.Select(block => (block.Key, block.Value)).Prepend((null, settings.Root))
            .SelectMany(block => block.Item2.Entries.Where(entry => isSearched(block.Item1, entry.Key)))
            .Where(entry => entry.Value.Value == OldName)
            .Select(entry => file.Document.GetLineByNumber(entry.Value.Line).Offset + entry.Value.ValueColumn + (entry.Value.IsQuoted ? 1 : 0));
    }
}
