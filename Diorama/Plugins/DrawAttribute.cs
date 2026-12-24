using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class DrawAttribute : Attribute
{
    public Layer Layer { get; }

    public DrawAttribute(Layer layer)
    {
        Layer = layer;
    }
}
