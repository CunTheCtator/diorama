using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public sealed class CharacterRename : NameChange
{
    private const string SavesNote = "Players keep their saves and read lines.";

    private readonly IReadOnlyDictionary<string, CharacterProfile> _characters;
    private readonly bool _hasVariable;

    public override string Folder => Directory.Exists(CharacterNames.GetFolder(Novel, OldName)) ? $"images/characters/{OldName}" : null;
    public override string Note => _hasVariable ? $"The variable ${OldName} stays as it is. {SavesNote}" : SavesNote;

    public CharacterRename(NovelFolder novel, string oldName) : base(novel, oldName)
    {
        NovelFile charactersFile = novel.CharactersFile;
        SettingsFile settings = new SettingsEditor(charactersFile).Parse();
        SettingsBlock block = settings.Blocks[oldName];
        _characters = CharacterProfile.AllFrom(settings);

        CharacterNameFinder[] scripts = novel.Files.Where(file => file.IsScript).Select(file => new CharacterNameFinder(file, oldName, novel.PluginCatalog)).ToArray();
        AddUses(new[] { new NameUses(charactersFile, new[] { charactersFile.Document.GetLineByNumber(block.Line).Offset + block.NameColumn }, "1 block") });
        AddUses(scripts.Select(script => script.GetUses()));
        AddUses(novel.Files.Where(file => !file.IsScript && !file.IsPlugin && file != charactersFile).Select(FindInSettings));
        AddUses(PluginNameFinder.FindInContent(novel, value => value.IsCharacter, oldName));
        _hasVariable = scripts.Any(script => script.HasVariable);
        PluginUses = FindPluginUses(scripts, novel.FindPluginsWith(text => text == oldName || text.Contains($"characters/{oldName}/")));
    }

    public override string FindProblem(string name)
    {
        return CharacterNames.FindProblem(_characters.Values, name, OldName) ?? CharacterNames.FindFolderProblem(Novel, OldName, name);
    }

    public override void Apply(string name)
    {
        if (Folder is not null)
            RenameFolder(CharacterNames.GetFolder(Novel, OldName), CharacterNames.GetFolder(Novel, name));

        base.Apply(name);
    }

    protected override void FinishFile(NovelFile file, string name)
    {
        if (file == Novel.CharactersFile)
            KeepOldName(name);
    }

    private void KeepOldName(string name)
    {
        IEnumerable<string> oldNames = _characters[OldName].OldNames.Append(OldName).Distinct();
        new SettingsEditor(Novel.CharactersFile).Set(name, CharacterProfile.OldNamesKey, string.Join(' ', oldNames));
    }

    private NameUses FindInSettings(NovelFile file)
    {
        Regex folder = CharacterNameFinder.CreateFolderPattern(OldName);
        SettingsFile settings = new SettingsEditor(file).Parse();
        var offsets = new List<int>();

        foreach (SettingsEntry entry in settings.Blocks.Values.Prepend(settings.Root).SelectMany(block => block.Entries.Values))
        {
            DocumentLine line = file.Document.GetLineByNumber(entry.Line);

            foreach ((int column, int length) in new[] { (entry.KeyColumn, entry.KeyLength), (entry.ValueColumn, entry.ValueLength) })
            {
                if (folder.Match(file.Document.GetText(line.Offset + column, length)) is { Success: true } match)
                    offsets.Add(line.Offset + column + match.Groups[1].Index);
            }
        }

        return new NameUses(file, offsets, Counter.Describe(offsets.Count, "path"));
    }

    private static void RenameFolder(string oldPath, string newPath)
    {
        string temporaryPath = oldPath + ".renaming";
        Directory.Move(oldPath, temporaryPath);

        try
        {
            Directory.Move(temporaryPath, newPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Directory.Move(temporaryPath, oldPath);
            throw;
        }
    }
}
