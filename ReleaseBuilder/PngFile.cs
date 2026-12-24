using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;

namespace Diorama.ReleaseBuilder;

public static class PngFile
{
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    public static byte[] Create(IReadOnlyList<Color> pixels, int size)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, size);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), size);
        header[8] = 8;
        header[9] = 6;

        using var stream = new MemoryStream();
        stream.Write(Signature);
        WriteChunk(stream, "IHDR", header);
        WriteChunk(stream, "IDAT", Compress(pixels, size));
        WriteChunk(stream, "IEND", Array.Empty<byte>());
        return stream.ToArray();
    }

    private static byte[] Compress(IReadOnlyList<Color> pixels, int size)
    {
        using var stream = new MemoryStream();

        using (var compressed = new ZLibStream(stream, CompressionLevel.SmallestSize))
        {
            for (int y = 0; y < size; y++)
            {
                compressed.WriteByte(0);

                for (int x = 0; x < size; x++)
                {
                    Color pixel = pixels[y * size + x];
                    compressed.Write(new[] { pixel.R, pixel.G, pixel.B, pixel.A });
                }
            }
        }

        return stream.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] content)
    {
        byte[] body = Encoding.ASCII.GetBytes(type).Concat(content).ToArray();
        var number = new byte[4];

        BinaryPrimitives.WriteInt32BigEndian(number, content.Length);
        stream.Write(number);
        stream.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(number, Checksum.Of(body));
        stream.Write(number);
    }
}
