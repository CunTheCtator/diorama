using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TextTagAttribute : Attribute
{
    public string Name { get; }

    public TextTagAttribute(string name)
    {
        Name = name;
    }
}
