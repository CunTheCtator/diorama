using System;
using System.Collections.Generic;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class TitleScreen : Screen
{
    private const float TitleSize = 120f;
    private const int TitleTop = 100;
    private const int MenuTop = 560;
    private const int BottomMargin = 40;
    private const int SideMargin = 120;

    private readonly DioramaEngine _engine;
    private readonly string _title;
    private readonly SpriteFontBase _titleFont;
    private readonly Texture2D _background;
    private readonly Texture2D _logo;
    private readonly MenuBackground _menuBackground;

    private ActionMenu _menu;
    private PluginButton[] _pluginButtons;
    private int _menuTop = MenuTop;
    private SaveSlot _latestSave;

    private Rectangle TitleArea => new(160, TitleTop, 1600, _menuTop - TitleTop - 40);

    public override bool CanPause => false;

    public TitleScreen(DioramaEngine engine)
    {
        TitleScreenConfig config = engine.Config.TitleScreen;
        _engine = engine;
        _title = engine.Config.Title;
        _titleFont = engine.Fonts.GetFont(TitleSize);
        _background = LoadBackground(engine, config.Background);
        _logo = engine.Logo;
        _menuBackground = new MenuBackground(engine);

        CreateMenu();
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        if (_latestSave != _engine.LatestSave || !_pluginButtons.SequenceEqual(FindPluginButtons()))
            CreateMenu();

        _menu.Update(input);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        var stage = new Rectangle(Point.Zero, DioramaEngine.StageSize);

        spriteBatch.Begin(blendState: StageBlend.State, samplerState: SamplerState.LinearClamp);

        if (_background is null)
            _menuBackground.Draw(spriteBatch);
        else
            spriteBatch.Draw(_background, stage, Color.White);

        if (_logo is not null)
            spriteBatch.Draw(_logo, FitLogo(), Color.White);

        spriteBatch.End();

        if (_logo is null)
            DrawTitle(spriteBatch);

        _menu.Draw(spriteBatch);
    }

    public override void Dispose()
    {
        _menu.Dispose();
        _menuBackground.Dispose();
    }

    private void CreateMenu()
    {
        _menu?.Dispose();
        _latestSave = _engine.LatestSave;
        _pluginButtons = FindPluginButtons();

        var items = new List<(string, Action)>();

        if (_latestSave is not null)
            items.Add(("Continue", () => _engine.LoadSave(_latestSave.Name)));

        items.Add(("New game", _engine.StartNewGame));
        items.Add(("Load", _engine.OpenLoadScreen));
        if (!_engine.Gallery.IsEmpty)
        {
            string text = _engine.Gallery.Images.Count > 0 ? "Gallery" : "Endings";
            items.Add((text, _engine.OpenGallery));
        }

        foreach (PluginButton button in _pluginButtons)
            items.Add((button.Attribute.Text, button.Click));

        items.Add(("Settings", _engine.OpenSettings));
        items.Add(("Quit", _engine.Exit));

        int menuHeight = ActionMenu.GetHeight(_engine, items.Count);
        _menuTop = Math.Min(MenuTop, DioramaEngine.StageSize.Y - BottomMargin - menuHeight);
        _menu = new ActionMenu(_engine, GetMenuArea(), items.ToArray());
    }

    private PluginButton[] FindPluginButtons()
    {
        return _engine.PluginHost.GetButtons<TitleButtonAttribute>().Where(button => button.IsVisible()).ToArray();
    }

    private Rectangle GetMenuArea()
    {
        Point stage = DioramaEngine.StageSize;
        int columnWidth = ActionMenu.MinWidth + SideMargin * 2;
        (int left, int width) = _engine.Look.Menus.TitleButtons switch
        {
            LookPosition.Left => (0, columnWidth),
            LookPosition.Right => (stage.X - columnWidth, columnWidth),
            _ => (0, stage.X)
        };

        return new Rectangle(left, _menuTop, width, stage.Y - _menuTop - BottomMargin);
    }

    private static Texture2D LoadBackground(DioramaEngine engine, string name)
    {
        return name is null
            ? null
            : engine.Textures.Get(engine.FindBackground(name));
    }

    private Rectangle FitLogo()
    {
        float scale = GetFittingScale(_logo.Width, _logo.Height);
        var size = new Point((int)(_logo.Width * scale), (int)(_logo.Height * scale));

        return new Rectangle(TitleArea.Center - new Point(size.X / 2, size.Y / 2), size);
    }

    private void DrawTitle(SpriteBatch spriteBatch)
    {
        Vector2 size = _titleFont.MeasureString(_title);
        Color textColor = _engine.Look.Menus.TextColor;
        var scale = new Vector2(GetFittingScale(size.X, _titleFont.LineHeight));
        Vector2 position = TitleArea.Center.ToVector2() - new Vector2(size.X, _titleFont.LineHeight) * scale / 2f;

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);

        if (Brightness.Of(textColor) > 0.5f)
            spriteBatch.DrawString(_titleFont, _title, position + new Vector2(4f), Color.Black * 0.6f, scale: scale);

        spriteBatch.DrawString(_titleFont, _title, position, textColor, scale: scale);
        spriteBatch.End();
    }

    private float GetFittingScale(float width, float height)
    {
        return Math.Min(1f, Math.Min(TitleArea.Width / width, TitleArea.Height / height));
    }
}
