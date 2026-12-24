using System;
using System.Collections.Generic;

namespace Diorama;

public sealed class VariableStore
{
    private readonly Dictionary<string, object> _values = new();
    private readonly Dictionary<string, object> _globals = new();

    public event Action GlobalsChanged;

    internal FunctionRegistry Functions { get; init; } = new();

    public IReadOnlyDictionary<string, object> All => _values;
    public IReadOnlyDictionary<string, object> Globals => _globals;

    public void Set(string name, double value) => Set(name, (object)value);

    public void Set(string name, bool value) => Set(name, (object)value);

    public void Set(string name, string value) => Set(name, (object)value);

    public object Get(string name)
    {
        return Functions.TryGetValue(name, out object value) || _globals.TryGetValue(name, out value) || _values.TryGetValue(name, out value)
            ? value
            : throw new CommandException($"The variable '{name}' hasn't been set yet.");
    }

    internal bool Has(string name) => Functions.HasValue(name) || _globals.ContainsKey(name) || _values.ContainsKey(name);

    internal static string DescribeReadOnly(string name) => $"'{name}' comes from a plugin, so scripts can't change it.";

    internal void DeclareGlobal(string name, object value) => _globals[name] = value;

    internal void ClearGlobals() => _globals.Clear();

    internal void RestoreGlobals(IReadOnlyDictionary<string, object> values)
    {
        foreach ((string name, object value) in values)
        {
            if (_globals.ContainsKey(name))
                Set(name, value);
        }
    }

    internal void Clear() => _values.Clear();

    internal void Replace(IReadOnlyDictionary<string, object> values)
    {
        _values.Clear();

        foreach ((string name, object value) in values)
            _values[name] = value;
    }

    internal void Set(string name, object value)
    {
        if (Functions.HasValue(name))
            throw new CommandException(DescribeReadOnly(name));

        if (!_globals.TryGetValue(name, out object current))
        {
            _values[name] = value;
        }
        else if (!current.Equals(value))
        {
            _globals[name] = value;
            GlobalsChanged?.Invoke();
        }
    }
}
