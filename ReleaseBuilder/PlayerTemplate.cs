using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace Diorama.ReleaseBuilder;

public static class PlayerTemplate
{
    public static string GetFileName(ReleasePlatform platform) => $"Player.{platform}.zip";

    public static IReadOnlyList<PackedFile> Load(ReleasePlatform platform)
    {
        byte[] template = EmbeddedFile.TryRead(Assembly.GetEntryAssembly(), GetFileName(platform));

        if (template is null)
            return Publisher.PublishPlayer(platform);

        using var archive = new ZipArchive(new MemoryStream(template));
        return archive.Entries.Select(Read).ToArray();
    }

    public static byte[] ReplaceIcon(byte[] program, byte[] icon)
    {
        byte[] result = program.ToArray();
        byte[] oldIcon = ReadIcon();

        for (int index = 0; index < IconFile.ImageCount; index++)
        {
            ReadOnlySpan<byte> oldImage = IconFile.GetImage(oldIcon, index);
            ReadOnlySpan<byte> newImage = IconFile.GetImage(icon, index);
            int offset = result.AsSpan().IndexOf(oldImage);

            if (offset < 0 || oldImage.Length != newImage.Length)
                throw new ReleaseException("The novel's icon can't be written into the exe.");

            newImage.CopyTo(result.AsSpan(offset));
        }

        return result;
    }

    public static byte[] ReadIcon() => EmbeddedFile.Read("Icon.ico");

    private static PackedFile Read(ZipArchiveEntry entry)
    {
        var content = new byte[entry.Length];
        using Stream stream = entry.Open();
        stream.ReadExactly(content);
        return new PackedFile(entry.FullName, content, Publisher.IsProgram(entry.FullName));
    }
}
