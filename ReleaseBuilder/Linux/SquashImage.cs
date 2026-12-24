using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class SquashImage
{
    private const uint Magic = 0x73717368;
    private const int HeaderSize = 96;
    private const int BlockSize = 131072;
    private const int BlockSizePower = 17;
    private const int MetadataSize = 8192;
    private const int MetadataHeaderSize = 2;
    private const int PageSize = 4096;
    private const int Uncompressed = 0x8000;
    private const uint UncompressedBlock = 1 << 24;
    private const uint NoFragment = 0xFFFFFFFF;
    private const int ZlibCompression = 1;
    private const int NoFragmentsOrAttributes = 0x0210;
    private const int FolderKind = 1;
    private const int FileKind = 2;
    private const int FileMode = 0x1A4;
    private const int ProgramMode = 0x1ED;

    public static void Write(Stream stream, IReadOnlyList<PackedFile> files, DateTime date)
    {
        PackedFile[] ordered = files.OrderBy(file => file.Path, StringComparer.Ordinal).ToArray();
        uint time = (uint)new DateTimeOffset(date).ToUnixTimeSeconds();
        long start = stream.Position;
        stream.Write(new byte[HeaderSize]);

        var inodes = new LittleEndianWriter();
        var folder = new LittleEndianWriter();

        for (int index = 0; index < ordered.Length; index++)
        {
            PackedFile file = ordered[index];
            WriteFolderEntry(folder, file.Path, inodes.Length, index + 1);
            uint blocksStart = checked((uint)(stream.Position - start));
            uint[] blockSizes = WriteBlocks(stream, file.Content);
            WriteFileInode(inodes, file, index + 1, time, blocksStart, blockSizes);
        }

        int rootPosition = inodes.Length;
        WriteFolderInode(inodes, folder.Length, ordered.Length + 1, time);

        long inodeStart = stream.Position - start;
        WriteMetadata(stream, inodes.ToArray());
        long folderStart = stream.Position - start;
        WriteMetadata(stream, folder.ToArray());
        long idStart = stream.Position - start;
        WriteMetadata(stream, new byte[4]);
        long idTable = stream.Position - start;
        stream.Write(new LittleEndianWriter().Long(idStart).ToArray());
        long size = stream.Position - start;
        stream.Write(new byte[(PageSize - size % PageSize) % PageSize]);
        long end = stream.Position;

        stream.Position = start;
        stream.Write(new LittleEndianWriter()
            .Int(Magic)
            .Int((uint)ordered.Length + 1)
            .Int(time)
            .Int(BlockSize)
            .Int(0)
            .Short(ZlibCompression)
            .Short(BlockSizePower)
            .Short(NoFragmentsOrAttributes)
            .Short(1)
            .Short(4)
            .Short(0)
            .Long(GetReference(rootPosition))
            .Long(size)
            .Long(idTable)
            .Long(-1)
            .Long(inodeStart)
            .Long(folderStart)
            .Long(idStart)
            .Long(-1)
            .ToArray());
        stream.Position = end;
    }

    private static uint[] WriteBlocks(Stream stream, byte[] content)
    {
        int count = (int)(((long)content.Length + BlockSize - 1) / BlockSize);
        var sizes = new List<uint>();

        foreach (byte[] stored in ParallelEnumerable.Range(0, count).AsOrdered().Select(index => Compress(content, index)))
        {
            int originalLength = Math.Min(BlockSize, content.Length - sizes.Count * BlockSize);
            sizes.Add((uint)stored.Length | (stored.Length == originalLength ? UncompressedBlock : 0));
            stream.Write(stored);
        }

        return sizes.ToArray();
    }

    private static byte[] Compress(byte[] content, int index)
    {
        int offset = index * BlockSize;
        ReadOnlySpan<byte> block = content.AsSpan(offset, Math.Min(BlockSize, content.Length - offset));
        using var stream = new MemoryStream();

        using (var compressed = new ZLibStream(stream, CompressionLevel.Optimal, leaveOpen: true))
            compressed.Write(block);

        return stream.Length < block.Length ? stream.ToArray() : block.ToArray();
    }

    private static void WriteFileInode(
        LittleEndianWriter writer, PackedFile file, int number, uint time, uint blocksStart, uint[] blockSizes)
    {
        writer
            .Short(FileKind)
            .Short(file.IsProgram ? ProgramMode : FileMode)
            .Short(0)
            .Short(0)
            .Int(time)
            .Int((uint)number)
            .Int(blocksStart)
            .Int(NoFragment)
            .Int(0)
            .Int((uint)file.Content.Length);

        foreach (uint size in blockSizes)
            writer.Int(size);
    }

    private static void WriteFolderInode(LittleEndianWriter writer, int listLength, int number, uint time)
    {
        writer
            .Short(FolderKind)
            .Short(ProgramMode)
            .Short(0)
            .Short(0)
            .Int(time)
            .Int((uint)number)
            .Int(0)
            .Int(2)
            .Short(listLength + 3)
            .Short(0)
            .Int((uint)number + 1);
    }

    private static void WriteFolderEntry(LittleEndianWriter writer, string name, int inodePosition, int number)
    {
        writer
            .Int(0)
            .Int(GetBlockStart(inodePosition))
            .Int((uint)number)
            .Short(inodePosition % MetadataSize)
            .Short(0)
            .Short(FileKind)
            .Short(name.Length - 1)
            .Ascii(name);
    }

    private static void WriteMetadata(Stream stream, byte[] content)
    {
        foreach (byte[] block in content.Chunk(MetadataSize))
        {
            stream.Write(new LittleEndianWriter().Short(block.Length | Uncompressed).ToArray());
            stream.Write(block);
        }
    }

    private static uint GetBlockStart(int position) => (uint)(position / MetadataSize * (MetadataSize + MetadataHeaderSize));

    private static long GetReference(int position) => ((long)GetBlockStart(position) << 16) | (uint)(position % MetadataSize);
}
