using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Class)]
public sealed class NeedsAttribute : Attribute
{
    public string[] PluginIds { get; }

    public NeedsAttribute(params string[] pluginIds)
    {
        PluginIds = pluginIds;
    }
}
