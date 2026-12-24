using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama.ReleaseBuilder;

public static class IconFile
{
    private const int HeaderSize = 6;
    private const int EntrySize = 16;
    private const int BitmapHeaderSize = 40;

    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    public static int ImageCount => Sizes.Length;

    public static ReadOnlySpan<byte> GetImage(byte[] icon, int index)
    {
        int entry = HeaderSize + index * EntrySize;
        return icon.AsSpan(BitConverter.ToInt32(icon, entry + 12), BitConverter.ToInt32(icon, entry + 8));
    }

    public static byte[] Create(IconPicture picture)
    {
        byte[][] bitmaps = Sizes
            .Select(size => CreateBitmap(picture.GetPixels(size), size))
            .ToArray();

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)Sizes.Length);

        int offset = HeaderSize + EntrySize * Sizes.Length;

        for (int index = 0; index < Sizes.Length; index++)
        {
            writer.Write((byte)Sizes[index]);
            writer.Write((byte)Sizes[index]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(bitmaps[index].Length);
            writer.Write(offset);
            offset += bitmaps[index].Length;
        }

        foreach (byte[] bitmap in bitmaps)
            writer.Write(bitmap);

        return stream.ToArray();
    }

    private static byte[] CreateBitmap(IReadOnlyList<Color> pixels, int size)
    {
        int maskStride = (size + 31) / 32 * 4;
        var mask = new byte[maskStride * size];

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(BitmapHeaderSize);
        writer.Write(size);
        writer.Write(size * 2);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(0);
        writer.Write(size * size * 4 + mask.Length);
        writer.Write(new byte[16]);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color pixel = pixels[(size - 1 - y) * size + x];
                writer.Write(new[] { pixel.B, pixel.G, pixel.R, pixel.A });

                if (pixel.A == 0)
                    mask[y * maskStride + x / 8] |= (byte)(0x80 >> (x % 8));
            }
        }

        writer.Write(mask);
        return stream.ToArray();
    }
}
