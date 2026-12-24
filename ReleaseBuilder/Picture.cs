using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StbImageSharp;

namespace Diorama.ReleaseBuilder;

public sealed record Picture(Color[] Pixels, int Width, int Height)
{
    public static Picture Load(GameFiles files, string relativePath)
    {
        byte[] content = files.Read(relativePath)
            ?? throw new GameFileException($"The image '{relativePath}' doesn't exist.");

        try
        {
            return Read(content);
        }
        catch (Exception)
        {
            throw new GameFileException($"The image '{relativePath}' can't be read. Is it a real PNG file?");
        }
    }

    public static Picture Read(byte[] content)
    {
        ImageResult image = ImageResult.FromMemory(content, ColorComponents.RedGreenBlueAlpha);
        Color[] pixels = Enumerable.Range(0, image.Width * image.Height)
            .Select(index => new Color(
                image.Data[index * 4],
                image.Data[index * 4 + 1],
                image.Data[index * 4 + 2],
                image.Data[index * 4 + 3]))
            .ToArray();

        return new Picture(pixels, image.Width, image.Height);
    }
}
