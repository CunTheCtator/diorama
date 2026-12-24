using System;
using System.Globalization;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class SaveCard : IDisposable
{
    private const int Padding = 20;
    private const string DeleteText = "Delete";

    public static readonly Point Size = new(520, 390);

    private static readonly Point ImageSize = new(480, 270);

    private readonly Rectangle _area;
    private readonly Rectangle _deleteArea;
    private readonly SpriteFontBase _font;
    private readonly Color _textColor;
    private readonly Texture2D _image;
    private readonly string _title;
    private readonly string _preview;

    public SaveSlot Slot { get; }

    public SaveCard(DioramaEngine engine, SpriteFontBase font, SaveSlot slot, string imagePath, Point position)
    {
        Slot = slot;
        _font = font;
        _textColor = engine.Look.Buttons.TextColor;
        _area = new Rectangle(position, Size);

        if (slot is null)
            return;

        var deleteSize = font.MeasureString(DeleteText).ToPoint();
        _deleteArea = new Rectangle(
            _area.Right - Padding - deleteSize.X,
            _area.Y + Padding * 2 + ImageSize.Y - Padding / 2,
            deleteSize.X,
            font.LineHeight
        );

        _image = Thumbnail.Load(engine.GraphicsDevice, imagePath);
        _title = slot.Summary is null ? slot.Title : $"{slot.Title}  ·  {FormatDate(slot.Summary.SavedAt)}";
        _preview = Shorten(slot.Summary is null ? "This save can't be read" : slot.Summary.Line?.GetStyledText().Characters ?? "");
    }

    public bool Contains(Point position) => _area.Contains(position);

    public bool IsOverDelete(Point position) => Slot is not null && _deleteArea.Contains(position);

    public void Draw(SpriteBatch spriteBatch, Panel panel, Color tint, Point mousePosition)
    {
        panel.Draw(spriteBatch, _area.Location, tint);

        if (Slot is null)
        {
            Vector2 size = _font.MeasureString("New save");
            spriteBatch.DrawString(_font, "New save", _area.Center.ToVector2() - size / 2f, _textColor);
            return;
        }

        var imagePosition = new Point(_area.X + Padding, _area.Y + Padding);

        if (_image is not null)
            spriteBatch.Draw(_image, new Rectangle(imagePosition, ImageSize), Color.White);

        var textPosition = new Vector2(imagePosition.X, _deleteArea.Y);
        Color deleteColor = IsOverDelete(mousePosition) ? Color.Salmon : _textColor * 0.5f;

        spriteBatch.DrawString(_font, _title, textPosition, _textColor);
        spriteBatch.DrawString(_font, DeleteText, _deleteArea.Location.ToVector2(), deleteColor);
        spriteBatch.DrawString(_font, _preview, textPosition + new Vector2(0f, _font.LineHeight + 6f), _textColor * 0.7f);
    }

    public void Dispose() => _image?.Dispose();

    private string Shorten(string text)
    {
        text = text.ReplaceLineEndings(" ");

        if (_font.MeasureString(text).X <= ImageSize.X)
            return text;

        while (text.Length > 0 && _font.MeasureString(text + "...").X > ImageSize.X)
            text = text[..^1];

        return text.TrimEnd() + "...";
    }

    private static string FormatDate(DateTime savedAt)
    {
        return savedAt.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
    }
}
