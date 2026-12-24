using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginOrder
{
    private readonly Dictionary<string, PluginInfo> _plugins;
    private readonly bool _hasAllPlugins;
    private readonly List<PluginInfo> _sorted = new();
    private readonly List<PluginInfo> _waiting = new();

    private PluginOrder(IEnumerable<PluginInfo> plugins, bool hasAllPlugins)
    {
        _plugins = plugins.ToDictionary(plugin => plugin.Id);
        _hasAllPlugins = hasAllPlugins;
    }

    public static IReadOnlyList<PluginInfo> Sort(IReadOnlyList<PluginInfo> plugins, bool hasAllPlugins = true)
    {
        var order = new PluginOrder(plugins, hasAllPlugins);

        foreach (PluginInfo plugin in plugins)
            order.Add(plugin);

        return order._sorted;
    }

    public static IEnumerable<string> GetNeeds(Type plugin)
    {
        return plugin.GetCustomAttribute<NeedsAttribute>()?.PluginIds ?? Enumerable.Empty<string>();
    }

    public static string DescribeRepeated(string id) => $"There are two plugins with the ID '{id}'.";

    private void Add(PluginInfo plugin)
    {
        if (_sorted.Contains(plugin))
            return;

        if (_waiting.Contains(plugin))
        {
            IEnumerable<string> circle = _waiting.SkipWhile(other => other != plugin).Append(plugin).Select(other => $"'{other.Id}'");
            throw new PluginUseException(plugin.Type, $"These plugins need each other in a circle: {string.Join(", ", circle)}.");
        }

        _waiting.Add(plugin);

        foreach (string id in GetNeeds(plugin.Type))
        {
            if (_plugins.TryGetValue(id, out PluginInfo needed))
                Add(needed);
            else if (_hasAllPlugins)
                throw new PluginUseException(plugin.Type, $"The plugin '{plugin.Id}' needs the plugin '{id}', which this novel doesn't have.");
        }

        _waiting.Remove(plugin);
        _sorted.Add(plugin);
    }
}
