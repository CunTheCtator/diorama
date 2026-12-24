using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public static class StageBlend
{
    public static readonly BlendState State = new()
    {
        ColorSourceBlend = Blend.SourceAlpha,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.InverseSourceAlpha
    };
}
