using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method)]
public sealed class QuickBarButtonAttribute : PluginButtonAttribute
{
    public QuickBarButtonAttribute(string text) : base(text)
    {
    }
}
