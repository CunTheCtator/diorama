using Microsoft.Xna.Framework;

namespace Diorama;

public static class Brightness
{
    public static float Of(Color color) => (color.R * 0.299f + color.G * 0.587f + color.B * 0.114f) / 255f;
}
