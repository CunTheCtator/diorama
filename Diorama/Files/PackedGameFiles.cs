using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Diorama;

public sealed class PackedGameFiles : GameFiles
{
    public const string MacFileName = "game.zip";

    private const string Prefix = "game/";

    private readonly ZipArchive _archive;
    private readonly Dictionary<string, ZipArchiveEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    private PackedGameFiles(ZipArchive archive)
    {
        _archive = archive;

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (entry.FullName.StartsWith(Prefix, StringComparison.Ordinal))
                _entries[Normalize(entry.FullName[Prefix.Length..])] = entry;
        }
    }

    public static PackedGameFiles TryOpen(string programPath)
    {
        ZipArchive archive;

        if (!File.Exists(programPath))
            return null;

        try
        {
            archive = new ZipArchive(File.OpenRead(programPath));
        }
        catch (InvalidDataException)
        {
            return null;
        }

        var files = new PackedGameFiles(archive);

        if (files._entries.Count > 0)
            return files;

        files.Dispose();
        return null;
    }

    public static byte[] Pack(string gameDirectory, string pluginPath, byte[] program)
    {
        using var stream = new MemoryStream();
        stream.Write(program);
        Pack(gameDirectory, pluginPath, stream);
        return stream.ToArray();
    }

    private static void Pack(string gameDirectory, string pluginPath, Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);

        foreach (string path in Directory.GetFiles(gameDirectory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string name = Path.GetRelativePath(gameDirectory, path).Replace('\\', '/').Normalize();

            if (!Path.GetFileName(name).StartsWith('.') && Path.GetExtension(name) != ".cs")
                archive.CreateEntryFromFile(path, Prefix + name);
        }

        if (pluginPath is not null)
            archive.CreateEntryFromFile(pluginPath, $"{Prefix}plugins/{Path.GetFileName(pluginPath)}");
    }

    public override IEnumerable<string> GetFiles(string directory, string extension, bool isRecursive = false)
    {
        return _entries.Keys.Where(name =>
            (string.Equals(name[..Math.Max(name.LastIndexOf('/'), 0)], directory, StringComparison.OrdinalIgnoreCase)
                || isRecursive && name.StartsWith(directory + '/', StringComparison.OrdinalIgnoreCase))
            && name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    public override void Dispose() => _archive.Dispose();

    protected override bool HasFile(string name) => _entries.ContainsKey(name);

    protected override byte[] ReadFile(string name)
    {
        if (!_entries.TryGetValue(name, out ZipArchiveEntry entry))
            return null;

        using Stream stream = entry.Open();
        var content = new byte[entry.Length];
        stream.ReadExactly(content);
        return content;
    }
}
