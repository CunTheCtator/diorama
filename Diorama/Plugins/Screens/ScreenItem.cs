using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public abstract class ScreenItem
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Opacity { get; set; } = 1f;
    public bool IsVisible { get; set; } = true;

    internal Action Click { get; init; }

    internal virtual bool Contains(Point position) => false;

    internal virtual void Update(PlayerInput input)
    {
    }

    internal abstract void Draw(SpriteBatch spriteBatch, bool isHovered);

    internal virtual void Dispose()
    {
    }
}
