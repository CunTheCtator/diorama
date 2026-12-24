using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed class CompoundFile
{
    private const int SectorSize = 512;
    private const int SmallSectorSize = 64;
    private const int SmallContentLimit = 4096;
    private const int EntrySize = 128;
    private const int NameSize = 64;
    private const int HeaderTableCount = 109;
    private const int LinksPerSector = SectorSize / 4;
    private const uint EndOfChain = 0xFFFFFFFE;
    private const uint TableSector = 0xFFFFFFFD;
    private const uint TableListSector = 0xFFFFFFFC;
    private const uint Unused = 0xFFFFFFFF;
    private const int StreamType = 2;
    private const int RootType = 5;

    private readonly MemoryStream _content = new();
    private readonly List<uint> _links = new();
    private readonly LittleEndianWriter _smallContent = new();
    private readonly List<uint> _smallLinks = new();

    public static void Write(string path, Guid kind, IEnumerable<PackedFile> streams)
    {
        using FileStream file = File.Create(path);
        new CompoundFile().Write(file, kind, streams);
    }

    private void Write(Stream file, Guid kind, IEnumerable<PackedFile> streams)
    {
        PackedFile[] ordered = streams
            .OrderBy(stream => stream.Path.Length)
            .ThenBy(stream => stream.Path.ToUpperInvariant(), StringComparer.Ordinal)
            .ToArray();
        uint[] starts = ordered.Select(stream => AddContent(stream.Content)).ToArray();
        byte[] smallContent = _smallContent.ToArray();
        uint smallStart = AddSectors(smallContent);
        byte[] smallLinks = CreateLinks(_smallLinks);
        uint smallLinkStart = AddSectors(smallLinks);
        uint directoryStart = AddSectors(CreateDirectory(kind, ordered, starts, smallStart, smallContent.Length));

        (int tableCount, int listCount) = CountTables(_links.Count);
        uint firstTable = (uint)_links.Count;
        uint firstList = firstTable + (uint)tableCount;
        _links.AddRange(Enumerable.Repeat(TableSector, tableCount));
        _links.AddRange(Enumerable.Repeat(TableListSector, listCount));
        uint[] tables = Enumerable.Range(0, tableCount).Select(index => firstTable + (uint)index).ToArray();

        file.Write(CreateHeader(
            tables, directoryStart, smallLinkStart, GetSectorCount(smallLinks.Length), listCount > 0 ? firstList : EndOfChain, listCount));
        _content.WriteTo(file);
        file.Write(CreateLinks(_links));
        file.Write(CreateTableList(tables, firstList, listCount));
    }

    private uint AddContent(byte[] content)
    {
        if (content.Length == 0)
            return EndOfChain;

        if (content.Length >= SmallContentLimit)
            return AddSectors(content);

        uint start = AddChain(_smallLinks, GetCount(content.Length, SmallSectorSize));
        _smallContent.Bytes(content).Bytes(new byte[GetPadding(content.Length, SmallSectorSize)]);
        return start;
    }

    private uint AddSectors(byte[] content)
    {
        if (content.Length == 0)
            return EndOfChain;

        uint start = AddChain(_links, GetSectorCount(content.Length));
        _content.Write(content);
        _content.Write(new byte[GetPadding(content.Length, SectorSize)]);
        return start;
    }

    private static uint AddChain(List<uint> links, int count)
    {
        uint start = (uint)links.Count;

        for (int index = 1; index < count; index++)
            links.Add(start + (uint)index);

        links.Add(EndOfChain);
        return start;
    }

    private static byte[] CreateDirectory(Guid kind, IReadOnlyList<PackedFile> streams, uint[] starts, uint smallStart, int smallLength)
    {
        var entries = new (uint Left, uint Right, bool IsRed)[streams.Count];
        int lastDepth = BitOperations.Log2((uint)streams.Count);
        uint first = Arrange(entries, 0, streams.Count, 0, lastDepth);

        var writer = new LittleEndianWriter();
        WriteEntry(writer, "Root Entry", RootType, (Unused, Unused, false), first, kind, smallStart, smallLength);

        for (int index = 0; index < streams.Count; index++)
            WriteEntry(writer, streams[index].Path, StreamType, entries[index], Unused, Guid.Empty, starts[index], streams[index].Content.Length);

        while (writer.Length % SectorSize != 0)
            writer.Bytes(new byte[NameSize + 4]).Int(Unused).Int(Unused).Int(Unused).Bytes(new byte[EntrySize - NameSize - 16]);

        return writer.ToArray();
    }

    private static uint Arrange((uint Left, uint Right, bool IsRed)[] entries, int start, int end, int depth, int lastDepth)
    {
        if (start == end)
            return Unused;

        int middle = (start + end) / 2;
        uint left = Arrange(entries, start, middle, depth + 1, lastDepth);
        uint right = Arrange(entries, middle + 1, end, depth + 1, lastDepth);
        entries[middle] = (left, right, depth > 0 && depth == lastDepth);
        return (uint)middle + 1;
    }

    private static void WriteEntry(
        LittleEndianWriter writer, string name, int type, (uint Left, uint Right, bool IsRed) place, uint child, Guid kind, uint start, int length)
    {
        byte[] nameBytes = Encoding.Unicode.GetBytes(name);

        writer
            .Bytes(nameBytes).Bytes(new byte[NameSize - nameBytes.Length])
            .Short(nameBytes.Length + 2)
            .Bytes(new[] { (byte)type, (byte)(place.IsRed ? 0 : 1) })
            .Int(place.Left).Int(place.Right).Int(child)
            .Bytes(kind.ToByteArray())
            .Bytes(new byte[20])
            .Int(start)
            .Long(length);
    }

    private static byte[] CreateHeader(
        uint[] tables, uint directoryStart, uint smallLinkStart, int smallLinkCount, uint listStart, int listCount)
    {
        var writer = new LittleEndianWriter()
            .Bytes(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 })
            .Bytes(new byte[16])
            .Short(0x3E).Short(3).Short(0xFFFE)
            .Short(BitOperations.Log2(SectorSize)).Short(BitOperations.Log2(SmallSectorSize))
            .Bytes(new byte[10])
            .Int((uint)tables.Length)
            .Int(directoryStart)
            .Int(0)
            .Int(SmallContentLimit)
            .Int(smallLinkStart).Int((uint)smallLinkCount)
            .Int(listStart).Int((uint)listCount);

        for (int index = 0; index < HeaderTableCount; index++)
            writer.Int(index < tables.Length ? tables[index] : Unused);

        return writer.ToArray();
    }

    private static byte[] CreateTableList(uint[] tables, uint firstList, int listCount)
    {
        var writer = new LittleEndianWriter();

        for (int list = 0; list < listCount; list++)
        {
            for (int index = 0; index < LinksPerSector - 1; index++)
            {
                int table = HeaderTableCount + list * (LinksPerSector - 1) + index;
                writer.Int(table < tables.Length ? tables[table] : Unused);
            }

            writer.Int(list + 1 < listCount ? firstList + (uint)list + 1 : EndOfChain);
        }

        return writer.ToArray();
    }

    private static (int Tables, int Lists) CountTables(int sectorCount)
    {
        int tables = 0;
        int lists = 0;

        while (tables * LinksPerSector < sectorCount + tables + lists)
        {
            tables++;
            lists = GetCount(Math.Max(tables - HeaderTableCount, 0), LinksPerSector - 1);
        }

        return (tables, lists);
    }

    private static byte[] CreateLinks(List<uint> links)
    {
        var writer = new LittleEndianWriter();

        foreach (uint link in links)
            writer.Int(link);

        while (writer.Length % SectorSize != 0)
            writer.Int(Unused);

        return writer.ToArray();
    }

    private static int GetSectorCount(int length) => GetCount(length, SectorSize);

    private static int GetCount(int length, int size) => (int)((length + size - 1L) / size);

    private static int GetPadding(int length, int size) => (size - length % size) % size;
}
