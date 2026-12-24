using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method)]
public sealed class PauseMenuButtonAttribute : PluginButtonAttribute
{
    public PauseMenuButtonAttribute(string text) : base(text)
    {
    }
}
