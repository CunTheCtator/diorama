using System;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class OnKeyAttribute : Attribute
{
    public Keys Key { get; }

    public OnKeyAttribute(Keys key)
    {
        Key = key;
    }
}
