using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record NamePlateLook(
    PanelLook Panel,
    bool UsesCharacterColor,
    bool UsesCharacterBorder,
    Color? TextColor,
    bool ColorsText,
    LookPosition Position,
    float Overlap
)
{
    private const string CharacterTextColor = "character";

    private static readonly PanelLook DefaultPanel = new()
    {
        Opacity = 1f,
        BottomOpacity = 1f,
        BorderOpacity = 1f,
        Corner = PanelLook.FullyRound
    };

    public static NamePlateLook From(SettingsBlock block)
    {
        block.CheckKeys(PanelLook.Keys.Concat(new[] { "textColor", "position", "overlap" }).ToArray());
        bool colorsText = block.GetText("textColor", null) == CharacterTextColor;

        return new NamePlateLook(
            PanelLook.From(block, DefaultPanel),
            !block.Has("color"),
            !block.Has("border") && !block.Has("color"),
            colorsText || !block.Has("textColor") ? null : block.GetColor("textColor", default),
            colorsText,
            block.GetAlignment("position", LookPosition.Left),
            block.GetFraction("overlap", 0.4f)
        );
    }

    public PanelLook GetPanel(Color characterColor)
    {
        if (!UsesCharacterColor)
            return Panel;

        return Panel with
        {
            Color = Color.Lerp(characterColor, Color.White, 0.12f),
            BottomColor = Color.Lerp(characterColor, Color.Black, 0.12f),
            BorderColor = UsesCharacterBorder ? Color.Lerp(characterColor, Color.White, 0.55f) : Panel.BorderColor
        };
    }
}
