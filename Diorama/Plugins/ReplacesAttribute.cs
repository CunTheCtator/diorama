using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ReplacesAttribute : Attribute
{
    public BuiltInScreen Screen { get; }

    public ReplacesAttribute(BuiltInScreen screen)
    {
        Screen = screen;
    }
}
