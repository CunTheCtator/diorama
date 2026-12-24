using System;

namespace Diorama;

public abstract class PluginButtonAttribute : Attribute
{
    public string Text { get; }
    public string ShowWhen { get; init; }

    protected PluginButtonAttribute(string text)
    {
        Text = text;
    }
}
