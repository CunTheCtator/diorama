using System;
using System.Collections.Generic;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class GalleryScreen : Screen
{
    public const int ImagesPerPage = 6;
    public const int EndingsPerPage = 9;

    private const int Columns = 3;
    private const int CardSpacing = 40;
    private const int CardPadding = 20;
    private const int ListTop = 130;
    private const int EndingHeight = 90;
    private const int HeadingTop = 40;
    private const int FooterTop = 980;
    private const int FooterButtonWidth = 300;
    private const float HeadingSize = 48f;
    private const float EndingSize = 40f;
    private const float FooterSize = 32f;
    private const float TitleSize = 26f;
    private const string LockedTitle = "???";

    private static readonly Point ImageSize = new(480, 270);
    private static readonly Point CardSize = new(520, 350);
    private static readonly int SideMargin =
        (DioramaEngine.StageSize.X - CardSize.X * Columns - CardSpacing * (Columns - 1)) / 2;

    private readonly DioramaEngine _engine;
    private readonly Gallery _gallery;
    private readonly int _imageTop;
    private readonly SpriteFontBase _headingFont;
    private readonly SpriteFontBase _endingFont;
    private readonly SpriteFontBase _titleFont;
    private readonly MenuBackground _background;
    private readonly Panel _card;
    private readonly Panel _hoveredCard;
    private readonly Button _previous;
    private readonly Button _back;
    private readonly Button _next;
    private readonly Button _showImages;
    private readonly Button _showEndings;
    private readonly Dictionary<string, Texture2D> _thumbnails = new();

    private Point _mousePosition;
    private bool _showsEndings;
    private int _page;

    private IReadOnlyList<GalleryItem> Items => _showsEndings ? _gallery.Endings : _gallery.Images;
    private int ItemsPerPage => _showsEndings ? EndingsPerPage : ImagesPerPage;
    private int PageCount => Math.Max(1, (Items.Count + ItemsPerPage - 1) / ItemsPerPage);
    private IEnumerable<GalleryItem> VisibleItems => Items.Skip(_page * ItemsPerPage).Take(ItemsPerPage);
    private bool HasBoth => _gallery.Images.Count > 0 && _gallery.Endings.Count > 0;

    public override bool CanPause => false;

    public GalleryScreen(DioramaEngine engine)
    {
        _engine = engine;
        _gallery = engine.Gallery;
        _showsEndings = _gallery.Images.Count == 0;
        _imageTop = _gallery.Images.Any(image => image.Title is not null) ? CardPadding : (CardSize.Y - ImageSize.Y) / 2;
        _headingFont = engine.Fonts.GetFont(HeadingSize);
        _endingFont = engine.Fonts.GetFont(EndingSize);
        _titleFont = engine.Fonts.GetFont(TitleSize);
        _background = new MenuBackground(engine);
        _card = new Panel(engine, engine.Look.Buttons.Panel, CardSize);
        _hoveredCard = new Panel(engine, engine.Look.HoveredButtons.Panel, CardSize);

        int stageWidth = DioramaEngine.StageSize.X;
        int center = (stageWidth - FooterButtonWidth) / 2;
        _previous = CreateButton("Previous", SideMargin);
        _back = CreateButton("Back", center);
        _next = CreateButton("Next", stageWidth - SideMargin - FooterButtonWidth);
        _showImages = CreateButton("Images", center);
        _showEndings = CreateButton("Endings", center);
        LoadThumbnails();
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        _mousePosition = input.MousePosition;

        if (input.IsPressed(Keys.Escape) || IsClicked(_back, input))
            Finish();
        else if (HasBoth && IsClicked(SwitchButton, input))
            Show(!_showsEndings, 0);
        else if (input.ScrollDirection > 0 || IsClicked(_previous, input))
            Show(_showsEndings, _page - 1);
        else if (input.ScrollDirection < 0 || IsClicked(_next, input))
            Show(_showsEndings, _page + 1);
        else if (input.IsClicked && !_showsEndings && FindHovered() is GalleryItem item)
            _engine.PushScreen(new ImageScreen(_engine, _gallery.Images.Where(IsUnlocked).ToArray(), item));
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        Color textColor = _engine.Look.Menus.TextColor;
        string count = $"{Items.Count(IsUnlocked)} / {Items.Count}";
        float countLeft = DioramaEngine.StageSize.X - SideMargin - _headingFont.MeasureString(count).X;

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        _background.Draw(spriteBatch);
        spriteBatch.DrawString(_headingFont, _showsEndings ? "Endings" : "Gallery", new Vector2(SideMargin, HeadingTop), textColor);
        spriteBatch.DrawString(_headingFont, count, new Vector2(countLeft, HeadingTop), textColor);

        if (_showsEndings)
            DrawEndings(spriteBatch, textColor);
        else
            DrawImages(spriteBatch);

        spriteBatch.End();

        if (_page > 0)
            DrawButton(spriteBatch, _previous);

        if (_page < PageCount - 1)
            DrawButton(spriteBatch, _next);

        if (HasBoth)
            DrawButton(spriteBatch, SwitchButton);

        DrawButton(spriteBatch, _back);
    }

    public void Show(bool showsEndings, int page)
    {
        _showsEndings = showsEndings;
        _page = Math.Clamp(page, 0, PageCount - 1);
        LoadThumbnails();
    }

    public override void Dispose()
    {
        foreach (Texture2D thumbnail in _thumbnails.Values)
            thumbnail.Dispose();

        _background.Dispose();
        _card.Dispose();
        _hoveredCard.Dispose();

        foreach (Button button in new[] { _previous, _back, _next, _showImages, _showEndings })
            button.Dispose();
    }

    private Button SwitchButton => _showsEndings ? _showImages : _showEndings;

    private bool IsUnlocked(GalleryItem item)
    {
        GalleryProgress progress = _engine.GalleryProgress;
        return (_gallery.Endings.Contains(item) && _showsEndings ? progress.Endings : progress.Images).Contains(item.Name);
    }

    private void LoadThumbnails()
    {
        if (_showsEndings)
            return;

        foreach (GalleryItem item in VisibleItems.Where(item => IsUnlocked(item) && !_thumbnails.ContainsKey(item.Name)))
            _thumbnails.Add(item.Name, _engine.Textures.LoadThumbnail(item.Name, ImageSize));
    }

    private void DrawImages(SpriteBatch spriteBatch)
    {
        GalleryItem hovered = FindHovered();
        InterfaceLook look = _engine.Look;

        foreach ((GalleryItem item, Rectangle area) in GetCards())
        {
            bool isHovered = item == hovered;
            Color color = isHovered ? look.HoveredButtons.TextColor : look.Buttons.TextColor;
            (isHovered ? _hoveredCard : _card).Draw(
                spriteBatch, area.Location, look.Buttons.GetTint(isHovered, look.HoveredButtons));

            if (_thumbnails.TryGetValue(item.Name, out Texture2D thumbnail))
            {
                var imageArea = new Rectangle(area.Location + new Point(CardPadding, _imageTop), ImageSize);
                spriteBatch.Draw(thumbnail, imageArea, Color.White);

                if (item.Title is not null)
                    DrawCentered(spriteBatch, _titleFont, item.Title, area.Center.X, imageArea.Bottom + 12, color);
            }
            else
            {
                DrawCentered(spriteBatch, _headingFont, LockedTitle, area.Center.X, area.Center.Y - 30, color * 0.5f);
            }
        }
    }

    private void DrawEndings(SpriteBatch spriteBatch, Color textColor)
    {
        int y = ListTop;

        foreach (GalleryItem ending in VisibleItems)
        {
            bool isUnlocked = IsUnlocked(ending);
            string title = isUnlocked ? ending.Title : LockedTitle;
            DrawCentered(spriteBatch, _endingFont, title, DioramaEngine.StageSize.X / 2, y, textColor * (isUnlocked ? 1f : 0.4f));
            y += EndingHeight;
        }
    }

    private IEnumerable<(GalleryItem Item, Rectangle Area)> GetCards()
    {
        return VisibleItems.Select((item, index) => (item, new Rectangle(
            SideMargin + index % Columns * (CardSize.X + CardSpacing),
            ListTop + index / Columns * (CardSize.Y + CardSpacing),
            CardSize.X,
            CardSize.Y
        )));
    }

    private GalleryItem FindHovered()
    {
        return GetCards().FirstOrDefault(card => card.Area.Contains(_mousePosition) && IsUnlocked(card.Item)).Item;
    }

    private Button CreateButton(string text, int x)
    {
        var layout = new TextLayout(_engine.Fonts, FooterSize, StyledText.Plain(text), FooterButtonWidth);
        int height = Button.GetSize(layout).Y;
        int y = text is "Images" or "Endings" ? HeadingTop - 10 : FooterTop;

        return new Button(_engine, layout, new Rectangle(x, y, FooterButtonWidth, height));
    }

    private void DrawButton(SpriteBatch spriteBatch, Button button)
    {
        button.Draw(spriteBatch, button.Area.Contains(_mousePosition));
    }

    private static bool IsClicked(Button button, PlayerInput input)
    {
        return input.IsClicked && button.Area.Contains(input.MousePosition);
    }

    private static void DrawCentered(SpriteBatch spriteBatch, SpriteFontBase font, string text, int centerX, int y, Color color)
    {
        float x = MathF.Floor(centerX - font.MeasureString(text).X / 2f);
        spriteBatch.DrawString(font, text, new Vector2(x, y), color);
    }
}
