using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TitleButtonAttribute : PluginButtonAttribute
{
    public TitleButtonAttribute(string text) : base(text)
    {
    }
}
