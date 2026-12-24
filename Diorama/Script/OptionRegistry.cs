using System.Collections.Generic;

namespace Diorama;

public sealed class OptionRegistry
{
    private readonly Dictionary<string, PluginOption> _options = new();
    private readonly HashSet<string> _unknownOptions = new();

    public void RegisterUnknown(string name) => _unknownOptions.Add(name);

    internal bool TryRegister(PluginOption option) => _options.TryAdd(option.Name, option);

    internal void Clear() => _options.Clear();

    internal void Run(object target, string name, IReadOnlyList<string> values) => Find(name).Run(target, values);

    internal void Check(string name, IReadOnlyList<string> values, bool checksFiles)
    {
        if (_options.ContainsKey(name) || !_unknownOptions.Contains(name))
            Find(name).Check(values, checksFiles);
    }

    private PluginOption Find(string name)
    {
        return _options.GetValueOrDefault(name) ?? throw new CommandException($"Unknown option '#{name}'.");
    }
}
