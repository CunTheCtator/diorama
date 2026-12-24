using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public static class WindowIcon
{
    private const int Size = 256;
    private const int BitsPerPixel = 32;
    private const uint Rgba32Format = 0x16762004;

    public static void Set(IntPtr window, Texture2D image)
    {
        GCHandle pixels = GCHandle.Alloc(GetPixels(image), GCHandleType.Pinned);

        try
        {
            IntPtr surface = Sdl.CreateSurface(
                pixels.AddrOfPinnedObject(), Size, Size, BitsPerPixel, Size * BitsPerPixel / 8, Rgba32Format);

            if (surface == IntPtr.Zero)
                return;

            Sdl.SetWindowIcon(window, surface);
            Sdl.FreeSurface(surface);
        }
        finally
        {
            pixels.Free();
        }
    }

    private static Color[] GetPixels(Texture2D image)
    {
        var pixels = new Color[image.Width * image.Height];
        image.GetData(pixels);
        return IconImage.FitToSquare(pixels, image.Width, image.Height, Size);
    }
}
