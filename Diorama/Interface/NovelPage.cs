using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class NovelPage : TextPanel
{
    private const int MinTextWidth = 200;
    private const int LineSpacing = 22;
    private const int ArrowSpacing = 16;
    private const float ReadLineOpacity = 0.75f;
    private const float BackgroundTextOpacity = 0.3f;
    private const float FadeSeconds = 0.35f;
    private const float MinNameBrightness = 0.8f;
    private const float MaxDarkNameBrightness = 0.3f;
    private const string NameSeparator = "   ";

    private readonly NovelPageLook _look;
    private readonly GameFonts _fonts;
    private readonly TextTagRegistry _tags;
    private readonly float _fontSize;
    private readonly IReadOnlyDictionary<string, CharacterProfile> _characters;
    private readonly Texture2D _shade;
    private readonly Texture2D _image;
    private readonly List<Entry> _entries = new();

    private readonly Tween _shadeFade = new(0f);

    public bool IsOpen { get; private set; }
    public bool IsBehindChoices { get; set; }
    public override bool IsVisible => IsOpen;
    public IReadOnlyList<SavedLine> Lines => IsOpen ? _entries.Select(entry => entry.Line).ToArray() : null;

    public NovelPage(DioramaEngine engine)
        : base(engine.GraphicsDevice)
    {
        _characters = engine.Characters;
        _fonts = engine.Fonts;
        _tags = engine.Commands.TextTags;
        _fontSize = engine.Config.FontSize;
        _look = engine.Look.NovelPage;
        _shade = ShapeTextures.Gradient(engine.GraphicsDevice, 1, _look.Color, _look.Color);

        if (_look.Image is not null)
            _image = engine.Textures.Get(InterfaceLook.GetImagePath(engine.Aliases, _look.Image));
    }

    public void Open()
    {
        if (IsOpen)
            return;

        IsOpen = true;
        _shadeFade.Start(_look.Opacity, FadeSeconds);
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        Clear();
        _shadeFade.Start(0f, FadeSeconds);
    }

    public void Clear()
    {
        _entries.Clear();
        StartReveal(StyledText.Empty);
    }

    public void Add(SavedLine line)
    {
        StyledText name = CreateName(line.Speaker);
        StyledText text = name.Append(line.GetStyledText(_tags));
        var layout = new TextLayout(_fonts, _fontSize, text, Math.Max(DioramaEngine.StageSize.X - _look.Left - _look.Right, MinTextWidth));

        if (_entries.Count > 0 && GetHeight() + LineSpacing + layout.Size.Y > DioramaEngine.StageSize.Y - _look.Top - _look.Bottom)
            _entries.Clear();

        _entries.Add(new Entry(line, layout));
        StartReveal(text, name.Characters.Length);
    }

    public void Show(IReadOnlyList<SavedLine> lines)
    {
        if (lines is null)
        {
            Close();
            return;
        }

        Open();
        Clear();

        foreach (SavedLine line in lines)
            Add(line);

        RevealAll();
    }

    public override void Update(float deltaSeconds)
    {
        base.Update(deltaSeconds);
        _shadeFade.Update(deltaSeconds);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (_shadeFade.Value > 0f)
        {
            spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
            spriteBatch.Draw(_image ?? _shade, new Rectangle(Point.Zero, DioramaEngine.StageSize), Color.White * _shadeFade.Value);
            spriteBatch.End();
        }

        var position = new Vector2(_look.Left, _look.Top);

        foreach (Entry entry in _entries)
        {
            bool isNewest = entry == _entries[^1];
            float opacity = IsBehindChoices ? BackgroundTextOpacity : isNewest ? 1f : ReadLineOpacity;

            entry.Layout.Draw(
                spriteBatch, position, _look.TextColor * opacity, isNewest ? RevealedCount : int.MaxValue, _look.HasShadow);

            if (isNewest && IsArrowShown && !IsBehindChoices)
            {
                Vector2 arrowOffset = entry.Layout.GetEnd(RevealedCount) + new Vector2(ArrowSpacing, -ArrowMark.Size.Y);
                Arrow.Draw(spriteBatch, position + arrowOffset, _look.TextColor);
            }

            position.Y += entry.Layout.Size.Y + LineSpacing;
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _shade.Dispose();
    }

    private int GetHeight() => _entries.Sum(entry => entry.Layout.Size.Y) + LineSpacing * Math.Max(_entries.Count - 1, 0);

    private StyledText CreateName(string speaker)
    {
        if (speaker is null || !_characters.TryGetValue(speaker, out CharacterProfile character))
            return StyledText.Empty;

        var look = new TextLook { IsBold = true, Color = MakeReadable(character.NameColor) };

        return StyledText.Plain(character.DisplayName + NameSeparator, look);
    }

    private Color MakeReadable(Color color)
    {
        float brightness = Brightness.Of(color);

        return Brightness.Of(_look.TextColor) > 0.5f
            ? Color.Lerp(color, Color.White, Math.Max(MinNameBrightness - brightness, 0f))
            : Color.Lerp(color, Color.Black, Math.Max(brightness - MaxDarkNameBrightness, 0f));
    }

    private sealed record Entry(SavedLine Line, TextLayout Layout);
}
