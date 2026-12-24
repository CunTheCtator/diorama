using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class CabinetFile
{
    private const int BlockSize = 32768;
    private const int HeaderSize = 36;
    private const int FolderSize = 8;
    private const int FileSize = 16;
    private const int BlockHeaderSize = 8;
    private const int CompressedKind = 1;
    private const int ArchiveAttribute = 0x20;
    private const byte LastStoredBlock = 1;

    private static ReadOnlySpan<byte> BlockMark => "CK"u8;

    public static byte[] Create(string name, byte[] content)
    {
        byte[] fileName = Encoding.ASCII.GetBytes(name + "\0");
        int blockCount = (int)((content.Length + BlockSize - 1L) / BlockSize);
        int firstBlock = HeaderSize + FolderSize + FileSize + fileName.Length;
        byte[][] blocks = Enumerable.Range(0, blockCount)
            .AsParallel().AsOrdered()
            .Select(index => CreateBlock(content.AsSpan(index * BlockSize, Math.Min(BlockSize, content.Length - index * BlockSize))))
            .ToArray();
        DateTime time = DateTime.Now;

        var writer = new LittleEndianWriter()
            .Ascii("MSCF").Int(0)
            .Int((uint)(firstBlock + blocks.Sum(block => block.Length))).Int(0)
            .Int(HeaderSize + FolderSize).Int(0)
            .Short(0x0103)
            .Short(1).Short(1)
            .Short(0).Short(0).Short(0)
            .Int((uint)firstBlock).Short(blockCount).Short(CompressedKind)
            .Int((uint)content.Length).Int(0).Short(0)
            .Short((time.Year - 1980) << 9 | time.Month << 5 | time.Day)
            .Short(time.Hour << 11 | time.Minute << 5 | time.Second / 2)
            .Short(ArchiveAttribute)
            .Bytes(fileName);

        foreach (byte[] block in blocks)
            writer.Bytes(block);

        return writer.ToArray();
    }

    private static byte[] CreateBlock(ReadOnlySpan<byte> content)
    {
        byte[] data = Compress(content);

        if (data.Length > content.Length)
            data = Store(content);

        var block = new byte[BlockHeaderSize + data.Length];
        data.CopyTo(block, BlockHeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(4), (ushort)data.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(6), (ushort)content.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(block, GetChecksum(data) ^ GetChecksum(block.AsSpan(4, 4)));
        return block;
    }

    private static byte[] Compress(ReadOnlySpan<byte> content)
    {
        using var stream = new MemoryStream();
        stream.Write(BlockMark);

        using (var compressed = new DeflateStream(stream, CompressionLevel.Optimal, leaveOpen: true))
            compressed.Write(content);

        return stream.ToArray();
    }

    private static byte[] Store(ReadOnlySpan<byte> content)
    {
        return new LittleEndianWriter()
            .Bytes(BlockMark)
            .Bytes(new[] { LastStoredBlock })
            .Short(content.Length).Short(~content.Length)
            .Bytes(content)
            .ToArray();
    }

    private static uint GetChecksum(ReadOnlySpan<byte> content)
    {
        uint checksum = 0;

        for (; content.Length >= 4; content = content[4..])
            checksum ^= BinaryPrimitives.ReadUInt32LittleEndian(content);

        uint rest = 0;

        foreach (byte value in content)
            rest = rest << 8 | value;

        return checksum ^ rest;
    }
}
