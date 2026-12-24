using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class PauseMenu : Screen
{
    private const int Margin = 60;
    private const float LabelScale = 0.65f;

    private static readonly Regex WordStart = new(@"(?<=[\p{Ll}\p{Nd}])(?=\p{Lu})|(?<=\p{L})(?=\p{Nd})|_");

    private readonly DioramaEngine _engine;
    private readonly ActionMenu _menu;
    private readonly SpriteFontBase _titleFont;
    private readonly SpriteFontBase _labelFont;
    private readonly Texture2D _shade;

    private Color TextColor => _engine.Look.Menus.ShadeTextColor;

    public override bool IsOverlay => true;
    public override bool CanPause => false;

    public PauseMenu(DioramaEngine engine)
    {
        _engine = engine;
        _titleFont = engine.Fonts.GetFont(engine.Config.FontSize);
        _labelFont = engine.Fonts.GetFont(engine.Config.FontSize * LabelScale);
        _shade = ShapeTextures.Gradient(engine.GraphicsDevice, 1, engine.Look.Menus.ShadeColor * 0.6f, engine.Look.Menus.ShadeColor * 0.6f);

        var items = new List<(string, Action)> { ("Resume", Finish) };

        if (engine.CanSave)
            items.Add(("Save", engine.OpenSaveScreen));

        items.Add(("Load", engine.OpenLoadScreen));
        items.Add(("Settings", engine.OpenSettings));

        items.AddRange(engine.GetPauseMenuButtons());
        items.Add(("Title screen", () => Leave("Go back to the title screen?", "Title screen", engine.ShowTitle)));
        items.Add(("Quit", () => Leave("Quit the game?", "Quit", engine.Exit)));

        _menu = new ActionMenu(engine, new Rectangle(Point.Zero, DioramaEngine.StageSize), items.ToArray());
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        if (input.IsPressed(Keys.Escape))
            Finish();
        else
            _menu.Update(input);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_shade, new Rectangle(Point.Zero, DioramaEngine.StageSize), Color.White);

        if (_engine.Audio.CurrentMusic is string musicPath)
        {
            DrawRightAligned(spriteBatch, _labelFont, "Now playing", Margin, TextColor * 0.65f);
            DrawRightAligned(spriteBatch, _titleFont, GetTitle(musicPath), Margin + _labelFont.LineHeight, TextColor);
        }

        spriteBatch.End();

        _menu.Draw(spriteBatch);
    }

    public override void Dispose()
    {
        _menu.Dispose();
        _shade.Dispose();
    }

    private void Leave(string question, string confirmText, Action leave)
    {
        _engine.PushScreen(new ConfirmScreen(
            _engine,
            $"{question} {(_engine.CanSave ? "You can pick up right here with Continue." : "Your progress since the last save will be lost.")}",
            confirmText,
            leave
        ));
    }

    private static void DrawRightAligned(SpriteBatch spriteBatch, SpriteFontBase font, string text, float y, Color color)
    {
        float x = DioramaEngine.StageSize.X - Margin - font.MeasureString(text).X;
        spriteBatch.DrawString(font, text, new Vector2(x, y), color);
    }

    private static string GetTitle(string musicPath)
    {
        string title = WordStart.Replace(Path.GetFileNameWithoutExtension(musicPath), " ");
        return title.Length == 0 ? title : char.ToUpper(title[0]) + title[1..];
    }
}
