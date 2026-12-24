using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama.ReleaseBuilder;

public sealed class PluginCode
{
    public static readonly PluginCode Unread = new();

    private readonly PluginPlaces _places;

    public IReadOnlyList<string> Problems { get; private init; } = Array.Empty<string>();
    public IReadOnlyList<PluginOutline> Plugins { get; } = Array.Empty<PluginOutline>();
    public IReadOnlyList<Type> Screens { get; } = Array.Empty<Type>();
    public IReadOnlySet<string> FreeFiles { get; } = new HashSet<string>();
    public bool IsRead => _places is not null;
    public bool IsCurrent { get; private init; } = true;

    private PluginCode()
    {
    }

    internal PluginCode(
        IReadOnlyList<PluginOutline> plugins,
        IReadOnlyList<Type> screens,
        IReadOnlySet<string> freeFiles,
        IReadOnlyList<string> problems,
        PluginPlaces places
    )
    {
        Plugins = plugins;
        Screens = screens;
        FreeFiles = freeFiles;
        Problems = problems;
        _places = places;
    }

    private PluginCode(PluginCode code) : this(code.Plugins, code.Screens, code.FreeFiles, code.Problems, code._places)
    {
    }

    internal static PluginCode Failed(params string[] problems) => new() { Problems = problems };

    public PluginCode Or(PluginCode previous)
    {
        return IsRead || !previous.IsRead ? this : new PluginCode(previous) { Problems = Problems, IsCurrent = false };
    }

    public string FindFile(Type plugin) => _places?.Find(plugin)?.FileName;

    public string Describe(PluginUseException problem)
    {
        return _places?.Find(problem.Member) is ScriptPlace place ? $"{place.FileName}, line {place.Line}: {problem.Message}" : problem.Message;
    }
}
