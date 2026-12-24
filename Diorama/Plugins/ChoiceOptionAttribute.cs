using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ChoiceOptionAttribute : Attribute
{
    public string Name { get; }

    public ChoiceOptionAttribute(string name)
    {
        Name = name;
    }
}
