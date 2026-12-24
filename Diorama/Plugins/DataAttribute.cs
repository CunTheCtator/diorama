using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Field)]
public sealed class DataAttribute : Attribute
{
    public string Name { get; }

    public DataAttribute(string name)
    {
        Name = name;
    }
}
