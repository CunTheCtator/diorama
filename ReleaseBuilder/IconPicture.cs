using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Diorama.ReleaseBuilder;

public sealed record IconPicture(Picture Picture)
{
    public int Size => Math.Max(Picture.Width, Picture.Height);

    public static IconPicture LoadDefault() => new(Picture.Read(EmbeddedFile.Read("Icon.bmp")));

    public IReadOnlyList<Color> GetPixels(int size)
    {
        return IconImage.FitToSquare(Picture.Pixels, Picture.Width, Picture.Height, size);
    }
}
