using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class XarFile
{
    private const int HeaderSize = 28;
    private const int Sha1 = 1;

    public static void Write(string path, IReadOnlyList<PackedFile> files)
    {
        byte[] list = Encoding.UTF8.GetBytes(CreateList(files));
        byte[] compressedList = Compress(list);

        using FileStream stream = File.Create(path);
        stream.Write(new BigEndianWriter()
            .Ascii("xar!").Short(HeaderSize).Short(1)
            .Long((ulong)compressedList.Length).Long((ulong)list.Length)
            .Int(Sha1)
            .ToArray());
        stream.Write(compressedList);
        stream.Write(SHA1.HashData(compressedList));

        foreach (PackedFile file in files)
            stream.Write(file.Content);
    }

    private static string CreateList(IReadOnlyList<PackedFile> files)
    {
        var text = new StringBuilder($"""
            <?xml version="1.0" encoding="UTF-8"?>
            <xar><toc>
            <checksum style="sha1"><size>{SHA1.HashSizeInBytes}</size><offset>0</offset></checksum>
            <creation-time>{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}</creation-time>

            """);
        long offset = SHA1.HashSizeInBytes;
        int number = 0;

        foreach (IGrouping<string, PackedFile> folder in files.GroupBy(file => Path.GetDirectoryName(file.Path)))
        {
            if (folder.Key.Length > 0)
                text.Append($"<file id=\"{++number}\"><name>{folder.Key}</name><type>directory</type><mode>0755</mode>\n");

            foreach (PackedFile file in folder)
            {
                string hash = Convert.ToHexStringLower(SHA1.HashData(file.Content));
                text.Append($"<file id=\"{++number}\"><name>{Path.GetFileName(file.Path)}</name><type>file</type><mode>0644</mode><data>");
                text.Append($"<archived-checksum style=\"sha1\">{hash}</archived-checksum><extracted-checksum style=\"sha1\">{hash}</extracted-checksum>");
                text.Append($"<encoding style=\"application/octet-stream\"/><size>{file.Content.Length}</size><offset>{offset}</offset>");
                text.Append($"<length>{file.Content.Length}</length></data></file>\n");
                offset += file.Content.Length;
            }

            if (folder.Key.Length > 0)
                text.Append("</file>\n");
        }

        return text.Append("</toc></xar>\n").ToString().Replace("\r\n", "\n");
    }

    private static byte[] Compress(byte[] content)
    {
        using var stream = new MemoryStream();

        using (var compressed = new ZLibStream(stream, CompressionLevel.Optimal, leaveOpen: true))
            compressed.Write(content);

        return stream.ToArray();
    }
}
