using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class PackagePayload
{
    private const string EndName = "TRAILER!!!";

    public static byte[] Create(IReadOnlyList<PackageEntry> entries, uint date)
    {
        using var stream = new MemoryStream();

        using (var compressed = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (int index = 0; index < entries.Count; index++)
                WriteEntry(compressed, entries[index], index + 1, date);

            WriteEntry(compressed, new PackageEntry(EndName, 0, 0, null), 0, 0);
        }

        return stream.ToArray();
    }

    private static void WriteEntry(Stream stream, PackageEntry entry, int number, uint date)
    {
        byte[] name = Encoding.UTF8.GetBytes(entry.Path + "\0");
        string header = string.Concat(
            "070707",
            Octal(0, 6), Octal(number, 6), Octal(entry.Mode, 6), Octal(0, 6), Octal(entry.Group, 6), Octal(1, 6), Octal(0, 6),
            Octal(date, 11), Octal(name.Length, 6), Octal(entry.Size, 11));

        stream.Write(Encoding.ASCII.GetBytes(header));
        stream.Write(name);
        stream.Write(entry.Content ?? Array.Empty<byte>());
    }

    private static string Octal(long value, int length) => Convert.ToString(value, 8).PadLeft(length, '0');
}
