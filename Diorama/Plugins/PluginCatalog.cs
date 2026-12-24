using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class PluginCatalog
{
    public static readonly PluginCatalog Empty = new();

    private readonly List<GameFileException> _problems = new();
    private readonly Dictionary<string, PluginUsage> _commands = new();
    private readonly Dictionary<string, PluginUsage> _functions = new();
    private readonly Dictionary<string, PluginUsage> _choiceOptions = new();
    private readonly Dictionary<string, PluginUsage> _menuOptions = new();
    private readonly Dictionary<string, PluginUsage> _textTags = new();
    private readonly HashSet<string> _values = new();
    private readonly List<PluginContentFile> _files = new();

    public IReadOnlyList<GameFileException> Problems => _problems;
    public IReadOnlyDictionary<string, PluginUsage> Commands => _commands;
    public IReadOnlyDictionary<string, PluginUsage> Functions => _functions;
    public IReadOnlyDictionary<string, PluginUsage> ChoiceOptions => _choiceOptions;
    public IReadOnlyDictionary<string, PluginUsage> MenuOptions => _menuOptions;
    public IReadOnlyDictionary<string, PluginUsage> TextTags => _textTags;
    public IReadOnlySet<string> Values => _values;
    public IReadOnlyList<PluginContentFile> Files => _files;

    private PluginCatalog()
    {
    }

    public static PluginCatalog Read(
        IReadOnlyList<PluginOutline> plugins, IReadOnlyList<Type> screens, CommandRegistry commands, INovelContent novel, bool hasAllPlugins)
    {
        var catalog = new PluginCatalog();
        PluginInfo[] infos = plugins.Select(plugin => new PluginInfo(plugin)).ToArray();
        catalog.CheckOrder(infos, hasAllPlugins);

        var data = new PluginData(novel, runsPlugins: false);

        foreach (PluginInfo plugin in infos)
            catalog.Try(plugin, () => data.Add(plugin));

        data.Check();
        var allParts = new List<PluginParts>();

        foreach (PluginInfo plugin in infos)
        {
            catalog.Try(plugin, () =>
            {
                var parts = new PluginParts(null, plugin, data);
                allParts.Add(parts);
                parts.Register(null, commands, null, data);
                parts.FindFields(new PluginValueFormat(null, data));
            });
        }

        PluginEvents.CheckKeys(allParts);
        catalog._problems.AddRange(data.Load(checksFiles: true));

        foreach (PluginParts parts in allParts)
            catalog.Add(parts, commands, novel);

        catalog._files.AddRange(data.DescribeFiles());
        catalog._problems.InsertRange(0, PluginReplacements.Find(screens, infos.Select(plugin => plugin.Type).ToArray(), hasAllPlugins).Problems);
        catalog._problems.InsertRange(0, infos.SelectMany(plugin => plugin.Problems));
        return catalog;
    }

    private void Add(PluginParts parts, CommandRegistry commands, INovelContent novel)
    {
        _problems.AddRange(parts.Config.Load(novel.Files, checksFiles: true));

        if (parts.Config.Describe() is PluginContentFile file)
            _files.Add(file);

        foreach (PluginCommand command in parts.Commands)
            _commands.TryAdd(command.Name, command.Usage);

        foreach (PluginFunction function in parts.Functions)
            _functions.TryAdd(function.Name, function.Usage);

        foreach (PluginOption option in parts.ChoiceOptions)
            _choiceOptions.TryAdd(option.Name, option.Usage);

        foreach (PluginOption option in parts.MenuOptions)
            _menuOptions.TryAdd(option.Name, option.Usage);

        foreach (PluginTextTag tag in parts.TextTags)
            _textTags.TryAdd(tag.Name, tag.Usage);

        _values.UnionWith(parts.ValueNames);

        foreach (string name in parts.ValueNames.Where(name => novel.Config?.Globals.ContainsKey(name) == true))
            _problems.Add(new GameFileException(DescribeTakenName(name)));
    }

    internal static string DescribeTakenName(string name) => $"The variable '{name}' has the same name as a value that comes from a plugin.";

    private void CheckOrder(IReadOnlyList<PluginInfo> plugins, bool hasAllPlugins)
    {
        PluginInfo[] repeated = plugins.GroupBy(plugin => plugin.Id).SelectMany(group => group.Skip(1)).ToArray();

        foreach (PluginInfo plugin in repeated)
            plugin.Report(new PluginUseException(plugin.Type, PluginOrder.DescribeRepeated(plugin.Id)));

        try
        {
            PluginOrder.Sort(plugins.Except(repeated).ToArray(), hasAllPlugins);
        }
        catch (GameFileException exception)
        {
            _problems.Add(exception);
        }
    }

    private void Try(PluginInfo plugin, Action read)
    {
        try
        {
            read();
        }
        catch (Exception exception) when (exception is TypeLoadException or IOException or BadImageFormatException or MissingMemberException)
        {
            _problems.Add(new PluginUseException(plugin.Type, $"The plugin '{plugin.Id}' can't be read: {exception.Message}"));
        }
    }
}
