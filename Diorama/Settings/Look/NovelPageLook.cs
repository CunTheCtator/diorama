using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record NovelPageLook(
    Color Color,
    float Opacity,
    string Image,
    Color TextColor,
    bool HasShadow,
    int Left,
    int Right,
    int Top,
    int Bottom
)
{
    public static NovelPageLook From(SettingsBlock block)
    {
        block.CheckKeys("color", "opacity", "image", "textColor", "shadow", "left", "right", "top", "bottom");

        return new NovelPageLook(
            block.GetColor("color", Color.Black),
            block.GetFraction("opacity", block.Has("image") ? 1f : 0.68f),
            block.GetText("image", null),
            block.GetColor("textColor", MenuLook.DefaultTextColor),
            block.GetBool("shadow", true),
            (int)block.GetNumber("left", 240f),
            (int)block.GetNumber("right", 240f),
            (int)block.GetNumber("top", 100f),
            (int)block.GetNumber("bottom", 120f)
        );
    }
}
