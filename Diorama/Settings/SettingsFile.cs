using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Diorama;

public sealed class SettingsFile
{
    private static readonly Regex EmptyLine = new(@"^\s*(//.*)?$");
    private static readonly Regex BlockStart = new(@"^\s*([^\s""{}]+)\s*\{\s*(//.*)?$");
    private static readonly Regex BlockEnd = new(@"^\s*\}\s*(//.*)?$");
    private static readonly Regex Setting = new(@"^\s*(?:""([^""]+)""|([^\s""{}]+))\s+(""([^""]*)""|([^\s""{}]+))\s*(//.*)?$");

    private readonly string _fileName;
    private readonly Dictionary<string, SettingsBlock> _blocks = new();

    public SettingsBlock Root { get; }
    public IReadOnlyDictionary<string, SettingsBlock> Blocks => _blocks;

    private SettingsFile(string fileName)
    {
        _fileName = fileName;
        Root = new SettingsBlock(fileName, fileName, 1);
    }

    public static SettingsFile Load(GameFiles files, string fileName)
    {
        return Parse(
            files.ReadLines(fileName) ?? throw new GameFileException($"The game folder has no '{fileName}'."),
            fileName
        );
    }

    public SettingsBlock GetBlock(string name)
    {
        return _blocks.GetValueOrDefault(name) ?? new SettingsBlock(_fileName, $"'{name}'", 1);
    }

    public void CheckBlocks(params string[] allowedBlocks)
    {
        foreach ((string name, SettingsBlock block) in _blocks)
        {
            if (!allowedBlocks.Contains(name))
                throw new ScriptException(_fileName, block.Line, $"'{name}' can't have a block here.");
        }
    }

    public static SettingsFile Parse(IReadOnlyList<string> lines, string fileName)
    {
        var file = new SettingsFile(fileName);
        SettingsBlock block = null;
        string blockName = null;
        int blockLine = 0;

        for (int index = 0; index < lines.Count; index++)
        {
            string text = lines[index];
            int line = index + 1;

            if (EmptyLine.IsMatch(text))
                continue;

            if (block is null && BlockStart.Match(text) is { Success: true } start)
            {
                blockName = start.Groups[1].Value;
                blockLine = line;
                block = new SettingsBlock(fileName, $"'{blockName}'", line) { NameColumn = start.Groups[1].Index };

                if (!file._blocks.TryAdd(blockName, block))
                    throw new ScriptException(fileName, line, $"'{blockName}' is defined twice.");
            }
            else if (block is not null && BlockEnd.IsMatch(text))
            {
                block.EndLine = line;
                block = null;
            }
            else if (Setting.Match(text) is { Success: true } setting)
            {
                Group key = setting.Groups[1].Success ? setting.Groups[1] : setting.Groups[2];
                Group value = setting.Groups[4].Success ? setting.Groups[4] : setting.Groups[5];
                (block ?? file.Root).Add(key.Value, new SettingsEntry(value.Value, line, setting.Groups[4].Success)
                {
                    KeyColumn = key.Index,
                    KeyLength = key.Length,
                    ValueColumn = setting.Groups[3].Index,
                    ValueLength = setting.Groups[3].Length
                });
            }
            else
            {
                throw new ScriptException(fileName, line, $"Can't read '{text.Trim()}'.");
            }
        }

        if (block is not null)
            throw new ScriptException(fileName, blockLine, $"'{blockName}' is missing its closing '}}'.");

        return file;
    }
}
