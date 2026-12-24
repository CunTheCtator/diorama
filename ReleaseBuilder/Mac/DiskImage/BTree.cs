using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public sealed record BTree(int NodeSize, int MaxKeyLength, int KeyComparison, uint Attributes)
{
    private const int DescriptorSize = 14;
    private const int HeaderSize = 106;
    private const int UserDataSize = 128;
    private const int OffsetSize = 2;
    private const int LeafKind = 0xFF;
    private const int IndexKind = 0;
    private const int HeaderKind = 1;

    public byte[] Create(IReadOnlyList<BTreeRecord> records)
    {
        var levels = new List<IReadOnlyList<IReadOnlyList<BTreeRecord>>>();
        uint firstNode = 1;

        if (records.Count > 0)
            levels.Add(Split(records));

        while (levels.Count > 0 && levels[^1].Count > 1)
        {
            uint levelStart = firstNode;
            BTreeRecord[] pointers = levels[^1]
                .Select((node, index) => new BTreeRecord(node[0].Key, new BigEndianWriter().Int(levelStart + (uint)index).ToArray()))
                .ToArray();

            firstNode += (uint)levels[^1].Count;
            levels.Add(Split(pointers));
        }

        int nodeCount = 1 + levels.Sum(level => level.Count);
        var writer = new BigEndianWriter();
        writer.Bytes(CreateHeader(levels.Count, records.Count, levels.Count > 0 ? levels[0].Count : 0, nodeCount));
        int number = 1;

        for (int height = 0; height < levels.Count; height++)
        {
            for (int index = 0; index < levels[height].Count; index++, number++)
            {
                writer.Bytes(CreateNode(
                    levels[height][index],
                    next: index + 1 < levels[height].Count ? number + 1 : 0,
                    previous: index > 0 ? number - 1 : 0,
                    height == 0 ? LeafKind : IndexKind,
                    height + 1
                ));
            }
        }

        return writer.ToArray();
    }

    private IReadOnlyList<IReadOnlyList<BTreeRecord>> Split(IReadOnlyList<BTreeRecord> records)
    {
        var nodes = new List<List<BTreeRecord>>();
        int freeSpace = 0;

        foreach (BTreeRecord record in records)
        {
            int size = record.Key.Length + record.Content.Length + OffsetSize;

            if (size > freeSpace)
            {
                nodes.Add(new List<BTreeRecord>());
                freeSpace = NodeSize - DescriptorSize - OffsetSize;
            }

            nodes[^1].Add(record);
            freeSpace -= size;
        }

        return nodes;
    }

    private byte[] CreateHeader(int depth, int recordCount, int leafCount, int nodeCount)
    {
        byte[] header = new BigEndianWriter()
            .Short(depth)
            .Int((uint)(depth > 0 ? nodeCount - 1 : 0))
            .Int((uint)recordCount)
            .Int(leafCount > 0 ? 1u : 0u)
            .Int((uint)leafCount)
            .Short(NodeSize)
            .Short(MaxKeyLength)
            .Int((uint)nodeCount)
            .Int(0)
            .Short(0)
            .Int((uint)NodeSize)
            .Byte(0)
            .Byte(KeyComparison)
            .Int(Attributes)
            .PadTo(HeaderSize)
            .ToArray();
        var usedNodes = new byte[NodeSize - DescriptorSize - HeaderSize - UserDataSize - 4 * OffsetSize];

        if (nodeCount > usedNodes.Length * 8)
            throw new ReleaseException("The Mac app has too many files for a disk image.");

        for (int node = 0; node < nodeCount; node++)
            usedNodes[node / 8] |= (byte)(0x80 >> (node % 8));

        return CreateNode(new[] { header, new byte[UserDataSize], usedNodes }, 0, 0, HeaderKind, 0);
    }

    private byte[] CreateNode(IReadOnlyList<BTreeRecord> records, int next, int previous, int kind, int height)
    {
        return CreateNode(records.Select(record => record.Key.Concat(record.Content).ToArray()).ToArray(), next, previous, kind, height);
    }

    private byte[] CreateNode(IReadOnlyList<byte[]> records, int next, int previous, int kind, int height)
    {
        BigEndianWriter writer = new BigEndianWriter()
            .Int((uint)next)
            .Int((uint)previous)
            .Byte(kind)
            .Byte(height)
            .Short(records.Count)
            .Short(0);
        var offsets = new List<int>();

        foreach (byte[] record in records)
        {
            offsets.Add(writer.Length);
            writer.Bytes(record);
        }

        offsets.Add(writer.Length);
        writer.PadTo(NodeSize - offsets.Count * OffsetSize);

        foreach (int offset in Enumerable.Reverse(offsets))
            writer.Short(offset);

        return writer.ToArray();
    }
}
