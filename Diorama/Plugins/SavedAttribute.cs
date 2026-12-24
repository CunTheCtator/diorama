using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Field)]
public sealed class SavedAttribute : Attribute
{
    public string Name { get; }

    public SavedAttribute(string name)
    {
        Name = name;
    }
}
