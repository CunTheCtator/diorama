using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class DiskImageFile
{
    private const int ChunkSize = 1024 * 1024;
    private const int ChunkHeaderSize = 40;
    private const int ChecksumSpace = 128;
    private const uint Uncompressed = 1;
    private const uint Compressed = 0x80000005;
    private const uint EndOfChunks = 0xFFFFFFFF;
    private const uint ChecksumType = 2;
    private const uint VolumeWithoutPartitions = 2;

    public static void Write(string path, DiskContent content)
    {
        int chunkCount = (int)((content.Size + ChunkSize - 1) / ChunkSize);
        ulong sectorCount = (ulong)(content.Size / MacVolume.SectorSize);
        var contentChecksum = new Checksum();
        var fileChecksum = new Checksum();
        var chunks = new BigEndianWriter();

        using FileStream stream = File.Create(path);

        foreach (Chunk chunk in ParallelEnumerable.Range(0, chunkCount).AsOrdered().Select(index => Compress(content, index)))
        {
            WriteChunkHeader(chunks, chunk.Type, chunk.Offset, chunk.Content.Length, stream.Position, chunk.Stored.Length);
            contentChecksum.Add(chunk.Content);
            fileChecksum.Add(chunk.Stored);
            stream.Write(chunk.Stored);
        }

        long dataLength = stream.Position;
        WriteChunkHeader(chunks, EndOfChunks, content.Size, 0, dataLength, 0);

        byte[] table = CreateTable(sectorCount, contentChecksum.Value, chunks.ToArray());
        byte[] list = PropertyList.Create(CreateResources(table));
        stream.Write(list);

        var masterChecksum = Checksum.Of(new BigEndianWriter().Int(contentChecksum.Value).ToArray());
        stream.Write(CreateTrailer(sectorCount, dataLength, list.Length, fileChecksum.Value, masterChecksum));
    }

    private static Chunk Compress(DiskContent disk, int index)
    {
        long offset = (long)index * ChunkSize;
        byte[] content = disk.Read(offset, (int)Math.Min(ChunkSize, disk.Size - offset));

        using var stream = new MemoryStream();

        using (var compressed = new ZLibStream(stream, CompressionLevel.Optimal, leaveOpen: true))
            compressed.Write(content);

        return stream.Length < content.Length
            ? new Chunk(Compressed, offset, content, stream.ToArray())
            : new Chunk(Uncompressed, offset, content, content);
    }

    private static void WriteChunkHeader(BigEndianWriter writer, uint type, long offset, int length, long storedOffset, int storedLength)
    {
        writer
            .Int(type)
            .Int(0)
            .Long((ulong)(offset / MacVolume.SectorSize))
            .Long((ulong)(length / MacVolume.SectorSize))
            .Long((ulong)storedOffset)
            .Long((ulong)storedLength);
    }

    private static byte[] CreateTable(ulong sectorCount, uint checksum, byte[] chunks)
    {
        BigEndianWriter writer = new BigEndianWriter()
            .Ascii("mish")
            .Int(1)
            .Long(0)
            .Long(sectorCount)
            .Long(0)
            .Int(ChunkSize / MacVolume.SectorSize + 8)
            .Int(0)
            .Zeros(24);

        WriteChecksum(writer, checksum);
        return writer.Int((uint)(chunks.Length / ChunkHeaderSize)).Bytes(chunks).ToArray();
    }

    private static string CreateResources(byte[] table) => $"""
        <dict>
            <key>resource-fork</key>
            <dict>
                <key>blkx</key>
                <array>
                    <dict>
                        <key>Attributes</key><string>0x0050</string>
                        <key>CFName</key><string>whole disk (Apple_HFSX : 0)</string>
                        <key>Data</key><data>{Convert.ToBase64String(table)}</data>
                        <key>ID</key><string>0</string>
                        <key>Name</key><string>whole disk (Apple_HFSX : 0)</string>
                    </dict>
                </array>
            </dict>
        </dict>
        """;

    private static byte[] CreateTrailer(ulong sectorCount, long dataLength, int listLength, uint fileChecksum, uint masterChecksum)
    {
        BigEndianWriter writer = new BigEndianWriter()
            .Ascii("koly")
            .Int(4)
            .Int(512)
            .Int(1)
            .Long(0)
            .Long(0)
            .Long((ulong)dataLength)
            .Long(0)
            .Long(0)
            .Int(1)
            .Int(1)
            .Bytes(Guid.NewGuid().ToByteArray());

        WriteChecksum(writer, fileChecksum);
        writer.Long((ulong)dataLength).Long((ulong)listLength).Zeros(120);
        WriteChecksum(writer, masterChecksum);
        return writer.Int(VolumeWithoutPartitions).Long(sectorCount).Zeros(12).ToArray();
    }

    private static void WriteChecksum(BigEndianWriter writer, uint checksum)
    {
        writer.Int(ChecksumType).Int(32).Int(checksum).Zeros(ChecksumSpace - 4);
    }

    private sealed record Chunk(uint Type, long Offset, byte[] Content, byte[] Stored);
}
