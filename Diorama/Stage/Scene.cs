using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Scene
{
    private const float WideBackground = 1.05f;
    private const float TallBackground = 1.2f;

    private readonly List<CharacterSprite> _characters = new();

    public Sprite Background { get; }
    public Camera Camera { get; } = new();
    public IReadOnlyList<CharacterSprite> Characters => _characters;

    public Scene(Sprite background = null)
    {
        Background = background;
    }

    public void Add(CharacterSprite character)
    {
        if (!_characters.Contains(character))
            _characters.Add(character);
    }

    public void Remove(CharacterSprite character) => _characters.Remove(character);

    public void Update(float deltaSeconds)
    {
        Camera.Update(deltaSeconds);
        Background?.Update(deltaSeconds);

        foreach (CharacterSprite character in _characters)
            character.Update(deltaSeconds);

        _characters.RemoveAll(character => !character.IsShown && !character.IsFading);
    }

    public Rectangle GetWorld(Point stageSize)
    {
        if (Background is null)
            return new Rectangle(Point.Zero, stageSize);

        float stageRatio = stageSize.X / (float)stageSize.Y;
        float ratio = Background.Texture.Width / (float)Background.Texture.Height;
        var size = stageSize;

        if (ratio > stageRatio * WideBackground)
            size.X = (int)(stageSize.Y * ratio);
        else if (ratio < TallBackground)
            size.Y = (int)(stageSize.X / ratio);

        return new Rectangle((stageSize.X - size.X) / 2, (stageSize.Y - size.Y) / 2, size.X, size.Y);
    }

    public void Draw(SpriteBatch spriteBatch, Point stageSize)
    {
        Rectangle world = GetWorld(stageSize);

        spriteBatch.Begin(
            blendState: StageBlend.State,
            samplerState: SamplerState.LinearClamp,
            transformMatrix: Camera.GetView(world, stageSize)
        );

        Background?.Draw(spriteBatch, world);

        foreach (CharacterSprite character in _characters)
            character.Draw(spriteBatch, new Rectangle(Point.Zero, stageSize));

        spriteBatch.End();
    }
}
