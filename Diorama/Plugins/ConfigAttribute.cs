using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Field)]
public sealed class ConfigAttribute : Attribute
{
    public string Name { get; }

    public ConfigAttribute(string name)
    {
        Name = name;
    }
}
