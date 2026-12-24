using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Diorama;

internal sealed class PluginInfo
{
    private readonly List<GameFileException> _problems = new();
    private readonly IReadOnlyDictionary<string, string> _startingValues;
    private readonly Func<MethodInfo, bool> _isAsync;

    public Type Type { get; }
    public string Id { get; }
    public Plugin Instance { get; }
    public IReadOnlyList<GameFileException> Problems => _problems;

    public PluginInfo(Plugin plugin)
    {
        Instance = plugin;
        Type = plugin.GetType();
        Id = plugin.Id;
    }

    public PluginInfo(PluginOutline outline)
    {
        Type = outline.Type;
        Id = outline.Id;
        _startingValues = outline.StartingValues;
        _isAsync = outline.IsAsync;
    }

    public void Report(GameFileException problem)
    {
        if (Instance is not null)
            throw problem;

        _problems.Add(problem);
    }

    public bool IsAsync(MethodInfo method)
    {
        return method.GetCustomAttribute<AsyncStateMachineAttribute>() is not null || _isAsync?.Invoke(method) == true;
    }

    public string GetStartingText(FieldInfo field) => _startingValues?.GetValueOrDefault(field.Name);
}
