using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record DialogueBoxLook(
    PanelLook Panel,
    Color TextColor,
    bool HasShadow,
    int Left,
    int Right,
    int Bottom,
    int Lines,
    int HorizontalPadding,
    int VerticalPadding
)
{
    private static readonly PanelLook DefaultPanel = new() { Opacity = 0.82f, Corner = 30f };

    public static DialogueBoxLook From(SettingsBlock block)
    {
        block.CheckKeys(PanelLook.Keys.Concat(new[]
        {
            "textColor", "shadow", "left", "right", "bottom", "lines", "horizontalPadding", "verticalPadding"
        }).ToArray());

        return new DialogueBoxLook(
            PanelLook.From(block, DefaultPanel),
            block.GetColor("textColor", MenuLook.DefaultTextColor),
            block.GetBool("shadow", true),
            (int)block.GetNumber("left", 140f),
            (int)block.GetNumber("right", 140f),
            (int)block.GetNumber("bottom", 44f),
            (int)block.GetPositiveNumber("lines", 4f),
            (int)block.GetNumber("horizontalPadding", 64f),
            (int)block.GetNumber("verticalPadding", 46f)
        );
    }
}
