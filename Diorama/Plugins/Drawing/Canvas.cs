using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Canvas
{
    private readonly DioramaEngine _engine;
    private readonly SpriteBatch _spriteBatch;
    private readonly CanvasTexts _texts;
    private readonly Dictionary<string, Texture2D> _images = new();

    private bool _isDrawingImages;
    private bool _isFinished;

    internal Canvas(DioramaEngine engine, SpriteBatch spriteBatch, CanvasTexts texts)
    {
        _engine = engine;
        _spriteBatch = spriteBatch;
        _texts = texts;
    }

    public void DrawImage(string image, float x, float y, float? width = null, float? height = null, float opacity = 1f)
    {
        if (!_images.TryGetValue(image, out Texture2D texture))
        {
            texture = _engine.Textures.Get(PluginImages.FindPath(_engine, image));
            _images.Add(image, texture);
        }

        Vector2 size = PluginImages.GetSize(image, texture, width, height);
        DrawTexture(texture, x, y, size, new Color(1f, 1f, 1f, Math.Clamp(opacity, 0f, 1f)));
    }

    public void DrawRectangle(float x, float y, float width, float height, Color color, float opacity = 1f)
    {
        DrawTexture(_texts.White, x, y, new Vector2(width, height), new Color(color, color.A / 255f * Math.Clamp(opacity, 0f, 1f)));
    }

    public void DrawText(
        string text,
        float x,
        float y,
        float? size = null,
        Color? color = null,
        float? width = null,
        bool isCentered = false,
        float opacity = 1f)
    {
        FinishImages();

        if (string.IsNullOrEmpty(text))
            return;

        Color textColor = color ?? _engine.Look.Menus.ShadeTextColor;
        TextLayout layout = _texts.Get(text, size ?? _engine.Config.FontSize, width ?? Math.Max(DioramaEngine.StageSize.X - x, 1f));

        layout.Draw(
            _spriteBatch,
            new Vector2(x, y),
            textColor * Math.Clamp(opacity, 0f, 1f),
            hasShadow: Brightness.Of(textColor) > 0.5f,
            isCentered: isCentered
        );
    }

    internal void Finish()
    {
        FinishImages();
        _isFinished = true;
    }

    private void DrawTexture(Texture2D texture, float x, float y, Vector2 size, Color color)
    {
        CheckUse();

        if (!_isDrawingImages)
            _spriteBatch.Begin(blendState: StageBlend.State, samplerState: SamplerState.LinearClamp);

        _isDrawingImages = true;
        var scale = new Vector2(size.X / texture.Width, size.Y / texture.Height);
        _spriteBatch.Draw(texture, new Vector2(x, y), null, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private void FinishImages()
    {
        CheckUse();

        if (_isDrawingImages)
            _spriteBatch.End();

        _isDrawingImages = false;
    }

    private void CheckUse()
    {
        if (_isFinished)
            throw new InvalidOperationException("a Canvas only works while its [Draw] method runs");
    }
}
