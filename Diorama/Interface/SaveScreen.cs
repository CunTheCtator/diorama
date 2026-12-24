using System;
using System.Collections.Generic;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class SaveScreen : Screen
{
    private const int Columns = 3;
    private const int CardsPerPage = 6;
    private const int CardSpacing = 40;
    private const int CardsTop = 120;
    private const int HeadingTop = 40;
    private const int FooterTop = 980;
    private const int FooterButtonWidth = 300;
    private const float HeadingSize = 48f;
    private const float FooterSize = 32f;
    private const float CardTextSize = 24f;

    private static readonly int SideMargin =
        (DioramaEngine.StageSize.X - SaveCard.Size.X * Columns - CardSpacing * (Columns - 1)) / 2;

    private readonly DioramaEngine _engine;
    private readonly bool _isSaving;
    private readonly SpriteFontBase _headingFont;
    private readonly SpriteFontBase _cardFont;
    private readonly MenuBackground _background;
    private readonly Panel _cardPanel;
    private readonly Panel _hoveredCardPanel;
    private readonly Button _previous;
    private readonly Button _back;
    private readonly Button _next;
    private readonly List<SaveCard> _cards = new();

    private IReadOnlyList<SaveSlot> _slots;
    private Point _mousePosition;
    private int _page;

    private Color TextColor => _engine.Look.Menus.TextColor;
    private int PageCount => Math.Max(1, (_slots.Count + CardsPerPage - 1) / CardsPerPage);

    public override bool CanPause => false;

    public SaveScreen(DioramaEngine engine, bool isSaving)
    {
        _engine = engine;
        _isSaving = isSaving;
        _headingFont = engine.Fonts.GetFont(HeadingSize);
        _cardFont = engine.Fonts.GetFont(CardTextSize);
        _slots = GetSlots();

        _background = new MenuBackground(engine);
        _cardPanel = new Panel(engine, engine.Look.Buttons.Panel, SaveCard.Size);
        _hoveredCardPanel = new Panel(engine, engine.Look.HoveredButtons.Panel, SaveCard.Size);

        int stageWidth = DioramaEngine.StageSize.X;
        _previous = CreateFooterButton("Previous", SideMargin);
        _back = CreateFooterButton("Back", (stageWidth - FooterButtonWidth) / 2);
        _next = CreateFooterButton("Next", stageWidth - SideMargin - FooterButtonWidth);

        ShowPage(0);
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        _mousePosition = input.MousePosition;

        if (input.IsPressed(Keys.Escape) || IsClicked(_back, input))
            Finish();
        else if (input.ScrollDirection > 0 || IsClicked(_previous, input))
            ShowPage(_page - 1);
        else if (input.ScrollDirection < 0 || IsClicked(_next, input))
            ShowPage(_page + 1);
        else if (input.IsClicked && _cards.Find(card => card.Contains(_mousePosition)) is SaveCard clicked)
            Pick(clicked);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        _background.Draw(spriteBatch);
        spriteBatch.DrawString(_headingFont, _isSaving ? "Save" : "Load", new Vector2(SideMargin, HeadingTop), TextColor);

        if (_slots.Count == 0)
            DrawCentered(spriteBatch, "No saves yet", DioramaEngine.StageSize.Y / 2f);

        foreach (SaveCard card in _cards)
        {
            bool isHovered = card.Contains(_mousePosition) && !card.IsOverDelete(_mousePosition);
            Color tint = _engine.Look.Buttons.GetTint(isHovered, _engine.Look.HoveredButtons);
            card.Draw(spriteBatch, isHovered ? _hoveredCardPanel : _cardPanel, tint, _mousePosition);
        }

        if (PageCount > 1)
        {
            string text = $"{_page + 1} / {PageCount}";
            float x = DioramaEngine.StageSize.X - SideMargin - _headingFont.MeasureString(text).X;
            spriteBatch.DrawString(_headingFont, text, new Vector2(x, HeadingTop), TextColor);
        }

        spriteBatch.End();

        if (_page > 0)
            DrawButton(spriteBatch, _previous);

        if (_page < PageCount - 1)
            DrawButton(spriteBatch, _next);

        DrawButton(spriteBatch, _back);
    }

    public override void Dispose()
    {
        ClearCards();
        _background.Dispose();
        _cardPanel.Dispose();
        _hoveredCardPanel.Dispose();
        _previous.Dispose();
        _back.Dispose();
        _next.Dispose();
    }

    private void Pick(SaveCard card)
    {
        SaveSlot slot = card.Slot;

        if (card.IsOverDelete(_mousePosition))
            Confirm($"Delete {slot.Description}?", "Delete", () => _engine.DeleteSave(slot.Name));
        else if (!_isSaving)
            _engine.LoadSave(slot.Name);
        else if (slot is null)
            SaveNew();
        else
            Confirm($"Overwrite {slot.Description}?", "Overwrite", () => _engine.Save(slot.Name));
    }

    private void SaveNew()
    {
        _engine.SaveNew();
        Refresh();
    }

    private void Confirm(string question, string confirmText, Action action)
    {
        _engine.PushScreen(new ConfirmScreen(_engine, question, confirmText, () =>
        {
            action();
            Refresh();
        }));
    }

    private void Refresh()
    {
        _slots = GetSlots();
        ShowPage(_page);
    }

    private IReadOnlyList<SaveSlot> GetSlots()
    {
        IReadOnlyList<SaveSlot> slots = _engine.GetSaves();
        return _isSaving ? slots.Where(slot => !slot.IsQuicksave && !slot.IsAutosave).Prepend(null).ToArray() : slots;
    }

    private void ShowPage(int page)
    {
        ClearCards();
        _page = Math.Clamp(page, 0, PageCount - 1);

        foreach (SaveSlot slot in _slots.Skip(_page * CardsPerPage).Take(CardsPerPage))
        {
            int column = _cards.Count % Columns;
            int row = _cards.Count / Columns;
            var position = new Point(
                SideMargin + column * (SaveCard.Size.X + CardSpacing),
                CardsTop + row * (SaveCard.Size.Y + CardSpacing)
            );
            string imagePath = slot is null ? null : _engine.Saves.GetThumbnailPath(slot.Name);

            _cards.Add(new SaveCard(_engine, _cardFont, slot, imagePath, position));
        }
    }

    private void ClearCards()
    {
        foreach (SaveCard card in _cards)
            card.Dispose();

        _cards.Clear();
    }

    private Button CreateFooterButton(string text, int x)
    {
        var layout = new TextLayout(_engine.Fonts, FooterSize, StyledText.Plain(text), FooterButtonWidth);
        return new Button(
            _engine,
            layout,
            new Rectangle(x, FooterTop, FooterButtonWidth, Button.GetSize(layout).Y)
        );
    }

    private void DrawButton(SpriteBatch spriteBatch, Button button)
    {
        button.Draw(spriteBatch, button.Area.Contains(_mousePosition));
    }

    private void DrawCentered(SpriteBatch spriteBatch, string text, float y)
    {
        float x = (DioramaEngine.StageSize.X - _headingFont.MeasureString(text).X) / 2f;
        spriteBatch.DrawString(_headingFont, text, new Vector2(x, y), TextColor);
    }

    private static bool IsClicked(Button button, PlayerInput input)
    {
        return input.IsClicked && button.Area.Contains(input.MousePosition);
    }
}
