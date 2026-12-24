using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class ArchiveFile
{
    private const UnixFileMode FileMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    private const UnixFileMode ProgramMode =
        FileMode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
    private const int RegularFile = 0x8000;
    private const int ZipEndSize = 22;
    private const int ZipEntrySize = 46;
    private const int ZipSystemOffset = 5;
    private const byte UnixSystem = 3;

    public static void WriteZip(string path, IEnumerable<PackedFile> files)
    {
        using FileStream stream = File.Create(path);

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (PackedFile file in files)
            {
                ZipArchiveEntry entry = archive.CreateEntry(file.Path, CompressionLevel.Optimal);
                entry.ExternalAttributes = (RegularFile | (int)GetMode(file)) << 16;
                using Stream content = entry.Open();
                content.Write(file.Content);
            }
        }

        MarkAsUnix(stream);
    }

    public static void WriteTar(string path, IEnumerable<PackedFile> files)
    {
        using FileStream stream = File.Create(path);
        using var compressed = new GZipStream(stream, CompressionLevel.Optimal);
        using var archive = new TarWriter(compressed, TarEntryFormat.Pax);

        foreach (PackedFile file in files)
        {
            archive.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, file.Path)
            {
                Mode = GetMode(file),
                DataStream = new MemoryStream(file.Content)
            });
        }
    }

    public static byte[] CreateSystemTar(IReadOnlyList<PackedFile> files)
    {
        using var stream = new MemoryStream();

        using (var compressed = new GZipStream(stream, CompressionLevel.Optimal))
        using (var archive = new TarWriter(compressed, TarEntryFormat.Gnu))
        {
            foreach (string folder in files.SelectMany(file => GetFolders(file.Path)).Distinct().Order(StringComparer.Ordinal))
                archive.WriteEntry(new GnuTarEntry(TarEntryType.Directory, $"./{folder}") { Mode = ProgramMode });

            foreach (PackedFile file in files)
            {
                archive.WriteEntry(new GnuTarEntry(TarEntryType.RegularFile, $"./{file.Path}")
                {
                    Mode = GetMode(file),
                    DataStream = new MemoryStream(file.Content)
                });
            }
        }

        return stream.ToArray();
    }

    public static void MakeRunnable(string path)
    {
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, ProgramMode);
    }

    public static void WriteFolder(string directory, IEnumerable<PackedFile> files)
    {
        foreach (PackedFile file in files)
        {
            string path = Path.Combine(directory, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, file.Content);

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(path, GetMode(file));
        }
    }

    public static IEnumerable<string> GetFolders(string path)
    {
        for (int index = path.IndexOf('/'); index >= 0; index = path.IndexOf('/', index + 1))
            yield return path[..(index + 1)];
    }

    private static void MarkAsUnix(FileStream stream)
    {
        var end = new byte[ZipEndSize];
        stream.Seek(-ZipEndSize, SeekOrigin.End);
        stream.ReadExactly(end);

        int count = BinaryPrimitives.ReadUInt16LittleEndian(end.AsSpan(10));
        long position = BinaryPrimitives.ReadUInt32LittleEndian(end.AsSpan(16));
        var entry = new byte[ZipEntrySize];

        for (int index = 0; index < count; index++)
        {
            stream.Position = position;
            stream.ReadExactly(entry);
            stream.Position = position + ZipSystemOffset;
            stream.WriteByte(UnixSystem);
            position += ZipEntrySize
                + BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(28))
                + BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(30))
                + BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(32));
        }
    }

    private static UnixFileMode GetMode(PackedFile file) => file.IsProgram ? ProgramMode : FileMode;
}
