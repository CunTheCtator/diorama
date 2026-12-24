using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record TextLook
{
    public static readonly TextLook Normal = new();

    public bool IsBold { get; init; }
    public bool IsItalic { get; init; }
    public Color? Color { get; init; }
    public float Size { get; init; } = 1f;
    public float Speed { get; init; } = 1f;

    internal IReadOnlyList<LetterEffect> Effects { get; init; } = Array.Empty<LetterEffect>();
}
