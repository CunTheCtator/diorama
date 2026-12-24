using System;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama;

public static class HexColor
{
    public const string Expected = "a color, like #4a7fb5";

    public static Color? Parse(string text)
    {
        if (text.Length != 7 || text[0] != '#' || !text.Skip(1).All(char.IsAsciiHexDigit))
            return null;

        int rgb = int.Parse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Color((rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff);
    }
}
