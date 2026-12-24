using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Field)]
public sealed class GlobalAttribute : Attribute
{
    public string Name { get; }

    public GlobalAttribute(string name)
    {
        Name = name;
    }
}
