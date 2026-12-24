using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class MacVolume
{
    public const uint Root = 2;
    public const int SectorSize = 512;

    private const int BlockSize = 4096;
    private const int CatalogNodeSize = 8192;
    private const int HeaderOffset = 1024;
    private const int FolderMode = 0x41ED;
    private const int FileMode = 0x81A4;
    private const int ProgramMode = 0x81ED;
    private const int LinkMode = 0xA1ED;
    private const int HasCustomIcon = 0x0400;
    private const int IsInvisible = 0x4000;
    private const int BinaryComparison = 0xBC;
    private const uint FirstId = 16;
    private const uint BigKeys = 2;
    private const uint VariableIndexKeys = 4;
    private const uint UnmountedCleanly = 0x100;
    private const uint OwnerId = 501;
    private const uint GroupId = 20;
    private const uint TextEncoding = 0;
    private const int ExtentCount = 8;

    private readonly List<VolumeEntry> _entries = new();
    private readonly string _name;

    public uint Date { get; }

    public MacVolume(string name, DateTime date)
    {
        _name = MacFileName.Decompose(name);
        Date = (uint)(date - new DateTime(1904, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        _entries.Add(new VolumeEntry(Root, 1, _name, FolderMode) { IsFolder = true, FinderFlags = HasCustomIcon });
    }

    public uint AddFolder(uint parent, string name)
    {
        return Add(parent, name, FolderMode, entry => entry with
        {
            IsFolder = true,
            FinderFlags = GetFlags(name)
        });
    }

    public uint AddFile(uint parent, string name, byte[] content, bool isProgram = false)
    {
        return Add(parent, name, isProgram ? ProgramMode : FileMode, entry => entry with
        {
            Content = content,
            FinderFlags = GetFlags(name)
        });
    }

    public uint AddLink(uint parent, string name, string target)
    {
        return Add(parent, name, LinkMode, entry => entry with
        {
            Content = Encoding.UTF8.GetBytes(target),
            Type = "slnk",
            Creator = "rhap"
        });
    }

    public void AddFiles(IEnumerable<PackedFile> files)
    {
        var folders = new Dictionary<string, uint> { [""] = Root };

        foreach (PackedFile file in files)
        {
            string[] parts = file.Path.Split('/');
            string path = "";

            foreach (string part in parts[..^1])
            {
                uint parent = folders[path];
                path += part + "/";

                if (!folders.ContainsKey(path))
                    folders.Add(path, AddFolder(parent, part));
            }

            AddFile(folders[path], parts[^1], file.Content, file.IsProgram);
        }
    }

    public DiskContent Create()
    {
        VolumeEntry[] entries = _entries.ToArray();
        int catalogBlocks = CountBlocks(CreateCatalog(entries).Length);
        byte[] extents = new BTree(BlockSize, 10, 0, BigKeys).Create(Array.Empty<BTreeRecord>());
        long fileBlocks = entries.Sum(entry => (long)CountBlocks(entry.Content.Length));
        long blocksWithoutMap = 1 + CountBlocks(extents.Length) + catalogBlocks + fileBlocks + 1;
        int mapBlocks = 1;

        while ((long)mapBlocks * BlockSize * 8 < blocksWithoutMap + mapBlocks)
            mapBlocks++;

        uint totalBlocks = checked((uint)(blocksWithoutMap + mapBlocks));
        uint extentsStart = 1 + (uint)mapBlocks;
        uint catalogStart = extentsStart + (uint)CountBlocks(extents.Length);
        uint nextBlock = catalogStart + (uint)catalogBlocks;

        for (int index = 0; index < entries.Length; index++)
        {
            entries[index] = entries[index] with { FirstBlock = nextBlock };
            nextBlock += (uint)CountBlocks(entries[index].Content.Length);
        }

        byte[] catalog = CreateCatalog(entries);
        byte[] header = CreateHeader(totalBlocks, mapBlocks, extentsStart, extents.Length, catalogStart, catalog.Length);
        long size = (long)totalBlocks * BlockSize;
        var parts = new List<DiskPart>
        {
            new(HeaderOffset, header),
            new(BlockSize, CreateBlockMap(totalBlocks, mapBlocks)),
            new((long)extentsStart * BlockSize, extents),
            new((long)catalogStart * BlockSize, catalog)
        };

        parts.AddRange(entries
            .Where(entry => entry.Content.Length > 0)
            .Select(entry => new DiskPart((long)entry.FirstBlock * BlockSize, entry.Content)));
        parts.Add(new DiskPart(size - HeaderOffset, header));
        return new DiskContent(size, parts);
    }

    private uint Add(uint parent, string name, int mode, Func<VolumeEntry, VolumeEntry> complete)
    {
        uint id = FirstId + (uint)_entries.Count - 1;
        _entries.Add(complete(new VolumeEntry(id, parent, MacFileName.Decompose(name), mode)));
        return id;
    }

    private static int GetFlags(string name) => name.StartsWith('.') ? IsInvisible : 0;

    private static int CountBlocks(int length) => (int)(((long)length + BlockSize - 1) / BlockSize);

    private static byte[] CreateBlockMap(uint totalBlocks, int mapBlocks)
    {
        var map = new byte[mapBlocks * BlockSize];
        map.AsSpan(0, (int)(totalBlocks / 8)).Fill(0xFF);

        for (uint block = totalBlocks / 8 * 8; block < totalBlocks; block++)
            map[block / 8] |= (byte)(0x80 >> (int)(block % 8));

        return map;
    }

    private byte[] CreateHeader(
        uint totalBlocks, int mapBlocks, uint extentsStart, int extentsLength, uint catalogStart, int catalogLength)
    {
        BigEndianWriter writer = new BigEndianWriter()
            .Ascii("HX")
            .Short(5)
            .Int(UnmountedCleanly)
            .Ascii("10.0")
            .Int(0)
            .Int(Date)
            .Int(Date)
            .Int(0)
            .Int(Date)
            .Int((uint)_entries.Count(entry => !entry.IsFolder))
            .Int((uint)_entries.Count(entry => entry.IsFolder) - 1)
            .Int(BlockSize)
            .Int(totalBlocks)
            .Int(0)
            .Int(0)
            .Int(BlockSize * 16)
            .Int(BlockSize * 16)
            .Int(FirstId + (uint)_entries.Count - 1)
            .Int(1)
            .Long(1)
            .Int(0)
            .Int(0)
            .Int(Root)
            .Zeros(20);

        WriteFork(writer, mapBlocks * BlockSize, 1);
        WriteFork(writer, extentsLength, extentsStart);
        WriteFork(writer, catalogLength, catalogStart);
        WriteFork(writer, 0, 0);
        WriteFork(writer, 0, 0);
        return writer.ToArray();
    }

    private byte[] CreateCatalog(IReadOnlyList<VolumeEntry> entries)
    {
        ILookup<uint, VolumeEntry> children = entries.ToLookup(entry => entry.Parent);

        BTreeRecord[] records = entries
            .Select(entry => (entry.Parent, entry.Name, Content: entry.IsFolder ? CreateFolder(entry, children) : CreateFile(entry)))
            .Concat(entries.Select(entry => (Parent: entry.Id, Name: "", Content: CreateThread(entry))))
            .OrderBy(record => record.Parent)
            .ThenBy(record => record.Name, StringComparer.Ordinal)
            .Select(record => new BTreeRecord(CreateKey(record.Parent, record.Name), record.Content))
            .ToArray();

        return new BTree(CatalogNodeSize, 516, BinaryComparison, BigKeys | VariableIndexKeys).Create(records);
    }

    private static byte[] CreateKey(uint parent, string name)
    {
        return new BigEndianWriter().Short(6 + name.Length * 2).Int(parent).Short(name.Length).Utf16(name).ToArray();
    }

    private static byte[] CreateThread(VolumeEntry entry)
    {
        return new BigEndianWriter()
            .Short(entry.IsFolder ? 3 : 4)
            .Short(0)
            .Int(entry.Parent)
            .Short(entry.Name.Length)
            .Utf16(entry.Name)
            .ToArray();
    }

    private byte[] CreateFolder(VolumeEntry entry, ILookup<uint, VolumeEntry> children)
    {
        BigEndianWriter writer = new BigEndianWriter()
            .Short(1)
            .Short(0x10)
            .Int((uint)children[entry.Id].Count())
            .Int(entry.Id);

        WriteDatesAndOwner(writer, entry, 0);
        return writer
            .Zeros(8)
            .Short(entry.FinderFlags)
            .Zeros(22)
            .Int(TextEncoding)
            .Int((uint)children[entry.Id].Count(child => child.IsFolder))
            .ToArray();
    }

    private byte[] CreateFile(VolumeEntry entry)
    {
        BigEndianWriter writer = new BigEndianWriter().Short(2).Short(2).Int(0).Int(entry.Id);
        WriteDatesAndOwner(writer, entry, 1);

        writer
            .Ascii(entry.Type ?? "\0\0\0\0")
            .Ascii(entry.Creator ?? "\0\0\0\0")
            .Short(entry.FinderFlags)
            .Zeros(22)
            .Int(TextEncoding)
            .Int(0);
        WriteFork(writer, entry.Content.Length, entry.FirstBlock);
        WriteFork(writer, 0, 0);
        return writer.ToArray();
    }

    private void WriteDatesAndOwner(BigEndianWriter writer, VolumeEntry entry, uint linkCount)
    {
        writer
            .Int(Date)
            .Int(Date)
            .Int(Date)
            .Int(Date)
            .Int(0)
            .Int(OwnerId)
            .Int(GroupId)
            .Short(0)
            .Short(entry.Mode)
            .Int(linkCount);
    }

    private static void WriteFork(BigEndianWriter writer, int length, uint firstBlock)
    {
        uint blocks = (uint)CountBlocks(length);

        writer
            .Long((ulong)length)
            .Int(0)
            .Int(blocks)
            .Int(blocks > 0 ? firstBlock : 0)
            .Int(blocks)
            .Zeros((ExtentCount - 1) * 8);
    }
}
