using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class MacIcon
{
    private const int HeaderSize = 8;
    private const int AlwaysIncludedSize = 256;

    private static readonly (string Type, int Size)[] Images =
    {
        ("ic11", 32), ("ic12", 64), ("ic07", 128), ("ic08", 256), ("ic13", 256), ("ic09", 512), ("ic10", 1024)
    };

    public static byte[] Create(IconPicture picture)
    {
        (string Type, byte[] Content)[] images = Images
            .Where(image => image.Size <= AlwaysIncludedSize || image.Size <= picture.Size)
            .Select(image => (image.Type, PngFile.Create(picture.GetPixels(image.Size), image.Size)))
            .ToArray();

        using var stream = new MemoryStream();
        WriteHeader(stream, "icns", images.Sum(image => HeaderSize + image.Content.Length));

        foreach ((string type, byte[] content) in images)
        {
            WriteHeader(stream, type, content.Length);
            stream.Write(content);
        }

        return stream.ToArray();
    }

    private static void WriteHeader(Stream stream, string type, int contentLength)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, HeaderSize + contentLength);
        stream.Write(Encoding.ASCII.GetBytes(type));
        stream.Write(length);
    }
}
