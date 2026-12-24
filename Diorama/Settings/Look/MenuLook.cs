using System;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record MenuLook(
    Color Color,
    Color BottomColor,
    string Image,
    Color TextColor,
    Color AccentColor,
    Color ShadeColor,
    LookPosition TitleButtons
)
{
    private const float ReadableDifference = 0.45f;

    public static readonly Color DefaultTextColor = new(245, 243, 238);

    private static readonly Color DarkTextColor = new(24, 22, 32);

    public Color ShadeTextColor
    {
        get
        {
            if (Math.Abs(Brightness.Of(TextColor) - Brightness.Of(ShadeColor)) >= ReadableDifference)
                return TextColor;

            return Brightness.Of(ShadeColor) < 0.5f ? DefaultTextColor : DarkTextColor;
        }
    }

    public static MenuLook From(SettingsBlock block)
    {
        block.CheckKeys("color", "bottomColor", "image", "textColor", "accentColor", "shadeColor", "titleButtons");
        Color color = block.GetColor("color", new Color(38, 40, 64));

        return new MenuLook(
            color,
            block.GetColor("bottomColor", block.Has("color") ? color : new Color(14, 14, 28)),
            block.GetText("image", null),
            block.GetColor("textColor", DefaultTextColor),
            block.GetColor("accentColor", new Color(255, 214, 102)),
            block.GetColor("shadeColor", Color.Black),
            block.GetAlignment("titleButtons", LookPosition.Center)
        );
    }
}
