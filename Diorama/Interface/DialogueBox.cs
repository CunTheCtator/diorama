using System;
using System.Collections.Generic;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class DialogueBox : TextPanel
{
    private const int ArrowMargin = 32;
    private const int QuickBarHeight = 56;
    private const int MinWidth = 400;

    private readonly GameFonts _fonts;
    private readonly TextTagRegistry _tags;
    private readonly float _fontSize;
    private readonly DialogueBoxLook _look;
    private readonly NamePlateLook _namePlateLook;
    private readonly Panel _panel;
    private readonly Dictionary<string, NamePlate> _namePlates;

    private NamePlate _namePlate;
    private TextLayout _layout;

    public Rectangle Area { get; }
    public override bool IsVisible => _layout is not null;

    public DialogueBox(DioramaEngine engine)
        : base(engine.GraphicsDevice)
    {
        _fonts = engine.Fonts;
        _tags = engine.Commands.TextTags;
        _fontSize = engine.Config.FontSize;
        _look = engine.Look.DialogueBox;
        _namePlateLook = engine.Look.NamePlate;

        Point stageSize = DioramaEngine.StageSize;
        SpriteFontBase font = _fonts.GetFont(_fontSize);
        int height = font.LineHeight * _look.Lines + _look.VerticalPadding * 2;

        Area = new Rectangle(
            _look.Left,
            stageSize.Y - _look.Bottom - height,
            Math.Max(stageSize.X - _look.Left - _look.Right, MinWidth),
            height
        );

        _panel = new Panel(engine, _look.Panel, Area.Size);
        _namePlates = engine.Characters.ToDictionary(
            pair => pair.Key,
            pair => new NamePlate(engine, font, pair.Value)
        );
    }

    public void SetLine(SavedLine line)
    {
        StyledText text = line is null ? StyledText.Empty : line.GetStyledText(_tags);

        _namePlate = line?.Speaker is string speaker ? _namePlates.GetValueOrDefault(speaker) : null;
        _layout = text.Characters.Length > 0
            ? new TextLayout(_fonts, _fontSize, text, Math.Max(Area.Width - _look.HorizontalPadding * 2, MinWidth / 2))
            : null;
        StartReveal(text);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (!IsVisible)
            return;

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        _panel.Draw(spriteBatch, Area.Location, Color.White);
        _namePlate?.Draw(spriteBatch, GetNamePlatePosition());
        spriteBatch.End();

        var position = new Vector2(Area.X + _look.HorizontalPadding, Area.Y + _look.VerticalPadding);
        _layout.Draw(spriteBatch, position, _look.TextColor, RevealedCount, _look.HasShadow);

        if (IsArrowShown)
        {
            Arrow.Draw(spriteBatch, new Vector2(
                Area.Right - ArrowMargin - ArrowMark.Size.X,
                Math.Min(Area.Bottom - ArrowMargin * 0.7f, DioramaEngine.StageSize.Y - QuickBarHeight) - ArrowMark.Size.Y
            ), _look.TextColor);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _panel.Dispose();

        foreach (NamePlate namePlate in _namePlates.Values)
            namePlate.Dispose();
    }

    private Point GetNamePlatePosition()
    {
        int inset = _look.HorizontalPadding / 2;
        Point size = _namePlate.Size;
        int x = _namePlateLook.Position switch
        {
            LookPosition.Center => Area.Center.X - size.X / 2,
            LookPosition.Right => Area.Right - inset - size.X,
            _ => Area.X + inset
        };

        return new Point(x, Area.Y - (int)(size.Y * (1f - _namePlateLook.Overlap)));
    }
}
