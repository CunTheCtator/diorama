using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Panel : IDisposable
{
    private readonly Texture2D _shape;
    private readonly Texture2D _image;
    private readonly int _slice;

    public Point Size { get; }

    public Panel(DioramaEngine engine, PanelLook look, Point size)
    {
        Size = size;

        if (look.Image is not null)
        {
            _image = engine.Textures.Get(InterfaceLook.GetImagePath(engine.Aliases, look.Image));
            _slice = (int)Math.Min(look.Slice, Math.Min(_image.Width, _image.Height) / 2f);
            return;
        }

        _shape = ShapeTextures.RoundedPanel(
            engine.GraphicsDevice,
            size,
            Math.Min(look.Corner, Math.Min(size.X, size.Y) / 2f),
            look.Color * look.Opacity,
            look.BottomColor * look.BottomOpacity,
            look.BorderWidth > 0f ? look.BorderColor * look.BorderOpacity : Color.Transparent,
            look.BorderWidth > 0f ? look.BorderWidth : -1f
        );
    }

    public void Draw(SpriteBatch spriteBatch, Point position, Color color)
    {
        var area = new Rectangle(position, Size);

        if (_shape is not null)
            spriteBatch.Draw(_shape, area, color);
        else if (_slice == 0)
            spriteBatch.Draw(_image, area, color);
        else
            DrawSliced(spriteBatch, area, color);
    }

    public void Dispose() => _shape?.Dispose();

    private void DrawSliced(SpriteBatch spriteBatch, Rectangle area, Color color)
    {
        int edge = Math.Min(_slice, Math.Min(area.Width, area.Height) / 2);
        int[] targetX = { area.X, area.X + edge, area.Right - edge, area.Right };
        int[] targetY = { area.Y, area.Y + edge, area.Bottom - edge, area.Bottom };
        int[] sourceX = { 0, _slice, _image.Width - _slice, _image.Width };
        int[] sourceY = { 0, _slice, _image.Height - _slice, _image.Height };

        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                spriteBatch.Draw(
                    _image,
                    GetCell(targetX, targetY, column, row),
                    GetCell(sourceX, sourceY, column, row),
                    color
                );
            }
        }
    }

    private static Rectangle GetCell(int[] x, int[] y, int column, int row)
    {
        return new Rectangle(x[column], y[row], x[column + 1] - x[column], y[row + 1] - y[row]);
    }
}
