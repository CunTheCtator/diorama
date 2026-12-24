using Microsoft.Xna.Framework;

namespace Diorama;

public sealed record PanelLook
{
    public const float FullyRound = 1000f;

    public static readonly string[] Keys =
    {
        "color", "bottomColor", "opacity", "bottomOpacity", "border", "borderOpacity", "borderWidth", "corner", "image", "slice"
    };

    public Color Color { get; init; } = new(38, 40, 64);
    public Color BottomColor { get; init; } = new(14, 14, 28);
    public float Opacity { get; init; } = 0.86f;
    public float BottomOpacity { get; init; } = 0.94f;
    public Color BorderColor { get; init; } = Color.White;
    public float BorderOpacity { get; init; } = 0.35f;
    public float BorderWidth { get; init; } = 2f;
    public float Corner { get; init; } = 26f;
    public string Image { get; init; }
    public float Slice { get; init; }

    public static PanelLook From(SettingsBlock block, PanelLook defaults)
    {
        Color color = block.GetColor("color", defaults.Color);
        float opacity = block.GetFraction("opacity", defaults.Opacity);

        return new PanelLook
        {
            Color = color,
            BottomColor = block.GetColor("bottomColor", block.Has("color") ? color : defaults.BottomColor),
            Opacity = opacity,
            BottomOpacity = block.GetFraction("bottomOpacity", block.Has("opacity") ? opacity : defaults.BottomOpacity),
            BorderColor = block.GetColor("border", defaults.BorderColor),
            BorderOpacity = block.GetFraction("borderOpacity", block.Has("border") ? 1f : defaults.BorderOpacity),
            BorderWidth = block.GetNumber("borderWidth", defaults.BorderWidth),
            Corner = block.GetNumber("corner", defaults.Corner),
            Image = block.GetText("image", defaults.Image),
            Slice = block.GetNumber("slice", defaults.Slice)
        };
    }

    public PanelLook Lighten(float amount) => this with
    {
        Color = Color.Lerp(Color, Color.White, amount),
        BottomColor = Color.Lerp(BottomColor, Color.White, amount)
    };
}
