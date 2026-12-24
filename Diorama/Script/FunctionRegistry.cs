using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class FunctionRegistry
{
    private readonly Dictionary<string, PluginFunction> _functions = new();
    private readonly Dictionary<string, Func<object>> _values = new();
    private readonly HashSet<string> _unknownFunctions = new();

    public void RegisterUnknown(string name) => _unknownFunctions.Add(name);

    public bool HasValue(string name) => _values.ContainsKey(name);

    internal bool TryRegister(PluginFunction function)
    {
        return !MathFunctions.Exists(function.Name) && _functions.TryAdd(function.Name, function);
    }

    internal bool TryRegister(string name, Func<object> getValue) => _values.TryAdd(name, getValue);

    internal void Clear()
    {
        _functions.Clear();
        _values.Clear();
    }

    internal bool TryGetValue(string name, out object value)
    {
        bool exists = _values.TryGetValue(name, out Func<object> getValue);
        value = getValue?.Invoke();
        return exists;
    }

    internal object Call(PluginFunctionExpression call, VariableStore variables)
    {
        return _functions.TryGetValue(call.Name, out PluginFunction function)
            ? function.Call(call.Arguments, variables)
            : throw new CommandException(DescribeUnknown(call.Name));
    }

    internal IEnumerable<string> FindProblems(PluginFunctionExpression call, Func<string, bool> isKnownVariable)
    {
        if (_functions.TryGetValue(call.Name, out PluginFunction function))
            return function.FindProblems(call.Arguments, isKnownVariable);

        return _unknownFunctions.Contains(call.Name) ? Enumerable.Empty<string>() : new[] { DescribeUnknown(call.Name) };
    }

    private static string DescribeUnknown(string name) => $"Unknown function '{name}'.";
}
