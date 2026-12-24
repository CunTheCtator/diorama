using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Class)]
public sealed class PluginIdAttribute : Attribute
{
    public string Id { get; }

    public PluginIdAttribute(string id)
    {
        Id = id;
    }
}
