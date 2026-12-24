using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public sealed record PackageEntry(string Path, int Mode, int Group, byte[] Content)
{
    private const int SharedFolderMode = 0x41FD;
    private const int FolderMode = 0x41ED;
    private const int ProgramMode = 0x81ED;
    private const int FileMode = 0x81A4;
    private const int AdminGroup = 80;

    public bool IsFolder => Content is null;
    public int Size => Content?.Length ?? 0;
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
    public string Parent => Path.LastIndexOf('/') is >= 0 and int index ? Path[..index] : null;

    public static IReadOnlyList<PackageEntry> Create(IReadOnlyList<PackedFile> files)
    {
        IEnumerable<PackageEntry> folders = files
            .SelectMany(file => ArchiveFile.GetFolders(file.Path))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .Select(folder => new PackageEntry("./" + folder.TrimEnd('/'), FolderMode, 0, null));

        return folders
            .Prepend(new PackageEntry(".", SharedFolderMode, AdminGroup, null))
            .Concat(files.Select(file => new PackageEntry("./" + file.Path, file.IsProgram ? ProgramMode : FileMode, 0, file.Content)))
            .ToArray();
    }
}
