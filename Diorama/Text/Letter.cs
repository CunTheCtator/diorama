using Microsoft.Xna.Framework;

namespace Diorama;

public sealed class Letter
{
    public int Index { get; internal set; }
    public string Character { get; }
    public Vector2 Offset { get; set; }
    public Color Color { get; set; }
    public float Opacity { get; set; } = 1f;
    public float Scale { get; set; } = 1f;

    internal Letter(string character, Color color)
    {
        Character = character;
        Color = color;
    }
}
