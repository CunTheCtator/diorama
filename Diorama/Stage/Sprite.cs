using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public class Sprite
{
    private readonly Tween _opacity = new(1f);

    public Texture2D Texture { get; protected set; }

    public float Opacity => _opacity.Value;
    public bool IsFading => _opacity.IsActive;
    public bool IsShown => _opacity.Target > 0f;

    public Sprite(Texture2D texture)
    {
        Texture = texture;
    }

    public void Show(float seconds = 0f) => _opacity.Start(1f, seconds);

    public void Hide(float seconds = 0f) => _opacity.Start(0f, seconds);

    public virtual void Update(float deltaSeconds) => _opacity.Update(deltaSeconds);

    public void Draw(SpriteBatch spriteBatch, Rectangle area)
    {
        if (Opacity > 0f)
            DrawTexture(spriteBatch, area, new Color(1f, 1f, 1f, Opacity));
    }

    protected virtual void DrawTexture(SpriteBatch spriteBatch, Rectangle area, Color tint)
    {
        spriteBatch.Draw(Texture, area, tint);
    }
}
