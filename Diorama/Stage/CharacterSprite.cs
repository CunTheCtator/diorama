using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class CharacterSprite : Sprite
{
    private const float FaceHeight = 0.86f;

    private readonly Tween _x;
    private readonly Tween _y = new(0f);
    private readonly Tween _size = new(1f);

    public string Name { get; }
    public float Scale { get; }
    public StagePosition Position => StagePositions.FindNearest(X);
    public float X => _x.Target;
    public float Y => _y.Target;
    public float Size => _size.Target;
    public Bob Bob { get; set; }
    public Expression Expression { get; private set; }

    public CharacterSprite(string name, StagePosition position, float scale, Expression expression)
        : this(name, StagePositions.GetX(position), scale, expression)
    {
    }

    public CharacterSprite(string name, float x, float scale, Expression expression)
        : base(expression.Texture)
    {
        _x = new Tween(x);
        Name = name;
        Scale = scale;
        Expression = expression;
    }

    public void SetExpression(Expression expression)
    {
        Expression = expression;
        Texture = expression.Texture;
    }

    public void Move(float x, float y, float size, float seconds = 0f, Easing easing = Easing.Smooth)
    {
        _x.Start(x, seconds, easing);
        _y.Start(y, seconds, easing);
        _size.Start(size, seconds, easing);
    }

    public Vector2 GetFacePosition(Point stageSize)
    {
        return new Vector2(stageSize.X * X, stageSize.Y * (1f - Y) - Texture.Height * Scale * Size * FaceHeight);
    }

    public override void Update(float deltaSeconds)
    {
        base.Update(deltaSeconds);
        _x.Update(deltaSeconds);
        _y.Update(deltaSeconds);
        _size.Update(deltaSeconds);
        Bob?.Update(deltaSeconds);

        if (Bob is { IsFinished: true })
            Bob = null;
    }

    protected override void DrawTexture(SpriteBatch spriteBatch, Rectangle area, Color tint)
    {
        float height = _y.Value + (Bob?.Offset ?? 0f);
        var bottomCenter = new Vector2(area.X + area.Width * _x.Value, area.Y + area.Height * (1f - height));
        var origin = new Vector2(Texture.Width / 2f, Texture.Height);

        spriteBatch.Draw(
            Texture,
            bottomCenter,
            null,
            tint,
            0f,
            origin,
            Scale * _size.Value,
            SpriteEffects.None,
            0f
        );
    }
}
