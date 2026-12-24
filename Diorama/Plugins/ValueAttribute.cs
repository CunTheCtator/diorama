using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Property)]
public sealed class ValueAttribute : Attribute
{
    public string Name { get; }

    public ValueAttribute(string name)
    {
        Name = name;
    }
}
