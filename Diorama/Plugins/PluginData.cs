using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Diorama;

internal sealed class PluginData
{
    private readonly Dictionary<Type, DataTable> _tables = new();

    public INovelContent Novel { get; }
    public bool RunsPlugins { get; }

    public PluginData(INovelContent novel, bool runsPlugins = true)
    {
        Novel = novel;
        RunsPlugins = runsPlugins;
    }

    public void Add(PluginInfo plugin)
    {
        foreach (DataTable table in DataTable.FindAll(plugin, this))
        {
            if (_tables.TryGetValue(table.RecordType, out DataTable other))
                plugin.Report(table.CreateError($"'{other.Path}' already has records of the type {table.RecordType.Name}"));
            else
                _tables.Add(table.RecordType, table);
        }
    }

    public IEnumerable<PluginContentFile> DescribeFiles() => _tables.Values.Where(table => !table.IsBroken).Select(table => table.Describe());

    public string GetPath(Type type) => _tables[type].Path;

    public IReadOnlyList<string> GetNames(Type type) => _tables[type].GetNames();

    public void Check()
    {
        foreach (DataTable table in _tables.Values)
            table.Check();
    }

    public IReadOnlyList<GameFileException> Load(bool checksFiles)
    {
        foreach (DataTable table in _tables.Values)
            table.Forget(checksFiles);

        return _tables.Values.SelectMany(table => table.Fill()).ToArray();
    }

    public void Clear() => _tables.Clear();

    public bool IsRecord(Type type) => _tables.ContainsKey(type);

    public object Find(Type type, string name) => _tables[type].Find(name);

    public string DescribeMissing(Type type, string name) => $"There is no '{name}' in '{_tables[type].Path}'.";

    public string GetId(object record) => _tables[record.GetType()].GetId(record);

    public bool IsScriptValue(Type type)
    {
        return type == typeof(string) || type == typeof(bool) || type == typeof(int) || type == typeof(float) || type == typeof(double)
            || type == typeof(CharacterProfile) || type.IsEnum || IsRecord(type);
    }

    public object ToScriptValue(object value, string name) => value switch
    {
        null => "",
        string or bool => value,
        int or float or double => ScriptValue.CheckNumber(Convert.ToDouble(value, CultureInfo.InvariantCulture), name),
        CharacterProfile character => character.Id,
        Enum => ScriptValue.ToScriptName(value.ToString()),
        _ => GetId(value)
    };
}
