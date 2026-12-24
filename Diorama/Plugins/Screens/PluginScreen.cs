using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public abstract class PluginScreen : Screen
{
    private const float DefaultShade = 0.6f;

    private readonly List<ScreenItem> _items = new();

    private ScreenItem _hovered;

    protected DioramaEngine Engine { get; private set; }

    public BuiltInScreen? Replaced { get; internal set; }

    public virtual bool ClosesOnEscape => Replaced is not (null or BuiltInScreen.Title);
    public override bool CanPause => !ClosesOnEscape;
    public override bool IsOverlay => Replaced is BuiltInScreen.PauseMenu or BuiltInScreen.TextLog;

    public abstract void Open();

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        if (ClosesOnEscape && input.IsPressed(Keys.Escape))
        {
            Finish();
            return;
        }

        foreach (ScreenItem item in _items.Where(item => item.IsVisible).ToArray())
            item.Update(input);

        _hovered = _items.FindLast(item => item.IsVisible && item.Click is not null && item.Contains(input.MousePosition));

        if (input.IsClicked)
            _hovered?.Click();
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        foreach (ScreenItem item in _items)
        {
            if (item.IsVisible)
                item.Draw(spriteBatch, item == _hovered);
        }
    }

    public override void Dispose() => Clear();

    protected ScreenItem AddImage(string image, float x, float y, float? width = null, float? height = null, Action click = null)
    {
        return Add(CreateImage(image, width, height, click, isHiddenUntilHovered: false), x, y);
    }

    protected ScreenItem AddHotspot(string image, float x, float y, Action click)
    {
        return Add(CreateImage(image, null, null, click, isHiddenUntilHovered: true), x, y);
    }

    protected ScreenItem AddArea(float x, float y, float width, float height, Action click)
    {
        return Add(new AreaItem(width, height) { Click = click }, x, y);
    }

    protected ScreenItem AddText(
        string text, float x, float y, float? size = null, Color? color = null, float? width = null, bool isCentered = false)
    {
        TextTagRegistry tags = Engine.Commands.TextTags;
        var layout = new TextLayout(
            Engine.Fonts, size ?? Engine.Config.FontSize, StyledText.Parse(tags.Expand(text), tags), width ?? Math.Max(DioramaEngine.StageSize.X - x, 1f));

        return Add(new TextItem(layout, color ?? Engine.Look.Menus.ShadeTextColor, isCentered), x, y);
    }

    protected ScreenItem AddButton(string text, float x, float y, Action click, int? width = null)
    {
        return Add(new ButtonItem(Engine, text, width) { Click = click }, x, y);
    }

    protected ScreenItem AddSlider(float x, float y, int width, float value, Action<float> change)
    {
        return Add(new SliderItem(Engine, width, value, change), x, y);
    }

    protected ScreenItem AddSaveImage(SaveSlot save, float x, float y, float width, float height, Action click = null)
    {
        Texture2D image = Thumbnail.Load(Engine.GraphicsDevice, Engine.Saves.GetThumbnailPath(save.Name));

        return image is null
            ? AddArea(x, y, width, height, click)
            : Add(new ImageItem(image, width, height) { Click = click, OwnsTexture = true }, x, y);
    }

    protected ScreenItem AddShade(float opacity = DefaultShade)
    {
        ScreenItem shade = Add(new ShadeItem(Engine), 0f, 0f);
        shade.Opacity = opacity;
        return shade;
    }

    protected void Remove(ScreenItem item)
    {
        if (_items.Remove(item))
            item.Dispose();

        if (_hovered == item)
            _hovered = null;
    }

    protected void Clear()
    {
        foreach (ScreenItem item in _items)
            item.Dispose();

        _items.Clear();
        _hovered = null;
    }

    protected void Confirm(string question, string confirmText, Action confirm)
    {
        Engine.PushScreen(new ConfirmScreen(Engine, question, confirmText, confirm));
    }

    internal void Attach(DioramaEngine engine) => Engine = engine;

    private ImageItem CreateImage(string name, float? width, float? height, Action click, bool isHiddenUntilHovered)
    {
        Texture2D texture = Engine.Textures.Get(PluginImages.FindPath(Engine, name));
        Vector2 size = PluginImages.GetSize(name, texture, width, height);

        return new ImageItem(texture, size.X, size.Y) { Click = click, IsHiddenUntilHovered = isHiddenUntilHovered };
    }

    private ScreenItem Add(ScreenItem item, float x, float y)
    {
        item.X = x;
        item.Y = y;
        _items.Add(item);
        return item;
    }
}
