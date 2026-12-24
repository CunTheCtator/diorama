using System.Collections.Generic;

namespace Diorama;

public sealed class AliasTable
{
    private const string FileName = "assets.cdio";

    private readonly Dictionary<string, string> _globalPaths = new();
    private readonly Dictionary<string, string> _localPaths = new();

    public IReadOnlyDictionary<string, string> Local => _localPaths;

    public void AddGlobal(string name, string path) => _globalPaths[name] = path;

    public AliasTable CopyGlobal()
    {
        var copy = new AliasTable();

        foreach ((string name, string path) in _globalPaths)
            copy.AddGlobal(name, path);

        return copy;
    }

    public void LoadGlobal(GameFiles files)
    {
        _globalPaths.Clear();

        if (files.ReadLines(FileName) is not string[] lines)
            return;

        SettingsFile file = SettingsFile.Parse(lines, FileName);
        file.CheckBlocks();

        foreach ((string name, SettingsEntry entry) in file.Root.Entries)
            AddGlobal(name, entry.Value);
    }

    public void AddLocal(string name, string path) => _localPaths[name] = path;

    public void ReplaceLocal(IReadOnlyDictionary<string, string> paths)
    {
        _localPaths.Clear();

        foreach ((string name, string path) in paths)
            _localPaths[name] = path;
    }

    public void ClearLocal() => _localPaths.Clear();

    public string Resolve(string name, string conventionalPath)
    {
        return _localPaths.GetValueOrDefault(name)
            ?? _globalPaths.GetValueOrDefault(name)
            ?? conventionalPath;
    }
}
