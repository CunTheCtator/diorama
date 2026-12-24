using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class ImageScreen : Screen
{
    private readonly DioramaEngine _engine;
    private readonly IReadOnlyList<GalleryItem> _items;

    private int _index;
    private Texture2D _image;

    public override bool CanPause => false;

    public ImageScreen(DioramaEngine engine, IReadOnlyList<GalleryItem> items, GalleryItem shown)
    {
        _engine = engine;
        _items = items;
        Show(items.ToList().IndexOf(shown));
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        if (input.IsPressed(Keys.Escape) || input.IsClicked)
            Finish();
        else if (input.IsPressed(Keys.Right) || input.ScrollDirection < 0)
            Show(_index + 1);
        else if (input.IsPressed(Keys.Left) || input.ScrollDirection > 0)
            Show(_index - 1);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        Point stage = DioramaEngine.StageSize;
        float scale = Math.Min(stage.X / (float)_image.Width, stage.Y / (float)_image.Height);
        var size = new Point((int)MathF.Round(_image.Width * scale), (int)MathF.Round(_image.Height * scale));
        var area = new Rectangle(new Point((stage.X - size.X) / 2, (stage.Y - size.Y) / 2), size);

        _engine.GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(blendState: StageBlend.State, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_image, area, Color.White);
        spriteBatch.End();
    }

    private void Show(int index)
    {
        _index = Math.Clamp(index, 0, _items.Count - 1);
        _image = _engine.Textures.Get(_items[_index].Name);
    }
}
