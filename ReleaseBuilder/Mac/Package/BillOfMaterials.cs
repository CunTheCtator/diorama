using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class BillOfMaterials
{
    private const int HeaderSize = 512;
    private const int PageSize = 4096;
    private const int SmallPageSize = 128;
    private const int PageHeaderSize = 12;
    private const int FolderType = 2;
    private const int FileType = 1;
    private const int AnyProcessor = 0xF;

    private readonly List<byte[]> _blocks = new() { Array.Empty<byte>() };

    public static byte[] Create(IReadOnlyList<PackageEntry> entries, uint date) => new BillOfMaterials().Build(entries, date);

    private byte[] Build(IReadOnlyList<PackageEntry> entries, uint date)
    {
        int information = AddBlock(new BigEndianWriter().Int(1).Int((uint)entries.Count + 1).Int(0));
        int paths = AddTree(PageSize, AddPaths(entries, date));
        int links = AddTree(PageSize, Array.Empty<(int, int)>());
        int versionTree = AddTree(SmallPageSize, Array.Empty<(int, int)>());
        int versions = AddBlock(new BigEndianWriter().Int(1).Int((uint)versionTree).Int(0).Byte(0));
        int largeFiles = AddTree(PageSize, Array.Empty<(int, int)>());

        return Join(new[]
        {
            ("BomInfo", information), ("Paths", paths), ("HLIndex", links), ("VIndex", versions), ("Size64", largeFiles)
        });
    }

    private IReadOnlyList<(int Value, int Key)> AddPaths(IReadOnlyList<PackageEntry> entries, uint date)
    {
        PackageEntry[] ordered = entries
            .OrderBy(entry => entry.Path == "." ? 0 : entry.Path.Count(character => character == '/'))
            .ToArray();
        Dictionary<string, int> numbers = ordered.Select((entry, index) => (entry.Path, index)).ToDictionary(pair => pair.Path, pair => pair.index + 1);

        return ordered
            .Select(entry => (Entry: entry, Parent: entry.Parent is null ? 0 : numbers[entry.Parent]))
            .OrderBy(item => item.Parent)
            .ThenBy(item => item.Entry.Name, StringComparer.Ordinal)
            .Select(item =>
            {
                int details = AddBlock(CreateDetails(item.Entry, date));
                int value = AddBlock(new BigEndianWriter().Int((uint)numbers[item.Entry.Path]).Int((uint)details));
                int key = AddBlock(new BigEndianWriter().Int((uint)item.Parent).Bytes(Encoding.UTF8.GetBytes(item.Entry.Name)).Byte(0));
                return (value, key);
            })
            .ToArray();
    }

    private static BigEndianWriter CreateDetails(PackageEntry entry, uint date) => new BigEndianWriter()
        .Byte(entry.IsFolder ? FolderType : FileType).Byte(1)
        .Short(AnyProcessor)
        .Short(entry.Mode)
        .Int(0).Int((uint)entry.Group)
        .Int(date)
        .Int((uint)entry.Size)
        .Byte(1)
        .Int(entry.IsFolder ? 0 : UnixChecksum.Of(entry.Content))
        .Int(0);

    private int AddTree(int pageSize, IReadOnlyList<(int Value, int Key)> items)
    {
        var page = new BigEndianWriter().Short(1).Short(items.Count).Int(0).Int(0);

        foreach ((int value, int key) in items)
            page.Int((uint)value).Int((uint)key);

        int child = AddBlock(page.PadTo(Math.Max(pageSize, PageHeaderSize + items.Count * 8)));
        return AddBlock(new BigEndianWriter().Ascii("tree").Int(1).Int((uint)child).Int((uint)pageSize).Int((uint)items.Count).Byte(0));
    }

    private int AddBlock(BigEndianWriter content)
    {
        _blocks.Add(content.ToArray());
        return _blocks.Count - 1;
    }

    private byte[] Join(IReadOnlyList<(string Name, int Block)> names)
    {
        var content = new BigEndianWriter();
        var index = new BigEndianWriter().Int((uint)_blocks.Count);

        foreach (byte[] block in _blocks)
        {
            index.Int(block.Length == 0 ? 0 : (uint)(HeaderSize + content.Length)).Int((uint)block.Length);
            content.Bytes(block);
        }

        index.Zeros(20);
        var variables = new BigEndianWriter().Int((uint)names.Count);

        foreach ((string name, int block) in names)
            variables.Int((uint)block).Byte(name.Length).Ascii(name);

        uint variableStart = (uint)(HeaderSize + content.Length);

        return new BigEndianWriter()
            .Ascii("BOMStore").Int(1).Int((uint)_blocks.Count - 1)
            .Int(variableStart + (uint)variables.Length).Int((uint)index.Length)
            .Int(variableStart).Int((uint)variables.Length)
            .PadTo(HeaderSize)
            .Bytes(content.ToArray()).Bytes(variables.ToArray()).Bytes(index.ToArray())
            .ToArray();
    }
}
