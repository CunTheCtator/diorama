using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record ButtonLook(PanelLook Panel, Color TextColor)
{
    private const float HoverLightness = 0.2f;

    private static readonly Color DimmedImage = new(205, 205, 205);
    private static readonly PanelLook DefaultHoveredPanel = new()
    {
        Color = new Color(92, 98, 158),
        BottomColor = new Color(58, 62, 112),
        Opacity = 0.95f,
        BottomOpacity = 0.97f,
        BorderOpacity = 0.9f
    };

    public static ButtonLook From(SettingsBlock block)
    {
        CheckKeys(block);
        return new ButtonLook(PanelLook.From(block, new PanelLook()), block.GetColor("textColor", MenuLook.DefaultTextColor));
    }

    public static ButtonLook HoveredFrom(SettingsBlock block, SettingsBlock normalBlock, ButtonLook normal)
    {
        CheckKeys(block);

        PanelLook defaults = normalBlock.Has("color") || normalBlock.Has("image")
            ? normal.Panel.Lighten(HoverLightness)
            : DefaultHoveredPanel with
            {
                Corner = normal.Panel.Corner,
                BorderWidth = normal.Panel.BorderWidth,
                BorderColor = normal.Panel.BorderColor
            };

        return new ButtonLook(PanelLook.From(block, defaults), block.GetColor("textColor", normal.TextColor));
    }

    public Color GetTint(bool isHovered, ButtonLook hoveredLook)
    {
        bool sharesImage = Panel.Image is not null && Panel.Image == hoveredLook.Panel.Image;
        return sharesImage && !isHovered ? DimmedImage : Color.White;
    }

    private static void CheckKeys(SettingsBlock block)
    {
        block.CheckKeys(PanelLook.Keys.Append("textColor").ToArray());
    }
}
