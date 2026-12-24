using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Field)]
public sealed class SettingAttribute : Attribute
{
    public string Label { get; }

    public SettingAttribute(string label)
    {
        Label = label;
    }
}
