using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method)]
public sealed class MenuOptionAttribute : Attribute
{
    public string Name { get; }

    public MenuOptionAttribute(string name)
    {
        Name = name;
    }
}
