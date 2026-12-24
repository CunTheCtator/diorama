using System;
using System.Collections.Generic;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class SettingsScreen : Screen
{
    private const float MinTextSpeed = 10f;
    private const float MaxTextSpeed = 150f;
    private const float MinAutoSpeed = 0.5f;
    private const float MaxAutoSpeed = 3f;
    private const float HeadingSize = 48f;
    private const float TextSize = 34f;
    private const int LabelLeft = 360;
    private const int ControlLeft = 820;
    private const int ControlWidth = 520;
    private const int ValueLeft = 1400;
    private const int RowsTop = 170;
    private const int RowHeight = 108;
    private const int BackWidth = 300;
    private const int BackTop = 960;
    private const int MaxVisibleRows = 7;
    private const int ArrowSpacing = 14;

    private readonly DioramaEngine _engine;
    private readonly SpriteFontBase _headingFont;
    private readonly SpriteFontBase _font;
    private readonly MenuBackground _background;
    private readonly Button _back;
    private readonly Texture2D _arrow;
    private readonly List<Row> _rows = new();
    private readonly List<SliderRow> _sliders = new();
    private readonly List<ToggleRow> _toggles = new();

    private Point _mousePosition;
    private int _firstRow;

    public override bool CanPause => false;

    public SettingsScreen(DioramaEngine engine)
    {
        _engine = engine;
        _headingFont = engine.Fonts.GetFont(HeadingSize);
        _font = engine.Fonts.GetFont(TextSize);
        _background = new MenuBackground(engine);
        _arrow = ShapeTextures.DownArrow(engine.GraphicsDevice, ArrowMark.Size);
        _back = CreateButton("Back", (DioramaEngine.StageSize.X - BackWidth) / 2, BackTop, BackWidth);

        AddSlider("Text speed", () => _engine.Settings.TextSpeed > 0f ? ToPosition(_engine.Settings.TextSpeed, MinTextSpeed, MaxTextSpeed) : 1f,
            position => _engine.Settings with { TextSpeed = position < 1f ? ToValue(position, MinTextSpeed, MaxTextSpeed) : 0f },
            position => position < 1f ? $"{ToValue(position, MinTextSpeed, MaxTextSpeed):0}" : "Instant");
        AddSlider("Auto mode speed", () => ToPosition(_engine.Settings.AutoSpeed, MinAutoSpeed, MaxAutoSpeed),
            position => _engine.Settings with { AutoSpeed = ToValue(position, MinAutoSpeed, MaxAutoSpeed) },
            position => FormattableString.Invariant($"{ToValue(position, MinAutoSpeed, MaxAutoSpeed):0.0}x"));
        AddSlider("Music volume", () => _engine.Settings.MusicVolume,
            position => _engine.Settings with { MusicVolume = position }, FormatPercent);
        AddSlider("Sound volume", () => _engine.Settings.EffectVolume,
            position => _engine.Settings with { EffectVolume = position }, FormatPercent);
        AddSlider("Voice volume", () => _engine.Settings.VoiceVolume,
            position => _engine.Settings with { VoiceVolume = position }, FormatPercent);
        AddToggle("Skip", () => _engine.Settings.SkipsUnread ? "All lines" : "Read lines only",
            () => _engine.Settings with { SkipsUnread = !_engine.Settings.SkipsUnread });
        AddToggle("Display", () => _engine.Settings.IsFullScreen ? "Fullscreen" : "Window",
            () => _engine.Settings with { IsFullScreen = !_engine.Settings.IsFullScreen });

        if (engine.Commands.TextTags.HasEffects)
        {
            AddToggle("Moving text", () => _engine.Settings.MovesText ? "On" : "Off",
                () => _engine.Settings with { MovesText = !_engine.Settings.MovesText });
        }

        foreach (PluginSetting setting in engine.PluginHost.Settings)
            _rows.Add(CreateRow(setting));

        ShowRows(0);
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        _mousePosition = input.MousePosition;

        if (input.IsPressed(Keys.Escape) || input.IsClicked && _back.Area.Contains(_mousePosition))
        {
            Finish();
            _engine.SaveProgress();
            return;
        }

        int firstRow = Math.Clamp(_firstRow - input.ScrollDirection, 0, Math.Max(_rows.Count - MaxVisibleRows, 0));

        if (firstRow != _firstRow)
            ShowRows(firstRow);

        foreach (SliderRow row in _sliders)
        {
            if (row.Slider.Update(input))
                row.Move(row.Slider.Value);
        }

        foreach (ToggleRow row in _toggles)
        {
            if (input.IsClicked && row.Button.Area.Contains(_mousePosition))
            {
                row.Switch();
                row.Button.Dispose();
                row.Button = CreateButton(row.GetValue(), ControlLeft, row.Top, ControlWidth);
            }
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        _background.Draw(spriteBatch);
        spriteBatch.DrawString(_headingFont, "Settings", new Vector2(LabelLeft, 80), TextColor);

        foreach (SliderRow row in _sliders)
        {
            DrawText(spriteBatch, row.Label, LabelLeft, row.Top);
            row.Slider.Draw(spriteBatch);
            DrawText(spriteBatch, row.GetText(), ValueLeft, row.Top);
        }

        foreach (ToggleRow row in _toggles)
            DrawText(spriteBatch, row.Label, LabelLeft, row.Top);

        if (_firstRow > 0)
            DrawArrow(spriteBatch, RowsTop - ArrowSpacing - ArrowMark.Size.Y, SpriteEffects.FlipVertically);

        if (_firstRow + MaxVisibleRows < _rows.Count)
            DrawArrow(spriteBatch, RowsTop + (MaxVisibleRows - 1) * RowHeight + ControlHeight + ArrowSpacing, SpriteEffects.None);

        spriteBatch.End();

        foreach (ToggleRow row in _toggles)
            row.Button.Draw(spriteBatch, row.Button.Area.Contains(_mousePosition));

        _back.Draw(spriteBatch, _back.Area.Contains(_mousePosition));
    }

    public override void Dispose()
    {
        ClearRows();
        _arrow.Dispose();
        _background.Dispose();
        _back.Dispose();
    }

    private Color TextColor => _engine.Look.Menus.TextColor;

    private int ControlHeight => Button.GetSize(CreateLayout("A", ControlWidth)).Y;

    private void AddSlider(string label, Func<float> getPosition, Func<float, PlayerSettings> change, Func<float, string> format)
    {
        _rows.Add(new Row(label, () => format(getPosition()), getPosition, position => _engine.ChangeSettings(change(position)), null));
    }

    private void AddToggle(string label, Func<string> getValue, Func<PlayerSettings> change)
    {
        _rows.Add(new Row(label, getValue, null, null, () => _engine.ChangeSettings(change())));
    }

    private static Row CreateRow(PluginSetting setting)
    {
        return setting.IsNumber
            ? new Row(setting.Label, setting.GetText, setting.GetPosition, setting.MoveTo, null)
            : new Row(setting.Label, setting.GetText, null, null, setting.Switch);
    }

    private void ShowRows(int firstRow)
    {
        ClearRows();
        _firstRow = firstRow;

        for (int index = 0; index < Math.Min(_rows.Count, MaxVisibleRows); index++)
        {
            Row row = _rows[firstRow + index];
            int top = RowsTop + index * RowHeight;

            if (row.Switch is null)
            {
                var slider = new Slider(_engine, new Rectangle(ControlLeft, top, ControlWidth, ControlHeight), row.GetPosition());
                _sliders.Add(new SliderRow(row.Label, top, slider, row.Move, row.GetText));
            }
            else
            {
                _toggles.Add(new ToggleRow(row.Label, top, row.GetText, row.Switch) { Button = CreateButton(row.GetText(), ControlLeft, top, ControlWidth) });
            }
        }
    }

    private void ClearRows()
    {
        foreach (SliderRow row in _sliders)
            row.Slider.Dispose();

        foreach (ToggleRow row in _toggles)
            row.Button.Dispose();

        _sliders.Clear();
        _toggles.Clear();
    }

    private void DrawArrow(SpriteBatch spriteBatch, int y, SpriteEffects effects)
    {
        var area = new Rectangle(new Point((DioramaEngine.StageSize.X - ArrowMark.Size.X) / 2, y), ArrowMark.Size);
        spriteBatch.Draw(_arrow, area, null, TextColor * 0.85f, 0f, Vector2.Zero, effects, 0f);
    }

    private Button CreateButton(string text, int x, int y, int width)
    {
        return new Button(
            _engine,
            CreateLayout(text, width),
            new Rectangle(x, y, width, ControlHeight)
        );
    }

    private TextLayout CreateLayout(string text, int width)
    {
        return new TextLayout(_engine.Fonts, TextSize, StyledText.Plain(text), width);
    }

    private void DrawText(SpriteBatch spriteBatch, string text, int x, int rowTop)
    {
        float y = rowTop + (ControlHeight - _font.LineHeight) / 2f;
        spriteBatch.DrawString(_font, text, new Vector2(x, y), TextColor);
    }

    private static float ToPosition(float value, float min, float max) => (value - min) / (max - min);

    private static float ToValue(float position, float min, float max) => min + position * (max - min);

    private static string FormatPercent(float position) => $"{position * 100f:0}%";

    private sealed record SliderRow(
        string Label,
        int Top,
        Slider Slider,
        Action<float> Move,
        Func<string> GetText
    );

    private sealed record Row(string Label, Func<string> GetText, Func<float> GetPosition, Action<float> Move, Action Switch);

    private sealed record ToggleRow(string Label, int Top, Func<string> GetValue, Action Switch)
    {
        public Button Button { get; set; }
    }
}
