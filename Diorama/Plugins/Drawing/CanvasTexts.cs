using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class CanvasTexts : IDisposable
{
    private const int MaxCount = 100;

    private readonly DioramaEngine _engine;
    private readonly Dictionary<(string Text, float Size, float Width), (TextLayout Layout, int Frame)> _layouts = new();

    private Texture2D _white;
    private GameFonts _fonts;
    private int _frame;

    public Texture2D White => _white ??= ShapeTextures.Gradient(_engine.GraphicsDevice, 1, Color.White, Color.White);

    public CanvasTexts(DioramaEngine engine)
    {
        _engine = engine;
    }

    public TextLayout Get(string text, float size, float width)
    {
        if (_fonts != _engine.Fonts)
            _layouts.Clear();

        _fonts = _engine.Fonts;

        if (!_layouts.TryGetValue((text, size, width), out (TextLayout Layout, int Frame) entry))
        {
            TextTagRegistry tags = _engine.Commands.TextTags;
            entry.Layout = new TextLayout(_fonts, size, StyledText.Parse(tags.Expand(text), tags), width);
        }

        _layouts[(text, size, width)] = (entry.Layout, _frame);
        return entry.Layout;
    }

    public void StartFrame()
    {
        if (_layouts.Count > MaxCount)
        {
            foreach (var key in _layouts.Where(layout => layout.Value.Frame < _frame).Select(layout => layout.Key).ToArray())
                _layouts.Remove(key);
        }

        _frame++;
    }

    public void Dispose() => _white?.Dispose();
}
